using AgGrade.Controller;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AgGrade.Data
{
    /// <summary>
    /// Draws the map. The field, satellite images and overlays are drawn by MapRasterizer,
    /// then everything else is drawn on top of them
    /// </summary>
    public sealed class MapGenerator : IDisposable
    {
        private const int PROJECTED_PATH_LENGTH_M = 80;

        /// <summary>Smallest size to draw the tractor symbol</summary>
        private const int MIN_TRACTOR_WIDTH_PX = 16;

        /// <summary>
        /// Supported tractor colors
        /// </summary>
        public enum TractorColors
        {
            Red,
            Green,
            Blue,
            Yellow
        }

        public enum TractorStyles
        {
            Arrow,
            Dot
        }

        public enum MapTypes
        {
            Elevation,
            CutFill,
            Completion
        }

        /// <summary>
        /// Offset of tractor Y position from top of screen in range 0 -> 10 where 5 is middle of screen and 10 is the bottom
        /// </summary>
        public int TractorYOffset = 7;

        /// <summary>
        /// Called on a background thread when something that was being loaded or calculated is ready to be drawn
        /// </summary>
        public event Action? OnContentReady;

        // leave a processor free so controlling the blades is not held up by drawing
        private readonly ParallelOptions DrawOptions = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) };

        private readonly FieldLayer FieldColors = new FieldLayer();
        private BruTileBasemapLayer? BasemapLayer;

        // calculated in the background, null when there is nothing to show
        private volatile MapOverlay? SurfaceFlow;
        private volatile MapOverlay? Ponding;

        // goes up each time a calculation is started, so results from older ones can be ignored
        private int SurfaceFlowRequest;
        private int PondingRequest;

        // symbols are kept because getting them from the resources is slow
        private Bitmap? TractorSymbol;
        private TractorColors TractorSymbolColor;
        private Bitmap? NoLocationSymbol;

        // haul arrows and where they are, so the locations only have to be converted once
        private Coordinate[] HaulArrowLocations = new Coordinate[0];
        private PointD[] HaulArrowPositions = new PointD[0];

        /// <summary>
        /// Calculates the scale factor (pixels per meter) to fit the entire map inside the image
        /// Takes into account that the field may be wider than it is tall, or taller than it is wide
        /// </summary>
        /// <param name="Field">The field to fit</param>
        /// <param name="ImageWidthpx">Width of the image in pixels</param>
        /// <param name="ImageHeightpx">Height of the image in pixels</param>
        /// <param name="TractorHeading">The tractor heading in degrees</param>
        /// <returns>Scale factor in pixels per meter that will fit the map in the image</returns>
        public static double CalculateScaleFactorToFit
            (
            Field Field,
            int ImageWidthpx,
            int ImageHeightpx,
            double TractorHeading
            )
        {
            if (ImageWidthpx <= 0 || ImageHeightpx <= 0)
            {
                throw new ArgumentException("Image dimensions must be greater than zero");
            }

            if (Field != null)
            {
                // Calculate field dimensions in meters
                double MapWidthM = Field.FieldMaxX - Field.FieldMinX;
                double MapHeightM = Field.FieldMaxY - Field.FieldMinY;

                if (MapWidthM <= 0 || MapHeightM <= 0)
                {
                    throw new ArgumentException("Field dimensions must be greater than zero");
                }

                PointD RotatedSizeM = GetRotatedSizeD(MapWidthM, MapHeightM, TractorHeading);

                // Calculate scale factors for both dimensions
                // Use the smaller scale factor to ensure the map fits in both dimensions
                double ScaleFactorX = ImageWidthpx / RotatedSizeM.X;
                double ScaleFactorY = ImageHeightpx / RotatedSizeM.Y;

                // Return the smaller scale factor to ensure the entire map fits
                return Math.Min(ScaleFactorX, ScaleFactorY);
            }

            return 1;
        }

        /// <summary>
        /// Draws the map
        /// </summary>
        /// <param name="Target">Frame to draw on, everything on it is replaced</param>
        /// <param name="Scene">What to draw</param>
        public void Generate
            (
            MapFrame Target,
            MapScene Scene
            )
        {
            if (!Scene.TractorFix.IsValid)
            {
                DrawNoLocation(Target);
                return;
            }

            MapView View = new MapView(
                Target.Width,
                Target.Height,
                Target.Width / 2,
                (int)(Target.Height * TractorYOffset / 10.0),
                Scene.TractorFix.Latitude,
                Scene.TractorFix.Longitude,
                Scene.TractorFix.Vector.TrackTrueDeg,
                Scene.ScaleFactor);

            Field? Source = Scene.Field;
            if ((Source != null) && ((Source.BinGrid == null) || (Source.Bins.Count == 0))) Source = null;
            if (Source != null) FieldColors.Update(Source, Scene.MapType, DrawOptions);

            MapRasterizer.Draw(Target, View, MapColors.ToPixel(MapColors.Background), GetBasemap(Scene, View), Source, FieldColors, GetOverlays(Scene), DrawOptions);
            if (Scene.Survey != null) DrawSurvey(Target, View, Scene.Survey, Scene.ShowSurveyCoverage);

            using (Graphics g = Graphics.FromImage(Target.Image))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

                if (Scene.ShowBenchmarks) DrawBenchmarks(g, View, Scene);
                if (Scene.ShowHaulArrows && (Scene.Field != null)) DrawHaulArrows(g, View, Scene.Field);
                DrawHaulPath(g, View, Scene.HaulPath);
                DrawProjectedPath(g, View, Scene.TractorFix);
                if (Scene.Survey == null) DrawScrapers(g, View, Scene);
                DrawTractor(g, View, Scene);
            }
        }

        /// <summary>
        /// Draws a symbol to show that there is no location
        /// </summary>
        /// <param name="Target">Frame to draw on</param>
        private void DrawNoLocation
            (
            MapFrame Target
            )
        {
            const int MARGIN_PX = 100;

            NoLocationSymbol ??= Properties.Resources.nolocation_800px;

            int Width = NoLocationSymbol.Width;
            int Height = NoLocationSymbol.Height;
            if (Target.Width < Width)
            {
                Width = Math.Max(1, Target.Width - MARGIN_PX);
                Height = Width * NoLocationSymbol.Height / NoLocationSymbol.Width;
            }

            using (Graphics g = Graphics.FromImage(Target.Image))
            {
                g.Clear(MapColors.Background);
                g.DrawImage(NoLocationSymbol, (Target.Width / 2) - (Width / 2), (Target.Height / 2) - (Height / 2), Width, Height);
            }
        }

        /// <summary>
        /// Gets the satellite images to draw
        /// </summary>
        /// <param name="Scene">What to draw</param>
        /// <param name="View">Position of the map on the screen</param>
        /// <returns>Images or null for none</returns>
        private BasemapPatch? GetBasemap
            (
            MapScene Scene,
            MapView View
            )
        {
            if (!Scene.ShowSatelliteBasemap)
            {
                BasemapLayer?.Dispose();
                BasemapLayer = null;
                return null;
            }

            if (BasemapLayer == null)
            {
                BasemapLayer = new BruTileBasemapLayer();
                BasemapLayer.OnTileLoaded += () => { OnContentReady?.Invoke(); };
            }

            try
            {
                return BasemapLayer.GetPatch(View, BruTileBasemapLayer.BasemapProviders.SatelliteEsri, Scene.BasemapDataFolder);
            }
            catch
            {
                // the satellite images are optional so they must never stop the rest of the map from being drawn
                return null;
            }
        }

        /// <summary>
        /// Gets the overlays to draw
        /// </summary>
        /// <param name="Scene">What to draw</param>
        /// <returns>Overlays in the order to draw them</returns>
        private List<MapOverlay> GetOverlays
            (
            MapScene Scene
            )
        {
            List<MapOverlay> Overlays = new List<MapOverlay>();

            // a field can be changed while an overlay for the old one is still here
            MapOverlay? FlowOverlay = SurfaceFlow;
            if (Scene.ShowSurfaceFlow && (FlowOverlay != null) && (FlowOverlay.Owner == Scene.Field)) Overlays.Add(FlowOverlay);

            MapOverlay? PondingOverlay = Ponding;
            if (Scene.ShowPonding && (PondingOverlay != null) && (PondingOverlay.Owner == Scene.Field)) Overlays.Add(PondingOverlay);

            return Overlays;
        }

        /// <summary>
        /// Draws the points in a survey
        /// </summary>
        /// <param name="Target">Frame to draw on</param>
        /// <param name="View">Position of the map on the screen</param>
        /// <param name="Source">Survey to draw</param>
        /// <param name="ShowCoverage">true to show the area covered by each point</param>
        private void DrawSurvey
            (
            MapFrame Target,
            MapView View,
            Survey Source,
            bool ShowCoverage
            )
        {
            const double POINT_WIDTH_M = 1.2;
            const double COVERAGE_WIDTH_M = 6.0;
            const float MIN_POINT_WIDTH_PX = 2F;

            List<TopologyPoint> InteriorPoints;
            List<TopologyPoint> BoundaryPoints;
            lock (Source.PointsLock)
            {
                InteriorPoints = Source.InteriorPoints.ToList();
                BoundaryPoints = Source.BoundaryPoints.ToList();
            }

            bool HasRange = TryGetSurveyElevationRange(InteriorPoints, BoundaryPoints, out double Lowest, out double Highest);
            float PointRadius = Math.Max(MIN_POINT_WIDTH_PX, (float)(POINT_WIDTH_M * View.ScaleFactor)) / 2;
            float CoverageRadius = (float)(COVERAGE_WIDTH_M * View.ScaleFactor) / 2;
            PointPainter Painter = new PointPainter();

            void AddPoints(List<TopologyPoint> Points, bool WithCoverage)
            {
                float VisibleRadius = (WithCoverage ? Math.Max(PointRadius, CoverageRadius) : PointRadius) + 1;

                foreach (TopologyPoint Point in Points)
                {
                    PointF Position = View.ToScreen(new Coordinate(Point.Latitude, Point.Longitude));
                    if (!View.IsVisible(Position, VisibleRadius)) continue;

                    if (WithCoverage) Painter.AddCircle(Position, CoverageRadius, Color.Gray);

                    int Band = HasRange ? GetCutFillBandIndexForSurveyElevation(Point.ExistingElevation, Lowest, Highest) : MapColors.CutFillBands.Length / 2;
                    Painter.AddDot(Position, PointRadius, MapColors.CutFillBands[Band]);
                }
            }

            AddPoints(InteriorPoints, ShowCoverage);
            AddPoints(BoundaryPoints, false);
            Painter.Draw(Target, DrawOptions);
        }

        /// <summary>
        /// Draws the benchmarks for the field or survey
        /// </summary>
        /// <param name="g">Surface to draw on</param>
        /// <param name="View">Position of the map on the screen</param>
        /// <param name="Scene">What to draw</param>
        private static void DrawBenchmarks
            (
            Graphics g,
            MapView View,
            MapScene Scene
            )
        {
            const float MAX_NAME_WIDTH_PX = 500F;

            List<Benchmark> Benchmarks = new List<Benchmark>();
            if (Scene.Field != null)
            {
                Benchmarks = Scene.Field.Benchmarks.ToList();
            }
            else if (Scene.Survey != null)
            {
                lock (Scene.Survey.PointsLock)
                {
                    Benchmarks = Scene.Survey.Benchmarks.ToList();
                }
            }

            using Font NameFont = new Font("Arial", 14, FontStyle.Regular, GraphicsUnit.Pixel);

            foreach (Benchmark CurrentBenchmark in Benchmarks)
            {
                PointF Position = View.ToScreen(CurrentBenchmark.Location);
                if (!View.IsVisible(Position, MAX_NAME_WIDTH_PX)) continue;

                g.FillPolygon(Brushes.Gray, new PointF[] { new PointF(Position.X - 10, Position.Y + 10), new PointF(Position.X + 10, Position.Y + 10), new PointF(Position.X, Position.Y - 10) });
                g.FillPolygon(Brushes.Orange, new PointF[] { new PointF(Position.X - 9, Position.Y + 9), new PointF(Position.X + 9, Position.Y + 9), new PointF(Position.X, Position.Y - 9) });
                g.DrawString(CurrentBenchmark.Name, NameFont, Brushes.Black, Position.X + 12, Position.Y - 6);
            }
        }

        /// <summary>
        /// Draws the arrows that show which way to haul
        /// </summary>
        /// <param name="g">Surface to draw on</param>
        /// <param name="View">Position of the map on the screen</param>
        /// <param name="Source">Field containing the arrows</param>
        private void DrawHaulArrows
            (
            Graphics g,
            MapView View,
            Field Source
            )
        {
            // length of the line in front of an arrow, relative to the size of the arrow
            const double LINE_LENGTH = 40 / 13.0;

            List<HaulDirection> Directions = Source.HaulDirections;
            if (HaulArrowLocations.Length != Directions.Count)
            {
                HaulArrowLocations = new Coordinate[Directions.Count];
                HaulArrowPositions = new PointD[Directions.Count];
            }

            using Pen ArrowPen = new Pen(Color.FromArgb(0x80, 0x00, 0x00, 0x00), 2);
            using Pen LinePen = new Pen(Color.FromArgb(0x80, 0x50, 0x50, 0x50), 2);
            double Size = View.ScaleFactor;
            float Radius = (float)(Size * (1 + LINE_LENGTH)) + 2;

            for (int Index = 0; Index < HaulArrowLocations.Length; Index++)
            {
                // calibrating a field gives the arrows new locations
                Coordinate Location = Directions[Index].Location;
                if (HaulArrowLocations[Index] != Location)
                {
                    UTM.UTMCoordinate Position = UTM.FromLatLon(Location.Latitude, Location.Longitude);
                    HaulArrowPositions[Index] = new PointD(Position.Easting, Position.Northing);
                    HaulArrowLocations[Index] = Location;
                }

                PointF Center = View.ToScreen(HaulArrowPositions[Index].X, HaulArrowPositions[Index].Y);
                if (!View.IsVisible(Center, Radius)) continue;

                double DirectionDeg = Directions[Index].DirectionDeg - View.HeadingDeg;
                PointF[] Vertices = ArrowOutlineTriangle(Center.X, Center.Y, DirectionDeg, Size);
                g.DrawPolygon(ArrowPen, Vertices);

                (double DirectionX, double DirectionY) = DirectionDegreesToVector(DirectionDeg);
                PointF LineEnd = new PointF(Vertices[0].X + (float)(LINE_LENGTH * Size * DirectionX), Vertices[0].Y + (float)(LINE_LENGTH * Size * DirectionY));
                g.DrawLine(LinePen, Vertices[0], LineEnd);
            }
        }

        /// <summary>
        /// Draws the current haul path
        /// </summary>
        /// <param name="g">Surface to draw on</param>
        /// <param name="View">Position of the map on the screen</param>
        /// <param name="haulPoints">Points on the path, empty for no path</param>
        private static void DrawHaulPath
            (
            Graphics g,
            MapView View,
            List<Coordinate> haulPoints
            )
        {
            if (haulPoints.Count == 0) return;

            using Pen HaulPathPen = new Pen(Color.FromArgb(0xA0, 0x00, 0x00, 0x00), 4);
            List<PointF> haulPixelPoints = haulPoints.Select(View.ToScreen).ToList();

            for (int i = 1; i < haulPixelPoints.Count; i++)
            {
                g.DrawLine(HaulPathPen, haulPixelPoints[i - 1].X, haulPixelPoints[i - 1].Y, haulPixelPoints[i].X, haulPixelPoints[i].Y);
            }

            if (haulPoints.Count > 1)
            {
                // Arrow geometry and spacing in real-world feet.
                const double FEET_TO_METERS = 0.3048;
                double arrowLengthM = 20.0 * FEET_TO_METERS;
                double arrowWidthM = 10.0 * FEET_TO_METERS;
                double arrowSpacingM = 70.0 * FEET_TO_METERS;

                List<double> cumulativeDistanceM = new List<double>(haulPoints.Count) { 0.0 };
                for (int i = 1; i < haulPoints.Count; i++)
                {
                    double segmentDistanceM = Haversine.Distance(
                        haulPoints[i - 1].Latitude,
                        haulPoints[i - 1].Longitude,
                        haulPoints[i].Latitude,
                        haulPoints[i].Longitude);
                    cumulativeDistanceM.Add(cumulativeDistanceM[i - 1] + segmentDistanceM);
                }

                double totalDistanceM = cumulativeDistanceM[haulPoints.Count - 1];
                List<double> arrowDistancesM = new List<double>();
                for (double d = totalDistanceM; d >= 0.0; d -= arrowSpacingM)
                {
                    arrowDistancesM.Add(d);
                }
                if (arrowDistancesM.Count == 0)
                {
                    arrowDistancesM.Add(totalDistanceM);
                }

                float arrowLengthPx = (float)(arrowLengthM * View.ScaleFactor);
                float arrowHalfWidthPx = (float)(arrowWidthM * View.ScaleFactor / 2.0);

                using (SolidBrush arrowBrush = new SolidBrush(HaulPathPen.Color))
                {
                    foreach (double arrowDistanceM in arrowDistancesM)
                    {
                        if (TryGetPathPointAndDirection(haulPixelPoints, cumulativeDistanceM, arrowDistanceM, out PointF tip, out PointF direction))
                        {
                            DrawArrowhead(g, arrowBrush, tip, direction, arrowLengthPx, arrowHalfWidthPx);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Draws a line to show where the tractor is heading
        /// </summary>
        /// <param name="g">Surface to draw on</param>
        /// <param name="View">Position of the map on the screen</param>
        /// <param name="TractorFix">Current location of the tractor</param>
        private static void DrawProjectedPath
            (
            Graphics g,
            MapView View,
            GNSSFix TractorFix
            )
        {
            double Latitude = TractorFix.Latitude;
            double Longitude = TractorFix.Longitude;
            Haversine.MoveDistanceBearing(ref Latitude, ref Longitude, View.HeadingDeg, PROJECTED_PATH_LENGTH_M);

            using Pen PathPen = new Pen(Color.FromArgb(0x80, 0x00, 0x00, 0x00), 2);
            PathPen.DashPattern = new float[] { 4, 4 };
            g.DrawLine(PathPen, new PointF(View.TractorXpx, View.TractorYpx), View.ToScreen(new Coordinate(Latitude, Longitude)));
        }

        /// <summary>
        /// Draws the scrapers and the connections between them
        /// </summary>
        /// <param name="g">Surface to draw on</param>
        /// <param name="View">Position of the map on the screen</param>
        /// <param name="Scene">What to draw</param>
        private static void DrawScrapers
            (
            Graphics g,
            MapView View,
            MapScene Scene
            )
        {
            // the rear scraper is pulled by the front one. A scraper without a location yet cannot be drawn
            bool ShowFront = Scene.EquipmentSettings.FrontPan.Equipped && (Scene.FrontScraperFix.LastFixTime != null);
            bool ShowRear = Scene.EquipmentSettings.RearPan.Equipped && (Scene.RearScraperFix.LastFixTime != null);
            if (!ShowFront) return;

            PointF Front = View.ToScreen(new Coordinate(Scene.FrontScraperFix.Latitude, Scene.FrontScraperFix.Longitude));
            using Pen ConnectorPen = new Pen(Color.Black, 2);
            g.DrawLine(ConnectorPen, new PointF(View.TractorXpx, View.TractorYpx), Front);

            if (ShowRear)
            {
                PointF Rear = View.ToScreen(new Coordinate(Scene.RearScraperFix.Latitude, Scene.RearScraperFix.Longitude));
                g.DrawLine(ConnectorPen, Front, Rear);
            }

            DrawBlade(g, View, Scene.FrontScraperFix, Scene.EquipmentSettings.FrontPan.WidthMm);
            if (ShowRear)
            {
                DrawBlade(g, View, Scene.RearScraperFix, Scene.EquipmentSettings.RearPan.WidthMm);
            }
        }

        /// <summary>
        /// Draws the blade of a scraper
        /// </summary>
        /// <param name="g">Surface to draw on</param>
        /// <param name="View">Position of the map on the screen</param>
        /// <param name="Fix">Location of the center of the blade</param>
        /// <param name="WidthMm">Width of the blade in millimeters</param>
        private static void DrawBlade
            (
            Graphics g,
            MapView View,
            GNSSFix Fix,
            double WidthMm
            )
        {
            double HalfWidthM = WidthMm / 1000.0 / 2.0;
            double AcrossDeg = (Fix.Vector.TrackTrueDeg + 90) % 360;

            double Latitude = Fix.Latitude;
            double Longitude = Fix.Longitude;
            Haversine.MoveDistanceBearing(ref Latitude, ref Longitude, AcrossDeg, HalfWidthM);
            PointF EndA = View.ToScreen(new Coordinate(Latitude, Longitude));

            Latitude = Fix.Latitude;
            Longitude = Fix.Longitude;
            Haversine.MoveDistanceBearing(ref Latitude, ref Longitude, AcrossDeg, -HalfWidthM);
            PointF EndB = View.ToScreen(new Coordinate(Latitude, Longitude));

            using Pen OutlinePen = new Pen(Color.Black, 8);
            using Pen BladePen = new Pen(MapColors.TractorYellow, 4);
            g.DrawLine(OutlinePen, EndA, EndB);
            g.DrawLine(BladePen, EndA, EndB);
        }

        /// <summary>
        /// Draws the tractor
        /// </summary>
        /// <param name="g">Surface to draw on</param>
        /// <param name="View">Position of the map on the screen</param>
        /// <param name="Scene">What to draw</param>
        private void DrawTractor
            (
            Graphics g,
            MapView View,
            MapScene Scene
            )
        {
            if (Scene.TractorStyle == TractorStyles.Dot)
            {
                Color DotColor;
                switch (Scene.TractorColor)
                {
                    default:
                    case TractorColors.Green: DotColor = MapColors.TractorGreen; break;
                    case TractorColors.Red: DotColor = MapColors.TractorRed; break;
                    case TractorColors.Blue: DotColor = MapColors.TractorBlue; break;
                    case TractorColors.Yellow: DotColor = MapColors.TractorYellow; break;
                }

                using SolidBrush DotBrush = new SolidBrush(DotColor);
                g.FillEllipse(DotBrush, View.TractorXpx - 10, View.TractorYpx - 10, 20, 20);
                return;
            }

            if ((TractorSymbol == null) || (TractorSymbolColor != Scene.TractorColor))
            {
                TractorSymbol?.Dispose();
                TractorSymbolColor = Scene.TractorColor;
                switch (TractorSymbolColor)
                {
                    default:
                    case TractorColors.Green: TractorSymbol = Properties.Resources.navarrow_green_256px; break;
                    case TractorColors.Red: TractorSymbol = Properties.Resources.navarrow_red_256px; break;
                    case TractorColors.Blue: TractorSymbol = Properties.Resources.navarrow_blue_256px; break;
                    case TractorColors.Yellow: TractorSymbol = Properties.Resources.navarrow_yellow_256px; break;
                }
            }

            // scale tractor so the width of the symbol matches the tractor width
            int Width = Math.Max(MIN_TRACTOR_WIDTH_PX, (int)(Scene.EquipmentSettings.TractorWidthMm / 1000.0 * View.ScaleFactor));
            g.DrawImage(TractorSymbol, View.TractorXpx - (Width / 2), View.TractorYpx - (Width / 2), Width, Width);
        }

        /// <summary>Convert direction (0 = North/up) to unit (dx, dy) in image coords (y down).</summary>
        private static (double dx, double dy) DirectionDegreesToVector(double degrees)
        {
            double rad = degrees * Math.PI / 180.0;
            double dx = Math.Sin(rad);
            double dy = -Math.Cos(rad);
            return (dx, dy);
        }

        /// <summary>
        /// Gets a point and direction vector at a distance along a polyline.
        /// </summary>
        private static bool TryGetPathPointAndDirection
            (
            List<PointF> polylinePoints,
            List<double> cumulativeDistanceM,
            double targetDistanceM,
            out PointF point,
            out PointF direction
            )
        {
            point = PointF.Empty;
            direction = PointF.Empty;

            if (polylinePoints == null || cumulativeDistanceM == null || polylinePoints.Count < 2 || cumulativeDistanceM.Count != polylinePoints.Count)
            {
                return false;
            }

            int segmentIndex = -1;
            for (int i = 1; i < cumulativeDistanceM.Count; i++)
            {
                if (targetDistanceM <= cumulativeDistanceM[i])
                {
                    segmentIndex = i;
                    break;
                }
            }

            if (segmentIndex < 0)
            {
                segmentIndex = cumulativeDistanceM.Count - 1;
                targetDistanceM = cumulativeDistanceM[segmentIndex];
            }

            PointF start = polylinePoints[segmentIndex - 1];
            PointF end = polylinePoints[segmentIndex];
            double startDistanceM = cumulativeDistanceM[segmentIndex - 1];
            double segmentDistanceM = cumulativeDistanceM[segmentIndex] - startDistanceM;

            double t = (segmentDistanceM > 1e-9) ? ((targetDistanceM - startDistanceM) / segmentDistanceM) : 1.0;
            if (t < 0.0) t = 0.0;
            if (t > 1.0) t = 1.0;

            float px = (float)(start.X + (end.X - start.X) * t);
            float py = (float)(start.Y + (end.Y - start.Y) * t);
            point = new PointF(px, py);

            float dx = end.X - start.X;
            float dy = end.Y - start.Y;
            float length = (float)Math.Sqrt(dx * dx + dy * dy);
            if (length <= 0.001f)
            {
                return false;
            }

            direction = new PointF(dx / length, dy / length);
            return true;
        }

        /// <summary>
        /// Draws a filled arrowhead at the given tip using unit direction vector.
        /// </summary>
        private static void DrawArrowhead
            (
            Graphics g,
            Brush brush,
            PointF tip,
            PointF directionUnit,
            float lengthPx,
            float halfWidthPx
            )
        {
            PointF baseCenter = new PointF(
                tip.X - directionUnit.X * lengthPx,
                tip.Y - directionUnit.Y * lengthPx);

            PointF perp = new PointF(-directionUnit.Y, directionUnit.X);
            PointF left = new PointF(
                baseCenter.X + perp.X * halfWidthPx,
                baseCenter.Y + perp.Y * halfWidthPx);
            PointF right = new PointF(
                baseCenter.X - perp.X * halfWidthPx,
                baseCenter.Y - perp.Y * halfWidthPx);

            g.FillPolygon(brush, new[] { tip, left, right });
        }

        /// <summary>
        /// Calculates the surface water flow in the background. The result is drawn when it is ready
        /// </summary>
        /// <param name="Source">Field to use or null for no field</param>
        /// <param name="ElevationType">Elevation type to use</param>
        /// <param name="Opacity">Opacity to use</param>
        public void CalculateSurfaceFlow
            (
            Field? Source,
            FlowMapGenerator.ElevationTypes ElevationType,
            int Opacity = 50
            )
        {
            int Request = Interlocked.Increment(ref SurfaceFlowRequest);
            SurfaceFlow = null;
            if (Source == null) return;

            Task.Run(() =>
            {
                MapOverlay? Result = CreateSurfaceFlow(Source, ElevationType, Opacity);

                if (Request == Volatile.Read(ref SurfaceFlowRequest))
                {
                    SurfaceFlow = Result;
                    OnContentReady?.Invoke();
                }
            });
        }

        /// <summary>
        /// Calculates the surface water flow
        /// </summary>
        /// <param name="Source">Field to use</param>
        /// <param name="ElevationType">Elevation type to use</param>
        /// <param name="Opacity">Opacity to use</param>
        /// <returns>Overlay to draw or null if it could not be calculated</returns>
        private static MapOverlay? CreateSurfaceFlow
            (
            Field Source,
            FlowMapGenerator.ElevationTypes ElevationType,
            int Opacity
            )
        {
            string BaseName = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            string TempDEM = BaseName + "-dem.tiff";
            string TempFlowDEM = BaseName + "-flow.tiff";
            string TempPNG = BaseName + ".png";

            try
            {
                FlowMapGenerator FlowGen = new FlowMapGenerator();
                Source.GenerateElevationDEM(ElevationType, TempDEM, out Coordinate SouthWest, out Coordinate NorthEast, true);
                FlowGen.GenerateFlowDEM(TempDEM, TempFlowDEM);
                FlowGen.ConvertFlowDEMtoPNG(TempFlowDEM, TempPNG, true, Opacity);

                return new MapOverlay(Source, TempPNG, SouthWest, NorthEast);
            }
            catch
            {
                return null;
            }
            finally
            {
                DeleteFile(TempPNG);
                DeleteFile(TempFlowDEM);
                DeleteFile(TempDEM);
            }
        }

        /// <summary>
        /// Calculates the ponding in the background (SCS runoff + D8 + fill-spill). Uses Curve Number and rainfall event depth.
        /// The result is drawn when it is ready
        /// </summary>
        /// <param name="Source">Field to use or null for no field</param>
        /// <param name="ElevationType">Elevation type to use</param>
        /// <param name="CurveNumber">SCS Curve Number (e.g. 78, 85)</param>
        /// <param name="RainfallMm">Event rainfall depth in mm</param>
        /// <param name="Opacity">PNG transparency: 0=fully opaque, 100=white fully transparent</param>
        public void CalculatePonding
            (
            Field? Source,
            FlowMapGenerator.ElevationTypes ElevationType,
            double CurveNumber,
            double RainfallMm,
            int Opacity = 50
            )
        {
            int Request = Interlocked.Increment(ref PondingRequest);
            Ponding = null;
            if (Source == null) return;

            Task.Run(() =>
            {
                MapOverlay? Result = CreatePonding(Source, ElevationType, CurveNumber, RainfallMm, Opacity);

                if (Request == Volatile.Read(ref PondingRequest))
                {
                    Ponding = Result;
                    OnContentReady?.Invoke();
                }
            });
        }

        /// <summary>
        /// Calculates the ponding
        /// </summary>
        /// <param name="Source">Field to use</param>
        /// <param name="ElevationType">Elevation type to use</param>
        /// <param name="CurveNumber">SCS Curve Number (e.g. 78, 85)</param>
        /// <param name="RainfallMm">Event rainfall depth in mm</param>
        /// <param name="Opacity">PNG transparency: 0=fully opaque, 100=white fully transparent</param>
        /// <returns>Overlay to draw or null if it could not be calculated</returns>
        private static MapOverlay? CreatePonding
            (
            Field Source,
            FlowMapGenerator.ElevationTypes ElevationType,
            double CurveNumber,
            double RainfallMm,
            int Opacity
            )
        {
            string TempPNG = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".png");

            try
            {
                PondingMapGenerator PondGen = new PondingMapGenerator();
                PondGen.GeneratePondingPNG(Source, ElevationType, TempPNG, out Coordinate SouthWest, out Coordinate NorthEast,
                    RainfallMm, CurveNumber, Opacity, false);

                return new MapOverlay(Source, TempPNG, SouthWest, NorthEast);
            }
            catch
            {
                return null;
            }
            finally
            {
                DeleteFile(TempPNG);
            }
        }

        /// <summary>
        /// Deletes a temporary file if it exists
        /// </summary>
        /// <param name="FileName">Path and name of file</param>
        private static void DeleteFile
            (
            string FileName
            )
        {
            try
            {
                File.Delete(FileName);
            }
            catch
            {
                // it is only a temporary file, so it does not matter if it is left behind
            }
        }

        /// <summary>
        /// Returns three vertices for an arrow outline triangle
        /// Tip points in directionDegrees (0 = North/up). Scale is distance from center to tip in pixels.
        /// </summary>
        /// <param name="centerX">Center X in pixel coordinates.</param>
        /// <param name="centerY">Center Y in pixel coordinates.</param>
        /// <param name="directionDegrees">Compass direction in degrees (0 = North).</param>
        /// <param name="scale">Distance from center to tip in pixels.</param>
        /// <param name="baseFraction">How far back the base is from center (relative to scale).</param>
        /// <param name="baseWidthFraction">Half-width of base relative to scale.</param>
        private static PointF[] ArrowOutlineTriangle
            (
            double centerX,
            double centerY,
            double directionDegrees,
            double scale,
            double baseFraction = 0.6,
            double baseWidthFraction = 0.5
            )
        {
            (double dx, double dy) = DirectionDegreesToVector(directionDegrees);

            double tipX = centerX + scale * dx;
            double tipY = centerY + scale * dy;
            double backX = centerX - scale * baseFraction * dx;
            double backY = centerY - scale * baseFraction * dy;
            double half = scale * baseWidthFraction;
            double leftX = backX - half * dy;
            double leftY = backY + half * dx;
            double rightX = backX + half * dy;
            double rightY = backY - half * dx;

            return new PointF[]
            {
                new PointF((float)tipX, (float)tipY),
                new PointF((float)leftX, (float)leftY),
                new PointF((float)rightX, (float)rightY)
            };
        }

        /// <summary>
        /// Gets the size of an image after rotation
        /// </summary>
        /// <param name="Width">Width of image</param>
        /// <param name="Height">Height of image</param>
        /// <param name="Angle">Angle of rotation in degrees</param>
        /// <returns>New image size to completely hold image</returns>
        private static PointD GetRotatedSizeD
            (
            double Width,
            double Height,
            double Angle
            )
        {
            double radians = Angle * Math.PI / 180;
            double newWidth = (int)Math.Ceiling(Math.Abs(Width * Math.Cos(radians)) + Math.Abs(Height * Math.Sin(radians)));
            double newHeight = (int)Math.Ceiling(Math.Abs(Width * Math.Sin(radians)) + Math.Abs(Height * Math.Cos(radians)));

            return new PointD(newWidth, newHeight);
        }

        private static bool TryGetSurveyElevationRange
            (
            IList<TopologyPoint> interiorPoints,
            IList<TopologyPoint> boundaryPoints,
            out double minElevation,
            out double maxElevation
            )
        {
            minElevation = double.MaxValue;
            maxElevation = double.MinValue;
            bool found = false;

            // Treat interior and boundary points as a single dataset.
            foreach (TopologyPoint point in interiorPoints)
            {
                double elevation = point.ExistingElevation;
                if (double.IsNaN(elevation) || double.IsInfinity(elevation))
                {
                    continue;
                }

                if (elevation < minElevation) minElevation = elevation;
                if (elevation > maxElevation) maxElevation = elevation;
                found = true;
            }

            foreach (TopologyPoint point in boundaryPoints)
            {
                double elevation = point.ExistingElevation;
                if (double.IsNaN(elevation) || double.IsInfinity(elevation))
                {
                    continue;
                }

                if (elevation < minElevation) minElevation = elevation;
                if (elevation > maxElevation) maxElevation = elevation;
                found = true;
            }

            if (!found)
            {
                minElevation = 0;
                maxElevation = 0;
            }

            return found;
        }

        private static int GetCutFillBandIndexForSurveyElevation(double elevation, double minElevation, double maxElevation)
        {
            if (double.IsNaN(elevation) || double.IsInfinity(elevation))
            {
                return MapColors.CutFillBands.Length / 2;
            }

            if (maxElevation <= minElevation)
            {
                return MapColors.CutFillBands.Length / 2;
            }

            double normalized = (elevation - minElevation) / (maxElevation - minElevation);
            normalized = Math.Max(0.0, Math.Min(1.0, normalized));

            int index = (int)Math.Floor(normalized * MapColors.CutFillBands.Length);
            if (index >= MapColors.CutFillBands.Length)
            {
                index = MapColors.CutFillBands.Length - 1;
            }

            return index;
        }

        /// <summary>
        /// Releases the images. Nothing can be drawn afterwards
        /// </summary>
        public void Dispose
            (
            )
        {
            // ignore any calculations that are still running
            Interlocked.Increment(ref SurfaceFlowRequest);
            Interlocked.Increment(ref PondingRequest);

            BasemapLayer?.Dispose();
            BasemapLayer = null;
            TractorSymbol?.Dispose();
            NoLocationSymbol?.Dispose();
        }
    }
}
