using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AgGrade.Controls
{
    /// <summary>
    /// Keeps the old contents of a control on the screen while new contents are being built,
    /// then draws all of the new contents in one step. Stops flicker when switching between pages.
    /// Use with a using statement. Pauses can be nested and only the outermost one draws
    /// </summary>
    public sealed class RedrawPause : IDisposable
    {
        /// <summary>Message that turns drawing of a window off and on</summary>
        private const int WM_SETREDRAW = 0x000B;

        /// <summary>Index of the extended styles of a window</summary>
        private const int GWL_EXSTYLE = -20;

        /// <summary>Extended style that draws a window and everything in it to memory before showing it</summary>
        private const int WS_EX_COMPOSITED = 0x02000000;

        /// <summary>Redraw option to mark the whole window as needing to be drawn</summary>
        private const uint RDW_INVALIDATE = 0x0001;

        /// <summary>Redraw option to draw the background as well</summary>
        private const uint RDW_ERASE = 0x0004;

        /// <summary>Redraw option to include all child windows</summary>
        private const uint RDW_ALLCHILDREN = 0x0080;

        /// <summary>Redraw option to finish drawing before returning</summary>
        private const uint RDW_UPDATENOW = 0x0100;

        /// <summary>Redraw option to include borders and scroll bars</summary>
        private const uint RDW_FRAME = 0x0400;

        /// <summary>Controls that are paused now</summary>
        static private readonly HashSet<Control> PausedControls = new HashSet<Control>();

        private readonly Control Target;
        private readonly bool IsActive;

        /// <summary>
        /// True if the control was already paused, so this pause has no effect
        /// </summary>
        public bool IsNested { get; private set; }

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
        /// Gets a setting of a window
        /// </summary>
        /// <param name="WindowHandle">Window to read</param>
        /// <param name="Index">Setting to get</param>
        /// <returns>Value of setting</returns>
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        static extern private int GetWindowLong(IntPtr WindowHandle, int Index);

        /// <summary>
        /// Changes a setting of a window
        /// </summary>
        /// <param name="WindowHandle">Window to change</param>
        /// <param name="Index">Setting to change</param>
        /// <param name="Value">New value</param>
        /// <returns>Previous value</returns>
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        static extern private int SetWindowLong(IntPtr WindowHandle, int Index, int Value);

        /// <summary>
        /// Draws a window
        /// </summary>
        /// <param name="WindowHandle">Window to draw</param>
        /// <param name="UpdateRectangle">Not used</param>
        /// <param name="UpdateRegion">Not used</param>
        /// <param name="Flags">Redraw options</param>
        /// <returns>true for success</returns>
        [DllImport("user32.dll")]
        static extern private bool RedrawWindow(IntPtr WindowHandle, IntPtr UpdateRectangle, IntPtr UpdateRegion, uint Flags);

        /// <summary>
        /// Pauses drawing of a control. Must be used on the UI thread
        /// </summary>
        /// <param name="Target">Control whose contents are going to change. Must not be a form</param>
        public RedrawPause
            (
            Control Target
            )
        {
            this.Target = Target;
            IsNested = PausedControls.Contains(Target);

            // there is nothing on the screen to keep until the control is showing
            IsActive = !IsNested && Target.IsHandleCreated && Target.Visible;

            if (IsActive)
            {
                PausedControls.Add(Target);
                SendMessage(Target.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            }
        }

        /// <summary>
        /// Shows the new contents
        /// </summary>
        public void Dispose
            (
            )
        {
            if (!IsActive || !PausedControls.Remove(Target)) return;
            if (Target.IsDisposed || !Target.IsHandleCreated) return;

            SendMessage(Target.Handle, WM_SETREDRAW, new IntPtr(1), IntPtr.Zero);

            // the whole window is drawn because docks around the page change at the same time
            Control Window = Target.FindForm() ?? Target;

            // only composite for this one step, because it would slow down the map if it was always on
            int Style = GetWindowLong(Window.Handle, GWL_EXSTYLE);
            SetWindowLong(Window.Handle, GWL_EXSTYLE, Style | WS_EX_COMPOSITED);
            RedrawWindow(Window.Handle, IntPtr.Zero, IntPtr.Zero, RDW_INVALIDATE | RDW_ERASE | RDW_FRAME | RDW_ALLCHILDREN | RDW_UPDATENOW);
            SetWindowLong(Window.Handle, GWL_EXSTYLE, Style);
        }
    }
}
