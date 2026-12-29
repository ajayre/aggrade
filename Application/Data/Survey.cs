using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Text;
using System.Threading.Tasks;
using OpenCvSharp;

namespace AgGrade.Data
{
    /// <summary>
    /// File format used when a survey was loaded or last saved via <see cref="Survey.Load"/> / <see cref="Survey.Save"/>.
    /// </summary>
    public enum SurveyFileFormats
    {
        /// <summary>No supported format recorded (survey not loaded from .txt or .ags).</summary>
        None = 0,
        /// <summary>Trimble multiplane text format (.txt).</summary>
        MultiplaneTxt = 1,
        /// <summary>AGS comma-separated format (.ags).</summary>
        Ags = 2
    }

    public class Survey
    {
        /// <summary>
        /// Master benchmark elevation used in Trimble multiplane files: 30.48 m (100 ft).
        /// All stored survey elevations are relative to this value once the MB GPS anchor is set.
        /// </summary>
        private const double MultiplaneMasterElevationM = 30.48;

        /// <summary>
        /// When loading legacy multiplane files, point elevations more than this many meters
        /// above <see cref="MultiplaneMasterElevationM"/> are treated as mistakenly written
        /// absolute GPS values rather than multiplane-relative elevations.
        /// </summary>
        private const double MaxPlausibleMultiplaneRelativeOffsetM = 150.0;

        private string FileName;

        /// <summary>
        /// Format of the file this survey was loaded from (or set by <see cref="LoadFromMultiplane"/> / <see cref="LoadFromAgs"/>).
        /// </summary>
        public SurveyFileFormats LoadedFileFormat { get; private set; }

        /// <summary>
        /// Absolute GPS elevation in meters at the master benchmark (MB), captured when MB is first
        /// placed during live surveying. Persisted in multiplane header column 6 so a survey can be
        /// reloaded after a crash and new GPS samples converted into the same relative elevation frame.
        /// Null until MB is set from GPS or loaded from a multiplane file that includes the anchor.
        /// </summary>
        public double? MasterAbsoluteElevationM { get; private set; }

        /// <summary>
        /// Only Latitude, Longitude and ExistingElevation are used
        /// </summary>
        public List<TopologyPoint> InteriorPoints = new List<TopologyPoint>();

        /// <summary>
        /// Only Latitude, Longitude and ExistingElevation are used
        /// </summary>
        public List<TopologyPoint> BoundaryPoints = new List<TopologyPoint>();

        public List<Benchmark> Benchmarks = new List<Benchmark>();

        /// <summary>
        /// Must be held while adding or removing points and benchmarks, and while the map copies them,
        /// because the map is drawn on its own thread
        /// </summary>
        public readonly object PointsLock = new object();

        public string Name
        {
            get
            {
                return Path.GetFileNameWithoutExtension(FileName);
            }
        }

        /// <summary>
        /// Adds a new benchmark to the survey from an absolute GPS elevation reading.
        /// If this is the first benchmark it is named MB, records <see cref="MasterAbsoluteElevationM"/>,
        /// and stores MB at <see cref="MultiplaneMasterElevationM"/> (100 ft). Additional benchmarks are
        /// named BMx and stored as multiplane-relative elevations using the same GPS anchor.
        /// </summary>
        /// <param name="Location">Benchmark location as latitude/longitude.</param>
        /// <param name="AbsoluteGpsElevationM">Absolute GPS elevation in meters from the receiver.</param>
        /// <returns>The newly created benchmark instance.</returns>
        public Benchmark AddBenchmark
            (
            Coordinate Location,
            double AbsoluteGpsElevationM
            )
        {
            if (Location == null)
                throw new ArgumentNullException(nameof(Location));

            string name;
            double storedElevationM;

            if (Benchmarks.Count == 0)
            {
                name = "MB";
                MasterAbsoluteElevationM = AbsoluteGpsElevationM;
                storedElevationM = MultiplaneMasterElevationM;
            }
            else
            {
                int maxSequence = 0;
                foreach (Benchmark existing in Benchmarks)
                {
                    if (existing == null || string.IsNullOrWhiteSpace(existing.Name)) continue;

                    Match match = Regex.Match(existing.Name.Trim(), @"^BM(\d+)$", RegexOptions.IgnoreCase);
                    if (!match.Success) continue;

                    if (int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int sequence))
                    {
                        if (sequence > maxSequence) maxSequence = sequence;
                    }
                }

                name = $"BM{maxSequence + 1}";
                storedElevationM = ToMultiplaneRelativeElevationM(AbsoluteGpsElevationM);
            }

