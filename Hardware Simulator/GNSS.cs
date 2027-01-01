using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

using Timer = System.Windows.Forms.Timer;

namespace HardwareSim
{
    internal enum RTKQuality
    {
        NotValid = 0,
        BasicFix = 1,
        DGPS = 2,
        RTKFix = 4,
        RTKFloat = 5
    }

    internal class GNSSData
    {
        public double Latitude;
        public double Longitude;
        public double Altitude;
        public RTKQuality RTKQuality;

        // direction of movement
        public double TrueHeading;
        public double SpeedMPH;
    }

    internal class GNSS
    {
        /// <summary>
        /// time between calculations in millseconds
        /// </summary>
        private const int CALC_PERIOD_MS = 50;

        // number of taps to get to full lock
        private static readonly int MaxSteeringSteps = (int)Math.Ceiling(EquipmentModel.MaxSteeringDeg / STEERING_STEP_DEG);

        // change in steering angle for each tap on a steering button. The steering goes back by one tap every half second
        private const double STEERING_STEP_DEG = 2.5;
        private const int STEERING_DAMPENING = 1;

        // how fast the front wheels can turn
        private const double STEERING_RATE_DEG_S = 20.0;

        // steering angle for each degree that is left of a turn when steering by itself, to straighten up at the end
        private const double AUTO_STEER_GAIN = 0.6;

        // a turn of this much or more is made as tight as possible, smaller turns are wider and faster
        private const double TIGHTEST_TURN_DEG = 90.0;

        // finished turning when the heading is this close
        private const double TURN_DONE_DEG = 1.0;

        // speed in the tightest turn. Between this and driving straight the speed changes linearly with the steering angle
        private const double TIGHTEST_TURN_MPH = 4.0;

        private const double ACCELERATION_MPH_S = 1.75;
        private const double BRAKING_MPH_S = 5.0;

        private const double MPH_TO_MPS = 0.44704;

        // longest time to move for in one go, if the computer stops for longer then so does the tractor
        private const double MAX_STEP_S = 0.5;

        public GNSSData TractorGNSS = new GNSSData();
        public GNSSData FrontGNSS = new GNSSData();
        public GNSSData RearGNSS = new GNSSData();

        public event Action<string> OnNewTractorFix = null;
        public event Action<string> OnNewFrontFix = null;
        public event Action<string> OnNewRearFix = null;
        public event Action<IMUValue> OnNewTractorIMU = null;
        public event Action<IMUValue> OnNewFrontIMU = null;
        public event Action<IMUValue> OnNewRearIMU = null;

        private Timer GNSSUpdateTimer;
        private Timer IMUUpdateTimer;
        private Timer CalcTimer;
        private Timer TurnTimer;
        private IMUValue TractorIMU;
        private IMUValue FrontIMU;
        private IMUValue RearIMU;
        private int TurnHeadingChange;
        private int StraightenSteeringCounter;

        private readonly EquipmentModel Equipment = new EquipmentModel();
        private readonly Stopwatch MoveTimer = new Stopwatch();
        private readonly object MoveLock = new object();

        // speed the driver wants when driving straight
        private double StraightSpeedMPH = 0;
        // angle of the front wheels, positive is right
        private double SteeringDeg = 0;
        // heading to steer to by itself or null if using the buttons
        private double? AutoHeadingDeg = null;
        // steering angle for the turn that is being made by itself
        private double AutoTurnSteeringDeg = 0;

        // time that the locations are for
        private DateTime MoveTime = DateTime.UtcNow;

