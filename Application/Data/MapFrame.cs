using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace AgGrade.Data
{
    /// <summary>
    /// An image of the map that can be used as an array of pixels and as a bitmap at the same time.
    /// Frames are kept and drawn on again, because creating a new image each time is slow
    /// </summary>
    public sealed class MapFrame : IDisposable
    {
        private const int BYTES_PER_PIXEL = 4;

        /// <summary>Pixels as premultiplied ARGB, one row after the other from the top</summary>
        public readonly uint[] Pixels;

        /// <summary>Bitmap that uses the same memory as the pixels</summary>
        public readonly Bitmap Image;

        public readonly int Width;
        public readonly int Height;

        /// <summary>
        /// Creates a frame
        /// </summary>
        /// <param name="Width">Width in pixels</param>
        /// <param name="Height">Height in pixels</param>
        public MapFrame
            (
            int Width,
            int Height
            )
        {
            this.Width = Width;
            this.Height = Height;

            // pinned so the memory stays in place for the bitmap
            Pixels = GC.AllocateArray<uint>(Width * Height, pinned: true);
            Image = new Bitmap(Width, Height, Width * BYTES_PER_PIXEL, PixelFormat.Format32bppPArgb, Marshal.UnsafeAddrOfPinnedArrayElement(Pixels, 0));
        }

        /// <summary>
        /// Copies an image into an array of premultiplied ARGB pixels
        /// </summary>
        /// <param name="Source">Image to copy</param>
        /// <param name="Width">Width of the copy, the image is scaled to fit</param>
        /// <param name="Height">Height of the copy, the image is scaled to fit</param>
        /// <returns>Pixels one row after the other from the top</returns>
        static public uint[] CopyPixels
            (
            Image Source,
            int Width,
            int Height
            )
        {
            using (MapFrame Copy = new MapFrame(Width, Height))
            {
                using (Graphics g = Graphics.FromImage(Copy.Image))
                {
                    g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    g.DrawImage(Source, new Rectangle(0, 0, Width, Height), new Rectangle(0, 0, Source.Width, Source.Height), GraphicsUnit.Pixel);
                }

                return Copy.Pixels;
            }
        }

        public void Dispose
            (
            )
        {
            Image.Dispose();
        }
    }
}