            Benchmark benchmark = new Benchmark(Location, name, storedElevationM);
            lock (PointsLock)
            {
                Benchmarks.Add(benchmark);
            }
            return benchmark;
        }

        /// <summary>
        /// Converts an absolute GPS elevation in meters into the multiplane-relative elevation
        /// stored internally and written to .txt survey files (MB datum = 100 ft / 30.48 m).
        /// </summary>
        /// <param name="AbsoluteGpsElevationM">Absolute GPS elevation in meters from the receiver.</param>
        /// <returns>Elevation in meters relative to the multiplane MB datum.</returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when <see cref="MasterAbsoluteElevationM"/> has not been set (MB benchmark missing).
        /// </exception>
        public double ToMultiplaneRelativeElevationM
            (
            double AbsoluteGpsElevationM
            )
        {
            if (!MasterAbsoluteElevationM.HasValue)
            {
                throw new InvalidOperationException(
                    "Cannot convert GPS elevation to multiplane-relative storage: master benchmark absolute elevation is not set. Add the MB benchmark first.");
            }

            return AbsoluteGpsElevationM - MasterAbsoluteElevationM.Value + MultiplaneMasterElevationM;
        }

        /// <summary>
        /// Loads a survey from disk by extension: <c>.txt</c> uses multiplane format, <c>.ags</c> uses AGS format.
        /// Sets <see cref="LoadedFileFormat"/> accordingly.
        /// </summary>
        /// <param name="FileName">Path and name of the file to load</param>
        public void Load
            (
            string FileName
            )
        {
            if (string.IsNullOrWhiteSpace(FileName))
                throw new ArgumentException("File name is required.", nameof(FileName));

            if (!File.Exists(FileName))
                throw new FileNotFoundException("Survey file was not found.", FileName);

            string extension = Path.GetExtension(FileName);
            if (string.Equals(extension, ".ags", StringComparison.OrdinalIgnoreCase))
                LoadFromAgs(FileName);
            else if (string.Equals(extension, ".txt", StringComparison.OrdinalIgnoreCase))
                LoadFromMultiplane(FileName);
            else
                throw new NotSupportedException($"Unsupported survey file extension '{extension}'. Expected .txt or .ags.");
        }

        /// <summary>
        /// Saves the survey to the current file path using the format recorded in <see cref="LoadedFileFormat"/>.
        /// </summary>
        public void Save
            (
            )
        {
            if (FileName == null)
                throw new Exception("Survey does not have a file name.");

            switch (LoadedFileFormat)
            {
                case SurveyFileFormats.MultiplaneTxt:
                    SaveToMultiplane();
                    break;
                case SurveyFileFormats.Ags:
                    SaveToAgs();
                    break;
                default:
                    throw new InvalidOperationException(
                        "Cannot save: survey format is not set. Load from a .txt or .ags file first.");
            }
        }

