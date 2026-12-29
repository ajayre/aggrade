using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace AgGrade.Controls
{
    /// <summary>
    /// Draws the icons used on docks. Icons are outlines instead of images so they are sharp at any size
    /// and can use the colors of the current theme. They use the same style as the icons in AgGrade Designer:
    /// thin lines in the text color with one part highlighted in green
    /// </summary>
    static public class UiIcons
    {
        /// <summary>Width and height of the grid that icons are drawn on</summary>
        private const float GRID_SIZE = 48F;

        /// <summary>Color name for the main color of the icon</summary>
        private const string TEXT_COLOR = "text";

        /// <summary>Color name for the highlighted part of the icon</summary>
        private const string ACCENT_COLOR = "accent";

        /// <summary>Color name for not drawing</summary>
        private const string NO_COLOR = "none";

        /// <summary>
        /// One outline in an icon
        /// </summary>
        private class Shape
        {
            /// <summary>Color of the line</summary>
            public readonly string Stroke;

            /// <summary>Color of the inside</summary>
            public readonly string Fill;

            /// <summary>Width of the line in grid units</summary>
            public readonly float StrokeWidth;

            /// <summary>Lengths of dashes and gaps in multiples of the line width. Empty for a solid line</summary>
            public readonly float[] Dashes;

            /// <summary>Outline to draw</summary>
            public readonly GraphicsPath Outline;

            /// <summary>
            /// Creates a shape
            /// </summary>
            /// <param name="Stroke">Color of the line</param>
            /// <param name="Fill">Color of the inside</param>
            /// <param name="StrokeWidth">Width of the line in grid units</param>
            /// <param name="PathData">Outline using the M, L, C and Z commands of SVG with absolute positions</param>
            /// <param name="Dashes">Optional lengths of dashes and gaps</param>
            public Shape
                (
                string Stroke,
                string Fill,
                float StrokeWidth,
                string PathData,
                params float[] Dashes
                )
            {
                this.Stroke = Stroke;
                this.Fill = Fill;
                this.StrokeWidth = StrokeWidth;
                this.Dashes = Dashes;
                Outline = ParsePath(PathData);
            }
        }

        /// <summary>
        /// Draws an icon
        /// </summary>
        /// <param name="Canvas">Surface to draw on</param>
        /// <param name="Icon">Icon to draw</param>
        /// <param name="Bounds">Position and size</param>
        /// <param name="TextColor">Main color</param>
        /// <param name="AccentColor">Color of highlighted part</param>
        static public void Draw
            (
            Graphics Canvas,
            UiIcon Icon,
            RectangleF Bounds,
            Color TextColor,
            Color AccentColor
            )
        {
            GraphicsState Before = Canvas.Save();
            Canvas.TranslateTransform(Bounds.X, Bounds.Y);
            Canvas.ScaleTransform(Bounds.Width / GRID_SIZE, Bounds.Height / GRID_SIZE);

            foreach (Shape Part in Shapes[Icon])
            {
                Color? FillColor = ResolveColor(Part.Fill, TextColor, AccentColor);
                if (FillColor.HasValue)
                {
                    using (SolidBrush FillBrush = new SolidBrush(FillColor.Value))
                    {
                        Canvas.FillPath(FillBrush, Part.Outline);
                    }
                }

                Color? StrokeColor = ResolveColor(Part.Stroke, TextColor, AccentColor);
                if (StrokeColor.HasValue)
                {
                    using (Pen StrokePen = new Pen(StrokeColor.Value, Part.StrokeWidth))
                    {
                        StrokePen.LineJoin = LineJoin.Round;
                        if (Part.Dashes.Length > 0)
                        {
                            StrokePen.DashPattern = Part.Dashes;
                        }
                        else
                        {
                            StrokePen.StartCap = LineCap.Round;
                            StrokePen.EndCap = LineCap.Round;
                        }
                        Canvas.DrawPath(StrokePen, Part.Outline);
                    }
                }
            }

            Canvas.Restore(Before);
        }

        /// <summary>
        /// Converts the color of a shape to an actual color
        /// </summary>
        /// <param name="Name">Color name or a hexadecimal color for parts that look the same in all themes</param>
        /// <param name="TextColor">Main color</param>
        /// <param name="AccentColor">Color of highlighted part</param>
        /// <returns>Color to use or null for not drawing</returns>
        static private Color? ResolveColor
            (
            string Name,
            Color TextColor,
            Color AccentColor
            )
        {
            switch (Name)
            {
                case NO_COLOR: return null;
                case TEXT_COLOR: return TextColor;
                case ACCENT_COLOR: return AccentColor;
                default: return Color.FromArgb(TextColor.A, ColorTranslator.FromHtml(Name));
            }
        }

        /// <summary>
        /// Converts path data to an outline
        /// </summary>
        /// <param name="PathData">Outline using the M, L, C and Z commands of SVG with absolute positions</param>
        /// <returns>Outline</returns>
        static private GraphicsPath ParsePath
            (
            string PathData
            )
        {
            GraphicsPath Outline = new GraphicsPath();
            string[] Tokens = PathData.Split(' ');
            PointF Current = PointF.Empty;
            int Position = 0;

            while (Position < Tokens.Length)
            {
                string Command = Tokens[Position++];
                switch (Command)
                {
                    case "M":
                        Outline.StartFigure();
                        Current = ReadPoint(Tokens, ref Position);
                        break;

                    case "L":
                        PointF LineEnd = ReadPoint(Tokens, ref Position);
                        Outline.AddLine(Current, LineEnd);
                        Current = LineEnd;
                        break;

                    case "C":
                        PointF Control1 = ReadPoint(Tokens, ref Position);
                        PointF Control2 = ReadPoint(Tokens, ref Position);
                        PointF CurveEnd = ReadPoint(Tokens, ref Position);
                        Outline.AddBezier(Current, Control1, Control2, CurveEnd);
                        Current = CurveEnd;
                        break;

                    case "Z":
                        Outline.CloseFigure();
                        break;

                    default:
                        throw new ArgumentException("Unknown path command " + Command);
                }
            }

            return Outline;
        }

        /// <summary>
        /// Reads the next position from path data
        /// </summary>
        /// <param name="Tokens">Path data split into tokens</param>
        /// <param name="Position">Index of next token. Moved past the position</param>
        /// <returns>Position that was read</returns>
        static private PointF ReadPoint
            (
            string[] Tokens,
            ref int Position
            )
        {
            float X = float.Parse(Tokens[Position++], CultureInfo.InvariantCulture);
            float Y = float.Parse(Tokens[Position++], CultureInfo.InvariantCulture);
            return new PointF(X, Y);
        }

        /// <summary>The shapes in each icon, from back to front</summary>
        static private readonly Dictionary<UiIcon, Shape[]> Shapes = new Dictionary<UiIcon, Shape[]>
        {
            {
                UiIcon.Map, new Shape[]
                {
                    new Shape("text", "none", 2.4F, "M 6 12 L 18 7 L 30 12 L 42 7 L 42 36 L 30 41 L 18 36 L 6 41 Z M 18 7 L 18 36 M 30 12 L 30 41"),
                    new Shape("accent", "none", 2.4F, "M 10 31 C 15 24 18 32 23 26 C 28 20 29 17 38 18"),
                }
            },
            {
                UiIcon.Survey, new Shape[]
                {
                    new Shape("accent", "none", 2.4F, "M 24 6 L 30 16 L 18 16 Z"),
                    new Shape("text", "none", 2.4F, "M 5 34 C 11 34 13 22 24 22 C 35 22 37 34 43 34 M 11 40 C 16 40 17 30 24 30 C 31 30 32 40 37 40 M 19 41 C 21 41 21 37 24 37 C 27 37 27 41 29 41"),
                }
            },
            {
                UiIcon.Field, new Shape[]
                {
                    new Shape("accent", "none", 2.4F, "M 12 22 L 12 18 M 12 6 L 17 17 L 7 17 Z M 24 22 L 24 18 M 24 6 L 29 17 L 19 17 Z M 36 22 L 36 18 M 36 6 L 41 17 L 31 17 Z"),
                    new Shape("text", "none", 2.4F, "M 5 25 L 43 25 M 7 42 C 7 34 10 29 16 25 M 18 42 C 18 34 19 29 23 25 M 30 42 C 30 34 30 29 31 25 M 42 42 C 42 34 41 29 38 25"),
                }
            },
            {
                UiIcon.Status, new Shape[]
                {
                    new Shape("text", "none", 2.4F, "M 9 8 L 39 8 C 39.53 8 40.04 8.14 40.5 8.4 C 40.96 8.67 41.33 9.04 41.6 9.5 C 41.86 9.96 42 10.47 42 11 L 42 32 C 42 32.53 41.86 33.04 41.6 33.5 C 41.33 33.96 40.96 34.33 40.5 34.6 C 40.04 34.86 39.53 35 39 35 L 9 35 C 8.47 35 7.96 34.86 7.5 34.6 C 7.04 34.33 6.67 33.96 6.4 33.5 C 6.14 33.04 6 32.53 6 32 L 6 11 C 6 10.47 6.14 9.96 6.4 9.5 C 6.67 9.04 7.04 8.67 7.5 8.4 C 7.96 8.14 8.47 8 9 8 Z M 24 35 L 24 41 M 16 41 L 32 41"),
                    new Shape("accent", "none", 2.4F, "M 11 22 L 18 22 L 21 15 L 26 28 L 29 22 L 37 22"),
                }
            },
            {
                UiIcon.Calibrate, new Shape[]
                {
                    new Shape("text", "none", 2.4F, "M 24 4 L 24 7 M 24 7 C 24.7 7 25.39 7.18 26 7.54 C 26.61 7.89 27.11 8.39 27.46 9 C 27.82 9.61 28 10.3 28 11 C 28 11.7 27.82 12.39 27.46 13 C 27.11 13.61 26.61 14.11 26 14.46 C 25.39 14.82 24.7 15 24 15 C 23.3 15 22.61 14.82 22 14.46 C 21.39 14.11 20.89 13.61 20.54 13 C 20.18 12.39 20 11.7 20 11 C 20 10.3 20.18 9.61 20.54 9 C 20.89 8.39 21.39 7.89 22 7.54 C 22.61 7.18 23.3 7 24 7 Z M 22 15 L 12 40 M 26 15 L 36 40 M 17 27 L 31 27"),
                    new Shape("accent", "none", 2.4F, "M 6 34 C 13 43 35 43 42 34"),
                }
            },
            {
                UiIcon.Settings, new Shape[]
                {
                    new Shape("text", "none", 2.11F, "M 20.24 7.08 L 26.4 7.08 L 27.46 11.66 L 30.62 12.98 L 34.67 10.51 L 38.98 14.82 L 36.52 18.87 L 37.84 22.04 L 42.33 23.1 L 42.33 29.26 L 37.84 30.31 L 36.52 33.48 L 38.98 37.53 L 34.67 41.84 L 30.62 39.38 L 27.46 40.7 L 26.4 42.28 L 20.24 42.28 L 19.18 37.62 L 16.02 36.3 L 11.97 38.76 L 7.66 34.45 L 10.12 30.4 L 8.8 27.23 L 4.31 29.26 L 4.31 23.1 L 8.8 22.04 L 10.12 18.87 L 7.66 14.82 L 11.97 10.51 L 16.02 12.98 L 19.18 11.66 Z"),
                    new Shape("accent", "none", 2.4F, "M 17 25 C 17 23.86 17.3 22.74 17.87 21.75 C 18.44 20.76 19.26 19.94 20.25 19.37 C 21.24 18.8 22.36 18.5 23.5 18.5 C 24.64 18.5 25.76 18.8 26.75 19.37 C 27.74 19.94 28.56 20.76 29.13 21.75 C 29.7 22.74 30 23.86 30 25 C 30 26.14 29.7 27.26 29.13 28.25 C 28.56 29.24 27.74 30.06 26.75 30.63 C 25.76 31.2 24.64 31.5 23.5 31.5 C 22.36 31.5 21.24 31.2 20.25 30.63 C 19.26 30.06 18.44 29.24 17.87 28.25 C 17.3 27.26 17 26.14 17 25 Z"),
                }
            },
            {
                UiIcon.Equipment, new Shape[]
                {
                    new Shape("text", "none", 2.4F, "M 6 32 C 6 30.42 6.42 28.87 7.21 27.5 C 8 26.13 9.13 25 10.5 24.21 C 11.87 23.42 13.42 23 15 23 C 16.58 23 18.13 23.42 19.5 24.21 C 20.87 25 22 26.13 22.79 27.5 C 23.58 28.87 24 30.42 24 32 C 24 33.58 23.58 35.13 22.79 36.5 C 22 37.87 20.87 39 19.5 39.79 C 18.13 40.58 16.58 41 15 41 C 13.42 41 11.87 40.58 10.5 39.79 C 9.13 39 8 37.87 7.21 36.5 C 6.42 35.13 6 33.58 6 32 Z"),
                    new Shape("text", "none", 2.4F, "M 33 36 C 33 35.12 33.23 34.26 33.67 33.5 C 34.11 32.74 34.74 32.11 35.5 31.67 C 36.26 31.23 37.12 31 38 31 C 38.88 31 39.74 31.23 40.5 31.67 C 41.26 32.11 41.89 32.74 42.33 33.5 C 42.77 34.26 43 35.12 43 36 C 43 36.88 42.77 37.74 42.33 38.5 C 41.89 39.26 41.26 39.89 40.5 40.33 C 39.74 40.77 38.88 41 38 41 C 37.12 41 36.26 40.77 35.5 40.33 C 34.74 39.89 34.11 39.26 33.67 38.5 C 33.23 37.74 33 36.88 33 36 Z"),
                    new Shape("text", "none", 2.4F, "M 9 23 L 9 8 L 24 8 L 27 21 L 42 21 L 42 31 M 24 35 L 33 35 M 35 21 L 35 12 M 13 13 L 20 13"),
                    new Shape("accent", "none", 2.4F, "M 11.5 32 C 11.5 31.39 11.66 30.78 11.97 30.25 C 12.28 29.72 12.72 29.28 13.25 28.97 C 13.78 28.66 14.39 28.5 15 28.5 C 15.61 28.5 16.22 28.66 16.75 28.97 C 17.28 29.28 17.72 29.72 18.03 30.25 C 18.34 30.78 18.5 31.39 18.5 32 C 18.5 32.61 18.34 33.22 18.03 33.75 C 17.72 34.28 17.28 34.72 16.75 35.03 C 16.22 35.34 15.61 35.5 15 35.5 C 14.39 35.5 13.78 35.34 13.25 35.03 C 12.72 34.72 12.28 34.28 11.97 33.75 C 11.66 33.22 11.5 32.61 11.5 32 Z"),
                }
            },
            {
                UiIcon.ZoomFit, new Shape[]
                {
                    new Shape("text", "none", 2.6F, "M 7 21 C 7 18.54 7.65 16.13 8.88 14 C 10.1 11.87 11.87 10.1 14 8.88 C 16.13 7.65 18.54 7 21 7 C 23.46 7 25.87 7.65 28 8.88 C 30.13 10.1 31.9 11.87 33.12 14 C 34.35 16.13 35 18.54 35 21 C 35 23.46 34.35 25.87 33.12 28 C 31.9 30.13 30.13 31.9 28 33.12 C 25.87 34.35 23.46 35 21 35 C 18.54 35 16.13 34.35 14 33.12 C 11.87 31.9 10.1 30.13 8.88 28 C 7.65 25.87 7 23.46 7 21 Z"),
                    new Shape("text", "none", 2.6F, "M 31.5 31.5 L 42 42"),
                    new Shape("accent", "none", 2.6F, "M 15 19 L 15 15 L 19 15 M 23 15 L 27 15 L 27 19 M 27 23 L 27 27 L 23 27 M 19 27 L 15 27 L 15 23"),
                }
            },
            {
                UiIcon.ZoomIn, new Shape[]
                {
                    new Shape("text", "none", 2.6F, "M 7 21 C 7 18.54 7.65 16.13 8.88 14 C 10.1 11.87 11.87 10.1 14 8.88 C 16.13 7.65 18.54 7 21 7 C 23.46 7 25.87 7.65 28 8.88 C 30.13 10.1 31.9 11.87 33.12 14 C 34.35 16.13 35 18.54 35 21 C 35 23.46 34.35 25.87 33.12 28 C 31.9 30.13 30.13 31.9 28 33.12 C 25.87 34.35 23.46 35 21 35 C 18.54 35 16.13 34.35 14 33.12 C 11.87 31.9 10.1 30.13 8.88 28 C 7.65 25.87 7 23.46 7 21 Z"),
                    new Shape("text", "none", 2.6F, "M 31.5 31.5 L 42 42"),
                    new Shape("accent", "none", 3F, "M 21 15 L 21 27 M 15 21 L 27 21"),
                }
            },
            {
                UiIcon.ZoomOut, new Shape[]
                {
                    new Shape("text", "none", 2.6F, "M 7 21 C 7 18.54 7.65 16.13 8.88 14 C 10.1 11.87 11.87 10.1 14 8.88 C 16.13 7.65 18.54 7 21 7 C 23.46 7 25.87 7.65 28 8.88 C 30.13 10.1 31.9 11.87 33.12 14 C 34.35 16.13 35 18.54 35 21 C 35 23.46 34.35 25.87 33.12 28 C 31.9 30.13 30.13 31.9 28 33.12 C 25.87 34.35 23.46 35 21 35 C 18.54 35 16.13 34.35 14 33.12 C 11.87 31.9 10.1 30.13 8.88 28 C 7.65 25.87 7 23.46 7 21 Z"),
                    new Shape("text", "none", 2.6F, "M 31.5 31.5 L 42 42"),
                    new Shape("accent", "none", 3F, "M 15 21 L 27 21"),
                }
            },
            {
                UiIcon.TractorStyle, new Shape[]
                {
                    new Shape("text", "none", 2.4F, "M 17 8 L 28 39 L 17 32 L 6 39 Z"),
                    new Shape("none", "accent", 0F, "M 31.5 24 C 31.5 23.03 31.75 22.09 32.24 21.25 C 32.72 20.41 33.41 19.72 34.25 19.24 C 35.09 18.75 36.03 18.5 37 18.5 C 37.97 18.5 38.91 18.75 39.75 19.24 C 40.59 19.72 41.28 20.41 41.76 21.25 C 42.25 22.09 42.5 23.03 42.5 24 C 42.5 24.97 42.25 25.91 41.76 26.75 C 41.28 27.59 40.59 28.28 39.75 28.76 C 38.91 29.25 37.97 29.5 37 29.5 C 36.03 29.5 35.09 29.25 34.25 28.76 C 33.41 28.28 32.72 27.59 32.24 26.75 C 31.75 25.91 31.5 24.97 31.5 24 Z"),
                }
            },
            {
                UiIcon.Haul, new Shape[]
                {
                    new Shape("text", "none", 2.4F, "M 6 38 C 6 37.3 6.18 36.61 6.54 36 C 6.89 35.39 7.39 34.89 8 34.54 C 8.61 34.18 9.3 34 10 34 C 10.7 34 11.39 34.18 12 34.54 C 12.61 34.89 13.11 35.39 13.46 36 C 13.82 36.61 14 37.3 14 38 C 14 38.7 13.82 39.39 13.46 40 C 13.11 40.61 12.61 41.11 12 41.46 C 11.39 41.82 10.7 42 10 42 C 9.3 42 8.61 41.82 8 41.46 C 7.39 41.11 6.89 40.61 6.54 40 C 6.18 39.39 6 38.7 6 38 Z"),
                    new Shape("text", "none", 2.4F, "M 14 38 C 32 38 36 29 36 12"),
                    new Shape("accent", "none", 2.4F, "M 28 18 L 36 7 L 44 18"),
                }
            },
            {
                UiIcon.Benchmark, new Shape[]
                {
                    new Shape("text", "none", 2.4F, "M 24 8 L 39 33 L 9 33 Z"),
                    new Shape("none", "accent", 0F, "M 21.5 25 C 21.5 24.56 21.62 24.13 21.83 23.75 C 22.05 23.37 22.37 23.05 22.75 22.83 C 23.13 22.62 23.56 22.5 24 22.5 C 24.44 22.5 24.87 22.62 25.25 22.83 C 25.63 23.05 25.95 23.37 26.17 23.75 C 26.38 24.13 26.5 24.56 26.5 25 C 26.5 25.44 26.38 25.87 26.17 26.25 C 25.95 26.63 25.63 26.95 25.25 27.17 C 24.87 27.38 24.44 27.5 24 27.5 C 23.56 27.5 23.13 27.38 22.75 27.17 C 22.37 26.95 22.05 26.63 21.83 26.25 C 21.62 25.87 21.5 25.44 21.5 25 Z"),
                    new Shape("accent", "none", 2.4F, "M 9 41 L 39 41"),
                }
            },
            {
                UiIcon.Clear, new Shape[]
                {
                    new Shape("text", "none", 2.4F, "M 17 37 L 7 27 L 27 7 L 41 21 L 25 37 Z M 18 16 L 32 30"),
                    new Shape("accent", "none", 2.4F, "M 13 42 L 41 42"),
                }
            },
            {
                UiIcon.Satellite, new Shape[]
                {
                    new Shape("text", "none", 2.4F, "M 23.41 13.51 L 30.49 20.59 L 20.59 30.49 L 13.51 23.41 Z M 18.46 18.46 L 15.64 15.64 M 25.54 25.54 L 28.36 28.36 M 11.39 4.32 L 19.17 12.1 L 12.1 19.17 L 4.32 11.39 Z M 31.9 24.83 L 39.68 32.61 L 32.61 39.68 L 24.83 31.9 Z"),
                    new Shape("accent", "none", 2.4F, "M 29 41 C 31.11 41 33.18 40.45 35 39.39 C 36.82 38.34 38.34 36.82 39.39 35 C 40.45 33.18 41 31.11 41 29 M 29 35 C 30.05 35 31.09 34.72 32 34.2 C 32.91 33.67 33.67 32.91 34.2 32 C 34.72 31.09 35 30.05 35 29"),
                }
            },
            {
                UiIcon.CutFill, new Shape[]
                {
                    new Shape("none", "#C80000", 0F, "M 6 6 L 42 6 L 42 42 L 6 42 Z"),
                    new Shape("none", "#FF8000", 0F, "M 42 6 L 42 42 L 6 42 L 6 30 C 20 27 26 18 30 6 Z"),
                    new Shape("none", "#FFFF00", 0F, "M 42 10 L 42 42 L 6 42 L 6 35 C 24 32 32 22 36 6 L 42 6 Z"),
                    new Shape("none", "#0066FF", 0F, "M 42 18 L 42 42 L 11 42 C 28 36 36 28 42 18 Z"),
                    new Shape("none", "#9A31FF", 0F, "M 42 31 L 42 42 L 29 42 C 35 39 39 36 42 31 Z"),
                    new Shape("text", "none", 2.4F, "M 9 6 L 39 6 C 39.53 6 40.04 6.14 40.5 6.4 C 40.96 6.67 41.33 7.04 41.6 7.5 C 41.86 7.96 42 8.47 42 9 L 42 39 C 42 39.53 41.86 40.04 41.6 40.5 C 41.33 40.96 40.96 41.33 40.5 41.6 C 40.04 41.86 39.53 42 39 42 L 9 42 C 8.47 42 7.96 41.86 7.5 41.6 C 7.04 41.33 6.67 40.96 6.4 40.5 C 6.14 40.04 6 39.53 6 39 L 6 9 C 6 8.47 6.14 7.96 6.4 7.5 C 6.67 7.04 7.04 6.67 7.5 6.4 C 7.96 6.14 8.47 6 9 6 Z"),
                }
            },
            {
                UiIcon.Elevation, new Shape[]
                {
                    new Shape("none", "#FF2A00", 0F, "M 6 6 L 42 6 L 42 16 C 30 13 18 20 6 16 Z"),
                    new Shape("none", "#FF8000", 0F, "M 6 16 C 18 20 30 13 42 16 L 42 25 C 30 22 18 29 6 25 Z"),
                    new Shape("none", "#FFE600", 0F, "M 6 25 C 18 29 30 22 42 25 L 42 33 C 30 30 18 37 6 33 Z"),
                    new Shape("none", "#00CD00", 0F, "M 6 33 C 18 37 30 30 42 33 L 42 42 L 6 42 Z"),
                    new Shape("text", "none", 2.4F, "M 9 6 L 39 6 C 39.53 6 40.04 6.14 40.5 6.4 C 40.96 6.67 41.33 7.04 41.6 7.5 C 41.86 7.96 42 8.47 42 9 L 42 39 C 42 39.53 41.86 40.04 41.6 40.5 C 41.33 40.96 40.96 41.33 40.5 41.6 C 40.04 41.86 39.53 42 39 42 L 9 42 C 8.47 42 7.96 41.86 7.5 41.6 C 7.04 41.33 6.67 40.96 6.4 40.5 C 6.14 40.04 6 39.53 6 39 L 6 9 C 6 8.47 6.14 7.96 6.4 7.5 C 6.67 7.04 7.04 6.67 7.5 6.4 C 7.96 6.14 8.47 6 9 6 Z"),
                }
            },
            {
                UiIcon.Completion, new Shape[]
                {
                    new Shape("none", "#C31F17", 0F, "M 6 6 L 42 6 L 42 42 L 6 42 Z"),
                    new Shape("#FF8000", "none", 7F, "M 12 42 L 34 6"),
                    new Shape("text", "none", 2.4F, "M 9 6 L 39 6 C 39.53 6 40.04 6.14 40.5 6.4 C 40.96 6.67 41.33 7.04 41.6 7.5 C 41.86 7.96 42 8.47 42 9 L 42 39 C 42 39.53 41.86 40.04 41.6 40.5 C 41.33 40.96 40.96 41.33 40.5 41.6 C 40.04 41.86 39.53 42 39 42 L 9 42 C 8.47 42 7.96 41.86 7.5 41.6 C 7.04 41.33 6.67 40.96 6.4 40.5 C 6.14 40.04 6 39.53 6 39 L 6 9 C 6 8.47 6.14 7.96 6.4 7.5 C 6.67 7.04 7.04 6.67 7.5 6.4 C 7.96 6.14 8.47 6 9 6 Z"),
                }
            },
            {
                UiIcon.Flow, new Shape[]
                {
                    new Shape("text", "none", 2.4F, "M 10 7 C 10 20 24 18 24 32 M 38 7 C 38 20 24 18 24 32 M 24 7 L 24 32"),
                    new Shape("accent", "none", 2.4F, "M 15 32 L 24 42 L 33 32"),
                }
            },
            {
                UiIcon.Ponding, new Shape[]
                {
                    new Shape("text", "none", 2.4F, "M 24 5 C 30 13 33 17 33 22 C 33 23.58 32.58 25.13 31.79 26.5 C 31 27.87 29.87 29 28.5 29.79 C 27.13 30.58 25.58 31 24 31 C 22.42 31 20.87 30.58 19.5 29.79 C 18.13 29 17 27.87 16.21 26.5 C 15.42 25.13 15 23.58 15 22 C 15 17 18 13 24 5 Z M 13 31 C 8 32 5 34 5 36 C 5 40 13 43 24 43 C 35 43 43 40 43 36 C 43 34 40 32 35 31"),
                    new Shape("accent", "none", 2.4F, "M 28 22 C 28 22.7 27.82 23.39 27.46 24 C 27.11 24.61 26.61 25.11 26 25.46 C 25.39 25.82 24.7 26 24 26"),
                }
            },
            {
                UiIcon.Blade, new Shape[]
                {
                    new Shape("text", "none", 2.4F, "M 11 24 C 11 21.72 11.6 19.48 12.74 17.5 C 13.88 15.52 15.52 13.88 17.5 12.74 C 19.48 11.6 21.72 11 24 11 C 26.28 11 28.52 11.6 30.5 12.74 C 32.48 13.88 34.12 15.52 35.26 17.5 C 36.4 19.48 37 21.72 37 24 C 37 26.28 36.4 28.52 35.26 30.5 C 34.12 32.48 32.48 34.12 30.5 35.26 C 28.52 36.4 26.28 37 24 37 C 21.72 37 19.48 36.4 17.5 35.26 C 15.52 34.12 13.88 32.48 12.74 30.5 C 11.6 28.52 11 26.28 11 24 Z"),
                    new Shape("text", "none", 5F, "M 7 24 C 7 21.02 7.79 18.08 9.28 15.5 C 10.77 12.92 12.92 10.77 15.5 9.28 C 18.08 7.79 21.02 7 24 7 C 26.98 7 29.92 7.79 32.5 9.28 C 35.08 10.77 37.23 12.92 38.72 15.5 C 40.21 18.08 41 21.02 41 24 C 41 26.98 40.21 29.92 38.72 32.5 C 37.23 35.08 35.08 37.23 32.5 38.72 C 29.92 40.21 26.98 41 24 41 C 21.02 41 18.08 40.21 15.5 38.72 C 12.92 37.23 10.77 35.08 9.28 32.5 C 7.79 29.92 7 26.98 7 24 Z", 0.98F, 0.8F),
                    new Shape("accent", "none", 2.6F, "M 20 24 C 20 23.3 20.18 22.61 20.54 22 C 20.89 21.39 21.39 20.89 22 20.54 C 22.61 20.18 23.3 20 24 20 C 24.7 20 25.39 20.18 26 20.54 C 26.61 20.89 27.11 21.39 27.46 22 C 27.82 22.61 28 23.3 28 24 C 28 24.7 27.82 25.39 27.46 26 C 27.11 26.61 26.61 27.11 26 27.46 C 25.39 27.82 24.7 28 24 28 C 23.3 28 22.61 27.82 22 27.46 C 21.39 27.11 20.89 26.61 20.54 26 C 20.18 25.39 20 24.7 20 24 Z"),
                }
            },
            {
                UiIcon.Cut, new Shape[]
                {
                    new Shape("text", "text", 3F, "M 5 24 C 13 24 15 35 24 35 C 33 35 35 24 43 24 L 43 42 L 5 42 Z"),
                    new Shape("text", "none", 3F, "M 24 5 L 24 25 M 16 18 L 24 26 L 32 18"),
                }
            },
            {
                UiIcon.Fill, new Shape[]
                {
                    new Shape("text", "text", 3F, "M 5 42 L 5 36 C 15 36 15 23 24 23 C 33 23 33 36 43 36 L 43 42 Z"),
                    new Shape("text", "none", 3F, "M 24 17 L 24 4 M 16 11 L 24 3 L 32 11"),
                }
            },
            {
                UiIcon.Transport, new Shape[]
                {
                    new Shape("text", "none", 3F, "M 6 11 L 21 24 L 6 37 Z"),
                    new Shape("text", "text", 3F, "M 23 11 L 42 24 L 23 37 Z"),
                }
            },
            {
                UiIcon.AddBenchmark, new Shape[]
                {
                    new Shape("text", "none", 2.4F, "M 20 13 L 34 37 L 6 37 Z"),
                    new Shape("accent", "none", 3F, "M 37 6 L 37 20 M 30 13 L 44 13"),
                }
            },
            {
                UiIcon.Coverage, new Shape[]
                {
                    new Shape("text", "none", 2.4F, "M 4 24 C 4 21.89 4.55 19.82 5.61 18 C 6.66 16.18 8.18 14.66 10 13.61 C 11.82 12.55 13.89 12 16 12 C 18.11 12 20.18 12.55 22 13.61 C 23.82 14.66 25.34 16.18 26.39 18 C 27.45 19.82 28 21.89 28 24 C 28 26.11 27.45 28.18 26.39 30 C 25.34 31.82 23.82 33.34 22 34.39 C 20.18 35.45 18.11 36 16 36 C 13.89 36 11.82 35.45 10 34.39 C 8.18 33.34 6.66 31.82 5.61 30 C 4.55 28.18 4 26.11 4 24 Z"),
                    new Shape("text", "none", 2.4F, "M 20 24 C 20 21.89 20.55 19.82 21.61 18 C 22.66 16.18 24.18 14.66 26 13.61 C 27.82 12.55 29.89 12 32 12 C 34.11 12 36.18 12.55 38 13.61 C 39.82 14.66 41.34 16.18 42.39 18 C 43.45 19.82 44 21.89 44 24 C 44 26.11 43.45 28.18 42.39 30 C 41.34 31.82 39.82 33.34 38 34.39 C 36.18 35.45 34.11 36 32 36 C 29.89 36 27.82 35.45 26 34.39 C 24.18 33.34 22.66 31.82 21.61 30 C 20.55 28.18 20 26.11 20 24 Z"),
                    new Shape("none", "accent", 0F, "M 13 24 C 13 23.47 13.14 22.96 13.4 22.5 C 13.67 22.04 14.04 21.67 14.5 21.4 C 14.96 21.14 15.47 21 16 21 C 16.53 21 17.04 21.14 17.5 21.4 C 17.96 21.67 18.33 22.04 18.6 22.5 C 18.86 22.96 19 23.47 19 24 C 19 24.53 18.86 25.04 18.6 25.5 C 18.33 25.96 17.96 26.33 17.5 26.6 C 17.04 26.86 16.53 27 16 27 C 15.47 27 14.96 26.86 14.5 26.6 C 14.04 26.33 13.67 25.96 13.4 25.5 C 13.14 25.04 13 24.53 13 24 Z"),
                    new Shape("none", "accent", 0F, "M 29 24 C 29 23.47 29.14 22.96 29.4 22.5 C 29.67 22.04 30.04 21.67 30.5 21.4 C 30.96 21.14 31.47 21 32 21 C 32.53 21 33.04 21.14 33.5 21.4 C 33.96 21.67 34.33 22.04 34.6 22.5 C 34.86 22.96 35 23.47 35 24 C 35 24.53 34.86 25.04 34.6 25.5 C 34.33 25.96 33.96 26.33 33.5 26.6 C 33.04 26.86 32.53 27 32 27 C 31.47 27 30.96 26.86 30.5 26.6 C 30.04 26.33 29.67 25.96 29.4 25.5 C 29.14 25.04 29 24.53 29 24 Z"),
                }
            },
            {
                UiIcon.Record, new Shape[]
                {
                    new Shape("#FFFFFF", "#FF3B30", 2.4F, "M 10 24 C 10 21.54 10.65 19.13 11.88 17 C 13.1 14.87 14.87 13.1 17 11.88 C 19.13 10.65 21.54 10 24 10 C 26.46 10 28.87 10.65 31 11.88 C 33.13 13.1 34.9 14.87 36.12 17 C 37.35 19.13 38 21.54 38 24 C 38 26.46 37.35 28.87 36.12 31 C 34.9 33.13 33.13 34.9 31 36.12 C 28.87 37.35 26.46 38 24 38 C 21.54 38 19.13 37.35 17 36.12 C 14.87 34.9 13.1 33.13 11.88 31 C 10.65 28.87 10 26.46 10 24 Z"),
                }
            },
            {
                UiIcon.Stop, new Shape[]
                {
                    new Shape("#FFFFFF", "#FFFFFF", 2.4F, "M 15 12 L 33 12 C 33.53 12 34.04 12.14 34.5 12.4 C 34.96 12.67 35.33 13.04 35.6 13.5 C 35.86 13.96 36 14.47 36 15 L 36 33 C 36 33.53 35.86 34.04 35.6 34.5 C 35.33 34.96 34.96 35.33 34.5 35.6 C 34.04 35.86 33.53 36 33 36 L 15 36 C 14.47 36 13.96 35.86 13.5 35.6 C 13.04 35.33 12.67 34.96 12.4 34.5 C 12.14 34.04 12 33.53 12 33 L 12 15 C 12 14.47 12.14 13.96 12.4 13.5 C 12.67 13.04 13.04 12.67 13.5 12.4 C 13.96 12.14 14.47 12 15 12 Z"),
                }
            },
            {
                UiIcon.BoundaryLeft, new Shape[]
                {
                    new Shape("accent", "none", 4F, "M 8 6 L 8 42"),
                    new Shape("text", "none", 2.4F, "M 29 9 L 41 39 L 29 32 L 17 39 Z"),
                }
            },
            {
                UiIcon.BoundaryRight, new Shape[]
                {
                    new Shape("accent", "none", 4F, "M 40 6 L 40 42"),
                    new Shape("text", "none", 2.4F, "M 19 9 L 31 39 L 19 32 L 7 39 Z"),
                }
            },
            {
                UiIcon.Sun, new Shape[]
                {
                    new Shape("accent", "none", 2.4F, "M 16 24 C 16 22.6 16.37 21.22 17.07 20 C 17.77 18.78 18.78 17.77 20 17.07 C 21.22 16.37 22.6 16 24 16 C 25.4 16 26.78 16.37 28 17.07 C 29.22 17.77 30.23 18.78 30.93 20 C 31.63 21.22 32 22.6 32 24 C 32 25.4 31.63 26.78 30.93 28 C 30.23 29.22 29.22 30.23 28 30.93 C 26.78 31.63 25.4 32 24 32 C 22.6 32 21.22 31.63 20 30.93 C 18.78 30.23 17.77 29.22 17.07 28 C 16.37 26.78 16 25.4 16 24 Z"),
                    new Shape("text", "none", 2.4F, "M 24 5 L 24 10 M 24 38 L 24 43 M 5 24 L 10 24 M 38 24 L 43 24 M 10.6 10.6 L 14.1 14.1 M 33.9 33.9 L 37.4 37.4 M 37.4 10.6 L 33.9 14.1 M 14.1 33.9 L 10.6 37.4"),
                }
            },
            {
                UiIcon.Moon, new Shape[]
                {
                    new Shape("text", "none", 2.4F, "M 39 28 C 38.31 30.41 37.06 32.62 35.36 34.45 C 33.66 36.29 31.56 37.7 29.21 38.58 C 26.87 39.45 24.35 39.76 21.86 39.49 C 19.37 39.21 16.98 38.36 14.89 36.99 C 12.79 35.62 11.04 33.78 9.79 31.62 C 8.53 29.46 7.8 27.03 7.65 24.53 C 7.5 22.03 7.94 19.53 8.94 17.23 C 9.93 14.94 11.45 12.9 13.37 11.3 C 15.29 9.7 17.56 8.57 20 8 C 18.24 9.67 16.96 11.77 16.27 14.09 C 15.59 16.41 15.52 18.87 16.09 21.23 C 16.66 23.58 17.83 25.74 19.5 27.5 C 21.17 29.26 23.27 30.54 25.59 31.23 C 27.91 31.91 30.37 31.98 32.73 31.41 C 35.08 30.84 37.24 29.67 39 28 Z"),
                    new Shape("accent", "none", 2.4F, "M 33 8 L 33 16 M 29 12 L 37 12"),
                }
            },
        };
    }
}
