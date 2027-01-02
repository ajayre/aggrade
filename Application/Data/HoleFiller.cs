using System.Collections.Generic;

namespace AgGrade.Data
{
    /// <summary>
    /// Finds bins inside of a field that have no heights, and works out heights for them from the bins around them.
    /// A field can have these where there was no survey point or design height for a bin
    /// </summary>
    static public class HoleFiller
    {
        /// <summary>
        /// Holes with more bins than this are left empty, because there may be something there that is not soil
        /// </summary>
        public const int MAX_HOLE_BINS = 4;

        /// <summary>
        /// Heights for a bin that had none
        /// </summary>
        public struct FilledBin
        {
            public int X;
            public int Y;
            public double InitialM;
            public double CurrentM;
            public double TargetM;
        }

        /// <summary>
        /// Gets the initial, current and target heights of a bin, or null if it does not have all of them
        /// </summary>
        public delegate (double InitialM, double CurrentM, double TargetM)? GetHeights(int X, int Y);

        /// <summary>
        /// Works out heights for the small holes in a field. Bins that are connected to the outside of the field are not holes
        /// </summary>
        /// <param name="Width">Width of the grid in bins</param>
        /// <param name="Height">Height of the grid in bins</param>
        /// <param name="Heights">Gets the heights of a bin</param>
        /// <returns>Bins in the holes, with the average heights of the bins around them</returns>
        static public List<FilledBin> Fill
            (
            int Width,
            int Height,
            GetHeights Heights
            )
        {
            List<FilledBin> Filled = new List<FilledBin>();
            bool[,] IsVisited = new bool[Height, Width];
            List<(int X, int Y)> Hole = new List<(int X, int Y)>();

            for (int Y = 0; Y < Height; Y++)
            {
                for (int X = 0; X < Width; X++)
                {
                    if (IsVisited[Y, X] || (Heights(X, Y) != null)) continue;

                    bool IsInside = FindHole(X, Y, Width, Height, Heights, IsVisited, Hole);
                    if (!IsInside || (Hole.Count > MAX_HOLE_BINS)) continue;

                    foreach ((int X, int Y) Empty in Hole) Filled.Add(GetAverage(Empty.X, Empty.Y, Heights));
                }
            }

            return Filled;
        }

        /// <summary>
        /// Finds all of the empty bins that are connected to each other
        /// </summary>
        /// <returns>true if they are surrounded by the field, false if they reach the edge of the grid</returns>
        static private bool FindHole
            (
            int StartX,
            int StartY,
            int Width,
            int Height,
            GetHeights Heights,
            bool[,] IsVisited,
            List<(int X, int Y)> Hole
            )
        {
            bool IsInside = true;
            Hole.Clear();
            Hole.Add((StartX, StartY));
            IsVisited[StartY, StartX] = true;

            for (int Index = 0; Index < Hole.Count; Index++)
            {
                (int X, int Y) = Hole[Index];
                foreach ((int NextX, int NextY) in new[] { (X + 1, Y), (X - 1, Y), (X, Y + 1), (X, Y - 1) })
                {
                    if ((NextX < 0) || (NextY < 0) || (NextX >= Width) || (NextY >= Height))
                    {
                        IsInside = false;
                        continue;
                    }

                    if (IsVisited[NextY, NextX] || (Heights(NextX, NextY) != null)) continue;
                    IsVisited[NextY, NextX] = true;
                    Hole.Add((NextX, NextY));
                }
            }

            return IsInside;
        }

        /// <summary>
        /// Gets the average heights of the bins that touch a bin
        /// </summary>
        static private FilledBin GetAverage
            (
            int X,
            int Y,
            GetHeights Heights
            )
        {
            FilledBin Average = new FilledBin { X = X, Y = Y };
            int Count = 0;

            // every bin in a small hole touches the field, so there is always at least one
            for (int NextY = Y - 1; NextY <= Y + 1; NextY++)
            {
                for (int NextX = X - 1; NextX <= X + 1; NextX++)
                {
                    if (Heights(NextX, NextY) is not (double InitialM, double CurrentM, double TargetM)) continue;
                    Average.InitialM += InitialM;
                    Average.CurrentM += CurrentM;
                    Average.TargetM += TargetM;
                    Count++;
                }
            }

            Average.InitialM /= Count;
            Average.CurrentM /= Count;
            Average.TargetM /= Count;
            return Average;
        }
    }
}
