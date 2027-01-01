using AgGrade.Controller;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata.Ecma335;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using static AgGrade.Data.BladeController;
using Timer = System.Timers.Timer;

namespace AgGrade.Data
{
    public class BladeController
    {
        private const int CALC_PERIOD_MS = 50;

        public const int BLADE_HEIGHT_GROUND_LEVEL = 200;

        /// <summary>
        /// How long the location of a scraper can be missing or without RTK before automatic control stops
        /// </summary>
        private const int LOCATION_LOST_PERIOD_MS = 1000;

        /// <summary>
        /// If the rear blade gets this much further from the place it is heading for then it has turned away
        /// </summary>
        private const double HANDOVER_TURNED_AWAY_M = 5.0;

        private const double METERS_PER_DEGREE = 111320.0;

        private const double CUBIC_YARDS_PER_CUBIC_METER = 1.30795061931439;

        /// <summary>
        /// Height above the ground that a blade waits at when it is about to start cutting
        /// </summary>
        private const int READY_HEIGHT_MM = 25;

        /// <summary>
        /// Least distance from the start of a cut that the blade goes to the ready height, more is used if the blade is slow
        /// </summary>
        private const double READY_DISTANCE_M = 15.0;

        /// <summary>
        /// Slowest speed to look ahead at, direction isn't accurate below this
        /// </summary>
        private const double LOOK_AHEAD_MIN_SPEED_MPS = 0.3;

        /// <summary>
        /// Distance between places to check when looking ahead, half of a bin
        /// </summary>
        private const double LOOK_AHEAD_STEP_M = 0.3;

        /// <summary>
        /// Furthest to look ahead
        /// </summary>
        private const double LOOK_AHEAD_MAX_M = 15.0;

        private Timer CalcTimer;
        private Field? Field;
        private EquipmentSettings? CurrentEquipmentSettings;
        private EquipmentStatus? CurrentEquipmentStatus;
        private OGController Controller;

        // only one thread at a time may decide on and send blade heights
        private readonly object CalcLock = new object();

        // last time that the location of each scraper was good enough for automatic control
        private DateTime FrontLocationTime = DateTime.MinValue;
        private DateTime RearLocationTime = DateTime.MinValue;

        // place that the front blade stopped cutting, or null if the rear blade isn't waiting to get there
        private Handover? CuttingHandover = null;

        // place that the front blade stopped filling, or null if the rear blade isn't waiting to get there
        private Handover? FillingHandover = null;

        // true if the rear blade has been lowered to wait for the start of its cut
        private bool IsRearReady = false;

        // how long the blades take to move, and the last heights that were sent
        private readonly BladeResponse FrontResponse = new BladeResponse();
        private readonly BladeResponse RearResponse = new BladeResponse();
        private uint FrontHeightSent = BLADE_HEIGHT_GROUND_LEVEL;
        private uint RearHeightSent = BLADE_HEIGHT_GROUND_LEVEL;

        // true if the rear blade is being held at the height of the front blade while the front is filling
        private bool IsRearMirroringFront = false;

        /// <summary>
        /// Raised when the front or rear blade has stopped cutting or filling by itself
        /// </summary>
        public delegate void StoppedCutting();
        public event StoppedCutting OnFrontStoppedCutting = null;
        public event StoppedCutting OnRearStoppedCutting = null;

        public delegate void RequestRearBladeStartCutting();
        public event RequestRearBladeStartCutting OnRequestRearBladeStartCutting = null;

        /// <summary>
        /// Raised when automatic control has stopped because a scraper doesn't have a usable location
        /// </summary>
        public event Action OnLocationLost = null;

        /// <summary>
        /// Raised when the calibration of a blade has ended and the blade is in manual, parameter is true for the front blade
        /// </summary>
        public event Action<bool> OnCalibrationEnded = null;

        public BladeController
            (
            OGController Controller
            )
        {
            this.Controller = Controller;

            CalcTimer = new Timer();
            CalcTimer.Interval = CALC_PERIOD_MS;
            CalcTimer.Elapsed += CalcTimer_Elapsed;
            CalcTimer.Start();
        }

        /// <summary>
        /// Tracks the rear blade to the place where the front blade stopped working
        /// </summary>
        private class Handover
        {
            public enum States
            {
                Waiting,
                Reached,
                TurnedAway
            }

            private readonly double StopLatitude;
            private readonly double StopLongitude;

            // first location of the rear blade, as meters east and north of the place to reach
            private bool HasStart = false;
            private double StartEastM;
            private double StartNorthM;