        public GNSS
            (
            )
        {
            GNSSUpdateTimer = new Timer();
            GNSSUpdateTimer.Interval = 100;
            GNSSUpdateTimer.Tick += GNSSUpdateTimer_Tick;

            IMUUpdateTimer = new Timer();
            IMUUpdateTimer.Interval = 50;
            IMUUpdateTimer.Tick += IMUUpdateTimer_Tick;

            CalcTimer = new Timer();
            CalcTimer.Interval = CALC_PERIOD_MS;
            CalcTimer.Tick += CalcTimer_Tick;

            TurnTimer = new Timer();
            TurnTimer.Interval = 500;
            TurnTimer.Tick += TurnTimer_Tick;

            TractorIMU = new IMUValue();

            // fixme - remove
            TractorIMU.Pitch = 0;
            TractorIMU.Roll = 0;
            TractorIMU.Heading = 0;
            TractorIMU.YawRate = 0;
            TractorIMU.CalibrationStatus = IMUValue.Calibration.Good;

            FrontIMU = new IMUValue();

            FrontIMU.Pitch = 0;
            FrontIMU.Roll = 0;
            FrontIMU.Heading = 0;
            FrontIMU.YawRate = 0;
            FrontIMU.CalibrationStatus = IMUValue.Calibration.Good;

            RearIMU = new IMUValue();

            RearIMU.Pitch = 0;
            RearIMU.Roll = 0;
            RearIMU.Heading = 0;
            RearIMU.YawRate = 0;
            RearIMU.CalibrationStatus = IMUValue.Calibration.Good;

            TractorGNSS.SpeedMPH = 0;
            TractorGNSS.TrueHeading = 0;

            TurnHeadingChange = 0;

            MoveTimer.Start();
        }

        /// <summary>
        /// Called frequency to update the tractor and scraper locations
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void CalcTimer_Tick(object? sender, EventArgs e)
        {
            Move();
        }

        private void IMUUpdateTimer_Tick(object? sender, EventArgs e)
        {
            OnNewTractorIMU?.Invoke(TractorIMU);
            OnNewFrontIMU?.Invoke(FrontIMU);
            OnNewRearIMU?.Invoke(RearIMU);
        }

        private void GNSSUpdateTimer_Tick(object? sender, EventArgs e)
        {
            // send where everything is now, not where it was when the other timer last ran
            Move();

            OnNewTractorFix?.Invoke(GetNMEAGNGGAString(TractorGNSS));
            OnNewTractorFix?.Invoke(GetNMEAGNVTGString(TractorGNSS));

            OnNewFrontFix?.Invoke(GetNMEAGNGGAString(FrontGNSS));
            OnNewFrontFix?.Invoke(GetNMEAGNVTGString(FrontGNSS));

            OnNewRearFix?.Invoke(GetNMEAGNGGAString(RearGNSS));
            OnNewRearFix?.Invoke(GetNMEAGNVTGString(RearGNSS));
        }

        /// <summary>
        /// Moves the tractor and scrapers by the time since the last call.
        /// Uses the real time because the timers are not accurate
        /// </summary>
        private void Move
            (
            )
        {
            lock (MoveLock)
            {
                double Seconds = Math.Min(MoveTimer.Elapsed.TotalSeconds, MAX_STEP_S);
                MoveTimer.Restart();
                MoveTime = DateTime.UtcNow;

                // turn the front wheels
                double WantedDeg = TurnHeadingChange * STEERING_STEP_DEG;
                if (AutoHeadingDeg != null)
                {
                    double ErrorDeg = Math.IEEERemainder(AutoHeadingDeg.Value - Equipment.Tractor.HeadingDeg, 360.0);
                    if (Math.Abs(ErrorDeg) <= TURN_DONE_DEG) AutoTurnSteeringDeg = 0;
                    double LimitDeg = Math.Max(AutoTurnSteeringDeg, TURN_DONE_DEG);
                    WantedDeg = Math.Clamp(ErrorDeg * AUTO_STEER_GAIN, -LimitDeg, LimitDeg);
                }
                WantedDeg = Math.Clamp(WantedDeg, -EquipmentModel.MaxSteeringDeg, EquipmentModel.MaxSteeringDeg);

                // slow down for the turn and stay at that speed until it is finished
                double TurnSpeedMPH = GetTurnSpeedMPH(StraightSpeedMPH, Math.Max(Math.Max(Math.Abs(SteeringDeg), Math.Abs(WantedDeg)), AutoTurnSteeringDeg));
                double RateMPHS = (TurnSpeedMPH > TractorGNSS.SpeedMPH) ? ACCELERATION_MPH_S : BRAKING_MPH_S;
                TractorGNSS.SpeedMPH = MoveTowards(TractorGNSS.SpeedMPH, TurnSpeedMPH, RateMPHS * Seconds);

                // don't steer harder than the speed allows, so it slows down before it turns
                double AllowedDeg = GetAllowedSteeringDeg(StraightSpeedMPH, TractorGNSS.SpeedMPH);
                SteeringDeg = MoveTowards(SteeringDeg, Math.Clamp(WantedDeg, -AllowedDeg, AllowedDeg), STEERING_RATE_DEG_S * Seconds);

                Equipment.Move(TractorGNSS.SpeedMPH * MPH_TO_MPS, SteeringDeg, Seconds);

                double Lat = TractorGNSS.Latitude;
                double Lon = TractorGNSS.Longitude;
                OffsetLocation(ref Lat, ref Lon, Equipment.MovedEastM, Equipment.MovedNorthM);
                TractorGNSS.Latitude = Lat;
                TractorGNSS.Longitude = Lon;
                TractorGNSS.TrueHeading = Equipment.Tractor.CourseDeg;

                UpdateScraper(FrontGNSS, Equipment.Front);
                UpdateScraper(RearGNSS, Equipment.Rear);
            }
        }

