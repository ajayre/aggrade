using System.Drawing;

namespace AgGrade.Data
{
    /// <summary>
    /// A picture that covers a field, such as the surface flow or ponding, with north at the top
    /// </summary>
    public sealed class MapOverlay
    {
        /// <summary>Pixels as premultiplied ARGB, one row after the other from the top</summary>
        public readonly uint[] Pixels;

        public readonly int Width;
        public readonly int Height;

        /// <summary>Field that the overlay belongs to</summary>
        public readonly Field Owner;

        // edges of the picture in meters
        public readonly double West;
        public readonly double South;
        public readonly double East;
        public readonly double North;

        /// <summary>
        /// Loads an overlay from an image file. The file is not needed afterwards
        /// </summary>
        /// <param name="Owner">Field that the overlay belongs to</param>
        /// <param name="ImageFile">Path and name of image to load</param>
        /// <param name="SouthWest">Location of the bottom left corner</param>
        /// <param name="NorthEast">Location of the top right corner</param>
        public MapOverlay
            (
            Field Owner,
            string ImageFile,
            Coordinate SouthWest,
            Coordinate NorthEast
            )
        {
            this.Owner = Owner;

            using (Bitmap Source = new Bitmap(ImageFile))
            {
                Width = Source.Width;
                Height = Source.Height;
                Pixels = MapFrame.CopyPixels(Source, Width, Height);
            }

            UTM.UTMCoordinate SouthWestUtm = UTM.FromLatLon(SouthWest.Latitude, SouthWest.Longitude);
            UTM.UTMCoordinate NorthEastUtm = UTM.FromLatLon(NorthEast.Latitude, NorthEast.Longitude);
            West = SouthWestUtm.Easting;
            South = SouthWestUtm.Northing;
            East = NorthEastUtm.Easting;
            North = NorthEastUtm.Northing;
        }
    }
}
