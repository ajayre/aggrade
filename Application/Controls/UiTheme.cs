using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

using AgGrade.Data;

namespace AgGrade.Controls
{
    /// <summary>
    /// Holds the current theme and applies it to standard WinForms controls.
    /// Can be applied repeatedly to the same controls, so the theme can be switched while a page is open.
    /// Colors that carry a meaning, such as a red error or a green success, are left alone
    /// </summary>
    static public class UiTheme
    {
        /// <summary>Largest difference between color channels for a pixel to count as gray</summary>
        private const int MONOCHROME_TOLERANCE = 24;

        /// <summary>Pixels more transparent than this are ignored when looking at the colors in an icon</summary>
        private const int OPAQUE_ALPHA = 128;

        /// <summary>Largest value of a color channel, used to convert to the 0 to 1 range</summary>
        private const float CHANNEL_MAX = 255F;

        /// <summary>Contribution of red to brightness</summary>
        private const float RED_WEIGHT = 0.299F;

        /// <summary>Contribution of green to brightness</summary>
        private const float GREEN_WEIGHT = 0.587F;

        /// <summary>Contribution of blue to brightness</summary>
        private const float BLUE_WEIGHT = 0.114F;

        /// <summary>How visible the icon is on a button that cannot be used, from 0 to 1</summary>
        private const float DISABLED_ICON_OPACITY = 0.35F;

        /// <summary>Gray used for footers in the page designs</summary>
        static private readonly Color DESIGN_FOOTER = Color.FromArgb(224, 224, 224);

        /// <summary>Icons as they were before being recolored</summary>
        static private readonly ConditionalWeakTable<Control, IconState> Icons = new ConditionalWeakTable<Control, IconState>();

        /// <summary>Controls that already have event handlers attached</summary>
        static private readonly ConditionalWeakTable<Control, object> Hooked = new ConditionalWeakTable<Control, object>();

        /// <summary>
        /// The colors of the current theme
        /// </summary>
        static public UiPalette Palette { get; private set; } = UiPalette.DARK;

        /// <summary>
        /// True if the current theme is the dark theme
        /// </summary>
        static public bool IsDark
        {
            get { return Palette == UiPalette.DARK; }
        }

        /// <summary>
        /// Remembers the original icon of a control and the recolored version being shown
        /// </summary>
        private class IconState
        {
            public Image? Original;
            public Image? Shown;
        }

        /// <summary>
        /// Changes the styling that Windows uses to draw parts of a control such as scroll bars
        /// </summary>
        /// <param name="WindowHandle">Handle of control</param>
        /// <param name="AppName">Name of style to use</param>
        /// <param name="IdList">Not used</param>
        /// <returns>Zero for success</returns>
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern private int SetWindowTheme(IntPtr WindowHandle, string? AppName, string? IdList);

        /// <summary>
        /// Selects the theme. Call Apply afterwards to update controls that are already showing
        /// </summary>
        /// <param name="Theme">Theme to use</param>
        static public void Select
            (
            AppSettings.UiThemes Theme
            )
        {
            Palette = (Theme == AppSettings.UiThemes.Light) ? UiPalette.LIGHT : UiPalette.DARK;
        }

        /// <summary>
        /// Applies the current theme to a control and everything inside it.
        /// Controls added later are themed automatically
        /// </summary>
        /// <param name="Root">Control to start at</param>
        static public void Apply
            (
            Control Root
            )
        {
            Hook(Root);

            if (Root is IThemed Themed)
            {
                Themed.ApplyTheme();
            }
            else
            {
                ApplyColors(Root);
            }

            // parents are done before children because children inherit colors that they do not set
            foreach (Control Child in Root.Controls)
            {
                Apply(Child);
            }
        }

