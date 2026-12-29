using System;
using System.Collections.Generic;
using System.Drawing;

namespace AgGrade.Controls
{
    /// <summary>
    /// Shares the fonts used to draw docks so they are not created on every repaint
    /// </summary>
    static public class UiFonts
    {
        /// <summary>Font used for all text on docks</summary>
        private const string FONT_NAME = "Segoe UI Semibold";

        /// <summary>Fonts created so far, by size in pixels</summary>
        static private readonly Dictionary<float, Font> Fonts = new Dictionary<float, Font>();

        /// <summary>
        /// Gets a font. Must only be called from the UI thread and the font must not be disposed
        /// </summary>
        /// <param name="SizePx">Height of the font in pixels before scaling</param>
        /// <returns>Font with the size</returns>
        static public Font Get
            (
            float SizePx
            )
        {
            if (!Fonts.TryGetValue(SizePx, out Font? Existing))
            {
                Existing = new Font(FONT_NAME, SizePx, FontStyle.Regular, GraphicsUnit.Pixel);
                Fonts.Add(SizePx, Existing);
            }

            return Existing;
        }
    }
}
