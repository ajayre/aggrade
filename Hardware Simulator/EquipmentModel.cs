using System;

namespace HardwareSim
{
    /// <summary>
    /// Movement of a tractor pulling two scrapers.
    /// The tractor steers with its front wheels. Each scraper is pulled by a hitch and its wheels can only roll
    /// in the direction it points, so in a turn it cuts the corner like a real one.
    /// Only the headings are stored, and the locations are worked out from them, so the distances between the
    /// tractor and the scrapers can never change
    /// </summary>
    internal class EquipmentModel
    {
        /// <summary>
        /// Movement of one antenna
        /// </summary>
        public class Body
        {
            // location in meters from the tractor antenna
            public double EastM;
            public double NorthM;

            // direction that it points, in degrees
            public double HeadingDeg;

            // direction that the antenna moves, not the same as the heading for a blade in a turn
            public double CourseDeg;
            public double SpeedMps;
        }

        // distances when everything is in a straight line. The antennas on the scrapers are above the blades
        public const double TRACTOR_TO_FRONT_BLADE_M = 5.0;
        public const double FRONT_BLADE_TO_REAR_BLADE_M = 5.0;

        // fixme - measure these. The tractor antenna is taken to be above the rear axle
        private const double TRACTOR_TO_HITCH_M = 2.0;
        private const double BLADE_TO_WHEELS_M = 1.5;
        private const double BLADE_TO_HITCH_M = 2.0;
        private const double WHEELBASE_M = 3.0;

        /// <summary>
        /// Tightest turn of the tractor, half of the turning circle in the haul planner
        /// </summary>
        public const double MIN_TURNING_RADIUS_M = 6.85;

        /// <summary>
        /// Angle of the front wheels in the tightest turn
        /// </summary>
        public static readonly double MaxSteeringDeg = Math.Atan(WHEELBASE_M / MIN_TURNING_RADIUS_M) * 180.0 / Math.PI;

        // longest distance to move in one calculation
        private const double STEP_M = 0.02;

        public readonly Body Tractor = new Body();
        public readonly Body Front = new Body();
        public readonly Body Rear = new Body();

        /// <summary>
        /// Distance that the tractor moved in the last call to Move, in meters
        /// </summary>
        public double MovedEastM { get; private set; }
        public double MovedNorthM { get; private set; }

        public EquipmentModel
            (
            )
        {
            Straighten(0);
        }

        /// <summary>
        /// Puts the scrapers in a straight line behind the tractor
        /// </summary>
        /// <param name="HeadingDeg">Heading of everything in degrees</param>
        public void Straighten
            (
            double HeadingDeg
            )
        {
            foreach (Body B in new[] { Tractor, Front, Rear })
            {
                B.HeadingDeg = B.CourseDeg = HeadingDeg;
                B.SpeedMps = 0;
            }

            PlaceScrapers();
        }