        /// <summary>
        /// Recolors a black and white icon so it can be seen in the current theme
        /// </summary>
        /// <param name="Icon">Icon to recolor</param>
        /// <param name="Background">Color the icon is shown on</param>
        /// <returns>New icon, or the original icon if it is null or uses colors</returns>
        static public Image? TintIcon
            (
            Image? Icon,
            Color Background
            )
        {
            if ((Icon == null) || !IsMonochrome(Icon)) return Icon;

            Color Ink = Palette.Text;

            // black becomes the text color and white becomes the background, with a smooth blend between
            float DeltaR = (Background.R - Ink.R) / CHANNEL_MAX;
            float DeltaG = (Background.G - Ink.G) / CHANNEL_MAX;
            float DeltaB = (Background.B - Ink.B) / CHANNEL_MAX;

            ColorMatrix Matrix = new ColorMatrix(new float[][]
            {
                new float[] { RED_WEIGHT * DeltaR, RED_WEIGHT * DeltaG, RED_WEIGHT * DeltaB, 0, 0 },
                new float[] { GREEN_WEIGHT * DeltaR, GREEN_WEIGHT * DeltaG, GREEN_WEIGHT * DeltaB, 0, 0 },
                new float[] { BLUE_WEIGHT * DeltaR, BLUE_WEIGHT * DeltaG, BLUE_WEIGHT * DeltaB, 0, 0 },
                new float[] { 0, 0, 0, 1, 0 },
                new float[] { Ink.R / CHANNEL_MAX, Ink.G / CHANNEL_MAX, Ink.B / CHANNEL_MAX, 0, 1 }
            });

            Bitmap Tinted = new Bitmap(Icon.Width, Icon.Height, PixelFormat.Format32bppArgb);
            using (Graphics Canvas = Graphics.FromImage(Tinted))
            using (ImageAttributes Attributes = new ImageAttributes())
            {
                Attributes.SetColorMatrix(Matrix);
                Canvas.DrawImage(Icon, new Rectangle(0, 0, Icon.Width, Icon.Height), 0, 0, Icon.Width, Icon.Height, GraphicsUnit.Pixel, Attributes);
            }

            return Tinted;
        }

