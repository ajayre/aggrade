using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;

using AgGrade.Data;

namespace AgGrade.Controls
{
    /// <summary>
    /// Draws the map on its own thread, so drawing never holds up the buttons or the blade controls.
    /// One frame is shown while the next one is being drawn, then they are swapped
    /// </summary>
    public sealed class MapRenderer : IDisposable
    {
        /// <summary>Shortest time between the start of one frame and the start of the next</summary>
        private const int MIN_FRAME_PERIOD_MS = 50;

        /// <summary>
        /// Time to wait before drawing. Locations and headings arrive in separate messages just after each other,
        /// a frame between them would have the new location with the old heading
        /// </summary>
        private const int SETTLE_TIME_MS = 15;

        /// <summary>Longest time to wait for a frame to be finished when closing</summary>
        private const int CLOSE_TIMEOUT_MS = 2000;

        /// <summary>Report a problem when this many frames in a row could not be drawn</summary>
        private const int MAX_FAILURES = 5;

        /// <summary>The pixels contain colors and not positions in a palette</summary>
        private const uint DIB_RGB_COLORS = 0;

        /// <summary>
        /// Describes pixels to Windows
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapInfoHeader
        {
            public int Size;
            public int Width;
            public int Height;
            public short Planes;
            public short BitsPerPixel;
            public int Compression;
            public int ImageSize;
            public int PixelsPerMeterX;
            public int PixelsPerMeterY;
            public int ColorsUsed;
            public int ColorsImportant;
        }

        [DllImport("gdi32.dll")]
        static extern private int SetDIBitsToDevice(IntPtr DeviceContext, int Left, int Top, int Width, int Height, int SourceLeft, int SourceTop, int FirstRow, int Rows, uint[] Pixels, ref BitmapInfoHeader Info, uint ColorUse);

        private readonly MapGenerator Generator;
        private readonly Func<MapScene?> GetScene;
        private readonly Thread DrawThread;
        private readonly AutoResetEvent FrameNeeded = new AutoResetEvent(false);

        // held while drawing a frame
        private readonly object DrawLock = new object();

        // held while showing or swapping frames. When both locks are needed, DrawLock is always taken first
        private readonly object ShowLock = new object();

        private MapFrame? ShownFrame;
        private MapFrame? NextFrame;
        private volatile bool IsClosing;
        private long LastFrameTime;

        /// <summary>Time taken to draw the last frame in milliseconds</summary>
        public long LastFrameMs { get; private set; }

        /// <summary>
        /// Called when there is a new frame to show, usually on the drawing thread
        /// </summary>
        public event Action? OnFrameReady;

        /// <summary>
        /// Called on the drawing thread when the map cannot be drawn
        /// </summary>
        public event Action<Exception>? OnFailed;

        /// <summary>
        /// Starts drawing in the background
        /// </summary>
        /// <param name="Generator">Draws the frames. Must not be used by anything else, and is disposed with this object</param>
        /// <param name="GetScene">Gets what to draw, or null if there is nothing to draw yet. Called on the drawing thread</param>
        public MapRenderer
            (
            MapGenerator Generator,
            Func<MapScene?> GetScene
            )
        {
            this.Generator = Generator;
            this.GetScene = GetScene;

            Generator.OnContentReady += RequestFrame;

            DrawThread = new Thread(DrawFrames)
            {
                Name = "Map Drawing",
                IsBackground = true
            };
            DrawThread.Start();
        }

        /// <summary>
        /// Asks for a new frame because something has changed. Can be called on any thread
        /// </summary>
        public void RequestFrame
            (
            )
        {
            FrameNeeded.Set();
        }

        /// <summary>
        /// Asks for a new frame if there has not been one for a while. Can be called on any thread
        /// </summary>
        /// <param name="PeriodMs">Longest time to go without a new frame</param>
        public void RequestFrameIfOlderThan
            (
            int PeriodMs
            )
        {
            if (Environment.TickCount64 - Volatile.Read(ref LastFrameTime) >= PeriodMs) RequestFrame();
        }

        /// <summary>
        /// Draws a frame and waits until it is finished
        /// </summary>
        public void DrawNow
            (
            )
        {
            DrawFrame();
        }

