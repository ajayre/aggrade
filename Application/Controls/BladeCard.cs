using System;
using System.Drawing;
using System.Windows.Forms;

using Timer = System.Windows.Forms.Timer;

namespace AgGrade.Controls
{
    /// <summary>
    /// Dock for one pan. Shows what the pan is doing, the blade height and the load,
    /// and has the button that switches the blade between manual and automatic
    /// </summary>
    public class BladeCard : FloatingDock
    {
        /// <summary>Width when the blade height and load are showing</summary>
        private const float WIDE_WIDTH = 232F;

        /// <summary>Width when only the blade button is showing</summary>
        private const float NARROW_WIDTH = 184F;

        /// <summary>Height of the card</summary>
        public const float CARD_HEIGHT = 142F;

        /// <summary>Width of the small version used next to pages</summary>
        public const float COMPACT_WIDTH = 134F;

        /// <summary>Height of the small version. Same as the navigation dock beside it</summary>
        private const float COMPACT_HEIGHT = 82F;

        private const float COMPACT_HEADER_HEIGHT = 25F;
        private const float COMPACT_PADDING = 6F;
        private const float COMPACT_BUTTON_TOP = 28F;
        private const float COMPACT_BUTTON_HEIGHT = 48F;
        private const float COMPACT_TITLE_FONT_PX = 13F;
        private const float COMPACT_STATE_FONT_PX = 12F;
        private const float COMPACT_STATE_ICON_SIZE = 18F;
        private const float COMPACT_STATE_GAP = 3F;
        private const float COMPACT_BUTTON_FONT_PX = 18F;
        private const float BUTTON_FONT_PX = 12F;

        private const float HEADER_HEIGHT = 44F;
        private const float PADDING = 12F;
        private const float BUTTON_TOP = 55F;
        private const float BUTTON_WIDTH = 72F;
        private const float BUTTON_HEIGHT = 76F;
        private const float READOUT_LEFT = 98F;
        private const float READOUT_TOP = 48F;
        private const float LOAD_TOP = 92F;
        private const float LOAD_HEIGHT = 42F;
        private const float TITLE_FONT_PX = 16F;
        private const float HEIGHT_FONT_PX = 32F;
        private const float UNITS_FONT_PX = 16F;
        private const float LOAD_FONT_PX = 19F;
        private const float STATE_ICON_SIZE = 30F;
        private const float STATE_GAP = 6F;

        /// <summary>How often the button changes while flashing to show that the blade is in manual</summary>
        private const int MANUAL_FLASH_PERIOD_MS = 500;

        private readonly bool Front;
        private readonly string Title;
        private readonly DockButton ModeBtn;
        private readonly DockButton LoadBtn;
        private readonly Timer FlashTimer = new Timer();
        private UiIcon? StateIcon = null;
        private string StateText = string.Empty;
        private int BladeHeightMm = 0;

        /// <summary>
        /// Raised when the user taps the button to switch between manual and automatic
        /// </summary>
        public event Action? OnModeTapped = null;

        /// <summary>
        /// Raised when the user taps the load
        /// </summary>
        public event Action? OnLoadTapped = null;

        /// <summary>
        /// True if the blade is controlled automatically
        /// </summary>
        public bool IsAuto
        {
            get { return ModeBtn.Look == DockButton.Looks.On; }
            set
            {
                // blade modes can change on the thread that receives data from the controller
                if (InvokeRequired)
                {
                    BeginInvoke(new Action(() => { IsAuto = value; }));
                    return;
                }

                ModeBtn.Look = value ? DockButton.Looks.On : DockButton.Looks.Manual;
                ModeBtn.Text = value ? "Auto" : "Manual";
                ModeBtn.IsDimmed = false;
                FlashTimer.Enabled = !value;
            }
        }

        private bool _ShowReadouts = true;
        /// <summary>
        /// True to show the blade height and load
        /// </summary>
        public bool ShowReadouts
        {
            get { return _ShowReadouts; }
            set
            {
                if (_ShowReadouts != value)
                {
                    _ShowReadouts = value;
                    ArrangeCard();
                }
            }
        }

