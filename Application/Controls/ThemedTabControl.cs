using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AgGrade.Controls
{
    /// <summary>
    /// Tab control that draws its own tabs, because the standard tab control cannot be shown in dark colors
    /// </summary>
    public class ThemedTabControl : TabControl, IThemed
    {
        /// <summary>Message Windows sends to find out how much space the tabs and borders need</summary>
        private const int TCM_ADJUSTRECT = 0x1328;

        /// <summary>Message to set the font that Windows uses to size the tabs</summary>
        private const int WM_SETFONT = 0x0030;

        /// <summary>Thickness of the line under the selected tab in pixels</summary>
        private const int UNDERLINE_HEIGHT = 4;

        private IntPtr FontHandle = IntPtr.Zero;

        private bool _HideTabs = false;
        /// <summary>
        /// True to only show the contents of the selected page. Used for wizards
        /// </summary>
        public bool HideTabs
        {
            get { return _HideTabs; }
            set
            {
                _HideTabs = value;
                if (IsHandleCreated) RecreateHandle();
            }
        }

        /// <summary>
        /// Creates a tab control
        /// </summary>
        public ThemedTabControl
            (
            )
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        /// <summary>
        /// Sends a message to a window
        /// </summary>
        /// <param name="WindowHandle">Window to send to</param>
        /// <param name="Message">Message number</param>
        /// <param name="WParam">First parameter</param>
        /// <param name="LParam">Second parameter</param>
        /// <returns>Depends on the message</returns>
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        static extern private IntPtr SendMessage(IntPtr WindowHandle, int Message, IntPtr WParam, IntPtr LParam);

        /// <summary>
        /// Deletes a font created for Windows
        /// </summary>
        /// <param name="Handle">Handle of font</param>
        /// <returns>true for success</returns>
        [DllImport("gdi32.dll")]
        static extern private bool DeleteObject(IntPtr Handle);

        /// <summary>
        /// Redraws in the current theme
        /// </summary>
        public void ApplyTheme
            (
            )
        {
            Invalidate();
        }

        /// <summary>
        /// Called when Windows has created the control
        /// </summary>
        /// <param name="e">Not used</param>
        protected override void OnHandleCreated
            (
            EventArgs e
            )
        {
            base.OnHandleCreated(e);
            SendFont();
        }

        /// <summary>
        /// Called when the font changes
        /// </summary>
        /// <param name="e">Not used</param>
        protected override void OnFontChanged
            (
            EventArgs e
            )
        {
            base.OnFontChanged(e);
            if (IsHandleCreated) SendFont();
        }

        /// <summary>
        /// Shows the page that was selected
        /// </summary>
        /// <param name="e">Not used</param>
        protected override void OnSelectedIndexChanged
            (
            EventArgs e
            )
        {
            // the page is shown by the base class, so it has to be inside the pause
            using RedrawPause Pause = new RedrawPause(this);
            base.OnSelectedIndexChanged(e);
        }

        /// <summary>
        /// Releases the font
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed</param>
        protected override void Dispose
            (
            bool disposing
            )
        {
            base.Dispose(disposing);
            if (FontHandle != IntPtr.Zero)
            {
                DeleteObject(FontHandle);
                FontHandle = IntPtr.Zero;
            }
        }

        /// <summary>
        /// Tells Windows which font to use when sizing the tabs.
        /// WinForms does not do this for controls that draw themselves, which would leave the tabs too small
        /// </summary>
        private void SendFont
            (
            )
        {
            IntPtr OldFont = FontHandle;
            FontHandle = Font.ToHfont();
            SendMessage(Handle, WM_SETFONT, FontHandle, new IntPtr(1));
            if (OldFont != IntPtr.Zero) DeleteObject(OldFont);

            UpdateStyles();
        }

        /// <summary>
        /// Handles messages from Windows
        /// </summary>
        /// <param name="m">Message</param>
        protected override void WndProc
            (
            ref Message m
            )
        {
            // answering without changing the rectangle makes the page fill the whole control
            if (HideTabs && (m.Msg == TCM_ADJUSTRECT) && !DesignMode)
            {
                m.Result = new IntPtr(1);
                return;
            }

            base.WndProc(ref m);
        }

        /// <summary>
        /// Draws the tabs
        /// </summary>
        /// <param name="e">Paint details</param>
        protected override void OnPaint
            (
            PaintEventArgs e
            )
        {
            UiPalette Colors = UiTheme.Palette;
            e.Graphics.Clear(Colors.Page);

            if (HideTabs) return;

            for (int Index = 0; Index < TabCount; Index++)
            {
                Rectangle Bounds = GetTabRect(Index);
                bool IsSelected = (Index == SelectedIndex);

                using (SolidBrush TabBrush = new SolidBrush(IsSelected ? Colors.OnFill : Colors.Panel))
                {
                    e.Graphics.FillRectangle(TabBrush, Bounds);
                }

                if (IsSelected)
                {
                    using (SolidBrush UnderlineBrush = new SolidBrush(Colors.OnBorder))
                    {
                        e.Graphics.FillRectangle(UnderlineBrush, Bounds.Left, Bounds.Bottom - UNDERLINE_HEIGHT, Bounds.Width, UNDERLINE_HEIGHT);
                    }
                }

                TextRenderer.DrawText(e.Graphics, TabPages[Index].Text, Font, Bounds, IsSelected ? UiPalette.ON_FILL_TEXT : Colors.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }
    }
}
