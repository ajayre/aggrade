using Microsoft.Data.Sqlite;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace AgGrade.Data
{
    /// <summary>
    /// Loads .agfield files that were exported by AgGrade Designer. The file is never changed.
    /// The format is described in EXPORT-SPEC.md of AgGrade Designer
    /// </summary>
    public class AgFieldLoader
    {
        public const string FILE_EXTENSION = ".agfield";

        // version of the format that Designer exports
        private const int FORMAT_VERSION = 3;

        // SQLite error code for a file that is not a database
        private const int SQLITE_NOTADB = 26;

        // Size of the grid may differ from its corners by this much, to allow for rounding
        private const double MAX_CORNER_ERROR_M = 0.01;

        /// <summary>
        /// Loads a file
        /// </summary>
        /// <param name="FileName">Path and name of file to load</param>
        /// <returns>Contents of the file</returns>
        /// <exception cref="InvalidDataException">The file cannot be used, the message can be shown to the user</exception>
        public AgFieldData Load
            (
            string FileName
            )
        {
            if (!File.Exists(FileName)) throw new FileNotFoundException("Field file not found.", FileName);

            SqliteConnectionStringBuilder Builder = new SqliteConnectionStringBuilder
            {
                DataSource = FileName,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false
            };

            try
            {
                using SqliteConnection Connection = new SqliteConnection(Builder.ConnectionString);
                Connection.Open();

                AgFieldData Data = new AgFieldData();
                LoadVersion(Connection, Data);
                LoadGrid(Connection, Data);
                LoadBins(Connection, Data);
                LoadBenchmarks(Connection, Data);
                LoadHaulArrows(Connection, Data);
                LoadHauls(Connection, Data);
                LoadHaulPoints(Connection, Data);
                LoadPivot(Connection, Data);
                LoadFillSpots(Connection, Data);
                LoadExclusions(Connection, Data);
                return Data;
            }
            catch (SqliteException Problem) when (Problem.SqliteErrorCode == SQLITE_NOTADB)
            {
                throw new InvalidDataException("This is not an AgGrade Designer field file.", Problem);
            }
            catch (SqliteException Problem)
            {
                throw new InvalidDataException("The field file is damaged or incomplete. Export it again from AgGrade Designer. (" + Problem.Message + ")", Problem);
            }
        }

        /// <summary>
        /// Checks that this version of the file format is supported
        /// </summary>
        private static void LoadVersion
            (
            SqliteConnection Connection,
            AgFieldData Data
            )
        {
            using SqliteCommand Command = Connection.CreateCommand();
            Command.CommandText = "PRAGMA user_version";
            Data.FormatVersion = Convert.ToInt32(Command.ExecuteScalar(), CultureInfo.InvariantCulture);

            if (Data.FormatVersion > FORMAT_VERSION)
                throw new InvalidDataException("This file was made by a newer AgGrade Designer. Update AgGrade Field to import it.");
            if (Data.FormatVersion < FORMAT_VERSION)
                throw new InvalidDataException("This file was made by an older AgGrade Designer. Export it again.");
        }

        /// <summary>
        /// Loads the size and position of the grid and the design totals
        /// </summary>
        private static void LoadGrid
            (
            SqliteConnection Connection,
            AgFieldData Data
            )
        {
            Dictionary<string, double> Values = new Dictionary<string, double>();
            Read(Connection, "SELECT Name, Value FROM Data", Row => Values[Row.GetString(0)] = Row.GetDouble(1));

            double Get(Database.DataNames Name)
            {
                if (!Values.TryGetValue(Name.ToString(), out double Value))
                    throw new InvalidDataException("The field file does not contain " + Name + ". Export it again from AgGrade Designer.");
                return Value;
            }

            Data.GridWidth = (int)Get(Database.DataNames.GridWidth);
            Data.GridHeight = (int)Get(Database.DataNames.GridHeight);
            Data.MinX = Get(Database.DataNames.MinX);
            Data.MinY = Get(Database.DataNames.MinY);
            Data.MaxX = Get(Database.DataNames.MaxX);
            Data.MaxY = Get(Database.DataNames.MaxY);
            Data.MeanLat = Get(Database.DataNames.MeanLat);
            Data.MeanLon = Get(Database.DataNames.MeanLon);
            Data.TotalCutCY = Get(Database.DataNames.TotalCutCY);
            Data.TotalFillCY = Get(Database.DataNames.TotalFillCY);
            Data.CutFillRatio = Get(Database.DataNames.CutFillRatio);

            // completed fill is divided by the ratio
            if (Data.CutFillRatio <= 0)
                throw new InvalidDataException("The field file has no cut to fill ratio. Export it again from AgGrade Designer.");

            if ((Data.GridWidth <= 0) || (Data.GridHeight <= 0))
                throw new InvalidDataException("The field file has no grid. Export it again from AgGrade Designer.");

            UTM.UTMCoordinate Middle = UTM.FromLatLon(Data.MeanLat, Data.MeanLon);
            Data.UTMZone = Middle.Zone;
            Data.IsNorthernHemisphere = Middle.IsNorthernHemisphere;

            // A field finds its bins by converting the corner of the grid from latitude and longitude.
            // That gives a different answer when the field crosses into another UTM zone or hemisphere
            UTM.ToLatLon(Data.UTMZone, Data.IsNorthernHemisphere, Data.MinX, Data.MinY, out double Latitude, out double Longitude);
            UTM.UTMCoordinate Corner = UTM.FromLatLon(Latitude, Longitude);
            if ((Corner.Zone != Data.UTMZone) ||
                (Math.Abs(Corner.Easting - Data.MinX) > MAX_CORNER_ERROR_M) ||
                (Math.Abs(Corner.Northing - Data.MinY) > MAX_CORNER_ERROR_M))
            {
                throw new InvalidDataException("The field crosses into another UTM zone, which is not supported.");
            }
        }

        /// <summary>
        /// Loads the heights
        /// </summary>
        private static void LoadBins
            (
            SqliteConnection Connection,
            AgFieldData Data
            )
        {
            Read(Connection, "SELECT X, Y, InitialHeightM, CurrentHeightM, TargetHeightM, CentroidLat, CentroidLon FROM FieldState", Row =>
            {
                AgFieldBin NewBin = new AgFieldBin
                {
                    X = Row.GetInt32(0),
                    Y = Row.GetInt32(1),
                    InitialHeightM = Row.GetDouble(2),
                    CurrentHeightM = Row.GetDouble(3),
                    TargetHeightM = Row.GetDouble(4),
                    CentroidLat = Row.GetDouble(5),
                    CentroidLon = Row.GetDouble(6)
                };

                if ((NewBin.X < 0) || (NewBin.X >= Data.GridWidth) || (NewBin.Y < 0) || (NewBin.Y >= Data.GridHeight))
                    throw new InvalidDataException("The field file has heights outside of its grid. Export it again from AgGrade Designer.");

                // without all of its heights a bin counts as outside of the field, so the blade is never given a height that is missing
                if ((NewBin.InitialHeightM == Field.BIN_NO_DATA_SENTINEL) ||
                    (NewBin.CurrentHeightM == Field.BIN_NO_DATA_SENTINEL) ||
                    (NewBin.TargetHeightM == Field.BIN_NO_DATA_SENTINEL)) return;

                Data.Bins.Add(NewBin);
            });

            if (Data.Bins.Count == 0) throw new InvalidDataException("The field file has no heights. Export it again from AgGrade Designer.");

            FillHoles(Data);
        }

        /// <summary>
        /// Adds the bins that are missing from inside of the field, using the heights around them
        /// </summary>
        private static void FillHoles
            (
            AgFieldData Data
            )
        {
            AgFieldBin?[,] Grid = new AgFieldBin?[Data.GridHeight, Data.GridWidth];
            foreach (AgFieldBin Bin in Data.Bins) Grid[Bin.Y, Bin.X] = Bin;

            List<HoleFiller.FilledBin> Filled = HoleFiller.Fill(Data.GridWidth, Data.GridHeight, (X, Y) =>
                (Grid[Y, X] is AgFieldBin Bin) ? (Bin.InitialHeightM, Bin.CurrentHeightM, Bin.TargetHeightM) : null);

            foreach (HoleFiller.FilledBin Bin in Filled)
            {
                UTM.ToLatLon(Data.UTMZone, Data.IsNorthernHemisphere,
                    Data.MinX + (Bin.X + 0.5) * Field.BIN_SIZE_M, Data.MinY + (Bin.Y + 0.5) * Field.BIN_SIZE_M,
                    out double Latitude, out double Longitude);

                Data.Bins.Add(new AgFieldBin
                {
                    X = Bin.X,
                    Y = Bin.Y,
                    InitialHeightM = Bin.InitialM,
                    CurrentHeightM = Bin.CurrentM,
                    TargetHeightM = Bin.TargetM,
                    CentroidLat = Latitude,
                    CentroidLon = Longitude
                });
            }
        }

        /// <summary>
        /// Loads the benchmarks
        /// </summary>
        private static void LoadBenchmarks
            (
            SqliteConnection Connection,
            AgFieldData Data
            )
        {
            Read(Connection, "SELECT Latitude, Longitude, Name, ElevationM FROM Benchmarks ORDER BY BenchMarkID", Row =>
                Data.Benchmarks.Add(new Benchmark(Row.GetDouble(0), Row.GetDouble(1), Row.GetString(2), Row.GetDouble(3))));
        }

        /// <summary>
        /// Loads the arrows that show which way to haul
        /// </summary>
        private static void LoadHaulArrows
            (
            SqliteConnection Connection,
            AgFieldData Data
            )
        {
            Read(Connection, "SELECT Latitude, Longitude, Heading FROM HaulArrows ORDER BY ArrowID", Row =>
                Data.HaulArrows.Add(new HaulDirection(Row.GetDouble(0), Row.GetDouble(1), Row.GetDouble(2))));
        }

        /// <summary>
        /// Loads the hauls without their routes
        /// </summary>
        private static void LoadHauls
            (
            SqliteConnection Connection,
            AgFieldData Data
            )
        {
            const string SQL =
                "SELECT HaulPath, BladeDepthMm, CutStartBinX, CutStartBinY, " +
                "CutStartEastingM, CutStartNorthingM, CutEndEastingM, CutEndNorthingM, " +
                "FillStartEastingM, FillStartNorthingM, FillEndEastingM, FillEndNorthingM, " +
                "LoadBcy, HaulDistanceM, RouteTimeSeconds, TotalCutBcyBefore, TotalFillBcyBefore " +
                "FROM HaulRoutes ORDER BY HaulPath";

            Read(Connection, SQL, Row => Data.Hauls.Add(new AgFieldHaul
            {
                Number = Row.GetInt32(0),
                BladeDepthMm = Row.GetDouble(1),
                CutStartBinX = Row.GetInt32(2),
                CutStartBinY = Row.GetInt32(3),
                CutStart = new PointD(Row.GetDouble(4), Row.GetDouble(5)),
                CutEnd = new PointD(Row.GetDouble(6), Row.GetDouble(7)),
                FillStart = new PointD(Row.GetDouble(8), Row.GetDouble(9)),
                FillEnd = new PointD(Row.GetDouble(10), Row.GetDouble(11)),
                LoadBCY = Row.GetDouble(12),
                DistanceM = Row.GetDouble(13),
                TimeSeconds = Row.GetDouble(14),
                CutBeforeBCY = Row.GetDouble(15),
                FillBeforeCY = Row.GetDouble(16)
            }));
        }

        /// <summary>
        /// Loads the routes of the hauls
        /// </summary>
        private static void LoadHaulPoints
            (
            SqliteConnection Connection,
            AgFieldData Data
            )
        {
            const string SQL =
                "SELECT HaulPath, Seq, Action, Blade, Latitude, Longitude, EastingM, NorthingM, DepthMm, HeadingDeg " +
                "FROM HaulPaths ORDER BY HaulPath, PointNumber";

            Dictionary<int, AgFieldHaul> Hauls = IndexHauls(Data);

            Read(Connection, SQL, Row =>
            {
                if (!Hauls.TryGetValue(Row.GetInt32(0), out AgFieldHaul? Haul))
                    throw new InvalidDataException("The haul plan in the field file is incomplete. Generate the haul again in AgGrade Designer, then export.");

                Haul.Points.Add(new AgFieldHaulPoint
                {
                    Sequence = Row.GetInt32(1),
                    Action = ParseAction(Row.GetString(2)),
                    IsBladeDown = ParseBlade(Row.GetString(3)),
                    Latitude = Row.GetDouble(4),
                    Longitude = Row.GetDouble(5),
                    EastingM = Row.GetDouble(6),
                    NorthingM = Row.GetDouble(7),
                    DepthMm = Row.GetDouble(8),
                    HeadingDeg = Row.GetDouble(9)
                });
            });
        }

        /// <summary>
        /// Loads the pivot, if there is one
        /// </summary>
        private static void LoadPivot
            (
            SqliteConnection Connection,
            AgFieldData Data
            )
        {
            Read(Connection, "SELECT CenterLatitude, CenterLongitude, RadiusM FROM PivotConfig", Row =>
                Data.Pivot = new AgFieldPivot
                {
                    Center = new Coordinate(Row.GetDouble(0), Row.GetDouble(1)),
                    RadiusM = Row.GetDouble(2)
                });

            if (Data.Pivot == null) return;

            Read(Connection, "SELECT FirstRoute, LastRoute, BearingDeg, MoveDeg FROM PivotMoves ORDER BY MoveIndex", Row =>
                Data.Pivot.Moves.Add(new AgFieldPivotMove
                {
                    FirstHaul = Row.GetInt32(0),
                    LastHaul = Row.GetInt32(1),
                    BearingDeg = Row.GetDouble(2),
                    TurnDeg = Row.GetDouble(3)
                }));

            Dictionary<int, AgFieldHaul> Hauls = IndexHauls(Data);
            Read(Connection, "SELECT HaulPath, BearingDeg FROM PivotPassBearings", Row =>
            {
                if (Hauls.TryGetValue(Row.GetInt32(0), out AgFieldHaul? Haul)) Haul.PivotBearingDeg = Row.GetDouble(1);
            });
        }

        /// <summary>
        /// Loads the low spots to fill
        /// </summary>
        private static void LoadFillSpots
            (
            SqliteConnection Connection,
            AgFieldData Data
            )
        {
            Read(Connection, "SELECT SpotNumber, Latitude, Longitude, RadiusM, FillBcy, DepthMm FROM FillSpots ORDER BY SpotNumber", Row =>
                Data.FillSpots.Add(new AgFieldFillSpot
                {
                    Number = Row.GetInt32(0),
                    Location = new Coordinate(Row.GetDouble(1), Row.GetDouble(2)),
                    RadiusM = Row.GetDouble(3),
                    FillBCY = Row.GetDouble(4),
                    DepthMm = Row.GetDouble(5)
                }));
        }

        /// <summary>
        /// Loads the areas to stay out of. The tables have the name that Designer first gave to exclusions
        /// </summary>
        private static void LoadExclusions
            (
            SqliteConnection Connection,
            AgFieldData Data
            )
        {
            Dictionary<int, AgFieldExclusion> Exclusions = new Dictionary<int, AgFieldExclusion>();
            Read(Connection, "SELECT ObstructionID, Name FROM Obstructions ORDER BY ObstructionID", Row =>
            {
                AgFieldExclusion Exclusion = new AgFieldExclusion { Name = Row.GetString(1) };
                Exclusions.Add(Row.GetInt32(0), Exclusion);
                Data.Exclusions.Add(Exclusion);
            });

            Read(Connection, "SELECT ObstructionID, Latitude, Longitude FROM ObstructionVertices ORDER BY ObstructionID, PointNumber", Row =>
            {
                if (!Exclusions.TryGetValue(Row.GetInt32(0), out AgFieldExclusion? Exclusion))
                    throw new InvalidDataException("The exclusions in the field file are incomplete. Export it again from AgGrade Designer.");
                Exclusion.Corners.Add(new Coordinate(Row.GetDouble(1), Row.GetDouble(2)));
            });
        }

        /// <summary>
        /// Gets the hauls by number
        /// </summary>
        private static Dictionary<int, AgFieldHaul> IndexHauls
            (
            AgFieldData Data
            )
        {
            Dictionary<int, AgFieldHaul> Hauls = new Dictionary<int, AgFieldHaul>(Data.Hauls.Count);
            foreach (AgFieldHaul Haul in Data.Hauls) Hauls.Add(Haul.Number, Haul);
            return Hauls;
        }

        /// <summary>
        /// Converts the name of an action
        /// </summary>
        private static HaulActions ParseAction
            (
            string Text
            )
        {
            return Text switch
            {
                "START" => HaulActions.Start,
                "RETURN" => HaulActions.Return,
                "CUT" => HaulActions.Cut,
                "HAUL" => HaulActions.Haul,
                "FILL" => HaulActions.Fill,
                "GRADE" => HaulActions.Grade,
                "MOVE" => HaulActions.Move,
                _ => throw new InvalidDataException("The haul plan has an unknown action '" + Text + "'.")
            };
        }

        /// <summary>
        /// Converts the state of the blade
        /// </summary>
        /// <returns>true if the blade is down</returns>
        private static bool ParseBlade
            (
            string Text
            )
        {
            return Text switch
            {
                "DOWN" => true,
                "UP" => false,
                _ => throw new InvalidDataException("The haul plan has an unknown blade state '" + Text + "'.")
            };
        }

        /// <summary>
        /// Performs an action for every row of a query
        /// </summary>
        private static void Read
            (
            SqliteConnection Connection,
            string Sql,
            Action<SqliteDataReader> OnRow
            )
        {
            using SqliteCommand Command = Connection.CreateCommand();
            Command.CommandText = Sql;
            using SqliteDataReader Reader = Command.ExecuteReader();
            while (Reader.Read()) OnRow(Reader);
        }
    }
}
