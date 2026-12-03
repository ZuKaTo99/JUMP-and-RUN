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
        private const float MainPlatformMinGap = 32f;
        private const float MainPlatformMaxRise = 65f;
        private const float HazardEdgeClearance = playerW + 16f;

        private void SpawnPlatformsIfNeeded()
        {
            SpawnPlatformsUntil(cameraX + ClientSize.Width + SpawnAhead);
        }

        private void SpawnPlatformsUntil(float targetX)
        {
            float groundTop = _platforms[0].Top;

            while (_lastPlatform.Right < targetX)
                SpawnNextSection(groundTop);
        }

        private float PlatformDifficulty(float x)
        {
            float baseDiff = (x - runStartX) / 9000f;
            return Clamp(baseDiff + DifficultyBoost(), 0f, 1f);
        }

        private void SpawnNextSection(float groundTop)
        {
            float diff = PlatformDifficulty(_lastPlatform.Right);
            SectionKind kind = PickSectionKind(diff);

            if (kind == SectionKind.Hard) _chunksSinceHard = 0;
            else _chunksSinceHard++;

            int extra = Math.Min(2, _difficultyTier / 3);

            if (kind == SectionKind.Easy) SpawnSection(groundTop, diff, kind, 2 + extra, 3 + extra);
            else if (kind == SectionKind.Normal) SpawnSection(groundTop, diff, kind, 3 + extra, 4 + extra);
            else SpawnSection(groundTop, diff, kind, 4 + extra, 5 + extra);
        }

        private void SpawnSection(float groundTop, float diff, SectionKind kind, int minCount, int maxCount)
        {
            int count = minCount + _rng.Next(0, (maxCount - minCount) + 1);
            RectangleF endPlat = RectangleF.Empty;

            for (int i = 0; i < count; i++)
            {
                bool isEnd = (i == count - 1);
                RectangleF p = SpawnOnePlatform(groundTop, diff, kind, isEnd);
                if (isEnd) endPlat = p;
            }

            bool checkpointDue = endPlat.Left - _lastCheckpointPlacedAtX >= 2600f;
            bool preferCheckpoint = kind == SectionKind.Hard
                || (kind == SectionKind.Normal && _rng.NextDouble() < 0.18 + Math.Min(0.18, _difficultyTier * 0.01));

            if (checkpointDue || (preferCheckpoint && endPlat.Left - _lastCheckpointPlacedAtX >= 1600f))
                SpawnCheckpoint(endPlat);
        }

        private void SpawnCheckpoint(RectangleF plat)
        {
            const float width = 26f;
            const float height = 90f;
            float x = plat.Left + plat.Width * 0.7f - width * 0.5f;
            _checkpoints.Add(new Checkpoint
            {
                Rect = new RectangleF(x, plat.Top - height, width, height),
                Id = _nextCheckpointId++
            });
            _lastCheckpointPlacedAtX = plat.Left;
        }

        private const float FallingDelayMin = 0.24f;
        private const float FallingDelayMax = 0.32f;
        private const float FallingGravity = 2100f;
        private const float FallingVelCap = 1200f;

        private RectangleF SpawnOnePlatform(float groundTop, float diff, SectionKind kind, bool isEndOfSection)
        {
            float widthMin = 170f - diff * 40f;
            float widthMax = 300f - diff * 90f;

            if (kind == SectionKind.Easy) { widthMin += 30f; widthMax += 40f; }
            else if (kind == SectionKind.Hard) { widthMin -= 25f; widthMax -= 45f; }

            float distanceX = _lastPlatform.Right - runStartX;
            // Beim schnelleren Auto-Run brauchen auch kurze Sprünge genug Landefläche.
            float minWidth = SpeedAtMeters(distanceX / PxPerMeter) * 0.38f;
            bool hazardPhase = _activeEvent == RunEventKind.LaserPhase || _activeEvent == RunEventKind.StomperPhase;
            if (isEndOfSection)
                minWidth = Math.Max(220f, minWidth);
            else if (hazardPhase)
                minWidth = Math.Max(190f, minWidth);
            float width = Math.Max(minWidth, Rand(widthMin, widthMax));

            bool makeFalling = false;
            bool makeMoving = false;
            if (!isEndOfSection && !_lastPlatformIsDynamic && distanceX > 900f && width >= 150f)
            {
                float tierMultiplier = 1f + Math.Min(0.6f, _difficultyTier * 0.08f);
                float fallChance = (0.035f + diff * 0.08f) * tierMultiplier;
                float moveChance = (0.040f + diff * 0.09f) * tierMultiplier;
                double roll = _rng.NextDouble();
                makeFalling = roll < fallChance;
                makeMoving = !makeFalling && roll < fallChance + moveChance;
            }

            if (makeFalling)
                width = Math.Max(100f, SpeedAtMeters((distanceX - playerW) / PxPerMeter) * 0.34f);

            bool horizontal = makeMoving && _rng.NextDouble() < 0.65;
            float travelX = horizontal ? 16f + 6f * diff : 0f;
            float travelY = makeMoving && !horizontal ? 14f + 8f * diff : 0f;

            float maxRise = 36f + diff * 16f;
            if (kind == SectionKind.Hard) maxRise += 10f;
            float deltaY = distanceX < 800f ? Rand(-22f, 25f) : Rand(-maxRise, 45f + diff * 20f);
            float upperLimit = groundTop - (170f + diff * 40f) + travelY;
            float lowerLimit = groundTop - 75f - travelY;
            if (makeFalling) lowerLimit -= 40f;
            float departureY = _lastPlatform.Top + _lastPlatformTravelY;
            float topY = Clamp(_lastPlatform.Top + deltaY, Math.Max(upperLimit, departureY - MainPlatformMaxRise + travelY), lowerLimit);

            // Beide Bewegungsbereiche gehen in die Lücke ein, auch wenn die Plattformen gerade anders stehen.
            float motionAllowance = _lastPlatformTravelX + travelX;
            bool fromFalling = _lastPlatformIsDynamic
                && _fallingPlatforms.Any(platform => platform.OriginalRect == _lastPlatform);
            // Der nächste Sprung muss schon vor dem Einbrechen erreichbar sein.
            float earlyTakeoffDistance = fromFalling
                ? Math.Max(0f, _lastPlatform.Width - RouteSpeedAt(_lastPlatform.Left - playerW) * (FallingDelayMin - 3f * FixedDt))
                : 0f;
            float minGap = (_lastPlatform.Left < runStartX ? playerW + 16f : MainPlatformMinGap) + motionAllowance;
            float gapDepartureX = _lastPlatform.Right - earlyTakeoffDistance;
            float gapLimit = MaxGapForDeltaUp(departureY - (topY - travelY), gapDepartureX) - motionAllowance - earlyTakeoffDistance;
            if (gapLimit < minGap)
            {
                topY = lowerLimit;
                gapLimit = MaxGapForDeltaUp(departureY - (topY - travelY), gapDepartureX) - motionAllowance - earlyTakeoffDistance;
            }

            float desiredGap = 62f + diff * 38f;
            if (kind == SectionKind.Hard) desiredGap += 18f;
            float gap = Math.Min(gapLimit, Rand(Math.Max(minGap, desiredGap - 27f), Math.Max(minGap, desiredGap)));
            float nextX = _lastPlatform.Right + gap;
            if (!makeFalling)
            {
                // Rückenwind verlängert den Sprung: Auch nach kurzen braunen Blöcken
                // muss auf dem nächsten festen/beweglichen Block genug Landefläche bleiben.
                float longestDeltaUp = _lastPlatform.Top - _lastPlatformTravelY - (topY + travelY);
                float flight = JumpImpulse / Gravity + (float)Math.Sqrt(2f * Math.Max(0f,
                    MaxJumpHeightPx(JumpImpulse) - longestDeltaUp) / (Gravity * FallGravityMultiplier));
                float fastestSpeed = SpeedAtMeters(distanceX / PxPerMeter) + WindPush;
                float earliestTakeoffX = _lastPlatform.Left + _lastPlatformTravelX - playerW + 2f;
                width = Math.Max(width, earliestTakeoffX + fastestSpeed * flight + 16f - (nextX - travelX));
            }
            if (!makeFalling && !makeMoving && !isEndOfSection && distanceX > 650f)
            {
                float landing = LandingClearanceFromLink(_lastPlatform, new RectangleF(nextX, topY, width, 20f),
                    _lastPlatformTravelX, _lastPlatformTravelY, fromFalling);
                width = Math.Max(width, landing + 44f + HazardEdgeClearance);
            }
            RectangleF plat = new RectangleF(nextX, topY, width, 20f);
            if (makeFalling)
            {
                _fallingPlatforms.Add(new FallingPlatform
                {
                    Rect = plat,
                    OriginalRect = plat,
                    Triggered = false,
                    Timer = 0f,
                    Delay = Rand(FallingDelayMin, FallingDelayMax),
                    VelY = 0f
                });
            }
            else if (makeMoving)
            {
                MovingPlatform mp = new MovingPlatform
                {
                    Rect = plat,
                    OriginalRect = plat,
                    Horizontal = horizontal,
                    Speed = 55f + diff * 25f,
                    Dir = 1,
                    MinX = plat.X - travelX,
                    MaxX = plat.X + travelX,
                    MinY = plat.Y - travelY,
                    MaxY = plat.Y + travelY
                };
                _movingPlatforms.Add(mp);
            }
            else
            {
                _platforms.Add(plat);

                // Ice Plattform (nur normale Plattformen)
                if (plat.X - runStartX > 950f && plat.Width >= 160f)
                {
                    float iceChance = 0.04f + diff * 0.07f;
                    if (kind == SectionKind.Hard) iceChance *= 1.15f;
                    if (_rng.NextDouble() < iceChance)
                        AddIcePlatform(plat);
                }
            }
            var platformBounds = InflateRect(plat, travelX, travelY);
            _coins.RemoveAll(coin => platformBounds.IntersectsWith(coin.Rect));
            _powerups.RemoveAll(powerUp => platformBounds.IntersectsWith(powerUp.Rect));
            _topBonuses.RemoveAll(bonus => platformBounds.IntersectsWith(bonus.Rect));

            bool isStatic = !makeFalling && !makeMoving;
            if (isStatic)
            {
                bool hasPad = TrySpawnBouncePadOnPlatform(plat, diff, kind, isEndOfSection);
                if (!isEndOfSection && !hasPad && !HasBlockingEventObstacleOnPlatform(plat))
                    TrySpawnObstaclePack(plat, diff, kind);

                TrySpawnCoinOnPlatform(plat, diff, kind);
                TrySpawnPowerUpOnPlatform(plat, diff, kind, isEndOfSection);

                if (!isEndOfSection && !hasPad && !HasBlockingEventObstacleOnPlatform(plat))
                {
                    TrySpawnTopRouteAddOn(plat, groundTop, diff, kind);
                    TrySpawnSkyCluster(plat, groundTop, diff, kind);
                }
            }

            _lastPlatform = plat;
            _lastPlatformTravelX = travelX;
            _lastPlatformTravelY = travelY;
            _lastPlatformIsDynamic = !isStatic;
            return plat;
        }

        private void SpawnCoin(float x, float y, float size)
        {
            var rect = new RectangleF(x, y, size, size);
            if (PickupSpaceClear(rect))
                _coins.Add(new CoinPickup(_nextPickupId++, rect));
        }

        private void TrySpawnCoinOnPlatform(RectangleF plat, float diff, SectionKind kind)
        {
            if (plat.X - runStartX < 420f) return;

            float chance = 0.24f + diff * 0.20f;
            if (kind == SectionKind.Easy) chance += 0.08f;
            if (_rng.NextDouble() >= chance) return;

            int count = _rng.NextDouble() < 0.40 + diff * 0.25 ? 3 : 2;
            float y = plat.Top - Rand(27f, 52f);
            if (HasBlockingEventObstacleOnPlatform(plat))
            {
                // Auf Hindernisplattformen markieren Coins den freien Landebereich.
                SpawnCoin(plat.Left + 17f, plat.Top - 30f, 18f);
                SpawnCoin(plat.Right - 35f, plat.Top - 30f, 18f);
                return;
            }

            SpawnCoinRow(plat, count, y, 26f, 7f);
        }

        private void SpawnCoinRow(RectangleF platform, int count, float y, float spacing, float arc)
        {
            const float size = 18f;
            const float edge = 12f;
            count = Math.Min(count, 1 + (int)((platform.Width - 2f * edge - size) / spacing));
            float start = platform.Left + (platform.Width - size - (count - 1) * spacing) * 0.5f;

            for (int i = 0; i < count; i++)
            {
                float height = count > 1 ? arc * (float)Math.Sin(Math.PI * i / (count - 1)) : 0f;
                SpawnCoin(start + i * spacing, y - height, size);
            }
        }
        private bool TrySpawnBouncePadOnPlatform(RectangleF plat, float diff, SectionKind kind, bool isEnd)
        {
            if (isEnd) return false;
            if (plat.X - runStartX < 900f) return false;
            if (plat.Width < 180f) return false;

            float chance = 0.035f + diff * 0.08f;
            if (kind == SectionKind.Easy) chance *= 0.60f;
            if (kind == SectionKind.Hard) chance *= 1.35f;

            if (_rng.NextDouble() > chance) return false;

            float padW = 38f;
            float padH = 12f;

            float x = plat.X + plat.Width * 0.72f - padW / 2f;
            float minX = plat.X + Math.Max(65f, MainRouteLandingClearance(plat));
            float maxX = plat.Right - 65f - padW;
            if (maxX < minX) return false;
            x = Clamp(x, minX, maxX);

            float y = plat.Y - padH;
            var rect = new RectangleF(x, y, padW, padH);
            if (!ObstacleSpaceClear(rect)) return false;

            _pads.Add(new BouncePad
            {
                Rect = rect,
                Impulse = PadImpulse
            });

            return true;
        }

        private void TrySpawnObstaclePack(RectangleF plat, float diff, SectionKind kind)
        {
            bool eventHazardPhase = _activeEvent == RunEventKind.LaserPhase || _activeEvent == RunEventKind.StomperPhase;

            // Cooldown tickt schneller je Tier. Während einer Event-Phase darf er nicht mehrere Plattformen ausbremsen.
            if (_hazardCooldown > 0)
            {
                int step = 1 + (_difficultyTier / 4);
                if (eventHazardPhase) step += 2;

                _hazardCooldown = Math.Max(0, _hazardCooldown - step);
                if (_hazardCooldown > 0) return;
            }

            if (plat.X - runStartX < 650f) return;
            if (plat.Width < 170f) return;

            float baseChance = 0.12f + diff * 0.26f;
            if (kind == SectionKind.Easy) baseChance *= 0.75f;
            if (kind == SectionKind.Hard) baseChance *= 1.35f;

            baseChance *= DifficultyMult();

            // Anfang etwas lebendiger: bis ~900m ein kleines Extra an Hindernissen
            float metersAtPlat = (plat.X - runStartX) / PxPerMeter;
            if (metersAtPlat < 900f)
            {
                float t = 1f - (metersAtPlat / 900f); // 1..0
                baseChance *= (1f + 0.22f * t);
            }

            if (eventHazardPhase)
            {
                if (_eventHazardsPending > 0) baseChance = 1.0f;
                else baseChance = Clamp(baseChance, 0.55f, 0.72f);
            }

            if (eventHazardPhase)
            {
                if (baseChance > 1.0f) baseChance = 1.0f;
            }
            else if (baseChance > 0.98f) baseChance = 0.98f;

            if (_rng.NextDouble() > baseChance) return;

            if (eventHazardPhase)
            {
                if (TrySpawnCurrentEventHazard(plat, diff, kind))
                {
                    if (_eventHazardsPending > 0)
                        _eventHazardsPending--;

                    _hazardCooldown = _eventHazardsPending > 0 ? 0 : 1;
                }

                return;
            }

            double r = _rng.NextDouble();

            // leicht mehr Laser/Stomper/Saw am Anfang, damit es nicht so leer wirkt
            if (metersAtPlat < 900f && _activeEvent == RunEventKind.None)
                r *= 0.92;

            bool early = metersAtPlat < 900f;

            // Schwellen leicht runter, sonst kommen Laser/Saw am Anfang fast nie (Plattformen sind dort noch schmaler)
            // Achtung: unsere Plattform-Breite fällt ab ~180m stark ab (diff saturiert).
            // Daher: Schwellen so wählen, dass Laser/Stomper/Saw auch später noch vorkommen.
            bool canLaser = plat.Width >= (early ? 175f : 185f) && plat.X - runStartX > 780f;
            bool canStomp = plat.Width >= (early ? 185f : 195f) && plat.X - runStartX > 880f;
            bool canSaw = plat.Width >= (early ? 175f : 185f) && plat.X - runStartX > 720f;

            if (canLaser && r < 0.42)
            {
                SpawnLaser(plat, diff, kind);
                int cd = Math.Max(0, (2 + _rng.Next(1, 3)) - (_difficultyTier / 2));
                if (metersAtPlat < 900f) cd = Math.Max(0, cd - 1);
                _hazardCooldown = cd;
            }
            else if (canStomp && r < 0.68)
            {
                SpawnStomper(plat, diff, kind);
                int cd = Math.Max(0, (2 + _rng.Next(2, 4)) - (_difficultyTier / 2));
                if (metersAtPlat < 900f) cd = Math.Max(0, cd - 1);
                _hazardCooldown = cd;
            }
            else if (canSaw && r < 0.86)
            {
                SpawnSaw(plat, diff, kind);
                int cd = Math.Max(0, (2 + _rng.Next(1, 3)) - (_difficultyTier / 2));
                if (metersAtPlat < 900f) cd = Math.Max(0, cd - 1);
                _hazardCooldown = cd;
            }
            else
            {
                // Ceiling-Hazards (von oben) – in der Hauptroute selten, oben später deutlich öfter
                bool canCeiling = plat.Width >= 170f && plat.X - runStartX > 720f && plat.Y > 85f;

                float ceilingChance = 0.11f + diff * 0.10f;
                if (kind == SectionKind.Easy) ceilingChance *= 0.70f;
                if (kind == SectionKind.Hard) ceilingChance *= 1.20f;
                if (metersAtPlat < 900f) ceilingChance *= 0.85f;

                if (canCeiling && _rng.NextDouble() < ceilingChance)
                {
                    bool risk = (kind == SectionKind.Hard) || (diff > 0.55f);

                    if (_rng.NextDouble() < (0.18f + diff * 0.10f))
                        SpawnDropSpike(plat, diff, kind, risk);
                    else
                        SpawnCeilingSpikes(plat, diff, kind, risk);

                    int cdCeiling = Math.Max(0, (1 + _rng.Next(1, 3)) - (_difficultyTier / 2));
                    if (metersAtPlat < 900f) cdCeiling = Math.Max(0, cdCeiling - 1);
                    _hazardCooldown = cdCeiling;
                    return;
                }

                if (_rng.NextDouble() < 0.85) SpawnSpikes(plat, diff, kind);
                else SpawnPillar(plat, diff, kind);

                int cd = Math.Max(0, (1 + _rng.Next(1, 3)) - (_difficultyTier / 2));
                if (metersAtPlat < 900f) cd = Math.Max(0, cd - 1);
                _hazardCooldown = cd;
            }
        }

        private void SpawnSpikes(RectangleF plat, float diff, SectionKind kind)
        {
            float spikeW = 24f;
            float spikeH = 22f;

            float safeLeft = MainRouteLandingClearance(plat);
            float safeRight = HazardEdgeClearance;

            float minX = plat.X + safeLeft;
            float maxX = plat.Right - safeRight;
            if (maxX <= minX) return;

            int maxCount = 1;
            if (plat.Width >= 220f) maxCount = 2;
            if (plat.Width >= 300f) maxCount = 3;

            if (_difficultyTier >= 2 && maxCount < 3) maxCount = Math.Min(3, maxCount + 1);

            int count = 1 + _rng.Next(0, maxCount);
            if (kind == SectionKind.Hard && maxCount >= 2 && _rng.NextDouble() < 0.35)
                count = Math.Min(maxCount, count + 1);

            float spacing = Rand(18f, 30f);
            float maxCluster = Math.Min(maxX - minX, JumpableObstacleWidth(spikeH, plat.Left));
            count = Math.Min(count, (int)((maxCluster + spacing) / (spikeW + spacing)));
            if (count < 1) return;

            float clusterW = count * spikeW + (count - 1) * spacing;
            float available = maxX - minX - clusterW;

            float startX = minX + Rand(0f, available);

            for (int i = 0; i < count; i++)
            {
                float x = startX + i * (spikeW + spacing);
                var rect = new RectangleF(x, plat.Y - spikeH, spikeW, spikeH);
                if (!ObstacleSpaceClear(rect)) continue;
                _hazards.Add(new Hazard
                {
                    Kind = HazardKind.Spikes,
                    Rect = rect
                });
            }
        }


        private void SpawnCeilingSpikes(RectangleF plat, float diff, SectionKind kind, bool risk, bool upperRoute = false)
        {
            float spikeW = 24f;
            float spikeH = 22f;

            float safeLeft = MainRouteLandingClearance(plat);
            float safeRight = HazardEdgeClearance;

            float minX = plat.X + safeLeft;
            float maxX = plat.Right - safeRight;
            if (maxX <= minX) return;

            int maxCount = 1;
            if (plat.Width >= 200f) maxCount = 2;
            if (risk && plat.Width >= 260f && _rng.NextDouble() < 0.25) maxCount = 3;

            int count = 1 + _rng.Next(0, maxCount);
            if (count > 3) count = 3;

            float spacing = Rand(16f, 26f);
            float clusterW = count * spikeW + (count - 1) * spacing;

            float available = (maxX - minX) - clusterW;
            if (available < 0f) return;

            float clearance = risk ? Rand(62f, 78f) : Rand(76f, 96f);
            // leicht fieser je Tier – aber nicht übertreiben
            clearance -= Math.Min(14f, _difficultyTier * 2f);
            if (clearance < 56f) clearance = 56f;

            float y = plat.Y - clearance - spikeH;
            if (y < 18f) y = 18f;

            float startX = minX + Rand(0f, available);

            for (int i = 0; i < count; i++)
            {
                float x = startX + i * (spikeW + spacing);
                var rect = new RectangleF(x, y, spikeW, spikeH);
                if ((upperRoute && !AboveMainRoute(rect.Bottom)) || !ObstacleSpaceClear(rect)) continue;
                _hazards.Add(new Hazard
                {
                    Kind = HazardKind.CeilingSpikes,
                    Rect = rect
                });
            }
        }

        private void SpawnDropSpike(RectangleF plat, float diff, SectionKind kind, bool risk, bool upperRoute = false)
        {
            float w = 26f;
            float h = 26f;

            float safeLeft = MainRouteLandingClearance(plat);
            float safeRight = HazardEdgeClearance;

            float minX = plat.X + safeLeft;
            float maxX = plat.Right - safeRight - w;
            if (maxX <= minX) return;

            float x = Rand(minX, maxX);

            float clearance = risk ? Rand(95f, 128f) : Rand(110f, 145f);
            clearance -= Math.Min(10f, _difficultyTier * 1.5f);
            if (clearance < 78f) clearance = 78f;

            float startY = plat.Y - clearance - h;
            if (startY < 14f) startY = 14f;

            float targetY = plat.Y - h;
            if (startY >= targetY || (upperRoute && !AboveMainRoute(plat.Top))
                || !ObstacleSpaceClear(new RectangleF(x, startY, w, targetY - startY + h)))
                return;

            float delay = Rand(0.10f, 0.22f);
            float life = Rand(1.05f, 1.55f);

            // trigger kurz bevor man darunter ist
            float triggerAtX = x - Rand(170f, 230f);

            _hazards.Add(new Hazard
            {
                Kind = HazardKind.DropSpike,
                Rect = new RectangleF(x, startY, w, h),
                Triggered = false,
                Landed = false,
                TriggerAtX = triggerAtX,
                TargetY = targetY,
                VelY = 0f,
                Delay = delay,
                Timer = 0f,
                Life = life
            });
        }

        private void TrySpawnTopRouteCeilingHazard(RectangleF plat, float diff, SectionKind kind, bool coinRush)
        {
            if (plat.Width < 125f) return;

            float chance = coinRush ? (0.26f + diff * 0.20f) : (0.14f + diff * 0.14f);
            if (_difficultyTier >= 4) chance += 0.06f;
            if (chance > 0.62f) chance = 0.62f;

            if (_rng.NextDouble() > chance) return;

            bool risk = true;

            // CoinRush: Drop-Spikes etwas öfter, sonst mehr "Ceiling" Spikes
            float dropChance = coinRush ? (0.44f + diff * 0.16f) : (0.26f + diff * 0.10f);
            if (dropChance > 0.72f) dropChance = 0.72f;

            if (_rng.NextDouble() < dropChance)
                SpawnDropSpike(plat, diff, kind, risk, upperRoute: true);
            else
                SpawnCeilingSpikes(plat, diff, kind, risk, upperRoute: true);
        }

        private void SpawnSaw(RectangleF plat, float diff, SectionKind kind)
        {
            float size = 30f;
            float y = plat.Y - size;

            float safeLeft = MainRouteLandingClearance(plat);
            float safeRight = HazardEdgeClearance;

            float minX = plat.X + safeLeft;
            float maxX = plat.Right - safeRight - size;
            if (maxX <= minX) return;

            float range = Math.Min(maxX - minX, JumpableObstacleWidth(size, plat.Left) - size);
            if (range < 8f) return;

            float startX = Rand(minX, maxX - range);
            float endX = startX + range;
            if (!ObstacleSpaceClear(new RectangleF(startX, y, range + size, size))) return;

            float speed = 105f + diff * 130f;
            if (kind == SectionKind.Hard) speed *= 1.15f;
            speed *= (1f + Math.Min(0.45f, _difficultyTier * 0.05f));
            if (speed > 240f) speed = 240f;

            _hazards.Add(new Hazard
            {
                Kind = HazardKind.Saw,
                Rect = new RectangleF(startX, y, size, size),
                MinX = startX,
                MaxX = endX,
                MoveSpeed = speed,
                Dir = (_rng.NextDouble() < 0.5) ? 1 : -1
            });
        }

        private void SpawnPillar(RectangleF plat, float diff, SectionKind kind)
        {
            float w = 28f;
            float h = 32f + diff * 10f;
            if (kind == SectionKind.Hard) h += 4f;

            float safeLeft = MainRouteLandingClearance(plat);
            float safeRight = HazardEdgeClearance;

            float minX = plat.X + safeLeft;
            float maxX = plat.Right - safeRight - w;
            if (maxX <= minX) return;

            float x = Rand(minX, maxX);
            float y = plat.Y - h;
            if (!ObstacleSpaceClear(new RectangleF(x, y, w, h))) return;

            _hazards.Add(new Hazard
            {
                Kind = HazardKind.Pillar,
                Rect = new RectangleF(x, y, w, h)
            });
        }

        private void SpawnLaser(RectangleF plat, float diff, SectionKind kind, bool upperRoute = false)
        {
            const float beamHeight = 10f;
            float above = Rand(27f, 34f);
            float safeLeft = MainRouteLandingClearance(plat);
            float usable = plat.Width - safeLeft - HazardEdgeClearance;
            float maxWidth = Math.Min(Math.Min(88f, usable), JumpableObstacleWidth(above, plat.Left));
            if (maxWidth < 42f) return;

            float beamWidth = Rand(Math.Min(58f, maxWidth), maxWidth);
            float x = Rand(plat.Left + safeLeft, plat.Right - HazardEdgeClearance - beamWidth);
            float y = plat.Top - above;
            var rect = new RectangleF(x, y, beamWidth, beamHeight);
            if ((upperRoute && !AboveMainRoute(rect.Bottom)) || !ObstacleSpaceClear(rect)) return;
            bool eventLaser = _activeEvent == RunEventKind.LaserPhase;

            float onT = eventLaser ? (0.82f + diff * 0.36f) : (0.60f + diff * 0.35f);
            float offT = eventLaser ? (0.26f + diff * 0.16f) : (0.42f + diff * 0.28f);
            if (kind == SectionKind.Hard) { onT *= 1.05f; offT *= 0.90f; }

            float tier = Math.Min(0.28f, _difficultyTier * 0.03f);
            onT *= (1f + tier);
            offT *= 1f - tier;
            offT = Math.Max(offT, (beamWidth + playerW) / RouteSpeedAt(plat.Left) + 0.10f);

            _lasers.Add(new LaserBeam
            {
                Rect = rect,
                OnTime = onT,
                OffTime = offT,
                Timer = eventLaser ? Rand(offT * 0.60f, offT) : Rand(0f, offT),
                IsOn = false
            });
        }

        private void SpawnStomper(RectangleF plat, float diff, SectionKind kind)
        {
            float w = 44f;
            float h = 44f;

            float safeLeft = MainRouteLandingClearance(plat);
            float safeRight = HazardEdgeClearance;

            float minX = plat.X + safeLeft;
            float maxX = plat.Right - safeRight - w;
            if (maxX <= minX) return;

            float x = Rand(minX, maxX);

            float downY = plat.Y - h;
            float travel = 95f + diff * 95f;
            if (kind == SectionKind.Hard) travel *= 1.15f;
            if (travel > 200f) travel = 200f;

            if (_difficultyTier >= 2) travel += 14f;

            float upY = downY - travel;
            if (upY < 20f) upY = 20f;

            RectangleF downRect = new RectangleF(x, downY, w, h);
            RectangleF upRect = new RectangleF(x, upY, w, h);
            if (downY - upY < playerH + 12f || !ObstacleSpaceClear(RectangleF.Union(upRect, downRect))) return;

            bool eventStomper = _activeEvent == RunEventKind.StomperPhase;

            float upWait = 0.70f + diff * 0.35f;
            float downWait = 0.35f + diff * 0.25f;
            float dropT = 0.22f + diff * 0.12f;
            float riseT = 0.26f + diff * 0.14f;

            if (kind == SectionKind.Hard)
            {
                upWait *= 0.92f;
                dropT *= 0.95f;
            }

            if (eventStomper)
            {
                upWait *= 0.72f;
                downWait *= 1.18f;
                dropT *= 0.88f;
            }

            float tier = Math.Min(0.20f, _difficultyTier * 0.03f);
            upWait *= 1f - tier;
            upWait = Math.Max(upWait, (w + playerW) / RouteSpeedAt(plat.Left) + 0.14f);
            downWait *= (1f - tier);

            _stompers.Add(new Stomper
            {
                Rect = upRect,
                UpRect = upRect,
                DownRect = downRect,
                State = StomperState.UpWait,
                Timer = eventStomper ? Rand(upWait * 0.35f, upWait * 0.78f) : 0f,
                UpWait = upWait,
                DownWait = downWait,
                DropTime = dropT,
                RiseTime = riseT
            });
        }

        // -------------------------------------------------
        // Upper Route (Risk/Reward) – add-on Schiene über der Hauptroute
        // -------------------------------------------------

