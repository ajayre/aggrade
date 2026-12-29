using System;
using System.Drawing;

namespace AgGrade.Data
{
    /// <summary>
    /// Colors used for the soil on the map
    /// </summary>
    static public class MapColors
    {
        /// <summary>Color used where there is nothing to show</summary>
        static public readonly Color Background = Color.FromArgb(0xD4, 0xF9, 0xD8);

        // these are close to the official John Deere, CaseIH, New Holland and Catapillar colors
        static public readonly Color TractorYellow = Color.FromArgb(0xFF, 0xC4, 0x00);
        static public readonly Color TractorBlue = Color.FromArgb(0x00, 0x3F, 0x7D);
        static public readonly Color TractorRed = Color.FromArgb(0xC3, 0x1F, 0x17);
        static public readonly Color TractorGreen = Color.FromArgb(0x36, 0x7C, 0x2B);

        /// <summary>Colors from the most fill to the most cut</summary>
        static public readonly Color[] CutFillBands =
        {
            Color.FromArgb(0x80, 0x00, 0x80), // violet
            Color.FromArgb(0x9A, 0x31, 0xFF), // indigo
            Color.FromArgb(0x00, 0x66, 0xFF), // blue
            Color.FromArgb(0x36, 0xF5, 0xF5), // cyan
            Color.FromArgb(0x00, 0xCD, 0x00), // green
            Color.FromArgb(0xFF, 0xFF, 0x00), // yellow
            Color.FromArgb(0xFF, 0x80, 0x00), // orange
            Color.FromArgb(0xFF, 0x00, 0x00), // red
            Color.FromArgb(0xB4, 0x00, 0x00)  // dark red
        };

        /// <summary>Colors from the lowest to the highest elevation, blue to red</summary>
        static public readonly uint[] Elevations = BuildElevations();

        static private readonly uint[] CutFillPixels = Array.ConvertAll(CutFillBands, Band => ToPixel(Band));

        /// <summary>
        /// Converts a solid color to a pixel
        /// </summary>
        /// <param name="Source">Color to convert</param>
        /// <returns>Pixel as ARGB</returns>
        static public uint ToPixel
            (
            Color Source
            )
        {
            return (uint)Source.ToArgb();
        }

        /// <summary>
        /// Gets the color for an amount of cut or fill
        /// </summary>
        /// <param name="DifferenceM">Height above the target in meters, negative when fill is needed</param>
        /// <returns>Pixel as ARGB</returns>
        static public uint GetCutFillPixel
            (
            double DifferenceM
            )
        {
            if (DifferenceM < -0.8) return CutFillPixels[0];
            if (DifferenceM < -0.5) return CutFillPixels[1];
            if (DifferenceM < -0.05) return CutFillPixels[2];
            if (DifferenceM < -0.01) return CutFillPixels[3];
            if (DifferenceM <= 0.01) return CutFillPixels[4];
            if (DifferenceM <= 0.05) return CutFillPixels[5];
            if (DifferenceM <= 0.5) return CutFillPixels[6];
            if (DifferenceM <= 0.8) return CutFillPixels[7];
            return CutFillPixels[8];
        }

        /// <summary>
        /// Builds the colors for elevations
        /// </summary>
        /// <returns>Pixels as ARGB</returns>
        static private uint[] BuildElevations
            (
            )
        {
            const int LEVELS = 256;
            const double BLUE_HUE = 240.0;
            const double DEGREES_PER_SECTOR = 60.0;

            uint[] Pixels = new uint[LEVELS];
            for (int Level = 0; Level < LEVELS; Level++)
            {
                double Sector = (BLUE_HUE - (Level / (LEVELS - 1.0)) * BLUE_HUE) / DEGREES_PER_SECTOR;
                int Partial = (int)((1.0 - Math.Abs(Sector % 2.0 - 1.0)) * 255);

                Color Shade;
                if (Sector < 1) Shade = Color.FromArgb(255, Partial, 0);
                else if (Sector < 2) Shade = Color.FromArgb(Partial, 255, 0);
                else if (Sector < 3) Shade = Color.FromArgb(0, 255, Partial);
                else Shade = Color.FromArgb(0, Partial, 255);

                Pixels[Level] = ToPixel(Shade);
            }

            return Pixels;
        }
    }
}
