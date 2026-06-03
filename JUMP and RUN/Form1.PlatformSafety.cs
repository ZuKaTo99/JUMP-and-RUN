using System;
using System.Drawing;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    public partial class Form1 : Form
    {
        private void SetSpawnToSafePlatformUnderPlayer()
        {
            // Checkpoint wird nur "onGround" getriggert, aber bei Moving-Plattformen kann sich die Position
            // bis zum Respawn leicht ändern. Daher speichern wir eine stabile Spawn-Position direkt auf der Plattform
            // unter den Füßen (statt irgendwo "in der Luft").

            RectangleF pr = PlayerRect();
            float feet = pr.Bottom;
            float groundTop = ClientSize.Height - GroundHeight;

            bool found = false;
            RectangleF best = RectangleF.Empty;
            float bestDist = float.MaxValue;

            // Statische Plattformen (Index 0 = Ground ignorieren)
            for (int i = 1; i < _platforms.Count; i++)
            {
                RectangleF p = _platforms[i];
                if (p.Y >= groundTop - 1f) continue;
                if (pr.Right < p.Left + 6f || pr.Left > p.Right - 6f) continue;
                if (feet < p.Top - 26f || feet > p.Top + 18f) continue;

                float d = Math.Abs(p.Top - feet);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = p;
                    found = true;
                }
            }

            // Falling
            for (int i = 0; i < _fallingPlatforms.Count; i++)
            {
                RectangleF p = _fallingPlatforms[i].Rect;
                if (p.Y >= groundTop - 1f) continue;
                if (pr.Right < p.Left + 6f || pr.Left > p.Right - 6f) continue;
                if (feet < p.Top - 26f || feet > p.Top + 18f) continue;

                float d = Math.Abs(p.Top - feet);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = p;
                    found = true;
                }
            }

            // Moving
            for (int i = 0; i < _movingPlatforms.Count; i++)
            {
                RectangleF p = _movingPlatforms[i].Rect;
                if (p.Y >= groundTop - 1f) continue;
                if (pr.Right < p.Left + 6f || pr.Left > p.Right - 6f) continue;
                if (feet < p.Top - 26f || feet > p.Top + 18f) continue;

                float d = Math.Abs(p.Top - feet);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = p;
                    found = true;
                }
            }

            if (!found)
            {
                spawnX = playerX;
                spawnY = playerY;
                return;
            }

            float minX = best.X + 12f;
            float maxX = best.Right - playerW - 12f;

            spawnX = ClampF(playerX, minX, maxX);
            spawnY = best.Top - playerH;
        }

        private void FixSpawnToNearestPlatform()
        {
            // Safety: Wenn Fullscreen/Fenster oder Monitor-Scaling geändert wurde, kann spawnX/spawnY
            // kurz "nicht mehr auf einer Plattform" liegen. Dann ziehen wir den Spawn fair auf eine Plattform in der Nähe.

            float groundTop = ClientSize.Height - GroundHeight;
            float targetCX = spawnX + playerW * 0.5f;
            float targetFeet = spawnY + playerH;

            bool found = false;
            RectangleF best = RectangleF.Empty;
            float bestScore = float.MaxValue;

            // Statisch
            for (int i = 1; i < _platforms.Count; i++)
            {
                RectangleF p = _platforms[i];
                if (p.Y >= groundTop - 1f) continue;

                float cx = p.X + p.Width * 0.5f;
                float dx = Math.Abs(cx - targetCX);
                float dy = Math.Abs(p.Top - targetFeet);
                bool inside = (targetCX >= p.X && targetCX <= p.Right);

                float s = dx + dy * 0.25f;
                if (inside) s *= 0.25f;

                if (s < bestScore)
                {
                    bestScore = s;
                    best = p;
                    found = true;
                }
            }

            // Falling
            for (int i = 0; i < _fallingPlatforms.Count; i++)
            {
                RectangleF p = _fallingPlatforms[i].Rect;
                if (p.Y >= groundTop - 1f) continue;

                float cx = p.X + p.Width * 0.5f;
                float dx = Math.Abs(cx - targetCX);
                float dy = Math.Abs(p.Top - targetFeet);
                bool inside = (targetCX >= p.X && targetCX <= p.Right);

                float s = dx + dy * 0.25f;
                if (inside) s *= 0.25f;

                if (s < bestScore)
                {
                    bestScore = s;
                    best = p;
                    found = true;
                }
            }

            // Moving
            for (int i = 0; i < _movingPlatforms.Count; i++)
            {
                RectangleF p = _movingPlatforms[i].Rect;
                if (p.Y >= groundTop - 1f) continue;

                float cx = p.X + p.Width * 0.5f;
                float dx = Math.Abs(cx - targetCX);
                float dy = Math.Abs(p.Top - targetFeet);
                bool inside = (targetCX >= p.X && targetCX <= p.Right);

                float s = dx + dy * 0.25f;
                if (inside) s *= 0.25f;

                if (s < bestScore)
                {
                    bestScore = s;
                    best = p;
                    found = true;
                }
            }

            if (!found) return;

            float minX = best.X + 12f;
            float maxX = best.Right - playerW - 12f;

            spawnX = ClampF(spawnX, minX, maxX);
            spawnY = best.Top - playerH;

            float maxAllowedTop = groundTop - 75f;
            if (spawnY > maxAllowedTop - playerH)
                spawnY = maxAllowedTop - playerH;
        }

        private static float ClampF(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