private bool AboveMainRoute(float y)
{
    float groundTop = _platforms[0].Top;
    return y <= groundTop - 210f - playerH - MaxJumpHeightPx(JumpImpulse);
}

private void TrySpawnTopRouteAddOn(RectangleF basePlat, float groundTop, float diff, SectionKind kind)
{
    // NOTE: Ab ~180m ist diff praktisch bei 1.0 und die Plattformen werden schmaler.
    // Wenn wir hier zu hohe Breiten verlangen, sieht man die Upper-Route nie.
    if (basePlat.X - runStartX < 720f) return;
    if (basePlat.Width < 160f) return;
    if (basePlat.Y < 90f) return;

    float metersAt = (basePlat.X - runStartX) / PxPerMeter;
    if (metersAt < 0f) metersAt = 0f;

    if (metersAt < _nextTopRouteAtMeters)
        return;

    // keine Dauer-Spawn-Flut: wenn der Roll daneben geht, schieben wir das nächste Fenster nur etwas nach vorne
    float chance = 0.68f + diff * 0.20f;
    if (kind == SectionKind.Easy) chance *= 0.92f;
    if (kind == SectionKind.Hard) chance *= 1.05f;

    if (_rng.NextDouble() > chance)
    {
        // Nächstes kleines Fenster recht bald, damit es öfter "multi path" Feeling gibt.
        _nextTopRouteAtMeters = metersAt + Rand(45f, 85f);
        return;
    }

    // Mini-Event: Coin Rush (nur oben)
    bool coinRush = (_rng.NextDouble() < (0.30f + diff * 0.18f));
    if (_difficultyTier >= 4 && _rng.NextDouble() < 0.10) coinRush = true;
    if (kind == SectionKind.Easy) coinRush = coinRush && (_rng.NextDouble() < 0.85);

    float maxRise = MaxJumpHeightPx(JumpImpulse) + MaxJumpHeightPx(DoubleJumpImpulse) * 0.90f;
    float rise = 94f + diff * 38f;
    rise = Clamp(rise, 88f, Math.Min(136f, maxRise - 24f));

    float y0 = basePlat.Y - rise;
    y0 = Clamp(y0, 34f, groundTop - 145f);

    // Der Einstieg ist jetzt Pflicht. Ohne diesen Step sehen Upper-Routes zwar cool aus,
    // sind aber oft gar nicht fair erreichbar.
    float midY = Clamp(Lerp(basePlat.Y, y0, 0.55f), 40f, groundTop - 95f);
    float midW = Rand(125f, Math.Min(175f, basePlat.Width - 24f));

    float midX = basePlat.X + basePlat.Width * Rand(0.58f, 0.78f) - midW * 0.5f;
    midX = Clamp(midX, basePlat.X + 12f, basePlat.Right - midW - 12f);

    RectangleF mid = new RectangleF(midX, midY, midW, 18f);
    if (!TryAddUpperPlatform(basePlat, mid, out mid))
        return;

    // kleine Belohnung, aber nicht zu overpowered
    if (_rng.NextDouble() < 0.65)
        SpawnTopRouteCoins(mid, diff, coinRush: false);

    int count = coinRush ? (4 + _rng.Next(0, 4)) : (3 + _rng.Next(0, 3)); // Rush: 4–7, normal: 3–5

    float x = mid.Right + Rand(55f, 95f);
    float lastRight = x;

    RectangleF last = RectangleF.Empty;
    RectangleF prev = mid;

    for (int i = 0; i < count; i++)
    {
        float w = Rand(130f, 190f);
        if (i == 0) w = Rand(175f, 230f);

        // CoinRush: schmaler + fieser, weil Belohnung höher ist
        if (coinRush && i > 0)
            w = Clamp(w - Rand(10f, 28f), 120f, 200f);

        float y = y0;
        if (i > 0)
            y = Clamp(y0 + Rand(-14f, 16f), 34f, groundTop - 145f);

        if (i == 0)
        {
            x = lastRight;
        }
        else
        {
            float gap = Rand(82f, 128f) + diff * 24f;
            if (coinRush) gap += Rand(8f, 22f); // bisschen mehr Risk
            x = lastRight + gap;
        }

        RectangleF tp = new RectangleF(x, y, w, 18f);
        if (!TryAddUpperPlatform(prev, tp, out tp))
            break;

        SpawnTopRouteCoins(tp, diff, coinRush);

        TrySpawnTopRouteCeilingHazard(tp, diff, kind, coinRush);

        // CoinRush: Coins auch zwischen den Plattformen "ziehen"
        if (coinRush && i > 0 && prev.Width > 0f)
            SpawnTopRouteCoinTrail(prev, tp, diff);

        // selten: Laser nur oben (Mini-Event). Hauptroute bleibt davon unberührt.
        float laserChance = coinRush ? (0.06f + diff * 0.06f) : (0.10f + diff * 0.12f);
        if (_rng.NextDouble() < laserChance)
            SpawnLaser(tp, diff, kind, upperRoute: true);

        prev = tp;
        last = tp;
        lastRight = tp.Right;
    }

    TrySpawnTopRouteBonus(last, diff, coinRush);
    TrySpawnTopRouteReconnect(last, groundTop, diff, kind, coinRush);

    // nächstes Fenster deutlich weiter weg
    _nextTopRouteAtMeters = metersAt + (coinRush ? Rand(145f, 250f) : Rand(160f, 280f));
}

