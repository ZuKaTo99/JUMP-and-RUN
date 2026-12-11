using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
#if !MOBILE
using System.Windows.Forms;
#endif
#if !MOBILE
using System.Drawing.Drawing2D;
#endif

namespace JUMP_and_RUN
{
    public partial class Form1 : Form
    {
        private void UpdateGame(float dt)
        {
            if(_runResultPending || _runResultOpen)return;
            UpdateRunnerPose(dt);
            RunEventKind finishedEvent = UpdateRunEvent(dt);

            _bgTime += dt;
            _lavaTime += dt;

            // kleine HUD/Overlay Timer
            if (_toastTimer > 0f) { _toastTimer -= dt; if (_toastTimer < 0f) _toastTimer = 0f; }

            // PowerUp-Timer
            if (_magnetTimer > 0f) { _magnetTimer -= dt; if (_magnetTimer < 0f) _magnetTimer = 0f; }
            float scoreX2Time = Math.Min(_scoreX2Timer, dt);
            _scoreX2Timer -= scoreX2Time;

            // Dash
            if (_dashCooldown > 0f) { _dashCooldown -= dt; if (_dashCooldown < 0f) _dashCooldown = 0f; }
            if (_dashTimer > 0f) { _dashTimer -= dt; if (_dashTimer < 0f) _dashTimer = 0f; }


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

            RectangleF playerBeforePlatforms = PlayerRect();
            var carryingPlatform = _standingMovingPlatform;
            _standingMovingPlatform = null;
            UpdateMovingPlatforms(dt);

            if (carryingPlatform != null && onGround && _movingPlatforms.Contains(carryingPlatform)
                && Math.Abs(playerBeforePlatforms.Bottom - (carryingPlatform.Rect.Top - carryingPlatform.LastDY)) <= 1f
                && playerBeforePlatforms.Right > carryingPlatform.Rect.Left - carryingPlatform.LastDX
                && playerBeforePlatforms.Left < carryingPlatform.Rect.Right - carryingPlatform.LastDX)
            {
                playerX += carryingPlatform.LastDX;
                ResolveCollisionsX(carryingPlatform.LastDX, carryingPlatform);

                float beforeCarryY = playerY;
                playerY += carryingPlatform.LastDY;
                if (carryingPlatform.LastDY != 0f)
                    ResolveCollisionsY(beforeCarryY, carryingPlatform.LastDY, carryingPlatform);

                if (IsPlayerCrushedBy(carryingPlatform.Rect))
                    pendingGameOver = true;
            }
            else
                carryingPlatform = null;

            ResolveMovingPlatformPushes(playerBeforePlatforms, carryingPlatform);

            UpdateFallingPlatforms(dt);
            UpdateHazards(dt);
            UpdateLasers(dt);
            UpdateStompers(dt);

            // Tempo und Strecken-Schwierigkeit wechseln gemeinsam alle 300m.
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

            if(_dashTimer>0f)_runnerFacesLeft=_dashDir<0;
            else if(velX < -5f)_runnerFacesLeft=true;
            else if(velX > 5f)_runnerFacesLeft=false;

            // Sprung
            if (jumpBufferTimer > 0f)
            {
                if (onGround || coyoteTimer > 0f)
                {
                    velY = -JumpImpulse;
                    GameAudio.Play(GameSound.Jump);
                    _takeoffPoseTimer=0.10f;_landingPoseTimer=0f;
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
                    GameAudio.Play(GameSound.Jump);
                    _takeoffPoseTimer=0.10f;_landingPoseTimer=0f;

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
            bool wasAirborne=!onGround;
            float landingSpeed=velY;

            // X
            playerX += movementVelX * dt;
            if (ResolveCollisionsX(movementVelX))
                velX = 0f;

            // Y
            playerY += velY * dt;
            onGround = false;
            ResolveCollisionsY(prevY, velY * dt);

            if (!onGround)
                TrySnapToGround();
            if(wasAirborne && onGround)OnRunnerLanded(landingSpeed);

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
            _difficultyTier = DifficultyTierAtMeters(metersNow);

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

            if (scoreX2Time > 0f)
            {
                // Ganze Distanzpunkte vergleichen, damit kleine Schritte zusammen Punkte ergeben.
                float boostedMeters = Lerp(metersStart, metersNow, scoreX2Time / dt);
                _bonusScore += DistanceScore(boostedMeters) - DistanceScore(metersStart);
            }

            // Kamera
            float desiredCameraX = playerX - CameraOffsetX;
            if (desiredCameraX > cameraX) cameraX = desiredCameraX;

            RebaseIfNeeded();

            SpawnPlatformsIfNeeded();

            CleanupWorldBehindCamera();

            RectangleF hurt = PlayerHurtRect();

            // Coin Magnet: zieht Coins in einem Radius an
            if (MagnetActive)
            {
                float px = playerX + playerW * 0.5f;
                float py = playerY + playerH * 0.5f;


                float r2 = MagnetRadius * MagnetRadius;
                bool bonusLane=PlayerInBonusLane();
                for (int i = 0; i < _coins.Count; i++)
                {
                    var coin = _coins[i];
                    if(coin.Bonus && !bonusLane)continue;
                    RectangleF c = coin.Rect;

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
                        coin.Rect.Offset(dx * t, dy * t);
                        _coins[i] = coin;
                    }
                }
            }

            // PowerUps einsammeln
            for (int i = _powerups.Count - 1; i >= 0; i--)
            {
                var p = _powerups[i];
                if (!hurt.IntersectsWith(p.Rect)) continue;

                _powerups.RemoveAt(i);
                _checkpointSnapshot?.PowerUps.RemoveAll(savedPowerUp => savedPowerUp.Id == p.Id);
                ActivatePowerUp(p.Kind, p.Kind == PowerUpKind.Magnet ? MagnetDuration : ScoreX2Duration);

                if (p.Kind == PowerUpKind.Shield)
                {
                    ShowToast("Shield aktiv (1 Hit frei)");
                    SpawnBurst(p.Rect.X + p.Rect.Width / 2f, p.Rect.Y + p.Rect.Height / 2f, 18, 55f, 190f, Color.Cyan);
                }
                else if (p.Kind == PowerUpKind.Magnet)
                {
                    ShowToast("Coin Magnet (" + MagnetDuration.ToString("0") + "s)");
                    SpawnBurst(p.Rect.X + p.Rect.Width / 2f, p.Rect.Y + p.Rect.Height / 2f, 18, 55f, 190f, Color.FromArgb(140, 255, 80));
                }
                else
                {
                    ShowToast("Score x2 (" + ScoreX2Duration.ToString("0") + "s)");
                    SpawnBurst(p.Rect.X + p.Rect.Width / 2f, p.Rect.Y + p.Rect.Height / 2f, 18, 55f, 190f, Color.Orange);
                }
            }

            // Top-Route Bonus-Pickups
            for (int i = _topBonuses.Count - 1; i >= 0; i--)
            {
                var b = _topBonuses[i];
                if (!hurt.IntersectsWith(b.Rect)) continue;

                _topBonuses.RemoveAt(i);
                _bonusRoutesFinished++;
                GameAudio.Play(GameSound.Success);
                _checkpointSnapshot?.TopBonuses.RemoveAll(savedBonus => savedBonus.Id == b.Id);

                if (b.Coins > 0)
                {
                    coinsCollected += b.Coins;
                    _bonusCompletionCoins += b.Coins;
                    _coinsPickedUpThisRun += b.Coins;
                    AppSettings.AddCoins(b.Coins);
                    PlayerStatsStore.AddCoins(AppSettings.PlayerName, b.Coins);
                }

                if (b.ScoreBonus != 0)
                    _bonusScore += b.ScoreBonus;

                // optionaler Perk (nur Top-Route)
                if (b.Perk == TopBonusPerk.Magnet)
                {
                    ActivatePowerUp(PowerUpKind.Magnet, b.PerkDuration);
                }
                else if (b.Perk == TopBonusPerk.ScoreX2)
                {
                    ActivatePowerUp(PowerUpKind.ScoreX2, b.PerkDuration);
                }
                else if (b.Perk == TopBonusPerk.Shield)
                {
                    ActivatePowerUp(PowerUpKind.Shield, 0f);
                }

                SpawnBurst(b.Rect.X + b.Rect.Width / 2f, b.Rect.Y + b.Rect.Height / 2f, 26, 65f, 220f, Color.Magenta);
            }

            // Coins einsammeln
            for (int i = _coins.Count - 1; i >= 0; i--)
            {
                var coin = _coins[i];
                var c = coin.Rect;
                if (hurt.IntersectsWith(c))
                {
                    _coins.RemoveAt(i);
                    GameAudio.Play(GameSound.Coin);
                    _checkpointSnapshot?.Coins.RemoveAll(savedCoin => savedCoin.Id == coin.Id);
                    coinsCollected++;
                    if (coin.Bonus) _bonusPathCoins++; else _mainPathCoins++;
                    _coinsPickedUpThisRun++;
                    AppSettings.AddCoins(1);

                    PlayerStatsStore.AddCoins(AppSettings.PlayerName, 1);
                    // Coin-Combo (kurzes Zeitfenster)
                    if (_coinComboTimer > 0f) _coinCombo++;
                    else _coinCombo = 1;

                    _coinComboTimer = CoinComboWindow;
                    if (_coinCombo > _bestCoinCombo) _bestCoinCombo = _coinCombo;

                    // Score x2: Coin bringt extra Basis-Punkte
                    if (_scoreX2Timer > 0f)
                        _bonusScore += (CoinBaseScore + CoinExtraScore);

                    SpawnBurst(c.X + c.Width / 2f, c.Y + c.Height / 2f, 6, 55f, 190f, Color.Gold);
                }
            }

            // Hazards / Hit-Logik (Shield rettet einmal)
            if (invulnTimer <= 0f)
            {
                bool hit = false;

                for (int i = 0; i < _hazards.Count; i++)
                {
                    if (HazardHits(hurt, _hazards[i])) { hit = true; break; }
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
                var checkpoint = _checkpoints[i];
                if (!pendingGameOver && onGround && checkpoint.Id > _activeCheckpointId && pr.IntersectsWith(checkpoint.Rect)
                    && Math.Abs(pr.Bottom - checkpoint.Rect.Bottom) < 1f)
                {
                    _activeCheckpointId = checkpoint.Id;
                    checkpointsReached++;
                    GameAudio.Play(GameSound.Checkpoint);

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

                    spawnX = checkpoint.Rect.Left + (checkpoint.Rect.Width - playerW) * 0.5f;
                    spawnY = checkpoint.Rect.Bottom - playerH;
                    CaptureCheckpointSnapshot();
                }
            }
            if (playerY + playerH >= _platforms[0].Top)
                pendingGameOver = true;

            if (finishedEvent != RunEventKind.None)
            {
                _activeEvent = RunEventKind.None;
                _eventSection = null;
                if (!pendingGameOver)
                    FinishRunEvent(finishedEvent);
            }

            UpdateRunProgress();

            if (pendingGameOver)
                HandleDeath();

            UpdateTrail(dt);
            SpawnTrail(dt);
            UpdateAchievementPopups(dt);
        }

        private void UpdateMovingPlatforms(float dt)
        {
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
                    float ny = mp.Rect.Y + (mp.Dir * mp.Speed * dt);
                    if (ny < mp.MinY) { ny = mp.MinY; mp.Dir = 1; }
                    else if (ny > mp.MaxY) { ny = mp.MaxY; mp.Dir = -1; }

                    mp.LastDY = ny - mp.Rect.Y;
                    mp.Rect = new RectangleF(mp.Rect.X, ny, mp.Rect.Width, mp.Rect.Height);
                }
            }
        }

