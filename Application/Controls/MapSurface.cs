using System.ComponentModel;
using System.Windows.Forms;

namespace AgGrade.Controls
{
    /// <summary>
    /// The part of the screen that shows the map
    /// </summary>
    public class MapSurface : Control
    {
        /// <summary>Draws the map, or null when there is no map to show</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public MapRenderer? Renderer { get; set; }

        /// <summary>
        /// Creates the surface
        /// </summary>
        public MapSurface
            (
            )
        {
            // every pixel is replaced in one step, so there is no need to clear it first or to use another buffer
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);
            SetStyle(ControlStyles.Selectable, false);
        }

        /// <summary>
        /// Shows the map
        /// </summary>
        /// <param name="e">Paint details</param>
        protected override void OnPaint
            (
            PaintEventArgs e
            )
        {
            if (Renderer != null)
            {
                Renderer.Show(e.Graphics, ClientSize);
            }
            else
            {
                e.Graphics.Clear(BackColor);
            }
        }
    }
}
