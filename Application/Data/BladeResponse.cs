using AgGrade.Controller;

namespace AgGrade.Data
{
    /// <summary>
    /// How long a blade takes to change height.
    /// Starts with the values from the blade height calibration, then adjusts them by watching the blade
    /// while it works because they change with oil temperature, engine speed and wear
    /// </summary>
    public class BladeResponse
    {
        // a blade this close to its commanded height isn't moving
        private const double SETTLED_MM = 6;

        // shortest move to learn from
        private const double LEARN_MIN_MOVE_MM = 20;

        // part of the move to time, blades slow down near the end
        private const double LEARN_MOVE_FRACTION = 0.7;

        // how much of the difference to apply after each move
        private const double LEARN_RATE = 0.25;

        // how far the learned time can get from the calibrated time
        private const double LEARN_MAX_CHANGE = 3.0;

        private BladeConfiguration Configuration = new BladeConfiguration();

        // learned time divided by calibrated time
        private double UpFactor = 1;
        private double DownFactor = 1;

        private double? CommandMm = null;
        private double HeightMm;

        // move that is being timed
        private bool IsTiming = false;
        private DateTime MoveTime;
        private double MoveStartMm;

        /// <summary>
        /// Sets the calibrated values to use, forgets what was learned if they are different
        /// </summary>
        /// <param name="NewConfiguration">Configuration of the blade</param>
        public void SetConfiguration
            (
            BladeConfiguration NewConfiguration
            )
        {
            if ((NewConfiguration.DelayUpMs != Configuration.DelayUpMs) || (NewConfiguration.DelayDownMs != Configuration.DelayDownMs) ||
                (NewConfiguration.SpeedUpMmS != Configuration.SpeedUpMmS) || (NewConfiguration.SpeedDownMmS != Configuration.SpeedDownMmS) ||
                (NewConfiguration.FullSpeedUpMmS != Configuration.FullSpeedUpMmS) || (NewConfiguration.FullSpeedDownMmS != Configuration.FullSpeedDownMmS))
            {
                UpFactor = 1;
                DownFactor = 1;
            }

            Configuration = NewConfiguration.Clone();
        }

        /// <summary>
        /// Gets the time from sending a height until the blade starts to move
        /// </summary>
        /// <param name="Up">true if raising</param>
        /// <returns>Time in seconds</returns>
        public double GetDelayS
            (
            bool Up
            )
        {
            return Up ? Configuration.DelayUpMs / 1000.0 * UpFactor : Configuration.DelayDownMs / 1000.0 * DownFactor;
        }

        /// <summary>
        /// Gets how fast the blade moves when it is close to its commanded height, this is the slowest it goes
        /// </summary>
        /// <param name="Up">true if raising</param>
        /// <returns>Speed in millimeters per second</returns>
        public double GetSpeedMmS
            (
            bool Up
            )
        {
            return Up ? Configuration.SpeedUpMmS / UpFactor : Configuration.SpeedDownMmS / DownFactor;
        }

        /// <summary>
        /// Gets the time a blade takes to move after it has started.
        /// The controller uses a stronger signal when the blade is far from its commanded height
        /// </summary>
        /// <param name="FromMm">Height to start from</param>
        /// <param name="ToMm">Height to reach, on the way to the commanded height</param>
        /// <param name="ForCommandMm">Height the blade is told to go to</param>
        /// <returns>Time in seconds</returns>
        private double GetMoveTimeS
            (
            double FromMm,
            double ToMm,
            double ForCommandMm
            )
        {
            bool Up = ToMm > FromMm;
            double Gain = Math.Max(1, Up ? Configuration.PWMGainUp : Configuration.PWMGainDown);
            double MiddlePWM = (Up ? Configuration.PWMMinUp + Configuration.PWMMaxUp : Configuration.PWMMinDown + Configuration.PWMMaxDown) / 2.0;
            double FullSpeedMmS = Up ? Configuration.FullSpeedUpMmS / UpFactor : Configuration.FullSpeedDownMmS / DownFactor;

            // distance from the commanded height where it changes between the two speeds
            double ChangeMm = MiddlePWM / Gain;
            double StartMm = Math.Abs(ForCommandMm - FromMm);
            double EndMm = Math.Abs(ForCommandMm - ToMm);
            double FastMm = Math.Max(0, StartMm - Math.Max(EndMm, ChangeMm));
            double SlowMm = Math.Max(0, StartMm - EndMm) - FastMm;

            return (FastMm / FullSpeedMmS) + (SlowMm / GetSpeedMmS(Up));
        }

        /// <summary>
        /// Gets the time needed to reach a height if the blade is told to go there, or past it, now
        /// </summary>
        /// <param name="TargetMm">Height to reach</param>
        /// <param name="ForCommandMm">Height it will be told to go to</param>
        /// <returns>Time in seconds</returns>
        public double GetTimeToReachS
            (
            double TargetMm,
            double ForCommandMm
            )
        {
            bool Up = TargetMm > HeightMm;
            double TimeS = GetMoveTimeS(HeightMm, TargetMm, ForCommandMm);

            // no delay if it is already moving that way
            bool IsMoving = (CommandMm != null) && (Math.Abs(CommandMm.Value - HeightMm) > SETTLED_MM) && ((CommandMm > HeightMm) == Up);
            return IsMoving ? TimeS : TimeS + GetDelayS(Up);
        }

        /// <summary>
        /// Updates with the latest height, call often
        /// </summary>
        /// <param name="NewCommandMm">Height the blade was last told to go to or null if it is in manual</param>
        /// <param name="NewHeightMm">Height the blade is at</param>
        /// <param name="Now">Current time</param>
        public void Update
            (
            double? NewCommandMm,
            double NewHeightMm,
            DateTime Now
            )
        {
            HeightMm = NewHeightMm;

            if (NewCommandMm != CommandMm)
            {
                // only time moves that start from rest and that don't change on the way
                bool WasSettled = (CommandMm != null) && (Math.Abs(CommandMm.Value - HeightMm) <= SETTLED_MM);
                IsTiming = WasSettled && (NewCommandMm != null) && (Math.Abs(NewCommandMm.Value - HeightMm) >= LEARN_MIN_MOVE_MM);
                MoveTime = Now;
                MoveStartMm = HeightMm;
                CommandMm = NewCommandMm;
            }

            if (!IsTiming) return;

            bool Up = CommandMm!.Value > MoveStartMm;
            double MovedMm = Up ? HeightMm - MoveStartMm : MoveStartMm - HeightMm;
            double ExpectedS = (MovedMm <= 0) ? 0 : GetDelayS(Up) + GetMoveTimeS(MoveStartMm, HeightMm, CommandMm.Value);
            double ActualS = (Now - MoveTime).TotalSeconds;

            if (MovedMm >= Math.Abs(CommandMm.Value - MoveStartMm) * LEARN_MOVE_FRACTION)
            {
                IsTiming = false;

                double Ratio = Math.Clamp(ActualS / ExpectedS, 0.5, 2.0);
                double Factor = Math.Pow(Ratio, LEARN_RATE) * (Up ? UpFactor : DownFactor);
                Factor = Math.Clamp(Factor, 1 / LEARN_MAX_CHANGE, LEARN_MAX_CHANGE);
                if (Up) UpFactor = Factor; else DownFactor = Factor;
            }
            // it isn't going to get there, could be at the end of its travel
            else if (ActualS > 10)
            {
                IsTiming = false;
            }
        }
    }
}
