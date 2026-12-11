using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace JUMP_and_RUN
{
    internal enum PickupStyle { Coin, Shield, Magnet, ScoreX2 }

    internal static partial class WorldArt
    {
        private static readonly int[] PickupSizes = { 18, 22, 24, 26 };
        private static readonly Bitmap[,] PickupSprites = new Bitmap[4, 4];
        private static readonly Bitmap[] CoinFrames = new Bitmap[8];

        private static void PreparePickups()
        {
            if (PickupSprites[0, 0] != null) return;
            try
            {
                using (var stream = typeof(WorldArt).Assembly.GetManifestResourceStream("JUMP_and_RUN.pickup-kit-v1.png"))
                using (var atlas = new Bitmap(stream ?? throw new InvalidDataException("Pickup atlas missing")))
                {
                    for (int kind = 0; kind < 4; kind++)
                    {
                        int left = (kind % 2) * atlas.Width / 2, top = (kind / 2) * atlas.Height / 2;
                        int right = left, bottom = top, minX = left + atlas.Width / 2, minY = top + atlas.Height / 2;
                        for (int y = top; y < top + atlas.Height / 2; y++)
                        for (int x = left; x < left + atlas.Width / 2; x++)
                            if (atlas.GetPixel(x, y).A >= 32)
                            { minX = Math.Min(minX, x); minY = Math.Min(minY, y); right = Math.Max(right, x); bottom = Math.Max(bottom, y); }
                        if (right <= minX || bottom <= minY) throw new InvalidDataException("Empty pickup cell " + kind);
                        var source = Rectangle.FromLTRB(minX, minY, right + 1, bottom + 1);
                        for (int variant = 0; variant < PickupSizes.Length; variant++)
                        {
                            int size = PickupSizes[variant];
                            var sprite = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
                            PickupSprites[kind, variant] = sprite;
                            float scale = (size - 1f) / Math.Max(source.Width, source.Height);
                            float width = source.Width * scale, height = source.Height * scale;
                            using (var g = Graphics.FromImage(sprite))
                            {
                                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                g.PixelOffsetMode = PixelOffsetMode.Half;
                                g.DrawImage(atlas, new RectangleF((size - width) / 2f, (size - height) / 2f, width, height), source, GraphicsUnit.Pixel);
                            }
                        }
                    }
                }
                for (int frame = 0; frame < CoinFrames.Length; frame++)
                {
                    var sprite = new Bitmap(18, 18, PixelFormat.Format32bppPArgb);
                    CoinFrames[frame] = sprite;
                    float width = Math.Max(3f, 18f * Math.Abs((float)Math.Cos(frame * Math.PI / 8f)));
                    using (var g = Graphics.FromImage(sprite))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(PickupSprites[0, 0], new RectangleF((18f - width) / 2f, 0, width, 18f));
                    }
                }
            }
            catch { DisposePickups(); throw; }
        }

        internal static void DrawPickup(Graphics g, RectangleF rect, PickupStyle kind, int phase = 0)
        {
            PreparePickups();
            int variant = rect.Width <= 18f ? 0 : rect.Width <= 22f ? 1 : rect.Width <= 24f ? 2 : 3;
            Bitmap sprite = kind == PickupStyle.Coin && variant == 0 ? CoinFrames[phase & 7] : PickupSprites[(int)kind, variant];
            g.DrawImageUnscaled(sprite, (int)Math.Round(rect.Left + (rect.Width - sprite.Width) / 2f),
                (int)Math.Round(rect.Top + (rect.Height - sprite.Height) / 2f));
        }

        private static void DisposePickups()
        {
            for (int kind = 0; kind < 4; kind++)
            for (int size = 0; size < 4; size++)
            { PickupSprites[kind, size]?.Dispose(); PickupSprites[kind, size] = null; }
            for (int i = 0; i < CoinFrames.Length; i++) { CoinFrames[i]?.Dispose(); CoinFrames[i] = null; }
        }
    }
}
