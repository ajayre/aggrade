using System.Drawing;

namespace AgGrade.Controls
{
    /// <summary>
    /// Dock at the right of the map with the buttons that control the map.
    /// Buttons are arranged in groups that are two buttons wide
    /// </summary>
    public class MapOptionsDock : FloatingDock
    {
        private const float PADDING = 8F;
        private const float TOP_PADDING = 6F;
        private const float BUTTON_SIZE = 72F;
        private const float BUTTON_GAP = 4F;
        private const float HEADING_INDENT = 5F;
        private const float HEADING_HEIGHT = 25F;
        private const float HEADING_TOP = 4F;
        private const int COLUMNS = 2;
        private const float CONTENT_WIDTH = (BUTTON_SIZE * COLUMNS) + BUTTON_GAP;

        /// <summary>Bottom of the last row that was added</summary>
        private float NextTop = TOP_PADDING;

        /// <summary>
        /// Hides all buttons ready for groups to be added
        /// </summary>
        public void Clear
            (
            )
        {
            foreach (System.Windows.Forms.Control Button in Controls)
            {
                Button.Visible = false;
            }

            ClearHeadings();
            NextTop = TOP_PADDING;
        }

        /// <summary>
        /// Adds a group of buttons below the existing groups
        /// </summary>
        /// <param name="Heading">Name of the group</param>
        /// <param name="Buttons">Buttons in the group</param>
        public void AddGroup
            (
            string Heading,
            params DockButton[] Buttons
            )
        {
            AddHeading(Heading, new PointF(PADDING + HEADING_INDENT - 2, NextTop + HEADING_TOP));
            NextTop += HEADING_HEIGHT;

            for (int Index = 0; Index < Buttons.Length; Index++)
            {
                int Column = Index % COLUMNS;
                Place(Buttons[Index], new RectangleF(PADDING + (Column * (BUTTON_SIZE + BUTTON_GAP)), NextTop, BUTTON_SIZE, BUTTON_SIZE));
                Buttons[Index].Visible = true;

                // move down after a full row or after the last button
                if ((Column == COLUMNS - 1) || (Index == Buttons.Length - 1)) NextTop += BUTTON_SIZE + BUTTON_GAP;
            }

            DesignSize = new SizeF(CONTENT_WIDTH + (PADDING * 2), NextTop + PADDING - BUTTON_GAP);
        }

        /// <summary>
        /// Adds a button that fills the width of the dock
        /// </summary>
        /// <param name="Button">Button to add</param>
        /// <param name="Height">Height of the button before scaling</param>
        public void AddWideButton
            (
            DockButton Button,
            float Height
            )
        {
            Place(Button, new RectangleF(PADDING, NextTop, CONTENT_WIDTH, Height));
            Button.Visible = true;
            NextTop += Height + BUTTON_GAP;
            DesignSize = new SizeF(CONTENT_WIDTH + (PADDING * 2), NextTop + PADDING - BUTTON_GAP);
        }
    }
}
