using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;

namespace AgGrade.Data
{
    /// <summary>
    /// Draws large numbers of dots and circles with smooth edges. A survey has thousands of them on the
    /// screen at once, which is too slow to draw with a Graphics object
    /// </summary>
    public sealed class PointPainter
    {
        /// <summary>Number of rows drawn by one thread at a time</summary>
        private const int BAND_HEIGHT = 32;

        /// <summary>Weights used for mixing go from 0 to this</summary>
        private const int FULL_WEIGHT = 256;

        private readonly struct Shape
        {
            public readonly float X;
            public readonly float Y;
            public readonly float Radius;
            public readonly uint Pixel;
            public readonly bool IsFilled;

            public Shape
                (
                PointF Center,
                float Radius,
                Color Color,
                bool IsFilled
                )
            {
                X = Center.X;
                Y = Center.Y;
                this.Radius = Radius;
                Pixel = MapColors.ToPixel(Color);
                this.IsFilled = IsFilled;
            }
        }

        private readonly List<Shape> Shapes = new List<Shape>();

        /// <summary>
        /// Adds a solid dot
        /// </summary>
        /// <param name="Center">Center in pixels</param>
        /// <param name="Radius">Radius in pixels</param>
        /// <param name="Color">Color, must be solid</param>
        public void AddDot
            (
            PointF Center,
            float Radius,
            Color Color
            )
        {
            Shapes.Add(new Shape(Center, Radius, Color, true));
        }

        /// <summary>
        /// Adds a circle with a line that is one pixel wide
        /// </summary>
        /// <param name="Center">Center in pixels</param>
        /// <param name="Radius">Radius in pixels</param>
        /// <param name="Color">Color, must be solid</param>
        public void AddCircle
            (
            PointF Center,
            float Radius,
            Color Color
            )
        {
            Shapes.Add(new Shape(Center, Radius, Color, false));
        }

        /// <summary>
        /// Draws everything that has been added, in the order that it was added
        /// </summary>
        /// <param name="Target">Frame to draw on</param>
        /// <param name="Options">Number of threads to use</param>
        public void Draw
            (
            MapFrame Target,
            ParallelOptions Options
            )
        {
            int Bands = (Target.Height + BAND_HEIGHT - 1) / BAND_HEIGHT;

            // each thread draws every shape, but only on its own rows
            Parallel.For(0, Bands, Options, Band =>
            {
                int FirstRow = Band * BAND_HEIGHT;
                int EndRow = Math.Min(FirstRow + BAND_HEIGHT, Target.Height);

                foreach (Shape Current in Shapes)
                {
                    int Top = Math.Max(FirstRow, (int)(Current.Y - Current.Radius - 1));
                    int Bottom = Math.Min(EndRow - 1, (int)(Current.Y + Current.Radius + 1));

                    for (int Row = Top; Row <= Bottom; Row++)
                    {
                        DrawRow(new Span<uint>(Target.Pixels, Row * Target.Width, Target.Width), Row, Current);
                    }
                }
            });
        }

        /// <summary>
        /// Draws one row of a shape
        /// </summary>
        /// <param name="Line">Pixels to draw on</param>
        /// <param name="Row">Row on the screen</param>
        /// <param name="Current">Shape to draw</param>
        static private void DrawRow
            (
            Span<uint> Line,
            int Row,
            Shape Current
            )
        {
            float DeltaY = Row + 0.5F - Current.Y;
            float Outside = Current.Radius + 1;
            float Remaining = Outside * Outside - DeltaY * DeltaY;
            if (Remaining <= 0) return;
            float OuterHalf = MathF.Sqrt(Remaining);

            // the middle of a circle is empty
            float Inside = Current.Radius - 1;
            float InnerHalf = 0;
            if (!Current.IsFilled && (Inside > Math.Abs(DeltaY))) InnerHalf = MathF.Sqrt(Inside * Inside - DeltaY * DeltaY);

            if (InnerHalf > 1)
            {
                DrawSpan(Line, Current.X - OuterHalf, Current.X - InnerHalf, DeltaY, Current);
                DrawSpan(Line, Current.X + InnerHalf, Current.X + OuterHalf, DeltaY, Current);
            }
            else
            {
                DrawSpan(Line, Current.X - OuterHalf, Current.X + OuterHalf, DeltaY, Current);
            }
        }

        /// <summary>
        /// Draws part of a row of a shape
        /// </summary>
        /// <param name="Line">Pixels to draw on</param>
        /// <param name="Left">Left edge of the part</param>
        /// <param name="Right">Right edge of the part</param>
        /// <param name="DeltaY">Vertical distance from the center of the shape</param>
        /// <param name="Current">Shape to draw</param>
        static private void DrawSpan
            (
            Span<uint> Line,
            float Left,
            float Right,
            float DeltaY,
            Shape Current
            )
        {
            int First = Math.Max(0, (int)MathF.Floor(Left));
            int Last = Math.Min(Line.Length - 1, (int)MathF.Floor(Right));

            for (int Column = First; Column <= Last; Column++)
            {
                float DeltaX = Column + 0.5F - Current.X;
                float Distance = MathF.Sqrt(DeltaX * DeltaX + DeltaY * DeltaY);

                // part of the pixel that is covered, 0 -> 1
                float Cover = Current.IsFilled ? Current.Radius - Distance + 0.5F : 1F - Math.Abs(Distance - Current.Radius);
                if (Cover <= 0) continue;

                Line[Column] = (Cover >= 1) ? Current.Pixel : MapRasterizer.Mix(Line[Column], Current.Pixel, (int)(Cover * FULL_WEIGHT));
            }
        }
    }
}
