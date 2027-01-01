using AgGrade.Controller;
using System.Diagnostics;

namespace AgGrade.Data
{
    /// <summary>
    /// Moves a blade up and down by itself to measure the smallest signal that moves it well, how long it takes
    /// to start moving and how fast it moves.
    /// Only uses messages that the controller already has: the signal is set by making the PWM minimum and maximum the same
    /// </summary>
    public class BladeCalibrator
    {
        /// <summary>
        /// Raised with a description of what is happening. Called on the thread that is calibrating
        /// </summary>
        public event Action<string> OnProgress = null;

        /// <summary>
        /// The reason that the calibration can't be done or had to stop, to show to the user
        /// </summary>
        public class CalibrationException : Exception
        {
            public CalibrationException(string Message) : base(Message) { }
        }

        // lowest height that the blade is told to go to, and the height that it must never get below
        private const int LOWEST_MM = 30;
        private const int UNSAFE_MM = 5;

        // stay away from the highest position, the blade can't be measured against its stop
        private const int BELOW_HIGHEST_MM = 5;

        // least travel needed
        private const int MIN_TRAVEL_MM = 40;

        // move used to test a signal
        private const int TEST_MOVE_MM = 25;
        private const int MIN_TEST_MOVE_MM = 15;

        // signals to test
        private const uint FIRST_PWM = 60;
        private const uint PWM_COARSE_STEP = 20;
        private const uint PWM_FINE_STEP = 10;

        // blade has started to move when it changes this much
        private const int MOVED_MM = 3;

        // how long to wait for a blade to start moving and to finish a move
        private const double START_TIMEOUT_S = 1.2;
        private const double MOVE_TIMEOUT_S = 10.0;

        // how long a blade takes to stop
        private const int SETTLE_MS = 700;

        // going past the height by more than this is too fast
        private const int OVERSHOOT_MM = 1;

        // number of times to measure the speed in each direction
        private const int SPEED_REPEATS = 2;

        // part of a move that is used to measure the speed
        private const double MEASURED_PART = 0.6;

        private const double MAX_TRACTOR_SPEED_KPH = 0.8;

        // results for one direction
        private class Direction
        {
            public bool Up;
            public uint NextPWM = FIRST_PWM;
            // smallest signal that moved the blade
            public uint? FirstPWM = null;
            // largest signal that didn't go past the height
            public uint? BestPWM = null;
            public bool IsDone = false;
            public string Name => Up ? "up" : "down";
        }

        private readonly BladeController Blades;
        private readonly OGController Controller;
        private readonly EquipmentStatus Status;
        private readonly EquipmentSettings Settings;
        private readonly bool IsFront;
        private CancellationToken Cancel;
        private int HighestMm;
        private int TargetMm;

        public BladeCalibrator
            (
            BladeController Blades,
            OGController Controller,
            EquipmentStatus Status,
            EquipmentSettings Settings,
            bool IsFront
            )
        {
            this.Blades = Blades;
            this.Controller = Controller;
            this.Status = Status;
            this.Settings = Settings;
            this.IsFront = IsFront;
        }

        private PanStatus Pan => IsFront ? Status.FrontPan : Status.RearPan;
        private BladeConfiguration Saved => IsFront ? Settings.FrontBlade : Settings.RearBlade;

        /// <summary>
        /// Performs the calibration, takes about a minute. Leaves the blade in manual.
        /// Throws CalibrationException if it can't be done and OperationCanceledException if cancelled
        /// </summary>
        /// <param name="Cancel">Used to stop the calibration</param>
        /// <returns>New configuration, it has been sent to the controller but isn't saved</returns>
        public BladeConfiguration Run
            (
            CancellationToken Cancel
            )
        {
            this.Cancel = Cancel;

            HighestMm = (int)(IsFront ? Settings.FrontPan : Settings.RearPan).MaxHeightMm - BELOW_HIGHEST_MM;
            if (HighestMm - LOWEST_MM < MIN_TRAVEL_MM) throw new CalibrationException($"The highest position must be at least {LOWEST_MM + MIN_TRAVEL_MM + BELOW_HIGHEST_MM} mm. Set it on the page before this one");
            if (!Controller.IsControllerFound) throw new CalibrationException("The controller isn't connected");
            if (Pan.BladeHeight < LOWEST_MM) throw new CalibrationException($"Raise the blade to at least {LOWEST_MM} mm first");

            BladeConfiguration Result = Saved.Clone();
            bool IsComplete = false;

            TargetMm = Pan.BladeHeight;
            Blades.StartCalibration(IsFront);
            try
            {
                FindSignals(Result);
                Send(Result);
                MeasureSpeeds(Result);
                IsComplete = true;
                return Result;
            }
            finally
            {
                // stop the blade before the signals change
                Blades.EndCalibration(IsFront);
                Send(IsComplete ? Result : Saved);
            }
        }

