using System;
using System.Collections.Generic;
using System.Drawing;
#if !MOBILE
using System.Drawing.Drawing2D;
#endif
#if !MOBILE
using System.Drawing.Imaging;
#endif

namespace JUMP_and_RUN
{
    public partial class Form1
    {
        private enum TrailKind
        {
            None,
            Solid,
            Rainbow,
            TwoTone
        }

        private struct TrailPoint
        {
            public float X;
            public float Y;
            public float Life;
        }

        private TrailKind _trailKind = TrailKind.None;

        private Color _skinColor = Color.DeepSkyBlue;
        private Color _trailA = Color.Transparent;
        private Color _trailB = Color.Transparent;
        private Color _auraColor = Color.Transparent;

        private readonly List<TrailPoint> _trail = new List<TrailPoint>(80);

#if !MOBILE
        private SolidBrush _playerBrush;
        private Pen _playerOuterPen;
        private Pen _playerInnerPen;
        private Pen _trailPen;
        private ImageAttributes _runnerTint;
#endif
        private bool _runnerFacesLeft;
        private float _landingPoseTimer,_landingPoseStrength,_takeoffPoseTimer;

        private void UpdateRunnerPose(float dt)
        {
            _landingPoseTimer=Math.Max(0f,_landingPoseTimer-dt);
            _takeoffPoseTimer=Math.Max(0f,_takeoffPoseTimer-dt);
        }
        private void OnRunnerLanded(float speed)
        {
            if(speed<180f)return;
            _landingPoseTimer=0.16f;_landingPoseStrength=Clamp((speed-140f)/700f,0.25f,1f);
            _takeoffPoseTimer=0f;
            GameAudio.Play(GameSound.Landing);
            SpawnBurst(playerX+playerW*0.5f,playerY+playerH,8,25f,85f,Color.FromArgb(180,170,215,235));
        }

#if !MOBILE
        private SolidBrush _auraFillBrush;
        private Pen _auraRingPen;

#endif
        private void ApplyCosmeticsFromSettings()
        {
            var skin = ShopCatalog.Get(AppSettings.EquippedSkinId) ?? ShopCatalog.Get("skin_default");
            _skinColor = skin != null ? skin.Primary : Color.DeepSkyBlue;

            var trail = ShopCatalog.Get(AppSettings.EquippedTrailId) ?? ShopCatalog.Get("trail_none");
            _trailA = trail != null ? trail.Primary : Color.Transparent;
            _trailB = trail != null ? trail.Secondary : Color.Transparent;

            _trailKind = ParseTrailKind(AppSettings.EquippedTrailId);

            var aura = ShopCatalog.Get(AppSettings.EquippedAuraId) ?? ShopCatalog.Get("aura_none");
            _auraColor = aura != null ? aura.Primary : Color.Transparent;

#if !MOBILE
            RebuildCosmeticResources();
#endif
            _trail.Clear();
        }

        private TrailKind ParseTrailKind(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return TrailKind.None;

            id = id.Trim();
            if (id.Equals("trail_none", StringComparison.OrdinalIgnoreCase)) return TrailKind.None;
            if (id.Equals("trail_rainbow", StringComparison.OrdinalIgnoreCase)) return TrailKind.Rainbow;
            if (id.Equals("trail_plasma", StringComparison.OrdinalIgnoreCase)) return TrailKind.TwoTone;

            if (id.StartsWith("trail_", StringComparison.OrdinalIgnoreCase))
                return TrailKind.Solid;

            return TrailKind.None;
        }

#if !MOBILE
        private void RebuildCosmeticResources()
        {
            GameArt.Prepare();
            _runnerTint?.Dispose();
            _runnerTint = GameArt.CreateTint(_skinColor);
            _playerBrush?.Dispose();
            _playerOuterPen?.Dispose();
            _playerInnerPen?.Dispose();
            _trailPen?.Dispose();
            _auraFillBrush?.Dispose();
            _auraRingPen?.Dispose();

            _playerBrush = new SolidBrush(_skinColor);
            _playerOuterPen = new Pen(Color.White, 2f);
            _playerInnerPen = new Pen(Color.Black, 1f);

            // Trail-Brush/Pen wird pro Segment nur in der Farbe angepasst
            _trailPen = new Pen(Color.Transparent, 6f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };

            if (_auraColor.A > 0)
            {
                _auraFillBrush = new SolidBrush(Color.FromArgb(45, _auraColor));
                _auraRingPen = new Pen(Color.FromArgb(120, _auraColor), 2f);
            }
            else
            {
                _auraFillBrush = null;
                _auraRingPen = null;
            }
        }

#endif
        private void UpdateTrail(float dt)
        {
            if (_trailKind == TrailKind.None) return;
            if (_trailA.A == 0) return;

            float px = playerX + playerW * 0.5f;
            float py = playerY + playerH * 0.70f;

            if (_trail.Count == 0)
            {
                _trail.Add(new TrailPoint { X = px, Y = py, Life = 0.55f });
            }
            else
            {
                var last = _trail[_trail.Count - 1];
                float dx = px - last.X;
                float dy = py - last.Y;

                // nicht jedes Frame spammen
                if ((dx * dx + dy * dy) > 20f)
                    _trail.Add(new TrailPoint { X = px, Y = py, Life = 0.55f });
            }

            // kleines Limit, damit es nicht eskaliert
            if (_trail.Count > 70)
                _trail.RemoveRange(0, _trail.Count - 70);

            for (int i = _trail.Count - 1; i >= 0; i--)
            {
                var t = _trail[i];
                t.Life -= dt;
                if (t.Life <= 0f) _trail.RemoveAt(i);
                else _trail[i] = t;
            }
        }

#if !MOBILE
        private void DrawTrail(Graphics g)
        {
            if (_trailKind == TrailKind.None) return;
            if (_trail.Count < 2) return;
            if (_trailPen == null) return;

            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float maxLife = 0.55f;

            for (int i = 1; i < _trail.Count; i++)
            {
                var a = _trail[i - 1];
                var b = _trail[i];

                float alpha01 = Math.Max(0f, Math.Min(1f, a.Life / maxLife));
                int alpha = (int)(alpha01 * 160f);
                if (alpha < 10) continue;

                Color c = _trailA;

                if (_trailKind == TrailKind.TwoTone && _trailB.A > 0)
                {
                    float t = (float)i / Math.Max(1, _trail.Count - 1);
                    c = LerpColor(_trailA, _trailB, t);
                }
                else if (_trailKind == TrailKind.Rainbow)
                {
                    float t = (float)i / Math.Max(1, _trail.Count - 1);
                    c = ColorFromHSV((t * 360.0 + (Environment.TickCount * 0.05)) % 360.0, 0.95, 1.0);
                }

                _trailPen.Color = Color.FromArgb(alpha, c);

                float ax = a.X - RenderCameraX;
                float bx = b.X - RenderCameraX;

                g.DrawLine(_trailPen, ax, a.Y, bx, b.Y);
            }

            g.SmoothingMode = old;
        }

