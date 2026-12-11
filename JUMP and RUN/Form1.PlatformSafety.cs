using System;
using System.Collections.Generic;
using System.Drawing;

namespace JUMP_and_RUN
{
    public partial class Form1
    {
        private float LandingClearanceFromLink(RectangleF previous, RectangleF destination,
            float travelX = 0f, float travelY = 0f, bool fromFalling = false)
        {
            // Ein Wind-Event kann auf bereits erzeugte Hindernisse treffen.
            // Deshalb auch für deren Landepuffer den schnellsten Anflug reservieren.
            float speed = SpeedAtMeters((previous.Right - runStartX) / PxPerMeter) + WindPush;
            float deltaUp = previous.Top - travelY - destination.Top;
            float flight = JumpImpulse / Gravity + (float)Math.Sqrt(2f * Math.Max(0f,
                MaxJumpHeightPx(JumpImpulse) - deltaUp) / (Gravity * FallGravityMultiplier));
            float takeoffX = previous.Right + travelX - playerW - 12f;
            if (fromFalling)
                takeoffX = Math.Min(takeoffX, previous.Left - playerW + speed * (FallingDelayMin - 3f * FixedDt));
            float landingX = takeoffX + speed * flight;
            return Math.Max(HazardEdgeClearance, landingX - destination.Left + playerW + speed * 0.20f);
        }

        private float MainRouteLandingClearance(RectangleF destination)
        {
            int upperIndex = _topPlatforms.IndexOf(destination);
            if (upperIndex > 0) return LandingClearanceFromLink(_topPlatforms[upperIndex - 1], destination);
            if (!_platforms.Contains(destination)) return HazardEdgeClearance;
            RectangleF previous = RectangleF.Empty;
            float travelX = 0f, travelY = 0f; bool falling = false;
            for (int i = 1; i < _platforms.Count; i++)
            {
                var p = _platforms[i];
                if (p.Left < destination.Left && p.Right <= destination.Left && (previous.IsEmpty || p.Right > previous.Right))
                { previous = p; travelX = travelY = 0f; falling = false; }
            }
            foreach (var platform in _fallingPlatforms)
            {
                var p = platform.OriginalRect;
                if (p.Left < destination.Left && p.Right <= destination.Left && (previous.IsEmpty || p.Right > previous.Right))
                { previous = p; travelX = travelY = 0f; falling = true; }
            }
            foreach (var platform in _movingPlatforms)
            {
                var p = platform.OriginalRect;
                if (p.Left < destination.Left && p.Right <= destination.Left && (previous.IsEmpty || p.Right > previous.Right))
                { previous = p; travelX = (platform.MaxX - platform.MinX) * 0.5f; travelY = (platform.MaxY - platform.MinY) * 0.5f; falling = false; }
            }
            return previous.IsEmpty ? HazardEdgeClearance : LandingClearanceFromLink(previous, destination, travelX, travelY, falling);
        }

        private float JumpableObstacleWidth(float height, float x)
        {
            float rise = height + 5f;
            float ascent = (JumpImpulse - (float)Math.Sqrt(JumpImpulse * JumpImpulse - 2f * Gravity * rise)) / Gravity;
            return RouteSpeedAt(x) * (JumpLandingTime(rise) - ascent) - playerW + 4f;
        }

        private IEnumerable<RectangleF> ObstacleBounds()
        {
            foreach (var hazard in _hazards)
            {
                RectangleF bounds = hazard.Rect;
                if (hazard.Kind == HazardKind.Saw)
                    bounds = new RectangleF(hazard.MinX, bounds.Top, hazard.MaxX - hazard.MinX + bounds.Width, bounds.Height);
                else if (hazard.Kind == HazardKind.DropSpike)
                    bounds = RectangleF.Union(bounds, new RectangleF(bounds.X, hazard.TargetY, bounds.Width, bounds.Height));

                yield return bounds;
            }

            foreach (var laser in _lasers)
                yield return laser.Rect;

            foreach (var stomper in _stompers)
                yield return RectangleF.Union(stomper.UpRect, stomper.DownRect);
        }

