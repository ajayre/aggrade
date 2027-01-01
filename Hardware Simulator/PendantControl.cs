using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace HardwareSim
{
    public enum JoystickPosition
    {
        Centered,
        Up,
        Down
    }

    /// <summary>
    /// Picture of the operator's pendant that works like the real one: two spring-return
    /// joysticks, four illuminated push buttons and a latching emergency stop.
    /// It only reports what the operator does, the form decides what to send.
    /// </summary>
    public class PendantControl : Control
    {
        private enum Part
        {
            None,
            FrontJoystick,
            FrontButton,
            RearJoystick,
            RearButton,
            SpareButton1,
            SpareButton2,
            EStop
        }

        // everything is laid out in these units, then scaled to fit the control
        private const float DESIGN_WIDTH = 640;
        private const float DESIGN_HEIGHT = 326;

        // edges of the enclosure
        private const float BOX_LEFT = 20;
        private const float BOX_RIGHT = 606;
        private const float LID_BACK = 36;
        private const float LID_FRONT = 192;
        private const float BOX_BOTTOM = 316;
        private const float LID_TAPER = 14;

        // half sizes of the parts, squashed vertically because the lid is seen at an angle
        private const float JOYSTICK_RX = 32;
        private const float JOYSTICK_RY = 27;
        private const float BUTTON_RX = 40;
        private const float BUTTON_RY = 33;
        private const float ESTOP_RADIUS = 53;

        // how far the stick has to be pushed before it counts, and how far it can go
        private const float JOYSTICK_DEADBAND = 6;
        private const float JOYSTICK_TRAVEL = 17;

        // positions measured from a photo of the pendant
        private static readonly PointF FrontJoystickCenter = new PointF(107, 141);
        private static readonly PointF FrontButtonCenter = new PointF(161, 83);
        private static readonly PointF RearJoystickCenter = new PointF(280, 141);
        private static readonly PointF RearButtonCenter = new PointF(345, 83);
        private static readonly PointF SpareButton1Center = new PointF(432, 141);
        private static readonly PointF SpareButton2Center = new PointF(524, 88);
        private static readonly PointF EStopCenter = new PointF(500, 256);

        private readonly ToolTip Tips = new ToolTip();
        private Part Hovered = Part.None;
        private Part Pressed = Part.None;
        private float StickOffset = 0;
        private JoystickPosition StickPosition = JoystickPosition.Centered;
        private bool _FrontButtonLit = false;
        private bool _RearButtonLit = false;

        public event Action<JoystickPosition>? FrontJoystickMoved;
        public event Action<JoystickPosition>? RearJoystickMoved;
        public event Action? FrontButtonPressed;
        public event Action? RearButtonPressed;

        /// <summary>Raised with true when the stop is pushed in, false when it is released</summary>
        public event Action<bool>? EStopChanged;

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool FrontButtonLit
        {
            get { return _FrontButtonLit; }
            set { _FrontButtonLit = value; Invalidate(); }
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool RearButtonLit
        {
            get { return _RearButtonLit; }
            set { _RearButtonLit = value; Invalidate(); }
        }

        [Browsable(false)]
        public bool EStopLatched { get; private set; } = false;

        public PendantControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            // a fast second press must count as a press, not be swallowed as a double click
            SetStyle(ControlStyles.StandardDoubleClick, false);
            TabStop = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Tips.Dispose();
            base.Dispose(disposing);
        }

        // ---- operating the pendant ----

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || Pressed != Part.None) return;

            PointF Pt = ToDesign(e.Location);
            Pressed = HitTest(Pt);

            switch (Pressed)
            {
                case Part.FrontJoystick:
                case Part.RearJoystick:
                    MoveStick(Pt);
                    break;

                case Part.FrontButton:
                    FrontButtonPressed?.Invoke();
                    break;

                case Part.RearButton:
                    RearButtonPressed?.Invoke();
                    break;

                case Part.EStop:
                    EStopLatched = !EStopLatched;
                    UpdateTip(Part.EStop);
                    EStopChanged?.Invoke(EStopLatched);
                    break;
            }

            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            PointF Pt = ToDesign(e.Location);

            if (Pressed == Part.FrontJoystick || Pressed == Part.RearJoystick)
            {
                MoveStick(Pt);
                return;
            }

            Part Over = HitTest(Pt);
            if (Over != Hovered)
            {
                Hovered = Over;
                Cursor = (Over == Part.None) ? Cursors.Default : Cursors.Hand;
                UpdateTip(Over);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left) ReleasePart();
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            // never leave a joystick pushed over if the mouse is taken away from us
            if (!Capture) ReleasePart();
        }

        private void ReleasePart()
        {
            if (Pressed == Part.None) return;

            Part Released = Pressed;
            Pressed = Part.None;
            StickOffset = 0;

            if (StickPosition != JoystickPosition.Centered)
            {
                StickPosition = JoystickPosition.Centered;
                RaiseJoystick(Released, StickPosition);
            }

            Invalidate();
        }

        private void MoveStick(PointF Pt)
        {
            float CenterY = (Pressed == Part.FrontJoystick) ? FrontJoystickCenter.Y : RearJoystickCenter.Y;
            StickOffset = Math.Max(-JOYSTICK_TRAVEL, Math.Min(JOYSTICK_TRAVEL, Pt.Y - CenterY));

            JoystickPosition NewPosition = JoystickPosition.Centered;
            if (StickOffset < -JOYSTICK_DEADBAND) NewPosition = JoystickPosition.Up;
            else if (StickOffset > JOYSTICK_DEADBAND) NewPosition = JoystickPosition.Down;

            if (NewPosition != StickPosition)
            {
                StickPosition = NewPosition;
                RaiseJoystick(Pressed, NewPosition);
            }

            Invalidate();
        }

        private void RaiseJoystick(Part Stick, JoystickPosition Position)
        {
            if (Stick == Part.FrontJoystick) FrontJoystickMoved?.Invoke(Position);
            else if (Stick == Part.RearJoystick) RearJoystickMoved?.Invoke(Position);
        }

        private void UpdateTip(Part Over)
        {
            string Text = Over switch
            {
                Part.FrontJoystick => "Front blade: hold and push up or down",
                Part.RearJoystick => "Rear blade: hold and push up or down",
                Part.FrontButton => "Front scraper: start or stop cutting",
                Part.RearButton => "Rear scraper: start or stop cutting",
                Part.SpareButton1 or Part.SpareButton2 => "Spare: sends nothing",
                Part.EStop => EStopLatched ? "Click to release the emergency stop" : "Click to push the emergency stop",
                _ => ""
            };
            Tips.SetToolTip(this, Text);
        }

        private static Part HitTest(PointF Pt)
        {
            if (InEllipse(Pt, EStopCenter, ESTOP_RADIUS, ESTOP_RADIUS)) return Part.EStop;
            // the stick stands above its base, so allow a little extra
            if (InEllipse(Pt, FrontJoystickCenter, JOYSTICK_RX + 2, JOYSTICK_RY + 6)) return Part.FrontJoystick;
            if (InEllipse(Pt, RearJoystickCenter, JOYSTICK_RX + 2, JOYSTICK_RY + 6)) return Part.RearJoystick;
            if (InEllipse(Pt, FrontButtonCenter, BUTTON_RX, BUTTON_RY)) return Part.FrontButton;
            if (InEllipse(Pt, RearButtonCenter, BUTTON_RX, BUTTON_RY)) return Part.RearButton;
            if (InEllipse(Pt, SpareButton1Center, BUTTON_RX, BUTTON_RY)) return Part.SpareButton1;
            if (InEllipse(Pt, SpareButton2Center, BUTTON_RX, BUTTON_RY)) return Part.SpareButton2;
            return Part.None;
        }

        private static bool InEllipse(PointF Pt, PointF Center, float RX, float RY)
        {
            float X = (Pt.X - Center.X) / RX;
            float Y = (Pt.Y - Center.Y) / RY;
            return X * X + Y * Y <= 1;
        }

        // ---- layout ----

        private float DesignScale
        {
            get { return Math.Max(0.01f, Math.Min(ClientSize.Width / DESIGN_WIDTH, ClientSize.Height / DESIGN_HEIGHT)); }
        }

        private PointF DesignOrigin
        {
            get
            {
                return new PointF((ClientSize.Width - DESIGN_WIDTH * DesignScale) / 2,
                    (ClientSize.Height - DESIGN_HEIGHT * DesignScale) / 2);
            }
        }

        private PointF ToDesign(Point Pt)
        {
            return new PointF((Pt.X - DesignOrigin.X) / DesignScale, (Pt.Y - DesignOrigin.Y) / DesignScale);
        }

        // ---- drawing ----

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            Graphics G = e.Graphics;
            G.SmoothingMode = SmoothingMode.AntiAlias;
            G.PixelOffsetMode = PixelOffsetMode.HighQuality;
            G.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            G.TranslateTransform(DesignOrigin.X, DesignOrigin.Y);
            G.ScaleTransform(DesignScale, DesignScale);

            DrawCaption(G, "Front scraper", 72, 203);
            DrawCaption(G, "Rear scraper", 246, 387);
            DrawCaption(G, "Spare", 393, 566);

            DrawEnclosure(G);

            // back row first so that the front row overlaps it
            DrawButton(G, FrontButtonCenter, Color.FromArgb(18, 84, 214), FrontButtonLit, Pressed == Part.FrontButton);
            DrawButton(G, RearButtonCenter, Color.FromArgb(232, 206, 0), RearButtonLit, Pressed == Part.RearButton);
            DrawButton(G, SpareButton2Center, Color.FromArgb(214, 217, 220), false, Pressed == Part.SpareButton2);
            DrawButton(G, SpareButton1Center, Color.FromArgb(0, 146, 122), false, Pressed == Part.SpareButton1);
            DrawJoystick(G, FrontJoystickCenter, Pressed == Part.FrontJoystick ? StickOffset : 0);
            DrawJoystick(G, RearJoystickCenter, Pressed == Part.RearJoystick ? StickOffset : 0);

            DrawEStop(G);
        }

        private void DrawCaption(Graphics G, string Text, float Left, float Right)
        {
            using Font CaptionFont = new Font("Segoe UI", 13, FontStyle.Regular, GraphicsUnit.Pixel);
            using SolidBrush Ink = new SolidBrush(ForeColor);
            using Pen Line = new Pen(Color.FromArgb(150, ForeColor), 1);
            using StringFormat Centered = new StringFormat() { Alignment = StringAlignment.Center };

            G.DrawString(Text, CaptionFont, Ink, (Left + Right) / 2, 3, Centered);
            G.DrawLines(Line, new PointF[] { new(Left, 29), new(Left, 24), new(Right, 24), new(Right, 29) });
        }

        private static void DrawEnclosure(Graphics G)
        {
            // shadow on the bench
            using (SolidBrush Shadow = new SolidBrush(Color.FromArgb(40, 0, 0, 0)))
            {
                G.FillEllipse(Shadow, BOX_LEFT - 8, BOX_BOTTOM - 9, BOX_RIGHT - BOX_LEFT + 16, 17);
            }

            // cable connector on the right hand end
            using (LinearGradientBrush Metal = new LinearGradientBrush(new RectangleF(600, 214, 30, 76),
                Color.FromArgb(226, 226, 222), Color.FromArgb(120, 120, 118), LinearGradientMode.Vertical))
            using (Pen Edge = new Pen(Color.FromArgb(90, 90, 90), 1))
            using (GraphicsPath Flange = RoundedRect(new RectangleF(602, 216, 11, 72), 2))
            using (GraphicsPath Barrel = RoundedRect(new RectangleF(612, 228, 15, 48), 3))
            {
                G.FillPath(Metal, Barrel);
                G.DrawPath(Edge, Barrel);
                G.FillPath(Metal, Flange);
                G.DrawPath(Edge, Flange);
            }

            // body
            using (GraphicsPath Body = RoundedRect(new RectangleF(BOX_LEFT + 4, LID_FRONT, BOX_RIGHT - BOX_LEFT - 8, BOX_BOTTOM - LID_FRONT), 9))
            using (LinearGradientBrush Fill = new LinearGradientBrush(new RectangleF(0, LID_FRONT - 1, 10, BOX_BOTTOM - LID_FRONT + 2),
                Color.FromArgb(200, 203, 209), Color.FromArgb(172, 175, 182), LinearGradientMode.Vertical))
            using (Pen Edge = new Pen(Color.FromArgb(138, 141, 148), 1))
            {
                G.FillPath(Fill, Body);
                G.DrawPath(Edge, Body);
            }

            // lid, top face then the lip that overhangs the body
            PointF[] Lid =
            {
                new(BOX_LEFT + LID_TAPER, LID_BACK), new(BOX_RIGHT - LID_TAPER, LID_BACK),
                new(BOX_RIGHT, LID_FRONT), new(BOX_LEFT, LID_FRONT)
            };
            using (LinearGradientBrush Fill = new LinearGradientBrush(new RectangleF(0, LID_BACK - 1, 10, LID_FRONT - LID_BACK + 2),
                Color.FromArgb(214, 217, 222), Color.FromArgb(233, 235, 238), LinearGradientMode.Vertical))
            using (Pen Edge = new Pen(Color.FromArgb(233, 235, 238), 8) { LineJoin = LineJoin.Round })
            using (Pen Outline = new Pen(Color.FromArgb(150, 153, 160), 10) { LineJoin = LineJoin.Round })
            {
                G.DrawPolygon(Outline, Lid);
                G.DrawPolygon(Edge, Lid);
                G.FillPolygon(Fill, Lid);
            }
            using (GraphicsPath Lip = RoundedRect(new RectangleF(BOX_LEFT - 4, LID_FRONT - 2, BOX_RIGHT - BOX_LEFT + 8, 15), 5))
            using (SolidBrush Fill = new SolidBrush(Color.FromArgb(208, 211, 216)))
            using (Pen Seam = new Pen(Color.FromArgb(140, 143, 150), 1.5f))
            {
                G.FillPath(Fill, Lip);
                G.DrawLine(Seam, BOX_LEFT, LID_FRONT + 13, BOX_RIGHT, LID_FRONT + 13);
            }

            DrawScrew(G, 50, 54, 20);
            DrawScrew(G, 576, 54, 65);
            DrawScrew(G, 40, 174, 40);
            DrawScrew(G, 586, 174, 5);
        }

        private static void DrawScrew(Graphics G, float X, float Y, float Angle)
        {
            GraphicsState Saved = G.Save();
            G.TranslateTransform(X, Y);
            G.ScaleTransform(1, 0.84f);
            using SolidBrush Head = new SolidBrush(Color.FromArgb(243, 244, 246));
            using Pen Edge = new Pen(Color.FromArgb(150, 153, 160), 1.2f);
            using Pen Slot = new Pen(Color.FromArgb(98, 100, 106), 2.6f);
            G.FillEllipse(Head, -10, -10, 20, 20);
            G.DrawEllipse(Edge, -10, -10, 20, 20);
            G.RotateTransform(Angle);
            G.DrawLine(Slot, -6, 0, 6, 0);
            G.DrawLine(Slot, 0, -6, 0, 6);
            G.Restore(Saved);
        }

        private static void DrawButton(Graphics G, PointF Center, Color Base, bool Lit, bool Down)
        {
            float X = Center.X;
            float Y = Center.Y;

            if (Lit)
            {
                FillGlow(G, X, Y, BUTTON_RX + 17, BUTTON_RY + 15, Color.FromArgb(210, Blend(Base, Color.White, 0.25f)));
            }
            else
            {
                using SolidBrush Shadow = new SolidBrush(Color.FromArgb(45, 0, 0, 0));
                FillEllipse(G, Shadow, X + 1, Y + 4, BUTTON_RX, BUTTON_RY);
            }

            // clear plastic bezel
            Color Rim = Lit ? Base : Blend(Base, Color.Black, 0.28f);
            FillRadial(G, X, Y, BUTTON_RX, BUTTON_RY, Blend(Rim, Color.White, 0.25f), Rim);
            using (Pen Edge = new Pen(Blend(Base, Color.Black, 0.5f), 1))
            {
                G.DrawEllipse(Edge, X - BUTTON_RX, Y - BUTTON_RY, BUTTON_RX * 2, BUTTON_RY * 2);
            }
            using (Pen Shine = new Pen(Color.FromArgb(120, Color.White), 2))
            {
                G.DrawArc(Shine, X - BUTTON_RX + 5, Y - BUTTON_RY + 4, (BUTTON_RX - 5) * 2, (BUTTON_RY - 4) * 2, 200, 75);
            }

            // plunger, drops into the bezel when pressed
            float Rise = Down ? 2 : 9;
            const float CapRX = 26;
            const float CapRY = 21;
            using (SolidBrush Side = new SolidBrush(Blend(Base, Color.Black, Lit ? 0.18f : 0.42f)))
            {
                FillEllipse(G, Side, X, Y, CapRX, CapRY);
                G.FillRectangle(Side, X - CapRX, Y - Rise, CapRX * 2, Rise);
            }
            Color Top = Lit ? Blend(Base, Color.White, 0.35f) : Base;
            FillRadial(G, X, Y - Rise, CapRX, CapRY, Blend(Top, Color.White, Lit ? 0.85f : 0.3f), Top);
            using (Pen Edge = new Pen(Color.FromArgb(130, Color.White), 1.5f))
            {
                G.DrawEllipse(Edge, X - CapRX + 1, Y - Rise - CapRY + 1, (CapRX - 1) * 2, (CapRY - 1) * 2);
            }
        }

        private static void DrawJoystick(Graphics G, PointF Center, float Offset)
        {
            float X = Center.X;
            float Y = Center.Y;

            // hole in the lid
            using (SolidBrush Hole = new SolidBrush(Color.FromArgb(14, 14, 15)))
            using (Pen Edge = new Pen(Color.FromArgb(165, 168, 174), 1.5f))
            {
                FillEllipse(G, Hole, X, Y, JOYSTICK_RX, JOYSTICK_RY);
                G.DrawEllipse(Edge, X - JOYSTICK_RX, Y - JOYSTICK_RY, JOYSTICK_RX * 2, JOYSTICK_RY * 2);
            }

            // dome rolls a little, the cap on top of it moves the most
            FillRadial(G, X, Y - 4 + Offset * 0.25f, 27, 21, Color.FromArgb(82, 82, 85), Color.FromArgb(28, 28, 30));

            float CapY = Y - 17 + Offset;
            using (Pen Stem = new Pen(Color.FromArgb(22, 22, 24), 17))
            {
                G.DrawLine(Stem, X, Y - 6 + Offset * 0.4f, X, CapY + 3);
            }
            using (SolidBrush Side = new SolidBrush(Color.FromArgb(20, 20, 22)))
            {
                FillEllipse(G, Side, X, CapY + 4, 20, 14);
            }
            FillRadial(G, X, CapY, 20, 14, Color.FromArgb(62, 62, 65), Color.FromArgb(44, 44, 47));
            using (Pen Rim = new Pen(Color.FromArgb(104, 104, 108), 1.2f))
            {
                G.DrawEllipse(Rim, X - 14, CapY - 9.5f, 28, 19);
            }
        }

        private void DrawEStop(Graphics G)
        {
            float X = EStopCenter.X;
            float Y = EStopCenter.Y;

            // yellow legend plate
            using (SolidBrush Shadow = new SolidBrush(Color.FromArgb(50, 0, 0, 0)))
            using (SolidBrush Plate = new SolidBrush(Color.FromArgb(240, 222, 22)))
            using (Pen Edge = new Pen(Color.FromArgb(176, 160, 0), 1))
            {
                FillEllipse(G, Shadow, X + 1, Y + 2, ESTOP_RADIUS, ESTOP_RADIUS);
                FillEllipse(G, Plate, X, Y, ESTOP_RADIUS, ESTOP_RADIUS);
                G.DrawEllipse(Edge, X - ESTOP_RADIUS, Y - ESTOP_RADIUS, ESTOP_RADIUS * 2, ESTOP_RADIUS * 2);
            }
            DrawArcText(G, "EMERGENCY", X, Y, 44.5f, 19, true);
            DrawArcText(G, "STOP", X, Y, 44.5f, 19, false);

            // red mushroom head, smaller and flatter to the plate when latched in
            float R = EStopLatched ? 31 : 35;
            using (SolidBrush Shadow = new SolidBrush(Color.FromArgb(EStopLatched ? 60 : 85, 0, 0, 0)))
            {
                FillEllipse(G, Shadow, X + 1, Y + (EStopLatched ? 1 : 4), R, R);
            }
            Color Red = EStopLatched ? Color.FromArgb(160, 20, 24) : Color.FromArgb(206, 34, 38);
            FillRadial(G, X, Y, R, R, Blend(Red, Color.White, 0.2f), Red);
            using (Pen Edge = new Pen(Color.FromArgb(120, 12, 16), 1.5f))
            {
                G.DrawEllipse(Edge, X - R, Y - R, R * 2, R * 2);
            }

            // twist to release arrows
            using (Pen Arrow = new Pen(Color.FromArgb(120, 12, 16), 2.4f))
            using (AdjustableArrowCap Tip = new AdjustableArrowCap(2.6f, 2.6f))
            {
                Arrow.CustomEndCap = Tip;
                float A = R - 11;
                for (int i = 0; i < 3; i++) G.DrawArc(Arrow, X - A, Y - A, A * 2, A * 2, i * 120 - 80, 78);
            }
        }

        /// <summary>
        /// Writes text around a circle, along the top reading clockwise or along the bottom reading left to right
        /// </summary>
        private static void DrawArcText(Graphics G, string Text, float X, float Y, float Radius, float StepDeg, bool AlongTop)
        {
            using Font LegendFont = new Font("Arial", 12, FontStyle.Bold, GraphicsUnit.Pixel);
            using StringFormat Centered = new StringFormat() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

            for (int i = 0; i < Text.Length; i++)
            {
                float Angle = (i - (Text.Length - 1) / 2f) * StepDeg;
                GraphicsState Saved = G.Save();
                G.TranslateTransform(X, Y);
                G.RotateTransform(AlongTop ? Angle : -Angle);
                G.TranslateTransform(0, AlongTop ? -Radius : Radius);
                G.DrawString(Text[i].ToString(), LegendFont, Brushes.Black, 0, 0, Centered);
                G.Restore(Saved);
            }
        }

        private static void FillEllipse(Graphics G, Brush Fill, float X, float Y, float RX, float RY)
        {
            G.FillEllipse(Fill, X - RX, Y - RY, RX * 2, RY * 2);
        }

        /// <summary>Ellipse lit from the upper left</summary>
        private static void FillRadial(Graphics G, float X, float Y, float RX, float RY, Color Middle, Color Outer)
        {
            using GraphicsPath Shape = new GraphicsPath();
            Shape.AddEllipse(X - RX, Y - RY, RX * 2, RY * 2);
            using PathGradientBrush Fill = new PathGradientBrush(Shape)
            {
                CenterPoint = new PointF(X - RX * 0.2f, Y - RY * 0.25f),
                CenterColor = Middle,
                SurroundColors = new Color[] { Outer }
            };
            // solid underneath, the gradient alone leaves a rough edge
            using SolidBrush Under = new SolidBrush(Outer);
            G.FillPath(Under, Shape);
            G.FillPath(Fill, Shape);
        }

        private static void FillGlow(Graphics G, float X, float Y, float RX, float RY, Color Middle)
        {
            using GraphicsPath Shape = new GraphicsPath();
            Shape.AddEllipse(X - RX, Y - RY, RX * 2, RY * 2);
            using PathGradientBrush Fill = new PathGradientBrush(Shape)
            {
                CenterColor = Middle,
                SurroundColors = new Color[] { Color.FromArgb(0, Middle) },
                FocusScales = new PointF(0.6f, 0.6f)
            };
            G.FillPath(Fill, Shape);
        }

        private static GraphicsPath RoundedRect(RectangleF Rect, float Radius)
        {
            float D = Radius * 2;
            GraphicsPath Path = new GraphicsPath();
            Path.AddArc(Rect.Left, Rect.Top, D, D, 180, 90);
            Path.AddArc(Rect.Right - D, Rect.Top, D, D, 270, 90);
            Path.AddArc(Rect.Right - D, Rect.Bottom - D, D, D, 0, 90);
            Path.AddArc(Rect.Left, Rect.Bottom - D, D, D, 90, 90);
            Path.CloseFigure();
            return Path;
        }

        private static Color Blend(Color From, Color To, float Amount)
        {
            return Color.FromArgb(
                (int)(From.R + (To.R - From.R) * Amount),
                (int)(From.G + (To.G - From.G) * Amount),
                (int)(From.B + (To.B - From.B) * Amount));
        }
    }
}
