using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AgGrade.Data
{
    /// <summary>
    /// Keeps the color of every bin in a field, and only works out the colors of bins that have changed.
    /// The colors do not depend on the zoom or heading
    /// </summary>
    public sealed class FieldLayer
    {
        /// <summary>Empty bins around the field so neighbors can be used without checking for the edge</summary>
        public const int BORDER = 1;

        /// <summary>Largest difference in height that counts as the same height on the completion map</summary>
        private const double COMPLETION_TOLERANCE_M = 0.01;

        /// <summary>Use several threads when there are at least this many rows to color</summary>
        private const int MIN_PARALLEL_ROWS = 32;

        /// <summary>Color for bins that have been cut or filled on the cut/fill map</summary>
        private const uint WORKED_PIXEL = 0xFFFFFFFF;

        /// <summary>Color for bins with no data</summary>
        private const uint EMPTY_PIXEL = 0;

        static private readonly uint CompletePixel = MapColors.ToPixel(MapColors.TractorGreen);
        static private readonly uint NotStartedPixel = MapColors.ToPixel(MapColors.TractorRed);
        static private readonly uint InProgressPixel = 0xFFFF8000;

        /// <summary>Colors as premultiplied ARGB with the south row first, including the border. Zero for no data</summary>
        public uint[] Pixels { get; private set; } = new uint[0];

        /// <summary>Number of pixels from one row to the next</summary>
        public int Stride { get; private set; }

        /// <summary>Size of the field in bins, not including the border</summary>
        public int Width { get; private set; }
        public int Height { get; private set; }

        private Bin?[,]? BinGrid;
        private MapGenerator.MapTypes MapType;
        private long ChangeNumber;
        private readonly List<int> RowsToColor = new List<int>();

        // elevation range of each row, only kept for the elevation map
        private double[] RowLowest = new double[0];
        private double[] RowHighest = new double[0];
        private double Lowest;
        private double Highest;

        /// <summary>
        /// Brings the colors up to date
        /// </summary>
        /// <param name="Source">Field to show</param>
        /// <param name="MapType">Type of map to show</param>
        /// <param name="Options">Number of threads to use</param>
        public void Update
            (
            Field Source,
            MapGenerator.MapTypes MapType,
            ParallelOptions Options
            )
        {
            bool IsNew = (BinGrid != Source.BinGrid) || (this.MapType != MapType);

            // get the change number first, so bins that change while they are being colored are colored again next time
            ChangeNumber = Source.GetChangedRows(ChangeNumber, RowsToColor);

            if (IsNew)
            {
                BinGrid = Source.BinGrid;
                this.MapType = MapType;

                Height = BinGrid.GetLength(0);
                Width = BinGrid.GetLength(1);
                Stride = Width + 2 * BORDER;
                Pixels = new uint[Stride * (Height + 2 * BORDER)];
                RowLowest = new double[Height];
                RowHighest = new double[Height];
                Lowest = 0;
                Highest = 0;

                SelectAllRows();
            }

            if (RowsToColor.Count == 0) return;

            // the colors on the elevation map depend on the range of the whole field
            if ((MapType == MapGenerator.MapTypes.Elevation) && UpdateElevationRange(Options)) SelectAllRows();

            ForEachRow(ColorRow, Options);
        }

        /// <summary>
        /// Selects all of the rows to be colored
        /// </summary>
        private void SelectAllRows
            (
            )
        {
            RowsToColor.Clear();
            for (int Row = 0; Row < Height; Row++) RowsToColor.Add(Row);
        }

        /// <summary>
        /// Performs an action on each selected row
        /// </summary>
        /// <param name="RowAction">Action to perform with the number of the row</param>
        /// <param name="Options">Number of threads to use</param>
        private void ForEachRow
            (
            Action<int> RowAction,
            ParallelOptions Options
            )
        {
            if (RowsToColor.Count >= MIN_PARALLEL_ROWS)
            {
                Parallel.ForEach(RowsToColor, Options, RowAction);
            }
            else
            {
                foreach (int Row in RowsToColor) RowAction(Row);
            }
        }

        /// <summary>
        /// Updates the lowest and highest elevations in the field using the selected rows
        /// </summary>
        /// <param name="Options">Number of threads to use</param>
        /// <returns>true if the range has changed</returns>
        private bool UpdateElevationRange
            (
            ParallelOptions Options
            )
        {
            const double MIN_RANGE_M = 0.01;
            const double SMALL_RANGE_MARGIN_M = 0.1;

            ForEachRow(FindRowElevationRange, Options);

            double NewLowest = double.MaxValue;
            double NewHighest = double.MinValue;
            for (int Row = 0; Row < Height; Row++)
            {
                NewLowest = Math.Min(NewLowest, RowLowest[Row]);
                NewHighest = Math.Max(NewHighest, RowHighest[Row]);
            }

            // if the field is flat then add some range so it can be shown
            if (NewHighest - NewLowest < MIN_RANGE_M)
            {
                double Center = (NewLowest + NewHighest) / 2;
                NewLowest = Center - SMALL_RANGE_MARGIN_M;
                NewHighest = Center + SMALL_RANGE_MARGIN_M;
            }

            bool HasChanged = (NewLowest != Lowest) || (NewHighest != Highest);
            Lowest = NewLowest;
            Highest = NewHighest;
            return HasChanged;
        }

        /// <summary>
        /// Finds the lowest and highest elevations in a row
        /// </summary>
        /// <param name="Row">Row to check</param>
        private void FindRowElevationRange
            (
            int Row
            )
        {
            double Low = double.MaxValue;
            double High = double.MinValue;

            for (int Column = 0; Column < Width; Column++)
            {
                Bin? CurrentBin = BinGrid![Row, Column];
                if ((CurrentBin == null) || (CurrentBin.CurrentElevationM == Field.BIN_NO_DATA_SENTINEL)) continue;

                Low = Math.Min(Low, CurrentBin.CurrentElevationM);
                High = Math.Max(High, CurrentBin.CurrentElevationM);
            }

            RowLowest[Row] = Low;
            RowHighest[Row] = High;
        }

        /// <summary>
        /// Works out the colors for a row of bins
        /// </summary>
        /// <param name="Row">Row to color</param>
        private void ColorRow
            (
            int Row
            )
        {
            int Index = (Row + BORDER) * Stride + BORDER;

            for (int Column = 0; Column < Width; Column++)
            {
                Bin? CurrentBin = BinGrid![Row, Column];
                Pixels[Index + Column] = (CurrentBin == null) ? EMPTY_PIXEL : GetPixel(CurrentBin);
            }
        }

        /// <summary>
        /// Gets the color for a bin
        /// </summary>
        /// <param name="CurrentBin">Bin to get color for</param>
        /// <returns>Color as premultiplied ARGB</returns>
        private uint GetPixel
            (
            Bin CurrentBin
            )
        {
            double Current = CurrentBin.CurrentElevationM;
            double Target = CurrentBin.TargetElevationM;

            switch (MapType)
            {
                case MapGenerator.MapTypes.Elevation:
                    if (Current == Field.BIN_NO_DATA_SENTINEL) return EMPTY_PIXEL;

                    int LastLevel = MapColors.Elevations.Length - 1;
                    return MapColors.Elevations[Math.Clamp((int)((Current - Lowest) / (Highest - Lowest) * LastLevel), 0, LastLevel)];

                case MapGenerator.MapTypes.Completion:
                    double Initial = CurrentBin.InitialElevationM;
                    if ((Current == Field.BIN_NO_DATA_SENTINEL) || (Target == Field.BIN_NO_DATA_SENTINEL) || (Initial == Field.BIN_NO_DATA_SENTINEL)) return EMPTY_PIXEL;

                    if (Math.Abs(Current - Target) <= COMPLETION_TOLERANCE_M) return CompletePixel;
                    if (Math.Abs(Current - Initial) <= COMPLETION_TOLERANCE_M) return NotStartedPixel;
                    return InProgressPixel;

                default:
                case MapGenerator.MapTypes.CutFill:
                    if ((CurrentBin.NumberOfCuts > 0) || (CurrentBin.NumberofFills > 0)) return WORKED_PIXEL;
                    if ((Current == Field.BIN_NO_DATA_SENTINEL) || (Target == Field.BIN_NO_DATA_SENTINEL)) return EMPTY_PIXEL;

                    return MapColors.GetCutFillPixel(Current - Target);
            }
        }
    }
}