        private static bool HazardHits(RectangleF hurt, Hazard hazard)
        {
            RectangleF bounds = hazard.Rect;
            bounds.Inflate(-2f, -2f);
            if (bounds.Width <= 0 || bounds.Height <= 0 || !hurt.IntersectsWith(bounds)) return false;
            if (hazard.Kind == HazardKind.Saw)
            {
                float rx = bounds.Width * 0.5f, ry = bounds.Height * 0.5f;
                float cx = bounds.Left + rx, cy = bounds.Top + ry;
                float dx = (cx - Math.Max(hurt.Left, Math.Min(cx, hurt.Right))) / rx;
                float dy = (cy - Math.Max(hurt.Top, Math.Min(cy, hurt.Bottom))) / ry;
                return dx * dx + dy * dy < 1f;
            }
            if (hazard.Kind == HazardKind.Spikes || hazard.Kind == HazardKind.CeilingSpikes || hazard.Kind == HazardKind.DropSpike)
            {
                // Widest triangle cross-section within the body's vertical overlap.
                bool pointsUp = hazard.Kind == HazardKind.Spikes;
                float y = pointsUp ? Math.Min(hurt.Bottom, bounds.Bottom) : Math.Max(hurt.Top, bounds.Top);
                float half = bounds.Width * 0.5f;
                float span = half * (pointsUp ? (y - bounds.Top) / bounds.Height : (bounds.Bottom - y) / bounds.Height);
                float center = bounds.Left + half;
                return hurt.Right > center - span && hurt.Left < center + span;
            }
            return true;
        }

