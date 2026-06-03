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
        private void CreateLevel()
        {
            _platforms.Clear();
            _fallingPlatforms.Clear();
            _movingPlatforms.Clear();

            _topPlatforms.Clear();
            _topBonuses.Clear();
            _nextTopRouteAtMeters = 320f;

            _hazards.Clear();
            _lasers.Clear();
            _stompers.Clear();
            _pads.Clear();

            _coins.Clear();
            ClearParticles();
            ClearFireballs();
            _powerups.Clear();
            ClearIcePlatforms();

            RefreshAchievementCache();

            _shieldActive = false;
            _magnetTimer = 0f;
            _scoreX2Timer = 0f;

            _dashCooldown = 0f;
            _dashTimer = 0f;
            _dashHeld = false;
            _dashDir = 1;
            _airDashesLeft = 1;

            _activeEvent = RunEventKind.None;
            _eventTimer = 0f;
            _nextEventAtMeters = 260f;
            _windVel = 0f;
            _eventHazardsPending = 0;

            _lastPowerupPlacedAtX = -999999f;
            _onIce = false;


            _checkpoints.Clear();
            _activeCheckpointId = -1;
            _checkpointCountThisRun = 0;
            checkpointsReached = 0;
            _lastCheckpointPlacedAtX = -999999f;

            _hazardCooldown = 2;
            _chunksSinceHard = 0;

            pendingGameOver = false;
            lavaEnabled = false;

            coinsCollected = 0;
            score = 0;
            deaths = 0;

            _bonusScore = 0;
            _lastMetersForX2 = 0f;
            _coinCombo = 0;
            _bestCoinCombo = 0;
            _coinComboTimer = 0f;
            _checkpointStreak = 0;

            _dashCount = 0;
            _airDashCount = 0;
            _padBounces = 0;

            _magnetPickups = 0;
            _shieldPickups = 0;
            _scoreX2Pickups = 0;
            _shieldSaves = 0;

            _laserEventsDone = 0;
            _stomperEventsDone = 0;
            _windEventsDone = 0;
            _eventsSurvivedThisRun = 0;
            _eventStartDeaths = 0;
            _toastText = "";
            _toastTimer = 0f;
            _hasSummary = false;
            _summaryTimer = 0f;
            StartNewRunMissions();

            invulnTimer = 0f;
            padTriggerCooldown = 0f;

            _boostNextGap = false;
            _checkpointSnapshot = null;

            _wasOnMovingLastFrame = false;
            _standingMovingIndex = -1;

            cameraX = 0f;

            _difficultyTier = 0;
            _bgTheme = 0;

            _speedTier = 0;
            _currentSpeed = BaseSpeed;

            _fireballTimer = 0f;
            _nextFireballIn = 0.65f;

            float groundTop = ClientSize.Height - GroundHeight;

            // riesen Boden-Plattform (Index 0)
            _platforms.Add(new RectangleF(-100000f, groundTop, 200000f, GroundHeight));

            RectangleF startPlat = new RectangleF(140f, groundTop - 70f, 260f, 20f);
            _platforms.Add(startPlat);

            _lastPlatformTopY = startPlat.Top;
            _lastPlatform = startPlat;
            _nextPlatformX = startPlat.Right + 110f;

            spawnX = 80f;
            spawnY = groundTop - playerH;

            runStartX = spawnX;
            farthestX = spawnX;

            ResetToSpawn();
            SpawnPlatformsIfNeeded();
        }

        private void ResetToSpawn()
        {
            playerX = spawnX;
            playerY = spawnY;
            velX = 0f;
            velY = 0f;
            onGround = false;

            pendingGameOver = false;

            invulnTimer = InvulnAfterRespawn;
            padTriggerCooldown = 0f;

            jumpHeld = false;
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;

            leftHeld = false;
            rightHeld = false;

            airJumpsLeft = MaxAirJumps;

            float groundTop = ClientSize.Height - GroundHeight;
            float groundSpawnY = groundTop - playerH;

            lavaEnabled = (spawnY < groundSpawnY - 0.5f);

            cameraX = spawnX - CameraOffsetX;
            if (cameraX < 0) cameraX = 0;

            SpawnPlatformsIfNeeded();
        }

        
        // Viewport / Scaling Fix
       
        // Problem: Wenn du auf einem anderen Monitor startest (oder Fullscreen <-> Fenster wechselst),
        // ändert sich die ClientSize. Der Boden und ALLE Y-Koordinaten im Level waren aber noch
        // auf die alte Höhe gerechnet -> Ergebnis: Spieler fällt "durch" den Boden / Plattformen wirken weg.
        //
        // Bei jeder relevanten Größenänderung shiften wir die komplette Welt in Y so,
        // dass der Boden wieder genau auf ClientSize.Height - GroundHeight liegt.
        // Damit bleibt der Run fair und du musst nicht neu starten.
        private void HandleViewportChanged(bool force = false)
        {
            if (IsDisposed) return;

            // Minimiert / winzige Größen -> in dem Zustand keine Welt verschieben.
            if (ClientSize.Width < 200 || ClientSize.Height < 200)
                return;

            // Background hängt direkt am Viewport, also immer neu.
            InitBackground();

            if (_platforms.Count == 0)
                return;

            float newGroundTop = ClientSize.Height - GroundHeight;
            float oldGroundTop = _platforms[0].Y;
            float dy = newGroundTop - oldGroundTop;

            if (!force && Math.Abs(dy) < 0.5f)
                return;

            if (Math.Abs(dy) < 0.01f)
                return;

            ShiftWorldY(dy, newGroundTop);
        }

        private static RectangleF ShiftY(RectangleF r, float dy)
            => new RectangleF(r.X, r.Y + dy, r.Width, r.Height);

        private void ShiftWorldY(float dy, float newGroundTop)
        {
            // Platforms (inkl. Boden)
            for (int i = 0; i < _platforms.Count; i++)
                _platforms[i] = ShiftY(_platforms[i], dy);

            // Upper Route
            for (int i = 0; i < _topPlatforms.Count; i++)
                _topPlatforms[i] = ShiftY(_topPlatforms[i], dy);

            for (int i = 0; i < _topBonuses.Count; i++)
            {
                var b = _topBonuses[i];
                b.Rect = ShiftY(b.Rect, dy);
            }

            // Boden exakt auf den neuen Wert setzen (Floating-Rundung vermeiden)
            _platforms[0] = new RectangleF(_platforms[0].X, newGroundTop, _platforms[0].Width, GroundHeight);

            // Falling Platforms
            for (int i = 0; i < _fallingPlatforms.Count; i++)
            {
                var fp = _fallingPlatforms[i];
                fp.Rect = ShiftY(fp.Rect, dy);
                fp.OriginalRect = ShiftY(fp.OriginalRect, dy);
                _fallingPlatforms[i] = fp;
            }

            // Moving Platforms
            for (int i = 0; i < _movingPlatforms.Count; i++)
            {
                var mp = _movingPlatforms[i];
                mp.Rect = ShiftY(mp.Rect, dy);
                mp.OriginalRect = ShiftY(mp.OriginalRect, dy);
                mp.MinY += dy;
                mp.MaxY += dy;
                _movingPlatforms[i] = mp;
            }

            // Hazards
            for (int i = 0; i < _hazards.Count; i++)
            {
                var h = _hazards[i];
                h.Rect = ShiftY(h.Rect, dy);

                if (h.Kind == HazardKind.DropSpike)
                    h.TargetY += dy;

                _hazards[i] = h;
            }

            // Lasers
            for (int i = 0; i < _lasers.Count; i++)
            {
                var l = _lasers[i];
                l.Rect = ShiftY(l.Rect, dy);
                _lasers[i] = l;
            }

            // Stompers
            for (int i = 0; i < _stompers.Count; i++)
            {
                var s = _stompers[i];
                s.Rect = ShiftY(s.Rect, dy);
                s.UpRect = ShiftY(s.UpRect, dy);
                s.DownRect = ShiftY(s.DownRect, dy);
                _stompers[i] = s;
            }

            // Pads
            for (int i = 0; i < _pads.Count; i++)
            {
                var p = _pads[i];
                p.Rect = ShiftY(p.Rect, dy);
                _pads[i] = p;
            }

            // Coins
            for (int i = 0; i < _coins.Count; i++)
                _coins[i] = ShiftY(_coins[i], dy);

            // PowerUps
            for (int i = 0; i < _powerups.Count; i++)
            {
                var pu = _powerups[i];
                pu.Rect = ShiftY(pu.Rect, dy);
                _powerups[i] = pu;
            }

            // Ice platforms marker
            for (int i = 0; i < _icePlatforms.Count; i++)
                _icePlatforms[i] = ShiftY(_icePlatforms[i], dy);

            RebuildIcePlatformSet();

            // Checkpoints
            for (int i = 0; i < _checkpoints.Count; i++)
            {
                var cp = _checkpoints[i];
                cp.Rect = ShiftY(cp.Rect, dy);
                _checkpoints[i] = cp;
            }

            // Spawns / Player
            spawnY += dy;
            playerY += dy;

            // Generator state (für saubere zukünftige Spawns)
            _lastPlatformTopY += dy;
            _lastPlatform = ShiftY(_lastPlatform, dy);

            // Checkpoint-Snapshot (damit Respawn nach Resize nicht wieder "falsch" ist)
            if (_checkpointSnapshot != null)
                ShiftSnapshotY(_checkpointSnapshot, dy);

            // Sicherheits-Clamps (keine Teleports unter den Boden)
            float floorY = newGroundTop - playerH;
            if (spawnY > floorY) spawnY = floorY;
            if (playerY > floorY) playerY = floorY;
        }

        private void ShiftSnapshotY(CheckpointSnapshot snap, float dy)
        {
            snap.SpawnY += dy;
            snap.LastPlatformTopY += dy;
            snap.LastPlatform = ShiftY(snap.LastPlatform, dy);

            for (int i = 0; i < snap.Platforms.Count; i++)
                snap.Platforms[i] = ShiftY(snap.Platforms[i], dy);

            for (int i = 0; i < snap.FallingPlatforms.Count; i++)
            {
                var fp = snap.FallingPlatforms[i];
                fp.Rect = ShiftY(fp.Rect, dy);
                fp.OriginalRect = ShiftY(fp.OriginalRect, dy);
                snap.FallingPlatforms[i] = fp;
            }

            for (int i = 0; i < snap.MovingPlatforms.Count; i++)
            {
                var mp = snap.MovingPlatforms[i];
                mp.Rect = ShiftY(mp.Rect, dy);
                mp.OriginalRect = ShiftY(mp.OriginalRect, dy);
                mp.MinY += dy;
                mp.MaxY += dy;
                snap.MovingPlatforms[i] = mp;
            }

            for (int i = 0; i < snap.Hazards.Count; i++)
            {
                var h = snap.Hazards[i];
                h.Rect = ShiftY(h.Rect, dy);

                if (h.Kind == HazardKind.DropSpike)
                    h.TargetY += dy;

                snap.Hazards[i] = h;
            }

            for (int i = 0; i < snap.Lasers.Count; i++)
            {
                var l = snap.Lasers[i];
                l.Rect = ShiftY(l.Rect, dy);
                snap.Lasers[i] = l;
            }

            for (int i = 0; i < snap.Stompers.Count; i++)
            {
                var s = snap.Stompers[i];
                s.Rect = ShiftY(s.Rect, dy);
                s.UpRect = ShiftY(s.UpRect, dy);
                s.DownRect = ShiftY(s.DownRect, dy);
                snap.Stompers[i] = s;
            }

            for (int i = 0; i < snap.Pads.Count; i++)
            {
                var p = snap.Pads[i];
                p.Rect = ShiftY(p.Rect, dy);
                snap.Pads[i] = p;
            }

            for (int i = 0; i < snap.Coins.Count; i++)
                snap.Coins[i] = ShiftY(snap.Coins[i], dy);

            for (int i = 0; i < snap.PowerUps.Count; i++)
            {
                var pu = snap.PowerUps[i];
                pu.Rect = ShiftY(pu.Rect, dy);
                snap.PowerUps[i] = pu;
            }

            for (int i = 0; i < snap.IcePlatforms.Count; i++)
                snap.IcePlatforms[i] = ShiftY(snap.IcePlatforms[i], dy);
        }

        private void CaptureCheckpointSnapshot()
        {
            if (_activeCheckpointId < 0) return;

            float left = spawnX - CpSnapBehind;
            float generatedRight = cameraX + ClientSize.Width + SpawnAhead + 400f;
            float right = Math.Max(spawnX + CpSnapAhead, generatedRight);

            var snap = new CheckpointSnapshot
            {
                SpawnX = spawnX,
                SpawnY = spawnY,
                NextPlatformX = _nextPlatformX,
                LastPlatformTopY = _lastPlatformTopY,
                LastPlatform = _lastPlatform,
                ChunksSinceHard = _chunksSinceHard,
                HazardCooldown = _hazardCooldown,
                BoostNextGap = false
            };

            for (int i = 1; i < _platforms.Count; i++)
            {
                var p = _platforms[i];
                if (p.Right >= left && p.X <= right) snap.Platforms.Add(p);
            }

            for (int i = 0; i < _fallingPlatforms.Count; i++)
            {
                var p = _fallingPlatforms[i].OriginalRect;
                if (p.Right >= left && p.X <= right)
                    snap.FallingPlatforms.Add(_fallingPlatforms[i].CloneReset());
            }

            for (int i = 0; i < _movingPlatforms.Count; i++)
            {
                var p = _movingPlatforms[i].OriginalRect;
                if (p.Right >= left && p.X <= right)
                    snap.MovingPlatforms.Add(_movingPlatforms[i].CloneReset());
            }

            for (int i = 0; i < _hazards.Count; i++)
            {
                var h = _hazards[i].Rect;
                if (h.Right >= left && h.X <= right)
                    snap.Hazards.Add(_hazards[i].Clone());
            }

            for (int i = 0; i < _lasers.Count; i++)
            {
                var l = _lasers[i].Rect;
                if (l.Right >= left && l.X <= right)
                    snap.Lasers.Add(_lasers[i].CloneReset());
            }

            for (int i = 0; i < _stompers.Count; i++)
            {
                var s = _stompers[i].DownRect;
                if (s.Right >= left && s.X <= right)
                    snap.Stompers.Add(_stompers[i].CloneReset());
            }

            for (int i = 0; i < _pads.Count; i++)
            {
                var p = _pads[i].Rect;
                if (p.Right >= left && p.X <= right)
                    snap.Pads.Add(_pads[i].Clone());
            }

            for (int i = 0; i < _coins.Count; i++)
            {
                var c = _coins[i];
                if (c.Right >= left && c.X <= right)
                    snap.Coins.Add(c);
            }

            _checkpointSnapshot = snap;

            SpawnBurst(spawnX, spawnY + playerH * 0.5f, 22, 50f, 170f, Color.Lime);

            // PowerUps im Snapshot mitnehmen
            for (int i = 0; i < _powerups.Count; i++)
            {
                var p = _powerups[i].Rect;
                if (p.Right >= left && p.X <= right)
                    snap.PowerUps.Add(new PowerUpPickup { Kind = _powerups[i].Kind, Rect = _powerups[i].Rect });
            }

            // Ice-Plattformen im Snapshot mitnehmen
            for (int i = 0; i < _icePlatforms.Count; i++)
            {
                var p = _icePlatforms[i];
                if (p.Right >= left && p.X <= right)
                    snap.IcePlatforms.Add(p);
            }

        }

        // FIX: Nach Restore Generator-State neu aus der aktuellen Welt aufbauen,
        // damit _nextPlatformX / _lastPlatform nicht in eine "Mega-Gap"-Situation laufen.
        private void RebuildGeneratorStateFromWorld()
        {
            float groundTop = ClientSize.Height - GroundHeight;

            bool found = false;
            RectangleF last = RectangleF.Empty;
            float farRight = float.MinValue;

            // Statische Plattformen (OHNE Ground: Index 0 ignorieren)
            for (int i = 1; i < _platforms.Count; i++)
            {
                var p = _platforms[i];
                if (p.Y >= groundTop - 1f) continue; // nur jumpbare Plattformen
                if (p.Right > farRight)
                {
                    farRight = p.Right;
                    last = p;
                    found = true;
                }
            }

            // Falling
            for (int i = 0; i < _fallingPlatforms.Count; i++)
            {
                var p = _fallingPlatforms[i].Rect;
                if (p.Y >= groundTop - 1f) continue;
                if (p.Right > farRight)
                {
                    farRight = p.Right;
                    last = p;
                    found = true;
                }
            }

            // Moving
            for (int i = 0; i < _movingPlatforms.Count; i++)
            {
                var p = _movingPlatforms[i].Rect;
                if (p.Y >= groundTop - 1f) continue;
                if (p.Right > farRight)
                {
                    farRight = p.Right;
                    last = p;
                    found = true;
                }
            }

            if (!found)
            {
                // Fallback: Start-Plattform, falls irgendwas schief geht
                if (_platforms.Count > 1)
                {
                    last = _platforms[1];
                    found = true;
                }
            }

            if (!found) return;

            _lastPlatform = last;
            _lastPlatformTopY = last.Top;

            // lieber konservativ, damit keine Lücken entstehen
            _nextPlatformX = last.Right + 110f;
            _boostNextGap = false;
        }

        private void RestoreCheckpointSnapshot()
        {
            if (_checkpointSnapshot == null) return;

            float groundTop = ClientSize.Height - GroundHeight;
            RectangleF ground = new RectangleF(-100000f, groundTop, 200000f, GroundHeight);

            _platforms.Clear();
            _fallingPlatforms.Clear();
            _movingPlatforms.Clear();
            _hazards.Clear();
            _lasers.Clear();
            _stompers.Clear();
            _pads.Clear();
            _coins.Clear();

            _powerups.Clear();
            for (int i = 0; i < _checkpointSnapshot.PowerUps.Count; i++)
                _powerups.Add(new PowerUpPickup { Kind = _checkpointSnapshot.PowerUps[i].Kind, Rect = _checkpointSnapshot.PowerUps[i].Rect });

            ClearIcePlatforms();
            for (int i = 0; i < _checkpointSnapshot.IcePlatforms.Count; i++)
                AddIcePlatform(_checkpointSnapshot.IcePlatforms[i]);

            // aktive PowerUps beim Respawn NICHT “mitnehmen” (fair + sauber)
            _shieldActive = false;
            _magnetTimer = 0f;
            _scoreX2Timer = 0f;

            _dashCooldown = 0f;
            _dashTimer = 0f;
            _airDashesLeft = 1;

            _activeEvent = RunEventKind.None;
            _eventTimer = 0f;
            _windVel = 0f;
            _eventHazardsPending = 0;
            _eventStartDeaths = deaths;

            _platforms.Add(ground);

            spawnX = _checkpointSnapshot.SpawnX;
            spawnY = _checkpointSnapshot.SpawnY;

            _nextPlatformX = _checkpointSnapshot.NextPlatformX;
            _lastPlatformTopY = _checkpointSnapshot.LastPlatformTopY;
            _lastPlatform = _checkpointSnapshot.LastPlatform;

            _chunksSinceHard = _checkpointSnapshot.ChunksSinceHard;
            _hazardCooldown = _checkpointSnapshot.HazardCooldown;

            _boostNextGap = _checkpointSnapshot.BoostNextGap;

            for (int i = 0; i < _checkpointSnapshot.Platforms.Count; i++)
                _platforms.Add(_checkpointSnapshot.Platforms[i]);

            for (int i = 0; i < _checkpointSnapshot.FallingPlatforms.Count; i++)
                _fallingPlatforms.Add(_checkpointSnapshot.FallingPlatforms[i].CloneReset());

            for (int i = 0; i < _checkpointSnapshot.MovingPlatforms.Count; i++)
                _movingPlatforms.Add(_checkpointSnapshot.MovingPlatforms[i].CloneReset());

            for (int i = 0; i < _checkpointSnapshot.Hazards.Count; i++)
                _hazards.Add(_checkpointSnapshot.Hazards[i].Clone());

            for (int i = 0; i < _checkpointSnapshot.Lasers.Count; i++)
                _lasers.Add(_checkpointSnapshot.Lasers[i].CloneReset());

            for (int i = 0; i < _checkpointSnapshot.Stompers.Count; i++)
                _stompers.Add(_checkpointSnapshot.Stompers[i].CloneReset());

            for (int i = 0; i < _checkpointSnapshot.Pads.Count; i++)
                _pads.Add(_checkpointSnapshot.Pads[i].Clone());

            for (int i = 0; i < _checkpointSnapshot.Coins.Count; i++)
                _coins.Add(_checkpointSnapshot.Coins[i]);

            // Generator-State aus dem Snapshot-World-State rekonstruieren
            RebuildGeneratorStateFromWorld();

            SpawnPlatformsIfNeeded();
        }

        private void HandleDeath()
        {
            deaths++;
            PlayerStatsStore.AddDeaths(AppSettings.PlayerName, 1);
            pendingGameOver = false;

            // Tod bricht Streak/Combo (sonst wäre das "am Stück" nicht fair)
            _checkpointStreak = 0;
            _coinCombo = 0;
            _coinComboTimer = 0f;

            // sofort neu berechnen, damit der Tod auch wirklich "Score kostet"
            // und auch beim RecordRun korrekt drin ist
            RecomputeScoreNow();

            SpawnBurst(playerX + playerW * 0.5f, playerY + playerH * 0.5f, 45, 80f, 260f, Color.OrangeRed);

            if (_activeCheckpointId >= 0)
            {
                RestoreCheckpointSnapshot();
                FixSpawnToNearestPlatform();
                ResetToSpawn();
                return;
            }

            // Run endet hier -> kurz Summary anzeigen (danach wird eh neu gestartet)
            CaptureRunSummary();

            RecordRunIfMeaningful();
            CreateLevel();
        }


        private RectangleF PlayerRect() => new RectangleF(playerX, playerY, playerW, playerH);
        private RectangleF PlayerHurtRect() => new RectangleF(playerX + 6f, playerY + 6f, playerW - 12f, playerH - 12f);



        private float MoveTowards(float current, float target, float maxDelta)
        {
            if (current < target)
                return Math.Min(current + maxDelta, target);

            if (current > target)
                return Math.Max(current - maxDelta, target);

            return current;
        }

        private void ShowToast(string text)
        {
            _toastText = text;
            _toastTimer = 2.2f;
        }
        private void RefreshAchievementCache()
        {
            _achievementCache.Clear();

            try
            {
                var snap = AchievementStore.GetSnapshot();
                foreach (var kv in snap)
                    if (kv.Value) _achievementCache.Add(kv.Key);
            }
            catch
            {
                // egal, Achievements sind kein Crash-Grund
            }
        }

        private void UpdateRunAchievements(float metersNow)
        {
            // Distanz
            UnlockAchievementIfReady(AchievementId.Meters100, metersNow >= 100f);
            UnlockAchievementIfReady(AchievementId.Meters250, metersNow >= 250f);
            UnlockAchievementIfReady(AchievementId.Meters500, metersNow >= 500f);
            UnlockAchievementIfReady(AchievementId.Meters750, metersNow >= 750f);
            UnlockAchievementIfReady(AchievementId.Meters1000, metersNow >= 1000f);
            UnlockAchievementIfReady(AchievementId.Meters1500, metersNow >= 1500f);
            UnlockAchievementIfReady(AchievementId.Meters2000, metersNow >= 2000f);
            UnlockAchievementIfReady(AchievementId.Meters3000, metersNow >= 3000f);
            UnlockAchievementIfReady(AchievementId.Meters4000, metersNow >= 4000f);
            UnlockAchievementIfReady(AchievementId.Meters5000, metersNow >= 5000f);
            UnlockAchievementIfReady(AchievementId.Meters7500, metersNow >= 7500f);
            UnlockAchievementIfReady(AchievementId.Meters10000, metersNow >= 10000f);

            // Distanz ohne Tod
            bool noDeath = deaths == 0;
            UnlockAchievementIfReady(AchievementId.NoDeath300m, noDeath && metersNow >= 300f);
            UnlockAchievementIfReady(AchievementId.NoDeath500m, noDeath && metersNow >= 500f);
            UnlockAchievementIfReady(AchievementId.NoDeath800m, noDeath && metersNow >= 800f);
            UnlockAchievementIfReady(AchievementId.NoDeath1200m, noDeath && metersNow >= 1200f);
            UnlockAchievementIfReady(AchievementId.NoDeath2000m, noDeath && metersNow >= 2000f);
            UnlockAchievementIfReady(AchievementId.NoDeath3000m, noDeath && metersNow >= 3000f);

            // Coins
            UnlockAchievementIfReady(AchievementId.Coins5, coinsCollected >= 5);
            UnlockAchievementIfReady(AchievementId.Coins10, coinsCollected >= 10);
            UnlockAchievementIfReady(AchievementId.Coins15, coinsCollected >= 15);
            UnlockAchievementIfReady(AchievementId.Coins20, coinsCollected >= 20);
            UnlockAchievementIfReady(AchievementId.Coins30, coinsCollected >= 30);
            UnlockAchievementIfReady(AchievementId.Coins40, coinsCollected >= 40);
            UnlockAchievementIfReady(AchievementId.Coins50, coinsCollected >= 50);

            // Coin-Combo (Best in Run)
            UnlockAchievementIfReady(AchievementId.Combo3, _bestCoinCombo >= 3);
            UnlockAchievementIfReady(AchievementId.Combo5, _bestCoinCombo >= 5);
            UnlockAchievementIfReady(AchievementId.Combo8, _bestCoinCombo >= 8);
            UnlockAchievementIfReady(AchievementId.Combo10, _bestCoinCombo >= 10);
            UnlockAchievementIfReady(AchievementId.Combo12, _bestCoinCombo >= 12);
            UnlockAchievementIfReady(AchievementId.Combo15, _bestCoinCombo >= 15);

            // Checkpoints
            UnlockAchievementIfReady(AchievementId.Checkpoints1, checkpointsReached >= 1);
            UnlockAchievementIfReady(AchievementId.Checkpoints3, checkpointsReached >= 3);
            UnlockAchievementIfReady(AchievementId.Checkpoints5, checkpointsReached >= 5);
            UnlockAchievementIfReady(AchievementId.Checkpoints8, checkpointsReached >= 8);
            UnlockAchievementIfReady(AchievementId.Checkpoints12, checkpointsReached >= 12);

            // Checkpoint-Streak
            UnlockAchievementIfReady(AchievementId.CheckpointStreak3, _checkpointStreak >= 3);
            UnlockAchievementIfReady(AchievementId.CheckpointStreak5, _checkpointStreak >= 5);
            UnlockAchievementIfReady(AchievementId.CheckpointStreak8, _checkpointStreak >= 8);

            // Difficulty Tier
            UnlockAchievementIfReady(AchievementId.Tier2, _difficultyTier >= 2);
            UnlockAchievementIfReady(AchievementId.Tier4, _difficultyTier >= 4);
            UnlockAchievementIfReady(AchievementId.Tier6, _difficultyTier >= 6);
            UnlockAchievementIfReady(AchievementId.Tier8, _difficultyTier >= 8);
            UnlockAchievementIfReady(AchievementId.Tier10, _difficultyTier >= 10);
            UnlockAchievementIfReady(AchievementId.Tier12, _difficultyTier >= 12);
            UnlockAchievementIfReady(AchievementId.Tier15, _difficultyTier >= 15);
            UnlockAchievementIfReady(AchievementId.Tier20, _difficultyTier >= 20);

            // Speed Tier
            UnlockAchievementIfReady(AchievementId.SpeedTier2, _speedTier >= 2);
            UnlockAchievementIfReady(AchievementId.SpeedTier4, _speedTier >= 4);
            UnlockAchievementIfReady(AchievementId.SpeedTier6, _speedTier >= 6);
            UnlockAchievementIfReady(AchievementId.SpeedTier8, _speedTier >= 8);
            UnlockAchievementIfReady(AchievementId.SpeedTier10, _speedTier >= 10);

            // PowerUps
            UnlockAchievementIfReady(AchievementId.PickMagnet, _magnetPickups >= 1);
            UnlockAchievementIfReady(AchievementId.PickShield, _shieldPickups >= 1);
            UnlockAchievementIfReady(AchievementId.PickScoreX2, _scoreX2Pickups >= 1);
            UnlockAchievementIfReady(AchievementId.PickAllThree, _magnetPickups >= 1 && _shieldPickups >= 1 && _scoreX2Pickups >= 1);
            UnlockAchievementIfReady(AchievementId.ShieldSave1, _shieldSaves >= 1);

            // Pads
            UnlockAchievementIfReady(AchievementId.PadBounce1, _padBounces >= 1);
            UnlockAchievementIfReady(AchievementId.PadBounce5, _padBounces >= 5);
            UnlockAchievementIfReady(AchievementId.PadBounce10, _padBounces >= 10);

            // Events
            UnlockAchievementIfReady(AchievementId.EventLaser1, _laserEventsDone >= 1);
            UnlockAchievementIfReady(AchievementId.EventStomper1, _stomperEventsDone >= 1);
            UnlockAchievementIfReady(AchievementId.EventWind1, _windEventsDone >= 1);
            UnlockAchievementIfReady(AchievementId.EventAllThree, _laserEventsDone >= 1 && _stomperEventsDone >= 1 && _windEventsDone >= 1);
        }

        private void UnlockAchievementIfReady(AchievementId id, bool condition)
        {
            if (!condition) return;

            // schneller Guard, damit wir nicht jeden Frame in den Store locken
            if (_achievementCache.Contains(id)) return;

            if (AchievementStore.Unlock(id))
            {
                _achievementCache.Add(id);
                PushAchievementPopup("Achievement freigeschaltet", AchievementStore.TitleOf(id));
            }
        }

        private void UnlockAchievement(AchievementId id)
        {
            UnlockAchievementIfReady(id, true);
        }

        private void CaptureRunSummary()
        {
            _lastSummary = new RunSummary
            {
                Meters = CurrentRunMeters(),
                Score = score,
                Coins = coinsCollected,
                Deaths = deaths,
                DeathPenaltyTotal = CalcDeathPenaltyTotal(deaths),
                BestCombo = _bestCoinCombo,
                Checkpoints = checkpointsReached,
                EventsSurvived = _eventsSurvivedThisRun,
                MissionsCompleted = _runMissionsCompletedThisRun
            };

            _summaryTimer = 3.0f;
            _hasSummary = true;
        }

        // Safety-Net gegen riesige Lücken (Generator "re-aligned" + Notfall-Plattformen)
        private void SafetyNet_MegaGapFix()
        {
            float groundTop = ClientSize.Height - GroundHeight;
            float targetX = cameraX + ClientSize.Width + SpawnAhead;

            RectangleF last = RectangleF.Empty;
            float farRight = float.MinValue;
            bool found = false;

            // WICHTIG: Ground (Index 0) ignorieren, sonst ist farRight immer riesig und der Fix triggert nie!
            for (int i = 1; i < _platforms.Count; i++)
            {
                var p = _platforms[i];
                if (p.Y >= groundTop - 1f) continue;
                if (p.Right > farRight)
                {
                    farRight = p.Right;
                    last = p;
                    found = true;
                }
            }

            for (int i = 0; i < _fallingPlatforms.Count; i++)
            {
                var p = _fallingPlatforms[i].Rect;
                if (p.Y >= groundTop - 1f) continue;
                if (p.Right > farRight)
                {
                    farRight = p.Right;
                    last = p;
                    found = true;
                }
            }

            for (int i = 0; i < _movingPlatforms.Count; i++)
            {
                var p = _movingPlatforms[i].Rect;
                if (p.Y >= groundTop - 1f) continue;
                if (p.Right > farRight)
                {
                    farRight = p.Right;
                    last = p;
                    found = true;
                }
            }

            if (!found) return;

            // wenn _nextPlatformX aus irgendeinem Grund viel weiter vorne liegt -> zurücksetzen
            if (_nextPlatformX > farRight + 800f)
            {
                _lastPlatform = last;
                _lastPlatformTopY = last.Top;
                _nextPlatformX = farRight + 110f;
                _boostNextGap = false;
            }

            // Notfall: falls wirklich vorne nichts ist, füllen wir die Strecke bis targetX
            int guard = 0;
            while (farRight < targetX - 200f && guard < 40)
            {
                float w = 220f;
                float y = Clamp(last.Top + Rand(-20f, 34f), groundTop - 230f, groundTop - 85f);

                float gap = 120f;
                float x = farRight + gap;

                RectangleF bridge = new RectangleF(x, y, w, 20f);
                _platforms.Add(bridge);

                last = bridge;
                farRight = bridge.Right;

                _lastPlatform = bridge;
                _lastPlatformTopY = bridge.Top;
                _nextPlatformX = bridge.Right + 110f;

                guard++;
            }
        }
    }
}
