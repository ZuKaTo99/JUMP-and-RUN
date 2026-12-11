using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace JUMP_and_RUN
{
    internal enum PlatformStyle { Metal, Bonus, Fragile, Moving, Ice }

    internal static partial class WorldArt
    {
        // Two native heights, five materials. No world-length or viewport-sized cache.
        private static readonly Bitmap[,] Strips = new Bitmap[5, 2];

        internal static void Prepare()
        {
            PreparePickups();
            PrepareHardware();
            if (Strips[0, 0] != null) return;
            using (var stream = typeof(WorldArt).Assembly.GetManifestResourceStream("JUMP_and_RUN.platform-kit-v1.png"))
            using (var atlas = new Bitmap(stream ?? throw new InvalidDataException("Platform atlas missing")))
            {
                var data = atlas.LockBits(new Rectangle(0, 0, atlas.Width, atlas.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                var sources = new Rectangle[4];
                try
                {
                    byte[] pixels = new byte[data.Stride * data.Height];
                    Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
                    for (int row = 0; row < 4; row++)
                    {
                        int top = -1, bottom = -1;
                        for (int y = row * atlas.Height / 4; y < (row + 1) * atlas.Height / 4; y++)
                        {
                            int opaque = 0;
                            for (int x = 0; x < atlas.Width; x++)
                                if (pixels[y * data.Stride + x * 4 + 3] >= 220) opaque++;
                            // Exclude the faint halo; the solid rail is the collision edge.
                            if (opaque < atlas.Width * 0.65f) continue;
                            if (top < 0) top = y;
                            bottom = y;
                        }
                        if (top < 0) throw new InvalidDataException("Empty platform row " + row);
                        int left = atlas.Width, right = 0, middle = (top + bottom) / 2;
                        for (int x = 0; x < atlas.Width; x++)
                            if (pixels[middle * data.Stride + x * 4 + 3] >= 220)
                            { left = Math.Min(left, x); right = x; }
                        sources[row] = Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
                    }
                }
                finally { atlas.UnlockBits(data); }

                try
                {
                    for (int style = 0; style < 5; style++)
                    for (int variant = 0; variant < 2; variant++)
                    {
                        Rectangle source = sources[style == 4 ? 0 : style];
                        int height = variant == 0 ? 20 : 18;
                        int width = (int)Math.Round(source.Width * (float)height / source.Height);
                        var sprite = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
                        Strips[style, variant] = sprite;
                        using (var g = Graphics.FromImage(sprite))
                        using (var tint = new ImageAttributes())
                        {
                            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                            if (style == 4) tint.SetColorMatrix(new ColorMatrix
                            { Matrix00 = 0.72f, Matrix11 = 1.10f, Matrix22 = 1.50f, Matrix33 = 1, Matrix44 = 1 });
                            g.DrawImage(atlas, new Rectangle(0, 0, width, height), source.X, source.Y, source.Width, source.Height, GraphicsUnit.Pixel, tint);
                            if (style == 4)
                                for (int x = 24; x < width - 18; x += 38)
                                { g.DrawLine(Pens.LightCyan, x - 3, 5, x + 3, 11); g.DrawLine(Pens.LightCyan, x + 3, 5, x - 3, 11); }
                        }
                    }
                }
                catch { Dispose(); throw; }
            }
        }

        internal static void DrawPlatform(Graphics g, RectangleF rect, PlatformStyle style)
        {
            RectangleF clip = g.VisibleClipBounds;
            if (!rect.IntersectsWith(clip) || rect.Width <= 0 || rect.Height <= 0) return;
            Prepare();
            Bitmap sprite = Strips[(int)style, rect.Height <= 18f ? 1 : 0];
            float cap = Math.Min(14f, rect.Width * 0.25f);
            const int sourceCap = 14;
            float centerLeft = rect.Left + cap, centerRight = rect.Right - cap;
            int tileWidth = sprite.Width - sourceCap * 2;
            // Start at the first visible tile, even for an extremely long test surface.
            float x = centerLeft + Math.Max(0, (int)Math.Floor((clip.Left - centerLeft) / tileWidth)) * tileWidth;
            for (; x < Math.Min(centerRight, clip.Right); x += tileWidth)
            {
                float width = Math.Min(tileWidth, centerRight - x);
                g.DrawImage(sprite, new RectangleF(x, rect.Top, width, rect.Height), new RectangleF(sourceCap, 0, width, sprite.Height), GraphicsUnit.Pixel);
            }
            if (rect.Left + cap > clip.Left)
                g.DrawImage(sprite, new RectangleF(rect.Left, rect.Top, cap, rect.Height), new RectangleF(0, 0, sourceCap, sprite.Height), GraphicsUnit.Pixel);
            if (rect.Right - cap < clip.Right)
                g.DrawImage(sprite, new RectangleF(rect.Right - cap, rect.Top, cap, rect.Height), new RectangleF(sprite.Width - sourceCap, 0, sourceCap, sprite.Height), GraphicsUnit.Pixel);
        }

        internal static void Dispose()
        {
            DisposePickups();
            DisposeHardware();
            for (int style = 0; style < 5; style++)
            for (int variant = 0; variant < 2; variant++)
            { Strips[style, variant]?.Dispose(); Strips[style, variant] = null; }
        }
    }
}