        private void TriggerFallingPlatform(FallingPlatform platform)
        {
            if (platform.Triggered) return;

            platform.Triggered = true;
            var p = platform.Rect;
            SpawnBurst(p.X + p.Width * 0.5f, p.Y, 12, 40f, 140f, Color.SaddleBrown);
        }

        private void CleanupWorldBehindCamera()
        {
            float despawnX = cameraX - DespawnBehind;

            for (int i = _platforms.Count - 1; i >= 1; i--)
                if (_platforms[i].Right < despawnX)
                    _platforms.RemoveAt(i);

            for (int i = _topPlatforms.Count - 1; i >= 0; i--)
                if (_topPlatforms[i].Right < despawnX)
                    _topPlatforms.RemoveAt(i);

            for (int i = _topBonuses.Count - 1; i >= 0; i--)
                if (_topBonuses[i].Rect.Right < despawnX)
                    _topBonuses.RemoveAt(i);

            // Ice-Marker mit aufräumen, sonst wächst die Liste ewig (spätestens beim Rebase merkt man es)
            for (int i = _icePlatforms.Count - 1; i >= 0; i--)
            {
                var p = _icePlatforms[i];
                if (p.Right < despawnX)
                {
                    _icePlatformSet.Remove(p);
                    _icePlatforms.RemoveAt(i);
                }
            }

            for (int i = _fallingPlatforms.Count - 1; i >= 0; i--)
                if (_fallingPlatforms[i].Rect.Right < despawnX)
                    _fallingPlatforms.RemoveAt(i);

            for (int i = _movingPlatforms.Count - 1; i >= 0; i--)
                if (_movingPlatforms[i].Rect.Right < despawnX)
                    _movingPlatforms.RemoveAt(i);

            for (int i = _hazards.Count - 1; i >= 0; i--)
                if (_hazards[i].Rect.Right < despawnX)
                    _hazards.RemoveAt(i);

            for (int i = _lasers.Count - 1; i >= 0; i--)
                if (_lasers[i].Rect.Right < despawnX)
                    _lasers.RemoveAt(i);

            for (int i = _stompers.Count - 1; i >= 0; i--)
                if (_stompers[i].DownRect.Right < despawnX)
                    _stompers.RemoveAt(i);

            for (int i = _pads.Count - 1; i >= 0; i--)
                if (_pads[i].Rect.Right < despawnX)
                    _pads.RemoveAt(i);

            for (int i = _coins.Count - 1; i >= 0; i--)
                if (_coins[i].Rect.Right < despawnX)
                    _coins.RemoveAt(i);

            for (int i = _powerups.Count - 1; i >= 0; i--)
                if (_powerups[i].Rect.Right < despawnX)
                    _powerups.RemoveAt(i);

            for (int i = _checkpoints.Count - 1; i >= 0; i--)
                if (_checkpoints[i].Rect.Right < despawnX)
                    _checkpoints.RemoveAt(i);
        }

