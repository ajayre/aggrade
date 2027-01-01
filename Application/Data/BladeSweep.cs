namespace AgGrade.Data
{
    /// <summary>
    /// Ground that one blade has passed over, in sample points that are much smaller than a bin.
    /// A bin that is only partly under the blade then only changes by the part that was worked.
    /// Uses 8 x 8 points for each bin, the same as the haul planner in AgGrade Designer
    /// </summary>
    public class BladeSweep
    {
        /// <summary>
        /// A bin and how much more of it the blade has passed over
        /// </summary>
        public class SweptBin
        {
            public Bin Bin;
            // newly swept part of the bin 0 -> 1
            public double Fraction;
            // true if the blade has only just got to this bin
            public bool IsNew;
        }

        // points that have been swept in a bin during this pass of the blade
        private class Pass
        {
            // one bit for each point
            public ulong Points;
            // how much the height of the bin has changed
            public double ChangeM;
        }

        // points along each side of a bin
        private const int POINTS_PER_SIDE = 8;
        private const int POINTS_PER_BIN = POINTS_PER_SIDE * POINTS_PER_SIDE;

        // distance the blade has to be from a bin before it can work the same ground again
        private const double NEW_PASS_DISTANCE_M = 3.0;

        private readonly object PassLock = new object();
        private readonly Dictionary<Bin, Pass> Passes = new Dictionary<Bin, Pass>();
        private PointD? LastLeft;
        private PointD? LastRight;

        /// <summary>
        /// Starts a new pass over the ground
        /// </summary>
        public void Restart
            (
            )
        {
            lock (PassLock)
            {
                Passes.Clear();
                LastLeft = null;
                LastRight = null;
            }
        }

        /// <summary>
        /// Moves the blade
        /// </summary>
        /// <param name="Field">Field being worked</param>
        /// <param name="Left">New location of the left end of the blade</param>
        /// <param name="Right">New location of the right end of the blade</param>
        /// <returns>Bins the blade passed over since the last move, without ground already swept in this pass</returns>
        public List<SweptBin> MoveTo
            (
            Field Field,
            Coordinate Left,
            Coordinate Right
            )
        {
            List<SweptBin> Swept = new List<SweptBin>();

            UTM.UTMCoordinate LeftUTM = UTM.FromLatLon(Left.Latitude, Left.Longitude);
            UTM.UTMCoordinate RightUTM = UTM.FromLatLon(Right.Latitude, Right.Longitude);
            PointD NewLeft = new PointD(LeftUTM.Easting, LeftUTM.Northing);
            PointD NewRight = new PointD(RightUTM.Easting, RightUTM.Northing);

            lock (PassLock)
            {
                ForgetOldPasses((NewLeft.X + NewRight.X) / 2, (NewLeft.Y + NewRight.Y) / 2, Field);

                if ((LastLeft != null) && (LastRight != null))
                {
                    PointD[] Area = { LastLeft, LastRight, NewRight, NewLeft };

                    Point From = Field.FieldMToBin(Area.Min(P => P.X), Area.Min(P => P.Y));
                    Point To = Field.FieldMToBin(Area.Max(P => P.X), Area.Max(P => P.Y));

                    for (int Y = From.Y; Y <= To.Y; Y++)
                    {
                        for (int X = From.X; X <= To.X; X++)
                        {
                            ulong Points = GetPointsInside(Area, Field.BinToFieldM(X, Y));
                            if (Points == 0) continue;

                            Bin? CurrentBin = Field.GetBin(X, Y);
                            if ((CurrentBin == null) || (CurrentBin.CurrentElevationM == Field.BIN_NO_DATA_SENTINEL)) continue;

                            if (!Passes.TryGetValue(CurrentBin, out Pass? CurrentPass))
                            {
                                CurrentPass = new Pass();
                                Passes.Add(CurrentBin, CurrentPass);
                            }

                            ulong NewPoints = Points & ~CurrentPass.Points;
                            if (NewPoints == 0) continue;
                            CurrentPass.Points |= NewPoints;

                            Swept.Add(new SweptBin
                            {
                                Bin = CurrentBin,
                                Fraction = (double)System.Numerics.BitOperations.PopCount(NewPoints) / POINTS_PER_BIN,
                                IsNew = CurrentPass.ChangeM == 0
                            });
                        }
                    }
                }

                LastLeft = NewLeft;
                LastRight = NewRight;
            }

            return Swept;
        }

        /// <summary>
        /// Remembers that the blade changed the height of a bin
        /// </summary>
        /// <param name="ChangedBin">Bin that changed</param>
        /// <param name="ChangeM">Change in height, negative for a cut</param>
        public void AddChange
            (
            Bin ChangedBin,
            double ChangeM
            )
        {
            lock (PassLock)
            {
                if (Passes.TryGetValue(ChangedBin, out Pass? CurrentPass)) CurrentPass.ChangeM += ChangeM;
            }
        }

        /// <summary>
        /// Gets the height of a bin before this pass of the blade.
        /// This is the height of the ground in front of the blade while it is part of the way across the bin
        /// </summary>
        /// <param name="CurrentBin">Bin to get height of</param>
        /// <returns>Height in meters</returns>
        public double GetHeightBeforePassM
            (
            Bin CurrentBin
            )
        {
            lock (PassLock)
            {
                if (Passes.TryGetValue(CurrentBin, out Pass? CurrentPass)) return CurrentBin.CurrentElevationM - CurrentPass.ChangeM;
            }

            return CurrentBin.CurrentElevationM;
        }

        /// <summary>
        /// Removes bins that the blade has moved away from, they can now be worked again
        /// </summary>
        /// <param name="X">Easting of the middle of the blade in meters</param>
        /// <param name="Y">Northing of the middle of the blade in meters</param>
        /// <param name="Field">Field being worked</param>
        private void ForgetOldPasses
            (
            double X,
            double Y,
            Field Field
            )
        {
            foreach (Bin OldBin in Passes.Keys)
            {
                PointD Corner = Field.BinToFieldM(OldBin.X, OldBin.Y);
                double DistanceX = Corner.X + (Field.BIN_SIZE_M / 2) - X;
                double DistanceY = Corner.Y + (Field.BIN_SIZE_M / 2) - Y;

                // removing while enumerating a dictionary is allowed
                if ((DistanceX * DistanceX) + (DistanceY * DistanceY) > NEW_PASS_DISTANCE_M * NEW_PASS_DISTANCE_M) Passes.Remove(OldBin);
            }
        }

        /// <summary>
        /// Finds the points of a bin that are inside an area
        /// </summary>
        /// <param name="Area">Corners of the area</param>
        /// <param name="Corner">Southwest corner of the bin</param>
        /// <returns>One bit for each point that is inside</returns>
        private static ulong GetPointsInside
            (
            PointD[] Area,
            PointD Corner
            )
        {
            const double SPACING_M = Field.BIN_SIZE_M / POINTS_PER_SIDE;

            ulong Points = 0;
            for (int Index = 0; Index < POINTS_PER_BIN; Index++)
            {
                double X = Corner.X + ((Index % POINTS_PER_SIDE) + 0.5) * SPACING_M;
                double Y = Corner.Y + ((Index / POINTS_PER_SIDE) + 0.5) * SPACING_M;

                // inside if a line from the point crosses the edge an odd number of times.
                // also right when one end of the blade moves back while the other moves forward
                bool IsInside = false;
                for (int A = 0, B = Area.Length - 1; A < Area.Length; B = A++)
                {
                    if (((Area[A].Y > Y) != (Area[B].Y > Y)) &&
                        (X < (Area[B].X - Area[A].X) * (Y - Area[A].Y) / (Area[B].Y - Area[A].Y) + Area[A].X))
                    {
                        IsInside = !IsInside;
                    }
                }

                if (IsInside) Points |= 1UL << Index;
            }

            return Points;
        }
    }
}
