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
        private void SpawnPlatformsIfNeeded()
        {
            SpawnPlatformsUntil(cameraX + ClientSize.Width + SpawnAhead);
        }

        private void SpawnPlatformsUntil(float targetX)
        {
            float groundTop = ClientSize.Height - GroundHeight;

            int safe = 0;
            while (_nextPlatformX < targetX && safe < 2000)
            {
                SpawnNextSection(groundTop);
                safe++;
            }
        }

        private void SpawnNextSection(float groundTop)
        {
            float baseDiff = (float)Math.Min(1.0, _nextPlatformX / 9000.0);
            float diff = Clamp(baseDiff + DifficultyBoost(), 0f, 1f);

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

            // Checkpoint-Logik: Hard immer versuchen, Normal gelegentlich
            if (kind == SectionKind.Hard)
                TrySpawnCheckpoint(endPlat, force: false);
            else if (kind == SectionKind.Normal && _rng.NextDouble() < 0.18 + Math.Min(0.18, _difficultyTier * 0.01))
                TrySpawnCheckpoint(endPlat, force: false);

            // kleine Garantie: wenn lange kein CP kam, dann erzwingen
            if (_nextPlatformX - _lastCheckpointPlacedAtX > 2600f)
                TrySpawnCheckpoint(endPlat, force: true);
        }

        private void TrySpawnCheckpoint(RectangleF plat, bool force)
        {
            plat = ResolveCheckpointPlatform(plat);

            if (plat.Width < 200f) return;
            if (!force && plat.X < _lastCheckpointPlacedAtX + 1600f) return;
            if (_checkpointCountThisRun >= 60) return;

            float w = 26f;
            float h = 90f;

            float x = plat.X + plat.Width * 0.70f - w / 2f;
            float padding = 18f;
            if (x < plat.X + padding) x = plat.X + padding;
            if (x + w > plat.Right - padding) x = plat.Right - padding - w;

            RectangleF cpRect = new RectangleF(x, plat.Y - h, w, h);
            _checkpoints.Add(new Checkpoint { Rect = cpRect, Id = _checkpointCountThisRun });

            _checkpointCountThisRun++;
            _lastCheckpointPlacedAtX = plat.X;
        }

        private RectangleF ResolveCheckpointPlatform(RectangleF preferred)
        {
            if (IsStaticGameplayPlatform(preferred) && !HasAnyObstacleOnPlatform(preferred))
                return preferred;

            float refX = preferred.Width > 0f ? preferred.X : _nextPlatformX;
            RectangleF best = RectangleF.Empty;
            float bestX = float.MinValue;

            for (int i = 1; i < _platforms.Count; i++)
            {
                RectangleF p = _platforms[i];
                if (p.Width < 200f) continue;
                if (p.X < refX - 1250f) continue;
                if (p.X > refX + 380f) continue;
                if (HasAnyObstacleOnPlatform(p)) continue;

                if (p.X > bestX)
                {
                    best = p;
                    bestX = p.X;
                }
            }

            return best;
        }

        private bool IsStaticGameplayPlatform(RectangleF candidate)
        {
            if (candidate.Width <= 0f) return false;

            for (int i = 1; i < _platforms.Count; i++)
            {
                RectangleF p = _platforms[i];

                if (Math.Abs(p.X - candidate.X) < 0.1f &&
                    Math.Abs(p.Y - candidate.Y) < 0.1f &&
                    Math.Abs(p.Width - candidate.Width) < 0.1f &&
                    Math.Abs(p.Height - candidate.Height) < 0.1f)
                    return true;
            }

            return false;
        }

        // Fall-Plattformen: schneller
        private const float FallingDelayMin = 0.26f;
        private const float FallingDelayRand = 0.22f;
        private const float FallingGravity = 2100f;
        private const float FallingVelCap = 1200f;

        private RectangleF SpawnOnePlatform(float groundTop, float diff, SectionKind kind, bool isEndOfSection)
        {
            float widthMin = 170f - diff * 40f;
            float widthMax = 300f - diff * 90f;

            if (kind == SectionKind.Easy) { widthMin += 30f; widthMax += 40f; }
            else if (kind == SectionKind.Hard) { widthMin -= 25f; widthMax -= 45f; }

            float width = Rand(widthMin, widthMax);
            if (width < 110f) width = 110f;

            float maxRise = 55f + diff * 20f;
            float maxDrop = 120f + diff * 160f;

            if (kind == SectionKind.Easy) { maxRise *= 0.75f; maxDrop *= 0.75f; }
            else if (kind == SectionKind.Hard) { maxRise *= 1.15f; maxDrop *= 1.10f; }

            float maxJump = MaxJumpHeightPx(JumpImpulse);
            if (maxRise > maxJump - 12f) maxRise = maxJump - 12f;
            if (maxRise < 28f) maxRise = 28f;

            float deltaY = Rand(-maxRise, maxDrop);
            if (_nextPlatformX < 800f) deltaY = Rand(-25f, 25f);

            float topY = _lastPlatformTopY + deltaY;

            float minTop = groundTop - (170f + diff * 70f);
            float maxTop = groundTop - 75f;

            topY = Clamp(topY, minTop, maxTop);

            float deltaUp = _lastPlatformTopY - topY;

            // Speed wird für die Gap-Berechnung berücksichtigt (damit 350m-Speedups fair bleiben)
            float metersAtSpawn = (_nextPlatformX - runStartX) / PxPerMeter;
            if (metersAtSpawn < 0f) metersAtSpawn = 0f;
            float speedForSpawn = SpeedAtMeters(metersAtSpawn);

            // Pads sind ein Bonus (mehr Flow), aber wir machen Gaps NICHT davon abhängig.
            // Sonst entsteht selten ein "Mega-Loch", wenn man das Pad verpasst.
            float usedImpulse = JumpImpulse;
            float maxGap = MaxGapForDeltaUp(deltaUp, usedImpulse, speedForSpawn);

            float cap = 240f + diff * 110f;
            if (kind == SectionKind.Easy) cap *= 0.80f;
            if (kind == SectionKind.Hard) cap *= 1.05f;
            if (maxGap > cap) maxGap = cap;

            int tries = 0;
            while (maxGap < 80f && tries < 6)
            {
                topY = Math.Min(topY + 18f, maxTop);
                deltaUp = _lastPlatformTopY - topY;
                maxGap = MaxGapForDeltaUp(deltaUp, usedImpulse, speedForSpawn);
                if (maxGap > cap) maxGap = cap;
                tries++;
            }

            float gapMinBase = 85f + diff * 18f;
            float gapMaxBase = 155f + diff * 60f;

            if (_nextPlatformX < 800f) { gapMinBase = 70f; gapMaxBase = 120f; }
            if (kind == SectionKind.Easy) { gapMinBase -= 12f; gapMaxBase -= 18f; }
            else if (kind == SectionKind.Hard) { gapMinBase += 22f; gapMaxBase += 55f; }

            float gapMax = Math.Min(gapMaxBase, maxGap);
            float gapMin = Math.Min(gapMinBase, gapMax - 10f);
            if (gapMin < 40f) gapMin = 40f;
            if (gapMax < 45f) gapMax = 45f;

            float bias = 0.50f;
            if (kind == SectionKind.Easy) bias = 0.35f;
            if (kind == SectionKind.Hard) bias = 0.70f;

            float gap = Lerp(Rand(gapMin, gapMax), gapMax, bias * 0.35f);

            RectangleF plat = new RectangleF(_nextPlatformX, topY, width, 20f);

            bool allowHazards = true;
            if (isEndOfSection) allowHazards = (kind != SectionKind.Hard);

            bool makeFalling = false;
            bool makeMoving = false;

            if (!isEndOfSection && plat.X > 900f && plat.Width >= 150f)
            {
                float tierMul = 1f + Math.Min(0.6f, _difficultyTier * 0.08f);

                float fallChance = (0.035f + diff * 0.08f) * tierMul;
                float moveChance = (0.040f + diff * 0.09f) * tierMul;

                if (kind == SectionKind.Hard) { fallChance *= 1.25f; moveChance *= 1.30f; }
                if (kind == SectionKind.Easy) { fallChance *= 0.70f; moveChance *= 0.70f; }

                double roll = _rng.NextDouble();
                if (roll < fallChance) makeFalling = true;
                else if (roll < fallChance + moveChance) makeMoving = true;
            }

            if (makeFalling)
            {
                _fallingPlatforms.Add(new FallingPlatform
                {
                    Rect = plat,
                    OriginalRect = plat,
                    Triggered = false,
                    Timer = 0f,
                    Delay = FallingDelayMin + Rand(0f, FallingDelayRand),
                    VelY = 0f
                });
            }
            else if (makeMoving)
            {
                bool horizontal = (_rng.NextDouble() < 0.80);

                float range = 70f + diff * 90f;
                if (kind == SectionKind.Easy) range *= 0.80f;
                if (kind == SectionKind.Hard) range *= 1.10f;
                if (range > 170f) range = 170f;

                float speed = 65f + diff * 95f;
                if (kind == SectionKind.Hard) speed *= 1.12f;

                speed *= (1f + Math.Min(0.35f, _difficultyTier * 0.05f));
                if (speed > 185f) speed = 185f;

                MovingPlatform mp = new MovingPlatform
                {
                    Rect = plat,
                    OriginalRect = plat,
                    Horizontal = horizontal,
                    Speed = speed,
                    Dir = 1
                };

                if (horizontal)
                {
                    mp.MinX = plat.X - range;
                    mp.MaxX = plat.X + range;
                    mp.MinY = plat.Y;
                    mp.MaxY = plat.Y;
                }
                else
                {
                    float vr = 30f + diff * 45f;
                    if (vr > 70f) vr = 70f;

                    mp.MinY = plat.Y - vr;
                    mp.MaxY = plat.Y + vr;
                    mp.MinX = plat.X;
                    mp.MaxX = plat.X;

                    float maxAllowedTop = groundTop - 75f;
                    if (mp.MaxY > maxAllowedTop) mp.MaxY = maxAllowedTop;
                    if (mp.MinY > mp.MaxY) mp.MinY = mp.MaxY;
                }

                _movingPlatforms.Add(mp);
            }
            else
            {
                _platforms.Add(plat);

                // Ice Plattform (nur normale Plattformen)
                if (plat.X > 950f && plat.Width >= 160f)
                {
                    float iceChance = 0.04f + diff * 0.07f;
                    if (kind == SectionKind.Hard) iceChance *= 1.15f;
                    if (_rng.NextDouble() < iceChance)
                        AddIcePlatform(plat);
                }
            }


            TrySpawnCoinOnPlatform(plat, diff, kind);

            bool hasPad = TrySpawnBouncePadOnPlatform(plat, diff, kind, isEndOfSection, makeFalling);
            _boostNextGap = false;

            if (allowHazards && !makeFalling)
                TrySpawnObstaclePack(plat, diff, kind, hasPad);

            TrySpawnPowerUpOnPlatform(plat, diff, kind, isEndOfSection, makeFalling, hasPad);

            // Upper/Multi-Route Add-Ons: auch wenn die Plattform später horizontal bewegt wird,
            // darf darüber eine Route entstehen. Falling-Plattformen meiden wir, sonst wird’s unfair.
            if (!isEndOfSection && !makeFalling)
            {
                TrySpawnTopRouteAddOn(plat, groundTop, diff, kind);
                TrySpawnSkyCluster(plat, groundTop, diff, kind);
            }


            _lastPlatformTopY = topY;
            _lastPlatform = plat;

            _nextPlatformX = plat.Right + gap;
            return plat;
        }

        private void TrySpawnCoinOnPlatform(RectangleF plat, float diff, SectionKind kind)
        {
            if (plat.X < 520f) return;

            // etwas häufiger + Cluster-Chance -> Magnet lohnt sich
            float chance = (0.14f + diff * 0.18f);
            if (chance > 0.45f) chance = 0.45f;

            if (kind == SectionKind.Easy) chance *= 1.05f;
            if (kind == SectionKind.Hard) chance *= 1.10f;

            if (_rng.NextDouble() > chance) return;

            float coinSize = 18f;

            bool edgeBias = _rng.NextDouble() < 0.65f;

            float minX = plat.X + 26f;
            float maxX = plat.Right - 26f - coinSize;
            if (maxX <= minX) return;

            float x;
            if (edgeBias)
            {
                if (_rng.NextDouble() < 0.5)
                    x = plat.X + Rand(10f, 42f);
                else
                    x = plat.Right - coinSize - Rand(10f, 42f);
            }
            else
            {
                x = Rand(minX, maxX);
            }

            float y = plat.Y - Rand(55f, 105f);
            if (_rng.NextDouble() < 0.18) y = plat.Y - Rand(35f, 55f);

            int count = 1;
            if (_rng.NextDouble() < (0.22 + diff * 0.18)) count = 2;
            if (_rng.NextDouble() < (0.10 + diff * 0.10)) count = 3;

            float spacing = 22f;
            float startX = x - (count - 1) * spacing * 0.5f;

            for (int i = 0; i < count; i++)
            {
                float cx = startX + i * spacing;
                cx = Clamp(cx, plat.X + 10f, plat.Right - coinSize - 10f);

                float cy = y;
                if (count == 3 && i == 1) cy -= 12f; // kleines "Bogen"-Pattern

                _coins.Add(new RectangleF(cx, cy, coinSize, coinSize));
            }
        }


        private bool TrySpawnBouncePadOnPlatform(RectangleF plat, float diff, SectionKind kind, bool isEnd, bool isFalling)
        {
            if (isFalling) return false;
            if (isEnd) return false;
            if (plat.X < 900f) return false;
            if (plat.Width < 180f) return false;

            float chance = 0.035f + diff * 0.08f;
            if (kind == SectionKind.Easy) chance *= 0.60f;
            if (kind == SectionKind.Hard) chance *= 1.35f;

            if (_rng.NextDouble() > chance) return false;

            float padW = 38f;
            float padH = 12f;

            float x = plat.X + plat.Width * 0.72f - padW / 2f;
            float minX = plat.X + 65f;
            float maxX = plat.Right - 65f - padW;
            x = Clamp(x, minX, maxX);

            float y = plat.Y - padH;

            _pads.Add(new BouncePad
            {
                Rect = new RectangleF(x, y, padW, padH),
                Impulse = PadImpulse
            });

            return true;
        }

        private void TrySpawnObstaclePack(RectangleF plat, float diff, SectionKind kind, bool hasPad)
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

            if (plat.X < 650f) return;
            if (plat.Width < 170f) return;

            float baseChance = 0.12f + diff * 0.26f;
            if (kind == SectionKind.Easy) baseChance *= 0.75f;
            if (kind == SectionKind.Hard) baseChance *= 1.35f;
            if (hasPad && !eventHazardPhase) baseChance *= 0.85f;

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
                else if (baseChance < 0.96f) baseChance = 0.96f;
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

            // FIX: Wenn auf der Plattform ein Pad ist, erlauben wir KEINE Surface-Hazards (Spikes/Saw/Pillar),
            // damit nichts überlappt. Lasers/Stomper sind ok (liegen nicht auf dem Boden der Plattform).
            bool surfaceHazardsAllowed = !hasPad;

            double r = _rng.NextDouble();

            // leicht mehr Laser/Stomper/Saw am Anfang, damit es nicht so leer wirkt
            if (metersAtPlat < 900f && _activeEvent == RunEventKind.None)
                r *= 0.92;

            // Mini-Events: hier wird bewusst stark gewichtet, damit es sich wirklich nach "Phase" anfühlt
            if (_activeEvent == RunEventKind.LaserPhase)
                r = r * 0.42;                 // landet fast immer im Laser-Bereich
            else if (_activeEvent == RunEventKind.StomperPhase)
                r = 0.42 + (r * 0.26);        // landet fast immer im Stomper-Bereich

            bool early = metersAtPlat < 900f;

            // Schwellen leicht runter, sonst kommen Laser/Saw am Anfang fast nie (Plattformen sind dort noch schmaler)
            // Achtung: unsere Plattform-Breite fällt ab ~180m stark ab (diff saturiert).
            // Daher: Schwellen so wählen, dass Laser/Stomper/Saw auch später noch vorkommen.
            bool canLaser = plat.Width >= (early ? 175f : 185f) && plat.X > 780f;
            bool canStomp = plat.Width >= (early ? 185f : 195f) && plat.X > 880f;
            bool canSaw = surfaceHazardsAllowed && plat.Width >= (early ? 175f : 185f) && plat.X > 720f;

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
                bool canCeiling = plat.Width >= 170f && plat.X > 720f && plat.Y > 85f;

                float ceilingChance = 0.11f + diff * 0.10f;
                if (kind == SectionKind.Easy) ceilingChance *= 0.70f;
                if (kind == SectionKind.Hard) ceilingChance *= 1.20f;
                if (metersAtPlat < 900f) ceilingChance *= 0.85f;

                // Ceiling-Hazards dürfen auch bei Pad (oben ist frei)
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

                if (!surfaceHazardsAllowed) return;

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

            float safeLeft = 80f;
            float safeRight = 60f;

            float minX = plat.X + safeLeft;
            float maxX = plat.Right - safeRight - spikeW;
            if (maxX <= minX) return;

            int maxCount = 1;
            if (plat.Width >= 220f) maxCount = 2;
            if (plat.Width >= 300f) maxCount = 3;

            if (_difficultyTier >= 2 && maxCount < 3) maxCount = Math.Min(3, maxCount + 1);

            int count = 1 + _rng.Next(0, maxCount);
            if (kind == SectionKind.Hard && maxCount >= 2 && _rng.NextDouble() < 0.35)
                count = Math.Min(maxCount, count + 1);

            float spacing = Rand(18f, 30f);
            float clusterW = count * spikeW + (count - 1) * spacing;

            float available = (maxX - minX) - clusterW;
            if (available < 0f) return;

            float startX = minX + Rand(0f, available);

            for (int i = 0; i < count; i++)
            {
                float x = startX + i * (spikeW + spacing);
                _hazards.Add(new Hazard
                {
                    Kind = HazardKind.Spikes,
                    Rect = new RectangleF(x, plat.Y - spikeH, spikeW, spikeH)
                });
            }
        }


        private void SpawnCeilingSpikes(RectangleF plat, float diff, SectionKind kind, bool risk)
        {
            float spikeW = 24f;
            float spikeH = 22f;

            // Wir blocken nie die komplette Plattform – immer ausweichbar.
            // früher waren die Safe-Margins fix -> auf schmalen Plattformen (Top-Route!) konnte
            // praktisch nie etwas platziert werden. Jetzt dynamisch, aber immer ausweichbar.
            float safeLeft = Math.Min(70f, plat.Width * 0.22f);
            float safeRight = Math.Min(70f, plat.Width * 0.22f);
            if (safeLeft < 42f) safeLeft = 42f;
            if (safeRight < 42f) safeRight = 42f;

            float minX = plat.X + safeLeft;
            float maxX = plat.Right - safeRight - spikeW;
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
                _hazards.Add(new Hazard
                {
                    Kind = HazardKind.CeilingSpikes,
                    Rect = new RectangleF(x, y, spikeW, spikeH)
                });
            }
        }

        private void SpawnDropSpike(RectangleF plat, float diff, SectionKind kind, bool risk)
        {
            float w = 26f;
            float h = 26f;

            // ebenfalls dynamisch, sonst ist DropSpike auf Top-Route unmöglich
            float safeLeft = Math.Min(78f, plat.Width * 0.24f);
            float safeRight = Math.Min(78f, plat.Width * 0.24f);
            if (safeLeft < 44f) safeLeft = 44f;
            if (safeRight < 44f) safeRight = 44f;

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
                SpawnDropSpike(plat, diff, kind, risk);
            else
                SpawnCeilingSpikes(plat, diff, kind, risk);
        }

        private void SpawnSaw(RectangleF plat, float diff, SectionKind kind)
        {
            float size = 30f;
            float y = plat.Y - size + 6f;

            float safeLeft = Math.Min(85f, plat.Width * 0.26f);
            float safeRight = Math.Min(85f, plat.Width * 0.26f);

            float minX = plat.X + safeLeft;
            float maxX = plat.Right - safeRight - size;
            if (maxX <= minX) return;

            float range = 120f + diff * 100f;
            if (kind == SectionKind.Hard) range *= 1.15f;
            if (range > (maxX - minX)) range = (maxX - minX);

            float startX = Rand(minX, maxX - range);
            float endX = startX + range;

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
            float h = 44f + diff * 18f;
            if (kind == SectionKind.Hard) h += 12f;

            if (_difficultyTier >= 3) h += 8f;

            float safeLeft = 90f;
            float safeRight = 70f;

            float minX = plat.X + safeLeft;
            float maxX = plat.Right - safeRight - w;
            if (maxX <= minX) return;

            float x = Rand(minX, maxX);
            float y = plat.Y - h;

            _hazards.Add(new Hazard
            {
                Kind = HazardKind.Pillar,
                Rect = new RectangleF(x, y, w, h)
            });
        }

        private void SpawnLaser(RectangleF plat, float diff, SectionKind kind)
        {
            float maxJump = MaxJumpHeightPx(JumpImpulse);
            float margin = 18f;

            float beamH = 10f;

            // Die Plattformen sind oft nur ~170–300px breit.
            // Vorher wurden Laser manchmal "angekündigt", konnten aber nicht platziert werden.
            // -> Breite + Ränder passen sich jetzt an die Plattform an.

            float safeLeft = Math.Min(70f, plat.Width * 0.24f);
            float safeRight = Math.Min(70f, plat.Width * 0.24f);

            float minX = plat.X + safeLeft;
            float maxX = plat.Right - safeRight;
            float usable = maxX - minX;

            if (usable < 70f) return;

            float extraW = 0f;
            if (kind == SectionKind.Hard) extraW += 18f;
            if (_difficultyTier >= 2) extraW += 10f;

            float maxBeamW = Math.Min(170f + extraW, usable);
            float minBeamW = Math.Min(105f, maxBeamW);

            if (maxBeamW < 70f) return;
            if (minBeamW < 70f) minBeamW = Math.Max(55f, maxBeamW * 0.65f);

            float beamW = Rand(minBeamW, maxBeamW);
            float x = Rand(minX, maxX - beamW);

            float minAbove = 24f;
            float maxAbove = Math.Min(60f + diff * 35f, maxJump - margin);
            if (maxAbove < minAbove) maxAbove = minAbove;

            float above = Rand(minAbove, maxAbove);
            float y = plat.Y - above;

            bool eventLaser = _activeEvent == RunEventKind.LaserPhase;

            float onT = eventLaser ? (0.82f + diff * 0.36f) : (0.60f + diff * 0.35f);
            float offT = eventLaser ? (0.26f + diff * 0.16f) : (0.42f + diff * 0.28f);
            if (kind == SectionKind.Hard) { onT *= 1.05f; offT *= 0.90f; }

            float tier = Math.Min(0.28f, _difficultyTier * 0.03f);
            onT *= (1f + tier);
            offT *= (1f - tier);

            _lasers.Add(new LaserBeam
            {
                Rect = new RectangleF(x, y, beamW, beamH),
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

            float safeLeft = Math.Min(85f, plat.Width * 0.25f);
            float safeRight = Math.Min(85f, plat.Width * 0.25f);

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
            upWait *= (1f - tier);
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

private void TrySpawnTopRouteAddOn(RectangleF basePlat, float groundTop, float diff, SectionKind kind)
{
    // NOTE: Ab ~180m ist diff praktisch bei 1.0 und die Plattformen werden schmaler.
    // Wenn wir hier zu hohe Breiten verlangen, sieht man die Upper-Route nie.
    if (basePlat.X < 720f) return;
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
    float midW = Rand(125f, 175f);

    float midX = basePlat.X + basePlat.Width * Rand(0.58f, 0.78f) - midW * 0.5f;
    midX = Clamp(midX, basePlat.X + 12f, basePlat.Right - midW - 12f);

    RectangleF mid = new RectangleF(midX, midY, midW, 18f);
    if (!TryAddUpperPlatform(mid, out mid))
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
        if (!TryAddUpperPlatform(tp, out tp))
            break;

        SpawnTopRouteCoins(tp, diff, coinRush);

        TrySpawnTopRouteCeilingHazard(tp, diff, kind, coinRush);

        // CoinRush: Coins auch zwischen den Plattformen "ziehen"
        if (coinRush && i > 0 && prev.Width > 0f)
            SpawnTopRouteCoinTrail(prev, tp, diff);

        // selten: Laser nur oben (Mini-Event). Hauptroute bleibt davon unberührt.
        float laserChance = coinRush ? (0.06f + diff * 0.06f) : (0.10f + diff * 0.12f);
        if (_rng.NextDouble() < laserChance)
            SpawnLaser(tp, diff, kind);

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
    if (basePlat.X < 950f) return;
    if (basePlat.Width < 150f) return;
    if (basePlat.Y < 95f) return;

    float metersAt = (basePlat.X - runStartX) / PxPerMeter;
    if (metersAt < 0f) metersAt = 0f;
    if (metersAt < 140f) return;

    float chance = 0.10f + diff * 0.08f;
    if (kind == SectionKind.Easy) chance *= 0.85f;
    if (kind == SectionKind.Hard) chance *= 1.05f;
    if (_rng.NextDouble() > chance) return;

    float rise = 62f + diff * 42f;
    float y0 = Clamp(basePlat.Y - rise, 34f, groundTop - 135f);

    int count = 2 + ((_rng.NextDouble() < 0.35) ? 1 : 0); // 2–3

    float x = basePlat.X + basePlat.Width * Rand(0.15f, 0.45f);
    float lastRight = x;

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
        if (!TryAddUpperPlatform(tp, out tp))
            continue;

        // meistens ein paar Coins dazu, damit es sich nach "zweitem Weg" anfühlt
        if (_rng.NextDouble() < 0.70)
            SpawnTopRouteCoins(tp, diff, coinRush: false);

        // sehr selten ein Ceiling-Hazard oben (nicht übertreiben)
        if (_rng.NextDouble() < (0.08f + diff * 0.08f))
            TrySpawnTopRouteCeilingHazard(tp, diff, kind, coinRush: false);

        lastRight = tp.Right;
    }
}

private bool TryAddUpperPlatform(RectangleF candidate, out RectangleF placed)
{
    placed = candidate;

    for (int i = 0; i < 5; i++)
    {
        if (!UpperPlatformBlocked(candidate))
        {
            _topPlatforms.Add(candidate);
            placed = candidate;
            return true;
        }

        candidate = new RectangleF(candidate.X + 42f + i * 16f, candidate.Y, candidate.Width, candidate.Height);
    }

    return false;
}

private bool UpperPlatformBlocked(RectangleF candidate)
{
    RectangleF check = InflateRect(candidate, 20f, 18f);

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
        RectangleF other = InflateRect(_movingPlatforms[i].Rect, 8f, 8f);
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
    if (plat.Width < 110f) return;

    float coinSize = 18f;

    if (!coinRush)
    {
        int count = 3 + _rng.Next(0, 4); // 3–6

        float spacing = 22f;
        float startX = plat.X + plat.Width * 0.5f - (count - 1) * spacing * 0.5f;
        float y = plat.Y - Rand(62f, 96f);

        for (int i = 0; i < count; i++)
        {
            float cx = startX + i * spacing;
            cx = Clamp(cx, plat.X + 10f, plat.Right - coinSize - 10f);

            float cy = y;
            if (count >= 5 && i == count / 2) cy -= 12f;

            _coins.Add(new RectangleF(cx, cy, coinSize, coinSize));
        }

        // kleiner extra "Bogen" oben drüber
        if (_rng.NextDouble() < (0.16f + diff * 0.12f))
        {
            float cy = plat.Y - Rand(105f, 130f);
            float mid = plat.X + plat.Width * 0.5f;

            _coins.Add(new RectangleF(mid - 10f, cy, coinSize, coinSize));
            _coins.Add(new RectangleF(mid - 32f, cy + 10f, coinSize, coinSize));
            _coins.Add(new RectangleF(mid + 12f, cy + 10f, coinSize, coinSize));
        }

        return;
    }

    // Coin Rush: deutlich mehr Coins + 1–2 Patterns
    int main = 7 + _rng.Next(0, 7); // 7–13
    float mainSpacing = 20f;
    float baseY = plat.Y - Rand(66f, 92f);
    float start = plat.X + plat.Width * 0.5f - (main - 1) * mainSpacing * 0.5f;

    for (int i = 0; i < main; i++)
    {
        float cx = start + i * mainSpacing;
        cx = Clamp(cx, plat.X + 10f, plat.Right - coinSize - 10f);

        float cy = baseY;
        if (i % 2 == 1) cy -= 6f; // kleiner "Wellen"-Look

        _coins.Add(new RectangleF(cx, cy, coinSize, coinSize));
    }

    // zweite Reihe (seltener) -> wirkt wie "Coin Shower"
    if (_rng.NextDouble() < (0.55f + diff * 0.15f))
    {
        int top = 4 + _rng.Next(0, 5); // 4–8
        float y2 = baseY - Rand(22f, 34f);
        float spacing2 = 24f;
        float s2 = plat.X + plat.Width * 0.5f - (top - 1) * spacing2 * 0.5f;

        for (int i = 0; i < top; i++)
        {
            float cx = s2 + i * spacing2;
            cx = Clamp(cx, plat.X + 10f, plat.Right - coinSize - 10f);
            float cy = y2 + (float)Math.Sin(i * 0.9f) * 6f;

            _coins.Add(new RectangleF(cx, cy, coinSize, coinSize));
        }
    }

    // Ring (selten, aber fühlt sich nach Event an)
    if (_rng.NextDouble() < (0.18f + diff * 0.12f))
    {
        float midX = plat.X + plat.Width * 0.5f;
        float midY = plat.Y - Rand(118f, 140f);

        float r = 34f + diff * 18f;
        if (r > 52f) r = 52f;

        int ring = 8;
        for (int i = 0; i < ring; i++)
        {
            double a = (Math.PI * 2.0) * (i / (double)ring);
            float cx = midX + (float)Math.Cos(a) * r - coinSize * 0.5f;
            float cy = midY + (float)Math.Sin(a) * r - coinSize * 0.5f;
            _coins.Add(new RectangleF(cx, cy, coinSize, coinSize));
        }
    }
}

private void SpawnTopRouteCoinTrail(RectangleF from, RectangleF to, float diff)
{
    float coinSize = 18f;

    float x0 = from.Right - 18f;
    float y0 = from.Y - Rand(78f, 105f);

    float x1 = to.X + 10f;
    float y1 = to.Y - Rand(78f, 105f);

    float dx = x1 - x0;
    if (dx < 80f) return;

    int count = 6 + (int)Math.Min(10, dx / 70f);
    if (count > 14) count = 14;

    for (int i = 1; i < count; i++)
    {
        float t = i / (float)count;

        float cx = Lerp(x0, x1, t);
        float cy = Lerp(y0, y1, t);

        // leichte Kurve nach oben in der Mitte
        float bump = (float)Math.Sin(t * Math.PI) * (12f + diff * 10f);
        cy -= bump;

        _coins.Add(new RectangleF(cx, cy, coinSize, coinSize));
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
        if (!TryAddUpperPlatform(tp, out tp))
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
    float y = plat.Y - Rand(86f, 118f);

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
        Rect = new RectangleF(x, y, s, s),
        Coins = coinReward,
        ScoreBonus = scoreReward,
        Perk = perk,
        PerkDuration = perkDur
    });
}


        private bool HasAnyObstacleOnPlatform(RectangleF plat)
        {
            // Ein grober Bereich über der Plattform: reicht, um Dopplungen zu vermeiden
            var zone = new RectangleF(plat.X, plat.Y - 150f, plat.Width, 170f);

            for (int i = 0; i < _pads.Count; i++)
                if (zone.IntersectsWith(_pads[i].Rect)) return true;

            for (int i = 0; i < _hazards.Count; i++)
                if (zone.IntersectsWith(_hazards[i].Rect)) return true;

            for (int i = 0; i < _lasers.Count; i++)
                if (zone.IntersectsWith(_lasers[i].Rect)) return true;

            for (int i = 0; i < _stompers.Count; i++)
            {
                if (zone.IntersectsWith(_stompers[i].Rect)) return true;
                if (zone.IntersectsWith(_stompers[i].UpRect)) return true;
                if (zone.IntersectsWith(_stompers[i].DownRect)) return true;
            }

            return false;
        }

        private bool HasBlockingEventObstacleOnPlatform(RectangleF plat)
        {
            // Für Events ignorieren wir Pads bewusst. Laser und Stomper liegen darüber und sollen die Phase nicht leer machen.
            var zone = new RectangleF(plat.X, plat.Y - 170f, plat.Width, 190f);

            for (int i = 0; i < _hazards.Count; i++)
                if (zone.IntersectsWith(_hazards[i].Rect)) return true;

            for (int i = 0; i < _lasers.Count; i++)
                if (zone.IntersectsWith(_lasers[i].Rect)) return true;

            for (int i = 0; i < _stompers.Count; i++)
            {
                if (zone.IntersectsWith(_stompers[i].Rect)) return true;
                if (zone.IntersectsWith(_stompers[i].UpRect)) return true;
                if (zone.IntersectsWith(_stompers[i].DownRect)) return true;
            }

            for (int i = 0; i < _checkpoints.Count; i++)
                if (zone.IntersectsWith(_checkpoints[i].Rect)) return true;

            return false;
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

            float minX = cameraX + ClientSize.Width * 0.30f;
            float maxX = cameraX + ClientSize.Width + SpawnAhead + 1300f;

            int wanted = EventHazardTargetCount() - CountCurrentEventHazardsAhead(minX, maxX);
            if (wanted <= 0) return 0;

            int spawned = 0;
            float lastSpawnX = -999999f;

            var candidates = _platforms
                .Skip(1)
                .Where(p => p.X >= minX && p.X <= maxX && p.Width >= 145f)
                .OrderBy(p => p.X)
                .ToList();

            for (int pass = 0; pass < 2 && spawned < wanted; pass++)
            {
                for (int i = 0; i < candidates.Count && spawned < wanted; i++)
                {
                    RectangleF p = candidates[i];

                    if (pass == 0 && p.X < lastSpawnX + 165f) continue;
                    if (HasBlockingEventObstacleOnPlatform(p)) continue;

                    float baseDiff = (float)Math.Min(1.0, p.X / 9000.0);
                    float diff = Clamp(baseDiff + DifficultyBoost(), 0f, 1f);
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