        /// <summary>
        /// Gets the speed to drive at in a turn
        /// </summary>
        /// <param name="StraightMPH">Speed when driving straight</param>
        /// <param name="SteeringDeg">Angle of the front wheels</param>
        /// <returns>Speed in MPH</returns>
        private static double GetTurnSpeedMPH
            (
            double StraightMPH,
            double SteeringDeg
            )
        {
            if (StraightMPH <= TIGHTEST_TURN_MPH) return StraightMPH;

            return StraightMPH - ((StraightMPH - TIGHTEST_TURN_MPH) * Math.Min(1, SteeringDeg / EquipmentModel.MaxSteeringDeg));
        }

        /// <summary>
        /// Gets the hardest that the tractor can steer at a speed, the opposite of GetTurnSpeedMPH
        /// </summary>
        /// <param name="StraightMPH">Speed when driving straight</param>
        /// <param name="SpeedMPH">Current speed</param>
        /// <returns>Largest angle of the front wheels</returns>
        private static double GetAllowedSteeringDeg
            (
            double StraightMPH,
            double SpeedMPH
            )
        {
            if (SpeedMPH <= TIGHTEST_TURN_MPH) return EquipmentModel.MaxSteeringDeg;
            if (SpeedMPH >= StraightMPH) return 0;

            return EquipmentModel.MaxSteeringDeg * (StraightMPH - SpeedMPH) / (StraightMPH - TIGHTEST_TURN_MPH);
        }

        /// <summary>
        /// Updates the location and movement of a scraper
        /// </summary>
        /// <param name="Data">Data to update</param>
        /// <param name="Body">Scraper in the model</param>
        private void UpdateScraper
            (
            GNSSData Data,
            EquipmentModel.Body Body
            )
        {
            double Lat = TractorGNSS.Latitude;
            double Lon = TractorGNSS.Longitude;
            OffsetLocation(ref Lat, ref Lon, Body.EastM, Body.NorthM);
            Data.Latitude = Lat;
            Data.Longitude = Lon;
            Data.Altitude = TractorGNSS.Altitude;
            Data.RTKQuality = TractorGNSS.RTKQuality;
            Data.TrueHeading = Body.CourseDeg;
            Data.SpeedMPH = Body.SpeedMps / MPH_TO_MPS;
        }

        /// <summary>
        /// Moves a location by a short distance, on the WGS84 ellipsoid
        /// </summary>
        /// <param name="Lat">Latitude in degrees</param>
        /// <param name="Lon">Longitude in degrees</param>
        /// <param name="EastM">Distance east in meters</param>
        /// <param name="NorthM">Distance north in meters</param>
        private static void OffsetLocation
            (
            ref double Lat,
            ref double Lon,
            double EastM,
            double NorthM
            )
        {
            const double RADIUS_M = 6378137.0;
            const double ECCENTRICITY_SQUARED = 0.00669437999014;

            double LatRad = Lat * Math.PI / 180.0;
            double W = Math.Sqrt(1 - ECCENTRICITY_SQUARED * Math.Sin(LatRad) * Math.Sin(LatRad));
            double EastRadiusM = RADIUS_M / W;
            double NorthRadiusM = RADIUS_M * (1 - ECCENTRICITY_SQUARED) / (W * W * W);

            Lat += NorthM / NorthRadiusM * 180.0 / Math.PI;
            Lon += EastM / (EastRadiusM * Math.Cos(LatRad)) * 180.0 / Math.PI;
        }

