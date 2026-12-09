using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Drawing.Drawing2D;

namespace JUMP_and_RUN
{
    public partial class Form1 : Form
    {
        private Bitmap _backgroundBaseLayer;
        private Bitmap _cityBackdrop;
        private int _cityBackdropTop;
        private const float EnvironmentTransitionMeters = 12f;
        private readonly EnvironmentLayer[] _environmentLayers = new EnvironmentLayer[ThemeCount];
        private Size _environmentSize;
        private Bitmap _environmentSeam;
        private readonly System.Drawing.Imaging.ImageAttributes _environmentBlend = new System.Drawing.Imaging.ImageAttributes();
        private readonly System.Drawing.Imaging.ColorMatrix _environmentBlendMatrix = new System.Drawing.Imaging.ColorMatrix();

        private sealed class EnvironmentLayer : IDisposable
        {
            internal Bitmap Base, Panorama;
            internal int Top;
            public void Dispose() { Base?.Dispose(); Panorama?.Dispose(); }
        }

        private void ClearEnvironmentLayers()
        {
            for (int i = 0; i < _environmentLayers.Length; i++)
            { _environmentLayers[i]?.Dispose(); _environmentLayers[i] = null; }
            _backgroundBaseLayer = null; _cityBackdrop = null;
            _environmentSeam?.Dispose(); _environmentSeam=null;
        }
        private void InitBackground()
        {
            _stars.Clear();
            _neonBlocks.Clear();

            int count = 180;
            float spanX = Math.Max(2200f, ClientSize.Width * 3f);
            float maxY = Math.Max(80f, ClientSize.Height - GroundHeight - 60f);

            for (int i = 0; i < count; i++)
            {
                _stars.Add(new Star
                {
                    X = VisualRand(0f, spanX),
                    Y = VisualRand(0f, maxY),
                    Parallax = VisualRand(0.10f, 0.35f),
                    Size = VisualRand(1.0f, 3.0f),
                    Alpha = _visualRng.Next(90, 256)
                });
            }

            int blocks = 150;
            for (int i = 0; i < blocks; i++)
            {
                _neonBlocks.Add(new NeonBlock
                {
                    X = VisualRand(0f, spanX),
                    Y = VisualRand(0f, maxY),
                    Parallax = VisualRand(0.18f, 0.55f),
                    Size = VisualRand(2.0f, 10.0f),
                    Type = (byte)_visualRng.Next(0, 3)
                });
            }
        }

        private void GetThemeColors(int theme, out Color top, out Color bottom, out Color grid, out Color fog, out Color neonA, out Color neonB)
        {
            int t = theme % ThemeCount;

            // 8 Pixel/Neon Themes
            if (t == 0)
            {
                top = Color.FromArgb(255, 8, 0, 22);
                bottom = Color.FromArgb(255, 0, 0, 0);
                grid = Color.FromArgb(36, 0, 255, 210);
                fog = Color.FromArgb(18, 120, 0, 200);
                neonA = Color.FromArgb(255, 0, 255, 210);
                neonB = Color.FromArgb(255, 255, 0, 120);
            }
            else if (t == 1)
            {
                top = Color.FromArgb(255, 5, 12, 24);
                bottom = Color.FromArgb(255, 0, 0, 0);
                grid = Color.FromArgb(24, 110, 156, 178);
                fog = Color.FromArgb(12, 65, 125, 155);
                neonA = Color.FromArgb(255, 255, 176, 72);
                neonB = Color.FromArgb(255, 68, 200, 220);
            }
            else if (t == 2)
            {
                top = Color.FromArgb(255, 2, 18, 16);
                bottom = Color.FromArgb(255, 0, 4, 3);
                grid = Color.FromArgb(24, 56, 160, 100);
                fog = Color.FromArgb(16, 26, 95, 55);
                neonA = Color.FromArgb(255, 100, 185, 115);
                neonB = Color.FromArgb(255, 66, 160, 150);
            }
            else if (t == 3)
            {
                top = Color.FromArgb(255, 0, 14, 18);
                bottom = Color.FromArgb(255, 0, 0, 0);
                grid = Color.FromArgb(34, 0, 200, 255);
                fog = Color.FromArgb(16, 255, 60, 200);
                neonA = Color.FromArgb(255, 0, 255, 200);
                neonB = Color.FromArgb(255, 255, 0, 60);
            }
            else if (t == 4)
            {
                top = Color.FromArgb(255, 12, 0, 26);
                bottom = Color.FromArgb(255, 0, 0, 0);
                grid = Color.FromArgb(34, 255, 0, 60);
                fog = Color.FromArgb(16, 255, 120, 0);
                neonA = Color.FromArgb(255, 255, 0, 220);
                neonB = Color.FromArgb(255, 0, 160, 255);
            }
            else if (t == 5)
            {
                top = Color.FromArgb(255, 2, 0, 18);
                bottom = Color.FromArgb(255, 0, 0, 0);
                grid = Color.FromArgb(34, 0, 255, 140);
                fog = Color.FromArgb(16, 255, 0, 180);
                neonA = Color.FromArgb(255, 0, 255, 140);
                neonB = Color.FromArgb(255, 255, 120, 0);
            }
            else if (t == 6)
            {
                top = Color.FromArgb(255, 10, 2, 0);
                bottom = Color.FromArgb(255, 0, 0, 0);
                grid = Color.FromArgb(34, 255, 60, 0);
                fog = Color.FromArgb(16, 0, 220, 255);
                neonA = Color.FromArgb(255, 255, 80, 0);
                neonB = Color.FromArgb(255, 0, 255, 255);
            }
            else
            {
                top = Color.FromArgb(255, 0, 4, 16);
                bottom = Color.FromArgb(255, 0, 0, 0);
                grid = Color.FromArgb(34, 255, 0, 220);
                fog = Color.FromArgb(16, 120, 0, 255);
                neonA = Color.FromArgb(255, 0, 255, 120);
                neonB = Color.FromArgb(255, 255, 0, 180);
            }
        }

