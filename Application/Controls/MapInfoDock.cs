using System;
using System.Drawing;

namespace AgGrade.Controls
{
    /// <summary>
    /// Dock at the top of the map that shows the name of the field or survey, the heading and the speed
    /// </summary>
    public class MapInfoDock : FloatingDock
    {
        private const float DOCK_HEIGHT = 52F;
        private const float PADDING = 22F;
        private const float GAP = 20F;
        private const float FONT_PX = 21F;
        private const float SEPARATOR_INSET = 14F;
        private const float RECORDING_SIZE = 14F;
        private const float RECORDING_GAP = 10F;

        /// <summary>Widest heading, used so the dock does not change size while driving</summary>
        private const string WIDEST_HEADING = "888.8°";

        /// <summary>Widest speed, used so the dock does not change size while driving</summary>
        private const string WIDEST_SPEED = "88.8 MPH";

        private string MapName = string.Empty;
        private string Heading = string.Empty;
        private string Speed = string.Empty;
        private bool Recording = false;
        private float NameWidth = 0;
        private readonly float HeadingWidth;
        private readonly float SpeedWidth;

        /// <summary>
        /// Raised when the width has changed and the dock has to be centered again
        /// </summary>
        public event Action? OnArrangementChanged = null;

        /// <summary>
        /// Creates the dock
        /// </summary>
        public MapInfoDock
            (
            )
        {
            HeadingWidth = MeasureText(WIDEST_HEADING);
            SpeedWidth = MeasureText(WIDEST_SPEED);
            Arrange();
        }

        /// <summary>
        /// Shows the name of the field or survey
        /// </summary>
        /// <param name="MapName">Name to show or empty for none</param>
        /// <param name="Recording">true to show that a survey is being recorded</param>
        public void ShowName
            (
            string MapName,
            bool Recording
            )
        {
            this.MapName = MapName;
            this.Recording = Recording;
            NameWidth = (MapName.Length > 0) ? MeasureText(MapName) : 0;
            Arrange();
        }

        /// <summary>
        /// Shows how the tractor is moving
        /// </summary>
        /// <param name="Heading">Heading to show</param>
        /// <param name="Speed">Speed to show</param>
        public void ShowMovement
            (
            string Heading,
            string Speed
            )
        {
            // called several times per second, so only repaint when something is different
            if ((this.Heading == Heading) && (this.Speed == Speed)) return;

            this.Heading = Heading;
            this.Speed = Speed;
            Invalidate();
        }

        /// <summary>
        /// Measures text in design units
        /// </summary>
        /// <param name="Text">Text to measure</param>
        /// <returns>Width of the text</returns>
        static private float MeasureText
            (
            string Text
            )
        {
            // a bitmap is used because the dock has no window to measure with until it is shown
            using (Bitmap Surface = new Bitmap(1, 1))
            using (Graphics Canvas = Graphics.FromImage(Surface))
            {
                return Canvas.MeasureString(Text, UiFonts.Get(FONT_PX), PointF.Empty, StringFormat.GenericTypographic).Width + 1;
            }
        }

        /// <summary>
        /// Gets the width of the name with its separator and recording light
        /// </summary>
        /// <returns>Width in design units</returns>
        private float GetNameSectionWidth
            (
            )
        {
            if (NameWidth == 0) return 0;
            return (Recording ? RECORDING_SIZE + RECORDING_GAP : 0) + NameWidth + (GAP * 2);
        }

        /// <summary>
        /// Resizes the dock to fit the text
        /// </summary>
        private void Arrange
            (
            )
        {
            DesignSize = new SizeF((PADDING * 2) + GetNameSectionWidth() + HeadingWidth + GAP + SpeedWidth, DOCK_HEIGHT);
            OnArrangementChanged?.Invoke();
        }

        /// <summary>
        /// Draws the text
        /// </summary>
        /// <param name="Canvas">Surface to draw on</param>
        protected override void PaintContent
            (
            Graphics Canvas
            )
        {
            Font TextFont = UiFonts.Get(FONT_PX);
            float Left = PADDING;

            using (SolidBrush TextBrush = new SolidBrush(UiTheme.Palette.Text))
            using (StringFormat Format = new StringFormat(StringFormat.GenericTypographic))
            {
                Format.LineAlignment = StringAlignment.Center;
                Format.FormatFlags |= StringFormatFlags.NoWrap;

                if (NameWidth > 0)
                {
                    if (Recording)
                    {
                        using (SolidBrush RecordingBrush = new SolidBrush(UiTheme.Palette.LedError))
                        {
                            Canvas.FillEllipse(RecordingBrush, Left, (DOCK_HEIGHT - RECORDING_SIZE) / 2, RECORDING_SIZE, RECORDING_SIZE);
                        }
                        Left += RECORDING_SIZE + RECORDING_GAP;
                    }

                    Canvas.DrawString(MapName, TextFont, TextBrush, new RectangleF(Left, 0, NameWidth + GAP, DOCK_HEIGHT), Format);
                    Left += NameWidth + GAP;

                    using (Pen SeparatorPen = new Pen(UiTheme.Palette.Border, 1))
                    {
                        Canvas.DrawLine(SeparatorPen, Left, SEPARATOR_INSET, Left, DOCK_HEIGHT - SEPARATOR_INSET);
                    }
                    Left += GAP;
                }

                // numbers are right aligned so the units stay still while the values change
                Format.Alignment = StringAlignment.Far;
                Canvas.DrawString(Heading, TextFont, TextBrush, new RectangleF(Left, 0, HeadingWidth, DOCK_HEIGHT), Format);
                Left += HeadingWidth + GAP;
                Canvas.DrawString(Speed, TextFont, TextBrush, new RectangleF(Left, 0, SpeedWidth, DOCK_HEIGHT), Format);
            }
        }
    }
}