        private static double MoveTowards(double Current, double Target, double MaxChange)
        {
            return Current + Math.Clamp(Target - Current, -MaxChange, MaxChange);
        }

        public void SetTractorLocation
            (
            double Latitude,
            double Longitude,
            double Altitude,
            RTKQuality RTKQuality,
            bool CalcScraperInitialLocations
            )
        {
            lock (MoveLock)
            {
                this.TractorGNSS.Latitude = Latitude;
                this.TractorGNSS.Longitude = Longitude;
                this.TractorGNSS.Altitude = Altitude;
                this.TractorGNSS.RTKQuality = RTKQuality;

                if (CalcScraperInitialLocations)
                {
                    // straight behind the tractor
                    Equipment.Straighten(Equipment.Tractor.HeadingDeg);
                }

                UpdateScraper(FrontGNSS, Equipment.Front);
                UpdateScraper(RearGNSS, Equipment.Rear);
            }
        }

        /// <summary>
        /// Gets an NMEA-0183 string represending the current heading and speed
        /// </summary>
        /// <param name="Data">Data to convert into string</param>
        /// <returns>GNVTG string</returns>
        private string GetNMEAGNVTGString
            (
            GNSSData Data
            )
        {
            // Magnetic declination: -1.43 degrees
            const double magneticDeclination = -1.483333;

            // Calculate magnetic heading from true heading
            double magHeading = Data.TrueHeading - magneticDeclination;
            
            // Normalize heading to 0-360 range
            while (magHeading < 0) magHeading += 360.0;
            while (magHeading >= 360) magHeading -= 360.0;
            
            // Normalize true heading to 0-360 range
            double trueHeadingNormalized = Data.TrueHeading;
            while (trueHeadingNormalized < 0) trueHeadingNormalized += 360.0;
            while (trueHeadingNormalized >= 360) trueHeadingNormalized -= 360.0;

            // Convert speed from kph to knots (1 knot = 1.852 kph)
            double Speedkph = Data.SpeedMPH * 1.60934;
            double SpeedKnots = Speedkph / 1.852;

            // Build the NMEA sentence without checksum
            // Format: $GNVTG,trueHeading,T,magneticHeading,M,speedKnots,N,speedKph,K,mode*checksum
            string sentence = string.Format("$GNVTG,{0:F2},T,{1:F2},M,{2:F2},N,{3:F2},K,D",
                trueHeadingNormalized,
                magHeading,
                SpeedKnots,
                Speedkph);

            // Calculate checksum (XOR of all characters between $ and *)
            byte checksum = 0;
            for (int i = 1; i < sentence.Length; i++)
            {
                checksum ^= (byte)sentence[i];
            }

            // Append checksum
            return sentence + "*" + checksum.ToString("X2");
        }

