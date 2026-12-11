using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace JUMP_and_RUN
{
    public partial class Form1 : Form
    {
        private bool _gameStarted;
        private bool _gameHasFocus;
        private bool _pauseMenuOpen;
        private bool _focusPausePending, _focusPauseQueued;
        private bool _timerResolutionActive;
        private bool _hasRenderSample;
        private Size _renderWarmSize;
        private float _previousPlayerX, _previousPlayerY, _previousCameraX;

        [DllImport("winmm.dll")] private static extern uint timeBeginPeriod(uint period);
        [DllImport("winmm.dll")] private static extern uint timeEndPeriod(uint period);

        private void ReleaseTimerResolution()
        {
            if (!_timerResolutionActive) return;
            timeEndPeriod(1);
            _timerResolutionActive = false;
        }

        private void ResetRenderInterpolation() => _hasRenderSample = false;
        private void HandleGameDeactivation()
        {
            _gameHasFocus=false;
            if(_gameStarted && !_pauseMenuOpen && !_runResultOpen && !_runResultPending)
                _focusPausePending=true;
            PauseGameLoop();
        }

        private void HandleGameActivation()
        {
            _gameHasFocus=true;
            if(!_focusPausePending){ResumeGameLoop();return;}
            if(_focusPauseQueued || !IsHandleCreated || IsDisposed || Disposing)return;
            _focusPauseQueued=true;
            BeginInvoke((MethodInvoker)(()=>
            {
                _focusPauseQueued=false;
                if(IsDisposed || Disposing || !_gameStarted || !_gameHasFocus || !_focusPausePending)return;
                if(_pauseMenuOpen || _runResultOpen)return;
                _focusPausePending=false;
                if(_runResultPending)PresentRunResult();else ShowPauseMenu();
            }));
        }
        private float RenderFraction => _hasRenderSample ? Clamp(_accum / FixedDt, 0f, 1f) : 1f;
        private float RenderPlayerX => _hasRenderSample ? Lerp(_previousPlayerX, playerX, RenderFraction) : playerX;
        private float RenderPlayerY => _hasRenderSample ? Lerp(_previousPlayerY, playerY, RenderFraction) : playerY;
        private float RenderCameraX => _hasRenderSample ? Lerp(_previousCameraX, cameraX, RenderFraction) : cameraX;

        private void PauseGameLoop()
        {
            _timer.Stop();
            ReleaseTimerResolution();
            _sw.Stop();
            _accum = 0f;
            ResetRenderInterpolation();
            _heldKeys.Clear();
            padLeft=padRight=padJump=padDash=false;
            jumpBufferTimer = 0f;
        }

        private void ResumeGameLoop()
        {
            if (!_gameStarted || !_gameHasFocus || _pauseMenuOpen || _focusPausePending || _runResultOpen || IsDisposed || Disposing)
                return;

            GameWarmup.Prepare();
            GameAudio.Prepare();
            PrepareBackgroundForRun();
            PrepareRenderPath();
            if (!_timerResolutionActive) _timerResolutionActive = timeBeginPeriod(1) == 0;
            _accum = 0f;
            ResetRenderInterpolation();
            SyncGamepad();
            _sw.Restart();
            _timer.Start();
        }

        private void PrepareRenderPath()
        {
            if(_renderWarmSize==ClientSize || ClientSize.Width<=0 || ClientSize.Height<=0)return;
            // Auch native GDI-/Schriftpfade einmal vor der laufenden Spieluhr
            // benutzen. Dabei keine Physik, Eingaben oder Belohnungen auslösen.
            using(var frame=new Bitmap(ClientSize.Width,ClientSize.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            using(var graphics=Graphics.FromImage(frame))
                Form1_Paint(this,new PaintEventArgs(graphics,ClientRectangle));
            _renderWarmSize=ClientSize;
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            if (!_gameStarted || !_gameHasFocus || _pauseMenuOpen) return;
            if(_runResultOpen || _runResultPending)
            {if(_runResultPending)PresentRunResult();return;}
            if(PollGamepadInput())return;

            float dt = (float)_sw.Elapsed.TotalSeconds;
            _sw.Restart();

            AdvanceGameFrame(dt);
            if(_runResultPending)PresentRunResult();
            Invalidate();
        }

        private void AdvanceGameFrame(float dt)
        {
            if(_runResultPending || _runResultOpen)return;
            if (float.IsNaN(dt) || dt <= 0f) return;

            if (dt > 0.25f) dt = 0.25f;

            _accum += dt;

            int steps = 0;
            while (_accum >= FixedDt && steps < MaxStepsPerTick)
            {
                _previousPlayerX = playerX;
                _previousPlayerY = playerY;
                _previousCameraX = cameraX;
                _hasRenderSample = true;
                UpdateGame(FixedDt);
                if(_runResultPending){_accum=0;break;}
                _accum -= FixedDt;
                steps++;
            }

            if (steps >= MaxStepsPerTick)
                _accum %= FixedDt;
        }

        private float SpeedAtMeters(float meters)
        {
            int t = (int)(meters / MetersPerSpeedTier);
            if (t < 0) t = 0;
            if (t > 50) t = 50;

            float s = BaseSpeed + t * SpeedPerTier;
            if (s > MaxSpeed) s = MaxSpeed;
            return s;
        }

        private float MaxJumpHeightPx(float impulse) => (impulse * impulse) / (2f * Gravity);

        private float RouteSpeedAt(float x) => SpeedAtMeters((x - runStartX) / PxPerMeter) - WindPush;

        private float MaxGapForDeltaUp(float deltaUp, float departureX)
            => Math.Max(0f, RouteSpeedAt(departureX - playerW - 12f) * JumpLandingTime(deltaUp) - 22f);

        private float JumpLandingTime(float deltaUp)
        {
            // Der diskrete Sprung bleibt etwas unter der theoretischen Sprunghöhe.
            float fallHeight = MaxJumpHeightPx(JumpImpulse) - 5f - deltaUp;
            if (fallHeight < 0f) return 0f;

            return JumpImpulse / Gravity
                + (float)Math.Sqrt(2f * fallHeight / (Gravity * FallGravityMultiplier))
                - 2f * FixedDt;
        }

        private float Rand(float min, float max) => (float)(_rng.NextDouble() * (max - min) + min);
        private float VisualRand(float min, float max) => (float)(_visualRng.NextDouble() * (max - min) + min);

        private float Clamp(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        private float Lerp(float a, float b, float t)
        {
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            return a + (b - a) * t;
        }

        private float CurrentRunMeters()
        {
            float px = farthestX - runStartX;
            if (px < 0f) px = 0f;
            return px / PxPerMeter;
        }

        private void RecordRunIfMeaningful()
        {
            if(_runRecorded)return;
            UpdateRunProgress();
            float meters = CurrentRunMeters();
            if (meters < 1.0f) return;
            _runRecorded=true;

            string name = string.IsNullOrWhiteSpace(AppSettings.PlayerName) ? "Spieler" : AppSettings.PlayerName;

            HighscoreStore.AddRun(name, score, meters, coinsCollected, deaths,AutoRunner?RunMode.Hardcore:RunMode.Normal);


            PlayerStatsStore.AddMeters(name, meters);
            var loaded = HighscoreStore.LoadTopForMode(BestRunsKeep,AutoRunner?RunMode.Hardcore:RunMode.Normal);
            if (loaded != null && loaded.Count > 0) _bestRuns = loaded;
        }

        private void RebaseIfNeeded()
        {
            if (cameraX < RebaseAtX) return;
            ResetRenderInterpolation();

            float shift = RebaseShift;
            _eventSection?.Shift(-shift);
            _checkpointSnapshot?.Event?.Shift(-shift);

            playerX -= shift;
            spawnX -= shift;
            runStartX -= shift;
            farthestX -= shift;
            cameraX -= shift;
            OffsetWorldEffects(-shift, 0f);

            _lastCheckpointPlacedAtX -= shift;
            _lastPowerupPlacedAtX -= shift;

            for (int i = 0; i < _powerups.Count; i++)
            {
                var p = _powerups[i];
                p.Rect = new RectangleF(p.Rect.X - shift, p.Rect.Y, p.Rect.Width, p.Rect.Height);
            }

            for (int i = 0; i < _icePlatforms.Count; i++)
            {
                var p = _icePlatforms[i];
                _icePlatforms[i] = new RectangleF(p.X - shift, p.Y, p.Width, p.Height);
            }

            RebuildIcePlatformSet();

            if (_checkpointSnapshot != null)
            {
                for (int i = 0; i < _checkpointSnapshot.PowerUps.Count; i++)
                {
                    var p = _checkpointSnapshot.PowerUps[i];
                    p.Rect = new RectangleF(p.Rect.X - shift, p.Rect.Y, p.Rect.Width, p.Rect.Height);
                }

                for (int i = 0; i < _checkpointSnapshot.IcePlatforms.Count; i++)
                {
                    var p = _checkpointSnapshot.IcePlatforms[i];
                    _checkpointSnapshot.IcePlatforms[i] = new RectangleF(p.X - shift, p.Y, p.Width, p.Height);
                }
            }


            _lastPlatform = new RectangleF(_lastPlatform.X - shift, _lastPlatform.Y, _lastPlatform.Width, _lastPlatform.Height);

            for (int i = 1; i < _platforms.Count; i++)
                _platforms[i] = new RectangleF(_platforms[i].X - shift, _platforms[i].Y, _platforms[i].Width, _platforms[i].Height);

            for (int i = 0; i < _topPlatforms.Count; i++)
                _topPlatforms[i] = new RectangleF(_topPlatforms[i].X - shift, _topPlatforms[i].Y, _topPlatforms[i].Width, _topPlatforms[i].Height);

            for (int i = 0; i < _topBonuses.Count; i++)
            {
                var b = _topBonuses[i];
                b.Rect = new RectangleF(b.Rect.X - shift, b.Rect.Y, b.Rect.Width, b.Rect.Height);
            }

            for (int i = 0; i < _fallingPlatforms.Count; i++)
            {
                var fp = _fallingPlatforms[i];
                fp.Rect = new RectangleF(fp.Rect.X - shift, fp.Rect.Y, fp.Rect.Width, fp.Rect.Height);
                fp.OriginalRect = new RectangleF(fp.OriginalRect.X - shift, fp.OriginalRect.Y, fp.OriginalRect.Width, fp.OriginalRect.Height);
            }

            for (int i = 0; i < _movingPlatforms.Count; i++)
            {
                var mp = _movingPlatforms[i];
                mp.Rect = new RectangleF(mp.Rect.X - shift, mp.Rect.Y, mp.Rect.Width, mp.Rect.Height);
                mp.OriginalRect = new RectangleF(mp.OriginalRect.X - shift, mp.OriginalRect.Y, mp.OriginalRect.Width, mp.OriginalRect.Height);
                mp.MinX -= shift;
                mp.MaxX -= shift;
            }

            for (int i = 0; i < _hazards.Count; i++)
            {
                var h = _hazards[i];
                h.Rect = new RectangleF(h.Rect.X - shift, h.Rect.Y, h.Rect.Width, h.Rect.Height);
                h.MinX -= shift;
                h.MaxX -= shift;

                if (h.Kind == HazardKind.DropSpike)
                    h.TriggerAtX -= shift;
            }

            for (int i = 0; i < _lasers.Count; i++)
            {
                var l = _lasers[i];
                l.Rect = new RectangleF(l.Rect.X - shift, l.Rect.Y, l.Rect.Width, l.Rect.Height);
            }

            for (int i = 0; i < _stompers.Count; i++)
            {
                var s = _stompers[i];
                s.Rect = new RectangleF(s.Rect.X - shift, s.Rect.Y, s.Rect.Width, s.Rect.Height);
                s.UpRect = new RectangleF(s.UpRect.X - shift, s.UpRect.Y, s.UpRect.Width, s.UpRect.Height);
                s.DownRect = new RectangleF(s.DownRect.X - shift, s.DownRect.Y, s.DownRect.Width, s.DownRect.Height);
            }

            for (int i = 0; i < _pads.Count; i++)
            {
                var p = _pads[i];
                p.Rect = new RectangleF(p.Rect.X - shift, p.Rect.Y, p.Rect.Width, p.Rect.Height);
            }

            OffsetCoins(_coins, -shift, 0f);

            for (int i = 0; i < _checkpoints.Count; i++)
                _checkpoints[i].Rect = new RectangleF(_checkpoints[i].Rect.X - shift, _checkpoints[i].Rect.Y, _checkpoints[i].Rect.Width, _checkpoints[i].Rect.Height);

            if (_checkpointSnapshot != null)
            {
                _checkpointSnapshot.SpawnX -= shift;
                _checkpointSnapshot.LastCheckpointPlacedAtX -= shift;
                _checkpointSnapshot.LastPowerupPlacedAtX -= shift;
                _checkpointSnapshot.LastPlatform = new RectangleF(_checkpointSnapshot.LastPlatform.X - shift, _checkpointSnapshot.LastPlatform.Y,
                    _checkpointSnapshot.LastPlatform.Width, _checkpointSnapshot.LastPlatform.Height);

                for (int i = 0; i < _checkpointSnapshot.Platforms.Count; i++)
                {
                    var p = _checkpointSnapshot.Platforms[i];
                    _checkpointSnapshot.Platforms[i] = new RectangleF(p.X - shift, p.Y, p.Width, p.Height);
                }

                foreach (var checkpoint in _checkpointSnapshot.Checkpoints)
                    checkpoint.Rect.Offset(-shift, 0f);

                for (int i = 0; i < _checkpointSnapshot.TopPlatforms.Count; i++)
                {
                    var p = _checkpointSnapshot.TopPlatforms[i];
                    p.Offset(-shift, 0f);
                    _checkpointSnapshot.TopPlatforms[i] = p;
                }

                foreach (var bonus in _checkpointSnapshot.TopBonuses)
                    bonus.Rect.Offset(-shift, 0f);

                for (int i = 0; i < _checkpointSnapshot.FallingPlatforms.Count; i++)
                {
                    var fp = _checkpointSnapshot.FallingPlatforms[i];
                    fp.Rect = new RectangleF(fp.Rect.X - shift, fp.Rect.Y, fp.Rect.Width, fp.Rect.Height);
                    fp.OriginalRect = new RectangleF(fp.OriginalRect.X - shift, fp.OriginalRect.Y, fp.OriginalRect.Width, fp.OriginalRect.Height);
                }

                for (int i = 0; i < _checkpointSnapshot.MovingPlatforms.Count; i++)
                {
                    var mp = _checkpointSnapshot.MovingPlatforms[i];
                    mp.Rect = new RectangleF(mp.Rect.X - shift, mp.Rect.Y, mp.Rect.Width, mp.Rect.Height);
                    mp.OriginalRect = new RectangleF(mp.OriginalRect.X - shift, mp.OriginalRect.Y, mp.OriginalRect.Width, mp.OriginalRect.Height);
                    mp.MinX -= shift;
                    mp.MaxX -= shift;
                }

                for (int i = 0; i < _checkpointSnapshot.Hazards.Count; i++)
                {
                    var h = _checkpointSnapshot.Hazards[i];
                    h.Rect = new RectangleF(h.Rect.X - shift, h.Rect.Y, h.Rect.Width, h.Rect.Height);
                    h.MinX -= shift;
                    h.MaxX -= shift;

                    if (h.Kind == HazardKind.DropSpike)
                        h.TriggerAtX -= shift;
                }

                for (int i = 0; i < _checkpointSnapshot.Lasers.Count; i++)
                {
                    var l = _checkpointSnapshot.Lasers[i];
                    l.Rect = new RectangleF(l.Rect.X - shift, l.Rect.Y, l.Rect.Width, l.Rect.Height);
                }

                for (int i = 0; i < _checkpointSnapshot.Stompers.Count; i++)
                {
                    var s = _checkpointSnapshot.Stompers[i];
                    s.Rect = new RectangleF(s.Rect.X - shift, s.Rect.Y, s.Rect.Width, s.Rect.Height);
                    s.UpRect = new RectangleF(s.UpRect.X - shift, s.UpRect.Y, s.UpRect.Width, s.UpRect.Height);
                    s.DownRect = new RectangleF(s.DownRect.X - shift, s.DownRect.Y, s.DownRect.Width, s.DownRect.Height);
                }

                for (int i = 0; i < _checkpointSnapshot.Pads.Count; i++)
                {
                    var p = _checkpointSnapshot.Pads[i];
                    p.Rect = new RectangleF(p.Rect.X - shift, p.Rect.Y, p.Rect.Width, p.Rect.Height);
                }

                OffsetCoins(_checkpointSnapshot.Coins, -shift, 0f);
            }
        }

        private int DifficultyTierAtMeters(float meters) => (int)Clamp(meters / MetersPerTier, 0f, 40f);

        private SectionKind PickSectionKind(float diff)
        {
            if (diff < 0.22f) return SectionKind.Easy;

            if (_chunksSinceHard >= 4 - (int)(diff * 3f))
                return SectionKind.Hard;

            double r = _rng.NextDouble();

            float hardChance = 0.10f + diff * 0.50f;
            float easyChance = 0.22f * (1f - diff);
            return r < hardChance ? SectionKind.Hard : r > 1f - easyChance ? SectionKind.Easy : SectionKind.Normal;
        }
    }
}