        /// <summary>
        /// Finds the signal to use in each direction
        /// </summary>
        /// <param name="Result">Receives the minimum PWM values</param>
        private void FindSignals
            (
            BladeConfiguration Result
            )
        {
            Direction Down = new Direction { Up = false };
            Direction Up = new Direction { Up = true };

            // alternate so the blade stays in its range
            while (!Down.IsDone || !Up.IsDone)
            {
                bool DidMove = false;

                foreach (Direction D in new[] { Down, Up })
                {
                    int RoomMm = D.Up ? HighestMm - Pan.BladeHeight : Pan.BladeHeight - LOWEST_MM;
                    if (RoomMm < MIN_TEST_MOVE_MM) continue;

                    Direction Other = D.Up ? Down : Up;
                    if (!D.IsDone)
                    {
                        TestSignal(D, Result, Math.Min(RoomMm, TEST_MOVE_MM));
                        DidMove = true;
                    }
                    // go back to make room for the other direction
                    else if (!Other.IsDone)
                    {
                        OnProgress?.Invoke($"Moving {D.Name}");
                        SendSignal(D.BestPWM ?? D.FirstPWM!.Value, Result);
                        Move(D.Up, Math.Min(RoomMm, TEST_MOVE_MM), out _);
                        DidMove = true;
                    }
                }

                if (!DidMove) throw new CalibrationException("There isn't enough room to move the blade");
            }

            Result.PWMMinDown = ChooseSignal(Down);
            Result.PWMMinUp = ChooseSignal(Up);
        }

        /// <summary>
        /// Chooses the minimum from the signals that were tested.
        /// Uses one step less than the fastest good one, because the blade will be faster when the oil is hot
        /// </summary>
        private static uint ChooseSignal
            (
            Direction D
            )
        {
            uint Best = D.BestPWM ?? D.FirstPWM!.Value;
            return Math.Max(D.FirstPWM!.Value, Best - PWM_FINE_STEP);
        }

        /// <summary>
        /// Tests the next signal in one direction
        /// </summary>
        private void TestSignal
            (
            Direction D,
            BladeConfiguration Result,
            int DistanceMm
            )
        {
            uint Largest = D.Up ? Result.PWMMaxUp : Result.PWMMaxDown;
            uint PWM = Math.Min(D.NextPWM, Largest);

            OnProgress?.Invoke($"Testing signal {PWM} {D.Name}");
            SendSignal(PWM, Result);

            if (!Move(D.Up, DistanceMm, out int PastMm))
            {
                if (PWM >= Largest) throw new CalibrationException($"The blade didn't move {D.Name} with a signal of {PWM}. Check that the hydraulics are on, or increase PWM Max in the equipment settings");
                D.NextPWM = PWM + ((D.FirstPWM == null) ? PWM_COARSE_STEP : PWM_FINE_STEP);
                return;
            }

            D.FirstPWM ??= PWM;
            if (PastMm <= OVERSHOOT_MM) D.BestPWM = PWM;
            D.IsDone = (PastMm > OVERSHOOT_MM) || (PWM >= Largest);
            D.NextPWM = PWM + PWM_FINE_STEP;
        }