        private bool IsPlayerCrushedBy(RectangleF platform)
        {
            RectangleF player = PlayerRect();
            // Aufliegende Füße können nach Resize oder Bewegung um wenige Float-Bits überlappen.
            const float contactTolerance = 0.01f;
            return Math.Min(player.Right, platform.Right) - Math.Max(player.Left, platform.Left) > contactTolerance
                && Math.Min(player.Bottom, platform.Bottom) - Math.Max(player.Top, platform.Top) > contactTolerance;
        }

        private void ResolveMovingPlatformPushes(RectangleF previousPlayer, MovingPlatform carryingPlatform)
        {
            foreach (var platform in _movingPlatforms)
            {
                if (platform == carryingPlatform || !PlayerRect().IntersectsWith(platform.Rect)) continue;

                RectangleF before = platform.Rect;
                before.Offset(-platform.LastDX, -platform.LastDY);
                RectangleF player = PlayerRect();
                bool pushed = false;

                if (player.Bottom > platform.Rect.Top + 8f && player.Top < platform.Rect.Bottom - 8f)
                {
                    float previousX = playerX;
                    if (platform.LastDX > 0f && previousPlayer.Left >= before.Right - 0.01f)
                        playerX = platform.Rect.Right;
                    else if (platform.LastDX < 0f && previousPlayer.Right <= before.Left + 0.01f)
                        playerX = platform.Rect.Left - playerW;

                    if (playerX != previousX)
                    {
                        ResolveCollisionsX(playerX - previousX, platform);
                        pushed = true;
                    }
                }

                if (PlayerRect().IntersectsWith(platform.Rect))
                {
                    float previousY = playerY;
                    if (platform.LastDY < 0f && previousPlayer.Bottom <= before.Top + 0.01f)
                    {
                        playerY = platform.Rect.Top - playerH;
                        ResolveCollisionsY(previousY, playerY - previousY, platform);
                        onGround = true;
                        velY = 0f;
                        _onIce = false;
                        airJumpsLeft = MaxAirJumps;
                        _airDashesLeft = 1;
                        _standingMovingPlatform = platform;
                        pushed = true;
                    }
                    else if (platform.LastDY > 0f && previousPlayer.Top >= before.Bottom - 0.01f)
                    {
                        playerY = platform.Rect.Bottom;
                        onGround = false;
                        ResolveCollisionsY(previousY, playerY - previousY, platform);
                        pushed = true;
                    }
                }

                if (pushed && IsPlayerCrushedBy(platform.Rect))
                    pendingGameOver = true;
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
            foreach (var laser in _lasers)
            {
                double off = Math.Max(0.001f, laser.OffTime);
                double on = Math.Max(0.001f, laser.OnTime);
                // Restzeit behalten, auch wenn ein Schritt mehrere Schaltpunkte überschreitet.
                double elapsed = ((laser.IsOn ? off : 0d) + laser.Timer + Math.Max(0f, dt)) % (off + on);
                laser.IsOn = elapsed >= off;
                laser.Timer = (float)(laser.IsOn ? elapsed - off : elapsed);
            }
        }

        private void UpdateStompers(float dt)
        {
            foreach (var stomper in _stompers)
            {
                double up = Math.Max(0.001f, stomper.UpWait);
                double drop = Math.Max(0.001f, stomper.DropTime);
                double down = Math.Max(0.001f, stomper.DownWait);
                double rise = Math.Max(0.001f, stomper.RiseTime);
                double elapsed = (double)stomper.Timer + Math.Max(0f, dt);
                if (stomper.State == StomperState.Dropping) elapsed += up;
                else if (stomper.State == StomperState.DownWait) elapsed += up + drop;
                else if (stomper.State == StomperState.Rising) elapsed += up + drop + down;
                elapsed %= up + drop + down + rise;

                float y;
                if (elapsed < up)
                {
                    stomper.State = StomperState.UpWait;
                    stomper.Timer = (float)elapsed;
                    stomper.Rect = stomper.UpRect;
                    continue;
                }
                elapsed -= up;
                if (elapsed < drop)
                {
                    stomper.State = StomperState.Dropping;
                    stomper.Timer = (float)elapsed;
                    y = Lerp(stomper.UpRect.Y, stomper.DownRect.Y, (float)(elapsed / drop));
                }
                else
                {
                    elapsed -= drop;
                    if (elapsed < down)
                    {
                        stomper.State = StomperState.DownWait;
                        stomper.Timer = (float)elapsed;
                        stomper.Rect = stomper.DownRect;
                        continue;
                    }
                    elapsed -= down;
                    stomper.State = StomperState.Rising;
                    stomper.Timer = (float)elapsed;
                    y = Lerp(stomper.DownRect.Y, stomper.UpRect.Y, (float)(elapsed / rise));
                }
                stomper.Rect = new RectangleF(stomper.UpRect.X, y, stomper.UpRect.Width, stomper.UpRect.Height);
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
                double a = _visualRng.NextDouble() * Math.PI * 2.0;
                float sp = VisualRand(speedMin, speedMax);

                float vx = (float)Math.Cos(a) * sp;
                float vy = (float)Math.Sin(a) * sp;

                var p = RentParticle();
                p.X = worldX;
                p.Y = worldY;
                p.VX = vx;
                p.VY = vy;
                p.Life = VisualRand(0.35f, 0.85f);
                p.Size = VisualRand(2.0f, 5.0f);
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
            if (_visualRng.NextDouble() > 0.55) return;

            float x = playerX + 6f;
            float y = playerY + playerH * 0.5f;

            var p = RentParticle();
            p.X = x;
            p.Y = y;
            p.VX = VisualRand(-40f, -120f);
            p.VY = VisualRand(-30f, 30f);
            p.Life = VisualRand(0.20f, 0.45f);
            p.Size = VisualRand(1.5f, 3.2f);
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
            _fireballTimer += dt;

            // kräftiger, etwas häufiger, random im View
            float tierMul = 1f + Math.Min(0.45f, _difficultyTier * 0.025f);
            float want = _nextFireballIn / tierMul;

            if (_fireballTimer >= want)
            {
                _fireballTimer = 0f;
                _nextFireballIn = VisualRand(0.35f, 0.80f);

                float groundTop = ClientSize.Height - GroundHeight;

                float x = cameraX + VisualRand(-140f, ClientSize.Width + 140f);
                float y = groundTop + VisualRand(6f, GroundHeight - 8f);

                var f = RentFireball();
                f.X = x;
                f.Y = y;
                f.VX = VisualRand(-45f, 45f);
                f.VY = -VisualRand(600f, 980f);
                f.Life = VisualRand(1.05f, 1.65f);
                f.Size = VisualRand(10f, 18f);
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

        private bool ResolveCollisionsX(float movementVelX, MovingPlatform ignoredPlatform = null)
        {
            if (movementVelX == 0f) return false;
            bool blocked = false;
            RectangleF r = PlayerRect();

            for (int i = 1; i < _platforms.Count; i++)
            {
                var p = _platforms[i];
                if (!r.IntersectsWith(p)) continue;

                if (movementVelX > 0f) playerX = p.Left - playerW;
                else if (movementVelX < 0f) playerX = p.Right;

                blocked = true;
                r = PlayerRect();
            }

            for (int i = 0; i < _fallingPlatforms.Count; i++)
            {
                var p = _fallingPlatforms[i].Rect;
                if (!r.IntersectsWith(p)) continue;

                if (movementVelX > 0f) playerX = p.Left - playerW;
                else if (movementVelX < 0f) playerX = p.Right;

                blocked = true;
                r = PlayerRect();
            }

            for (int i = 0; i < _movingPlatforms.Count; i++)
            {
                if (_movingPlatforms[i] == ignoredPlatform) continue;
                var p = _movingPlatforms[i].Rect;
                if (!r.IntersectsWith(p)) continue;

                if (r.Bottom <= p.Top + 8f) continue;
                if (r.Top >= p.Bottom - 8f) continue;

                if (movementVelX > 0f) playerX = p.Left - playerW;
                else if (movementVelX < 0f) playerX = p.Right;

                blocked = true;
                r = PlayerRect();
            }
            return blocked;
        }

        private bool TrySnapToGround()
        {
            if (onGround) return false;
            if (velY < 0f) return false;
            if (velY > GroundSnapMaxFallSpeed) return false;

            RectangleF r = PlayerRect();

            for (int i = 1; i < _platforms.Count; i++)
            {
                if (TrySnapToPlatform(r, _platforms[i], IsIcePlatform(_platforms[i])))
                    return true;
            }

            for (int i = 0; i < _topPlatforms.Count; i++)
                if (TrySnapToPlatform(r, _topPlatforms[i], false))
                    return true;

            for (int i = 0; i < _fallingPlatforms.Count; i++)
            {
                var platform = _fallingPlatforms[i];
                if (!TrySnapToPlatform(r, platform.Rect, false)) continue;
                TriggerFallingPlatform(platform);
                return true;
            }

            for (int i = 0; i < _movingPlatforms.Count; i++)
                if (TrySnapToPlatform(r, _movingPlatforms[i].Rect, false, _movingPlatforms[i]))
                    return true;

            return false;
        }

        private bool TrySnapToPlatform(RectangleF playerRect, RectangleF platformRect, bool isIce, MovingPlatform movingPlatform = null)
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

            _standingMovingPlatform = movingPlatform;

            return true;
        }

        private void ResolveCollisionsY(float prevY, float movementY, MovingPlatform ignoredPlatform = null)
        {
            RectangleF r = PlayerRect();
            _onIce = false;

            float prevTop = prevY;
            float prevBottom = prevY + playerH;

            for (int i = 1; i < _platforms.Count; i++)
            {
                var p = _platforms[i];
                if (!r.IntersectsWith(p)) continue;

                if (movementY > 0)
                {
                    if (prevBottom <= p.Top + 10f)
                    {
                        playerY = p.Top - playerH;
                        velY = 0f;
                        movementY = 0f;
                        onGround = true;
                        _airDashesLeft = 1;
                        _onIce = IsIcePlatform(p);

                        airJumpsLeft = MaxAirJumps;
                    }
                }
                else if (movementY < 0)
                {
                    if (prevTop >= p.Bottom - 10f)
                    {
                        playerY = p.Bottom;
                        velY = 0f;
                        movementY = 0f;
                    }
                }

                r = PlayerRect();
            }

            // Die obere Route ist von unten und von der Seite durchlässig.
            for (int i = 0; movementY > 0f && i < _topPlatforms.Count; i++)
            {
                var p = _topPlatforms[i];
                if (prevBottom > p.Top || r.Bottom < p.Top || r.Right <= p.Left || r.Left >= p.Right)
                    continue;

                playerY = p.Top - playerH;
                velY = 0f;
                movementY = 0f;
                onGround = true;
                _airDashesLeft = 1;
                airJumpsLeft = MaxAirJumps;
                r = PlayerRect();
            }

            for (int i = 0; i < _fallingPlatforms.Count; i++)
            {
                var fp = _fallingPlatforms[i];
                var p = fp.Rect;
                if (!r.IntersectsWith(p)) continue;

                if (movementY > 0)
                {
                    if (prevBottom <= p.Top + 10f)
                    {
                        playerY = p.Top - playerH;
                        velY = 0f;
                        movementY = 0f;
                        onGround = true;
                        _airDashesLeft = 1;
                        _onIce = false;

                        airJumpsLeft = MaxAirJumps;

                        TriggerFallingPlatform(fp);
                    }
                }
                else if (movementY < 0)
                {
                    if (prevTop >= p.Bottom - 10f)
                    {
                        playerY = p.Bottom;
                        velY = 0f;
                        movementY = 0f;
                    }
                }

                r = PlayerRect();
            }

            for (int i = 0; i < _movingPlatforms.Count; i++)
            {
                if (_movingPlatforms[i] == ignoredPlatform) continue;
                var mp = _movingPlatforms[i];
                var p = mp.Rect;
                if (!r.IntersectsWith(p)) continue;

                if (movementY > 0)
                {
                    if (prevBottom <= p.Top + 12f)
                    {
                        playerY = p.Top - playerH;
                        velY = 0f;
                        movementY = 0f;
                        onGround = true;

                        airJumpsLeft = MaxAirJumps;

                        _airDashesLeft = 1;
                        _standingMovingPlatform = mp;
                    }
                }
                else if (movementY < 0)
                {
                    if (prevTop >= p.Bottom - 12f)
                    {
                        playerY = p.Bottom;
                        velY = 0f;
                        movementY = 0f;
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