        /// <summary>
        /// Checks if an icon only contains black, white and grays
        /// </summary>
        /// <param name="Icon">Icon to check</param>
        /// <returns>true if there are no colors</returns>
        static private bool IsMonochrome
            (
            Image Icon
            )
        {
            using (Bitmap Pixels = new Bitmap(Icon))
            {
                for (int Row = 0; Row < Pixels.Height; Row++)
                {
                    for (int Column = 0; Column < Pixels.Width; Column++)
                    {
                        Color Pixel = Pixels.GetPixel(Column, Row);
                        if (Pixel.A < OPAQUE_ALPHA) continue;

                        int Highest = Math.Max(Pixel.R, Math.Max(Pixel.G, Pixel.B));
                        int Lowest = Math.Min(Pixel.R, Math.Min(Pixel.G, Pixel.B));
                        if ((Highest - Lowest) > MONOCHROME_TOLERANCE) return false;
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// Attaches event handlers to a control the first time it is themed
        /// </summary>
        /// <param name="Target">Control to attach to</param>
        static private void Hook
            (
            Control Target
            )
        {
            if (Hooked.TryGetValue(Target, out _)) return;
            Hooked.Add(Target, Target);

            // pages build lists and wizards after they are shown
            Target.ControlAdded += (sender, e) =>
            {
                if (e.Control != null) Apply(e.Control);
            };

            // the native style can only be set once Windows has created the control
            Target.HandleCreated += (sender, e) => { ApplyNativeStyle(Target); };

            // WinForms picks its own color for disabled text, which cannot be read on a dark background
            if (Target is Label Caption) Caption.Paint += (sender, e) => { PaintDisabledLabel(Caption, e.Graphics); };
            if (Target is Button Btn) Btn.Paint += (sender, e) => { PaintDisabledButton(Btn, e.Graphics); };
            if ((Target is TextBox) || (Target is ComboBox)) new DisabledInputPainter(Target);
        }

        /// <summary>
        /// Draws over a label that is disabled using a color that can be read
        /// </summary>
        /// <param name="Target">Label to draw</param>
        /// <param name="Canvas">Surface to draw on</param>
        static private void PaintDisabledLabel
            (
            Label Target,
            Graphics Canvas
            )
        {
            if (Target.Enabled) return;

            TextFormatFlags Flags = GetTextFlags(Target.TextAlign);
            if (!Target.AutoSize) Flags |= TextFormatFlags.WordBreak;

            Canvas.Clear(Target.BackColor);
            TextRenderer.DrawText(Canvas, Target.Text, Target.Font, Deflate(Target.ClientRectangle, Target.Padding), Palette.TextDisabled, Flags);
        }

        /// <summary>
        /// Draws over a button that is disabled using a text color that can be read and a faint icon
        /// </summary>
        /// <param name="Target">Button to draw</param>
        /// <param name="Canvas">Surface to draw on</param>
        static private void PaintDisabledButton
            (
            Button Target,
            Graphics Canvas
            )
        {
            if (Target.Enabled) return;

            // leave the outline that has already been drawn
            Rectangle Inside = Rectangle.Inflate(Target.ClientRectangle, -Target.FlatAppearance.BorderSize, -Target.FlatAppearance.BorderSize);
            using (SolidBrush BackBrush = new SolidBrush(Target.BackColor))
            {
                Canvas.FillRectangle(BackBrush, Inside);
            }

            Rectangle Contents = Deflate(Inside, Target.Padding);
            if (Target.Image != null)
            {
                Rectangle IconBounds = AlignInside(Target.Image.Size, Contents, Target.ImageAlign);
                using (ImageAttributes Attributes = new ImageAttributes())
                {
                    ColorMatrix Faint = new ColorMatrix();
                    Faint.Matrix33 = DISABLED_ICON_OPACITY;
                    Attributes.SetColorMatrix(Faint);
                    Canvas.DrawImage(Target.Image, IconBounds, 0, 0, Target.Image.Width, Target.Image.Height, GraphicsUnit.Pixel, Attributes);
                }
            }

            TextRenderer.DrawText(Canvas, Target.Text, Target.Font, Contents, Palette.TextDisabled, GetTextFlags(Target.TextAlign));
        }

        /// <summary>
        /// Removes padding from a rectangle
        /// </summary>
        /// <param name="Bounds">Rectangle with padding</param>
        /// <param name="Padding">Padding to remove</param>
        /// <returns>Rectangle without padding</returns>
        static private Rectangle Deflate
            (
            Rectangle Bounds,
            Padding Padding
            )
        {
            return new Rectangle(Bounds.X + Padding.Left, Bounds.Y + Padding.Top, Bounds.Width - Padding.Horizontal, Bounds.Height - Padding.Vertical);
        }

        /// <summary>
        /// Positions something inside a rectangle
        /// </summary>
        /// <param name="Item">Size of the item</param>
        /// <param name="Bounds">Rectangle to position it in</param>
        /// <param name="Alignment">Where to position it</param>
        /// <returns>Position and size of the item</returns>
        static private Rectangle AlignInside
            (
            Size Item,
            Rectangle Bounds,
            ContentAlignment Alignment
            )
        {
            TextFormatFlags Flags = GetTextFlags(Alignment);
            int Left = Bounds.Left;
            int Top = Bounds.Top;

            if (Flags.HasFlag(TextFormatFlags.Right)) Left = Bounds.Right - Item.Width;
            else if (Flags.HasFlag(TextFormatFlags.HorizontalCenter)) Left = Bounds.Left + ((Bounds.Width - Item.Width) / 2);

            if (Flags.HasFlag(TextFormatFlags.Bottom)) Top = Bounds.Bottom - Item.Height;
            else if (Flags.HasFlag(TextFormatFlags.VerticalCenter)) Top = Bounds.Top + ((Bounds.Height - Item.Height) / 2);

            return new Rectangle(new Point(Left, Top), Item);
        }

        /// <summary>
        /// Converts an alignment to the options used for drawing text
        /// </summary>
        /// <param name="Alignment">Alignment to convert</param>
        /// <returns>Text options</returns>
        static private TextFormatFlags GetTextFlags
            (
            ContentAlignment Alignment
            )
        {
            const ContentAlignment ANY_CENTER = ContentAlignment.TopCenter | ContentAlignment.MiddleCenter | ContentAlignment.BottomCenter;
            const ContentAlignment ANY_RIGHT = ContentAlignment.TopRight | ContentAlignment.MiddleRight | ContentAlignment.BottomRight;
            const ContentAlignment ANY_MIDDLE = ContentAlignment.MiddleLeft | ContentAlignment.MiddleCenter | ContentAlignment.MiddleRight;
            const ContentAlignment ANY_BOTTOM = ContentAlignment.BottomLeft | ContentAlignment.BottomCenter | ContentAlignment.BottomRight;

            TextFormatFlags Flags = TextFormatFlags.Default;
            if ((Alignment & ANY_CENTER) != 0) Flags |= TextFormatFlags.HorizontalCenter;
            if ((Alignment & ANY_RIGHT) != 0) Flags |= TextFormatFlags.Right;
            if ((Alignment & ANY_MIDDLE) != 0) Flags |= TextFormatFlags.VerticalCenter;
            if ((Alignment & ANY_BOTTOM) != 0) Flags |= TextFormatFlags.Bottom;

            return Flags;
        }

        /// <summary>
        /// Applies the colors to a standard control
        /// </summary>
        /// <param name="Target">Control to change</param>
        static private void ApplyColors
            (
            Control Target
            )
        {
            switch (Target)
            {
                case Button Btn:
                    ApplyToButton(Btn);
                    break;

                case TextBox Box:
                    // text without a border is used for instructions, so it has to blend in with the page
                    Color BoxColor = (Box.BorderStyle == BorderStyle.None) ? Palette.Page : Palette.Input;
                    if (IsNeutral(Box.BackColor)) Box.BackColor = BoxColor;
                    Box.BackColor = IsInvalid(Box.BackColor) ? Palette.InvalidInput : Box.BackColor;
                    Box.ForeColor = MapText(Box.ForeColor);
                    if (Box.BorderStyle == BorderStyle.Fixed3D) Box.BorderStyle = BorderStyle.FixedSingle;
                    break;

                case ComboBox Combo:
                    Combo.BackColor = Palette.Input;
                    Combo.ForeColor = Palette.Text;
                    break;

                case TabPage Tab:
                    Tab.UseVisualStyleBackColor = false;
                    Tab.BackColor = Palette.Page;
                    Tab.ForeColor = Palette.Text;
                    break;

                case Label Caption:
                    Caption.ForeColor = MapText(Caption.ForeColor);
                    break;

                case ProgressBar Bar:
                    Bar.BackColor = Palette.Input;
                    Bar.ForeColor = Palette.OnBorder;
                    break;

                case PictureBox:
                    break;

                default:
                    if (IsFooter(Target.BackColor))
                    {
                        Target.BackColor = Palette.Panel;
                    }
                    else if (IsNeutral(Target.BackColor))
                    {
                        Target.BackColor = Palette.Page;
                    }
                    Target.ForeColor = MapText(Target.ForeColor);
                    break;
            }

            if (Target.IsHandleCreated) ApplyNativeStyle(Target);
        }

        /// <summary>
        /// Applies the colors to a button
        /// </summary>
        /// <param name="Target">Button to change</param>
        static private void ApplyToButton
            (
            Button Target
            )
        {
            Target.UseVisualStyleBackColor = false;
            Target.FlatStyle = FlatStyle.Flat;
            Target.FlatAppearance.BorderColor = Palette.Border;
            Target.FlatAppearance.BorderSize = 1;

            // a capture button turns green when it has been used and has to stay green
            if (IsNeutral(Target.BackColor))
            {
                Target.BackColor = Palette.Raised;
                Target.ForeColor = Palette.Text;
            }

            // keep the first icon so that switching themes never recolors an icon that was already recolored
            IconState State = Icons.GetOrCreateValue(Target);
            if (Target.Image != State.Shown)
            {
                State.Original = Target.Image;
            }
            State.Shown = TintIcon(State.Original, Palette.Raised);
            Target.Image = State.Shown;
        }

        /// <summary>
        /// Changes the parts of a control that are drawn by Windows
        /// </summary>
        /// <param name="Target">Control to change</param>
        static private void ApplyNativeStyle
            (
            Control Target
            )
        {
            if (Target is ProgressBar)
            {
                // progress bars only use our colors when they are not styled
                SetWindowTheme(Target.Handle, string.Empty, string.Empty);
            }
            else if (Target is ComboBox)
            {
                SetWindowTheme(Target.Handle, IsDark ? "DarkMode_CFD" : null, null);
            }
            else if ((Target is ScrollableControl) || (Target is TextBox))
            {
                SetWindowTheme(Target.Handle, IsDark ? "DarkMode_Explorer" : null, null);
            }
        }

        /// <summary>
        /// Checks if a background is one of the plain backgrounds, either from the designer or from a theme
        /// </summary>
        /// <param name="Background">Color to check</param>
        /// <returns>true if the color has no special meaning</returns>
        static private bool IsNeutral
            (
            Color Background
            )
        {
            return IsAny(Background, SystemColors.Control, SystemColors.Window, Color.White, Color.Transparent,
                UiPalette.DARK.Page, UiPalette.LIGHT.Page, UiPalette.DARK.Panel, UiPalette.LIGHT.Panel,
                UiPalette.DARK.Raised, UiPalette.LIGHT.Raised, UiPalette.DARK.Input, UiPalette.LIGHT.Input);
        }

        /// <summary>
        /// Checks if a background is used for footers, either from the designer or from a theme
        /// </summary>
        /// <param name="Background">Color to check</param>
        /// <returns>true if the color is for a footer</returns>
        static private bool IsFooter
            (
            Color Background
            )
        {
            return IsAny(Background, DESIGN_FOOTER, UiPalette.DARK.Panel, UiPalette.LIGHT.Panel);
        }

        /// <summary>
        /// Checks if a background marks an invalid value
        /// </summary>
        /// <param name="Background">Color to check</param>
        /// <returns>true if the color marks an invalid value</returns>
        static private bool IsInvalid
            (
            Color Background
            )
        {
            return IsAny(Background, UiPalette.DARK.InvalidInput, UiPalette.LIGHT.InvalidInput);
        }

        /// <summary>
        /// Gets the text color to use in the current theme
        /// </summary>
        /// <param name="Current">Color of the text now</param>
        /// <returns>Matching color, or the same color if it has a special meaning</returns>
        static public Color MapText
            (
            Color Current
            )
        {
            if (IsAny(Current, SystemColors.ControlText, SystemColors.WindowText, Color.Black, UiPalette.DARK.Text, UiPalette.LIGHT.Text)) return Palette.Text;
            if (IsAny(Current, UiPalette.DARK.TextDim, UiPalette.LIGHT.TextDim)) return Palette.TextDim;
            if (IsAny(Current, Color.RoyalBlue, UiPalette.DARK.FrontText, UiPalette.LIGHT.FrontText)) return Palette.FrontText;
            if (IsAny(Current, Color.DarkGoldenrod, UiPalette.DARK.RearText, UiPalette.LIGHT.RearText)) return Palette.RearText;

            return Current;
        }

        /// <summary>
        /// Checks if a color is in a list of colors
        /// </summary>
        /// <param name="Value">Color to look for</param>
        /// <param name="Candidates">Colors to compare with</param>
        /// <returns>true if found</returns>
        static private bool IsAny
            (
            Color Value,
            params Color[] Candidates
            )
        {
            // named and unnamed colors are never equal so the actual color value has to be compared
            foreach (Color Candidate in Candidates)
            {
                if (Value.ToArgb() == Candidate.ToArgb()) return true;
            }

            return false;
        }
    }
}
