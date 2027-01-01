using System.Collections.Generic;

namespace AgGrade.Data
{
    /// <summary>
    /// Everything that AgGrade Designer puts in an .agfield file.
    /// Positions and heights are as designed, a field calibration has not been applied to them
    /// </summary>
    public class AgFieldData
    {
        /// <summary>
        /// Version of the file format
        /// </summary>
        public int FormatVersion;

        // size of the grid in bins
        public int GridWidth;
        public int GridHeight;

        // corners of the grid as UTM meters, bin 0,0 starts at the minimum
        public double MinX;
        public double MinY;
        public double MaxX;
        public double MaxY;
        public int UTMZone;
        public bool IsNorthernHemisphere;

        // middle of the field
        public double MeanLat;
        public double MeanLon;

        // totals for the design
        public double TotalCutCY;
        public double TotalFillCY;

        /// <summary>
        /// Bank yards of cut needed for one yard of finished fill
        /// </summary>
        public double CutFillRatio;

        /// <summary>
        /// Bins inside the field. Bins that are outside of the field are not in the list
        /// </summary>
        public List<AgFieldBin> Bins = new List<AgFieldBin>();

        public List<Benchmark> Benchmarks = new List<Benchmark>();

        /// <summary>
        /// Arrows that show the general direction to haul
        /// </summary>
        public List<HaulDirection> HaulArrows = new List<HaulDirection>();

        /// <summary>
        /// Hauls in the order to perform them. Empty if the field was exported without a haul plan
        /// </summary>
        public List<AgFieldHaul> Hauls = new List<AgFieldHaul>();

        /// <summary>
        /// Center pivot or null if the haul plan does not have one
        /// </summary>
        public AgFieldPivot? Pivot;

        /// <summary>
        /// Low spots to fill before planing
        /// </summary>
        public List<AgFieldFillSpot> FillSpots = new List<AgFieldFillSpot>();

        /// <summary>
        /// Areas that the machine has to stay out of
        /// </summary>
        public List<AgFieldExclusion> Exclusions = new List<AgFieldExclusion>();
    }

    /// <summary>
    /// Heights of one bin
    /// </summary>
    public struct AgFieldBin
    {
        public int X;
        public int Y;
        public double InitialHeightM;
        public double CurrentHeightM;
        public double TargetHeightM;
        public double CentroidLat;
        public double CentroidLon;
    }

    /// <summary>
    /// One load of soil: where to cut it, the route to take and where to fill
    /// </summary>
    public class AgFieldHaul
    {
        /// <summary>
        /// Position in the plan, the first haul is 1
        /// </summary>
        public int Number;

        /// <summary>
        /// Deepest cut in the haul
        /// </summary>
        public double BladeDepthMm;

        // bin that is under the middle of the blade when the cut starts
        public int CutStartBinX;
        public int CutStartBinY;

        // UTM meters
        public PointD CutStart = new PointD(0, 0);
        public PointD CutEnd = new PointD(0, 0);
        public PointD FillStart = new PointD(0, 0);
        public PointD FillEnd = new PointD(0, 0);

        /// <summary>
        /// Size of the load in bank cubic yards
        /// </summary>
        public double LoadBCY;

        public double DistanceM;
        public double TimeSeconds;

        /// <summary>
        /// Bank cubic yards that were cut by the hauls before this one
        /// </summary>
        public double CutBeforeBCY;

        /// <summary>
        /// Cubic yards of finished fill that were placed by the hauls before this one
        /// </summary>
        public double FillBeforeCY;

        /// <summary>
        /// Direction of the pivot arm during this haul or null if there is no pivot
        /// </summary>
        public double? PivotBearingDeg;

        /// <summary>
        /// Route to drive, in order
        /// </summary>
        public List<AgFieldHaulPoint> Points = new List<AgFieldHaulPoint>();
    }

    /// <summary>
    /// What the machine does on the way to a point
    /// </summary>
    public enum HaulActions
    {
        /// <summary>First point of the plan</summary>
        Start,
        /// <summary>Driving empty to the next cut</summary>
        Return,
        Cut,
        /// <summary>Carrying the load to the fill</summary>
        Haul,
        Fill,
        /// <summary>Smoothing with the blade on the ground</summary>
        Grade,
        /// <summary>Blade is lifted in the middle of a cut, fill or grade, such as to cross a road</summary>
        Move
    }

    /// <summary>
    /// One point on the route of a haul
    /// </summary>
    public struct AgFieldHaulPoint
    {
        /// <summary>
        /// Position in the whole plan, starts at 1
        /// </summary>
        public int Sequence;

        public HaulActions Action;
        public bool IsBladeDown;
        public double Latitude;
        public double Longitude;
        public double EastingM;
        public double NorthingM;

        /// <summary>
        /// Depth of the cut or finished depth of the fill, depending on the action
        /// </summary>
        public double DepthMm;

        /// <summary>
        /// Direction to the next point, clockwise from north
        /// </summary>
        public double HeadingDeg;
    }

    /// <summary>
    /// Center pivot and where to park its arm
    /// </summary>
    public class AgFieldPivot
    {
        public Coordinate Center = new Coordinate();
        public double RadiusM;

        /// <summary>
        /// Places to park the arm, in order
        /// </summary>
        public List<AgFieldPivotMove> Moves = new List<AgFieldPivotMove>();
    }

    /// <summary>
    /// Place to park the arm of a pivot during a range of hauls
    /// </summary>
    public class AgFieldPivotMove
    {
        public int FirstHaul;
        public int LastHaul;
        public double BearingDeg;

        /// <summary>
        /// How far the arm turns to get there, without which way
        /// </summary>
        public double TurnDeg;
    }

    /// <summary>
    /// Low spot to fill before planing
    /// </summary>
    public class AgFieldFillSpot
    {
        public int Number;
        public Coordinate Location = new Coordinate();
        public double RadiusM;
        public double FillBCY;
        public double DepthMm;
    }

    /// <summary>
    /// Area that the machine has to stay out of. There is no allowance for the width of the machine
    /// </summary>
    public class AgFieldExclusion
    {
        public string Name = string.Empty;

        /// <summary>
        /// Corners in order. The last joins to the first, which is not repeated
        /// </summary>
        public List<Coordinate> Corners = new List<Coordinate>();
    }
}
