using System.Drawing;
using System.Windows.Forms;

namespace AgGrade.Controls
{
    /// <summary>
    /// Group box that draws its outline in the colors of the current theme
    /// </summary>
    public class ThemedGroupBox : GroupBox, IThemed
    {
        /// <summary>Distance from the left edge to the title in pixels</summary>
        private const int TITLE_LEFT = 8;

        /// <summary>
        /// Redraws in the current theme
        /// </summary>
        public void ApplyTheme
            (
            )
        {
            BackColor = UiTheme.Palette.Page;
            ForeColor = UiTheme.Palette.Text;
            Invalidate();
        }

        /// <summary>
        /// Draws the outline and the title
        /// </summary>
        /// <param name="e">Paint details</param>
        protected override void OnPaint
            (
            PaintEventArgs e
            )
        {
            e.Graphics.Clear(BackColor);

            Size TitleSize = TextRenderer.MeasureText(e.Graphics, Text, Font);
            int OutlineTop = TitleSize.Height / 2;

            using (Pen OutlinePen = new Pen(UiTheme.Palette.Border))
            {
                e.Graphics.DrawRectangle(OutlinePen, 0, OutlineTop, Width - 1, Height - OutlineTop - 1);
            }

            // the background of the title leaves a gap in the outline
            Rectangle TitleBounds = new Rectangle(new Point(TITLE_LEFT, 0), TitleSize);
            TextRenderer.DrawText(e.Graphics, Text, Font, TitleBounds, ForeColor, BackColor);
        }
    }
}
