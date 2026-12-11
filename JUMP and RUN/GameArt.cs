using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace JUMP_and_RUN
{
    internal static class GameArt
    {
        private static Bitmap _runner;
        private static Bitmap _city;
        private static Bitmap _factory, _ruins;
        private static readonly Bitmap[] ExtraEnvironments = new Bitmap[5];
        private static readonly string[] ExtraEnvironmentFiles = {
            "crystal-mine-panorama-v1.png", "frozen-station-panorama-v1.png",
            "storm-station-panorama-v1.png", "volcanic-foundry-panorama-v1.png", "orbital-hangar-panorama-v1.png"
        };
        private static Bitmap LoadPanorama(string file)
        {
            using (var stream = typeof(GameArt).Assembly.GetManifestResourceStream("JUMP_and_RUN." + file))
            using (var decoded = new Bitmap(stream ?? throw new InvalidDataException("Panorama missing: " + file)))
                return new Bitmap(decoded);
        }
        internal static Bitmap CityPanorama
        {
            get
            {
                if (_city == null) _city = LoadPanorama("neon-city-panorama-v1.png");
                return _city;
            }
        }
        internal static Bitmap EnvironmentPanorama(int theme)
        {
            int index = (theme % 8 + 8) % 8;
            if (index == 1) return _factory ?? (_factory = LoadPanorama("maintenance-factory-panorama-v1.png"));
            if (index == 2) return _ruins ?? (_ruins = LoadPanorama("overgrown-ruins-panorama-v1.png"));
            if (index >= 3) return ExtraEnvironments[index-3] ?? (ExtraEnvironments[index-3] = LoadPanorama(ExtraEnvironmentFiles[index-3]));
            return CityPanorama;
        }
        private static readonly Rectangle[] Frames = new Rectangle[8];
        private static readonly Bitmap[] Sprites = new Bitmap[8];
        private static int _frameHeight;

        internal static ImageAttributes CreateTint(Color color)
        {
            var tint = new ImageAttributes();
            tint.SetColorMatrix(new ColorMatrix
            {
                Matrix00 = 0.4f + 0.6f * color.R / 255f,
                Matrix11 = 0.4f + 0.6f * color.G / 255f,
                Matrix22 = 0.4f + 0.6f * color.B / 255f,
                Matrix33 = 1f, Matrix44 = 1f
            });
            return tint;
        }

        internal static void DrawRunnerPreview(Graphics graphics, RectangleF area, int frame, ImageAttributes tint)
        {
            Prepare();
            Rectangle source = Frames[frame];
            float scale = area.Height / _frameHeight;
            float cellCenter = (frame % 4 + 0.5f) * (_runner.Width / 4f);
            var destination = new RectangleF(area.Left + area.Width * 0.5f + (source.Left - cellCenter) * scale,
                area.Bottom - source.Height * scale, source.Width * scale, source.Height * scale);
            var interpolation = graphics.InterpolationMode;
            graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            graphics.DrawImage(_runner, Rectangle.Round(destination), source.X, source.Y, source.Width, source.Height, GraphicsUnit.Pixel, tint);
            graphics.InterpolationMode = interpolation;
        }

        internal static Rectangle DrawRunnerPortrait(Graphics graphics, Rectangle area, int frame, ImageAttributes tint)
        {
            Prepare();
            Rectangle source=Frames[frame];
            float scale=Math.Min(area.Width/(float)source.Width,area.Height/(float)source.Height);
            int width=(int)Math.Round(source.Width*scale),height=(int)Math.Round(source.Height*scale);
            var destination=new Rectangle(area.X+(area.Width-width)/2,area.Bottom-height,width,height);
            var interpolation=graphics.InterpolationMode;
            graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            graphics.DrawImage(_runner,destination,source.X,source.Y,source.Width,source.Height,GraphicsUnit.Pixel,tint);
            graphics.InterpolationMode=interpolation;
            return destination;
        }

        internal static void Prepare()
        {
            WorldArt.Prepare();
            if (_runner != null) return;
            using (Stream stream = typeof(GameArt).Assembly.GetManifestResourceStream("JUMP_and_RUN.runner-robot-v1.png"))
            using (var decoded = new Bitmap(stream ?? throw new InvalidDataException("Runner sprite missing")))
                _runner = new Bitmap(decoded);

            var data = _runner.LockBits(new Rectangle(0, 0, _runner.Width, _runner.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                byte[] pixels = new byte[data.Stride * data.Height];
                Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
                int cellW = _runner.Width / 4, cellH = _runner.Height / 2;
                for (int frame = 0; frame < Frames.Length; frame++)
                {
                    int x0 = frame % 4 * cellW, y0 = frame / 4 * cellH;
                    int left = x0 + cellW, right = x0, top = y0 + cellH, bottom = y0;
                    for (int y = y0; y < y0 + cellH; y++)
                    for (int x = x0; x < x0 + cellW; x++)
                    {
                        if (pixels[y * data.Stride + x * 4 + 3] < 200) continue;
                        left = Math.Min(left, x); right = Math.Max(right, x);
                        top = Math.Min(top, y); bottom = Math.Max(bottom, y);
                    }
                    if (right < left || bottom < top) throw new InvalidDataException("Empty runner frame " + frame);
                    Frames[frame] = Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
                    _frameHeight = Math.Max(_frameHeight, Frames[frame].Height);
                }
            }
            finally { _runner.UnlockBits(data); }

            // Einmal auf Spielgröße vorbereiten: beim Zeichnen keinen großen Atlas
            // pro Frame erneut skalieren und mit der Skinfarbe umrechnen.
            float scale = 52f / _frameHeight;
            int width = (int)Math.Ceiling(_runner.Width / 4f * scale);
            for (int frame = 0; frame < Frames.Length; frame++)
            {
                Rectangle source = Frames[frame];
                Sprites[frame] = new Bitmap(width, 52, PixelFormat.Format32bppPArgb);
                using (var graphics = Graphics.FromImage(Sprites[frame]))
                {
                    graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    float center = (frame % 4 + 0.5f) * (_runner.Width / 4f);
                    var target = new RectangleF(width * 0.5f + (source.Left - center) * scale,
                        52f - source.Height * scale, source.Width * scale, source.Height * scale);
                    graphics.DrawImage(_runner, target, source, GraphicsUnit.Pixel);
                }
            }
        }

        internal static void DrawRunner(Graphics graphics, RectangleF actor, int frame, bool faceLeft,
            ImageAttributes tint, PointF[] destination)
        {
            DrawRunnerPose(graphics,actor,frame,faceLeft,tint,destination,1f,1f,0f);
        }
        internal static void DrawRunnerPose(Graphics graphics,RectangleF actor,int frame,bool faceLeft,
            ImageAttributes tint,PointF[] destination,float scaleX,float scaleY,float lean)
        {
            Prepare();
            Bitmap sprite = Sprites[frame];
            float center = actor.Left + actor.Width * 0.5f;
            float w = sprite.Width*scaleX, h = sprite.Height*scaleY;
            float x = center - w * 0.5f;
            float y = actor.Bottom - h;
            if (faceLeft)
            {
                x = 2f * center - x - w;
                destination[0] = new PointF(x + w+lean, y); destination[1] = new PointF(x+lean, y); destination[2] = new PointF(x + w, y + h);
            }
            else
            {
                destination[0] = new PointF(x+lean, y); destination[1] = new PointF(x + w+lean, y); destination[2] = new PointF(x, y + h);
            }
            var interpolation = graphics.InterpolationMode;
            graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear;
            graphics.DrawImage(sprite, destination, new Rectangle(0, 0, sprite.Width, sprite.Height), GraphicsUnit.Pixel, tint);
            graphics.InterpolationMode = interpolation;
        }

        internal static void Dispose()
        {
            WorldArt.Dispose();
            for (int i=0;i<ExtraEnvironments.Length;i++) { ExtraEnvironments[i]?.Dispose(); ExtraEnvironments[i]=null; }
            _runner?.Dispose(); _runner = null; _frameHeight = 0;
            _city?.Dispose(); _city = null;
            _factory?.Dispose(); _factory = null;
            _ruins?.Dispose(); _ruins = null;
            for (int i = 0; i < Sprites.Length; i++) { Sprites[i]?.Dispose(); Sprites[i] = null; }
        }
    }
}