        private bool IntersectsPlatform(RectangleF area)
        {
            for (int i = 1; i < _platforms.Count; i++)
                if (area.IntersectsWith(_platforms[i])) return true;

            foreach (var platform in _topPlatforms)
                if (area.IntersectsWith(platform)) return true;

            foreach (var platform in _fallingPlatforms)
                if (area.IntersectsWith(platform.OriginalRect)) return true;

            foreach (var platform in _movingPlatforms)
            {
                var bounds = new RectangleF(platform.MinX, platform.MinY,
                    platform.MaxX - platform.MinX + platform.Rect.Width,
                    platform.MaxY - platform.MinY + platform.Rect.Height);
                if (area.IntersectsWith(bounds)) return true;
            }

            return false;
        }

        private bool PickupSpaceClear(RectangleF rect)
        {
            if (rect.Top < 6f || IntersectsPlatform(rect)) return false;

            RectangleF clearance = rect;
            clearance.Inflate(5f, 5f);
            foreach (var obstacle in ObstacleBounds())
                if (clearance.IntersectsWith(obstacle)) return false;
            foreach (var pad in _pads)
                if (clearance.IntersectsWith(pad.Rect)) return false;

            return !IntersectsPickup(rect);
        }

        private bool IntersectsPickup(RectangleF rect)
        {
            foreach (var coin in _coins)
                if (rect.IntersectsWith(coin.Rect)) return true;
            foreach (var powerUp in _powerups)
                if (rect.IntersectsWith(powerUp.Rect)) return true;
            foreach (var bonus in _topBonuses)
                if (rect.IntersectsWith(bonus.Rect)) return true;

            return false;
        }

        private bool ObstacleSpaceClear(RectangleF bounds)
        {
            if (bounds.Top < 6f || IntersectsPlatform(bounds)) return false;

            foreach (var upper in _topPlatforms)
                if (BlocksUpperRouteExit(upper, bounds)) return false;

            var clearance = bounds;
            clearance.Inflate(5f, 5f);
            // Auch nachträglich eingesetzte Eventgefahren müssen den Körper
            // beim Einsammeln freilassen, nicht nur das kleine Pickup-Rechteck.
            var pickupClearance = bounds;
            pickupClearance.Inflate(playerW * 0.5f - 5f, playerH * 0.5f - 5f);
            if (IntersectsPickup(pickupClearance)) return false;

            foreach (var obstacle in ObstacleBounds())
                if (clearance.IntersectsWith(obstacle)) return false;
            foreach (var checkpoint in _checkpoints)
                if (clearance.IntersectsWith(checkpoint.Rect)) return false;
            foreach (var pad in _pads)
                if (clearance.IntersectsWith(pad.Rect)) return false;

            return true;
        }

        private bool BlocksUpperRouteExit(RectangleF upper, RectangleF obstacle)
        {
            if (obstacle.Bottom <= upper.Top) return false;

            // Beim Auslaufen über die rechte Kante bleibt der Rückweg nach unten frei.
            // Beide Windrichtungen und ein kurzer Landepuffer gehören zur Fallbahn.
            float gravity = Gravity * FallGravityMultiplier;
            float enter = (float)Math.Sqrt(2f * Math.Max(0f, obstacle.Top - upper.Top) / gravity);
            float leave = (float)Math.Sqrt(2f * (obstacle.Bottom - upper.Top) / gravity);
            float speed = SpeedAtMeters((upper.Right - runStartX) / PxPerMeter);
            float left = upper.Right + Math.Max(0f, speed - WindPush) * enter;
            float right = upper.Right + (speed + WindPush) * (leave + 0.12f) + playerW;
            return obstacle.Right > left && obstacle.Left < right;
        }
    }
}
