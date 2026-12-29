using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace AgGrade.Controls
{
    /// <summary>
    /// A button with an icon and a label that sits on a dock
    /// </summary>
    public class DockButton : Control, IThemed
    {
        /// <summary>
        /// How the button is colored
        /// </summary>
        public enum Looks
        {
            Off    = 0,
            On     = 1,
            Manual = 2,
            Stop   = 3
        }

        /// <summary>Normal size of the label</summary>
        private const float DEFAULT_LABEL_PX = 12F;

        /// <summary>Height of a line of text compared to the size of the font</summary>
        private const float LINE_SPACING = 1.33F;

        /// <summary>Normal size of the icon</summary>
        private const float ICON_SIZE = 38F;

        /// <summary>Space between the icon and the label</summary>
        private const float ICON_GAP = 2F;

        /// <summary>Radius of button corners</summary>
        private const float CORNER_RADIUS = 6F;

        /// <summary>Width of the outline</summary>
        private const float OUTLINE_WIDTH = 2F;

        /// <summary>How visible a button is when it cannot be used, out of 255</summary>
        private const int DISABLED_ALPHA = 105;

        private bool Pressed = false;

        private UiIcon? _Icon;
        /// <summary>
        /// Icon to show or null for a button with only text
        /// </summary>
        public UiIcon? Icon
        {
            get { return _Icon; }
            set
            {
                if (_Icon != value)
                {
                    _Icon = value;
                    Invalidate();
                }
            }
        }

        private Looks _Look = Looks.Off;
        /// <summary>
        /// How the button is colored
        /// </summary>
        public Looks Look
        {
            get { return _Look; }
            set
            {
                if (_Look != value)
                {
                    _Look = value;
                    Invalidate();
                }
            }
        }

        /// <summary>
        /// Shows if the option controlled by this button is switched on
        /// </summary>
        public bool IsOn
        {
            get { return Look == Looks.On; }
            set { Look = value ? Looks.On : Looks.Off; }
        }

        private bool _IsDimmed = false;
        /// <summary>
        /// True to show the button without its strong background, used for flashing
        /// </summary>
        public bool IsDimmed
        {
            get { return _IsDimmed; }
            set
            {
                if (_IsDimmed != value)
                {
                    _IsDimmed = value;
                    Invalidate();
                }
            }
        }

        /// <summary>
        /// Size of the label before scaling
        /// </summary>
        public float LabelPx { get; set; } = DEFAULT_LABEL_PX;

        /// <summary>
        /// True to put the label at the left instead of in the middle
        /// </summary>
        public bool AlignLeft { get; set; } = false;

        /// <summary>
        /// Creates a button
        /// </summary>
        /// <param name="Icon">Icon to show or null for only text</param>
        /// <param name="Label">Text to show</param>
        public DockButton
            (
            UiIcon? Icon,
            string Label
            )
        {
            // without double clicks every tap counts, for example when zooming quickly
            SetStyle(ControlStyles.StandardDoubleClick | ControlStyles.Selectable, false);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            _Icon = Icon;
            Text = Label;
            AccessibleRole = AccessibleRole.PushButton;
        }

        /// <summary>
        /// Redraws the button in the current theme
        /// </summary>
        public void ApplyTheme
            (
            )
        {
            Invalidate();
        }

        /// <summary>
        /// Called when the label changes
        /// </summary>
        /// <param name="e">Not used</param>
        protected override void OnTextChanged
            (
            EventArgs e
            )
        {
            base.OnTextChanged(e);
            Invalidate();
        }

        /// <summary>
        /// Called when the button is enabled or disabled
        /// </summary>
        /// <param name="e">Not used</param>
        protected override void OnEnabledChanged
            (
            EventArgs e
            )
        {
            base.OnEnabledChanged(e);
            Pressed = false;
            Invalidate();
        }

        /// <summary>
        /// Shows that the button is being pressed
        /// </summary>
        /// <param name="e">Mouse details</param>
        protected override void OnMouseDown
            (
            MouseEventArgs e
            )
        {
            base.OnMouseDown(e);
            Pressed = true;
            Invalidate();
        }

        /// <summary>
        /// Shows that the button is no longer being pressed
        /// </summary>
        /// <param name="e">Mouse details</param>
        protected override void OnMouseUp
            (
            MouseEventArgs e
            )
        {
            Pressed = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        /// <summary>
        /// Draws the button
        /// </summary>
        /// <param name="e">Paint details</param>
        protected override void OnPaint
            (
            PaintEventArgs e
            )
        {
            UiPalette Colors = UiTheme.Palette;
            Color Fill = Colors.Panel;
            Color Outline = Color.Transparent;
            Color Ink = UiPalette.ON_FILL_TEXT;
            Color Accent = UiPalette.ON_FILL_TEXT;

            switch (Look)
            {
                default:
                case Looks.Off:
                    Ink = Colors.Text;
                    Accent = Colors.Accent;
                    break;

                case Looks.On:
                    Fill = Colors.OnFill;
                    Outline = Colors.OnBorder;
                    Accent = Colors.OnAccent;
                    break;

                case Looks.Manual:
                    Fill = Colors.ManualFill;
                    Outline = Colors.ManualBorder;
                    break;

                case Looks.Stop:
                    Fill = UiPalette.STOP_FILL;
                    Outline = UiPalette.ON_FILL_TEXT;
                    break;
            }

            if (IsDimmed)
            {
                Fill = Colors.Panel;
                Ink = Colors.Text;
                Accent = Colors.Text;
            }

            if (Pressed)
            {
                if (Look == Looks.Off) Outline = Colors.Border;
                else Fill = ControlPaint.Dark(Fill, 0);
            }

            if (!Enabled)
            {
                Ink = Color.FromArgb(DISABLED_ALPHA, Ink);
                Accent = Color.FromArgb(DISABLED_ALPHA, Accent);
            }

            float UiScale = (Parent as FloatingDock)?.UiScale ?? 1F;
            float DesignWidth = Width / UiScale;
            float DesignHeight = Height / UiScale;

            Graphics Canvas = e.Graphics;
            Canvas.Clear(Colors.Panel);
            Canvas.SmoothingMode = SmoothingMode.AntiAlias;
            Canvas.PixelOffsetMode = PixelOffsetMode.HighQuality;
            Canvas.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            Canvas.ScaleTransform(UiScale, UiScale);

            RectangleF Body = new RectangleF(OUTLINE_WIDTH / 2, OUTLINE_WIDTH / 2, DesignWidth - OUTLINE_WIDTH, DesignHeight - OUTLINE_WIDTH);
            using (GraphicsPath BodyPath = FloatingDock.RoundedRectangle(Body, CORNER_RADIUS))
            using (SolidBrush FillBrush = new SolidBrush(Fill))
            using (Pen OutlinePen = new Pen(Outline, OUTLINE_WIDTH))
            {
                Canvas.FillPath(FillBrush, BodyPath);
                Canvas.DrawPath(OutlinePen, BodyPath);
            }

            Font LabelFont = UiFonts.Get(LabelPx);
            float LabelHeight = LabelPx * LINE_SPACING;

            float LabelTop = (DesignHeight - LabelHeight) / 2;
            if (Icon.HasValue)
            {
                float IconTop = (DesignHeight - ICON_SIZE - ICON_GAP - LabelHeight) / 2;
                UiIcons.Draw(Canvas, Icon.Value, new RectangleF((DesignWidth - ICON_SIZE) / 2, IconTop, ICON_SIZE, ICON_SIZE), Ink, Accent);
                LabelTop = IconTop + ICON_SIZE + ICON_GAP;
            }

            using (SolidBrush InkBrush = new SolidBrush(Ink))
            using (StringFormat Format = new StringFormat(StringFormat.GenericTypographic))
            {
                Format.Alignment = AlignLeft ? StringAlignment.Near : StringAlignment.Center;
                Format.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
                Canvas.DrawString(Text, LabelFont, InkBrush, new RectangleF(0, LabelTop, DesignWidth, LabelHeight), Format);
            }
        }
    }
}
