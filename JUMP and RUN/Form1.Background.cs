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
                top = Color.FromArgb(255, 0, 10, 28);
                bottom = Color.FromArgb(255, 0, 0, 0);
                grid = Color.FromArgb(34, 255, 0, 180);
                fog = Color.FromArgb(16, 0, 220, 255);
                neonA = Color.FromArgb(255, 120, 0, 255);
                neonB = Color.FromArgb(255, 0, 255, 120);
            }
            else if (t == 2)
            {
                top = Color.FromArgb(255, 18, 0, 12);
                bottom = Color.FromArgb(255, 0, 0, 0);
                grid = Color.FromArgb(34, 255, 120, 0);
                fog = Color.FromArgb(16, 255, 0, 90);
                neonA = Color.FromArgb(255, 255, 120, 0);
                neonB = Color.FromArgb(255, 0, 200, 255);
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

        private void EnsureBackgroundGradient(Color top, Color bottom)
        {
            int w = Math.Max(1, ClientSize.Width);
            int h = Math.Max(1, ClientSize.Height);

            bool needNew =
                _bgGradientBrush == null ||
                _bgGradientTheme != _bgTheme ||
                _bgGradientW != w ||
                _bgGradientH != h ||
                _bgGradientTop != top ||
                _bgGradientBottom != bottom;

            if (!needNew)
                return;

            try { _bgGradientBrush?.Dispose(); } catch { }

            _bgGradientBrush = new LinearGradientBrush(
                new Rectangle(0, 0, w, h),
                top,
                bottom,
                LinearGradientMode.Vertical);

            _bgGradientTheme = _bgTheme;
            _bgGradientW = w;
            _bgGradientH = h;
            _bgGradientTop = top;
            _bgGradientBottom = bottom;
        }

        private void DrawSkylineLayer(Graphics g, Color fill, Color outline, float parallax, float baseY, int step, int seed, int minH, int maxH, int alphaFill, int alphaLine)
        {
            float worldOff = cameraX * parallax;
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

            EnsureBackgroundGradient(top, bottom);
            if (_bgGradientBrush != null)
                g.FillRectangle(_bgGradientBrush, 0, 0, ClientSize.Width, ClientSize.Height);

            // leichte Glow-Fog Streifen
            for (int y = 0; y < ClientSize.Height; y += 34)
            {
                int a = fogC.A + (int)(12f * (0.5f + 0.5f * Math.Sin(_bgTime * 0.75f + y * 0.08f)));
                if (a < 0) a = 0; if (a > 52) a = 52;

                _bgFogBrush.Color = Color.FromArgb(a, fogC.R, fogC.G, fogC.B);
                g.FillRectangle(_bgFogBrush, 0, y, ClientSize.Width, 18);
            }

            // Sterne (Parallax)
            float wrap = Math.Max(2200f, ClientSize.Width * 3f);

            int starR = 220, starG = 220, starB = 255;
            if ((_bgTheme % ThemeCount) == 6) { starR = 255; starG = 200; starB = 200; }

            for (int i = 0; i < _stars.Count; i++)
            {
                Star s = _stars[i];

                float sx = s.X - (cameraX * s.Parallax);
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
                float sx = b.X - (cameraX * b.Parallax);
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
            DrawSkylineLayer(g, Color.Black, neonA, 0.18f, horizon, 34, 12000 + (_bgTheme % ThemeCount) * 77, 26, 90, 60, 90);
            DrawSkylineLayer(g, Color.Black, neonB, 0.30f, horizon + 6f, 22, 22000 + (_bgTheme % ThemeCount) * 131, 34, 140, 95, 120);

            // Scanlines (Pixel Look)

            for (int y = 0; y < ClientSize.Height; y += 4)
                g.FillRectangle(_bgScanlineBrush, 0, y, ClientSize.Width, 1);

            // Neon Grid (mit Theme Variation)
            int step = 56 + ((_bgTheme % ThemeCount) * 2);
            float xOff = (float)((cameraX * (0.22f + (_bgTheme % ThemeCount) * 0.01f)) % step);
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