            /// <summary>
            /// Distance left to go, measured along the direction the blade came from
            /// </summary>
            public double RemainingM { get; private set; } = double.MaxValue;

            public Handover
                (
                GNSSFix FrontFix
                )
            {
                StopLatitude = FrontFix.Latitude;
                StopLongitude = FrontFix.Longitude;
            }

            /// <summary>
            /// Updates with the latest location of the rear blade
            /// </summary>
            /// <param name="RearFix">Location of rear blade, must be valid</param>
            /// <returns>Progress of the rear blade</returns>
            public States Update
                (
                GNSSFix RearFix
                )
            {
                double EastM = (RearFix.Longitude - StopLongitude) * METERS_PER_DEGREE * Math.Cos(StopLatitude * Math.PI / 180.0);
                double NorthM = (RearFix.Latitude - StopLatitude) * METERS_PER_DEGREE;

                if (!HasStart)
                {
                    HasStart = true;
                    StartEastM = EastM;
                    StartNorthM = NorthM;
                }

                double StartDistanceM = Math.Sqrt((StartEastM * StartEastM) + (StartNorthM * StartNorthM));
                if (StartDistanceM > 0) RemainingM = ((EastM * StartEastM) + (NorthM * StartNorthM)) / StartDistanceM;

                // reached when the blade crosses the line through the place that is square to the
                // direction the blade came from, so it doesn't have to pass exactly over it
                if ((EastM * StartEastM) + (NorthM * StartNorthM) <= 0)
                {
                    return States.Reached;
                }

                double DistanceM = Math.Sqrt((EastM * EastM) + (NorthM * NorthM));
                if (DistanceM > StartDistanceM + HANDOVER_TURNED_AWAY_M)
                {
                    return States.TurnedAway;
                }

                return States.Waiting;
            }
        }

        /// <summary>
        /// Checks if a location can be used to control a blade
        /// </summary>
        /// <param name="Fix">Location to check</param>
        /// <returns>true if the location is current and has RTK</returns>
        private static bool IsUsable
            (
            GNSSFix Fix
            )
        {
            return Fix.IsValid && Fix.HasRTK;
        }

        /// <summary>
        /// Checks if a blade is cutting or filling automatically
        /// </summary>
        /// <param name="Mode">Mode of blade</param>
        /// <returns>true if cutting or filling</returns>
        private static bool IsWorking
            (
            PanStatus.BladeMode Mode
            )
        {
            return (Mode == PanStatus.BladeMode.AutoCutting) || (Mode == PanStatus.BladeMode.AutoFilling);
        }

        /// <summary>
        /// Checks if a blade is in auto but isn't cutting or filling
        /// </summary>
        /// <param name="Mode">Mode of blade</param>
        /// <returns>true if being transported</returns>
        private static bool IsTransporting
            (
            PanStatus.BladeMode Mode
            )
        {
            return (Mode == PanStatus.BladeMode.Raised) || (Mode == PanStatus.BladeMode.Floating);
        }

        /// <summary>
        /// Sends a height to the front blade
        /// </summary>
        /// <param name="Value">New height command</param>
        private void SendFrontHeight
            (
            uint Value
            )
        {
            FrontHeightSent = Value;
            Controller.SetFrontCutValve(Value);
        }

        /// <summary>
        /// Sends a height to the rear blade
        /// </summary>
        /// <param name="Value">New height command</param>
        private void SendRearHeight
            (
            uint Value
            )
        {
            RearHeightSent = Value;
            Controller.SetRearCutValve(Value);
        }

        /// <summary>
        /// Sets the mode and height of the front blade
        /// </summary>
        /// <param name="Mode">New mode</param>
        /// <param name="Value">New height command</param>
        private void CommandFront
            (
            PanStatus.BladeMode Mode,
            uint Value
            )
        {
            // The height is sent before and after the mode. The controller ignores heights in manual, so when
            // leaving manual it has to arrive after the mode. Older firmware only accepts heights while
            // cutting, so when a cut ends it has to arrive before the mode
            SendFrontHeight(Value);
            CurrentEquipmentStatus!.FrontPan.Mode = Mode;
            Controller.SetFrontBladeMode(Mode);
            SendFrontHeight(Value);
        }

        /// <summary>
        /// Sets the mode and height of the rear blade
        /// </summary>
        /// <param name="Mode">New mode</param>
        /// <param name="Value">New height command</param>
        private void CommandRear
            (
            PanStatus.BladeMode Mode,
            uint Value
            )
        {
            // see CommandFront for why the height is sent twice
            SendRearHeight(Value);
            CurrentEquipmentStatus!.RearPan.Mode = Mode;
            Controller.SetRearBladeMode(Mode);
            SendRearHeight(Value);
        }