// Kleine "Himmel-Cluster": 2–3 kurze Plattformen über der Hauptroute,
// damit der Run weniger leer wirkt (wie bei Mario). Kein eigenes Event, nur Abwechslung.
private void TrySpawnSkyCluster(RectangleF basePlat, float groundTop, float diff, SectionKind kind)
{
    if (basePlat.X - runStartX < 950f) return;
    if (basePlat.Width < 150f) return;
    if (basePlat.Y < 95f) return;

    float metersAt = (basePlat.X - runStartX) / PxPerMeter;
    if (metersAt < 0f) metersAt = 0f;
    if (metersAt < 140f) return;

    float chance = 0.10f + diff * 0.08f;
    if (kind == SectionKind.Easy) chance *= 0.85f;
    if (kind == SectionKind.Hard) chance *= 1.05f;
    if (_rng.NextDouble() > chance) return;

    float rise = 54f + diff * 20f;
    float y0 = Clamp(basePlat.Y - rise, 34f, groundTop - 135f);

    int count = 2 + ((_rng.NextDouble() < 0.35) ? 1 : 0); // 2–3

    float x = basePlat.X + basePlat.Width * Rand(0.15f, 0.45f);
    float lastRight = x;
    RectangleF prev = basePlat;

    for (int i = 0; i < count; i++)
    {
        float w = Rand(110f, 165f);
        float y = Clamp(y0 + Rand(-10f, 10f), 34f, groundTop - 135f);

        if (i > 0)
        {
            float gap = Rand(70f, 115f) + diff * 22f;
            x = lastRight + gap;
        }

        RectangleF tp = new RectangleF(x, y, w, 18f);
        if (!TryAddUpperPlatform(prev, tp, out tp))
            break;

        // meistens ein paar Coins dazu, damit es sich nach "zweitem Weg" anfühlt
        if (_rng.NextDouble() < 0.70)
            SpawnTopRouteCoins(tp, diff, coinRush: false);

        // sehr selten ein Ceiling-Hazard oben (nicht übertreiben)
        if (_rng.NextDouble() < (0.08f + diff * 0.08f))
            TrySpawnTopRouteCeilingHazard(tp, diff, kind, coinRush: false);

        prev = tp;
        lastRight = tp.Right;
    }
}