        /// <summary>
        /// Loads a trimble multiplane file
        /// </summary>
        /// <param name="FileName">Path and name of the file to load</param>
        public void LoadFromMultiplane
            (
            string FileName
            )
        {
            if (string.IsNullOrWhiteSpace(FileName))
                throw new ArgumentException("File name is required.", nameof(FileName));

            if (!File.Exists(FileName))
                throw new FileNotFoundException("Multiplane file was not found.", FileName);

            this.FileName = FileName;
            LoadedFileFormat = SurveyFileFormats.MultiplaneTxt;

            // determine if the units in the file are meters or feet based on the filename
            bool Meters = false;
            if (Path.GetFileNameWithoutExtension(FileName).ToLower().Contains("_m")) Meters = true;

            string[] Lines = File.ReadAllLines(FileName);
            InteriorPoints.Clear();
            BoundaryPoints.Clear();
            Benchmarks.Clear();
            MasterAbsoluteElevationM = null;

            // Support an empty/blank file as a valid new survey.
            if (Lines.Length == 0 || Lines.All(string.IsNullOrWhiteSpace))
                return;

            string[] HeaderParts = Lines[0].Split('\t');
            if (HeaderParts.Length < 5)
                throw new Exception("Invalid multiplane header. Expected at least 5 tab-separated columns.");

            double BaseOffsetXFt = ParseDouble(HeaderParts[1], "header offset X");
            double BaseOffsetYFt = ParseDouble(HeaderParts[2], "header offset Y");
            double BaseHeightFt = ParseDouble(HeaderParts[3], "header elevation");

            Coordinate BaseMasterLocation = ParseHeaderLocation(HeaderParts[4]);
            Coordinate MasterLocation = UTM.OffsetLocation(
                BaseMasterLocation,
                Meters ? BaseOffsetXFt : FeetToMeters(BaseOffsetXFt),
                Meters ? BaseOffsetYFt : FeetToMeters(BaseOffsetYFt));

            // Multiplane elevation values in the file are relative to the MB datum (100 ft / 30.48 m).
            double masterElevationMeters = Meters ? BaseHeightFt : FeetToMeters(BaseHeightFt);

            Benchmarks.Add(new Benchmark(MasterLocation, "MB", masterElevationMeters));

            // Column 6 stores the absolute GPS elevation (meters) at MB for crash recovery.
            MasterAbsoluteElevationM = TryReadMultiplaneHeaderAnchorM(HeaderParts);

            for (int li = 1; li < Lines.Length; li++)
            {
                string line = Lines[li];
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                string[] parts = line.Split('\t');
                if (parts.Length < 4)
                    throw new Exception($"Unable to parse line {li + 1}. Expected at least 4 tab-separated columns.");

                double xFt = ParseDouble(parts[1], $"line {li + 1} offset X");
                double yFt = ParseDouble(parts[2], $"line {li + 1} offset Y");
                double elevationFt = ParseDouble(parts[3], $"line {li + 1} elevation");

                string code = parts.Length > 4 ? parts[4].Trim() : string.Empty;
                double elevationM = Meters ? elevationFt : FeetToMeters(elevationFt);
                Coordinate pointLocation = UTM.OffsetLocation(MasterLocation, Meters ? xFt : FeetToMeters(xFt), Meters ? yFt : FeetToMeters(yFt));

                if (IsBenchmarkCode(code))
                {
                    Benchmarks.Add(new Benchmark(pointLocation, code, elevationM));
                    continue;
                }

                TopologyPoint point = new TopologyPoint
                {
                    Latitude = pointLocation.Latitude,
                    Longitude = pointLocation.Longitude,
                    ExistingElevation = elevationM
                };

                if (string.Equals(code, "B", StringComparison.OrdinalIgnoreCase))
                    BoundaryPoints.Add(point);
                else
                    InteriorPoints.Add(point);
            }

            // Older AgGrade builds wrote absolute GPS feet for survey points while MB was normalized to 100 ft.
            TryRepairLegacyAbsoluteMultiplaneElevations();
        }

        /// <summary>
        /// Reads the absolute MB GPS anchor from multiplane header column 6 (meters).
        /// Column 6 is optional; zero or missing means the anchor was not persisted (legacy file).
        /// </summary>
        /// <param name="HeaderParts">Tab-separated columns from the first line of a multiplane file.</param>
        /// <returns>Absolute GPS elevation in meters at MB, or null when not stored in the file.</returns>
        private static double? TryReadMultiplaneHeaderAnchorM
            (
            string[] HeaderParts
            )
        {
            if (HeaderParts == null || HeaderParts.Length < 6)
                return null;

            string anchorText = HeaderParts[5]?.Trim();
            if (string.IsNullOrWhiteSpace(anchorText))
                return null;

            if (!double.TryParse(anchorText, NumberStyles.Float, CultureInfo.InvariantCulture, out double anchorM))
                return null;

            // Zero is reserved to mean "not set" for backward compatibility with files that used 0.000.
            if (Math.Abs(anchorM) < 1e-9)
                return null;

            return anchorM;
        }

        /// <summary>
        /// Repairs multiplane surveys saved by older AgGrade builds that normalized MB to 100 ft in the
        /// header but wrote absolute GPS elevations (in feet) for boundary and interior points. Detects
        /// that condition when no header anchor is present and stored point elevations are implausibly
        /// high relative to MB, then infers <see cref="MasterAbsoluteElevationM"/> and rewrites all
        /// stored elevations into the correct multiplane-relative frame.
        /// </summary>
        private void TryRepairLegacyAbsoluteMultiplaneElevations
            (
            )
        {
            if (MasterAbsoluteElevationM.HasValue)
                return;

            if (!HasImplausiblyHighMultiplaneRelativeElevations())
                return;

            double inferredAnchorM = InferLegacyAbsoluteElevationAnchorM();
            MasterAbsoluteElevationM = inferredAnchorM;

            foreach (Benchmark benchmark in Benchmarks)
            {
                if (benchmark == null) continue;
                if (string.Equals(benchmark.Name?.Trim(), "MB", StringComparison.OrdinalIgnoreCase))
                {
                    benchmark.Elevation = MultiplaneMasterElevationM;
                    continue;
                }

                benchmark.Elevation = ToMultiplaneRelativeElevationM(benchmark.Elevation);
            }

            foreach (TopologyPoint point in BoundaryPoints)
            {
                if (point == null) continue;
                point.ExistingElevation = ToMultiplaneRelativeElevationM(point.ExistingElevation);
            }

            foreach (TopologyPoint point in InteriorPoints)
            {
                if (point == null) continue;
                point.ExistingElevation = ToMultiplaneRelativeElevationM(point.ExistingElevation);
            }
        }