        /// <summary>
        /// Moves the blade and waits for it to stop
        /// </summary>
        /// <param name="Up">true to raise</param>
        /// <param name="DistanceMm">Distance to move</param>
        /// <param name="PastMm">On return is how far it went past the height, negative if it stopped short</param>
        /// <returns>false if the blade didn't move</returns>
        private bool Move
            (
            bool Up,
            int DistanceMm,
            out int PastMm
            )
        {
            int StartMm = Pan.BladeHeight;
            int Sign = Up ? 1 : -1;
            TargetMm = StartMm + (Sign * DistanceMm);
            PastMm = 0;

            Stopwatch Timer = Stopwatch.StartNew();
            Blades.MoveForCalibration(IsFront, TargetMm);

            while (Sign * (Pan.BladeHeight - StartMm) < MOVED_MM)
            {
                if (Timer.Elapsed.TotalSeconds > START_TIMEOUT_S)
                {
                    Blades.MoveForCalibration(IsFront, Pan.BladeHeight);
                    return false;
                }
                Pause(5);
            }

            // finished when it stops changing
            int LastMm = Pan.BladeHeight;
            Stopwatch Still = Stopwatch.StartNew();
            while (Still.ElapsedMilliseconds < SETTLE_MS)
            {
                if (Math.Abs(Pan.BladeHeight - LastMm) > 1)
                {
                    LastMm = Pan.BladeHeight;
                    Still.Restart();
                }

                // crawling, a stronger signal will be tested next
                if (Timer.Elapsed.TotalSeconds > MOVE_TIMEOUT_S)
                {
                    Blades.MoveForCalibration(IsFront, Pan.BladeHeight);
                    break;
                }
                Pause(5);
            }

            PastMm = Sign * (Pan.BladeHeight - TargetMm);
            return true;
        }

        /// <summary>
        /// Measures the delay and speed with the signals that will be used for work
        /// </summary>
        /// <param name="Result">Receives the delays and speeds</param>
        private void MeasureSpeeds
            (
            BladeConfiguration Result
            )
        {
            // start at the top
            OnProgress?.Invoke("Raising the blade");
            if (HighestMm - Pan.BladeHeight > MOVED_MM * 2) Move(true, HighestMm - Pan.BladeHeight, out _);

            Measure("normal", Result.PWMMinUp, Result.PWMMinDown, Result, out uint DelayUpMs, out uint DelayDownMs, out uint SpeedUpMmS, out uint SpeedDownMmS);
            Result.DelayUpMs = DelayUpMs;
            Result.DelayDownMs = DelayDownMs;
            Result.SpeedUpMmS = SpeedUpMmS;
            Result.SpeedDownMmS = SpeedDownMmS;

            Measure("full", Result.PWMMaxUp, Result.PWMMaxDown, Result, out _, out _, out SpeedUpMmS, out SpeedDownMmS);
            Result.FullSpeedUpMmS = Math.Max(SpeedUpMmS, Result.SpeedUpMmS);
            Result.FullSpeedDownMmS = Math.Max(SpeedDownMmS, Result.SpeedDownMmS);
        }

        /// <summary>
        /// Measures the delay and speed in both directions with one signal for each
        /// </summary>
        private void Measure
            (
            string Name,
            uint PWMUp,
            uint PWMDown,
            BladeConfiguration Configuration,
            out uint DelayUpMs,
            out uint DelayDownMs,
            out uint SpeedUpMmS,
            out uint SpeedDownMmS
            )
        {
            BladeConfiguration Test = Configuration.Clone();
            Test.PWMMinUp = Test.PWMMaxUp = PWMUp;
            Test.PWMMinDown = Test.PWMMaxDown = PWMDown;

            double[] DelaysS = new double[2], SpeedsMmS = new double[2];
            for (int i = 0; i < SPEED_REPEATS * 2; i++)
            {
                bool Up = (i % 2) == 1;
                OnProgress?.Invoke($"Measuring {Name} speed {(Up ? "up" : "down")}, {(i / 2) + 1} of {SPEED_REPEATS}");
                Send(Test);
                MeasureSpeed(Up, Configuration, out double DelayS, out double SpeedMmS);
                DelaysS[i % 2] += DelayS / SPEED_REPEATS;
                SpeedsMmS[i % 2] += SpeedMmS / SPEED_REPEATS;
            }

            DelayDownMs = (uint)Math.Round(Math.Max(0, DelaysS[0]) * 1000);
            DelayUpMs = (uint)Math.Round(Math.Max(0, DelaysS[1]) * 1000);
            SpeedDownMmS = (uint)Math.Max(1, Math.Round(SpeedsMmS[0]));
            SpeedUpMmS = (uint)Math.Max(1, Math.Round(SpeedsMmS[1]));
        }