private bool TryAddUpperPlatform(RectangleF from, RectangleF candidate, out RectangleF placed)
{
    placed = RectangleF.Empty;
    float rise = from.Top - candidate.Top;
    if (rise > 82f) return false;
    float farthestX = from.Right + MaxGapForDeltaUp(rise, from.Right);
    candidate.X = Math.Min(candidate.X, farthestX);
    for (int i = 0; i < 4 && candidate.Left <= farthestX; i++, candidate.X += 18f)
    {
        if (UpperPlatformBlocked(candidate)) continue;

        _topPlatforms.Add(candidate);
        placed = candidate;
        return true;
    }

    return false;
}
private bool UpperPlatformBlocked(RectangleF candidate)
{
    RectangleF check = InflateRect(candidate, 20f, 18f);
    if (IntersectsPickup(candidate) || ObstacleBounds().Any(bounds => candidate.IntersectsWith(bounds) || BlocksUpperRouteExit(candidate, bounds)))
        return true;

    for (int i = 0; i < _topPlatforms.Count; i++)
    {
        RectangleF other = InflateRect(_topPlatforms[i], 12f, 14f);
        if (check.IntersectsWith(other)) return true;
    }

    for (int i = 1; i < _platforms.Count; i++)
    {
        RectangleF other = InflateRect(_platforms[i], 8f, 8f);
        if (check.IntersectsWith(other)) return true;
    }

    for (int i = 0; i < _movingPlatforms.Count; i++)
    {
        var moving = _movingPlatforms[i];
        RectangleF range = new RectangleF(moving.MinX, moving.MinY,
            moving.MaxX - moving.MinX + moving.Rect.Width,
            moving.MaxY - moving.MinY + moving.Rect.Height);
        RectangleF other = InflateRect(range, 8f, 8f);
        if (check.IntersectsWith(other)) return true;
    }

    for (int i = 0; i < _fallingPlatforms.Count; i++)
    {
        RectangleF other = InflateRect(_fallingPlatforms[i].Rect, 8f, 8f);
        if (check.IntersectsWith(other)) return true;
    }

    return false;
}

