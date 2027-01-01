using AgGrade.Controller;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Timer = System.Timers.Timer;

namespace AgGrade.Data
{
    public class FieldUpdater
    {
        // how often we perform the calculations in milliseconds
        private const int CALC_PERIOD_MS = 100;

        private const double CUBIC_YARDS_PER_CUBIC_METER = 1.30795061931439;

        private Field? Field;
        private Timer CalcTimer;
        private AppSettings? CurrentAppSettings;
        private EquipmentSettings? CurrentEquipmentSettings;
        private EquipmentStatus? CurrentEquipmentStatus;
        private double FrontCutVolumeBCY;
        private double RearCutVolumeBCY;

        public delegate void VolumeCutUpdated(double VolumeBCY);
        public event VolumeCutUpdated OnFrontVolumeCutUpdated = null;
        public event VolumeCutUpdated OnRearVolumeCutUpdated = null;

        public FieldUpdater
            (
            )
        {
            CalcTimer = new Timer();
            CalcTimer.Interval = CALC_PERIOD_MS;
            CalcTimer.Elapsed += CalcTimer_Elapsed;

            Field = null;

            CalcTimer.Start();
        }

        public void StartFrontCutting
            (
            )
        {
            Field?.FrontSweep.Restart();

            OnFrontVolumeCutUpdated?.Invoke(FrontCutVolumeBCY);
        }

        public void StartFrontFilling
            (
            )
        {
            Field?.FrontSweep.Restart();

            OnFrontVolumeCutUpdated?.Invoke(FrontCutVolumeBCY);
        }

        public void StartRearCutting
            (
            )
        {
            Field?.RearSweep.Restart();

            OnRearVolumeCutUpdated?.Invoke(RearCutVolumeBCY);
        }

        public void StartRearFilling
            (
            )
        {
            Field?.RearSweep.Restart();

            OnRearVolumeCutUpdated?.Invoke(RearCutVolumeBCY);
        }

        /// <summary>
        /// Sets the load of the front scraper to empty
        /// </summary>
        public void ResetFrontLoad
            (
            )
        {
            FrontCutVolumeBCY = 0;

            OnFrontVolumeCutUpdated?.Invoke(FrontCutVolumeBCY);
        }

        /// <summary>
        /// Sets the load of the rear scraper to empty
        /// </summary>
        public void ResetRearLoad
            (
            )
        {
            RearCutVolumeBCY = 0;

            OnRearVolumeCutUpdated?.Invoke(RearCutVolumeBCY);
        }

        /// <summary>
        /// Sets the field to work on
        /// </summary>
        /// <param name="NewField">Field to work on or null for no field</param>
        public void SetField
            (
            Field? NewField
            )
        {
            Field = NewField;
        }

        /// <summary>
        /// Perform the field updating calculations
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void CalcTimer_Elapsed(object? sender, System.Timers.ElapsedEventArgs e)
        {
            if ((Field == null) || (CurrentEquipmentSettings == null) || (CurrentEquipmentStatus == null) || (CurrentAppSettings == null)) return;

            // only cut if we are moving
            if (CurrentEquipmentStatus.TractorFix.Vector.Speedkph <= 0) return;

            if (MoveSoil(Field, Field.FrontSweep, CurrentEquipmentSettings.FrontPan, CurrentEquipmentStatus.FrontPan, ref FrontCutVolumeBCY))
            {
                OnFrontVolumeCutUpdated?.Invoke(FrontCutVolumeBCY);
            }

            if (MoveSoil(Field, Field.RearSweep, CurrentEquipmentSettings.RearPan, CurrentEquipmentStatus.RearPan, ref RearCutVolumeBCY))
            {
                OnRearVolumeCutUpdated?.Invoke(RearCutVolumeBCY);
            }
        }

