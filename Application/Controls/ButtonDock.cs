using System.Collections.Generic;
using System.Drawing;

namespace AgGrade.Controls
{
    /// <summary>
    /// Dock with a single row or column of buttons. Closes up when buttons are hidden
    /// </summary>
    public class ButtonDock : FloatingDock
    {
        private const float PADDING = 6F;
        private const float BUTTON_GAP = 4F;
        private const float SEPARATOR_SPACE = 9F;
        private const float SEPARATOR_INSET = 8F;

        private readonly SizeF ButtonSize;
        private readonly bool Vertical;
        private readonly List<DockButton> Buttons = new List<DockButton>();
        private readonly HashSet<DockButton> SeparatedButtons = new HashSet<DockButton>();
        private readonly HashSet<DockButton> HiddenButtons = new HashSet<DockButton>();
        private readonly List<float> SeparatorPositions = new List<float>();

        /// <summary>
        /// Creates a dock
        /// </summary>
        /// <param name="ButtonSize">Size of each button before scaling</param>
        /// <param name="Vertical">true to stack the buttons, false to put them side by side</param>
        public ButtonDock
            (
            SizeF ButtonSize,
            bool Vertical
            )
        {
            this.ButtonSize = ButtonSize;
            this.Vertical = Vertical;
        }

        /// <summary>
        /// Adds a button to the end of the dock
        /// </summary>
        /// <param name="Button">Button to add</param>
        /// <param name="StartsGroup">true to draw a line before the button</param>
        public void AddButton
            (
            DockButton Button,
            bool StartsGroup = false
            )
        {
            Buttons.Add(Button);
            if (StartsGroup) SeparatedButtons.Add(Button);
            Arrange();
        }

        /// <summary>
        /// Shows or hides a button
        /// </summary>
        /// <param name="Button">Button to change</param>
        /// <param name="Show">true to show</param>
        public void ShowButton
            (
            DockButton Button,
            bool Show
            )
        {
            // Visible cannot be used to store this because it is also false when the dock itself is hidden
            if (Show) HiddenButtons.Remove(Button);
            else HiddenButtons.Add(Button);

            Button.Visible = Show;
            Arrange();
        }

        /// <summary>
        /// Positions the buttons that are not hidden
        /// </summary>
        private void Arrange
            (
            )
        {
            SeparatorPositions.Clear();
            float ButtonLength = Vertical ? ButtonSize.Height : ButtonSize.Width;
            float Position = PADDING;
            bool First = true;

            foreach (DockButton Button in Buttons)
            {
                if (HiddenButtons.Contains(Button)) continue;

                if (!First)
                {
                    Position += BUTTON_GAP;
                    if (SeparatedButtons.Contains(Button))
                    {
                        SeparatorPositions.Add(Position + ((SEPARATOR_SPACE - BUTTON_GAP) / 2));
                        Position += SEPARATOR_SPACE;
                    }
                }

                PointF Corner = Vertical ? new PointF(PADDING, Position) : new PointF(Position, PADDING);
                Place(Button, new RectangleF(Corner, ButtonSize));
                Position += ButtonLength;
                First = false;
            }

            Position += PADDING;
            DesignSize = Vertical
                ? new SizeF(ButtonSize.Width + (PADDING * 2), Position)
                : new SizeF(Position, ButtonSize.Height + (PADDING * 2));
        }

        /// <summary>
        /// Draws the lines between groups
        /// </summary>
        /// <param name="Canvas">Surface to draw on</param>
        protected override void PaintContent
            (
            Graphics Canvas
            )
        {
            using (Pen SeparatorPen = new Pen(UiTheme.Palette.Border, 1))
            {
                foreach (float Position in SeparatorPositions)
                {
                    if (Vertical) Canvas.DrawLine(SeparatorPen, SEPARATOR_INSET, Position, DesignSize.Width - SEPARATOR_INSET, Position);
                    else Canvas.DrawLine(SeparatorPen, Position, SEPARATOR_INSET, Position, DesignSize.Height - SEPARATOR_INSET);
                }
            }
        }
    }
}
