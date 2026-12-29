using System.Collections.Generic;

using AgGrade.Controller;

namespace AgGrade.Data
{
    /// <summary>
    /// Everything that is needed to draw one frame of the map
    /// </summary>
    public sealed class MapScene
    {
        /// <summary>Size of the map in pixels</summary>
        public int Width;
        public int Height;

        /// <summary>Zoom level in pixels per meter</summary>
        public double ScaleFactor;

        /// <summary>Field to display or null for no field</summary>
        public Field? Field;

        /// <summary>Survey to display or null for no survey</summary>
        public Survey? Survey;

        // current fixes
        public required GNSSFix TractorFix;
        public required GNSSFix FrontScraperFix;
        public required GNSSFix RearScraperFix;

        public required EquipmentSettings EquipmentSettings;

        /// <summary>Points for the current haul path or empty for no path</summary>
        public required List<Coordinate> HaulPath;

        /// <summary>Type of map to draw</summary>
        public MapGenerator.MapTypes MapType;

        /// <summary>Style of tractor symbol</summary>
        public MapGenerator.TractorStyles TractorStyle;

        /// <summary>Color of tractor symbol</summary>
        public MapGenerator.TractorColors TractorColor;

        // what to show
        public bool ShowHaulArrows;
        public bool ShowSurfaceFlow;
        public bool ShowPonding;
        public bool ShowBenchmarks;
        public bool ShowSatelliteBasemap;
        public bool ShowSurveyCoverage;

        /// <summary>Folder to keep satellite images in or null to not keep them</summary>
        public string? BasemapDataFolder;
    }
}