        /// <summary>
        /// Changes the ground a blade has passed over since the last call, if it is cutting or filling
        /// </summary>
        /// <param name="Field">Field being worked</param>
        /// <param name="Sweep">Ground the blade has passed over</param>
        /// <param name="Settings">Settings for the scraper</param>
        /// <param name="Status">Status of the scraper</param>
        /// <param name="VolumeBCY">Soil in the scraper in bank cubic yards</param>
        /// <returns>true if cutting or filling</returns>
        private static bool MoveSoil
            (
            Field Field,
            BladeSweep Sweep,
            PanSettings Settings,
            PanStatus Status,
            ref double VolumeBCY
            )
        {
            bool IsCutting = Status.Mode == PanStatus.BladeMode.AutoCutting;
            bool IsFilling = Status.Mode == PanStatus.BladeMode.AutoFilling;
            if (!Settings.Equipped || (!IsCutting && !IsFilling)) return false;

            // get the ends of the blade
            double BladeLengthM = Settings.WidthMm / 1000.0;
            double BladePerp = Status.Fix.Vector.TrackTrueDeg + 90;
            Coordinate RightEnd = GetBladeEnd(Status.Fix, BladePerp, BladeLengthM / 2);
            Coordinate LeftEnd = GetBladeEnd(Status.Fix, BladePerp, -BladeLengthM / 2);

            // always move the sweep so that ground passed over with the blade up isn't worked later
            List<BladeSweep.SweptBin> SweptBins = Sweep.MoveTo(Field, LeftEnd, RightEnd);

            // blade is negative below ground
            double ChangeM = Status.BladeHeight / 1000.0;
            double SweptBinsCYPerM = SweptBins.Sum(S => S.Fraction) * Field.BIN_SIZE_M * Field.BIN_SIZE_M * CUBIC_YARDS_PER_CUBIC_METER;
            if (SweptBinsCYPerM == 0) return true;

            if (IsCutting)
            {
                if (ChangeM >= 0) return true;
            }
            else
            {
                // can't put down more than we have left in the scraper
                ChangeM = Math.Min(ChangeM, VolumeBCY / SweptBinsCYPerM);
                if (ChangeM <= 0) return true;
            }

            Field.BeginLevelingOperation(IsCutting ? Database.LevelingOperationType.CUT : Database.LevelingOperationType.FILL);
            try
            {
                foreach (BladeSweep.SweptBin Swept in SweptBins)
                {
                    // bin has one height, so spread the change over all of it
                    double BinChangeM = ChangeM * Swept.Fraction;

                    if (IsCutting)
                    {
                        Field.CutBin(Swept.Bin, -BinChangeM);
                        if (Swept.IsNew) Swept.Bin.NumberOfCuts++;
                    }
                    else
                    {
                        Field.FillBin(Swept.Bin, BinChangeM);
                        if (Swept.IsNew) Swept.Bin.NumberofFills++;
                    }

                    Sweep.AddChange(Swept.Bin, BinChangeM);
                    Field.MarkBinChanged(Swept.Bin);
                }
            }
            finally
            {
                Field.CommitLevelingOperation();
            }

            // cutting adds to the load and filling takes from it
            VolumeBCY = Math.Max(0, VolumeBCY - (ChangeM * SweptBinsCYPerM));

            return true;
        }

        /// <summary>
        /// Gets the location of one end of a blade
        /// </summary>
        /// <param name="Fix">Location of the middle of the blade</param>
        /// <param name="BearingDeg">Direction along the blade</param>
        /// <param name="DistanceM">Distance from the middle in meters</param>
        /// <returns>Location of the end</returns>
        private static Coordinate GetBladeEnd
            (
            GNSSFix Fix,
            double BearingDeg,
            double DistanceM
            )
        {
            double Latitude = Fix.Latitude;
            double Longitude = Fix.Longitude;
            Haversine.MoveDistanceBearing(ref Latitude, ref Longitude, BearingDeg, DistanceM);
            return new Coordinate(Latitude, Longitude);
        }

        /// <summary>
        /// Sets the equipment settings
        /// </summary>
        /// <param name="Settings">New settings</param>
        public void SetEquipmentSettings
            (
            EquipmentSettings Settings
            )
        {
            CurrentEquipmentSettings = Settings;
        }

        /// <summary>
        /// Sets the equipment status
        /// </summary>
        /// <param name="Status">New status</param>
        public void SetEquipmentStatus
            (
            EquipmentStatus Status
            )
        {
            CurrentEquipmentStatus = Status;
        }

        /// <summary>
        /// Sets the application settings
        /// </summary>
        /// <param name="Settings">New settings</param>
        public void SetApplicationSettings
            (
            AppSettings Settings
            )
        {
            CurrentAppSettings = Settings;
        }
    }
}