        /// <summary>
        /// Shows the last frame that was drawn
        /// </summary>
        /// <param name="Canvas">Surface to draw on</param>
        /// <param name="Size">Size of the surface</param>
        public void Show
            (
            Graphics Canvas,
            Size Size
            )
        {
            lock (ShowLock)
            {
                // while the map is being resized the last frame has the old size
                if ((ShownFrame == null) || (ShownFrame.Width != Size.Width) || (ShownFrame.Height != Size.Height))
                {
                    Canvas.Clear(MapColors.Background);
                }

                if (ShownFrame != null)
                {
                    CopyToScreen(Canvas, ShownFrame, (Size.Width - ShownFrame.Width) / 2, (Size.Height - ShownFrame.Height) / 2);
                }
            }
        }

        /// <summary>
        /// Copies a frame to the screen. Drawing the frame with a Graphics object takes about 20 times longer
        /// </summary>
        /// <param name="Canvas">Surface to draw on</param>
        /// <param name="Source">Frame to copy</param>
        /// <param name="Left">Left edge of the frame on the surface</param>
        /// <param name="Top">Top edge of the frame on the surface</param>
        static private void CopyToScreen
            (
            Graphics Canvas,
            MapFrame Source,
            int Left,
            int Top
            )
        {
            BitmapInfoHeader Info = new BitmapInfoHeader
            {
                Size = Marshal.SizeOf<BitmapInfoHeader>(),
                Width = Source.Width,
                // negative because the first row is at the top
                Height = -Source.Height,
                Planes = 1,
                BitsPerPixel = 32
            };

            IntPtr DeviceContext = Canvas.GetHdc();
            try
            {
                SetDIBitsToDevice(DeviceContext, Left, Top, Source.Width, Source.Height, 0, 0, 0, Source.Height, Source.Pixels, ref Info, DIB_RGB_COLORS);
            }
            finally
            {
                Canvas.ReleaseHdc(DeviceContext);
            }
        }

        /// <summary>
        /// Draws frames until this object is disposed
        /// </summary>
        private void DrawFrames
            (
            )
        {
            Stopwatch SinceLastFrame = new Stopwatch();
            int Failures = 0;

            while (true)
            {
                FrameNeeded.WaitOne();

                int WaitMs = SinceLastFrame.IsRunning ? MIN_FRAME_PERIOD_MS - (int)SinceLastFrame.ElapsedMilliseconds : 0;
                if (!IsClosing) Thread.Sleep(Math.Max(WaitMs, SETTLE_TIME_MS));
                if (IsClosing) return;

                // everything that has arrived until now is included in this frame
                FrameNeeded.Reset();

                SinceLastFrame.Restart();

                try
                {
                    DrawFrame();
                    Failures = 0;
                }
                catch (Exception ex)
                {
                    // one bad frame does not matter, but a map that has stopped moving must not go unnoticed
                    Failures++;
                    if (Failures == MAX_FAILURES) OnFailed?.Invoke(ex);
                }
            }
        }

        /// <summary>
        /// Draws a frame and makes it the one that is shown
        /// </summary>
        private void DrawFrame
            (
            )
        {
            lock (DrawLock)
            {
                if (IsClosing) return;

                MapScene? Scene = GetScene();
                if ((Scene == null) || (Scene.Width <= 0) || (Scene.Height <= 0)) return;

                Stopwatch FrameTime = Stopwatch.StartNew();

                if ((NextFrame == null) || (NextFrame.Width != Scene.Width) || (NextFrame.Height != Scene.Height))
                {
                    NextFrame?.Dispose();
                    NextFrame = new MapFrame(Scene.Width, Scene.Height);
                }

                Generator.Generate(NextFrame, Scene);

                lock (ShowLock)
                {
                    (ShownFrame, NextFrame) = (NextFrame, ShownFrame);
                }

                LastFrameMs = FrameTime.ElapsedMilliseconds;
                Volatile.Write(ref LastFrameTime, Environment.TickCount64);
            }

            OnFrameReady?.Invoke();
        }

        /// <summary>
        /// Stops drawing and releases the frames
        /// </summary>
        public void Dispose
            (
            )
        {
            if (IsClosing) return;

            IsClosing = true;
            Generator.OnContentReady -= RequestFrame;
            FrameNeeded.Set();
            DrawThread.Join(CLOSE_TIMEOUT_MS);

            lock (DrawLock)
            {
                lock (ShowLock)
                {
                    ShownFrame?.Dispose();
                    ShownFrame = null;
                }

                NextFrame?.Dispose();
                NextFrame = null;
                Generator.Dispose();
            }
        }
    }
}
