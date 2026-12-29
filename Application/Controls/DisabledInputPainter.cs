using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AgGrade.Controls
{
    /// <summary>
    /// Draws text boxes and drop down lists that are disabled, because Windows always uses its own gray
    /// for them and it is hard to read on a dark background. Does nothing while the control is enabled
    /// </summary>
    internal sealed class DisabledInputPainter : NativeWindow
    {
        /// <summary>Message sent when a window has to be drawn</summary>
        private const int WM_PAINT = 0x000F;

        /// <summary>Message that gets the area a text box draws its text in</summary>
        private const int EM_GETRECT = 0x00B2;

        /// <summary>Space between the left edge of a drop down list and its text, in pixels at 100% scaling</summary>
        private const int LIST_TEXT_MARGIN = 3;

        /// <summary>Width of the arrow on a drop down list, in pixels at 100% scaling</summary>
        private const int ARROW_WIDTH = 8;

        /// <summary>Screen resolution at 100% scaling</summary>
        private const float DESIGN_DPI = 96F;

        private readonly Control Target;

        /// <summary>
        /// Position of the edges of a rectangle, in the layout Windows uses
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRectangle
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        /// <summary>
        /// Information about a drawing operation, in the layout Windows uses
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct PaintInfo
        {
            public IntPtr DeviceContext;
            public int Erase;
            public NativeRectangle Bounds;
            public int Restore;
            public int IncrementalUpdate;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
            public byte[] Reserved;
        }

        /// <summary>
        /// Starts drawing a window
        /// </summary>
        /// <param name="WindowHandle">Window to draw</param>
        /// <param name="Info">Gets information about the drawing operation</param>
        /// <returns>Device context to draw on</returns>
        [DllImport("user32.dll")]
        static extern private IntPtr BeginPaint(IntPtr WindowHandle, out PaintInfo Info);

        /// <summary>
        /// Finishes drawing a window
        /// </summary>
        /// <param name="WindowHandle">Window that was drawn</param>
        /// <param name="Info">Information from BeginPaint</param>
        /// <returns>Always true</returns>
        [DllImport("user32.dll")]
        static extern private bool EndPaint(IntPtr WindowHandle, ref PaintInfo Info);

        /// <summary>
        /// Sends a message that returns a rectangle
        /// </summary>
        /// <param name="WindowHandle">Window to send to</param>
        /// <param name="Message">Message number</param>
        /// <param name="WParam">Not used</param>
        /// <param name="Bounds">Gets the rectangle</param>
        /// <returns>Depends on the message</returns>
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        static extern private IntPtr SendMessage(IntPtr WindowHandle, int Message, IntPtr WParam, out NativeRectangle Bounds);

        /// <summary>
        /// Starts looking after a control. The control keeps this object alive
        /// </summary>
        /// <param name="Target">Text box or drop down list to draw</param>
        public DisabledInputPainter
            (
            Control Target
            )
        {
            this.Target = Target;

            // Windows can create the control again, for example when its border is changed
            Target.HandleCreated += (sender, e) => { AssignHandle(Target.Handle); };
            if (Target.IsHandleCreated) AssignHandle(Target.Handle);

            Target.EnabledChanged += (sender, e) => { Target.Invalidate(); };
        }

        /// <summary>
        /// Called for every message sent to the control
        /// </summary>
        /// <param name="Msg">Message</param>
        protected override void WndProc
            (
            ref Message Msg
            )
        {
            if ((Msg.Msg != WM_PAINT) || !CanDraw())
            {
                base.WndProc(ref Msg);
                return;
            }

            BeginPaint(Handle, out PaintInfo Info);
            try
            {
                // draw to memory first so the control does not flicker
                using (BufferedGraphics Buffer = BufferedGraphicsManager.Current.Allocate(Info.DeviceContext, Target.ClientRectangle))
                {
                    Draw(Buffer.Graphics);
                    Buffer.Render();
                }
            }
            finally
            {
                EndPaint(Handle, ref Info);
            }
        }

        /// <summary>
        /// Checks if the control has to be drawn here instead of by Windows
        /// </summary>
        /// <returns>true to draw it here</returns>
        private bool CanDraw
            (
            )
        {
            if (Target.Enabled || Target.ClientRectangle.IsEmpty) return false;

            if (Target is TextBox Box) return !Box.Multiline;
            if (Target is ComboBox List) return List.DropDownStyle == ComboBoxStyle.DropDownList;

            return false;
        }

        /// <summary>
        /// Draws the control
        /// </summary>
        /// <param name="Canvas">Surface to draw on</param>
        private void Draw
            (
            Graphics Canvas
            )
        {
            const TextFormatFlags COMMON_FLAGS = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

            Canvas.Clear(Target.BackColor);

            // text boxes without an outline are used for instructions
            if (!(Target is TextBox Plain) || (Plain.BorderStyle != BorderStyle.None))
            {
                Rectangle Outline = Target.ClientRectangle;
                using (Pen OutlinePen = new Pen(UiTheme.Palette.Border))
                {
                    Canvas.DrawRectangle(OutlinePen, Outline.Left, Outline.Top, Outline.Width - 1, Outline.Height - 1);
                }
            }

            if (Target is TextBox Box)
            {
                TextFormatFlags Flags = COMMON_FLAGS;
                if (Box.TextAlign == HorizontalAlignment.Right) Flags |= TextFormatFlags.Right;
                if (Box.TextAlign == HorizontalAlignment.Center) Flags |= TextFormatFlags.HorizontalCenter;

                SendMessage(Handle, EM_GETRECT, IntPtr.Zero, out NativeRectangle Area);
                Rectangle TextBounds = Rectangle.FromLTRB(Area.Left, Area.Top, Area.Right, Area.Bottom);
                TextRenderer.DrawText(Canvas, Box.Text, Box.Font, TextBounds, UiTheme.Palette.TextDisabled, Flags);
            }
            else
            {
                DrawList(Canvas, COMMON_FLAGS | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }

        /// <summary>
        /// Draws the text and arrow of a drop down list
        /// </summary>
        /// <param name="Canvas">Surface to draw on</param>
        /// <param name="Flags">Options for drawing the text</param>
        private void DrawList
            (
            Graphics Canvas,
            TextFormatFlags Flags
            )
        {
            float Scale = Target.DeviceDpi / DESIGN_DPI;
            Rectangle Bounds = Target.ClientRectangle;

            // the arrow sits in a square at the right side
            Rectangle ArrowBox = new Rectangle(Bounds.Right - Bounds.Height, Bounds.Top, Bounds.Height, Bounds.Height);
            int Margin = (int)Math.Round(LIST_TEXT_MARGIN * Scale);
            Rectangle TextBounds = Rectangle.FromLTRB(Bounds.Left + Margin, Bounds.Top, ArrowBox.Left + Margin, Bounds.Bottom);

            TextRenderer.DrawText(Canvas, Target.Text, Target.Font, TextBounds, UiTheme.Palette.TextDisabled, Flags);

            float HalfWidth = ARROW_WIDTH * Scale / 2F;
            float CenterX = ArrowBox.Left + (ArrowBox.Width / 2F) + Margin;
            float CenterY = ArrowBox.Top + (ArrowBox.Height / 2F);
            Canvas.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (Pen ArrowPen = new Pen(UiTheme.Palette.TextDisabled, Scale))
            {
                Canvas.DrawLines(ArrowPen, new PointF[]
                {
                    new PointF(CenterX - HalfWidth, CenterY - (HalfWidth / 2F)),
                    new PointF(CenterX, CenterY + (HalfWidth / 2F)),
                    new PointF(CenterX + HalfWidth, CenterY - (HalfWidth / 2F))
                });
            }
        }
    }
}
