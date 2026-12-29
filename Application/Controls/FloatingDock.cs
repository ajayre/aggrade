using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace AgGrade.Controls
{
    /// <summary>
    /// A rounded panel that floats over the map and holds a group of controls.
    /// Everything is positioned in units of a 1280 x 800 screen and scaled to the actual screen,
    /// so buttons keep the same physical size whatever Windows display scaling is used
    /// </summary>
    public class FloatingDock : Control, IThemed
    {
        /// <summary>Width of the screen that docks are designed for</summary>
        public const float DESIGN_WIDTH = 1280F;

        /// <summary>Height of the screen that docks are designed for</summary>
        public const float DESIGN_HEIGHT = 800F;

        /// <summary>Space between docks and the edge of the screen</summary>
        public const float EDGE_MARGIN = 16F;

        /// <summary>Docks are not made smaller than this, to keep the text readable in a small window</summary>
        private const float MIN_SCALE = 0.75F;

        /// <summary>Radius of dock corners</summary>
        private const float CORNER_RADIUS = 10F;

        /// <summary>Size of group headings</summary>
        private const float HEADING_FONT_PX = 12F;

        /// <summary>Position of each control inside the dock before scaling</summary>
        private readonly Dictionary<Control, RectangleF> Slots = new Dictionary<Control, RectangleF>();

        /// <summary>Group headings and their positions before scaling</summary>
        private readonly List<KeyValuePair<string, PointF>> Headings = new List<KeyValuePair<string, PointF>>();

        private float _UiScale = 1F;
        /// <summary>
        /// Number of screen pixels for each design unit
        /// </summary>
        public float UiScale
        {
            get { return _UiScale; }
            set
            {
                if (_UiScale != value)
                {
                    _UiScale = value;
                    RefreshLayout();
                }
            }
        }

        private SizeF _DesignSize = new SizeF(1, 1);
        /// <summary>
        /// Size of the dock before scaling
        /// </summary>
        public SizeF DesignSize
        {
            get { return _DesignSize; }
            protected set
            {
                _DesignSize = value;
                RefreshLayout();
            }
        }

        /// <summary>
        /// Creates an empty dock
        /// </summary>
        public FloatingDock
            (
            )
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
        }

        /// <summary>
        /// Scaling is handled by UiScale, so WinForms must not scale the contents as well
        /// </summary>
        protected override bool ScaleChildren
        {
            get { return false; }
        }

        /// <summary>
        /// Works out the scale to use for a screen
        /// </summary>
        /// <param name="Screen">Size of the area that docks float over</param>
        /// <returns>Number of screen pixels for each design unit</returns>
        static public float ScaleFor
            (
            Size Screen
            )
        {
            return Math.Max(MIN_SCALE, Math.Min(Screen.Width / DESIGN_WIDTH, Screen.Height / DESIGN_HEIGHT));
        }

        /// <summary>
        /// Creates the outline of a rounded rectangle
        /// </summary>
        /// <param name="Bounds">Position and size</param>
        /// <param name="Radius">Radius of corners</param>
        /// <returns>Path that the caller must dispose</returns>
        static public GraphicsPath RoundedRectangle
            (
            RectangleF Bounds,
            float Radius
            )
        {
            // angles in degrees where each corner starts, and the length of each corner
            const float LEFT = 180F;
            const float TOP = 270F;
            const float RIGHT = 0F;
            const float BOTTOM = 90F;
            const float QUARTER = 90F;

            float Diameter = Radius * 2;
            GraphicsPath Outline = new GraphicsPath();
            Outline.AddArc(Bounds.Left, Bounds.Top, Diameter, Diameter, LEFT, QUARTER);
            Outline.AddArc(Bounds.Right - Diameter, Bounds.Top, Diameter, Diameter, TOP, QUARTER);
            Outline.AddArc(Bounds.Right - Diameter, Bounds.Bottom - Diameter, Diameter, Diameter, RIGHT, QUARTER);
            Outline.AddArc(Bounds.Left, Bounds.Bottom - Diameter, Diameter, Diameter, BOTTOM, QUARTER);
            Outline.CloseFigure();
            return Outline;
        }

        /// <summary>
        /// Redraws the dock and its contents in the current theme
        /// </summary>
        public virtual void ApplyTheme
            (
            )
        {
            BackColor = UiTheme.Palette.Panel;
            Invalidate(true);
        }

        /// <summary>
        /// Adds or moves a control
        /// </summary>
        /// <param name="Item">Control to place</param>
        /// <param name="Bounds">Position and size before scaling</param>
        protected void Place
            (
            Control Item,
            RectangleF Bounds
            )
        {
            Slots[Item] = Bounds;
            if (Item.Parent != this) Controls.Add(Item);
            Item.Bounds = ToScreen(Bounds);
        }

        /// <summary>
        /// Adds a heading above a group of controls
        /// </summary>
        /// <param name="Text">Text to show</param>
        /// <param name="Position">Top left corner before scaling</param>
        protected void AddHeading
            (
            string Text,
            PointF Position
            )
        {
            Headings.Add(new KeyValuePair<string, PointF>(Text, Position));
        }

        /// <summary>
        /// Removes all headings
        /// </summary>
        protected void ClearHeadings
            (
            )
        {
            Headings.Clear();
        }

        /// <summary>
        /// Draws the parts of the dock that are not controls
        /// </summary>
        /// <param name="Canvas">Surface to draw on, already scaled to design units</param>
        protected virtual void PaintContent
            (
            Graphics Canvas
            )
        {
        }

        /// <summary>
        /// Draws the dock
        /// </summary>
        /// <param name="e">Paint details</param>
        protected override void OnPaint
            (
            PaintEventArgs e
            )
        {
            Graphics Canvas = e.Graphics;
            Canvas.Clear(UiTheme.Palette.Panel);
            Canvas.SmoothingMode = SmoothingMode.AntiAlias;
            Canvas.PixelOffsetMode = PixelOffsetMode.HighQuality;
            Canvas.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            Canvas.ScaleTransform(UiScale, UiScale);

            PaintContent(Canvas);

            using (SolidBrush HeadingBrush = new SolidBrush(UiTheme.Palette.Heading))
            {
                foreach (KeyValuePair<string, PointF> Heading in Headings)
                {
                    Canvas.DrawString(Heading.Key, UiFonts.Get(HEADING_FONT_PX), HeadingBrush, Heading.Value);
                }
            }

            // the outline is drawn last and in screen pixels, so it stays on top and lines up with the clipped edge
            Canvas.ResetTransform();
            using (GraphicsPath Outline = RoundedRectangle(new RectangleF(0, 0, Width, Height), CORNER_RADIUS * UiScale))
            using (Pen BorderPen = new Pen(UiTheme.Palette.Border, 2 * Math.Max(1F, UiScale)))
            {
                Canvas.DrawPath(BorderPen, Outline);
            }
        }

        /// <summary>
        /// Resizes the dock and its contents to match the current scale
        /// </summary>
        private void RefreshLayout
            (
            )
        {
            Size = ToScreen(new RectangleF(PointF.Empty, DesignSize)).Size;

            Region? OldRegion = Region;
            using (GraphicsPath Outline = RoundedRectangle(new RectangleF(0, 0, Width, Height), CORNER_RADIUS * UiScale))
            {
                Region = new Region(Outline);
            }
            OldRegion?.Dispose();

            foreach (KeyValuePair<Control, RectangleF> Slot in Slots)
            {
                Slot.Key.Bounds = ToScreen(Slot.Value);
            }

            Invalidate(true);
        }

        /// <summary>
        /// Converts from design units to screen pixels
        /// </summary>
        /// <param name="Bounds">Position and size in design units</param>
        /// <returns>Position and size in pixels</returns>
        private Rectangle ToScreen
            (
            RectangleF Bounds
            )
        {
            return Rectangle.Round(new RectangleF(Bounds.X * UiScale, Bounds.Y * UiScale, Bounds.Width * UiScale, Bounds.Height * UiScale));
        }

        /// <summary>
        /// Ignores requests from WinForms to scale the dock because UiScale already does it
        /// </summary>
        /// <param name="Factor">Not used</param>
        /// <param name="Specified">Not used</param>
        protected override void ScaleControl
            (
            SizeF Factor,
            BoundsSpecified Specified
            )
        {
        }
    }
}