        /// <summary>
        /// Stops the front blade from cutting or filling, does nothing if it isn't
        /// </summary>
        private void StopFront
            (
            )
        {
            if ((CurrentEquipmentStatus == null) || !IsWorking(CurrentEquipmentStatus.FrontPan.Mode)) return;

            SetFrontToTransportState();
            OnFrontStoppedCutting?.Invoke();
        }

        /// <summary>
        /// Stops the rear blade from cutting or filling, does nothing if it isn't
        /// </summary>
        private void StopRear
            (
            )
        {
            if ((CurrentEquipmentStatus == null) || !IsWorking(CurrentEquipmentStatus.RearPan.Mode)) return;

            SetRearToTransportState();
            OnRearStoppedCutting?.Invoke();
        }

        /// <summary>
        /// Forgets any work that the rear blade is waiting to do
        /// </summary>
        private void CancelHandovers
            (
            )
        {
            EndCuttingHandover();
            FillingHandover = null;
            IsRearMirroringFront = false;
        }

        /// <summary>
        /// Stops waiting to cut with the rear blade, and raises it again if it was ready to cut
        /// </summary>
        private void EndCuttingHandover
            (
            )
        {
            CuttingHandover = null;

            if (!IsRearReady) return;
            IsRearReady = false;
            if ((CurrentEquipmentStatus != null) && IsTransporting(CurrentEquipmentStatus.RearPan.Mode)) SetRearToTransportState();
        }

        /// <summary>
        /// Starts cutting with the rear blade when it reaches the place that the front blade stopped cutting.
        /// Lowers it to just above the ground on the way, then starts early enough that it gets to the ground at the right place
        /// </summary>
        /// <param name="IsRearUsable">true if the location of the rear scraper can be used</param>
        private void ProcessCuttingHandover
            (
            bool IsRearUsable
            )
        {
            if (CuttingHandover == null)
            {
                PrepareRearToCut(IsRearUsable);
                return;
            }

            PanStatus Rear = CurrentEquipmentStatus!.RearPan;

            // the operator or another step has taken over either scraper
            if (!IsTransporting(Rear.Mode) || !IsTransporting(CurrentEquipmentStatus.FrontPan.Mode))
            {
                EndCuttingHandover();
                return;
            }

            if (!IsRearUsable) return;

            Handover.States State = CuttingHandover.Update(Rear.Fix);
            if (State == Handover.States.TurnedAway)
            {
                EndCuttingHandover();
                return;
            }

            double SpeedMps = Rear.Fix.Vector.Speedkph / 3.6;
            double LeadM = (SpeedMps >= LOOK_AHEAD_MIN_SPEED_MPS) && (Rear.BladeHeight > 0) ? RearResponse.GetTimeToReachS(0, -CurrentEquipmentSettings!.RearPan.MaxCutDepthMm) * SpeedMps : 0;

            if ((State == Handover.States.Reached) || (CuttingHandover.RemainingM <= LeadM))
            {
                // it is going down, so don't raise it
                IsRearReady = false;
                CuttingHandover = null;
                OnRequestRearBladeStartCutting?.Invoke();
            }
            else if (CuttingHandover.RemainingM <= GetRearReadyDistanceM())
            {
                LowerRearToReady();
            }
        }

        /// <summary>
        /// Lowers the rear blade to just above the ground when the front scraper is nearly full, because the rear will cut next.
        /// It can be too close behind the front to wait until the front stops
        /// </summary>
        /// <param name="IsRearUsable">true if the location of the rear scraper can be used</param>
        private void PrepareRearToCut
            (
            bool IsRearUsable
            )
        {
            PanStatus Front = CurrentEquipmentStatus!.FrontPan;
            PanStatus Rear = CurrentEquipmentStatus.RearPan;
            PanSettings FrontSettings = CurrentEquipmentSettings!.FrontPan;

            // front was stopped before it was full, so the rear isn't going to cut
            if (Front.Mode != PanStatus.BladeMode.AutoCutting)
            {
                EndCuttingHandover();
                return;
            }

            if (IsRearReady || !IsRearUsable || (Front.BladeHeight >= 0)) return;
            if (!FrontSettings.StopCuttingWhenFull || !CurrentEquipmentSettings.RearPan.Equipped || !CurrentEquipmentSettings.RearPan.AutoCutWhenFrontStops) return;

            // distance until the front is full at the depth it is cutting now
            double LoadPerMeterLCY = FrontSettings.WidthMm / 1000.0 * -Front.BladeHeight / 1000.0 * CUBIC_YARDS_PER_CUBIC_METER * CurrentEquipmentSettings.SoilSwellFactor;
            if (LoadPerMeterLCY <= 0) return;
            double UntilFullM = (FrontSettings.CapacityCY - Front.LoadLCY) / LoadPerMeterLCY;
            double BehindM = Haversine.Distance(Front.Fix.Latitude, Front.Fix.Longitude, Rear.Fix.Latitude, Rear.Fix.Longitude);

            if (UntilFullM + BehindM <= GetRearReadyDistanceM()) LowerRearToReady();
        }

