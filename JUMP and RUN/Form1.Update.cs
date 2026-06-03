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
        private void UpdateGame(float dt)
        {
            AutoRunner = AppSettings.AutoRun;

            _bgTime += dt;
            if (lavaEnabled) _lavaTime += dt;

            // kleine HUD/Overlay Timer
            if (_toastTimer > 0f) { _toastTimer -= dt; if (_toastTimer < 0f) _toastTimer = 0f; }
            if (_summaryTimer > 0f) { _summaryTimer -= dt; if (_summaryTimer < 0f) _summaryTimer = 0f; }

            // PowerUp-Timer
            if (_magnetTimer > 0f) { _magnetTimer -= dt; if (_magnetTimer < 0f) _magnetTimer = 0f; }
            if (_scoreX2Timer > 0f) { _scoreX2Timer -= dt; if (_scoreX2Timer < 0f) _scoreX2Timer = 0f; }

            // Dash
            if (_dashCooldown > 0f) { _dashCooldown -= dt; if (_dashCooldown < 0f) _dashCooldown = 0f; }
            if (_dashTimer > 0f) { _dashTimer -= dt; if (_dashTimer < 0f) _dashTimer = 0f; }

            // Mini-Event Timer
            if (_eventTimer > 0f)
            {
                _eventTimer -= dt;
                if (_eventTimer <= 0f)
                {
                    var finished = _activeEvent;

                    _eventTimer = 0f;
                    _activeEvent = RunEventKind.None;
                    _windVel = 0f;
                    _eventHazardsPending = 0;

                    // Belohnung gibt es nur, wenn die komplette Phase ohne Tod überstanden wurde.
                    FinishRunEvent(finished);
                }
            }


            if (invulnTimer > 0f)
            {
                invulnTimer -= dt;
                if (invulnTimer < 0f) invulnTimer = 0f;
            }

            if (padTriggerCooldown > 0f)
            {
                padTriggerCooldown -= dt;
                if (padTriggerCooldown < 0f) padTriggerCooldown = 0f;
            }

            if (jumpBufferTimer > 0f)
            {
                jumpBufferTimer -= dt;
                if (jumpBufferTimer < 0f) jumpBufferTimer = 0f;
            }

            if (_coinComboTimer > 0f)
            {
                _coinComboTimer -= dt;
                if (_coinComboTimer <= 0f)
                {
                    _coinComboTimer = 0f;
                    _coinCombo = 0;
                }
            }

            if (onGround) coyoteTimer = CoyoteTime;
            else
            {
                coyoteTimer -= dt;
                if (coyoteTimer < 0f) coyoteTimer = 0f;
            }

            UpdateParticles(dt);
            UpdateFireballs(dt);

            UpdateMovingPlatforms(dt);

            if (_wasOnMovingLastFrame && _standingMovingIndex >= 0 && _standingMovingIndex < _movingPlatforms.Count)
            {
                var mp = _movingPlatforms[_standingMovingIndex];
                playerX += mp.LastDX;
                playerY += mp.LastDY;
            }
            _wasOnMovingLastFrame = false;
            _standingMovingIndex = -1;

            UpdateFallingPlatforms(dt);
            UpdateHazards(dt);
            UpdateLasers(dt);
            UpdateStompers(dt);

            // Speed Tier (alle 350m)
            float metersStart = CurrentRunMeters();
            _currentSpeed = SpeedAtMeters(metersStart);
            _speedTier = (int)(metersStart / MetersPerSpeedTier);
            if (_speedTier < 0) _speedTier = 0;
            if (_speedTier > 50) _speedTier = 50;

            // Bewegung: sauber beschleunigen / abbremsen statt hartes An/Aus
            float desiredVelX;

            if (AutoRunner)
            {
                desiredVelX = _currentSpeed;
                velX = desiredVelX;
            }
            else
            {
                float v = 0f;
                if (rightHeld) v += _currentSpeed;
                if (leftHeld) v -= _currentSpeed;
                if (rightHeld && leftHeld) v = 0f;
                desiredVelX = v;

                float accel;
                float decel;

                if (onGround)
                {
                    if (_onIce)
                    {
                        accel = IceAcceleration;
                        decel = IceDeceleration;
                    }
                    else
                    {
                        accel = GroundAcceleration;
                        decel = GroundDeceleration;
                    }
                }
                else
                {
                    accel = AirAcceleration;
                    decel = Math.Abs(desiredVelX) > 0.01f ? AirDeceleration : AirCoastDeceleration;

                    // in der Sprungspitze etwas mehr Kontrolle, damit Richtungswechsel luftiger wirken
                    if (Math.Abs(velY) <= ApexVelocityWindow && Math.Abs(desiredVelX) > 0.01f)
                        accel *= ApexAirAccelerationMultiplier;
                }

                bool hasInput = Math.Abs(desiredVelX) > 0.01f;
                float maxDelta = (hasInput ? accel : decel) * dt;

                // Richtungswechsel darf etwas bissiger reagieren, sonst wirkt es schnell sperrig
                if (hasInput && Math.Sign(desiredVelX) != Math.Sign(velX) && Math.Abs(velX) > 1f)
                {
                    float turnBoost = onGround ? GroundTurnBoostMultiplier : 1.12f;
                    maxDelta += decel * dt * (turnBoost - 1f);
                }

                velX = MoveTowards(velX, desiredVelX, maxDelta);
            }

            // Wind und Dash werden nur für diese Bewegung addiert.
            // velX bleibt die normale Laufgeschwindigkeit, damit sich kein Boost aufschaukelt.
            float movementVelX = velX + _windVel;

            if (_dashTimer > 0f)
                movementVelX += _dashDir * DashExtraSpeed;

            // Sprung
            if (jumpBufferTimer > 0f)
            {
                if (onGround || coyoteTimer > 0f)
                {
                    velY = -JumpImpulse;
                    onGround = false;
                    coyoteTimer = 0f;

                    airJumpsLeft = MaxAirJumps;

                    SpawnBurst(playerX + playerW * 0.5f, playerY + playerH, 10, 35f, 120f, Color.FromArgb(210, 120, 200, 255));
                    jumpBufferTimer = 0f;
                }
                else if (airJumpsLeft > 0)
                {
                    airJumpsLeft--;
                    velY = -DoubleJumpImpulse;

                    SpawnBurst(playerX + playerW * 0.5f, playerY + playerH * 0.6f, 12, 45f, 160f, Color.FromArgb(220, 255, 255, 255));
                    jumpBufferTimer = 0f;
                }
            }

            float gravityThisFrame = Gravity;

            if (velY < 0f)
            {
                if (!jumpHeld)
                    gravityThisFrame *= JumpCutGravityMultiplier;
            }
            else if (velY > 0f)
            {
                gravityThisFrame *= FallGravityMultiplier;
            }

            velY += gravityThisFrame * dt;

            float prevY = playerY;

            // X
            playerX += movementVelX * dt;
            ResolveCollisionsX(movementVelX);

            // Y
            playerY += velY * dt;
            onGround = false;
            ResolveCollisionsY(prevY);

            if (!onGround)
                TrySnapToGround();

            // nicht hinter den linken Bildschirmrand zurück
            if (!AutoRunner)
            {
                float minX = cameraX + 20f;
                if (playerX < minX) playerX = minX;
            }

            if (playerX > farthestX) farthestX = playerX;

            float metersNow = CurrentRunMeters();

            // Mini-Events (alle X Meter mal kurz etwas anders)
            TryStartRunEvent(metersNow);

            // Difficulty Tier alle 300m
            int tier = (int)(metersNow / MetersPerTier);
            if (tier < 0) tier = 0;
            if (tier > 40) tier = 40;
            _difficultyTier = tier;

            // Theme alle 300m
            int theme = (int)(metersNow / MetersPerTheme);
            if (theme < 0) theme = 0;
            if (theme > 999) theme = 999;
            _bgTheme = theme;

            // Speed Update (HUD + sanfter Übergang)
            _currentSpeed = SpeedAtMeters(metersNow);
            _speedTier = (int)(metersNow / MetersPerSpeedTier);
            if (_speedTier < 0) _speedTier = 0;
            if (_speedTier > 50) _speedTier = 50;

            UpdateRunAchievements(metersNow);

            // Score X2 Bonus (Extra-Teil separat rechnen)
            float deltaMeters = metersNow - _lastMetersForX2;
            if (deltaMeters < 0f) deltaMeters = 0f;

            if (_scoreX2Timer > 0f)
                _bonusScore += (int)(deltaMeters * 10f); // extra Meter-Punkte = 1x Basis

            _lastMetersForX2 = metersNow;

            // Score (Death-Staffel kumulativ: 100+200+400+...; darf negativ sein)
            int meterScore = (int)(metersNow * 10f);
            long deathPenaltyTotal = CalcDeathPenaltyTotal(deaths);

            long raw =
                (long)meterScore
                + (long)coinsCollected * (CoinBaseScore + CoinExtraScore)
                + (long)checkpointsReached * 500
                + (long)_bonusScore
                - deathPenaltyTotal;

            if (raw > int.MaxValue) score = int.MaxValue;
            else if (raw < int.MinValue) score = int.MinValue;
            else score = (int)raw;

            // Kamera
            float desiredCameraX = playerX - CameraOffsetX;
            if (desiredCameraX > cameraX) cameraX = desiredCameraX;
            if (cameraX < 0) cameraX = 0;

            RebaseIfNeeded();

            SpawnPlatformsIfNeeded();

            // Mega-Gap Safety-Net (jetzt korrekt, Ground ignoriert)
            SafetyNet_MegaGapFix();

            float keepBehindX = (_activeCheckpointId >= 0) ? (spawnX - 900f) : (cameraX - DespawnBehind);

            for (int i = _platforms.Count - 1; i >= 1; i--)
                if (_platforms[i].Right < cameraX - DespawnBehind && _platforms[i].Right < keepBehindX)
                    _platforms.RemoveAt(i);

            for (int i = _topPlatforms.Count - 1; i >= 0; i--)
                if (_topPlatforms[i].Right < cameraX - DespawnBehind && _topPlatforms[i].Right < keepBehindX)
                    _topPlatforms.RemoveAt(i);

            for (int i = _topBonuses.Count - 1; i >= 0; i--)
                if (_topBonuses[i].Rect.Right < cameraX - DespawnBehind && _topBonuses[i].Rect.Right < keepBehindX)
                    _topBonuses.RemoveAt(i);

            // Ice-Marker mit aufräumen, sonst wächst die Liste ewig (spätestens beim Rebase merkt man es)
            for (int i = _icePlatforms.Count - 1; i >= 0; i--)
            {
                var p = _icePlatforms[i];
                if (p.Right < cameraX - DespawnBehind && p.Right < keepBehindX)
                {
                    _icePlatformSet.Remove(p);
                    _icePlatforms.RemoveAt(i);
                }
            }

            for (int i = _fallingPlatforms.Count - 1; i >= 0; i--)
                if (_fallingPlatforms[i].Rect.Right < cameraX - DespawnBehind && _fallingPlatforms[i].Rect.Right < keepBehindX)
                    _fallingPlatforms.RemoveAt(i);

            for (int i = _movingPlatforms.Count - 1; i >= 0; i--)
                if (_movingPlatforms[i].Rect.Right < cameraX - DespawnBehind && _movingPlatforms[i].Rect.Right < keepBehindX)
                    _movingPlatforms.RemoveAt(i);

            for (int i = _hazards.Count - 1; i >= 0; i--)
                if (_hazards[i].Rect.Right < cameraX - DespawnBehind && _hazards[i].Rect.Right < keepBehindX)
                    _hazards.RemoveAt(i);

            for (int i = _lasers.Count - 1; i >= 0; i--)
                if (_lasers[i].Rect.Right < cameraX - DespawnBehind && _lasers[i].Rect.Right < keepBehindX)
                    _lasers.RemoveAt(i);

            for (int i = _stompers.Count - 1; i >= 0; i--)
                if (_stompers[i].DownRect.Right < cameraX - DespawnBehind && _stompers[i].DownRect.Right < keepBehindX)
                    _stompers.RemoveAt(i);

            for (int i = _pads.Count - 1; i >= 0; i--)
                if (_pads[i].Rect.Right < cameraX - DespawnBehind && _pads[i].Rect.Right < keepBehindX)
                    _pads.RemoveAt(i);

            for (int i = _coins.Count - 1; i >= 0; i--)
                if (_coins[i].Right < cameraX - DespawnBehind && _coins[i].Right < keepBehindX)
                    _coins.RemoveAt(i);

            for (int i = _powerups.Count - 1; i >= 0; i--)
                if (_powerups[i].Rect.Right < cameraX - DespawnBehind && _powerups[i].Rect.Right < keepBehindX)
                    _powerups.RemoveAt(i);

            for (int i = _checkpoints.Count - 1; i >= 0; i--)
                if (_checkpoints[i].Rect.Right < cameraX - DespawnBehind && _checkpoints[i].Rect.Right < keepBehindX)
                    _checkpoints.RemoveAt(i);

            RectangleF hurt = PlayerHurtRect();

            // Coin Magnet: zieht Coins in einem Radius an
            if (MagnetActive)
            {
                float px = playerX + playerW * 0.5f;
                float py = playerY + playerH * 0.5f;


                float r2 = MagnetRadius * MagnetRadius;
                for (int i = 0; i < _coins.Count; i++)
                {
                    RectangleF c = _coins[i];

                    float cx = c.X + c.Width * 0.5f;
                    float cy = c.Y + c.Height * 0.5f;

                    float dx = px - cx;
                    float dy = py - cy;
                    float dist2 = dx * dx + dy * dy;

                    if (dist2 < r2 && dist2 > 0.0001f)
                    {
                        float dist = (float)Math.Sqrt(dist2);
                        float step = MagnetPullSpeed * dt;
                        float t = Math.Min(1f, step / dist);
                        _coins[i] = new RectangleF(
                            c.X + dx * t,
                            c.Y + dy * t,
                            c.Width,
                            c.Height
                        );
                    }
                }
            }

            // PowerUps einsammeln
            for (int i = _powerups.Count - 1; i >= 0; i--)
            {
                var p = _powerups[i];
                if (!hurt.IntersectsWith(p.Rect)) continue;

                _powerups.RemoveAt(i);

                if (p.Kind == PowerUpKind.Shield)
                {
                    _shieldActive = true;
                    _shieldPickups++;
                    ShowToast("Shield aktiv (1 Hit frei)");

                    UnlockAchievementIfReady(AchievementId.PickShield, _shieldPickups >= 1);
                    UnlockAchievementIfReady(AchievementId.PickAllThree, _magnetPickups >= 1 && _shieldPickups >= 1 && _scoreX2Pickups >= 1);
                    SpawnBurst(p.Rect.X + p.Rect.Width / 2f, p.Rect.Y + p.Rect.Height / 2f, 18, 55f, 190f, Color.Cyan);
                }
                else if (p.Kind == PowerUpKind.Magnet)
                {
                    _magnetTimer = MagnetDuration;
                    _magnetPickups++;
                    ShowToast("Coin Magnet (" + MagnetDuration.ToString("0") + "s)");
                    SpawnBurst(p.Rect.X + p.Rect.Width / 2f, p.Rect.Y + p.Rect.Height / 2f, 18, 55f, 190f, Color.FromArgb(140, 255, 80));

                    UnlockAchievementIfReady(AchievementId.PickMagnet, _magnetPickups >= 1);
                    UnlockAchievementIfReady(AchievementId.PickAllThree, _magnetPickups >= 1 && _shieldPickups >= 1 && _scoreX2Pickups >= 1);
                }
                else
                {
                    _scoreX2Timer = ScoreX2Duration;
                    _scoreX2Pickups++;
                    ShowToast("Score x2 (" + ScoreX2Duration.ToString("0") + "s)");
                    SpawnBurst(p.Rect.X + p.Rect.Width / 2f, p.Rect.Y + p.Rect.Height / 2f, 18, 55f, 190f, Color.Orange);

                    UnlockAchievementIfReady(AchievementId.PickScoreX2, _scoreX2Pickups >= 1);
                    UnlockAchievementIfReady(AchievementId.PickAllThree, _magnetPickups >= 1 && _shieldPickups >= 1 && _scoreX2Pickups >= 1);
                }
            }

            // Top-Route Bonus-Pickups
            for (int i = _topBonuses.Count - 1; i >= 0; i--)
            {
                var b = _topBonuses[i];
                if (!hurt.IntersectsWith(b.Rect)) continue;

                _topBonuses.RemoveAt(i);

                if (b.Coins > 0)
                {
                    coinsCollected += b.Coins;
                    AppSettings.AddCoins(b.Coins);
                    PlayerStatsStore.AddCoins(AppSettings.PlayerName, b.Coins);
                }

                if (b.ScoreBonus != 0)
                    _bonusScore += b.ScoreBonus;

                // optionaler Perk (nur Top-Route)
                if (b.Perk == TopBonusPerk.Magnet)
                {
                    _magnetTimer = Math.Max(_magnetTimer, b.PerkDuration);
                    ShowToast($"Top-Route Bonus: +{b.Coins} Coins +{b.ScoreBonus} Score (Magnet)");
                }
                else if (b.Perk == TopBonusPerk.ScoreX2)
                {
                    _scoreX2Timer = Math.Max(_scoreX2Timer, b.PerkDuration);
                    ShowToast($"Top-Route Bonus: +{b.Coins} Coins +{b.ScoreBonus} Score (x2)");
                }
                else if (b.Perk == TopBonusPerk.Shield)
                {
                    _shieldActive = true;
                    ShowToast($"Top-Route Bonus: +{b.Coins} Coins +{b.ScoreBonus} Score (Shield)");
                }
                else
                {
                    ShowToast($"Top-Route Bonus: +{b.Coins} Coins +{b.ScoreBonus} Score");
                }

                SpawnBurst(b.Rect.X + b.Rect.Width / 2f, b.Rect.Y + b.Rect.Height / 2f, 26, 65f, 220f, Color.Magenta);
            }

            // Coins einsammeln
            for (int i = _coins.Count - 1; i >= 0; i--)
            {
                if (hurt.IntersectsWith(_coins[i]))
                {
                    var c = _coins[i];
                    _coins.RemoveAt(i);
                    coinsCollected++;
                    AppSettings.AddCoins(1);

                    PlayerStatsStore.AddCoins(AppSettings.PlayerName, 1);
                    // Coin-Combo (kurzes Zeitfenster)
                    if (_coinComboTimer > 0f) _coinCombo++;
                    else _coinCombo = 1;

                    _coinComboTimer = CoinComboWindow;
                    if (_coinCombo > _bestCoinCombo) _bestCoinCombo = _coinCombo;

                    // Achievements rund um Coins/Combos
                    UnlockAchievementIfReady(AchievementId.Coins5, coinsCollected >= 5);
                    UnlockAchievementIfReady(AchievementId.Coins10, coinsCollected >= 10);
                    UnlockAchievementIfReady(AchievementId.Coins15, coinsCollected >= 15);
                    UnlockAchievementIfReady(AchievementId.Coins20, coinsCollected >= 20);
                    UnlockAchievementIfReady(AchievementId.Coins30, coinsCollected >= 30);
                    UnlockAchievementIfReady(AchievementId.Coins40, coinsCollected >= 40);
                    UnlockAchievementIfReady(AchievementId.Coins50, coinsCollected >= 50);

                    UnlockAchievementIfReady(AchievementId.Combo3, _bestCoinCombo >= 3);
                    UnlockAchievementIfReady(AchievementId.Combo5, _bestCoinCombo >= 5);
                    UnlockAchievementIfReady(AchievementId.Combo8, _bestCoinCombo >= 8);
                    UnlockAchievementIfReady(AchievementId.Combo10, _bestCoinCombo >= 10);
                    UnlockAchievementIfReady(AchievementId.Combo12, _bestCoinCombo >= 12);
                    UnlockAchievementIfReady(AchievementId.Combo15, _bestCoinCombo >= 15);

                    // Score x2: Coin bringt extra Basis-Punkte
                    if (_scoreX2Timer > 0f)
                        _bonusScore += (CoinBaseScore + CoinExtraScore);

                    SpawnBurst(c.X + c.Width / 2f, c.Y + c.Height / 2f, 18, 55f, 190f, Color.Gold);
                }
            }

            // Hazards / Hit-Logik (Shield rettet einmal)
            if (invulnTimer <= 0f)
            {
                bool hit = false;

                for (int i = 0; i < _hazards.Count; i++)
                {
                    RectangleF hr = _hazards[i].Rect;
                    RectangleF shrunk = new RectangleF(hr.X + 2f, hr.Y + 2f, hr.Width - 4f, hr.Height - 4f);
                    if (hurt.IntersectsWith(shrunk)) { hit = true; break; }
                }

                if (!hit)
                {
                    for (int i = 0; i < _lasers.Count; i++)
                    {
                        if (!_lasers[i].IsOn) continue;
                        if (hurt.IntersectsWith(_lasers[i].Rect)) { hit = true; break; }
                    }
                }

                if (!hit)
                {
                    for (int i = 0; i < _stompers.Count; i++)
                    {
                        if (!_stompers[i].IsHazardNow()) continue;
                        if (hurt.IntersectsWith(_stompers[i].Rect)) { hit = true; break; }
                    }
                }

                if (hit)
                {
                    if (_shieldActive)
                    {
                        // Shield verbrauchen, statt Tod
                        _shieldActive = false;
                        invulnTimer = Math.Max(invulnTimer, 0.65f);
                        velY = -Math.Max(240f, Math.Abs(velY) * 0.15f); // kleiner Pop nach oben
                        _shieldSaves++;
                        ShowToast("Shield hat dich gerettet!");

                        UnlockAchievementIfReady(AchievementId.ShieldSave1, _shieldSaves >= 1);
                        SpawnBurst(playerX + playerW * 0.5f, playerY + playerH * 0.5f, 26, 70f, 220f, Color.Cyan);
                    }
                    else
                    {
                        pendingGameOver = true;
                    }
                }
            }

            // Checkpoints
            RectangleF pr = PlayerRect();
            for (int i = 0; i < _checkpoints.Count; i++)
            {
                if (onGround && pr.IntersectsWith(_checkpoints[i].Rect) && _activeCheckpointId != _checkpoints[i].Id)
                {
                    _activeCheckpointId = _checkpoints[i].Id;
                    checkpointsReached++;

                    // Streak ohne Tod
                    _checkpointStreak++;

                    UnlockAchievementIfReady(AchievementId.Checkpoints1, checkpointsReached >= 1);
                    UnlockAchievementIfReady(AchievementId.Checkpoints3, checkpointsReached >= 3);
                    UnlockAchievementIfReady(AchievementId.Checkpoints5, checkpointsReached >= 5);
                    UnlockAchievementIfReady(AchievementId.Checkpoints8, checkpointsReached >= 8);
                    UnlockAchievementIfReady(AchievementId.Checkpoints12, checkpointsReached >= 12);

                    UnlockAchievementIfReady(AchievementId.CheckpointStreak3, _checkpointStreak >= 3);
                    UnlockAchievementIfReady(AchievementId.CheckpointStreak5, _checkpointStreak >= 5);
                    UnlockAchievementIfReady(AchievementId.CheckpointStreak8, _checkpointStreak >= 8);

                    SetSpawnToSafePlatformUnderPlayer();
                    CaptureCheckpointSnapshot();
                }
            }
            if (playerY > ClientSize.Height + 260f)
                pendingGameOver = true;

            if (pendingGameOver)
                HandleDeath();

            UpdateRunMissions(CurrentRunMeters());

            UpdateTrail(dt);
            SpawnTrail(dt);
            UpdateAchievementPopups(dt);
        }

        private void UpdateMovingPlatforms(float dt)
        {
            float groundTop = ClientSize.Height - GroundHeight;
            float maxAllowedTop = groundTop - 75f;

            for (int i = 0; i < _movingPlatforms.Count; i++)
            {
                var mp = _movingPlatforms[i];
                mp.LastDX = 0f;
                mp.LastDY = 0f;

                if (mp.Horizontal)
                {
                    float nx = mp.Rect.X + (mp.Dir * mp.Speed * dt);
                    if (nx < mp.MinX) { nx = mp.MinX; mp.Dir = 1; }
                    else if (nx > mp.MaxX) { nx = mp.MaxX; mp.Dir = -1; }

                    mp.LastDX = nx - mp.Rect.X;
                    mp.Rect = new RectangleF(nx, mp.Rect.Y, mp.Rect.Width, mp.Rect.Height);
                }
                else
                {
                    if (mp.MaxY > maxAllowedTop) mp.MaxY = maxAllowedTop;
                    if (mp.MinY > mp.MaxY) mp.MinY = mp.MaxY;

                    float ny = mp.Rect.Y + (mp.Dir * mp.Speed * dt);
                    if (ny < mp.MinY) { ny = mp.MinY; mp.Dir = 1; }
                    else if (ny > mp.MaxY) { ny = mp.MaxY; mp.Dir = -1; }

                    mp.LastDY = ny - mp.Rect.Y;
                    mp.Rect = new RectangleF(mp.Rect.X, ny, mp.Rect.Width, mp.Rect.Height);
                }
            }
        }

        private void UpdateFallingPlatforms(float dt)
        {
            for (int i = _fallingPlatforms.Count - 1; i >= 0; i--)
            {
                var fp = _fallingPlatforms[i];

                if (!fp.Triggered) continue;

                fp.Timer += dt;

                if (fp.Timer >= fp.Delay)
                {
                    fp.VelY += FallingGravity * dt;
                    if (fp.VelY > FallingVelCap) fp.VelY = FallingVelCap;

                    fp.Rect = new RectangleF(fp.Rect.X, fp.Rect.Y + fp.VelY * dt, fp.Rect.Width, fp.Rect.Height);

                    if (fp.Rect.Y > ClientSize.Height + 400f)
                        _fallingPlatforms.RemoveAt(i);
                }
            }
        }
        private void UpdateHazards(float dt)
        {
            // Saw bewegt sich seitlich, DropSpike fällt von oben
            for (int i = _hazards.Count - 1; i >= 0; i--)
            {
                var h = _hazards[i];

                if (h.Kind == HazardKind.Saw)
                {
                    float nx = h.Rect.X + (h.Dir * h.MoveSpeed * dt);

                    if (nx < h.MinX) { nx = h.MinX; h.Dir = 1; }
                    else if (nx > h.MaxX) { nx = h.MaxX; h.Dir = -1; }

                    h.Rect = new RectangleF(nx, h.Rect.Y, h.Rect.Width, h.Rect.Height);
                    _hazards[i] = h;
                    continue;
                }

                if (h.Kind != HazardKind.DropSpike)
                    continue;

                // Trigger, sobald der Spieler in die Nähe kommt
                if (!h.Triggered)
                {
                    if (playerX + playerW > h.TriggerAtX)
                    {
                        h.Triggered = true;
                        h.Timer = 0f;
                    }
                    _hazards[i] = h;
                    continue;
                }

                // kurze "Warn"-Delay, dann Drop
                h.Timer += dt;

                if (!h.Landed && h.Timer >= h.Delay)
                {
                    const float dropG = 2600f;
                    const float velCap = 2100f;

                    h.VelY += dropG * dt;
                    if (h.VelY > velCap) h.VelY = velCap;

                    float ny = h.Rect.Y + h.VelY * dt;

                    if (ny >= h.TargetY)
                    {
                        ny = h.TargetY;
                        h.Landed = true;
                        h.VelY = 0f;
                    }

                    h.Rect = new RectangleF(h.Rect.X, ny, h.Rect.Width, h.Rect.Height);
                }

                // nach kurzer Zeit wieder weg, damit es nicht alles zumüllt
                if (h.Landed)
                {
                    h.Life -= dt;
                    if (h.Life <= 0f)
                    {
                        _hazards.RemoveAt(i);
                        continue;
                    }
                }

                _hazards[i] = h;
            }
        }

        private void UpdateLasers(float dt)
        {
            for (int i = 0; i < _lasers.Count; i++)
            {
                var l = _lasers[i];
                l.Timer += dt;

                if (l.IsOn)
                {
                    if (l.Timer >= l.OnTime) { l.IsOn = false; l.Timer = 0f; }
                }
                else
                {
                    if (l.Timer >= l.OffTime) { l.IsOn = true; l.Timer = 0f; }
                }
            }
        }

        private void UpdateStompers(float dt)
        {
            for (int i = 0; i < _stompers.Count; i++)
            {
                var s = _stompers[i];
                s.Timer += dt;

                if (s.State == StomperState.UpWait)
                {
                    if (s.Timer >= s.UpWait) { s.State = StomperState.Dropping; s.Timer = 0f; }
                }
                else if (s.State == StomperState.Dropping)
                {
                    float t = s.Timer / s.DropTime;
                    if (t >= 1f) { s.Rect = s.DownRect; s.State = StomperState.DownWait; s.Timer = 0f; }
                    else
                    {
                        float y = Lerp(s.UpRect.Y, s.DownRect.Y, t);
                        s.Rect = new RectangleF(s.Rect.X, y, s.Rect.Width, s.Rect.Height);
                    }
                }
                else if (s.State == StomperState.DownWait)
                {
                    if (s.Timer >= s.DownWait) { s.State = StomperState.Rising; s.Timer = 0f; }
                }
                else
                {
                    float t = s.Timer / s.RiseTime;
                    if (t >= 1f) { s.Rect = s.UpRect; s.State = StomperState.UpWait; s.Timer = 0f; }
                    else
                    {
                        float y = Lerp(s.DownRect.Y, s.UpRect.Y, t);
                        s.Rect = new RectangleF(s.Rect.X, y, s.Rect.Width, s.Rect.Height);
                    }
                }
            }
        }
        private Particle RentParticle()
        {
            if (_particlePool.Count > 0)
                return _particlePool.Pop();

            return new Particle();
        }

        private void ReturnParticle(Particle p)
        {
            if (p == null) return;

            // Pool begrenzen, sonst wächst er sinnlos (Particles sind eh gecappt).
            if (_particlePool.Count < MaxParticles)
                _particlePool.Push(p);
        }

        private void ClearParticles()
        {
            for (int i = 0; i < _particles.Count; i++)
                ReturnParticle(_particles[i]);

            _particles.Clear();
        }

        private Fireball RentFireball()
        {
            if (_fireballPool.Count > 0)
                return _fireballPool.Pop();

            return new Fireball();
        }

        private void ReturnFireball(Fireball f)
        {
            if (f == null) return;

            // Feuerbälle sind eh limitiert (55 sichtbar) -> Pool klein halten reicht völlig.
            if (_fireballPool.Count < 80)
                _fireballPool.Push(f);
        }

        private void ClearFireballs()
        {
            for (int i = 0; i < _fireballs.Count; i++)
                ReturnFireball(_fireballs[i]);

            _fireballs.Clear();
        }



        private void SpawnBurst(float worldX, float worldY, int count, float speedMin, float speedMax, Color color)
        {
            for (int i = 0; i < count; i++)
            {
                double a = _rng.NextDouble() * Math.PI * 2.0;
                float sp = Rand(speedMin, speedMax);

                float vx = (float)Math.Cos(a) * sp;
                float vy = (float)Math.Sin(a) * sp;

                var p = RentParticle();
                p.X = worldX;
                p.Y = worldY;
                p.VX = vx;
                p.VY = vy;
                p.Life = Rand(0.35f, 0.85f);
                p.Size = Rand(2.0f, 5.0f);
                p.Color = color;
                _particles.Add(p);
            }

            if (_particles.Count > MaxParticles)
            {
                int removeCount = Math.Max(0, _particles.Count - MaxParticles);
                for (int i = 0; i < removeCount; i++)
                    ReturnParticle(_particles[i]);

                _particles.RemoveRange(0, removeCount);
            }
        }

        private void SpawnTrail(float dt)
        {
            if (_rng.NextDouble() > 0.55) return;

            float x = playerX + 6f;
            float y = playerY + playerH * 0.5f;

            var p = RentParticle();
            p.X = x;
            p.Y = y;
            p.VX = Rand(-40f, -120f);
            p.VY = Rand(-30f, 30f);
            p.Life = Rand(0.20f, 0.45f);
            p.Size = Rand(1.5f, 3.2f);
            p.Color = Color.FromArgb(160, 90, 170, 255);
            _particles.Add(p);

            if (_particles.Count > MaxParticles)
            {
                int removeCount = Math.Max(0, _particles.Count - MaxParticles);
                for (int i = 0; i < removeCount; i++)
                    ReturnParticle(_particles[i]);

                _particles.RemoveRange(0, removeCount);
            }
        }

        private void UpdateParticles(float dt)
        {
            const float pGrav = 650f;
            float damp = (float)Math.Pow(0.98, dt * 60f);

            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                var p = _particles[i];

                p.Life -= dt;
                if (p.Life <= 0f) { ReturnParticle(p); _particles.RemoveAt(i); continue; }

                p.VY += pGrav * dt;
                p.X += p.VX * dt;
                p.Y += p.VY * dt;

                p.VX *= damp;
                p.VY *= damp;
            }
        }

        private void UpdateFireballs(float dt)
        {
            if (!lavaEnabled)
            {
                ClearFireballs();
                _fireballTimer = 0f;
                return;
            }

            _fireballTimer += dt;

            // kräftiger, etwas häufiger, random im View
            float tierMul = 1f + Math.Min(0.45f, _difficultyTier * 0.025f);
            float want = _nextFireballIn / tierMul;

            if (_fireballTimer >= want)
            {
                _fireballTimer = 0f;
                _nextFireballIn = Rand(0.35f, 0.80f);

                float groundTop = ClientSize.Height - GroundHeight;

                float x = cameraX + Rand(-140f, ClientSize.Width + 140f);
                float y = groundTop + Rand(6f, GroundHeight - 8f);

                var f = RentFireball();
                f.X = x;
                f.Y = y;
                f.VX = Rand(-45f, 45f);
                f.VY = -Rand(600f, 980f);
                f.Life = Rand(1.05f, 1.65f);
                f.Size = Rand(10f, 18f);
                _fireballs.Add(f);

                if (_fireballs.Count > 55)
                {
                    ReturnFireball(_fireballs[0]);
                    _fireballs.RemoveAt(0);
                }
            }

            for (int i = _fireballs.Count - 1; i >= 0; i--)
            {
                var f = _fireballs[i];
                f.Life -= dt;

                if (f.Life <= 0f) { ReturnFireball(f); _fireballs.RemoveAt(i); continue; }

                f.VY += 980f * dt;
                f.X += f.VX * dt;
                f.Y += f.VY * dt;

                if (f.Y > ClientSize.Height + 140f || f.Y < -240f)
                {
                    ReturnFireball(f);
                    _fireballs.RemoveAt(i);
                    continue;
                }
            }
        }

        private void ResolveCollisionsX(float movementVelX)
        {
            RectangleF r = PlayerRect();

            for (int i = 0; i < _platforms.Count; i++)
            {
                var p = _platforms[i];
                if (!r.IntersectsWith(p)) continue;

                if (movementVelX > 0f) playerX = p.Left - playerW;
                else if (movementVelX < 0f) playerX = p.Right;

                velX = 0f;
                r = PlayerRect();
            }

            for (int i = 0; i < _topPlatforms.Count; i++)
            {
                var p = _topPlatforms[i];
                if (!r.IntersectsWith(p)) continue;

                if (movementVelX > 0f) playerX = p.Left - playerW;
                else if (movementVelX < 0f) playerX = p.Right;

                velX = 0f;
                r = PlayerRect();
            }

            for (int i = 0; i < _fallingPlatforms.Count; i++)
            {
                var p = _fallingPlatforms[i].Rect;
                if (!r.IntersectsWith(p)) continue;

                if (movementVelX > 0f) playerX = p.Left - playerW;
                else if (movementVelX < 0f) playerX = p.Right;

                velX = 0f;
                r = PlayerRect();
            }

            for (int i = 0; i < _movingPlatforms.Count; i++)
            {
                var p = _movingPlatforms[i].Rect;
                if (!r.IntersectsWith(p)) continue;

                if (r.Bottom <= p.Top + 8f) continue;
                if (r.Top >= p.Bottom - 8f) continue;

                if (movementVelX > 0f) playerX = p.Left - playerW;
                else if (movementVelX < 0f) playerX = p.Right;

                velX = 0f;
                r = PlayerRect();
            }
        }

        private bool TrySnapToGround()
        {
            if (onGround) return false;
            if (velY < 0f) return false;
            if (velY > GroundSnapMaxFallSpeed) return false;

            RectangleF r = PlayerRect();

            for (int i = 0; i < _platforms.Count; i++)
            {
                bool isBasePlatform = (i == 0);
                bool isIce = !isBasePlatform && IsIcePlatform(_platforms[i]);
                if (TrySnapToPlatform(r, _platforms[i], isBasePlatform, isIce, false, -1))
                    return true;
            }

            for (int i = 0; i < _topPlatforms.Count; i++)
                if (TrySnapToPlatform(r, _topPlatforms[i], false, false, false, -1))
                    return true;

            for (int i = 0; i < _fallingPlatforms.Count; i++)
                if (TrySnapToPlatform(r, _fallingPlatforms[i].Rect, false, false, false, -1))
                    return true;

            for (int i = 0; i < _movingPlatforms.Count; i++)
                if (TrySnapToPlatform(r, _movingPlatforms[i].Rect, false, false, true, i))
                    return true;

            return false;
        }

        private bool TrySnapToPlatform(RectangleF playerRect, RectangleF platformRect, bool isBasePlatform, bool isIce, bool isMovingPlatform, int movingIndex)
        {
            float overlapLeft = Math.Max(playerRect.Left + 10f, platformRect.Left);
            float overlapRight = Math.Min(playerRect.Right - 10f, platformRect.Right);
            if (overlapRight - overlapLeft < GroundSnapMinOverlap) return false;

            float distToTop = platformRect.Top - playerRect.Bottom;
            if (distToTop < -1f || distToTop > GroundSnapDistance) return false;

            playerY = platformRect.Top - playerH;
            velY = 0f;
            onGround = true;
            _onIce = isIce;
            _airDashesLeft = 1;
            airJumpsLeft = MaxAirJumps;

            if (isMovingPlatform)
            {
                _wasOnMovingLastFrame = true;
                _standingMovingIndex = movingIndex;
            }

            if (isBasePlatform)
            {
                if (lavaEnabled) pendingGameOver = true;
            }
            else
            {
                lavaEnabled = true;
            }

            return true;
        }

        private void ResolveCollisionsY(float prevY)
        {
            RectangleF r = PlayerRect();
            _onIce = false;

            float prevTop = prevY;
            float prevBottom = prevY + playerH;

            for (int i = 0; i < _platforms.Count; i++)
            {
                var p = _platforms[i];
                if (!r.IntersectsWith(p)) continue;

                if (velY > 0)
                {
                    if (prevBottom <= p.Top + 10f)
                    {
                        playerY = p.Top - playerH;
                        velY = 0f;
                        onGround = true;
                        _airDashesLeft = 1;
                        if (i != 0) _onIce = IsIcePlatform(p);

                        airJumpsLeft = MaxAirJumps;

                        if (i == 0)
                        {
                            if (lavaEnabled) pendingGameOver = true;
                        }
                        else
                        {
                            lavaEnabled = true;
                        }
                    }
                }
                else if (velY < 0)
                {
                    if (prevTop >= p.Bottom - 10f)
                    {
                        playerY = p.Bottom;
                        velY = 0f;
                    }
                }

                r = PlayerRect();
            }

            // Upper Route - Plattformen (Y) - OK
            for (int i = 0; i < _topPlatforms.Count; i++)
            {
                var p = _topPlatforms[i];
                if (!r.IntersectsWith(p)) continue;

                if (velY > 0)
                {
                    if (prevBottom <= p.Top + 10f)
                    {
                        playerY = p.Top - playerH;
                        velY = 0f;
                        onGround = true;
                        _airDashesLeft = 1;
                        airJumpsLeft = MaxAirJumps;
                        lavaEnabled = true;
                    }
                }
                else if (velY < 0)
                {
                    if (prevTop >= p.Bottom - 10f)
                    {
                        playerY = p.Bottom;
                        velY = 0f;
                    }
                }

                r = PlayerRect();
            }


            for (int i = 0; i < _fallingPlatforms.Count; i++)
            {
                var fp = _fallingPlatforms[i];
                var p = fp.Rect;
                if (!r.IntersectsWith(p)) continue;

                if (velY > 0)
                {
                    if (prevBottom <= p.Top + 10f)
                    {
                        playerY = p.Top - playerH;
                        velY = 0f;
                        onGround = true;
                        _airDashesLeft = 1;
                        _onIce = false;

                        airJumpsLeft = MaxAirJumps;
                        lavaEnabled = true;

                        if (!fp.Triggered)
                        {
                            fp.Triggered = true;
                            fp.Timer = 0f;
                            fp.VelY = 0f;

                            SpawnBurst(p.X + p.Width * 0.5f, p.Y, 12, 40f, 140f, Color.SaddleBrown);
                        }
                    }
                }
                else if (velY < 0)
                {
                    if (prevTop >= p.Bottom - 10f)
                    {
                        playerY = p.Bottom;
                        velY = 0f;
                    }
                }

                r = PlayerRect();
            }

            for (int i = 0; i < _movingPlatforms.Count; i++)
            {
                var mp = _movingPlatforms[i];
                var p = mp.Rect;
                if (!r.IntersectsWith(p)) continue;

                if (velY > 0)
                {
                    if (prevBottom <= p.Top + 12f)
                    {
                        playerY = p.Top - playerH;
                        velY = 0f;
                        onGround = true;

                        airJumpsLeft = MaxAirJumps;
                        lavaEnabled = true;

                        _wasOnMovingLastFrame = true;
                        _standingMovingIndex = i;
                    }
                }
                else if (velY < 0)
                {
                    if (prevTop >= p.Bottom - 12f)
                    {
                        playerY = p.Bottom;
                        velY = 0f;
                    }
                }

                r = PlayerRect();
            }

            // Bounce pad
            if (onGround && padTriggerCooldown <= 0f)
            {
                RectangleF feet = new RectangleF(playerX + 6f, playerY + playerH - 2f, playerW - 12f, 4f);

                for (int i = 0; i < _pads.Count; i++)
                {
                    if (feet.IntersectsWith(_pads[i].Rect))
                    {
                        velY = -_pads[i].Impulse;
                        onGround = false;

                        _padBounces++;
                        UnlockAchievementIfReady(AchievementId.PadBounce1, _padBounces >= 1);
                        UnlockAchievementIfReady(AchievementId.PadBounce5, _padBounces >= 5);
                        UnlockAchievementIfReady(AchievementId.PadBounce10, _padBounces >= 10);
                        padTriggerCooldown = PadCooldown;

                        airJumpsLeft = MaxAirJumps;

                        SpawnBurst(_pads[i].Rect.X + _pads[i].Rect.Width / 2f, _pads[i].Rect.Y, 22, 60f, 220f, Color.Cyan);
                        break;
                    }
                }
            }

        }

    }
}