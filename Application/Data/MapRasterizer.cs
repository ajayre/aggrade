using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AgGrade.Data
{
    /// <summary>
    /// Draws the satellite images, field and overlays. For each pixel on the screen it works out what is at
    /// that location, so zooming and turning cost nothing extra and there are no tiles to rotate
    /// </summary>
    static public class MapRasterizer
    {
        /// <summary>Weights used for mixing go from 0 to this</summary>
        private const int FULL_WEIGHT = 256;

        /// <summary>
        /// Draws all of the layers that cover an area
        /// </summary>
        /// <param name="Target">Frame to draw on, everything on it is replaced</param>
        /// <param name="View">Position of the map on the screen</param>
        /// <param name="Background">Color to use where there is nothing to show</param>
        /// <param name="Basemap">Satellite images or null for none</param>
        /// <param name="Source">Field or null for none</param>
        /// <param name="Layer">Colors of the bins in the field</param>
        /// <param name="Overlays">Overlays to draw over the field</param>
        /// <param name="Options">Number of threads to use</param>
        static public void Draw
            (
            MapFrame Target,
            MapView View,
            uint Background,
            BasemapPatch? Basemap,
            Field? Source,
            FieldLayer Layer,
            List<MapOverlay> Overlays,
            ParallelOptions Options
            )
        {
            Parallel.For(0, Target.Height, Options, Row =>
            {
                Span<uint> Line = new Span<uint>(Target.Pixels, Row * Target.Width, Target.Width);

                Line.Fill(Background);
                if (Basemap != null) DrawBasemapLine(Line, Row, Basemap);
                if (Source != null) DrawFieldLine(Line, Row, View, Source, Layer);
                foreach (MapOverlay Overlay in Overlays) DrawOverlayLine(Line, Row, View, Overlay);
            });
        }

        /// <summary>
        /// Draws one line of the satellite images
        /// </summary>
        /// <param name="Line">Pixels to draw on</param>
        /// <param name="Row">Row on the screen</param>
        /// <param name="Basemap">Images to draw</param>
        static private void DrawBasemapLine
            (
            Span<uint> Line,
            int Row,
            BasemapPatch Basemap
            )
        {
            const int TILE = BasemapPatch.TILE_SIZE;

            for (int Start = 0; Start < Line.Length; Start += BasemapPatch.NODE_SPACING)
            {
                Basemap.GetSpan(Start, Row, out double X, out double Y, out double StepX, out double StepY);
                int End = Math.Min(Start + BasemapPatch.NODE_SPACING, Line.Length);

                for (int Column = Start; Column < End; Column++, X += StepX, Y += StepY)
                {
                    int TileX = (int)X / TILE;
                    int TileY = (int)Y / TILE;
                    if (((uint)TileX >= (uint)Basemap.Columns) || ((uint)TileY >= (uint)Basemap.Rows)) continue;

                    ref readonly BasemapPatch.Tile Source = ref Basemap.Tiles[TileY * Basemap.Columns + TileX];
                    uint[]? Pixels = Source.Pixels;
                    if (Pixels == null) continue;

                    // position inside the tile, where whole numbers are the centers of its pixels
                    float U = Math.Clamp((float)(X - TileX * TILE) * Source.Scale + Source.OffsetX - 0.5F, 0F, TILE - 1.001F);
                    float V = Math.Clamp((float)(Y - TileY * TILE) * Source.Scale + Source.OffsetY - 0.5F, 0F, TILE - 1.001F);
                    int Left = (int)U;
                    int Top = (int)V;
                    int Index = Top * TILE + Left;
                    int WeightX = (int)((U - Left) * FULL_WEIGHT);
                    int WeightY = (int)((V - Top) * FULL_WEIGHT);

                    Line[Column] = Mix(
                        Mix(Pixels[Index], Pixels[Index + 1], WeightX),
                        Mix(Pixels[Index + TILE], Pixels[Index + TILE + 1], WeightX),
                        WeightY);
                }
            }
        }

        /// <summary>
        /// Draws one line of a field
        /// </summary>
        /// <param name="Line">Pixels to draw on</param>
        /// <param name="Row">Row on the screen</param>
        /// <param name="View">Position of the map on the screen</param>
        /// <param name="Source">Field to draw</param>
        /// <param name="Layer">Colors of the bins</param>
        static private void DrawFieldLine
            (
            Span<uint> Line,
            int Row,
            MapView View,
            Field Source,
            FieldLayer Layer
            )
        {
            View.ToUtm(0.5, Row + 0.5, out double Easting, out double Northing);

            // position in the colors, where whole numbers are the centers of bins
            const double TO_CENTER = FieldLayer.BORDER - 0.5;
            double U = (Easting - Source.FieldMinX) / Field.BIN_SIZE_M + TO_CENTER;
            double V = (Northing - Source.FieldMinY) / Field.BIN_SIZE_M + TO_CENTER;
            double StepU = View.EastingPerPixelX / Field.BIN_SIZE_M;
            double StepV = View.NorthingPerPixelX / Field.BIN_SIZE_M;

            int First = 0;
            int End = Line.Length;
            Clip(U, StepU, Layer.Width + FieldLayer.BORDER, ref First, ref End);
            Clip(V, StepV, Layer.Height + FieldLayer.BORDER, ref First, ref End);
            if (First >= End) return;

            // bins are solid squares, so only the pixels on the edge between two bins are mixed to keep the edges smooth
            float Sharpness = (float)Math.Max(1.0, View.ScaleFactor * Field.BIN_SIZE_M);
            uint[] Pixels = Layer.Pixels;
            int Stride = Layer.Stride;

            for (int Column = First; Column < End; Column++)
            {
                double X = U + Column * StepU;
                double Y = V + Column * StepV;
                int Left = (int)X;
                int Top = (int)Y;
                float WeightX = ((float)(X - Left) - 0.5F) * Sharpness + 0.5F;
                float WeightY = ((float)(Y - Top) - 0.5F) * Sharpness + 0.5F;
                int Index = Top * Stride + Left;

                uint Pixel;
                if (WeightX >= 1F) Index++;
                if (WeightY >= 1F) Index += Stride;
                bool IsMixedX = (WeightX > 0F) && (WeightX < 1F);
                bool IsMixedY = (WeightY > 0F) && (WeightY < 1F);

                if (!IsMixedX && !IsMixedY)
                {
                    Pixel = Pixels[Index];
                }
                else if (!IsMixedY)
                {
                    Pixel = Mix(Pixels[Index], Pixels[Index + 1], (int)(WeightX * FULL_WEIGHT));
                }
                else if (!IsMixedX)
                {
                    Pixel = Mix(Pixels[Index], Pixels[Index + Stride], (int)(WeightY * FULL_WEIGHT));
                }
                else
                {
                    int Weight = (int)(WeightX * FULL_WEIGHT);
                    Pixel = Mix(
                        Mix(Pixels[Index], Pixels[Index + 1], Weight),
                        Mix(Pixels[Index + Stride], Pixels[Index + Stride + 1], Weight),
                        (int)(WeightY * FULL_WEIGHT));
                }

                Line[Column] = Blend(Line[Column], Pixel);
            }
        }

        /// <summary>
        /// Draws one line of an overlay
        /// </summary>
        /// <param name="Line">Pixels to draw on</param>
        /// <param name="Row">Row on the screen</param>
        /// <param name="View">Position of the map on the screen</param>
        /// <param name="Overlay">Overlay to draw</param>
        static private void DrawOverlayLine
            (
            Span<uint> Line,
            int Row,
            MapView View,
            MapOverlay Overlay
            )
        {
            View.ToUtm(0.5, Row + 0.5, out double Easting, out double Northing);

            double PixelsPerMeterX = Overlay.Width / (Overlay.East - Overlay.West);
            double PixelsPerMeterY = Overlay.Height / (Overlay.North - Overlay.South);
            double U = (Easting - Overlay.West) * PixelsPerMeterX;
            double V = (Overlay.North - Northing) * PixelsPerMeterY;
            double StepU = View.EastingPerPixelX * PixelsPerMeterX;
            double StepV = -View.NorthingPerPixelX * PixelsPerMeterY;

            int First = 0;
            int End = Line.Length;
            Clip(U, StepU, Overlay.Width, ref First, ref End);
            Clip(V, StepV, Overlay.Height, ref First, ref End);

            uint[] Pixels = Overlay.Pixels;
            int LastX = Overlay.Width - 1;
            int LastY = Overlay.Height - 1;

            for (int Column = First; Column < End; Column++)
            {
                // whole numbers are the centers of pixels in the overlay
                float X = Math.Clamp((float)(U + Column * StepU) - 0.5F, 0F, LastX);
                float Y = Math.Clamp((float)(V + Column * StepV) - 0.5F, 0F, LastY);
                int Left = (int)X;
                int Top = (int)Y;
                int Right = Math.Min(Left + 1, LastX);
                int TopIndex = Top * Overlay.Width;
                int BottomIndex = Math.Min(Top + 1, LastY) * Overlay.Width;
                int WeightX = (int)((X - Left) * FULL_WEIGHT);

                uint Pixel = Mix(
                    Mix(Pixels[TopIndex + Left], Pixels[TopIndex + Right], WeightX),
                    Mix(Pixels[BottomIndex + Left], Pixels[BottomIndex + Right], WeightX),
                    (int)((Y - Top) * FULL_WEIGHT));

                Line[Column] = Blend(Line[Column], Pixel);
            }
        }

        /// <summary>
        /// Reduces a range of columns to those where a position is inside of a layer
        /// </summary>
        /// <param name="Position">Position in the first column of the screen</param>
        /// <param name="Step">Change in position from one column to the next</param>
        /// <param name="Limit">Positions must be at least zero and less than this</param>
        /// <param name="First">First column in the range</param>
        /// <param name="End">Column after the last one in the range</param>
        static private void Clip
            (
            double Position,
            double Step,
            int Limit,
            ref int First,
            ref int End
            )
        {
            if (Step != 0)
            {
                double AtZero = -Position / Step;
                double AtLimit = (Limit - Position) / Step;

                // clamped to the screen before converting because the values are huge when the step is tiny
                First = Math.Max(First, (int)Math.Clamp(Math.Min(AtZero, AtLimit), 0, End));
                End = Math.Min(End, (int)Math.Clamp(Math.Max(AtZero, AtLimit) + 2, 0, End));
            }

            // the division is not exact, so check the ends
            while ((First < End) && !IsInside(Position + First * Step, Limit)) First++;
            while ((First < End) && !IsInside(Position + (End - 1) * Step, Limit)) End--;
        }

        /// <summary>
        /// Checks if a position is inside of a layer
        /// </summary>
        /// <param name="Position">Position to check</param>
        /// <param name="Limit">Size of layer</param>
        /// <returns>true if inside</returns>
        static private bool IsInside
            (
            double Position,
            int Limit
            )
        {
            return (Position >= 0) && (Position < Limit);
        }

        /// <summary>
        /// Mixes two pixels
        /// </summary>
        /// <param name="A">First pixel as premultiplied ARGB</param>
        /// <param name="B">Second pixel as premultiplied ARGB</param>
        /// <param name="Weight">Amount of the second pixel, 0 -> FULL_WEIGHT</param>
        /// <returns>Mixed pixel</returns>
        static public uint Mix
            (
            uint A,
            uint B,
            int Weight
            )
        {
            if (A == B) return A;

            // two color channels are calculated at once, with 8 bits of space above each one
            const uint CHANNELS = 0x00FF00FF;
            uint WeightB = (uint)Weight;
            uint WeightA = FULL_WEIGHT - WeightB;

            uint RedBlue = (((A & CHANNELS) * WeightA + (B & CHANNELS) * WeightB) >> 8) & CHANNELS;
            uint AlphaGreen = (((A >> 8) & CHANNELS) * WeightA + ((B >> 8) & CHANNELS) * WeightB) & ~CHANNELS;
            return AlphaGreen | RedBlue;
        }

        /// <summary>
        /// Draws a pixel over a solid pixel
        /// </summary>
        /// <param name="Under">Solid pixel to draw over</param>
        /// <param name="Over">Pixel to draw as premultiplied ARGB</param>
        /// <returns>Solid pixel</returns>
        static private uint Blend
            (
            uint Under,
            uint Over
            )
        {
            uint Alpha = Over >> 24;
            if (Alpha == 255) return Over;
            if (Alpha == 0) return Under;

            const uint CHANNELS = 0x00FF00FF;
            uint Weight = 255 - Alpha;
            uint RedBlue = (((Under & CHANNELS) * Weight) >> 8) & CHANNELS;
            uint Green = (((Under >> 8) & 0xFF) * Weight) & 0xFF00;
            return 0xFF000000 | ((Over & 0x00FFFFFF) + RedBlue + Green);
        }
    }
}