private RectangleF InflateRect(RectangleF r, float dx, float dy)
{
    return new RectangleF(r.X - dx, r.Y - dy, r.Width + dx * 2f, r.Height + dy * 2f);
}

private void SpawnTopRouteCoins(RectangleF plat, float diff, bool coinRush)
{
    int count = coinRush ? _rng.Next(5, 10) : _rng.Next(3, 7);
    SpawnCoinRow(plat, count, plat.Top - Rand(30f, 50f), 23f, 16f);

    if (coinRush && _rng.NextDouble() < 0.60 + diff * 0.15)
        SpawnCoinRow(plat, _rng.Next(3, 7), plat.Top - 76f, 26f, 12f);
}

private void SpawnTopRouteCoinTrail(RectangleF from, RectangleF to, float diff)
{
    float x0 = from.Right - 18f;
    float x1 = to.Left + 12f;
    float distance = x1 - x0;
    int segments = (int)(distance / 24f);
    for (int i = 1; i < segments; i++)
    {
        float t = i / (float)segments;
        float x = Lerp(x0, x1, t);
        float y = Lerp(from.Top, to.Top, t) - 34f - (float)Math.Sin(t * Math.PI) * (32f + diff * 10f);
        SpawnCoin(x, y, 18f);
    }
}
private void TrySpawnTopRouteReconnect(RectangleF last, float groundTop, float diff, SectionKind kind, bool coinRush)
{
    if (last.Width <= 0f) return;

    float chance = coinRush ? 0.82f : (0.58f + diff * 0.10f);
    if (kind == SectionKind.Easy) chance *= 1.06f;
    if (kind == SectionKind.Hard) chance *= 0.95f;
    if (_rng.NextDouble() > chance) return;

    int steps = coinRush ? (2 + _rng.Next(0, 2)) : (1 + _rng.Next(0, 2));

    RectangleF prev = last;
    float x = last.Right;
    float y = last.Y;

    for (int i = 0; i < steps; i++)
    {
        float w = Rand(110f, 165f);
        float gap = Rand(70f, 115f) + diff * 18f;
        float drop = Rand(26f, 54f);

        x += gap;
        y = Clamp(y + drop, 34f, groundTop - 118f);

        RectangleF tp = new RectangleF(x, y, w, 18f);
        if (!TryAddUpperPlatform(prev, tp, out tp))
            break;

        if (_rng.NextDouble() < 0.72f)
            SpawnTopRouteCoins(tp, diff, coinRush: false);

        if (i > 0 && _rng.NextDouble() < 0.45f)
            SpawnTopRouteCoinTrail(prev, tp, diff * 0.85f);

        prev = tp;
        x = tp.Right;

        if (tp.Y >= groundTop - 145f)
            break;
    }
}