        /// <summary>
        /// Returns true when any stored benchmark (other than MB) or topology point elevation is far
        /// above the multiplane MB datum, indicating absolute GPS values were stored instead of relative.
        /// </summary>
        /// <returns>True when legacy absolute-elevation corruption is suspected.</returns>
        private bool HasImplausiblyHighMultiplaneRelativeElevations
            (
            )
        {
            double thresholdM = MultiplaneMasterElevationM + MaxPlausibleMultiplaneRelativeOffsetM;

            foreach (Benchmark benchmark in Benchmarks)
            {
                if (benchmark == null) continue;
                if (string.Equals(benchmark.Name?.Trim(), "MB", StringComparison.OrdinalIgnoreCase)) continue;
                if (benchmark.Elevation > thresholdM)
                    return true;
            }

            foreach (TopologyPoint point in BoundaryPoints)
            {
                if (point == null) continue;
                if (point.ExistingElevation > thresholdM)
                    return true;
            }

            foreach (TopologyPoint point in InteriorPoints)
            {
                if (point == null) continue;
                if (point.ExistingElevation > thresholdM)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Estimates the absolute GPS elevation at MB for a legacy file by using the first available
        /// survey point. Those files mistakenly stored absolute GPS as point elevations, so the first
        /// boundary (or interior) point is typically near the MB absolute elevation at survey start.
        /// </summary>
        /// <returns>Inferred absolute GPS elevation in meters for the master benchmark anchor.</returns>
        private double InferLegacyAbsoluteElevationAnchorM
            (
            )
        {
            if (BoundaryPoints.Count > 0 && BoundaryPoints[0] != null)
                return BoundaryPoints[0].ExistingElevation;

            if (InteriorPoints.Count > 0 && InteriorPoints[0] != null)
                return InteriorPoints[0].ExistingElevation;

            foreach (Benchmark benchmark in Benchmarks)
            {
                if (benchmark == null) continue;
                if (string.Equals(benchmark.Name?.Trim(), "MB", StringComparison.OrdinalIgnoreCase)) continue;
                return benchmark.Elevation;
            }

            throw new Exception(
                "Cannot repair legacy multiplane elevations: no survey points were found to infer the master GPS anchor.");
        }

        /// <summary>
        /// Returns the master benchmark (MB) or throws when it is missing.
        /// </summary>
        /// <returns>The master benchmark instance.</returns>
        private Benchmark GetMasterBenchmark
            (
            )
        {
            return Benchmarks.FirstOrDefault(b =>
                b != null &&
                !string.IsNullOrWhiteSpace(b.Name) &&
                string.Equals(b.Name.Trim(), "MB", StringComparison.OrdinalIgnoreCase))
                ?? throw new Exception("No master benchmark (MB) exists.");
        }

        /// <summary>
        /// Ensures the stored MB elevation is exactly <see cref="MultiplaneMasterElevationM"/> when
        /// a GPS anchor is known. Does not modify boundary or interior points; those are expected to
        /// already be stored as multiplane-relative elevations.
        /// </summary>
        private void EnsureMultiplaneMasterBenchmarkElevation
            (
            )
        {
            if (!MasterAbsoluteElevationM.HasValue)
                return;

            GetMasterBenchmark().Elevation = MultiplaneMasterElevationM;
        }

        /// <summary>
        /// Ensures the master benchmark is stored at the multiplane datum (30.48 m / 100 ft).
        /// Boundary and interior points are not modified; use <see cref="ToMultiplaneRelativeElevationM"/>
        /// when recording GPS samples so all elevations share the same relative frame.
        /// </summary>
        public void NormalizeElevationsForMultiplane
            (
            )
        {
            EnsureMultiplaneMasterBenchmarkElevation();
        }

        /// <summary>
        /// Saves to current file name
        /// </summary>
        public void SaveToMultiplane
            (
            )
        {
            if (FileName == null) throw new Exception("Survey does not have a file name");

            SaveToMultiplane(FileName);
        }

        /// <summary>
        /// Saves the survey to a trimble multiplane file.
        /// Elevations are written as multiplane-relative values (MB = 100 ft) without mutating stored
        /// data. Header column 6 persists <see cref="MasterAbsoluteElevationM"/> for crash recovery.
        /// If the file exists then it is overwritten without warning.
        /// </summary>
        /// <param name="FileName">Path and name of the file to save to</param>
        public void SaveToMultiplane
            (
            string FileName
            )
        {
            if (string.IsNullOrWhiteSpace(FileName))
                throw new ArgumentException("File name is required.", nameof(FileName));

            // determine if the units in the file are meters or feet based on the filename
            bool Meters = false;
            if (Path.GetFileNameWithoutExtension(FileName).ToLower().Contains("_m")) Meters = true;

            EnsureMultiplaneMasterBenchmarkElevation();

            Benchmark masterBenchmark = GetMasterBenchmark();

            Coordinate masterLocation = masterBenchmark.Location
                ?? throw new Exception("Cannot save multiplane file: master benchmark location is null.");

            double masterHeightFt = Meters ? masterBenchmark.Elevation : MetersToFeet(masterBenchmark.Elevation);

            // Column 6 always stores the GPS anchor in meters regardless of file unit suffix.
            double headerAnchorM = MasterAbsoluteElevationM ?? 0.0;
            string headerAnchorText = headerAnchorM.ToString("G17", CultureInfo.InvariantCulture);

            List<string> lines = new List<string>();
            lines.Add(string.Format(
                CultureInfo.InvariantCulture,
                "0001\t0.000\t0.000\t{0:0.000}\tMB {1} / {2}\t{3}",
                masterHeightFt,
                FormatLatitude(masterLocation.Latitude),
                FormatLongitude(masterLocation.Longitude),
                headerAnchorText));

            UTM.UTMCoordinate masterUtm = UTM.FromLatLon(masterLocation.Latitude, masterLocation.Longitude);
            int nextId = 2;

            foreach (Benchmark benchmark in Benchmarks)
            {
                if (benchmark == null) continue;
                if (string.Equals(benchmark.Name?.Trim(), "MB", StringComparison.OrdinalIgnoreCase)) continue;

                lines.Add(FormatPointLine(nextId++, masterUtm, benchmark.Location, benchmark.Elevation, benchmark.Name, Meters));
            }

            foreach (TopologyPoint point in BoundaryPoints)
            {
                if (point == null) continue;
                lines.Add(FormatPointLine(nextId++, masterUtm, new Coordinate(point.Latitude, point.Longitude), point.ExistingElevation, "B", Meters));
            }

            foreach (TopologyPoint point in InteriorPoints)
            {
                if (point == null) continue;
                lines.Add(FormatPointLine(nextId++, masterUtm, new Coordinate(point.Latitude, point.Longitude), point.ExistingElevation, string.Empty, Meters));
            }

            File.WriteAllLines(FileName, lines);
        }

        /// <summary>
        /// Loads an AGS survey file (comma-separated values: latitude, longitude, elevation in meters, optional code).
        /// Master benchmark rows use a code containing <c>mb</c> (for example 0mb_4g); other benchmarks use a code containing <c>bm</c> (for example BM1).
        /// Boundary rows use code 2PER; interior rows use 3GRD.
        /// </summary>
        /// <param name="FileName">Path and name of the file to load</param>
        public void LoadFromAgs
            (
            string FileName
            )
        {
            if (string.IsNullOrWhiteSpace(FileName))
                throw new ArgumentException("File name is required.", nameof(FileName));

            if (!File.Exists(FileName))
                throw new FileNotFoundException("AGS file was not found.", FileName);

            this.FileName = FileName;
            LoadedFileFormat = SurveyFileFormats.Ags;

            string[] lines = File.ReadAllLines(FileName);
            InteriorPoints.Clear();
            BoundaryPoints.Clear();
            Benchmarks.Clear();
            MasterAbsoluteElevationM = null;

            if (lines.Length == 0 || lines.All(string.IsNullOrWhiteSpace))
                return;

            bool skippedHeaderRow = false;
            for (int li = 0; li < lines.Length; li++)
            {
                string line = lines[li];
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                string[] parts = line.Split(',');
                if (parts.Length < 3)
                    throw new Exception($"Unable to parse AGS line {li + 1}. Expected at least 3 comma-separated columns (latitude, longitude, elevation).");

                if (!TryParseAgsNumericColumns(parts, out double latitude, out double longitude, out double elevationM))
                {
                    // Allow a single header row (for example: "Latitude,Longitude,Elevation,...").
                    if (!skippedHeaderRow)
                    {
                        skippedHeaderRow = true;
                        continue;
                    }

                    throw new Exception($"Invalid numeric value(s) on AGS line {li + 1}. Expected numeric latitude, longitude, and elevation.");
                }

                string code = parts.Length > 3 ? parts[3].Trim() : string.Empty;

                if (IsAgsMasterBenchmarkCode(code))
                {
                    Benchmarks.Add(new Benchmark(new Coordinate(latitude, longitude), code, elevationM));
                    continue;
                }

                if (IsAgsRegularBenchmarkCode(code))
                {
                    Benchmarks.Add(new Benchmark(new Coordinate(latitude, longitude), code, elevationM));
                    continue;
                }

                TopologyPoint point = new TopologyPoint
                {
                    Latitude = latitude,
                    Longitude = longitude,
                    ExistingElevation = elevationM,
                    Code = string.IsNullOrEmpty(code) ? null : code
                };

                if (string.Equals(code, "2PER", StringComparison.OrdinalIgnoreCase))
                    BoundaryPoints.Add(point);
                else
                    InteriorPoints.Add(point);
            }
        }

        private static bool TryParseAgsNumericColumns
            (
            string[] Parts,
            out double Latitude,
            out double Longitude,
            out double ElevationM
            )
        {
            Latitude = 0;
            Longitude = 0;
            ElevationM = 0;

            if (Parts == null || Parts.Length < 3)
                return false;

            return
                double.TryParse(Parts[0]?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out Latitude) &&
                double.TryParse(Parts[1]?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out Longitude) &&
                double.TryParse(Parts[2]?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out ElevationM);
        }

        /// <summary>
        /// Saves to current file name
        /// </summary>
        public void SaveToAgs
            (
            )
        {
            if (FileName == null) throw new Exception("Survey does not have a file name");

            SaveToAgs(FileName);
        }

        /// <summary>
        /// Saves the survey to an AGS file (comma-separated values: latitude, longitude, elevation in meters, code).
        /// Writes the master row first using its stored benchmark name (must contain <c>mb</c>, for example 0mb_4g or MB),
        /// then other benchmarks (names containing <c>bm</c>, for example BM1), then boundary points as 2PER and interior points as 3GRD.
        /// If the file exists then it is overwritten without warning.
        /// </summary>
        /// <param name="FileName">Path and name of the file to save to</param>
        public void SaveToAgs
            (
            string FileName
            )
        {
            if (string.IsNullOrWhiteSpace(FileName))
                throw new ArgumentException("File name is required.", nameof(FileName));

            Benchmark masterBenchmark = Benchmarks.FirstOrDefault(b =>
                b != null &&
                !string.IsNullOrWhiteSpace(b.Name) &&
                IsAgsMasterBenchmarkCode(b.Name))
                ?? throw new Exception("Cannot save AGS file: no master benchmark (name must contain mb, for example MB or 0mb_4g).");

            Coordinate masterLocation = masterBenchmark.Location
                ?? throw new Exception("Cannot save AGS file: master benchmark location is null.");

            string masterCode = masterBenchmark.Name.Trim();

            List<string> lines = new List<string>();
            lines.Add(FormatAgsLine(masterLocation.Latitude, masterLocation.Longitude, masterBenchmark.Elevation, masterCode));

            foreach (Benchmark benchmark in Benchmarks)
            {
                if (benchmark == null) continue;
                if (ReferenceEquals(benchmark, masterBenchmark)) continue;

                Coordinate loc = benchmark.Location
                    ?? throw new Exception($"Cannot save AGS file: benchmark '{benchmark.Name}' has a null location.");
                lines.Add(FormatAgsLine(loc.Latitude, loc.Longitude, benchmark.Elevation, benchmark.Name.Trim()));
            }

            foreach (TopologyPoint point in BoundaryPoints)
            {
                if (point == null) continue;
                lines.Add(FormatAgsLine(point.Latitude, point.Longitude, point.ExistingElevation, "2PER"));
            }

            foreach (TopologyPoint point in InteriorPoints)
            {
                if (point == null) continue;
                lines.Add(FormatAgsLine(point.Latitude, point.Longitude, point.ExistingElevation, "3GRD"));
            }

            File.WriteAllLines(FileName, lines);
        }

        /// <summary>
        /// Formats one AGS data row: latitude, longitude, elevation (meters), optional code.
        /// </summary>
        private static string FormatAgsLine
            (
            double Latitude,
            double Longitude,
            double ElevationM,
            string Code
            )
        {
            string lat = Latitude.ToString("G17", CultureInfo.InvariantCulture);
            string lon = Longitude.ToString("G17", CultureInfo.InvariantCulture);
            string elev = ElevationM.ToString("G17", CultureInfo.InvariantCulture);
            if (string.IsNullOrEmpty(Code))
                return string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},", lat, lon, elev);
            return string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3}", lat, lon, elev, Code);
        }