        /// <summary>
        /// Gets how far from the start of its cut the rear blade has to start going to the ready height
        /// </summary>
        /// <returns>Distance in meters</returns>
        private double GetRearReadyDistanceM
            (
            )
        {
            // time to get to the ready height, and from there to the ground
            double TimeS = RearResponse.GetTimeToReachS(READY_HEIGHT_MM, READY_HEIGHT_MM) + RearResponse.GetDelayS(false) + (READY_HEIGHT_MM / RearResponse.GetSpeedMmS(false));

            return Math.Max(READY_DISTANCE_M, TimeS * CurrentEquipmentStatus!.RearPan.Fix.Vector.Speedkph / 3.6);
        }

        /// <summary>
        /// Lowers the rear blade to just above the ground if it is raised
        /// </summary>
        private void LowerRearToReady
            (
            )
        {
            if (IsRearReady || (CurrentEquipmentStatus!.RearPan.Mode != PanStatus.BladeMode.Raised)) return;

            IsRearReady = true;
            SendRearHeight((uint)(BLADE_HEIGHT_GROUND_LEVEL + Math.Min(READY_HEIGHT_MM, CurrentEquipmentSettings!.RearPan.MaxHeightMm)));
        }

        /// <summary>
        /// Returns the rear blade to its transport height after it was held at the height of the front blade.
        /// Waits for it to pass over the soil that the front blade spread
        /// </summary>
        /// <param name="IsRearUsable">true if the location of the rear scraper can be used</param>
        private void ProcessFillingHandover
            (
            bool IsRearUsable
            )
        {
            if (IsRearMirroringFront && (CurrentEquipmentStatus!.FrontPan.Mode != PanStatus.BladeMode.AutoFilling))
            {
                IsRearMirroringFront = false;
                FillingHandover = new Handover(CurrentEquipmentStatus.FrontPan.Fix);
            }

            if (FillingHandover == null) return;

            // rear scraper has been given something else to do, or the front is filling again
            if (!IsTransporting(CurrentEquipmentStatus!.RearPan.Mode) || (CurrentEquipmentStatus.FrontPan.Mode == PanStatus.BladeMode.AutoFilling))
            {
                FillingHandover = null;
                return;
            }

            if (!IsRearUsable) return;

            if (FillingHandover.Update(CurrentEquipmentStatus.RearPan.Fix) != Handover.States.Waiting)
            {
                FillingHandover = null;
                SetRearToTransportState();
            }
        }

        /// <summary>
        /// Sets the front blade to transportation state
        /// </summary>
        public void SetFrontToTransportState
            (
            )
        {
            lock (CalcLock)
            {
                SetFrontToTransportStateLocked();
            }
        }

        private void SetFrontToTransportStateLocked
            (
            )
        {
            if ((CurrentEquipmentSettings == null) || (CurrentEquipmentStatus == null)) return;

            // if no field data then raise to max height
            if (Field == null)
            {
                CommandFront(PanStatus.BladeMode.Raised, CurrentEquipmentSettings.FrontPan.MaxHeightMm + BLADE_HEIGHT_GROUND_LEVEL);
            }
            // carrying a load
            else if (CurrentEquipmentStatus.FrontPan.LoadLCY > 0)
            {
                if (CurrentEquipmentSettings.FrontPan.EndofCutting == PanSettings.EndOfCuttingOptions.Float)
                {
                    // float blade
                    CommandFront(PanStatus.BladeMode.Floating, BLADE_HEIGHT_GROUND_LEVEL);
                }
                else
                {
                    // raise blade
                    CommandFront(PanStatus.BladeMode.Raised, CurrentEquipmentSettings.FrontPan.MaxHeightMm + BLADE_HEIGHT_GROUND_LEVEL);
                }
            }
            // empty
            else
            {
                if (CurrentEquipmentSettings.FrontPan.EndofFilling == PanSettings.EndOfFillingOptions.Float)
                {
                    // float blade
                    CommandFront(PanStatus.BladeMode.Floating, BLADE_HEIGHT_GROUND_LEVEL);
                }
                else
                {
                    // raise blade
                    CommandFront(PanStatus.BladeMode.Raised, CurrentEquipmentSettings.FrontPan.MaxHeightMm + BLADE_HEIGHT_GROUND_LEVEL);
                }
            }
        }