        /// <summary>
        /// Measures one long move. Fits a straight line to the middle of it, the delay is where the line leaves the start height
        /// </summary>
        private void MeasureSpeed
            (
            bool Up,
            BladeConfiguration Normal,
            out double DelayS,
            out double SpeedMmS
            )
        {
            int StartMm = Pan.BladeHeight;
            int Sign = Up ? 1 : -1;
            TargetMm = Up ? HighestMm : LOWEST_MM;
            double DistanceMm = Sign * (TargetMm - StartMm);
            List<(double Time, double Moved)> Points = new List<(double, double)>();

            Stopwatch Timer = Stopwatch.StartNew();
            Blades.MoveForCalibration(IsFront, TargetMm);

            int LastMm = StartMm;
            while (true)
            {
                // the controller doesn't send heights often enough by itself to time a fast blade
                if (IsFront) Controller.RequestFrontBladeHeight(); else Controller.RequestRearBladeHeight();
                Pause(5);
                double TimeS = Timer.Elapsed.TotalSeconds;
                int HeightMm = Pan.BladeHeight;
                double MovedMm = Sign * (HeightMm - StartMm);

                if (HeightMm != LastMm)
                {
                    LastMm = HeightMm;
                    if ((MovedMm >= DistanceMm * 0.15) && (MovedMm <= DistanceMm * MEASURED_PART)) Points.Add((TimeS, MovedMm));
                }

                if (MovedMm >= DistanceMm * MEASURED_PART) break;
                if (TimeS > MOVE_TIMEOUT_S) throw new CalibrationException($"The blade is too slow moving {(Up ? "up" : "down")}");
            }

            // finish with the normal signals so that it slows down before the end
            Send(Normal);
            Pause(SETTLE_MS * 2);

            double MeanTime = 0, MeanMoved = 0, Top = 0, Bottom = 0;
            if (Points.Count >= 2)
            {
                MeanTime = Points.Average(P => P.Time);
                MeanMoved = Points.Average(P => P.Moved);
                Top = Points.Sum(P => (P.Time - MeanTime) * (P.Moved - MeanMoved));
                Bottom = Points.Sum(P => (P.Time - MeanTime) * (P.Time - MeanTime));
            }
            if ((Top <= 0) || (Bottom <= 0)) throw new CalibrationException("The blade height isn't updating often enough to measure the speed");

            SpeedMmS = Top / Bottom;
            DelayS = MeanTime - (MeanMoved / SpeedMmS);
        }

        /// <summary>
        /// Waits while checking that it is still safe to move the blade
        /// </summary>
        /// <param name="PeriodMs">Time to wait</param>
        private void Pause
            (
            int PeriodMs
            )
        {
            Stopwatch Timer = Stopwatch.StartNew();
            do
            {
                Cancel.ThrowIfCancellationRequested();
                if (!Controller.IsControllerFound) throw new CalibrationException("Lost the connection to the controller");
                if (Pan.Mode == PanStatus.BladeMode.Manual) throw new CalibrationException("Stopped because the blade was changed to manual");
                if (Pan.Mode != PanStatus.BladeMode.Raised) throw new CalibrationException("Stopped because the scraper was given something else to do");
                if (Status.TractorFix.IsValid && (Status.TractorFix.Vector.Speedkph > MAX_TRACTOR_SPEED_KPH)) throw new CalibrationException("Stopped because the tractor is moving");
                if (Pan.BladeHeight < UNSAFE_MM) throw new CalibrationException("Stopped because the blade got too close to the ground");
                Thread.Sleep(Math.Min(5, PeriodMs));
            } while (Timer.ElapsedMilliseconds < PeriodMs);
        }

        /// <summary>
        /// Makes the controller use one signal for all moves
        /// </summary>
        private void SendSignal
            (
            uint PWM,
            BladeConfiguration Configuration
            )
        {
            BladeConfiguration Test = Configuration.Clone();
            Test.PWMMinUp = Test.PWMMaxUp = Test.PWMMinDown = Test.PWMMaxDown = PWM;
            Send(Test);
        }

        private void Send
            (
            BladeConfiguration Configuration
            )
        {
            if (IsFront) Controller.SetFrontBladeConfiguration(Configuration); else Controller.SetRearBladeConfiguration(Configuration);
        }
    }
}
