using System;

namespace AgGrade.Data
{
    /// <summary>
    /// The satellite images for one frame of the map, and where they are on the screen
    /// </summary>
    public sealed class BasemapPatch
    {
        /// <summary>Width and height of a tile in pixels</summary>
        public const int TILE_SIZE = 256;

        /// <summary>
        /// Distance between the points on the screen where the position in the images is worked out exactly.
        /// It changes so slowly that everything between can be interpolated
        /// </summary>
        public const int NODE_SPACING = 64;

        /// <summary>
        /// One image and the part of it to use
        /// </summary>
        public struct Tile
        {
            /// <summary>Pixels as premultiplied ARGB or null if there is no image yet</summary>
            public uint[]? Pixels;

            /// <summary>Size of the part to use, 1 for all of it</summary>
            public float Scale;

            /// <summary>Position of the part to use in pixels</summary>
            public float OffsetX;
            public float OffsetY;
        }

        /// <summary>Images one row after the other from the north</summary>
        public readonly Tile[] Tiles;

        /// <summary>Number of tiles from left to right and top to bottom</summary>
        public readonly int Columns;
        public readonly int Rows;

        // position of each node in pixels from the top left of the first tile
        private readonly double[] NodesX;
        private readonly double[] NodesY;
        private readonly int NodeColumns;

        /// <summary>
        /// Creates a patch
        /// </summary>
        /// <param name="Columns">Number of tiles from left to right</param>
        /// <param name="Rows">Number of tiles from top to bottom</param>
        /// <param name="NodesX">Horizontal position in the images for each node, one row after the other</param>
        /// <param name="NodesY">Vertical position in the images for each node, one row after the other</param>
        /// <param name="NodeColumns">Number of nodes from left to right</param>
        public BasemapPatch
            (
            int Columns,
            int Rows,
            double[] NodesX,
            double[] NodesY,
            int NodeColumns
            )
        {
            this.Columns = Columns;
            this.Rows = Rows;
            this.NodesX = NodesX;
            this.NodesY = NodesY;
            this.NodeColumns = NodeColumns;
            Tiles = new Tile[Columns * Rows];
        }

        /// <summary>
        /// Gets the position in the images for the pixels between two nodes
        /// </summary>
        /// <param name="Column">Column on the screen, must be a multiple of NODE_SPACING</param>
        /// <param name="Row">Row on the screen</param>
        /// <param name="X">On return set to the horizontal position of the first pixel</param>
        /// <param name="Y">On return set to the vertical position of the first pixel</param>
        /// <param name="StepX">On return set to the change in horizontal position for each pixel</param>
        /// <param name="StepY">On return set to the change in vertical position for each pixel</param>
        public void GetSpan
            (
            int Column,
            int Row,
            out double X,
            out double Y,
            out double StepX,
            out double StepY
            )
        {
            int Index = (Row / NODE_SPACING) * NodeColumns + (Column / NODE_SPACING);
            double Down = (Row % NODE_SPACING + 0.5) / NODE_SPACING;

            double LeftX = Interpolate(NodesX[Index], NodesX[Index + NodeColumns], Down);
            double LeftY = Interpolate(NodesY[Index], NodesY[Index + NodeColumns], Down);
            StepX = (Interpolate(NodesX[Index + 1], NodesX[Index + NodeColumns + 1], Down) - LeftX) / NODE_SPACING;
            StepY = (Interpolate(NodesY[Index + 1], NodesY[Index + NodeColumns + 1], Down) - LeftY) / NODE_SPACING;

            // use the center of the first pixel
            X = LeftX + StepX * 0.5;
            Y = LeftY + StepY * 0.5;
        }

        /// <summary>
        /// Gets a value between two others
        /// </summary>
        /// <param name="Start">First value</param>
        /// <param name="End">Second value</param>
        /// <param name="Position">Position between the values, 0 -> 1</param>
        /// <returns>Value at the position</returns>
        static private double Interpolate
            (
            double Start,
            double End,
            double Position
            )
        {
            return Start + (End - Start) * Position;
        }
    }
}