        /// <summary>
        /// Gets an NMEA-0183 string representing the current location, altitude and fix type
        /// </summary>
        /// <param name="Data">Data to convert into string</param>
        /// <returns>GNGGA string</returns>
        private string GetNMEAGNGGAString
            (
            GNSSData Data
            )
        {
            // UTC time of the location in HHMMSS.SSS format, the same for the tractor and both scrapers
            string timeString = MoveTime.ToString("HHmmss.fff", System.Globalization.CultureInfo.InvariantCulture);

            // Convert latitude from decimal degrees to DDMM.MMMMMM format
            double absLat = Math.Abs(Data.Latitude);
            int latDegrees = (int)absLat;
            double latMinutes = (absLat - latDegrees) * 60.0;
            string latString = string.Format("{0:00}{1:00.000000}", latDegrees, latMinutes);
            string latDirection = Data.Latitude >= 0 ? "N" : "S";

            // Convert longitude from decimal degrees to DDDMM.MMMMMM format
            double absLon = Math.Abs(Data.Longitude);
            int lonDegrees = (int)absLon;
            double lonMinutes = (absLon - lonDegrees) * 60.0;
            string lonString = string.Format("{0:000}{1:00.000000}", lonDegrees, lonMinutes);
            string lonDirection = Data.Longitude >= 0 ? "E" : "W";

            // Quality indicator (0-6, using TractorRTKQuality)
            int quality = (int)Data.RTKQuality;

            // Number of satellites (default to 12)
            int numSV = 12;

            // HDOP (Horizontal Dilution of Precision, default to 1.0)
            double hdop = 1.0;

            // Altitude in meters
            double altitude = Data.Altitude;

            // Geoid separation (default to 0.0)
            double geoidSep = 0.0;

            // Age of differential GPS data (empty if not used)
            string diffAge = "";

            // Reference station ID (empty if not used)
            string diffStation = "";

            // Build the NMEA sentence without checksum
            string sentence = string.Format("$GNGGA,{0},{1},{2},{3},{4},{5},{6},{7:F2},{8:F3},M,{9:F3},M,{10},{11}",
                timeString,
                latString,
                latDirection,
                lonString,
                lonDirection,
                quality,
                numSV,
                hdop,
                altitude,
                geoidSep,
                diffAge,
                diffStation);

            // Calculate checksum (XOR of all characters between $ and *)
            byte checksum = 0;
            for (int i = 1; i < sentence.Length; i++)
            {
                checksum ^= (byte)sentence[i];
            }

            // Append checksum
            return sentence + "*" + checksum.ToString("X2");
        }

        public void Start
            (
            )
        {
            GNSSUpdateTimer.Start();
            IMUUpdateTimer.Start();
            CalcTimer.Start();
            TurnTimer.Start();
        }

        public void IncreaseSpeed
            (
            )
        {
            StraightSpeedMPH += 1;
        }

        public void DecreaseSpeed
            (
            )
        {
            StraightSpeedMPH = Math.Max(0, StraightSpeedMPH - 1);
        }

        /// <summary>
        /// Steers to a heading by itself until StopAutoSteer is called
        /// </summary>
        /// <param name="HeadingDeg">Heading in degrees</param>
        /// <param name="SpeedMPH">Speed when driving straight, it goes slower in turns</param>
        public void AutoSteer
            (
            double HeadingDeg,
            double SpeedMPH
            )
        {
            // the size of the turn decides how tight it is, and so how fast
            if (HeadingDeg != AutoHeadingDeg)
            {
                double TurnDeg = Math.Abs(Math.IEEERemainder(HeadingDeg - Equipment.Tractor.HeadingDeg, 360.0));
                AutoTurnSteeringDeg = EquipmentModel.MaxSteeringDeg * Math.Min(1, TurnDeg / TIGHTEST_TURN_DEG);
            }

            AutoHeadingDeg = HeadingDeg;
            StraightSpeedMPH = SpeedMPH;
        }

        /// <summary>
        /// Goes back to using the buttons, straight on at the current speed
        /// </summary>
        public void StopAutoSteer
            (
            )
        {
            AutoHeadingDeg = null;
            AutoTurnSteeringDeg = 0;
            TurnHeadingChange = 0;
            StraightSpeedMPH = Math.Round(TractorGNSS.SpeedMPH);
        }

        public void TurnLeft
            (
            )
        {
            if (TurnHeadingChange > 0)
            {
                TurnHeadingChange = 0;
            }
            else
            {
                TurnHeadingChange = Math.Max(TurnHeadingChange - 1, -MaxSteeringSteps);
            }
            StraightenSteeringCounter = STEERING_DAMPENING;
        }

        public void TurnRight
            (
            )
        {
            if (TurnHeadingChange < 0)
            {
                TurnHeadingChange = 0;
            }
            else
            {
                TurnHeadingChange = Math.Min(TurnHeadingChange + 1, MaxSteeringSteps);
            }
            StraightenSteeringCounter = STEERING_DAMPENING;
        }

        private void TurnTimer_Tick(object? sender, EventArgs e)
        {
            if (--StraightenSteeringCounter == 0)
            {
                if (TurnHeadingChange > 0) TurnHeadingChange -= 1;
                else if (TurnHeadingChange < 0) TurnHeadingChange += 1;

                StraightenSteeringCounter = STEERING_DAMPENING;
            }
        }
    }
}