        /// <summary>
        /// Sets the rear blade to it's transportation state
        /// </summary>
        public void SetRearToTransportState
            (
            )
        {
            lock (CalcLock)
            {
                SetRearToTransportStateLocked();
            }
        }

        private void SetRearToTransportStateLocked
            (
            )
        {
            if ((CurrentEquipmentSettings == null) || (CurrentEquipmentStatus == null)) return;

            // if no field data then raise to max height
            if (Field == null)
            {
                CommandRear(PanStatus.BladeMode.Raised, CurrentEquipmentSettings.RearPan.MaxHeightMm + BLADE_HEIGHT_GROUND_LEVEL);
            }
            // carrying a load
            else if (CurrentEquipmentStatus.RearPan.LoadLCY > 0)
            {
                if (CurrentEquipmentSettings.RearPan.EndofCutting == PanSettings.EndOfCuttingOptions.Float)
                {
                    // float blade
                    CommandRear(PanStatus.BladeMode.Floating, BLADE_HEIGHT_GROUND_LEVEL);
                }
                else
                {
                    // raise blade
                    CommandRear(PanStatus.BladeMode.Raised, CurrentEquipmentSettings.RearPan.MaxHeightMm + BLADE_HEIGHT_GROUND_LEVEL);
                }
            }
            // empty
            else
            {
                if (CurrentEquipmentSettings.RearPan.EndofFilling == PanSettings.EndOfFillingOptions.Float)
                {
                    // float blade
                    CommandRear(PanStatus.BladeMode.Floating, BLADE_HEIGHT_GROUND_LEVEL);
                }
                else
                {
                    // raise blade
                    CommandRear(PanStatus.BladeMode.Raised, CurrentEquipmentSettings.RearPan.MaxHeightMm + BLADE_HEIGHT_GROUND_LEVEL);
                }
            }
        }

        /// <summary>
        /// Perform the cutting calculations
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void CalcTimer_Elapsed(object? sender, System.Timers.ElapsedEventArgs e)
        {
            // skip this pass if the last one is still running
            if (!Monitor.TryEnter(CalcLock)) return;

            try
            {
                Calculate();
            }
            finally
            {
                Monitor.Exit(CalcLock);
            }
        }

