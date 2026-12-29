using System;
using System.Drawing;

namespace AgGrade.Data
{
    /// <summary>
    /// Converts between locations and pixels for one frame of the map.
    /// The tractor is at a fixed place on the screen with its heading pointing up
    /// </summary>
    public sealed class MapView
    {
        /// <summary>Size of the map in pixels</summary>
        public readonly int Width;
        public readonly int Height;

        /// <summary>Position of the tractor on the screen</summary>
        public readonly int TractorXpx;
        public readonly int TractorYpx;

        /// <summary>Location of the tractor</summary>
        public readonly UTM.UTMCoordinate Tractor;

        /// <summary>Pixels per meter</summary>
        public readonly double ScaleFactor;

        /// <summary>Heading of the tractor in degrees</summary>
        public readonly double HeadingDeg;

        /// <summary>Change in easting in meters when moving one pixel to the right on the screen</summary>
        public readonly double EastingPerPixelX;

        /// <summary>Change in northing in meters when moving one pixel to the right on the screen</summary>
        public readonly double NorthingPerPixelX;

        private readonly double HeadingCos;
        private readonly double HeadingSin;

        /// <summary>
        /// Creates a view
        /// </summary>
        /// <param name="Width">Width of the map in pixels</param>
        /// <param name="Height">Height of the map in pixels</param>
        /// <param name="TractorXpx">Position of the tractor on the screen</param>
        /// <param name="TractorYpx">Position of the tractor on the screen</param>
        /// <param name="TractorLatitude">Latitude of the tractor</param>
        /// <param name="TractorLongitude">Longitude of the tractor</param>
        /// <param name="HeadingDeg">Heading of the tractor in degrees</param>
        /// <param name="ScaleFactor">Pixels per meter</param>
        public MapView
            (
            int Width,
            int Height,
            int TractorXpx,
            int TractorYpx,
            double TractorLatitude,
            double TractorLongitude,
            double HeadingDeg,
            double ScaleFactor
            )
        {
            this.Width = Width;
            this.Height = Height;
            this.TractorXpx = TractorXpx;
            this.TractorYpx = TractorYpx;
            this.HeadingDeg = HeadingDeg;
            this.ScaleFactor = ScaleFactor;

            Tractor = UTM.FromLatLon(TractorLatitude, TractorLongitude);

            double Radians = HeadingDeg * Math.PI / 180.0;
            HeadingCos = Math.Cos(Radians);
            HeadingSin = Math.Sin(Radians);

            EastingPerPixelX = HeadingCos / ScaleFactor;
            NorthingPerPixelX = -HeadingSin / ScaleFactor;
        }

        /// <summary>
        /// Converts a location to a pixel
        /// </summary>
        /// <param name="Location">Location to convert</param>
        /// <returns>Pixel, which may be outside of the screen</returns>
        public PointF ToScreen
            (
            Coordinate Location
            )
        {
            UTM.UTMCoordinate Position = UTM.FromLatLon(Location.Latitude, Location.Longitude);
            return ToScreen(Position.Easting, Position.Northing);
        }

        /// <summary>
        /// Converts UTM coordinates to a pixel
        /// </summary>
        /// <param name="Easting">Easting in meters</param>
        /// <param name="Northing">Northing in meters</param>
        /// <returns>Pixel, which may be outside of the screen</returns>
        public PointF ToScreen
            (
            double Easting,
            double Northing
            )
        {
            // northing increases going up but pixels increase going down
            double DeltaX = (Easting - Tractor.Easting) * ScaleFactor;
            double DeltaY = (Tractor.Northing - Northing) * ScaleFactor;

            return new PointF(
                (float)(TractorXpx + DeltaX * HeadingCos + DeltaY * HeadingSin),
                (float)(TractorYpx - DeltaX * HeadingSin + DeltaY * HeadingCos));
        }

        /// <summary>
        /// Converts a pixel to UTM coordinates
        /// </summary>
        /// <param name="X">Horizontal position on the screen</param>
        /// <param name="Y">Vertical position on the screen</param>
        /// <param name="Easting">On return set to the easting in meters</param>
        /// <param name="Northing">On return set to the northing in meters</param>
        public void ToUtm
            (
            double X,
            double Y,
            out double Easting,
            out double Northing
            )
        {
            double DeltaX = X - TractorXpx;
            double DeltaY = Y - TractorYpx;

            Easting = Tractor.Easting + (DeltaX * HeadingCos - DeltaY * HeadingSin) / ScaleFactor;
            Northing = Tractor.Northing - (DeltaX * HeadingSin + DeltaY * HeadingCos) / ScaleFactor;
        }

        /// <summary>
        /// Checks if something is at least partly on the screen
        /// </summary>
        /// <param name="Position">Center in pixels</param>
        /// <param name="Radius">Distance from the center to the furthest part in pixels</param>
        /// <returns>true if it may be visible</returns>
        public bool IsVisible
            (
            PointF Position,
            float Radius
            )
        {
            return (Position.X >= -Radius) && (Position.Y >= -Radius) && (Position.X <= Width + Radius) && (Position.Y <= Height + Radius);
        }
    }
}