private void TrySpawnTopRouteBonus(RectangleF plat, float diff, bool coinRush)
{
    if (plat.Width <= 0f) return;

    // CoinRush: Bonus ist quasi Pflicht, damit sich das Risiko lohnt
    float chance = coinRush ? 1.0f : (0.60f + diff * 0.14f);
    if (chance > 0.97f) chance = 0.97f;

    if (_rng.NextDouble() > chance) return;

    float s = coinRush ? 26f : 24f;
    float x = plat.X + plat.Width * Rand(0.35f, 0.65f) - s * 0.5f;
    float y = plat.Y - Rand(48f, 76f);
    var rect = new RectangleF(x, y, s, s);
    if (!PickupSpaceClear(rect)) return;

    int coinReward = coinRush
        ? (8 + (int)(diff * 8f) + _rng.Next(0, 6))
        : (4 + (int)(diff * 5f) + _rng.Next(0, 4));

    int scoreReward = coinRush
        ? (420 + (int)(diff * 820f) + _rng.Next(0, 260))
        : (200 + (int)(diff * 420f) + _rng.Next(0, 160));

    // Perk: nur oben, damit man es wirklich "fühlt"
    TopBonusPerk perk = TopBonusPerk.None;
    float perkDur = 0f;

    float perkChance = coinRush ? 0.92f : (0.22f + diff * 0.18f);

    if (_rng.NextDouble() < perkChance)
    {
        double r = _rng.NextDouble();

        if (r < 0.52)
        {
            perk = TopBonusPerk.Magnet;
            perkDur = coinRush ? 4.5f : 3.5f;
        }
        else if (r < 0.88)
        {
            perk = TopBonusPerk.ScoreX2;
            perkDur = coinRush ? 3.8f : 3.0f;
        }
        else
        {
            perk = TopBonusPerk.Shield;
            perkDur = 0f;
        }
    }

    _topBonuses.Add(new TopBonusPickup
    {
        Id = _nextPickupId++,
        Rect = rect,
        Coins = coinReward,
        ScoreBonus = scoreReward,
        Perk = perk,
        PerkDuration = perkDur
    });
}


        private bool HasBlockingEventObstacleOnPlatform(RectangleF plat)
        {
            var zone = new RectangleF(plat.Left, plat.Top - 170f, plat.Width, 170f);
            return ObstacleBounds().Any(bounds => zone.IntersectsWith(bounds))
                || _checkpoints.Any(checkpoint => zone.IntersectsWith(checkpoint.Rect))
                || _pads.Any(pad => zone.IntersectsWith(pad.Rect));
        }
        private bool TrySpawnCurrentEventHazard(RectangleF plat, float diff, SectionKind kind)
        {
            if (_activeEvent == RunEventKind.LaserPhase)
            {
                int before = _lasers.Count;
                SpawnLaser(plat, diff, kind);
                return _lasers.Count > before;
            }

            if (_activeEvent == RunEventKind.StomperPhase)
            {
                int before = _stompers.Count;
                SpawnStomper(plat, diff, kind);
                return _stompers.Count > before;
            }

            return false;
        }

        private int CountCurrentEventHazardsAhead(float minX, float maxX)
        {
            int count = 0;

            if (_activeEvent == RunEventKind.LaserPhase)
            {
                for (int i = 0; i < _lasers.Count; i++)
                {
                    float x = _lasers[i].Rect.X;
                    if (x >= minX && x <= maxX) count++;
                }
            }
            else if (_activeEvent == RunEventKind.StomperPhase)
            {
                for (int i = 0; i < _stompers.Count; i++)
                {
                    float x = _stompers[i].DownRect.X;
                    if (x >= minX && x <= maxX) count++;
                }
            }

            return count;
        }

        private int SeedRunEventHazards()
        {
            // Ein Event soll direkt wie eine kleine Phase wirken, nicht wie ein einzelnes Hindernis.
            // Deshalb setzen wir mehrere passende Hindernisse auf bereits vorbereitete Plattformen voraus.

            if (_activeEvent == RunEventKind.None) return 0;
            if (_activeEvent == RunEventKind.Wind) return 0;

            _hazardCooldown = 0;

            float minX = Math.Max(playerX + 180f, cameraX + ClientSize.Width * 0.30f);
            float maxX = cameraX + ClientSize.Width + SpawnAhead + 1300f;

            int wanted = EventHazardTargetCount() - CountCurrentEventHazardsAhead(minX, maxX);
            if (wanted <= 0) return 0;

            int spawned = 0;
            float lastSpawnX = -999999f;

            var candidates = _platforms
                .Skip(1)
                .Where(p => p.X >= minX && p.X <= maxX && p.Width >= 165f)
                .OrderBy(p => p.X)
                .ToList();

            for (int pass = 0; pass < 2 && spawned < wanted; pass++)
            {
                for (int i = 0; i < candidates.Count && spawned < wanted; i++)
                {
                    RectangleF p = candidates[i];

                    if (pass == 0 && p.X < lastSpawnX + 165f) continue;
                    if (HasBlockingEventObstacleOnPlatform(p)) continue;

                    float diff = PlatformDifficulty(p.X);
                    SectionKind kind = PickSectionKind(diff);

                    if (TrySpawnCurrentEventHazard(p, diff, kind))
                    {
                        spawned++;
                        lastSpawnX = p.X;
                    }
                }
            }

            return spawned;
        }

    }
}