        /// <summary>
        /// Formats a non-header multiplane point row from a geodetic location and relative elevation.
        /// </summary>
        /// <param name="PointId">Sequential point identifier to write in column 1.</param>
        /// <param name="MasterUtm">UTM coordinate of the master benchmark used as the offset origin.</param>
        /// <param name="Location">Point latitude/longitude location.</param>
        /// <param name="ElevationM">Point elevation in meters relative to the master normalization.</param>
        /// <param name="Code">Point code such as BM1, B, or other survey code.</param>
        /// <param name="Meters">true to write units in meters, false to write in feet</param>
        /// <returns>One tab-delimited multiplane point line.</returns>
        private static string FormatPointLine
            (
            int PointId,
            UTM.UTMCoordinate MasterUtm,
            Coordinate Location,
            double ElevationM,
            string Code,
            bool Meters
            )
        {
            if (Location == null)
                throw new Exception($"Point {PointId} has a null location.");

            UTM.UTMCoordinate utm = UTM.FromLatLon(Location.Latitude, Location.Longitude);
            if (utm.Zone != MasterUtm.Zone || utm.IsNorthernHemisphere != MasterUtm.IsNorthernHemisphere)
                throw new Exception($"Point {PointId} is not in the same UTM zone/hemisphere as the master benchmark.");

            double relativeXM = utm.Easting - MasterUtm.Easting;
            double relativeYM = utm.Northing - MasterUtm.Northing;
            double relativeXFt = Meters ? relativeXM : MetersToFeet(relativeXM);
            double relativeYFt = Meters ? relativeYM : MetersToFeet(relativeYM);

            double elevationFt = Meters ? ElevationM : MetersToFeet(ElevationM);

            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}\t{1:0.00}\t{2:0.00}\t{3:0.000000}\t{4}",
                PointId,
                relativeXFt,
                relativeYFt,
                elevationFt,
                string.IsNullOrWhiteSpace(Code) ? string.Empty : Code.Trim());
        }

        /// <summary>
        /// Parses the header location segment in the format "MB N.. / W..".
        /// </summary>
        /// <param name="HeaderLocationText">Raw header location text from column 5.</param>
        /// <returns>Parsed master benchmark latitude/longitude.</returns>
        private static Coordinate ParseHeaderLocation
            (
            string HeaderLocationText
            )
        {
            if (string.IsNullOrWhiteSpace(HeaderLocationText))
                throw new Exception("Invalid multiplane header location: value is empty.");

            int slashIndex = HeaderLocationText.IndexOf('/');
            if (slashIndex < 0)
                throw new Exception($"Invalid multiplane header location: '{HeaderLocationText}'.");

            string left = HeaderLocationText.Substring(0, slashIndex).Trim();
            string right = HeaderLocationText.Substring(slashIndex + 1).Trim();

            if (!left.StartsWith("MB ", StringComparison.OrdinalIgnoreCase))
                throw new Exception($"Invalid multiplane header location prefix: '{HeaderLocationText}'.");

            string latText = left.Substring(3).Trim();
            double latitude = ParseDms(latText, 'N', 'S', "latitude");
            double longitude = ParseDms(right, 'E', 'W', "longitude");

            return new Coordinate(latitude, longitude);
        }

        /// <summary>
        /// Determines whether a code should be treated as a benchmark code.
        /// </summary>
        /// <param name="Code">Point code text to inspect.</param>
        /// <returns>True when the code represents MB or BM*.</returns>
        private static bool IsBenchmarkCode
            (
            string Code
            )
        {
            if (string.IsNullOrWhiteSpace(Code)) return false;
            string normalized = Code.Trim().ToUpperInvariant();
            return normalized == "MB" || normalized.StartsWith("BM");
        }

        /// <summary>
        /// AGS master benchmark: code contains the substring <c>mb</c> (case-insensitive), for example 0mb_4g or MB.
        /// </summary>
        private static bool IsAgsMasterBenchmarkCode
            (
            string Code
            )
        {
            if (string.IsNullOrWhiteSpace(Code)) return false;
            return Code.IndexOf("mb", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// AGS non-master benchmark: code contains the substring <c>bm</c> (case-insensitive), for example BM1.
        /// Checked after <see cref="IsAgsMasterBenchmarkCode"/> so codes that match both resolve as master.
        /// </summary>
        private static bool IsAgsRegularBenchmarkCode
            (
            string Code
            )
        {
            if (string.IsNullOrWhiteSpace(Code)) return false;
            return Code.IndexOf("bm", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Parses a single DMS value with hemisphere prefix (for example N36:26:51.704).
        /// </summary>
        /// <param name="Text">Text containing hemisphere and D:M:S components.</param>
        /// <param name="PositiveHemisphere">Hemisphere letter treated as positive (for example N or E).</param>
        /// <param name="NegativeHemisphere">Hemisphere letter treated as negative (for example S or W).</param>
        /// <param name="ValueName">Human-readable value name used in exception messages.</param>
        /// <returns>Signed decimal-degree value.</returns>
        private static double ParseDms
            (
            string Text,
            char PositiveHemisphere,
            char NegativeHemisphere,
            string ValueName
            )
        {
            if (string.IsNullOrWhiteSpace(Text))
                throw new Exception($"Invalid {ValueName}: value is empty.");

            string trimmed = Text.Trim();
            char hemisphere = char.ToUpperInvariant(trimmed[0]);

            if (hemisphere != char.ToUpperInvariant(PositiveHemisphere) &&
                hemisphere != char.ToUpperInvariant(NegativeHemisphere))
            {
                throw new Exception($"Invalid {ValueName} hemisphere in '{Text}'.");
            }

            string dms = trimmed.Substring(1);
            string[] parts = dms.Split(':');
            if (parts.Length != 3)
                throw new Exception($"Invalid {ValueName} format '{Text}'. Expected D:M:S.");

            double degrees = ParseDouble(parts[0], $"{ValueName} degrees");
            double minutes = ParseDouble(parts[1], $"{ValueName} minutes");
            double seconds = ParseDouble(parts[2], $"{ValueName} seconds");

            if (minutes < 0 || minutes >= 60 || seconds < 0 || seconds >= 60)
                throw new Exception($"Invalid {ValueName} DMS range in '{Text}'.");

            double value = degrees + (minutes / 60.0) + (seconds / 3600.0);
            if (hemisphere == char.ToUpperInvariant(NegativeHemisphere))
                value = -value;

            return value;
        }

        /// <summary>
        /// Formats latitude in multiplane DMS notation.
        /// </summary>
        /// <param name="Latitude">Latitude in decimal degrees.</param>
        /// <returns>Latitude formatted like N36:26:51.704.</returns>
        private static string FormatLatitude
            (
            double Latitude
            )
        {
            return FormatDms(Latitude, 'N', 'S');
        }

        /// <summary>
        /// Formats longitude in multiplane DMS notation.
        /// </summary>
        /// <param name="Longitude">Longitude in decimal degrees.</param>
        /// <returns>Longitude formatted like W090:43:42.432.</returns>
        private static string FormatLongitude
            (
            double Longitude
            )
        {
            return FormatDms(Longitude, 'E', 'W');
        }

        /// <summary>
        /// Converts a signed decimal-degree value to DMS text with hemisphere.
        /// </summary>
        /// <param name="Value">Signed decimal-degree value.</param>
        /// <param name="PositiveHemisphere">Hemisphere letter to use for non-negative values.</param>
        /// <param name="NegativeHemisphere">Hemisphere letter to use for negative values.</param>
        /// <returns>DMS-formatted coordinate text.</returns>
        private static string FormatDms
            (
            double Value,
            char PositiveHemisphere,
            char NegativeHemisphere
            )
        {
            char hemisphere = Value >= 0 ? PositiveHemisphere : NegativeHemisphere;
            double abs = Math.Abs(Value);
            int degrees = (int)Math.Floor(abs);
            double remainingMinutes = (abs - degrees) * 60.0;
            int minutes = (int)Math.Floor(remainingMinutes);
            double seconds = (remainingMinutes - minutes) * 60.0;

            // Correct rounding carry-over.
            if (seconds >= 59.9995)
            {
                seconds = 0;
                minutes += 1;
            }

            if (minutes >= 60)
            {
                minutes = 0;
                degrees += 1;
            }

            return string.Format(CultureInfo.InvariantCulture, "{0}{1:00}:{2:00}:{3:00.000}", hemisphere, degrees, minutes, seconds);
        }

        /// <summary>
        /// Parses a floating-point value using invariant culture.
        /// </summary>
        /// <param name="Text">Raw text containing a numeric value.</param>
        /// <param name="ValueName">Human-readable field name used in exception messages.</param>
        /// <returns>Parsed double value.</returns>
        private static double ParseDouble
            (
            string Text,
            string ValueName
            )
        {
            if (!double.TryParse(Text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                throw new Exception($"Invalid numeric value for {ValueName}: '{Text}'.");
            return value;
        }

        /// <summary>
        /// Converts feet to meters.
        /// </summary>
        /// <param name="Feet">Distance in feet.</param>
        /// <returns>Distance in meters.</returns>
        private static double FeetToMeters
            (
            double Feet
            )
        {
            return Feet * 0.3048;
        }

        /// <summary>
        /// Converts meters to feet.
        /// </summary>
        /// <param name="Meters">Distance in meters.</param>
        /// <returns>Distance in feet.</returns>
        private static double MetersToFeet
            (
            double Meters
            )
        {
            return Meters / 0.3048;
        }
    }
}
