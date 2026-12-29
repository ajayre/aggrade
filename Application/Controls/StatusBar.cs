using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

using Timer = System.Windows.Forms.Timer;

namespace AgGrade.Controls
{
    /// <summary>
    /// Dock that shows a light for each sensor, and a banner when there is an emergency stop
    /// </summary>
    public class StatusBar : FloatingDock
    {
        /// <summary>
        /// Possible states for a light
        /// </summary>
        public enum LedState
        {
            OKFlash,
            OK,
            Error,
            Disabled,
            Warning
        }

        /// <summary>
        /// The lights that can be shown
        /// </summary>
        public enum Leds
        {
            Controller,
            TractorRTK,
            FrontRTK,
            RearRTK,
            TractorIMU,
            FrontIMU,
            //FrontApronIMU,
            FrontBucketIMU,
            RearIMU,
            RearBucketIMU,
            FrontHeight,
            RearHeight
        }

        /// <summary>
        /// A labeled group of lights
        /// </summary>
        private class LedGroup
        {
            public string Label;
            public float Left;
            public float Top;
            public Leds[] Members;

            /// <summary>
            /// Creates a group
            /// </summary>
            /// <param name="Label">Text before the lights</param>
            /// <param name="Left">Left edge before scaling</param>
            /// <param name="Top">Top edge below any banner, before scaling</param>
            /// <param name="Members">Lights in the order they are shown</param>
            public LedGroup
                (
                string Label,
                float Left,
                float Top,
                params Leds[] Members
                )
            {
                this.Label = Label;
                this.Left = Left;
                this.Top = Top;
                this.Members = Members;
            }
        }

        private const int ERROR_FLASH_PERIOD_MS = 600;

        private const float DOCK_WIDTH = 276F;
        private const float LEDS_HEIGHT = 68F;
        private const float BANNER_HEIGHT = 44F;
        private const float BANNER_FONT_PX = 20F;
        private const float LABEL_FONT_PX = 13F;
        private const float LEFT_COLUMN = 16F;
        private const float RIGHT_COLUMN = 156F;
        private const float FIRST_ROW = 11F;
        private const float SECOND_ROW = 37F;
        private const float ROW_HEIGHT = 20F;
        private const float LABEL_GAP = 7F;
        private const float LED_SIZE = 14F;
        private const float LED_PITCH = 20F;

        /// <summary>The groups of lights</summary>
        private readonly LedGroup[] Groups =
        {
            new LedGroup("CTRL", LEFT_COLUMN, FIRST_ROW, Leds.Controller),
            new LedGroup("RTK", RIGHT_COLUMN, FIRST_ROW, Leds.TractorRTK, Leds.FrontRTK, Leds.RearRTK),
            new LedGroup("IMU", LEFT_COLUMN, SECOND_ROW, Leds.TractorIMU, Leds.FrontIMU, Leds.RearIMU, Leds.FrontBucketIMU, Leds.RearBucketIMU),
            new LedGroup("HEIGHT", RIGHT_COLUMN, SECOND_ROW, Leds.FrontHeight, Leds.RearHeight)
        };

        private readonly Dictionary<Leds, LedState> States = new Dictionary<Leds, LedState>();
        private readonly Timer FlashTimer = new Timer();
        private bool FlashOn = false;
        private bool LedsHidden = false;

        /// <summary>
        /// Raised when the size of the dock changes because the emergency stop banner is shown or hidden
        /// </summary>
        public event Action? OnArrangementChanged = null;

        private bool _ShowEStop = false;
        /// <summary>
        /// Show and hide the emergency stop banner
        /// </summary>
        public bool ShowEStop
        {
            get { return _ShowEStop; }
            set
            {
                if (_ShowEStop != value)
                {
                    _ShowEStop = value;
                    Arrange();
                }
            }
        }

        /// <summary>
        /// Creates the dock with all lights disabled
        /// </summary>
        public StatusBar
            (
            )
        {
            foreach (Leds Led in Enum.GetValues<Leds>())
            {
                States[Led] = LedState.Disabled;
            }

            FlashTimer.Interval = ERROR_FLASH_PERIOD_MS;
            FlashTimer.Tick += FlashTimer_Tick;
            FlashTimer.Start();

            Arrange();
        }

        /// <summary>
        /// Stops the timer when the dock is no longer needed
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
        /// Hides the LEDs
        /// </summary>
        public void HideLeds
            (
            )
        {
            LedsHidden = true;
            Arrange();
        }