        private void Calculate
            (
            )
        {
            if ((CurrentEquipmentSettings == null) || (CurrentEquipmentStatus == null)) return;

            UpdateResponses();

            if (Field == null) return;

            bool IsFrontUsable = IsUsable(CurrentEquipmentStatus.FrontPan.Fix);
            bool IsRearUsable = IsUsable(CurrentEquipmentStatus.RearPan.Fix);

            DateTime Now = DateTime.Now;
            if (IsFrontUsable) FrontLocationTime = Now;
            if (IsRearUsable) RearLocationTime = Now;

            // stop automatic control if we don't know where a working scraper is
            if (IsWorking(CurrentEquipmentStatus.FrontPan.Mode) && ((Now - FrontLocationTime).TotalMilliseconds >= LOCATION_LOST_PERIOD_MS))
            {
                StopFront();
                OnLocationLost?.Invoke();
            }
            if (IsWorking(CurrentEquipmentStatus.RearPan.Mode) && ((Now - RearLocationTime).TotalMilliseconds >= LOCATION_LOST_PERIOD_MS))
            {
                StopRear();
                OnLocationLost?.Invoke();
            }

            ProcessFillingHandover(IsRearUsable);
            ProcessCuttingHandover(IsRearUsable);

            // for short gaps in the location the blades stay at the last height

            // front blade is set to auto cutting
            if (IsFrontUsable && (CurrentEquipmentStatus.FrontPan.Mode == PanStatus.BladeMode.AutoCutting))
            {
                // if we need to stop cutting when scraper is full and scraper is full, then stop cutting
                if (CurrentEquipmentSettings.FrontPan.StopCuttingWhenFull &&
                    (CurrentEquipmentStatus.FrontPan.LoadLCY >= CurrentEquipmentSettings.FrontPan.CapacityCY))
                {
                    SetFrontToTransportState();

                    OnFrontStoppedCutting?.Invoke();

                    // if we need to arm the rear blade to start cutting
                    if (CurrentEquipmentSettings.RearPan.Equipped && CurrentEquipmentSettings.RearPan.AutoCutWhenFrontStops)
                    {
                        // start when the rear blade gets to where the front blade stopped
                        CuttingHandover = new Handover(CurrentEquipmentStatus.FrontPan.Fix);
                    }
                }
                else
                {
                    SendFrontHeight(GetWorkingHeight(Field.FrontSweep, CurrentEquipmentSettings.FrontPan, CurrentEquipmentStatus.FrontPan, FrontResponse, true, out _));
                }
            }

            // rear blade is set to auto cutting
            if (IsRearUsable && (CurrentEquipmentStatus.RearPan.Mode == PanStatus.BladeMode.AutoCutting))
            {
                // if we need to stop cutting when scraper is full and scraper is full, then stop cutting
                if (CurrentEquipmentSettings.RearPan.StopCuttingWhenFull &&
                    (CurrentEquipmentStatus.RearPan.LoadLCY >= CurrentEquipmentSettings.RearPan.CapacityCY))
                {
                    SetRearToTransportState();

                    OnRearStoppedCutting?.Invoke();
                }
                else
                {
                    SendRearHeight(GetWorkingHeight(Field.RearSweep, CurrentEquipmentSettings.RearPan, CurrentEquipmentStatus.RearPan, RearResponse, true, out _));
                }
            }

            // front blade is set to auto filling
            if (IsFrontUsable && (CurrentEquipmentStatus.FrontPan.Mode == PanStatus.BladeMode.AutoFilling))
            {
                uint Value = GetWorkingHeight(Field.FrontSweep, CurrentEquipmentSettings.FrontPan, CurrentEquipmentStatus.FrontPan, FrontResponse, false, out bool IsWorkNeeded);
                SendFrontHeight(Value);

                // rear scraper mirrors height, unless the operator or its own work is controlling it
                if (IsWorkNeeded && CurrentEquipmentSettings.RearPan.Equipped && IsTransporting(CurrentEquipmentStatus.RearPan.Mode))
                {
                    SendRearHeight(Value);
                    IsRearMirroringFront = true;
                }
            }

            // rear blade is set to auto filling
            if (IsRearUsable && (CurrentEquipmentStatus.RearPan.Mode == PanStatus.BladeMode.AutoFilling))
            {
                SendRearHeight(GetWorkingHeight(Field.RearSweep, CurrentEquipmentSettings.RearPan, CurrentEquipmentStatus.RearPan, RearResponse, false, out _));
            }
        }

        /// <summary>
        /// Updates how long the blades take to move from what they are doing now
        /// </summary>
        private void UpdateResponses
            (
            )
        {
            DateTime Now = DateTime.Now;
            PanStatus Front = CurrentEquipmentStatus!.FrontPan;
            PanStatus Rear = CurrentEquipmentStatus.RearPan;

            double? FrontCommandMm = (Front.Mode == PanStatus.BladeMode.Manual) ? null : (int)FrontHeightSent - BLADE_HEIGHT_GROUND_LEVEL;
            double? RearCommandMm = (Rear.Mode == PanStatus.BladeMode.Manual) ? null : (int)RearHeightSent - BLADE_HEIGHT_GROUND_LEVEL;
            FrontResponse.Update(FrontCommandMm, Front.BladeHeight, Now);
            RearResponse.Update(RearCommandMm, Rear.BladeHeight, Now);
        }

        /// <summary>
        /// Gets the height a blade should be at to work a bin
        /// </summary>
        /// <param name="Sweep">Ground the blade has passed over</param>
        /// <param name="Settings">Settings for the scraper</param>
        /// <param name="WorkBin">Bin to work or null for outside of the field</param>
        /// <param name="IsCutting">true if cutting, false if filling</param>
        /// <returns>Height above the ground in millimeters, zero if no work is needed, or null if outside of the field</returns>
        private static double? GetBinHeightMm
            (
            BladeSweep Sweep,
            PanSettings Settings,
            Bin? WorkBin,
            bool IsCutting
            )
        {
            if ((WorkBin == null) || (WorkBin.CurrentElevationM == Field.BIN_NO_DATA_SENTINEL)) return null;

            // part of this bin may already be worked, use the height of the ground in front of the blade
            double NeededMm = (WorkBin.TargetElevationM - Sweep.GetHeightBeforePassM(WorkBin)) * 1000.0;

            // float on the surface if it needs the opposite, and never do more than the limit in one pass
            return IsCutting ? -Math.Clamp(-NeededMm, 0, Settings.MaxCutDepthMm) : Math.Clamp(NeededMm, 0, Settings.MaxFillDepthMm);
        }

