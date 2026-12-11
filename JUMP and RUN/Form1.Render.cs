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
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Die vorbereitete Kulisse und der Boden decken das gesamte Bild ab.
            // Die zusätzliche Vollflächenlöschung von WinForms ist redundant.
        }
        private float HudScale => Math.Min(1f, Math.Min(ClientSize.Width / 900f, ClientSize.Height / 500f));
        private SizeF HudViewport => new SizeF(ClientSize.Width / Math.Max(0.01f, HudScale), ClientSize.Height / Math.Max(0.01f, HudScale));
        private float MainHudMaxWidth => Math.Min(HudViewport.Width - 360f - HudEdgeSafeMargin - 24f,
            EventBannerVisible ? EventBannerRect().Left - 20f : float.MaxValue);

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
                float sx = p.X - RenderCameraX;
                if (sx + p.Size < 0 || sx > ClientSize.Width || p.Y + p.Size < 0 || p.Y > ClientSize.Height) continue;

                int a = (int)(Clamp(p.Life / 0.85f, 0f, 1f) * 255f);
                _particleBrush.Color = Color.FromArgb(a, p.Color);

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
                if (sx + f.Size < 0 || sx - f.Size > ClientSize.Width || f.Y + f.Size < 0 || f.Y - f.Size > ClientSize.Height) continue;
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
                DrawPlatform(e.Graphics, p, IsIcePlatform(p) ? PlatformStyle.Ice : PlatformStyle.Metal);
            }

            // Upper Route (Risk/Reward)
            for (int i = 0; i < _topPlatforms.Count; i++)
            {
                RectangleF p = _topPlatforms[i];
                DrawPlatform(e.Graphics, p, PlatformStyle.Bonus);
            }

            for (int i = 0; i < _topBonuses.Count; i++)
            {
                var b = _topBonuses[i];
                if (!WorldRectVisible(b.Rect)) continue;
                float x = b.Rect.X - RenderCameraX;

                PickupStyle style = b.Perk == TopBonusPerk.Magnet ? PickupStyle.Magnet
                    : b.Perk == TopBonusPerk.ScoreX2 ? PickupStyle.ScoreX2
                    : b.Perk == TopBonusPerk.Shield ? PickupStyle.Shield : PickupStyle.Coin;
                WorldArt.DrawPickup(e.Graphics, new RectangleF(x, b.Rect.Y, b.Rect.Width, b.Rect.Height), style);
                e.Graphics.DrawRectangle(Pens.Gold, x - 2f, b.Rect.Y - 2f, b.Rect.Width + 4f, b.Rect.Height + 4f);
            }

            // Falling platforms
            for (int i = 0; i < _fallingPlatforms.Count; i++)
            {
                var falling = _fallingPlatforms[i];
                RectangleF p = falling.Rect;
                DrawPlatform(e.Graphics, p, PlatformStyle.Fragile);
                if (falling.Triggered && falling.Timer < falling.Delay)
                {
                    float remaining = 1f - Clamp(falling.Timer / Math.Max(0.001f, falling.Delay), 0f, 1f);
                    e.Graphics.DrawLine(Pens.Gold, p.Left - RenderCameraX, p.Bottom - 3,
                        p.Left - RenderCameraX + p.Width * remaining, p.Bottom - 3);
                }
            }

            // Moving platforms
            for (int i = 0; i < _movingPlatforms.Count; i++)
            {
                RectangleF p = _movingPlatforms[i].Rect;
                DrawPlatform(e.Graphics, p, PlatformStyle.Moving);
            }

            // Pads
            for (int i = 0; i < _pads.Count; i++)
            {
                RectangleF p = _pads[i].Rect;
                if (!WorldRectVisible(p, 12f)) continue;
                float x = p.X - RenderCameraX;

                WorldArt.DrawHardware(e.Graphics,new RectangleF(x,p.Y,p.Width,p.Height),HardwareStyle.Pad);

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
                if (!WorldRectVisible(r, 10f)) continue;
                float x = r.X - RenderCameraX;

                if (h.Kind == HazardKind.Spikes)
                {
                    WorldArt.DrawHardware(e.Graphics,new RectangleF(x,r.Y,r.Width,r.Height),HardwareStyle.SpikeUp);
                }
                else if (h.Kind == HazardKind.CeilingSpikes)
                {
                    WorldArt.DrawHardware(e.Graphics,new RectangleF(x,r.Y,r.Width,r.Height),HardwareStyle.SpikeDown);
                }
                else if (h.Kind == HazardKind.DropSpike)
                {
                    WorldArt.DrawHardware(e.Graphics,new RectangleF(x,r.Y,r.Width,r.Height),HardwareStyle.DropSpike);
                    if(h.Triggered && !h.Landed)
                    {
                        e.Graphics.DrawLine(Pens.Goldenrod,x,h.TargetY+r.Height,x+r.Width,h.TargetY+r.Height);
                        e.Graphics.DrawLine(Pens.Goldenrod,x,h.TargetY+r.Height-4,x,h.TargetY+r.Height);
                        e.Graphics.DrawLine(Pens.Goldenrod,x+r.Width,h.TargetY+r.Height-4,x+r.Width,h.TargetY+r.Height);
                    }
                }
                else if (h.Kind == HazardKind.Saw)
                {
                    WorldArt.DrawHardware(e.Graphics,new RectangleF(x,r.Y,r.Width,r.Height),HardwareStyle.Saw,(int)(_lavaTime*18f));
                }
                else
                {
                    WorldArt.DrawHardware(e.Graphics,new RectangleF(x,r.Y,r.Width,r.Height),HardwareStyle.Pillar);
                }
            }

            // Lasers
            for (int i = 0; i < _lasers.Count; i++)
                DrawLaser(e.Graphics, _lasers[i]);

            // Stompers
            for (int i = 0; i < _stompers.Count; i++)
                DrawStomper(e.Graphics,_stompers[i]);

            // Coins
            for (int i = 0; i < _coins.Count; i++)
            {
                RectangleF c = _coins[i].Rect;
                if (!WorldRectVisible(c)) continue;
                WorldArt.DrawPickup(e.Graphics, new RectangleF(c.X - RenderCameraX, c.Y, c.Width, c.Height),
                    PickupStyle.Coin, (int)(_lavaTime * 9f) + _coins[i].Id);
            }

            // PowerUps
            for (int i = 0; i < _powerups.Count; i++)
            {
                var p = _powerups[i];
                if (!WorldRectVisible(p.Rect)) continue;
                float x = p.Rect.X - RenderCameraX;

                WorldArt.DrawPickup(e.Graphics, new RectangleF(x, p.Rect.Y, p.Rect.Width, p.Rect.Height),
                    p.Kind == PowerUpKind.Shield ? PickupStyle.Shield : p.Kind == PowerUpKind.Magnet ? PickupStyle.Magnet : PickupStyle.ScoreX2);
            }

            // Checkpoints
            for (int i = 0; i < _checkpoints.Count; i++)
            {
                RectangleF c = _checkpoints[i].Rect;
                if (!WorldRectVisible(c, 40f)) continue;
                float cx = c.X - RenderCameraX;

                bool active=_checkpoints[i].Id==_activeCheckpointId;
                WorldArt.DrawHardware(e.Graphics,new RectangleF(cx,c.Y,c.Width,c.Height),active?HardwareStyle.CheckpointOn:HardwareStyle.CheckpointOff);
                if(active)
                {
                    float radius=8f+2f*(float)Math.Sin(_lavaTime*3f);
                    e.Graphics.DrawEllipse(Pens.PaleGreen,cx+c.Width*0.5f-radius,c.Y+12f-radius,radius*2f,radius*2f);
                }
            }

            // Feuerbälle (nur Optik)
            DrawFireballs(e.Graphics);
            DrawParticles(e.Graphics);

            // Player
            DrawPlayerWithCosmetics(e.Graphics);

            DrawGameplayHud(e.Graphics);
            DrawToast(e.Graphics);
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

        private void DrawPlatform(Graphics g, RectangleF platform, PlatformStyle style)
        {
            platform.X -= RenderCameraX;
            if (platform.Right < 0 || platform.Left > ClientSize.Width) return;
            WorldArt.DrawPlatform(g, platform, style);
        }

        private bool WorldRectVisible(RectangleF rect, float padding = 0f)
        {
            return rect.Right + padding >= RenderCameraX && rect.Left - padding <= RenderCameraX + ClientSize.Width
                && rect.Bottom + padding >= 0 && rect.Top - padding <= ClientSize.Height;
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
            WorldArt.DrawHardware(g,new RectangleF(x,body.Top,body.Width,body.Height),HardwareStyle.Stomper);
            g.FillRectangle(lamp,x+9,body.Top+12,body.Width-18,4);
            // Der Balken füllt sich bis zum nächsten Fall; kein Blinken oder Hinweistext.
            g.FillRectangle(Brushes.Black,x+5,body.Top+17,body.Width-10,4);
            if(raised) g.FillRectangle(lamp,x+5,body.Top+17,(body.Width-10)*progress,4);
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

        private void DrawLaser(Graphics g, LaserBeam laser)
        {
            RectangleF r = laser.Rect;
            float x = r.Left - RenderCameraX;
            if (x + r.Width + 5 < 0 || x - 5 > ClientSize.Width) return;
            bool warning = !laser.IsOn && laser.OffTime - laser.Timer <= Math.Min(0.18f, laser.OffTime * 0.35f);
            Brush lamp = laser.IsOn ? Brushes.OrangeRed : warning ? Brushes.Gold : Brushes.SlateGray;
            // End emitters are decoration; only the beam's existing rectangle collides.
            WorldArt.DrawHardware(g,new RectangleF(x-8,r.Top-4,8,r.Height+8),HardwareStyle.LaserEmitter);
            WorldArt.DrawHardware(g,new RectangleF(x+r.Width,r.Top-4,8,r.Height+8),HardwareStyle.LaserEmitter);
            g.FillRectangle(lamp, x - 3, r.Top, 3, r.Height);
            g.FillRectangle(lamp, x + r.Width, r.Top, 3, r.Height);
            if (laser.IsOn)
            {
                g.FillRectangle(Brushes.OrangeRed, x, r.Top, r.Width, r.Height);
                g.FillRectangle(Brushes.LightYellow, x, r.Top + r.Height * 0.35f, r.Width, Math.Max(1f, r.Height * 0.3f));
            }
            else
            {
                for (float mark = x; mark < x + r.Width; mark += 8f)
                    g.FillRectangle(warning ? Brushes.Goldenrod : Brushes.DimGray, mark, r.Top + r.Height * 0.5f - 1, Math.Min(4, x + r.Width - mark), 2);
                float progress = Clamp(laser.Timer / Math.Max(0.001f, laser.OffTime), 0f, 1f);
                g.FillRectangle(lamp, x, r.Bottom + 2, r.Width * progress, 2);
            }
        }

        private void DrawMainHud(Graphics g)
        {
            float meters = CurrentRunMeters();
            // HUD-Lines sammeln (damit Box automatisch passt)
            _hudLines.Clear();
            var lines = _hudLines;
            // Full HD bekommt dieselbe kompakte Anzeige: mehr Platz für die Strecke.
            lines.Add(($"{meters:0.0}m | Stufe {_difficultyTier + 1}" + (AutoRunner ? " | Hardcore" : ""), Brushes.Cyan));
            lines.Add(($"Score: {score} | Coins: {coinsCollected}", Brushes.Yellow));
            lines.Add(($"CP: {checkpointsReached} | Tode: {deaths} | Events: {_eventsSurvivedThisRun}", Brushes.Lime));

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

        private string EventTitle(RunEventKind kind)
        {
            if (kind == RunEventKind.LaserPhase) return "LASER-PHASE";
            if (kind == RunEventKind.StomperPhase) return "STOMPER-PHASE";
            if (kind == RunEventKind.Wind) return "WIND-PHASE";
            return "EVENT";
        }

        private RectangleF EventBannerRect()
        {
            float width = Math.Min(280f, HudViewport.Width - HudEdgeSafeMargin * 2f);
            return new RectangleF((HudViewport.Width - width) * 0.5f, HudEdgeSafeMargin, width, 54f);
        }

        private void DrawEventStatusWidget(Graphics g)
        {
            if (!EventBannerVisible) return;
            RectangleF rect = EventBannerRect();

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

            bool complete = !EventIsVisible;
            string title = complete ? EventDoneTitle(_eventCompleteKind) : EventTitle(_activeEvent);
            SizeF titleSize = g.MeasureString(title, _dashUiFont);
            g.DrawString(title, _dashUiFont, Brushes.White, rect.X + (rect.Width - titleSize.Width) * 0.5f, rect.Top + 8f);
            if (complete)
            {
                string reward = "+" + EventScoreReward(_eventCompleteKind) + " Score   +" + EventRewardCoins + " Coins";
                SizeF rewardSize = g.MeasureString(reward, _dashUiCdFont);
                g.DrawString(reward, _dashUiCdFont, _dashUiCyanBrush, rect.X + (rect.Width - rewardSize.Width) * 0.5f, rect.Top + 30f);
                g.SmoothingMode = oldSmooth;
                return;
            }
            float progress = RunEventProgress();
            RectangleF barBack = new RectangleF(rect.X + 14f, rect.Bottom - 14f, rect.Width - 28f, 5f);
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