        /// <summary>
        /// Sets the state of an LED
        /// </summary>
        /// <param name="led">LED to change</param>
        /// <param name="NewState">New state</param>
        public void SetLedState
            (
            Leds led,
            LedState NewState
            )
        {
            // Ensure UI updates happen on the UI thread
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => SetLedState(led, NewState)));
                return;
            }

            if (States[led] != NewState)
            {
                States[led] = NewState;
                Invalidate();
            }
        }

        /// <summary>
        /// Flash LEDs
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void FlashTimer_Tick
            (
            object? sender,
            EventArgs e
            )
        {
            FlashOn = !FlashOn;
            if (States.ContainsValue(LedState.Error) || States.ContainsValue(LedState.OKFlash)) Invalidate();
        }

        /// <summary>
        /// Resizes the dock for what has to be shown
        /// </summary>
        private void Arrange
            (
            )
        {
            float DockHeight = (LedsHidden ? 0 : LEDS_HEIGHT) + (ShowEStop ? BANNER_HEIGHT : 0);

            // an emergency stop has to be visible even when the lights are hidden
            Visible = DockHeight > 0;
            if (DockHeight > 0) DesignSize = new SizeF(DOCK_WIDTH, DockHeight);

            Invalidate();
            OnArrangementChanged?.Invoke();
        }

        /// <summary>
        /// Gets the color for a light
        /// </summary>
        /// <param name="State">State of the light</param>
        /// <returns>Color to show now</returns>
        private Color GetLedColor
            (
            LedState State
            )
        {
            UiPalette Colors = UiTheme.Palette;

            switch (State)
            {
                case LedState.OK: return Colors.LedOk;
                case LedState.OKFlash: return FlashOn ? Colors.LedOk : Colors.LedOff;
                case LedState.Warning: return Colors.LedWarning;
                case LedState.Error: return FlashOn ? Colors.LedError : Colors.LedOff;
                default: return Colors.LedDisabled;
            }
        }

        /// <summary>
        /// Draws the banner and the lights
        /// </summary>
        /// <param name="Canvas">Surface to draw on</param>
        protected override void PaintContent
            (
            Graphics Canvas
            )
        {
            float LedsTop = 0;

            if (ShowEStop)
            {
                using (SolidBrush BannerBrush = new SolidBrush(UiPalette.STOP_FILL))
                using (SolidBrush BannerTextBrush = new SolidBrush(UiPalette.ON_FILL_TEXT))
                using (StringFormat Centered = new StringFormat())
                {
                    Centered.Alignment = StringAlignment.Center;
                    Centered.LineAlignment = StringAlignment.Center;
                    RectangleF Banner = new RectangleF(0, 0, DOCK_WIDTH, BANNER_HEIGHT);
                    Canvas.FillRectangle(BannerBrush, Banner);
                    Canvas.DrawString("EMERGENCY STOP", UiFonts.Get(BANNER_FONT_PX), BannerTextBrush, Banner, Centered);
                }

                LedsTop = BANNER_HEIGHT;
            }

            if (LedsHidden) return;

            Font LabelFont = UiFonts.Get(LABEL_FONT_PX);
            using (SolidBrush LabelBrush = new SolidBrush(UiTheme.Palette.TextDim))
            using (Pen LedOutline = new Pen(UiTheme.Palette.Border, 1))
            using (StringFormat Middle = new StringFormat(StringFormat.GenericTypographic))
            {
                Middle.LineAlignment = StringAlignment.Center;

                foreach (LedGroup Group in Groups)
                {
                    float LabelWidth = Canvas.MeasureString(Group.Label, LabelFont, PointF.Empty, StringFormat.GenericTypographic).Width;
                    RectangleF LabelBounds = new RectangleF(Group.Left, LedsTop + Group.Top, DOCK_WIDTH, ROW_HEIGHT);
                    Canvas.DrawString(Group.Label, LabelFont, LabelBrush, LabelBounds, Middle);

                    float LedLeft = Group.Left + LabelWidth + LABEL_GAP;
                    float LedTop = LedsTop + Group.Top + ((ROW_HEIGHT - LED_SIZE) / 2);
                    foreach (Leds Led in Group.Members)
                    {
                        using (SolidBrush LedBrush = new SolidBrush(GetLedColor(States[Led])))
                        {
                            Canvas.FillEllipse(LedBrush, LedLeft, LedTop, LED_SIZE, LED_SIZE);
                        }
                        Canvas.DrawEllipse(LedOutline, LedLeft, LedTop, LED_SIZE, LED_SIZE);
                        LedLeft += LED_PITCH;
                    }
                }
            }
        }
    }
}