        /// <summary>
        /// Gets the height to send to a blade that is cutting or filling.
        /// Allows for how long the blade takes to move by looking at the ground it is about to reach.
        /// Where it can't keep up it leaves the ground too high when cutting and too low when filling, so it
        /// never cuts below or fills above the design
        /// </summary>
        /// <param name="Sweep">Ground the blade has passed over</param>
        /// <param name="Settings">Settings for the scraper</param>
        /// <param name="Status">Status of the scraper</param>
        /// <param name="Response">How long the blade takes to move</param>
        /// <param name="IsCutting">true if cutting, false if filling</param>
        /// <param name="IsWorkNeeded">On return is true if the ground at the blade needs work</param>
        /// <returns>Height command for the controller</returns>
        private uint GetWorkingHeight
            (
            BladeSweep Sweep,
            PanSettings Settings,
            PanStatus Status,
            BladeResponse Response,
            bool IsCutting,
            out bool IsWorkNeeded
            )
        {
            double? HeightMm = GetBinHeightMm(Sweep, Settings, Field!.LatLonToBin(Status.Fix.Latitude, Status.Fix.Longitude), IsCutting);
            IsWorkNeeded = (HeightMm != null) && (HeightMm != 0);

            // outside of field or no data
            if (HeightMm == null) return Settings.MaxHeightMm + BLADE_HEIGHT_GROUND_LEVEL;

            double SpeedMps = Status.Fix.Vector.Speedkph / 3.6;
            if (SpeedMps >= LOOK_AHEAD_MIN_SPEED_MPS)
            {
                // moving the blade up does less work when cutting, and more when filling
                bool LessIsUp = IsCutting;
                double Sign = IsCutting ? 1 : -1;

                // the blade doesn't start to go deeper until after the delay, so use the height needed there
                double MoreWorkM = SpeedMps * Response.GetDelayS(!LessIsUp);

                // going to no work at all takes the longest
                double FurthestM = SpeedMps * (Response.GetDelayS(LessIsUp) + (Math.Abs(Status.BladeHeight) / Response.GetSpeedMmS(LessIsUp)));
                FurthestM = Math.Min(Math.Max(FurthestM, MoreWorkM), LOOK_AHEAD_MAX_M);

                HeightMm = GetHeightAheadMm(Sweep, Settings, Status, IsCutting, MoreWorkM);

                for (double DistanceM = 0; DistanceM <= FurthestM; DistanceM += LOOK_AHEAD_STEP_M)
                {
                    double AheadMm = GetHeightAheadMm(Sweep, Settings, Status, IsCutting, DistanceM);
                    // does it need less work there
                    if (Sign * AheadMm <= Sign * HeightMm.Value) continue;

                    double ToMoveMm = Sign * (AheadMm - Status.BladeHeight);
                    if (DistanceM < MoreWorkM)
                    {
                        // the blade stays where it is until after this place, which is fine unless it is already too deep
                        if (ToMoveMm > 0) HeightMm = AheadMm;
                    }
                    else
                    {
                        // start moving if there is only just enough time left to get there
                        double NeededS = Response.GetDelayS(LessIsUp) + (Math.Max(0, ToMoveMm) / Response.GetSpeedMmS(LessIsUp));
                        if (DistanceM <= NeededS * SpeedMps) HeightMm = AheadMm;
                    }
                }
            }

            // drop the fraction so that it rounds towards the surface
            return (uint)(BLADE_HEIGHT_GROUND_LEVEL + (int)HeightMm.Value);
        }

        /// <summary>
        /// Gets the height a blade should be at when it gets to a place in front of it
        /// </summary>
        /// <param name="Sweep">Ground the blade has passed over</param>
        /// <param name="Settings">Settings for the scraper</param>
        /// <param name="Status">Status of the scraper</param>
        /// <param name="IsCutting">true if cutting, false if filling</param>
        /// <param name="DistanceM">Distance in front of the blade in meters</param>
        /// <returns>Height above the ground in millimeters, on the surface for places outside of the field</returns>
        private double GetHeightAheadMm
            (
            BladeSweep Sweep,
            PanSettings Settings,
            PanStatus Status,
            bool IsCutting,
            double DistanceM
            )
        {
            double Latitude = Status.Fix.Latitude;
            double Longitude = Status.Fix.Longitude;
            Haversine.MoveDistanceBearing(ref Latitude, ref Longitude, Status.Fix.Vector.TrackTrueDeg, DistanceM);

            return GetBinHeightMm(Sweep, Settings, Field!.LatLonToBin(Latitude, Longitude), IsCutting) ?? 0;
        }