        /// <summary>
        /// Moves everything
        /// </summary>
        /// <param name="SpeedMps">Speed of the tractor in meters per second</param>
        /// <param name="SteeringDeg">Angle of the front wheels, positive is right</param>
        /// <param name="Seconds">Time to move for</param>
        public void Move
            (
            double SpeedMps,
            double SteeringDeg,
            double Seconds
            )
        {
            double FrontEastM = Front.EastM, FrontNorthM = Front.NorthM;
            double RearEastM = Rear.EastM, RearNorthM = Rear.NorthM;
            MovedEastM = MovedNorthM = 0;

            double DistanceM = SpeedMps * Seconds;
            int Steps = (int)Math.Ceiling(DistanceM / STEP_M);
            double TurnDeg = (Steps == 0) ? 0 : DistanceM / Steps * Math.Tan(ToRadians(SteeringDeg)) / WHEELBASE_M * 180.0 / Math.PI;

            for (int i = 0; i < Steps; i++)
            {
                // wheels of the scrapers before moving, from where the tractor was
                (double East, double North) FrontWheels = Along(Front, -BLADE_TO_WHEELS_M);
                (double East, double North) RearWheels = Along(Rear, -BLADE_TO_WHEELS_M);

                // heading half way through the step
                double Direction = ToRadians(Tractor.HeadingDeg + TurnDeg / 2);
                double StepEastM = Math.Sin(Direction) * DistanceM / Steps;
                double StepNorthM = Math.Cos(Direction) * DistanceM / Steps;
                MovedEastM += StepEastM;
                MovedNorthM += StepNorthM;
                Tractor.HeadingDeg = Normalize(Tractor.HeadingDeg + TurnDeg);

                // the hitch pulls the wheels towards it
                (double East, double North) Hitch = Along(Tractor, -TRACTOR_TO_HITCH_M);
                Front.HeadingDeg = Bearing(FrontWheels.East - StepEastM, FrontWheels.North - StepNorthM, Hitch.East, Hitch.North);
                PlaceScrapers();

                Hitch = Along(Front, -BLADE_TO_HITCH_M);
                Rear.HeadingDeg = Bearing(RearWheels.East - StepEastM, RearWheels.North - StepNorthM, Hitch.East, Hitch.North);
                PlaceScrapers();
            }

            Tractor.CourseDeg = Tractor.HeadingDeg;
            Tractor.SpeedMps = SpeedMps;
            SetMovement(Front, Front.EastM + MovedEastM - FrontEastM, Front.NorthM + MovedNorthM - FrontNorthM, Seconds);
            SetMovement(Rear, Rear.EastM + MovedEastM - RearEastM, Rear.NorthM + MovedNorthM - RearNorthM, Seconds);
        }

        /// <summary>
        /// Works out the locations of the scrapers from the headings
        /// </summary>
        private void PlaceScrapers
            (
            )
        {
            (double East, double North) Hitch = Along(Tractor, -TRACTOR_TO_HITCH_M);
            Front.EastM = Hitch.East - Math.Sin(ToRadians(Front.HeadingDeg)) * (TRACTOR_TO_FRONT_BLADE_M - TRACTOR_TO_HITCH_M);
            Front.NorthM = Hitch.North - Math.Cos(ToRadians(Front.HeadingDeg)) * (TRACTOR_TO_FRONT_BLADE_M - TRACTOR_TO_HITCH_M);

            Hitch = Along(Front, -BLADE_TO_HITCH_M);
            Rear.EastM = Hitch.East - Math.Sin(ToRadians(Rear.HeadingDeg)) * (FRONT_BLADE_TO_REAR_BLADE_M - BLADE_TO_HITCH_M);
            Rear.NorthM = Hitch.North - Math.Cos(ToRadians(Rear.HeadingDeg)) * (FRONT_BLADE_TO_REAR_BLADE_M - BLADE_TO_HITCH_M);
        }

        /// <summary>
        /// Sets the course and speed of a scraper from how far it moved
        /// </summary>
        private static void SetMovement
            (
            Body B,
            double EastM,
            double NorthM,
            double Seconds
            )
        {
            double DistanceM = Math.Sqrt((EastM * EastM) + (NorthM * NorthM));
            B.SpeedMps = (Seconds > 0) ? DistanceM / Seconds : 0;
            // standing still keeps the last course
            if (DistanceM > 1e-6) B.CourseDeg = Bearing(0, 0, EastM, NorthM);
        }

        /// <summary>
        /// Gets a place in front of or behind an antenna
        /// </summary>
        private static (double East, double North) Along
            (
            Body B,
            double DistanceM
            )
        {
            return (B.EastM + Math.Sin(ToRadians(B.HeadingDeg)) * DistanceM, B.NorthM + Math.Cos(ToRadians(B.HeadingDeg)) * DistanceM);
        }

        private static double Bearing(double FromEast, double FromNorth, double ToEast, double ToNorth)
        {
            return Normalize(Math.Atan2(ToEast - FromEast, ToNorth - FromNorth) * 180.0 / Math.PI);
        }

        private static double Normalize(double Deg)
        {
            Deg %= 360.0;
            return (Deg < 0) ? Deg + 360.0 : Deg;
        }

        private static double ToRadians(double Deg)
        {
            return Deg * Math.PI / 180.0;
        }
    }
}