        private int Hash(int x)
        {
            unchecked
            {
                int h = x;
                h ^= h >> 16;
                h *= 0x7feb352d;
                h ^= h >> 15;
                h *= unchecked((int)0x846ca68b);
                h ^= h >> 16;
                return h;
            }
        }

        private EnvironmentLayer GetEnvironmentLayer(int theme)
        {
            var size = new Size(Math.Max(1,ClientSize.Width),Math.Max(1,ClientSize.Height));
            if (_environmentSize != size)
            {
                ClearEnvironmentLayers(); _environmentSize = size;
            }
            int index = (theme % ThemeCount + ThemeCount) % ThemeCount;
            return _environmentLayers[index] ?? (_environmentLayers[index] = BuildEnvironmentLayer(index,size));
        }

        private EnvironmentLayer BuildEnvironmentLayer(int theme, Size size)
        {
            var layer = new EnvironmentLayer();
            try
            {
                GetThemeColors(theme,out var top,out var bottom,out _,out var fog,out var a,out var b);
                layer.Base = new Bitmap(size.Width,size.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (var graphics = Graphics.FromImage(layer.Base))
                using (var gradient = new LinearGradientBrush(new Rectangle(Point.Empty,size),top,bottom,LinearGradientMode.Vertical))
                using (var fogBrush = new SolidBrush(Color.FromArgb(Math.Min(52,fog.A+6),fog.R,fog.G,fog.B)))
                {
                    graphics.FillRectangle(gradient,0,0,size.Width,size.Height);
                    for (int y=0;y<size.Height;y+=34) graphics.FillRectangle(fogBrush,0,y,size.Width,18);
                    for (int y=0;y<size.Height;y+=4) graphics.FillRectangle(_bgScanlineBrush,0,y,size.Width,1);
                }
                if (size.Height <= GroundHeight) { layer.Top=size.Height; return layer; }
                Bitmap art = GameArt.EnvironmentPanorama(theme);
                int height = Math.Min(size.Height-(int)GroundHeight,Math.Max(1,Math.Min(680,(int)(size.Height*0.62f))));
                int width = Math.Max(1,(int)(height*art.Width/(float)art.Height));
                layer.Top = size.Height-(int)GroundHeight-height;
                layer.Panorama = new Bitmap(width*2,height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (var tile = new Bitmap(width,height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                using (var graphics = Graphics.FromImage(tile))
                using (var tint = new System.Drawing.Imaging.ImageAttributes())
                {
                    tint.SetWrapMode(WrapMode.TileFlipXY);
                    graphics.DrawImage(layer.Base,new Rectangle(0,0,width,height),0,layer.Top,1,height,GraphicsUnit.Pixel,tint);
                    tint.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix
                    {
                        Matrix00=0.45f+a.R/255f*0.35f+b.R/255f*0.15f,
                        Matrix11=0.45f+a.G/255f*0.35f+b.G/255f*0.15f,
                        Matrix22=0.45f+a.B/255f*0.35f+b.B/255f*0.15f,
                        Matrix33=0.78f, Matrix44=1f
                    });
                    graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    graphics.DrawImage(art,new Rectangle(0,0,width,height),0,0,art.Width,art.Height,GraphicsUnit.Pixel,tint);
                    using (var cached=Graphics.FromImage(layer.Panorama))
                    {
                        cached.CompositingMode=CompositingMode.SourceCopy;
                        cached.DrawImageUnscaled(tile,0,0);
                        cached.DrawImage(tile,new[]{new Point(width*2,0),new Point(width,0),new Point(width*2,height)},new Rectangle(0,0,width,height),GraphicsUnit.Pixel);
                    }
                }
                if (layer.Top>0)
                {
                    // Unter der Panoramaebene wird das große Basisbild nie gebraucht.
                    var sky=layer.Base.Clone(new Rectangle(0,0,size.Width,layer.Top),System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                    layer.Base.Dispose(); layer.Base=sky;
                }
                return layer;
            }
            catch { layer.Dispose(); throw; }
        }

        private void EnsureBackgroundGradient()
        {
            var layer=GetEnvironmentLayer(_bgTheme);
            _backgroundBaseLayer=layer.Base; _cityBackdrop=layer.Panorama; _cityBackdropTop=layer.Top;
        }

        private void PrepareBackgroundForRun()
        {
            // Begrenzter Cache: acht Theme-Plätze, vor dem Start der Spieluhr.
            for (int theme=0;theme<ThemeCount;theme++) GetEnvironmentLayer(theme);
            EnsureBackgroundGradient();
            EnsureEnvironmentSeam();
        }

        private void EnsureEnvironmentSeam()
        {
            int width=(Math.Min(144,Math.Max(96,ClientSize.Width/12))+7)/8;
            if (_environmentSeam==null || _environmentSeam.Width!=width || _environmentSeam.Height!=ClientSize.Height)
            {
                _environmentSeam?.Dispose();
                _environmentSeam=new Bitmap(width,Math.Max(1,ClientSize.Height),System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                _environmentBlend.SetWrapMode(WrapMode.TileFlipXY);
            }
        }

        private float EnvironmentTransitionProgress()
        {
            if (_bgTheme<=0) return 1f;
            return Clamp((CurrentRunMeters()-_bgTheme*MetersPerTheme)/EnvironmentTransitionMeters,0f,1f);
        }

        private void DrawEnvironmentImage(Graphics graphics,Bitmap image,int x,int y,Rectangle region)
        {
            var crop=Rectangle.Intersect(region,new Rectangle(x,y,image.Width,image.Height));
            if (crop.Width<=0 || crop.Height<=0) return;
            // Crop the source too. In narrow transition strips, asking GDI+ to draw
            // the entire large panorama and clipping afterwards wastes substantial work.
            graphics.DrawImage(image, crop, crop.X-x, crop.Y-y, crop.Width, crop.Height, GraphicsUnit.Pixel);
        }

        private void DrawEnvironmentRegion(Graphics graphics,EnvironmentLayer layer,int theme,Rectangle region)
        {
            region=Rectangle.Intersect(region,ClientRectangle);
            if (region.Width<=0 || region.Height<=0) return;
            var state=graphics.Save();
            graphics.CompositingMode=CompositingMode.SourceCopy;
            DrawEnvironmentImage(graphics,layer.Base,0,0,Rectangle.Intersect(region,new Rectangle(0,0,ClientSize.Width,layer.Top)));
            if (layer.Panorama!=null)
            {
                float parallax=0.16f+((theme%ThemeCount)%3)*0.035f;
                int offset=(int)Math.Floor(RenderCameraX*parallax);
                offset=(offset%layer.Panorama.Width+layer.Panorama.Width)%layer.Panorama.Width;
                for (int x=-offset;x<ClientSize.Width;x+=layer.Panorama.Width)
                    DrawEnvironmentImage(graphics,layer.Panorama,x,layer.Top,region);
            }
            graphics.Restore(state);
        }

        private void DrawEnvironment(Graphics graphics)
        {
            EnsureBackgroundGradient();
            var current=GetEnvironmentLayer(_bgTheme);
            float progress=EnvironmentTransitionProgress();
            if (progress>=1f) { DrawEnvironmentRegion(graphics,current,_bgTheme,ClientRectangle); return; }
            var previous=GetEnvironmentLayer(_bgTheme-1);
            int band=Math.Min(144,Math.Max(96,ClientSize.Width/12));
            float edge=ClientSize.Width+band*0.5f-(ClientSize.Width+band)*progress;
            int left=(int)Math.Floor(edge-band*0.5f),right=left+band;
            // Nur die schmale Naht überblenden; die restlichen Flächen einmal kopieren.
            DrawEnvironmentRegion(graphics,previous,_bgTheme-1,new Rectangle(0,0,Math.Max(0,right),ClientSize.Height));
            DrawEnvironmentRegion(graphics,current,_bgTheme,new Rectangle(Math.Max(0,right),0,Math.Max(0,ClientSize.Width-Math.Max(0,right)),ClientSize.Height));
            EnsureEnvironmentSeam();
            using (var seamGraphics=Graphics.FromImage(_environmentSeam))
            for (int i=0;i<8;i++)
            {
                int x=left+band*i/8, end=left+band*(i+1)/8;
                if (end<=0 || x>=ClientSize.Width) continue;
                seamGraphics.Clear(Color.Transparent);
                seamGraphics.TranslateTransform(-x,0);
                DrawEnvironmentRegion(seamGraphics,current,_bgTheme,new Rectangle(x,0,end-x,ClientSize.Height));
                seamGraphics.ResetTransform();
                _environmentBlendMatrix.Matrix33=(i+0.5f)/8f;
                _environmentBlend.SetColorMatrix(_environmentBlendMatrix);
                // GDI+ wendet die Farbmatrix sonst auf die große Quellgrafik an.
                // Nur diesen wenige Pixel breiten Ausschnitt mit Alpha zeichnen.
                var mode=graphics.CompositingMode;
                graphics.CompositingMode=CompositingMode.SourceOver;
                graphics.DrawImage(_environmentSeam,new Rectangle(x,0,end-x,ClientSize.Height),0,0,end-x,ClientSize.Height,GraphicsUnit.Pixel,_environmentBlend);
                graphics.CompositingMode=mode;
            }
        }

        private void DrawSkylineLayer(Graphics g, Color fill, Color outline, float parallax, float baseY, int step, int seed, int minH, int maxH, int alphaFill, int alphaLine)
        {
            float worldOff = RenderCameraX * parallax;
            int cols = (ClientSize.Width / step) + 6;
            int startCol = (int)Math.Floor(worldOff / step) - 3;

            _bgSkyFillBrush.Color = Color.FromArgb(alphaFill, fill.R, fill.G, fill.B);
            _bgSkyPen.Color = Color.FromArgb(alphaLine, outline.R, outline.G, outline.B);

            for (int i = 0; i < cols; i++)
            {
                int col = startCol + i;
                int h = Hash(col + seed);
                int hh = minH + (Math.Abs(h) % Math.Max(1, (maxH - minH + 1)));

                float x = (col * step) - worldOff;
                float y = baseY - hh;

                float w = step - 4;
                if (w < 6) w = 6;

                g.FillRectangle(_bgSkyFillBrush, x + 2, y, w, hh);
                g.DrawRectangle(_bgSkyPen, x + 2, y, w, hh);
            }

        }

        private void DrawToastAndSummary(Graphics g)
        {
            // Mini-Toast (oben mittig)
            if (_toastTimer > 0f && _achievementPopupQueue.Count == 0 && !string.IsNullOrWhiteSpace(_toastText))
            {
                SizeF sz = g.MeasureString(_toastText, _toastFont);
                float x = (ClientSize.Width - sz.Width) * 0.5f;
                float y = 18f;

                RectangleF bg = new RectangleF(x - 10f, y - 6f, sz.Width + 20f, sz.Height + 12f);
                g.FillRectangle(_toastBgBrush, bg);
                g.DrawString(_toastText, _toastFont, Brushes.White, x, y);
            }

            // Run-Zusammenfassung (kurz nach Run-Ende)
            if (_summaryTimer > 0f)
            {
                string t =
                    $"RUN SUMMARY  |  Meters: {_lastSummary.Meters:0.00}m   Score: {_lastSummary.Score}   Coins: {_lastSummary.Coins}\n" +
                    $"Events: {_lastSummary.EventsSurvived}   Missionen: {_lastSummary.MissionsCompleted}   Penalty: -{_lastSummary.DeathPenaltyTotal}   BestCombo: {_lastSummary.BestCombo}   CP: {_lastSummary.Checkpoints}";

                int textWidth = Math.Max(1, Math.Min(ClientSize.Width - 40, (int)Math.Ceiling(g.MeasureString(t, _summaryFont).Width)));
                using (var format = new StringFormat { Alignment = StringAlignment.Center })
                {
                    float textHeight = g.MeasureString(t, _summaryFont, textWidth, format).Height;
                    float x = (ClientSize.Width - textWidth) * 0.5f;
                    float y = ClientSize.Height - textHeight - 18f;

                    RectangleF bg = new RectangleF(x - 10f, y - 6f, textWidth + 20f, textHeight + 12f);
                    g.FillRectangle(_toastBgBrush, bg);
                    g.DrawString(t, _summaryFont, Brushes.White, new RectangleF(x, y, textWidth, textHeight), format);
                }
            }
        }

        private void DrawBackground(Graphics g)
        {
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;

            GetThemeColors(_bgTheme, out var top, out var bottom, out var gridC, out var fogC, out var neonA, out var neonB);

            DrawEnvironment(g);

            // Sterne (Parallax)
            float wrap = Math.Max(2200f, ClientSize.Width * 3f);

            int starR = 220, starG = 220, starB = 255;
            if ((_bgTheme % ThemeCount) == 6) { starR = 255; starG = 200; starB = 200; }

            for (int i = 0; i < _stars.Count; i++)
            {
                Star s = _stars[i];

                float sx = s.X - (RenderCameraX * s.Parallax);
                sx = (sx % wrap + wrap) % wrap;

                float x1 = sx;
                float x2 = sx - wrap;

                int size = (int)Math.Max(1f, s.Size);

                _bgStarBrush.Color = Color.FromArgb(s.Alpha, starR, starG, starB);
                if (x1 >= -10 && x1 <= ClientSize.Width + 10) g.FillRectangle(_bgStarBrush, x1, s.Y, size, size);
                if (x2 >= -10 && x2 <= ClientSize.Width + 10) g.FillRectangle(_bgStarBrush, x2, s.Y, size, size);
            }

            // Neon Blocks (Pixel Glitches)
            int aA = 105 + (int)(55f * (0.5f + 0.5f * Math.Sin(_bgTime * 1.05f)));
            int aB = 105 + (int)(55f * (0.5f + 0.5f * Math.Sin(_bgTime * 0.95f + 1.4f)));
            int aG = 75 + (int)(45f * (0.5f + 0.5f * Math.Sin(_bgTime * 1.15f + 0.8f)));
            if (aA > 220) aA = 220; if (aB > 220) aB = 220; if (aG > 200) aG = 200;

            _bgNeonBrushA.Color = Color.FromArgb(aA, neonA.R, neonA.G, neonA.B);
            _bgNeonBrushB.Color = Color.FromArgb(aB, neonB.R, neonB.G, neonB.B);
            _bgNeonBrushGrid.Color = Color.FromArgb(aG, gridC.R, gridC.G, gridC.B);

            for (int i = 0; i < _neonBlocks.Count; i++)
            {
                var b = _neonBlocks[i];
                float sx = b.X - (RenderCameraX * b.Parallax);
                sx = (sx % wrap + wrap) % wrap;

                float x1 = sx;
                float x2 = sx - wrap;

                float sz = b.Size;

                Brush use = (b.Type == 0) ? _bgNeonBrushA : (b.Type == 1) ? _bgNeonBrushB : _bgNeonBrushGrid;

                if (x1 >= -20 && x1 <= ClientSize.Width + 20) g.FillRectangle(use, x1, b.Y, sz, sz);
                if (x2 >= -20 && x2 <= ClientSize.Width + 20) g.FillRectangle(use, x2, b.Y, sz, sz);
            }

            // Skyline / Pixel City (2 Layer)
            float horizon = ClientSize.Height - GroundHeight - 14f;
            if (_bgTheme%ThemeCount!=1 && _bgTheme%ThemeCount!=2)
                DrawSkylineLayer(g, Color.Black, neonB, 0.30f, horizon + 6f, 28, 22000 + (_bgTheme % ThemeCount) * 131, 24, 76, 80, 95);

            // Neon Grid (mit Theme Variation)
            int step = 56 + ((_bgTheme % ThemeCount) * 2);
            float xOff = (float)((RenderCameraX * (0.22f + (_bgTheme % ThemeCount) * 0.01f)) % step);
            float yOff = (float)((_bgTime * (28f + (_bgTheme % ThemeCount) * 2f)) % step);

            _bgGridPen.Color = gridC;

            for (float x = -xOff; x < ClientSize.Width; x += step)
                g.DrawLine(_bgGridPen, x, 0, x, ClientSize.Height);

            for (float y = -yOff; y < ClientSize.Height; y += step)
                g.DrawLine(_bgGridPen, 0, y, ClientSize.Width, y);

            g.SmoothingMode = oldMode;
        }
    }
}