        /// <summary>
        /// Takes control of a blade to calibrate it
        /// </summary>
        /// <param name="IsFront">true for front blade, false for rear</param>
        public void StartCalibration
            (
            bool IsFront
            )
        {
            lock (CalcLock)
            {
                CancelHandovers();

                // hold it where it is
                uint Value = (uint)(BLADE_HEIGHT_GROUND_LEVEL + (IsFront ? CurrentEquipmentStatus!.FrontPan : CurrentEquipmentStatus!.RearPan).BladeHeight);
                if (IsFront) CommandFront(PanStatus.BladeMode.Raised, Value); else CommandRear(PanStatus.BladeMode.Raised, Value);
            }
        }

        /// <summary>
        /// Moves a blade that is being calibrated
        /// </summary>
        /// <param name="IsFront">true for front blade, false for rear</param>
        /// <param name="HeightMm">Height to move to in millimeters above the ground</param>
        public void MoveForCalibration
            (
            bool IsFront,
            int HeightMm
            )
        {
            lock (CalcLock)
            {
                uint Value = (uint)(BLADE_HEIGHT_GROUND_LEVEL + HeightMm);
                if (IsFront) SendFrontHeight(Value); else SendRearHeight(Value);
            }
        }

        /// <summary>
        /// Ends the calibration of a blade and puts it in manual
        /// </summary>
        /// <param name="IsFront">true for front blade, false for rear</param>
        public void EndCalibration
            (
            bool IsFront
            )
        {
            lock (CalcLock)
            {
                // the controller holds a blade where it is when it changes to manual
                if (IsFront)
                {
                    CurrentEquipmentStatus!.FrontPan.Mode = PanStatus.BladeMode.Manual;
                    Controller.SetFrontBladeMode(PanStatus.BladeMode.Manual);
                }
                else
                {
                    CurrentEquipmentStatus!.RearPan.Mode = PanStatus.BladeMode.Manual;
                    Controller.SetRearBladeMode(PanStatus.BladeMode.Manual);
                }
            }

            OnCalibrationEnded?.Invoke(IsFront);
        }

        /// <summary>
        /// Manually sets the height of the front blade
        /// </summary>
        /// <param name="HeightMm">New blade height in mm</param>
        /// <param name="EnforceLimits">true to enforce blade limits, false to ignore limits</param>
        public void SetFrontBladeHeight
            (
            int HeightMm,
            bool EnforceLimits = true
            )
        {
            if (EnforceLimits)
            {
                if (HeightMm < CurrentEquipmentSettings!.FrontPan.MinHeightMm)
                {
                    HeightMm = (int)(CurrentEquipmentSettings!.FrontPan.MinHeightMm);
                }

                if (HeightMm > CurrentEquipmentSettings!.FrontPan.MaxHeightMm)
                {
                    HeightMm = (int)(CurrentEquipmentSettings!.FrontPan.MaxHeightMm);
                }
            }

            SendFrontHeight((uint)(BLADE_HEIGHT_GROUND_LEVEL + HeightMm));
        }

        /// <summary>
        /// Manually sets the height of the rear blade
        /// </summary>
        /// <param name="HeightMm">New blade height in mm</param>
        /// <param name="EnforceLimits">true to enforce blade limits, false to ignore limits</param>
        public void SetRearBladeHeight
            (
            int HeightMm,
            bool EnforceLimits = true
            )
        {
            if (EnforceLimits)
            {
                if (HeightMm < CurrentEquipmentSettings!.RearPan.MinHeightMm)
                {
                    HeightMm = (int)(CurrentEquipmentSettings!.RearPan.MinHeightMm);
                }

                if (HeightMm > CurrentEquipmentSettings!.RearPan.MaxHeightMm)
                {
                    HeightMm = (int)(CurrentEquipmentSettings!.RearPan.MaxHeightMm);
                }
            }

            SendRearHeight((uint)(BLADE_HEIGHT_GROUND_LEVEL + HeightMm));
        }

        /// <summary>
        /// Sets the field to cut
        /// </summary>
        /// <param name="NewField">Field to cut or null for no field</param>
        public void SetField
            (
            Field? NewField
            )
        {
            lock (CalcLock)
            {
                // the work in progress belongs to the old field
                StopFront();
                StopRear();
                CancelHandovers();

                this.Field = NewField;
            }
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

            lock (CalcLock)
            {
                FrontResponse.SetConfiguration(Settings.FrontBlade);
                RearResponse.SetConfiguration(Settings.RearBlade);
            }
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
    }
}