        private bool _IsCompact = false;
        /// <summary>
        /// True to use a small version with only the blade button and the state of the pan
        /// </summary>
        public bool IsCompact
        {
            get { return _IsCompact; }
            set
            {
                if (_IsCompact != value)
                {
                    _IsCompact = value;
                    ArrangeCard();
                }
            }
        }

        /// <summary>
        /// Creates a card
        /// </summary>
        /// <param name="Front">true for the front pan, false for the rear pan</param>
        public BladeCard
            (
            bool Front
            )
        {
            this.Front = Front;
            Title = Front ? "FRONT" : "REAR";

            ModeBtn = new DockButton(UiIcon.Blade, string.Empty);
            ModeBtn.Click += (sender, e) => { OnModeTapped?.Invoke(); };

            LoadBtn = new DockButton(null, string.Empty);
            LoadBtn.LabelPx = LOAD_FONT_PX;
            LoadBtn.AlignLeft = true;
            LoadBtn.Click += (sender, e) => { OnLoadTapped?.Invoke(); };

            FlashTimer.Interval = MANUAL_FLASH_PERIOD_MS;
            FlashTimer.Tick += (sender, e) => { ModeBtn.IsDimmed = !ModeBtn.IsDimmed; };

            IsAuto = false;
            SetReadouts(0, 0);
            ArrangeCard();
        }

