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
        private float HudScale => Math.Min(1f, Math.Min(ClientSize.Width / 900f, ClientSize.Height / 500f));
        private SizeF HudViewport => new SizeF(ClientSize.Width / Math.Max(0.01f, HudScale), ClientSize.Height / Math.Max(0.01f, HudScale));
        private bool CompactHud => HudViewport.Width < 1360f || HudViewport.Height < 700f;
        private float MainHudMaxWidth => HudViewport.Width - 360f - HudEdgeSafeMargin - 24f;

private void DrawGround(Graphics g)
        {
            float groundTop = ClientSize.Height - GroundHeight;

            g.FillRectangle(Brushes.DarkRed, 0, groundTop, ClientSize.Width, GroundHeight);

            g.FillRectangle(_lavaSurfaceGlowBrush, 0, groundTop - 10f, ClientSize.Width, 16f);

            int px = 6;
            for (int x = -px; x < ClientSize.Width + px; x += px)
            {
                float wx = RenderCameraX + x;
                float wave =
                    (float)Math.Sin(wx * 0.045f + _lavaTime * 6.0f) * 3.0f +
                    (float)Math.Sin(wx * 0.11f + _lavaTime * 3.0f) * 1.4f;

                float y = groundTop + 2f + wave;

                g.FillRectangle(_lavaWaveBrush, x, y, px, 4);
            }

            for (int x = 10; x < ClientSize.Width; x += 34)
            {
                float wx = RenderCameraX + x;
                float bob = (float)Math.Sin(_lavaTime * 2.2f + wx * 0.06f) * 6f;
                float by = groundTop + 18f + bob;

                int r = 6 + (int)(3f * (0.5f + 0.5f * Math.Sin(_lavaTime * 1.6f + wx * 0.03f)));
                g.FillEllipse(_lavaBubbleBrush, x, by, r, r);
            }
        }

        private void DrawParticles(Graphics g)
        {
            // Hier kann einiges zusammenkommen – deshalb benutzen wir einen Brush und ändern nur die Farbe.
            for (int i = 0; i < _particles.Count; i++)
            {
                var p = _particles[i];

                int a = (int)(Clamp(p.Life / 0.85f, 0f, 1f) * 255f);
                _particleBrush.Color = Color.FromArgb(a, p.Color);

                float sx = p.X - RenderCameraX;
                g.FillEllipse(_particleBrush, sx, p.Y, p.Size, p.Size);
            }
        }

        private void DrawFireballs(Graphics g)
        {
            // Fireballs werden oft gespawnt -> keine Brushes pro Ball erzeugen
            for (int i = 0; i < _fireballs.Count; i++)
            {
                var f = _fireballs[i];

                float sx = f.X - RenderCameraX;
                float t = Clamp(f.Life / 1.65f, 0f, 1f);

                int aOuter = (int)(220 * t);
                int aMid = (int)(200 * t);
                int aCore = (int)(240 * t);

                float s = f.Size;

                _fireballOuterBrush.Color = Color.FromArgb(aOuter, 255, 40, 0);
                g.FillEllipse(_fireballOuterBrush, sx - s * 0.90f, f.Y - s * 0.90f, s * 1.8f, s * 1.8f);

                _fireballMidBrush.Color = Color.FromArgb(aMid, 255, 120, 0);
                g.FillEllipse(_fireballMidBrush, sx - s * 0.60f, f.Y - s * 0.60f, s * 1.2f, s * 1.2f);

                _fireballCoreBrush.Color = Color.FromArgb(aCore, 255, 230, 120);
                g.FillEllipse(_fireballCoreBrush, sx - s * 0.25f, f.Y - s * 0.25f, s * 0.5f, s * 0.5f);
            }
        }

        private void Form1_Paint(object sender, PaintEventArgs e)
        {
            DrawBackground(e.Graphics);
            DrawGround(e.Graphics);

            // Static platforms (ohne Boden-Element)
            for (int i = 1; i < _platforms.Count; i++)
            {
                RectangleF p = _platforms[i];
                // Ice-Plattformen leicht blau einfärben
                if (IsIcePlatform(p))
                    e.Graphics.FillRectangle(_iceBrush, p.X - RenderCameraX, p.Y, p.Width, p.Height);
                else
                    e.Graphics.FillRectangle(_platformBrush, p.X - RenderCameraX, p.Y, p.Width, p.Height);
            }

            // Upper Route (Risk/Reward)
            for (int i = 0; i < _topPlatforms.Count; i++)
            {
                RectangleF p = _topPlatforms[i];
                e.Graphics.FillRectangle(_topPlatformBrush, p.X - RenderCameraX, p.Y, p.Width, p.Height);
                e.Graphics.DrawRectangle(Pens.Black, p.X - RenderCameraX, p.Y, p.Width, p.Height);
            }

            for (int i = 0; i < _topBonuses.Count; i++)
            {
                var b = _topBonuses[i];
                float x = b.Rect.X - RenderCameraX;

                e.Graphics.FillEllipse(_topBonusBrush, x, b.Rect.Y, b.Rect.Width, b.Rect.Height);
                e.Graphics.DrawEllipse(Pens.Black, x, b.Rect.Y, b.Rect.Width, b.Rect.Height);

                string label = "B";
                if (b.Perk == TopBonusPerk.Magnet) label = "M";
                else if (b.Perk == TopBonusPerk.ScoreX2) label = "x2";
                else if (b.Perk == TopBonusPerk.Shield) label = "S";
                SizeF sz = e.Graphics.MeasureString(label, _pickupFont);
                e.Graphics.DrawString(label, _pickupFont, Brushes.Black,
                    x + b.Rect.Width * 0.5f - sz.Width * 0.5f,
                    b.Rect.Y + b.Rect.Height * 0.5f - sz.Height * 0.5f);
            }

            // Falling platforms
            for (int i = 0; i < _fallingPlatforms.Count; i++)
            {
                RectangleF p = _fallingPlatforms[i].Rect;
                e.Graphics.FillRectangle(_fallBrush, p.X - RenderCameraX, p.Y, p.Width, p.Height);
                e.Graphics.DrawRectangle(Pens.Black, p.X - RenderCameraX, p.Y, p.Width, p.Height);
            }

            // Moving platforms
            for (int i = 0; i < _movingPlatforms.Count; i++)
            {
                RectangleF p = _movingPlatforms[i].Rect;
                e.Graphics.FillRectangle(_moveBrush, p.X - RenderCameraX, p.Y, p.Width, p.Height);
                e.Graphics.DrawRectangle(Pens.Black, p.X - RenderCameraX, p.Y, p.Width, p.Height);
            }

            // Pads
            for (int i = 0; i < _pads.Count; i++)
            {
                RectangleF p = _pads[i].Rect;
                float x = p.X - RenderCameraX;

                e.Graphics.FillRectangle(Brushes.Cyan, x, p.Y, p.Width, p.Height);
                e.Graphics.DrawRectangle(Pens.Black, x, p.Y, p.Width, p.Height);

                PointF a1 = new PointF(x + p.Width / 2f, p.Y - 10f);
                PointF a2 = new PointF(x + p.Width / 2f - 8f, p.Y);
                PointF a3 = new PointF(x + p.Width / 2f + 8f, p.Y);

                _tri3[0] = a1;
                _tri3[1] = a2;
                _tri3[2] = a3;
                e.Graphics.FillPolygon(Brushes.Cyan, _tri3);
            }

            // Hazards
            for (int i = 0; i < _hazards.Count; i++)
            {
                var h = _hazards[i];
                RectangleF r = h.Rect;
                float x = r.X - RenderCameraX;

                if (h.Kind == HazardKind.Spikes)
                {
                    PointF p1 = new PointF(x, r.Y + r.Height);
                    PointF p2 = new PointF(x + r.Width / 2f, r.Y);
                    PointF p3 = new PointF(x + r.Width, r.Y + r.Height);

                    _tri3[0] = p1;
                    _tri3[1] = p2;
                    _tri3[2] = p3;
                    e.Graphics.FillPolygon(Brushes.OrangeRed, _tri3);
                }
                else if (h.Kind == HazardKind.CeilingSpikes)
                {
                    // Spitze zeigt nach unten
                    PointF p1 = new PointF(x, r.Y);
                    PointF p2 = new PointF(x + r.Width / 2f, r.Y + r.Height);
                    PointF p3 = new PointF(x + r.Width, r.Y);

                    _tri3[0] = p1;
                    _tri3[1] = p2;
                    _tri3[2] = p3;
                    e.Graphics.FillPolygon(Brushes.OrangeRed, _tri3);
                }
                else if (h.Kind == HazardKind.DropSpike)
                {
                    // Drop-Spike: farblich etwas anders, damit man es sofort checkt
                    PointF p1 = new PointF(x, r.Y);
                    PointF p2 = new PointF(x + r.Width / 2f, r.Y + r.Height);
                    PointF p3 = new PointF(x + r.Width, r.Y);

                    _tri3[0] = p1;
                    _tri3[1] = p2;
                    _tri3[2] = p3;
                    e.Graphics.FillPolygon(Brushes.DeepSkyBlue, _tri3);

                    // kleine "Aufhängung" (nur optisch)
                    e.Graphics.DrawLine(Pens.Black, x + r.Width / 2f, r.Y - 8f, x + r.Width / 2f, r.Y);
                }
                else if (h.Kind == HazardKind.Saw)
                {
                    e.Graphics.FillEllipse(Brushes.Silver, x, r.Y, r.Width, r.Height);
                    e.Graphics.DrawEllipse(Pens.Black, x, r.Y, r.Width, r.Height);

                    float inner = r.Width * 0.45f;
                    e.Graphics.FillEllipse(Brushes.Gray, x + (r.Width - inner) / 2f, r.Y + (r.Height - inner) / 2f, inner, inner);
                }
                else
                {
                    e.Graphics.FillRectangle(Brushes.MediumPurple, x, r.Y, r.Width, r.Height);
                    e.Graphics.DrawRectangle(Pens.Black, x, r.Y, r.Width, r.Height);
                }
            }

            // Lasers
            for (int i = 0; i < _lasers.Count; i++)
            {
                var l = _lasers[i];
                float x = l.Rect.X - RenderCameraX;

                if (l.IsOn)
                {
                    e.Graphics.FillRectangle(Brushes.Red, x, l.Rect.Y, l.Rect.Width, l.Rect.Height);
                    e.Graphics.DrawRectangle(Pens.White, x, l.Rect.Y, l.Rect.Width, l.Rect.Height);
                }
                else
                {
                    e.Graphics.FillRectangle(_laserOffBrush, x, l.Rect.Y, l.Rect.Width, l.Rect.Height);
                }
            }

            // Stompers
            for (int i = 0; i < _stompers.Count; i++)
                DrawStomper(e.Graphics,_stompers[i]);

            // Coins
            for (int i = 0; i < _coins.Count; i++)
            {
                RectangleF c = _coins[i].Rect;
                e.Graphics.FillEllipse(Brushes.Gold, c.X - RenderCameraX, c.Y, c.Width, c.Height);
                e.Graphics.DrawEllipse(Pens.Black, c.X - RenderCameraX, c.Y, c.Width, c.Height);
            }

            // PowerUps
            for (int i = 0; i < _powerups.Count; i++)
            {
                var p = _powerups[i];
                float x = p.Rect.X - RenderCameraX;

                Brush b;
                string label;

                if (p.Kind == PowerUpKind.Shield) { b = _shieldBrush; label = "S"; }
                else if (p.Kind == PowerUpKind.Magnet) { b = _magnetBrush; label = "M"; }
                else { b = _x2Brush; label = "x2"; }

                e.Graphics.FillEllipse(b, x, p.Rect.Y, p.Rect.Width, p.Rect.Height);
                e.Graphics.DrawEllipse(Pens.Black, x, p.Rect.Y, p.Rect.Width, p.Rect.Height);

                SizeF sz = e.Graphics.MeasureString(label, _pickupFont);
                e.Graphics.DrawString(label, _pickupFont, Brushes.Black,
                    x + p.Rect.Width * 0.5f - sz.Width * 0.5f,
                    p.Rect.Y + p.Rect.Height * 0.5f - sz.Height * 0.5f);
            }

            // Checkpoints
            for (int i = 0; i < _checkpoints.Count; i++)
            {
                RectangleF c = _checkpoints[i].Rect;
                float cx = c.X - RenderCameraX;

                Brush b = (_checkpoints[i].Id == _activeCheckpointId) ? Brushes.Lime : Brushes.Yellow;

                e.Graphics.FillRectangle(b, cx + c.Width / 2f - 3f, c.Y, 6f, c.Height);

                PointF f1 = new PointF(cx + c.Width / 2f, c.Y + 12f);
                PointF f2 = new PointF(cx + c.Width / 2f + 34f, c.Y + 22f);
                PointF f3 = new PointF(cx + c.Width / 2f, c.Y + 32f);

                _tri3[0] = f1;
                _tri3[1] = f2;
                _tri3[2] = f3;
                e.Graphics.FillPolygon(b, _tri3);

                e.Graphics.FillEllipse(b, cx + c.Width / 2f - 9f, c.Y + c.Height - 12f, 18f, 18f);

                e.Graphics.DrawString("CP", _cpFont, Brushes.Black, cx + c.Width / 2f - 10f, c.Y + c.Height - 18f);
            }

            // Feuerbälle (nur Optik)
            DrawFireballs(e.Graphics);

            DrawParticles(e.Graphics);

            // Player
            DrawPlayerWithCosmetics(e.Graphics);

            DrawGameplayHud(e.Graphics);
            DrawToastAndSummary(e.Graphics);
            DrawAchievementPopups(e.Graphics);
        }

        private void DrawGameplayHud(Graphics g)
        {
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;

            var saved = g.Save();
            try
            {
                float scale = HudScale;
                g.ScaleTransform(scale, scale);
                DrawMainHud(g);
                DrawEventStatusWidget(g);
                DrawMissionStatusWidget(g);
                DrawPowerUpStatusWidget(g);
                DrawDashWidget(g);
            }
            finally
            {
                g.Restore(saved);
            }
        }

        private void DrawStomper(Graphics g,Stomper stomper)
        {
            RectangleF body=stomper.Rect;
            float x=body.Left-RenderCameraX;
            if(x+body.Width<0 || x>ClientSize.Width) return;
            bool raised=stomper.State==StomperState.UpWait;
            float progress=Clamp(stomper.Timer/Math.Max(0.001f,stomper.UpWait),0f,1f);
            bool warning=raised && stomper.UpWait-stomper.Timer<=Math.Min(0.24f,stomper.UpWait*0.4f);
            Brush lamp=raised ? warning ? Brushes.Gold : Brushes.Cyan : Brushes.OrangeRed;
            float top=stomper.UpRect.Top;
            // Feste Aufnahme und Kolben zeigen den tatsächlichen Bewegungsweg.
            g.FillRectangle(Brushes.SlateGray,x-3,top-10,body.Width+6,7);
            g.DrawRectangle(Pens.Black,x-3,top-10,body.Width+6,7);
            g.DrawLine(Pens.DimGray,x+8,top-3,x+8,body.Top);
            g.DrawLine(Pens.DimGray,x+body.Width-8,top-3,x+body.Width-8,body.Top);
            g.FillRectangle(Brushes.DarkSlateGray,x,body.Top,body.Width,body.Height);
            g.FillRectangle(Brushes.SlateGray,x+3,body.Top+3,body.Width-6,body.Height-10);
            g.DrawRectangle(Pens.Black,x,body.Top,body.Width,body.Height);
            g.FillRectangle(lamp,x+5,body.Top+8,body.Width-10,5);
            // Der Balken füllt sich bis zum nächsten Fall; kein Blinken oder Hinweistext.
            g.FillRectangle(Brushes.Black,x+5,body.Top+17,body.Width-10,4);
            if(raised) g.FillRectangle(lamp,x+5,body.Top+17,(body.Width-10)*progress,4);
            g.FillRectangle(Brushes.Black,x+2,body.Bottom-7,body.Width-4,5);
            for(float stripe=x+3;stripe<x+body.Width-4;stripe+=10)
                g.FillRectangle(Brushes.Goldenrod,stripe,body.Bottom-7,5,5);
            if(warning || !raised)
            {
                float landing=stomper.DownRect.Bottom-3;
                g.DrawLine(warning?Pens.Goldenrod:Pens.OrangeRed,x,landing,x+body.Width,landing);
                for(int i=0;i<3;i++)
                {
                    float cx=x+6+i*(body.Width-12)/2;
                    _tri3[0]=new PointF(cx-3,landing-8);
                    _tri3[1]=new PointF(cx+3,landing-8);
                    _tri3[2]=new PointF(cx,landing-4);
                    g.FillPolygon(lamp,_tri3);
                }
            }
        }

        private void DrawMainHud(Graphics g)
        {
            float meters = CurrentRunMeters();
            string name = string.IsNullOrWhiteSpace(AppSettings.PlayerName) ? "Spieler" : AppSettings.PlayerName;

            // HUD-Lines sammeln (damit Box automatisch passt)
            _hudLines.Clear();
            var lines = _hudLines;
            if (CompactHud)
            {
                lines.Add(($"{meters:0.0}m | Stufe {_difficultyTier + 1}" + (AutoRunner ? " | Hardcore" : ""), Brushes.Cyan));
                lines.Add(($"Score: {score} | Coins: {coinsCollected}", Brushes.Yellow));
                lines.Add(($"CP: {checkpointsReached} | Tode: {deaths} | Events: {_eventsSurvivedThisRun}", Brushes.Lime));
            }
            else
            {
                lines.Add(("Spieler: " + name, Brushes.BlueViolet));
                lines.Add(("Checkpoints: " + checkpointsReached, Brushes.Lime));
                lines.Add(($"Meters: {meters:0.00}m | Stufe {_difficultyTier + 1}" + (AutoRunner ? " | Hardcore" : ""), Brushes.Yellow));
                lines.Add(($"Score: {score}   Coins: {coinsCollected} (+{CoinExtraScore})   Tode: {deaths}", Brushes.Yellow));
                lines.Add(("Bank-Coins: " + AppSettings.TotalCoins, Brushes.Silver));
                lines.Add(("Events geschafft: " + _eventsSurvivedThisRun, Brushes.Cyan));
                lines.Add(($"Tod-Strafe gesamt: -{_deathPenaltyApplied} | Nächster Tod: -{Math.Min((long)score,CalcDeathPenaltyThisDeath(deaths + 1))}", _neonRedBrush));
                lines.Add(("BESTENLISTE (Top 3):", Brushes.Orange));

                int show = Math.Min(3, _bestRuns.Count);
                for (int i = 0; i < show; i++)
                {
                    var r = _bestRuns[i];
                    lines.Add(($"{i + 1,2}. {TrimName(r.Name, 12),-12}  {r.Score,6}  ({r.Meters:0.00}m)", Brushes.Orange));
                }
                if (show == 0)
                    lines.Add(("Noch keine Runs gespeichert.", Brushes.Orange));
            }

            if (invulnTimer > 0f)
                lines.Add(("Respawn-Schutz: " + invulnTimer.ToString("0.0") + "s", Brushes.Cyan));

            // Box-Größe berechnen (sehr dezent, aber sauber lesbar)
            float paddingX = 12f;
            float paddingY = 10f;
            float lineGap = 2f;

            float lineH = _hudFont.GetHeight(g);

            float maxW = 0f;
            for (int i = 0; i < lines.Count; i++)
                maxW = Math.Max(maxW, g.MeasureString(lines[i].Text, _hudFont).Width);

            float boxW = Math.Min(MainHudMaxWidth, maxW + paddingX * 2f);
            float boxH = (lines.Count * lineH) + ((lines.Count - 1) * lineGap) + paddingY * 2f;

            float boxX = 8f;
            float boxY = 8f;

            var boxRect = new RectangleF(boxX, boxY, boxW, boxH);
            var actor = new RectangleF(RenderPlayerX - RenderCameraX, RenderPlayerY, playerW, playerH);
            if (boxRect.IntersectsWith(actor)) return;
            var shadowRect = new RectangleF(boxX + 2f, boxY + 2f, boxW, boxH);

            var oldSmooth = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (var shadowPath = CreateRoundedRectPath(shadowRect, 10f))
            using (var boxPath = CreateRoundedRectPath(boxRect, 10f))
            {
                // leichter Schatten
                g.FillPath(_hudShadowBrush, shadowPath);

                // Hauptbox (sehr transparent, damit es nicht ablenkt)
                g.FillPath(_hudBoxBrush, boxPath);

                // dezenter Rand
                g.DrawPath(_hudBorderPen, boxPath);
            }

            g.SmoothingMode = oldSmooth;

            // Text in die Box zeichnen
            float tx = boxRect.X + paddingX;
            float ty = boxRect.Y + paddingY;

            using (var format = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
            {
                for (int i = 0; i < lines.Count; i++)
                {
                    g.DrawString(lines[i].Text, _hudFont, lines[i].Brush,
                        new RectangleF(tx, ty, boxW - paddingX * 2f, lineH + 2f), format);
                    ty += lineH + lineGap;
                }
            }
        }

        private const float HudEdgeSafeMargin = 24f;
        private const float DashWidgetWidth = 132f;
        private const float DashWidgetHeight = 62f;
        private const float PowerUpWidgetWidth = 204f;

        private RectangleF DashWidgetRect()
        {
            float x = HudEdgeSafeMargin;
            float y = HudViewport.Height - DashWidgetHeight - HudEdgeSafeMargin;

            if (y < 100f)
                y = HudViewport.Height - DashWidgetHeight - 12f;

            return new RectangleF(x, y, DashWidgetWidth, DashWidgetHeight);
        }

        private RectangleF DashKeyBadgeRect(Graphics g)
        {
            if (_dashKeySizeCache.Width <= 0.1f)
                _dashKeySizeCache = g.MeasureString("SHIFT", _dashUiKeyFont);

            RectangleF button = DashWidgetRect();
            float height = _dashKeySizeCache.Height + 6f;
            return new RectangleF(button.X, button.Y - height - 6f, _dashKeySizeCache.Width + 16f, height);
        }

        private void DrawPowerUpStatusWidget(Graphics g)
        {
            if (!_shieldActive && _magnetTimer <= 0f && _scoreX2Timer <= 0f)
                return;

            float rowH = 24f;
            int rows = 0;
            if (_shieldActive) rows++;
            if (_magnetTimer > 0f) rows++;
            if (_scoreX2Timer > 0f) rows++;

            float h = 26f + rows * rowH + 10f;
            float x = HudEdgeSafeMargin;
            float y = DashKeyBadgeRect(g).Top - h - 14f;

            RectangleF rect = new RectangleF(x, y, PowerUpWidgetWidth, h);

            var oldSmooth = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (var path = CreateRoundedRectPath(rect, 12f))
            using (var fill = new SolidBrush(Color.FromArgb(135, 0, 0, 0)))
            using (var border = new Pen(Color.FromArgb(185, 0, 255, 255), 1.5f))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }

            g.DrawString("AKTIVE POWERUPS", _dashUiKeyFont, _dashUiCyanBrush, rect.X + 12f, rect.Y + 8f);

            float yy = rect.Y + 31f;
            if (_shieldActive)
            {
                DrawPowerUpStatusRow(g, rect.X + 12f, yy, _shieldBrush, "SHIELD", "1 Hit frei");
                yy += rowH;
            }

            if (_magnetTimer > 0f)
            {
                DrawPowerUpStatusRow(g, rect.X + 12f, yy, _magnetBrush, "MAGNET", _magnetTimer.ToString("0.0") + "s");
                yy += rowH;
            }

            if (_scoreX2Timer > 0f)
                DrawPowerUpStatusRow(g, rect.X + 12f, yy, _x2Brush, "SCORE x2", _scoreX2Timer.ToString("0.0") + "s");

            g.SmoothingMode = oldSmooth;
        }

        private void DrawPowerUpStatusRow(Graphics g, float x, float y, Brush markerBrush, string name, string value)
        {
            g.FillEllipse(markerBrush, x, y + 5f, 10f, 10f);
            g.DrawString(name, _dashUiCdFont, _dashUiTextBrush, x + 18f, y);

            SizeF valueSize = g.MeasureString(value, _dashUiCdFont);
            g.DrawString(value, _dashUiCdFont, markerBrush, x + 178f - valueSize.Width, y);
        }

        private string EventName(RunEventKind kind)
        {
            if (kind == RunEventKind.LaserPhase) return "Laser";
            if (kind == RunEventKind.StomperPhase) return "Stomper";
            if (kind == RunEventKind.Wind) return "Wind";
            return "-";
        }

        private string EventTitle(RunEventKind kind)
        {
            if (kind == RunEventKind.LaserPhase) return "LASER-PHASE";
            if (kind == RunEventKind.StomperPhase) return "STOMPER-PHASE";
            if (kind == RunEventKind.Wind) return "WIND-PHASE";
            return "EVENT";
        }

        private string EventHint(RunEventKind kind)
        {
            if (kind == RunEventKind.LaserPhase) return "Laser kommen gehäuft";
            if (kind == RunEventKind.StomperPhase) return "Stampfer kommen gehäuft";
            if (kind == RunEventKind.Wind) return _windVel < 0f ? "Wind drückt nach links" : "Wind drückt nach rechts";
            return "";
        }

        private void DrawEventStatusWidget(Graphics g)
        {
            if (_activeEvent == RunEventKind.None || _eventTimer <= 0f)
                return;

            float w = 360f;
            float h = 66f;
            float x = HudViewport.Width - w - HudEdgeSafeMargin;
            float y = HudEdgeSafeMargin;

            if (x < HudEdgeSafeMargin)
                x = HudEdgeSafeMargin;

            RectangleF rect = new RectangleF(x, y, w, h);

            var oldSmooth = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (var path = CreateRoundedRectPath(rect, 14f))
            using (var fill = new SolidBrush(Color.FromArgb(150, 2, 20, 28)))
            using (var border = new Pen(Color.FromArgb(220, 0, 235, 255), 2f))
            using (var glow = new Pen(Color.FromArgb(70, 0, 235, 255), 7f))
            {
                g.DrawPath(glow, path);
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }

            g.DrawString("EVENT AKTIV", _dashUiKeyFont, _dashUiCyanBrush, rect.X + 14f, rect.Y + 8f);
            g.DrawString(EventTitle(_activeEvent), _dashUiFont, Brushes.White, rect.X + 14f, rect.Y + 27f);

            string time = _eventTimer.ToString("0.0") + "s";
            SizeF timeSize = g.MeasureString(time, _dashUiFont);
            g.DrawString(time, _dashUiFont, _dashUiCyanBrush, rect.Right - timeSize.Width - 14f, rect.Y + 27f);

            string hint = EventHint(_activeEvent);
            SizeF hintSize = g.MeasureString(hint, _dashUiCdFont);
            g.DrawString(hint, _dashUiCdFont, Brushes.Gainsboro, rect.Right - hintSize.Width - 14f, rect.Y + 8f);

            float progress = Clamp(_eventTimer / EventDuration, 0f, 1f);
            RectangleF barBack = new RectangleF(rect.X + 14f, rect.Bottom - 12f, rect.Width - 28f, 5f);
            RectangleF bar = new RectangleF(barBack.X, barBack.Y, barBack.Width * progress, barBack.Height);

            using (var back = new SolidBrush(Color.FromArgb(110, 35, 35, 35)))
            using (var fore = new SolidBrush(Color.FromArgb(230, 0, 235, 255)))
            {
                g.FillRectangle(back, barBack);
                g.FillRectangle(fore, bar);
            }

            g.SmoothingMode = oldSmooth;
        }

        private void DrawDashWidget(Graphics g)
        {
            // Mobile-Style Anzeige: unten links ein "DASH" Button + Cooldown Bar.
            // Ist nur HUD (keine Klicks), aber man checkt sofort: Taste + Status.

            RectangleF btn = DashWidgetRect();

            bool dashActive = _dashTimer > 0f;
            bool cooling = _dashCooldown > 0f;
            bool ready = !dashActive && !cooling;

            // Key Label (Badge über dem Button)
            string key = "SHIFT";
            RectangleF keyRect = DashKeyBadgeRect(g);
            SizeF keySz = _dashKeySizeCache;

            var oldSmooth = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (var keyPath = CreateRoundedRectPath(keyRect, 8f))
            {
                g.FillPath(_dashUiFillBrush, keyPath);
                g.DrawPath(_dashUiBorderPen, keyPath);
            }

            g.DrawString(key, _dashUiKeyFont, _dashUiCyanBrush,
                keyRect.X + (keyRect.Width - keySz.Width) * 0.5f,
                keyRect.Y + (keyRect.Height - keySz.Height) * 0.5f);

            // Button
            using (var path = CreateRoundedRectPath(btn, 12f))
            {
                g.FillPath(ready ? _dashUiFillReadyBrush : _dashUiFillBrush, path);
                g.DrawPath(ready ? _dashUiBorderReadyPen : _dashUiBorderPen, path);
            }

            // Icon: kleine "Speed" Pfeile links
            float iconX = btn.X + 14f;
            float iconY = btn.Y + 18f;
            float iconW = 28f;
            float iconH = 26f;

            var p1 = new PointF(iconX, iconY + iconH * 0.2f);
            var p2 = new PointF(iconX + iconW * 0.65f, iconY + iconH * 0.5f);
            var p3 = new PointF(iconX, iconY + iconH * 0.8f);

            g.DrawLine(_dashUiIconPen, p1, p2);
            g.DrawLine(_dashUiIconPen, p2, p3);

            // kleine "Speed Lines" davor
            g.DrawLine(_dashUiIconPen, iconX - 6f, iconY + iconH * 0.35f, iconX + 2f, iconY + iconH * 0.35f);
            g.DrawLine(_dashUiIconPen, iconX - 8f, iconY + iconH * 0.65f, iconX + 0f, iconY + iconH * 0.65f);

            // Text
            string label = "DASH";
            if (_dashLabelSizeCache.Width <= 0.1f)
                _dashLabelSizeCache = g.MeasureString(label, _dashUiFont);

            SizeF textSz = _dashLabelSizeCache;
            float textX = btn.X + 52f;
            float textY = btn.Y + (btn.Height - textSz.Height) * 0.5f - 2f;

            g.DrawString(label, _dashUiFont, _dashUiTextBrush, textX, textY);

            // Cooldown Bar (oben im Button)
            var barRect = new RectangleF(btn.X + 10f, btn.Y + 8f, btn.Width - 20f, 6f);
            g.FillRectangle(_dashUiBarBackBrush, barRect);

            float t = 1f;
            if (cooling)
                t = 1f - Clamp(_dashCooldown / DashCooldownTime, 0f, 1f);

            var fillRect = new RectangleF(barRect.X, barRect.Y, barRect.Width * t, barRect.Height);
            g.FillRectangle(_dashUiBarFillBrush, fillRect);

            // CD Text (nur wenn wirklich im Cooldown)
            if (cooling)
            {
                string cd = $"{_dashCooldown:0.0}s";
                SizeF cdSz = g.MeasureString(cd, _dashUiCdFont);
                g.DrawString(cd, _dashUiCdFont, _dashUiCyanBrush,
                    btn.Right - cdSz.Width - 10f,
                    btn.Y + btn.Height - cdSz.Height - 10f);

                using (var overlayPath = CreateRoundedRectPath(btn, 12f))
                {
                    g.FillPath(_dashUiOverlayBrush, overlayPath);
                    g.DrawPath(_dashUiBorderPen, overlayPath);
                }

                // Text/Icon nochmal drüber, damit es nicht "weggewaschen" wirkt
                g.DrawLine(_dashUiIconPen, p1, p2);
                g.DrawLine(_dashUiIconPen, p2, p3);
                g.DrawLine(_dashUiIconPen, iconX - 6f, iconY + iconH * 0.35f, iconX + 2f, iconY + iconH * 0.35f);
                g.DrawLine(_dashUiIconPen, iconX - 8f, iconY + iconH * 0.65f, iconX + 0f, iconY + iconH * 0.65f);
                g.DrawString(label, _dashUiFont, _dashUiTextBrush, textX, textY);
                g.DrawString(cd, _dashUiCdFont, _dashUiCyanBrush,
                    btn.Right - cdSz.Width - 10f,
                    btn.Y + btn.Height - cdSz.Height - 10f);
            }

            g.SmoothingMode = oldSmooth;
        }
    }
}