        private void DrawPlayerWithCosmetics(Graphics g)
        {
            DrawTrail(g);

            bool drawPlayer = true;
            if (invulnTimer > 0f) drawPlayer = ((Environment.TickCount / 90) % 2) == 0;
            if (!drawPlayer) return;

            float sx = RenderPlayerX - RenderCameraX;
            float sy = RenderPlayerY;

            // Aura (optional)
            if (_auraFillBrush != null && _auraRingPen != null)
            {
                float pad = 8f;
                g.FillEllipse(_auraFillBrush, sx - pad, sy - pad, playerW + pad * 2f, playerH + pad * 2f);
                g.DrawEllipse(_auraRingPen, sx - pad, sy - pad, playerW + pad * 2f, playerH + pad * 2f);
            }

            int frame = _dashTimer > 0f ? 7 : !onGround ? (velY < 0f ? 5 : 6)
                : Math.Abs(velX) > 25f ? (int)(_bgTime * 12f) % 4 : 4;
            float squash=_landingPoseTimer/0.16f*_landingPoseStrength;
            float stretch=_takeoffPoseTimer/0.10f;
            float scaleX=1f+squash*0.15f-stretch*0.08f;
            float scaleY=1f-squash*0.18f+stretch*0.13f;
            if(!onGround && _takeoffPoseTimer<=0f){scaleX*=0.97f;scaleY*=1.04f;}
            float lean=_dashTimer>0f?_dashDir*7f:Clamp(velX/Math.Max(1f,_currentSpeed),-1f,1f)*3f;
            GameArt.DrawRunnerPose(g,new RectangleF(sx,sy,playerW,playerH),frame,_runnerFacesLeft,_runnerTint,_tri3,scaleX,scaleY,lean);
        }

#endif
        private static Color LerpColor(Color a, Color b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            int r = (int)(a.R + (b.R - a.R) * t);
            int g = (int)(a.G + (b.G - a.G) * t);
            int bl = (int)(a.B + (b.B - a.B) * t);
            return Color.FromArgb(r, g, bl);
        }

        // kleiner Helper für Rainbow
        private static Color ColorFromHSV(double hue, double saturation, double value)
        {
            int hi = Convert.ToInt32(Math.Floor(hue / 60)) % 6;
            double f = hue / 60 - Math.Floor(hue / 60);

            value = value * 255;
            int v = Convert.ToInt32(value);
            int p = Convert.ToInt32(value * (1 - saturation));
            int q = Convert.ToInt32(value * (1 - f * saturation));
            int t = Convert.ToInt32(value * (1 - (1 - f) * saturation));

            if (hi == 0) return Color.FromArgb(v, t, p);
            if (hi == 1) return Color.FromArgb(q, v, p);
            if (hi == 2) return Color.FromArgb(p, v, t);
            if (hi == 3) return Color.FromArgb(p, q, v);
            if (hi == 4) return Color.FromArgb(t, p, v);
            return Color.FromArgb(v, p, q);
        }
    }
}