        /// <summary>
        /// Stops the timer when the card is no longer needed
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed</param>
        protected override void Dispose
            (
            bool disposing
            )
        {
            if (disposing) FlashTimer.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>
        /// Shows what the pan is doing
        /// </summary>
        /// <param name="Icon">Icon for the state or null for nothing</param>
        /// <param name="Text">Name of the state</param>
        public void ShowState
            (
            UiIcon? Icon,
            string Text
            )
        {
            StateIcon = Icon;
            StateText = Text;
            Invalidate();
        }

        /// <summary>
        /// Updates the values
        /// </summary>
        /// <param name="HeightMm">Height of blade in millimeters</param>
        /// <param name="LoadLCY">Load in loose cubic yards</param>
        public void SetReadouts
            (
            int HeightMm,
            double LoadLCY
            )
        {
            // called several times per second, so only repaint when something is different
            string LoadText = LoadLCY.ToString("F1") + " LCY";
            if (LoadBtn.Text != LoadText) LoadBtn.Text = LoadText;

            if (BladeHeightMm != HeightMm)
            {
                BladeHeightMm = HeightMm;
                Invalidate();
            }
        }

        /// <summary>
        /// Positions the contents
        /// </summary>
        private void ArrangeCard
            (
            )
        {
            // there is only room for text on the small button
            ModeBtn.Icon = IsCompact ? null : UiIcon.Blade;
            ModeBtn.LabelPx = IsCompact ? COMPACT_BUTTON_FONT_PX : BUTTON_FONT_PX;
            LoadBtn.Visible = ShowReadouts && !IsCompact;

            if (IsCompact)
            {
                Place(ModeBtn, new RectangleF(COMPACT_PADDING, COMPACT_BUTTON_TOP, COMPACT_WIDTH - (COMPACT_PADDING * 2), COMPACT_BUTTON_HEIGHT));
                DesignSize = new SizeF(COMPACT_WIDTH, COMPACT_HEIGHT);
                return;
            }

            float CardWidth = ShowReadouts ? WIDE_WIDTH : NARROW_WIDTH;
            float ModeWidth = ShowReadouts ? BUTTON_WIDTH : NARROW_WIDTH - (PADDING * 2);

            Place(ModeBtn, new RectangleF(PADDING, BUTTON_TOP, ModeWidth, BUTTON_HEIGHT));
            Place(LoadBtn, new RectangleF(READOUT_LEFT, LOAD_TOP, WIDE_WIDTH - READOUT_LEFT - PADDING, LOAD_HEIGHT));

            DesignSize = new SizeF(CardWidth, CARD_HEIGHT);
        }

        /// <summary>
        /// Draws the header and the blade height
        /// </summary>
        /// <param name="Canvas">Surface to draw on</param>
        protected override void PaintContent
            (
            Graphics Canvas
            )
        {
            using (SolidBrush HeaderBrush = new SolidBrush(Front ? UiPalette.FRONT_FILL : UiPalette.REAR_FILL))
            using (SolidBrush HeaderTextBrush = new SolidBrush(UiPalette.ON_FILL_TEXT))
            using (StringFormat Middle = new StringFormat(StringFormat.GenericTypographic))
            {
                Middle.LineAlignment = StringAlignment.Center;
                Middle.FormatFlags |= StringFormatFlags.NoWrap;

                float HeaderHeight = IsCompact ? COMPACT_HEADER_HEIGHT : HEADER_HEIGHT;
                float IconSize = IsCompact ? COMPACT_STATE_ICON_SIZE : STATE_ICON_SIZE;
                float IconGap = IsCompact ? COMPACT_STATE_GAP : STATE_GAP;
                Font TitleFont = UiFonts.Get(IsCompact ? COMPACT_TITLE_FONT_PX : TITLE_FONT_PX);
                Font StateFont = UiFonts.Get(IsCompact ? COMPACT_STATE_FONT_PX : TITLE_FONT_PX);

                RectangleF Header = new RectangleF(0, 0, DesignSize.Width, HeaderHeight);
                Canvas.FillRectangle(HeaderBrush, Header);

                RectangleF HeaderText = RectangleF.Inflate(Header, IsCompact ? -COMPACT_PADDING - 2 : -PADDING, 0);
                Canvas.DrawString(Title, TitleFont, HeaderTextBrush, HeaderText, Middle);

                if (StateIcon.HasValue)
                {
                    RectangleF IconBounds = new RectangleF(HeaderText.Right - IconSize, (HeaderHeight - IconSize) / 2, IconSize, IconSize);
                    UiIcons.Draw(Canvas, StateIcon.Value, IconBounds, UiPalette.ON_FILL_TEXT, UiPalette.ON_FILL_TEXT);

                    HeaderText.Width -= IconSize + IconGap;
                    Middle.Alignment = StringAlignment.Far;
                    Canvas.DrawString(StateText, StateFont, HeaderTextBrush, HeaderText, Middle);
                }
            }

            if (ShowReadouts && !IsCompact)
            {
                Font HeightFont = UiFonts.Get(HEIGHT_FONT_PX);
                Font UnitsFont = UiFonts.Get(UNITS_FONT_PX);
                string HeightText = BladeHeightMm.ToString();

                using (SolidBrush HeightBrush = new SolidBrush(Front ? UiTheme.Palette.FrontText : UiTheme.Palette.RearText))
                {
                    Canvas.DrawString(HeightText, HeightFont, HeightBrush, READOUT_LEFT, READOUT_TOP, StringFormat.GenericTypographic);

                    // put the units on the same baseline as the number
                    float NumberWidth = Canvas.MeasureString(HeightText, HeightFont, PointF.Empty, StringFormat.GenericTypographic).Width;
                    float UnitsTop = READOUT_TOP + Ascent(HeightFont) - Ascent(UnitsFont);
                    Canvas.DrawString("mm", UnitsFont, HeightBrush, READOUT_LEFT + NumberWidth + STATE_GAP, UnitsTop, StringFormat.GenericTypographic);
                }
            }
        }

        /// <summary>
        /// Gets the distance from the top of a font to its baseline
        /// </summary>
        /// <param name="Font">Font to measure</param>
        /// <returns>Distance in design units</returns>
        static private float Ascent
            (
            Font Font
            )
        {
            return Font.Size * Font.FontFamily.GetCellAscent(Font.Style) / Font.FontFamily.GetEmHeight(Font.Style);
        }
    }
}
