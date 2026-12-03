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
        private readonly Timer _timer = new Timer();
        private readonly Stopwatch _sw = new Stopwatch();
        private float _accum = 0f;


        // todes-strafe (score abzug)
        // Staffel: 1. Tod -100, 2. -200, 3. -400, 4. -800 ... (verdoppelt sich immer weiter)
        // WICHTIG: Im Score wird die GESAMTSTRAFE abgezogen (100+200+400+...)

        private const int DeathPenaltyBase = 100; // 1. Tod = 100

        // Strafe nur für DIESEN Tod: 100 * 2^(deathCount-1)
        private long CalcDeathPenaltyThisDeath(int deathCount)
        {
            if (deathCount <= 0) return 0;

            if (deathCount >= 63) return long.MaxValue;

            long multiplier = 1L << (deathCount - 1);
            return multiplier > long.MaxValue / DeathPenaltyBase
                ? long.MaxValue
                : multiplier * DeathPenaltyBase;
        }

        // Gesamtstrafe bis deathCount: 100 * (2^deathCount - 1)
        private long CalcDeathPenaltyTotal(int deathCount)
        {
            if (deathCount <= 0) return 0;

            if (deathCount >= 63) return long.MaxValue;

            long multiplier = (1L << deathCount) - 1L;
            return multiplier > long.MaxValue / DeathPenaltyBase
                ? long.MaxValue
                : multiplier * DeathPenaltyBase;
        }

        private static int DistanceScore(float meters) => (int)(meters * 10f);

        private void RecomputeScoreNow()
        {
            long deathPenaltyTotal = CalcDeathPenaltyTotal(deaths);

            long raw =
                (long)DistanceScore(CurrentRunMeters())
                + (long)coinsCollected * (CoinBaseScore + CoinExtraScore)
                + (long)checkpointsReached * 500
                + (long)_bonusScore
                - deathPenaltyTotal;

            // Score darf negativ werden -> KEIN clamp auf 0
            if (raw > int.MaxValue) score = int.MaxValue;
            else if (raw < int.MinValue) score = int.MinValue;
            else score = (int)raw;
        }




        // Hintergrund-Box (für satistik)

        private static GraphicsPath CreateRoundedRectPath(RectangleF rect, float radius)
        {
            float r = Math.Max(1f, radius);
            float d = r * 2f;

            var path = new GraphicsPath();
            path.StartFigure();

            // oben links
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            // oben rechts
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            // unten rechts
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            // unten links
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);

            path.CloseFigure();
            return path;
        }


        // Fixed-step Update: stabilere Physik
        private const float FixedDt = 1f / 180f;
        private const int MaxStepsPerTick = 12;

        private readonly Font _hudFont = new Font("Consolas", 12);
        private readonly Font _cpFont = new Font("Consolas", 10);
        private readonly Font _pickupFont = new Font("Consolas", 9, FontStyle.Bold);

        private readonly List<(string Text, Brush Brush)> _hudLines = new List<(string Text, Brush Brush)>(32);

        private readonly SolidBrush _particleBrush = new SolidBrush(Color.White);
        private readonly SolidBrush _laserOffBrush = new SolidBrush(Color.FromArgb(70, 255, 0, 0));
        // HUD Farben (Neon / Wine Red)
        private readonly SolidBrush _neonRedBrush = new SolidBrush(Color.FromArgb(255, 255, 0, 51));   // #FF0033
        private readonly SolidBrush _wineRedBrush = new SolidBrush(Color.FromArgb(255, 120, 0, 20));   // Wine-Red Alternative

        // HUD Box (wird jedes Frame gezeichnet -> Ressourcen einmal anlegen)
        private readonly SolidBrush _hudShadowBrush = new SolidBrush(Color.FromArgb(55, 0, 0, 0));
        private readonly SolidBrush _hudBoxBrush = new SolidBrush(Color.FromArgb(85, 0, 0, 0));
        private readonly Pen _hudBorderPen = new Pen(Color.FromArgb(55, 255, 255, 255), 1f);

        // Dash HUD (kleines "Button" Widget unten links)
        private readonly Font _dashUiFont = new Font("Consolas", 12, FontStyle.Bold);
        private readonly Font _dashUiKeyFont = new Font("Consolas", 10, FontStyle.Bold);
        private readonly Font _dashUiCdFont = new Font("Consolas", 10, FontStyle.Bold);


        // Dash Widget Text ist konstant -> einmal messen, dann nur noch verwenden
        private SizeF _dashKeySizeCache = SizeF.Empty;
        private SizeF _dashLabelSizeCache = SizeF.Empty;

        private readonly SolidBrush _dashUiFillBrush = new SolidBrush(Color.FromArgb(85, 0, 0, 0));
        private readonly SolidBrush _dashUiFillReadyBrush = new SolidBrush(Color.FromArgb(115, 0, 0, 0));
        private readonly SolidBrush _dashUiOverlayBrush = new SolidBrush(Color.FromArgb(110, 0, 0, 0));

        private readonly SolidBrush _dashUiTextBrush = new SolidBrush(Color.White);
        private readonly SolidBrush _dashUiCyanBrush = new SolidBrush(Color.Cyan);
        private readonly SolidBrush _dashUiBarBackBrush = new SolidBrush(Color.FromArgb(110, 30, 30, 30));
        private readonly SolidBrush _dashUiBarFillBrush = new SolidBrush(Color.Cyan);

        private readonly Pen _dashUiBorderPen = new Pen(Color.FromArgb(90, 255, 255, 255), 1.2f);
        private readonly Pen _dashUiBorderReadyPen = new Pen(Color.FromArgb(170, 0, 255, 255), 1.7f);
        private readonly Pen _dashUiIconPen = new Pen(Color.FromArgb(220, 0, 255, 255), 2.2f);


        // kleines Reuse-Buffer, damit im Render keine Arrays pro Frame entstehen
        private readonly PointF[] _tri3 = new PointF[3];

        // Toast / Summary Fonts (im Render keine neuen Fonts erstellen)
        private readonly Font _toastFont = new Font("Consolas", 12, FontStyle.Bold);
        private readonly Font _summaryFont = new Font("Consolas", 10, FontStyle.Bold);
        private readonly SolidBrush _toastBgBrush = new SolidBrush(Color.FromArgb(165, 0, 0, 0));

        // Background Cache (weniger GDI/GC Druck -> weniger Micro-Stutter)
        private LinearGradientBrush _bgGradientBrush;
        private int _bgGradientTheme = int.MinValue;
        private int _bgGradientW = -1;
        private int _bgGradientH = -1;
        private Color _bgGradientTop;
        private Color _bgGradientBottom;

        private readonly SolidBrush _bgFogBrush = new SolidBrush(Color.Transparent);
        private readonly SolidBrush _bgStarBrush = new SolidBrush(Color.White);

        private readonly SolidBrush _bgNeonBrushA = new SolidBrush(Color.White);
        private readonly SolidBrush _bgNeonBrushB = new SolidBrush(Color.White);
        private readonly SolidBrush _bgNeonBrushGrid = new SolidBrush(Color.White);

        private readonly SolidBrush _bgScanlineBrush = new SolidBrush(Color.FromArgb(12, 0, 0, 0));
        private readonly Pen _bgGridPen = new Pen(Color.FromArgb(34, 0, 255, 210), 1f);

        private readonly SolidBrush _bgSkyFillBrush = new SolidBrush(Color.Black);
        private readonly Pen _bgSkyPen = new Pen(Color.FromArgb(90, 255, 255, 255), 1f);


        private readonly SolidBrush _platformBrush = new SolidBrush(Color.DimGray);
        private readonly SolidBrush _topPlatformBrush = new SolidBrush(Color.FromArgb(200, 90, 40, 160));
        private readonly SolidBrush _topBonusBrush = new SolidBrush(Color.FromArgb(210, 255, 80, 200));
        private readonly SolidBrush _fallBrush = new SolidBrush(Color.FromArgb(120, 80, 40));
        private readonly SolidBrush _moveBrush = new SolidBrush(Color.SteelBlue);


        // Ice-Plattform: optisch etwas anders (damit man es direkt sieht)
        private readonly SolidBrush _iceBrush = new SolidBrush(Color.FromArgb(160, 220, 255));

        // PowerUp-Farben (klein, aber klar)
        private readonly SolidBrush _magnetBrush = new SolidBrush(Color.FromArgb(140, 255, 80));
        private readonly SolidBrush _shieldBrush = new SolidBrush(Color.FromArgb(120, 220, 255));
        private readonly SolidBrush _x2Brush = new SolidBrush(Color.FromArgb(255, 170, 60));
        // Lava (optisch)
        private readonly SolidBrush _lavaBrush = new SolidBrush(Color.FromArgb(255, 90, 0));
        private readonly SolidBrush _lavaGlowBrush = new SolidBrush(Color.FromArgb(200, 255, 120, 0));
        private readonly SolidBrush _lavaSurfaceGlowBrush = new SolidBrush(Color.FromArgb(70, 255, 80, 0));
        private readonly SolidBrush _lavaWaveBrush = new SolidBrush(Color.FromArgb(200, 255, 130, 0));
        private readonly SolidBrush _lavaBubbleBrush = new SolidBrush(Color.FromArgb(110, 255, 210, 40));

        private readonly SolidBrush _fireballOuterBrush = new SolidBrush(Color.FromArgb(220, 255, 40, 0));
        private readonly SolidBrush _fireballMidBrush = new SolidBrush(Color.FromArgb(200, 255, 120, 0));
        private readonly SolidBrush _fireballCoreBrush = new SolidBrush(Color.FromArgb(240, 255, 230, 120));

        // Spieler (Kreis)
        private const float StartSpawnX = 80f;
        private float playerX = StartSpawnX;
        private float playerY = 200f;
        private const float playerSize = 44f;
        private const float playerW = playerSize;
        private const float playerH = playerSize;

        private float velX = 0f;
        private float velY = 0f;

        // Input
        private bool onGround = false;

        // Jump-Buffer + Coyote-Time
        private float jumpBufferTimer = 0f;
        private const float JumpBufferTime = 0.07f;
        private float coyoteTimer = 0f;
        private const float CoyoteTime = 0.10f;

        // Double Jump
        private const int MaxAirJumps = 1;
        private int airJumpsLeft = MaxAirJumps;
        private const float DoubleJumpImpulse = 520f;

        // Speed scaling (alle 350m schneller)
        private const float BaseSpeed = 300f;
        private const float SpeedPerTier = 18f;
        private const float MetersPerSpeedTier = 350f;
        private const float MaxSpeed = 520f;

        private int _speedTier = 0;
        private float _currentSpeed = BaseSpeed;

        private const float Gravity = 1600f;
        private const float JumpImpulse = 560f;

        // Bewegung etwas weicher und kontrollierbarer
        private const float GroundAcceleration = 3200f;
        private const float GroundDeceleration = 3800f;
        private const float AirAcceleration = 1850f;
        private const float AirDeceleration = 1450f;
        private const float AirCoastDeceleration = 560f;
        private const float IceAcceleration = 950f;
        private const float IceDeceleration = 620f;

        // kleine Helfer für besseres Game-Feel
        private const float GroundTurnBoostMultiplier = 1.22f;
        private const float ApexAirAccelerationMultiplier = 1.18f;
        private const float ApexVelocityWindow = 95f;
        private const float GroundSnapDistance = 12f;
        private const float GroundSnapMinOverlap = 14f;
        private const float GroundSnapMaxFallSpeed = 260f;

        // Sprung fühlt sich damit knackiger an: kurz antippen = kleiner, halten = voller Sprung
        private const float JumpCutGravityMultiplier = 2.15f;
        private const float FallGravityMultiplier = 1.12f;

        // Bounce Pad
        private const float PadImpulse = 760f;
        private const float PadCooldown = 0.20f;

        // Boden
        private const float GroundHeight = 40f;

        // Kamera
        private float cameraX = 0f;
        private const float CameraOffsetX = 240f;

        // Schwierigkeit + Optik
        private int _difficultyTier = 0;               // alle 300m
        private const float MetersPerTier = 300f;

        private int _bgTheme = 0;                      // alle 300m
        private const float MetersPerTheme = 300f;     // bewusst schneller (600f war dir zu langsam)
        private const int ThemeCount = 8;

        private float _bgTime = 0f;
        private float _lavaTime = 0f;

        // Sterne (Pixel/Neon Hintergrund)
        private struct Star
        {
            public float X, Y;
            public float Parallax;
            public float Size;
            public int Alpha;
        }
        private readonly List<Star> _stars = new List<Star>();

        // Neon Pixel Blocks (zusätzliche Visuals)
        private struct NeonBlock
        {
            public float X, Y;
            public float Parallax;
            public float Size;
            public byte Type; // 0..2
        }
        private readonly List<NeonBlock> _neonBlocks = new List<NeonBlock>();

        // Feuerbälle (nur visuell, keine Kollision)
        private class Fireball
        {
            public float X, Y;
            public float VX, VY;
            public float Life;
            public float Size;
        }
        private readonly List<Fireball> _fireballs = new List<Fireball>();
        private readonly Stack<Fireball> _fireballPool = new Stack<Fireball>(64);
        private float _fireballTimer = 0f;
        private float _nextFireballIn = 0.65f;

        private float DifficultyMult()
        {
            // pro Tier etwas mehr Druck (Hindernis-Chance)
            float m = 1f + _difficultyTier * 0.18f;
            if (m > 3.2f) m = 3.2f;
            return m;
        }

        // Generator
        private readonly Random _rng;
        private readonly Random _visualRng = new Random();
        private RectangleF _lastPlatform;
        private float _lastPlatformTravelX;
        private float _lastPlatformTravelY;
        private bool _lastPlatformIsDynamic;

        private const float SpawnAhead = 1500f;
        private const float DespawnBehind = 650f;

        // Auto-Runner
        private bool AutoRunner = false;

        // Endlos-Level Stabilität (World-Rebase)
        private const float RebaseAtX = 220000f;
        private const float RebaseShift = 110000f;

        // Checkpoints
        private readonly List<Checkpoint> _checkpoints = new List<Checkpoint>();
        private int _activeCheckpointId = -1;
        private int _nextCheckpointId;
        private int checkpointsReached = 0;
        private float _lastCheckpointPlacedAtX = -999999f;

        private float spawnX = StartSpawnX;
        private float spawnY = 200f;

        private bool pendingGameOver = false;

        // Score / Meter / Rekorde
        private const float PxPerMeter = 50f;
        private float runStartX = 0f;
        private float farthestX = 0f;

        private int coinsCollected = 0;
        private int _coinsPickedUpThisRun;
        private int score = 0;
        private int deaths = 0;

        private struct CoinPickup
        {
            public readonly int Id;
            public RectangleF Rect;

            public CoinPickup(int id, RectangleF rect)
            {
                Id = id;
                Rect = rect;
            }
        }

        private readonly List<CoinPickup> _coins = new List<CoinPickup>();
        private int _nextPickupId;

        private const int BestRunsKeep = 12;
        private List<HighscoreEntry> _bestRuns = new List<HighscoreEntry>();

        private const int CoinBaseScore = 100;
        private const int CoinExtraScore = 20; // +20 extra je Coin

        //  POWERUPS + EVENTS + ICE + DASH 

        private enum PowerUpKind { Magnet, Shield, ScoreX2 }

        private class PowerUpPickup
        {
            public int Id;
            public PowerUpKind Kind;
            public RectangleF Rect;

            public PowerUpPickup Clone() => (PowerUpPickup)MemberwiseClone();
        }

        private readonly List<PowerUpPickup> _powerups = new List<PowerUpPickup>();
        private float _lastPowerupPlacedAtX = -999999f;

        private bool _shieldActive = false;
        private float _magnetTimer = 0f;
        private float _scoreX2Timer = 0f;

        // Score X2 ist zeitlich begrenzt -> wir rechnen den "Extra-Teil" separat, damit nicht der ganze Run doppelt wird
        private int _bonusScore = 0;

        // Kleine Coin-Combo (für Run-Zusammenfassung / Motivation)
        private int _coinCombo = 0;
        private int _bestCoinCombo = 0;
        private float _coinComboTimer = 0f;
        private const float CoinComboWindow = 1.25f;

        // Checkpoint-Streak (ohne Tod)
        private int _checkpointStreak = 0;

        // kleine Run-Counter (für Achievements)
        private int _dashCount = 0;
        private int _airDashCount = 0;
        private int _padBounces = 0;

        private int _magnetPickups = 0;
        private int _shieldPickups = 0;
        private int _scoreX2Pickups = 0;
        private int _shieldSaves = 0;

                private readonly HashSet<AchievementId> _achievementCache = new HashSet<AchievementId>();

// Mini-Toast (Achievements/Powerups)
        private string _toastText = "";
        private float _toastTimer = 0f;

        // Run-Summary Overlay (kurz & clean)
        private struct RunSummary
        {
            public float Meters;
            public int Score;
            public int Coins;
            public int Deaths;
            public long DeathPenaltyTotal;
            public int BestCombo;
            public int Checkpoints;
            public int EventsSurvived;
            public int MissionsCompleted;
        }

        private RunSummary _lastSummary;
        private float _summaryTimer = 0f;


        private const float MagnetDuration = 8.0f;
        private const float ScoreX2Duration = 7.0f;

        private const float MagnetRadius = 190f;
        private const float MagnetPullSpeed = 820f;

        private void ActivatePowerUp(PowerUpKind kind, float duration)
        {
            GameAudio.Play(GameSound.PowerUp);
            if (kind == PowerUpKind.Shield)
            {
                _shieldActive = true;
                _shieldPickups++;
            }
            else if (kind == PowerUpKind.Magnet)
            {
                _magnetTimer = Math.Max(_magnetTimer, duration);
                _magnetPickups++;
            }
            else
            {
                _scoreX2Timer = Math.Max(_scoreX2Timer, duration);
                _scoreX2Pickups++;
            }
        }

        // Dash / AirDash
        private float _dashCooldown = 0f;
        private float _dashTimer = 0f;
        private int _dashDir = 1;

        private const float DashDuration = 0.14f;
        private const float DashCooldownTime = 0.68f;
        private const float DashExtraSpeed = 420f;
        private int _airDashesLeft = 1; // 1 AirDash pro Sprung (reset on landing)

        // Mini-Events
        private enum RunEventKind { None, LaserPhase, StomperPhase, Wind }
        private RunEventKind _activeEvent = RunEventKind.None;
        private float _eventTimer = 0f;
        private float _nextEventAtMeters = 260f;
        private float _windVel = 0f;

        private int _laserEventsDone = 0;
        private int _stomperEventsDone = 0;
        private int _windEventsDone = 0;
        private int _eventsSurvivedThisRun = 0;
        private int _eventStartDeaths = 0;
        private int _eventHazardsPending = 0;

        private const float EventDuration = 20.0f;
        private const int EventRewardCoins = 5;
        private const float WindPush = 135f;

        private int EventHazardTargetCount()
        {
            int target = 7;
            if (_difficultyTier >= 4) target++;
            if (_difficultyTier >= 8) target++;
            return target;
        }

        private int EventScoreReward(RunEventKind kind)
        {
            if (kind == RunEventKind.LaserPhase) return 300;
            if (kind == RunEventKind.StomperPhase) return 300;
            if (kind == RunEventKind.Wind) return 250;
            return 0;
        }

        private string EventDoneTitle(RunEventKind kind)
        {
            if (kind == RunEventKind.LaserPhase) return "LASER-PHASE GESCHAFFT";
            if (kind == RunEventKind.StomperPhase) return "STOMPER-PHASE GESCHAFFT";
            if (kind == RunEventKind.Wind) return "WIND-PHASE GESCHAFFT";
            return "EVENT GESCHAFFT";
        }

        private void FinishRunEvent(RunEventKind finished)
        {
            if (finished == RunEventKind.None) return;

            bool survived = deaths == _eventStartDeaths;
            if (!survived) return;

            int scoreBonus = EventScoreReward(finished);
            int coinBonus = EventRewardCoins;

            _bonusScore += scoreBonus;
            coinsCollected += coinBonus;
            AppSettings.AddCoins(coinBonus);
            PlayerStatsStore.AddCoins(AppSettings.PlayerName, coinBonus);

            _eventsSurvivedThisRun++;
            GameAudio.Play(GameSound.Success);

            if (finished == RunEventKind.LaserPhase) _laserEventsDone++;
            else if (finished == RunEventKind.StomperPhase) _stomperEventsDone++;
            else if (finished == RunEventKind.Wind) _windEventsDone++;

            ShowRunEventCompletePopup(finished, scoreBonus, coinBonus);
            ShowToast("Event geschafft: +" + scoreBonus + " Score, +" + coinBonus + " Coins");
            SpawnBurst(playerX + playerW * 0.5f, playerY + playerH * 0.5f, 30, 85f, 280f, Color.Gold);

            UnlockAchievementIfReady(AchievementId.EventLaser1, _laserEventsDone >= 1);
            UnlockAchievementIfReady(AchievementId.EventStomper1, _stomperEventsDone >= 1);
            UnlockAchievementIfReady(AchievementId.EventWind1, _windEventsDone >= 1);
            UnlockAchievementIfReady(AchievementId.EventAllThree, _laserEventsDone >= 1 && _stomperEventsDone >= 1 && _windEventsDone >= 1);
        }

        // Ice Plattformen
        private readonly List<RectangleF> _icePlatforms = new List<RectangleF>();
        private readonly HashSet<RectangleF> _icePlatformSet = new HashSet<RectangleF>();
        private bool _onIce = false;

        private void ClearIcePlatforms()
        {
            _icePlatforms.Clear();
            _icePlatformSet.Clear();
        }

        private void AddIcePlatform(RectangleF r)
        {
            _icePlatforms.Add(r);
            _icePlatformSet.Add(r);
        }

        private void RebuildIcePlatformSet()
        {
            _icePlatformSet.Clear();
            for (int i = 0; i < _icePlatforms.Count; i++)
                _icePlatformSet.Add(_icePlatforms[i]);
        }

        private bool IsIcePlatform(RectangleF r)
        {
            return _icePlatformSet.Contains(r);
        }

        // Helpers
        private bool MagnetActive => _magnetTimer > 0f;

        private void TryStartDash()
        {
            if (_dashCooldown > 0f) return;
            if (_dashTimer > 0f) return;

            bool airborne = !(onGround || coyoteTimer > 0f);
            if (airborne)
            {
                if (_airDashesLeft <= 0) return;
                _airDashesLeft--;
            }

            _dashDir = AutoRunner ? 1 : (rightHeld ? 1 : leftHeld ? -1 : 1);

            _dashTimer = DashDuration;
            _dashCooldown = DashCooldownTime;

            _dashCount++;
            GameAudio.Play(GameSound.Dash);
            if (airborne) _airDashCount++;

            // kleine Achievements direkt beim Trigger prüfen
            UnlockAchievementIfReady(AchievementId.Dash1, _dashCount >= 1);
            UnlockAchievementIfReady(AchievementId.Dash5, _dashCount >= 5);
            UnlockAchievementIfReady(AchievementId.Dash10, _dashCount >= 10);
            UnlockAchievementIfReady(AchievementId.AirDash1, _airDashCount >= 1);
            UnlockAchievementIfReady(AchievementId.AirDash5, _airDashCount >= 5);

            SpawnBurst(playerX + playerW * 0.5f, playerY + playerH * 0.6f, 14, 90f, 260f, Color.Cyan);
        }

        private void TryStartRunEvent(float metersNow)
        {
            if (_activeEvent != RunEventKind.None) return;
            if (metersNow < _nextEventAtMeters) return;

            double r = _rng.NextDouble();
            // Mini-Events sollen als echte Phase spürbar sein, nicht nur als kurzer Einzelmoment.
            if (r < 0.34) _activeEvent = RunEventKind.LaserPhase;
            else if (r < 0.68) _activeEvent = RunEventKind.StomperPhase;
            else _activeEvent = RunEventKind.Wind;

            _eventTimer = EventDuration;
            _eventStartDeaths = deaths;

            if (_activeEvent == RunEventKind.Wind)
            {
                _windVel = (_rng.NextDouble() < 0.5) ? -WindPush : WindPush;
                _eventHazardsPending = 0;
            }
            else
            {
                _windVel = 0f;
                _eventHazardsPending = EventHazardTargetCount() + 3;
            }

            _nextEventAtMeters = metersNow + Rand(430f, 620f);

            if (_activeEvent == RunEventKind.LaserPhase || _activeEvent == RunEventKind.StomperPhase)
                _hazardCooldown = 0;

            ShowRunEventPopup(_activeEvent);
            SpawnBurst(playerX + playerW * 0.5f, playerY + playerH * 0.5f, 24, 75f, 260f, Color.Magenta);

            // Beim Event-Start erzeugen wir bewusst etwas mehr Strecke nach vorne.
            // Sonst sind die kommenden Plattformen oft schon vor dem Event normal befüllt und die Phase wirkt zu leer.
            SpawnPlatformsUntil(cameraX + ClientSize.Width + SpawnAhead + 1300f);
            int seeded = SeedRunEventHazards();
            if (_eventHazardsPending > 0)
                _eventHazardsPending = Math.Max(0, _eventHazardsPending - seeded);
        }

        private void TrySpawnPowerUpOnPlatform(RectangleF plat, float diff, SectionKind kind, bool isEnd)
        {
            if (isEnd) return;
            if (plat.X - runStartX < 950f) return;
            if (plat.Width < 200f) return;

            if (plat.X < _lastPowerupPlacedAtX + 650f) return;

            float chance = 0.015f + diff * 0.020f;
            if (kind == SectionKind.Hard) chance *= 1.25f;
            if (_rng.NextDouble() > chance) return;

            double r = _rng.NextDouble();

            // Mini-Events: hier wird bewusst stark gewichtet, damit es sich wirklich nach "Phase" anfühlt
            if (_activeEvent == RunEventKind.LaserPhase)
                r = r * 0.42;                 // landet fast immer im Laser-Bereich
            else if (_activeEvent == RunEventKind.StomperPhase)
                r = 0.42 + (r * 0.26);        // landet fast immer im Stomper-Bereich

            PowerUpKind k;
            if (r < 0.45) k = PowerUpKind.Shield;
            else if (r < 0.75) k = PowerUpKind.Magnet;
            else k = PowerUpKind.ScoreX2;

            float s = 22f;
            float x = plat.X + plat.Width * Rand(0.35f, 0.75f) - s / 2f;
            x = Clamp(x, plat.X + 40f, plat.Right - 40f - s);

            float y = plat.Y - Rand(40f, 77f);
            RectangleF rect = new RectangleF(x, y, s, s);
            if (!PickupSpaceClear(rect)) return;

            _powerups.Add(new PowerUpPickup { Id = _nextPickupId++, Kind = k, Rect = rect });
            _lastPowerupPlacedAtX = plat.X;
        }


        // Respawn Schutz
        private float invulnTimer = 0f;
        private const float InvulnAfterRespawn = 0.85f;

        // Pad Cooldown
        private float padTriggerCooldown = 0f;

        // Plattformen
        private readonly List<RectangleF> _platforms = new List<RectangleF>();
        
        // Upper Route (Risk/Reward)
        private readonly List<RectangleF> _topPlatforms = new List<RectangleF>();

        private enum TopBonusPerk { None, Magnet, ScoreX2, Shield }

        private sealed class TopBonusPickup
        {
            public int Id;
            public RectangleF Rect;
            public int Coins;
            public int ScoreBonus;

            public TopBonusPerk Perk;
            public float PerkDuration;

            public TopBonusPickup Clone() => (TopBonusPickup)MemberwiseClone();
        }

        private readonly List<TopBonusPickup> _topBonuses = new List<TopBonusPickup>();
        // Upper Route soll früh sichtbar sein, sonst wirkt der Run zu leer.
        private float _nextTopRouteAtMeters = 180f;

        private readonly List<FallingPlatform> _fallingPlatforms = new List<FallingPlatform>();
        private readonly List<MovingPlatform> _movingPlatforms = new List<MovingPlatform>();

        // Hindernisse
        private readonly List<Hazard> _hazards = new List<Hazard>();
        private readonly List<LaserBeam> _lasers = new List<LaserBeam>();
        private readonly List<Stomper> _stompers = new List<Stomper>();
        private readonly List<BouncePad> _pads = new List<BouncePad>();

        private int _hazardCooldown = 0;

        // Moving platform carry
        private MovingPlatform _standingMovingPlatform;

        // Checkpoint Snapshot
        private CheckpointSnapshot _checkpointSnapshot = null;
        private const float CpSnapBehind = 950f;

        // Partikel
        private const int MaxParticles = 420;
        private readonly List<Particle> _particles = new List<Particle>();
        private readonly Stack<Particle> _particlePool = new Stack<Particle>(MaxParticles);

        private enum SectionKind { Easy, Normal, Hard }
        private int _chunksSinceHard = 0;

        private class Checkpoint
        {
            public RectangleF Rect;
            public int Id;

            public Checkpoint Clone() => (Checkpoint)MemberwiseClone();
        }

        private enum HazardKind { Spikes, Saw, Pillar, CeilingSpikes, DropSpike }

        private class Hazard
        {
            public HazardKind Kind;
            public RectangleF Rect;
            public float MinX, MaxX;
            public float MoveSpeed;
            public int Dir;

            // Drop-Spike (von oben): wird erst getriggert, dann fällt es runter
            public bool Triggered;
            public bool Landed;
            public float TriggerAtX;
            public float TargetY;
            public float VelY;
            public float Delay;
            public float Timer;
            public float Life;

            public Hazard Clone() => new Hazard
            {
                Kind = Kind,
                Rect = Rect,
                MinX = MinX,
                MaxX = MaxX,
                MoveSpeed = MoveSpeed,
                Dir = Dir,

                Triggered = Triggered,
                Landed = Landed,
                TriggerAtX = TriggerAtX,
                TargetY = TargetY,
                VelY = VelY,
                Delay = Delay,
                Timer = Timer,
                Life = Life
            };
        }

        private class FallingPlatform
        {
            public RectangleF Rect;
            public RectangleF OriginalRect;

            public bool Triggered;
            public float Timer;
            public float Delay;
            public float VelY;

            public FallingPlatform CloneReset() => new FallingPlatform
            {
                Rect = OriginalRect,
                OriginalRect = OriginalRect,
                Triggered = false,
                Timer = 0f,
                Delay = Delay,
                VelY = 0f
            };
        }

        private class MovingPlatform
        {
            public RectangleF Rect;
            public RectangleF OriginalRect;

            public float MinX, MaxX;
            public float MinY, MaxY;

            public bool Horizontal;
            public float Speed;
            public int Dir;

            public float LastDX;
            public float LastDY;

            public MovingPlatform CloneReset() => new MovingPlatform
            {
                Rect = OriginalRect,
                OriginalRect = OriginalRect,
                MinX = MinX,
                MaxX = MaxX,
                MinY = MinY,
                MaxY = MaxY,
                Horizontal = Horizontal,
                Speed = Speed,
                Dir = 1,
                LastDX = 0f,
                LastDY = 0f
            };
        }

        private class BouncePad
        {
            public RectangleF Rect;
            public float Impulse;
            public BouncePad Clone() => new BouncePad { Rect = Rect, Impulse = Impulse };
        }

        private class LaserBeam
        {
            public RectangleF Rect;
            public float OnTime, OffTime;
            public float Timer;
            public bool IsOn;

            public LaserBeam CloneReset() => new LaserBeam
            {
                Rect = Rect,
                OnTime = OnTime,
                OffTime = OffTime,
                Timer = 0f,
                IsOn = false
            };
        }

        private enum StomperState { UpWait, Dropping, DownWait, Rising }

        private class Stomper
        {
            public RectangleF Rect;
            public RectangleF UpRect;
            public RectangleF DownRect;

            public StomperState State;
            public float Timer;

            public float UpWait, DownWait, DropTime, RiseTime;

            public Stomper CloneReset() => new Stomper
            {
                Rect = UpRect,
                UpRect = UpRect,
                DownRect = DownRect,
                State = StomperState.UpWait,
                Timer = 0f,
                UpWait = UpWait,
                DownWait = DownWait,
                DropTime = DropTime,
                RiseTime = RiseTime
            };

            public bool IsHazardNow() => !(State == StomperState.UpWait && Timer < UpWait * 0.85f);
        }

        private class CheckpointSnapshot
        {
            public float SpawnX, SpawnY;
            public RectangleF LastPlatform;
            public float LastPlatformTravelX, LastPlatformTravelY;
            public bool LastPlatformIsDynamic;
            public float LastCheckpointPlacedAtX, LastPowerupPlacedAtX, NextTopRouteAtMeters;

            public int ChunksSinceHard;
            public int HazardCooldown;
            public List<RectangleF> Platforms = new List<RectangleF>();
            public List<RectangleF> TopPlatforms = new List<RectangleF>();
            public List<TopBonusPickup> TopBonuses = new List<TopBonusPickup>();
            public List<Checkpoint> Checkpoints = new List<Checkpoint>();
            public List<FallingPlatform> FallingPlatforms = new List<FallingPlatform>();
            public List<MovingPlatform> MovingPlatforms = new List<MovingPlatform>();
            public List<Hazard> Hazards = new List<Hazard>();
            public List<LaserBeam> Lasers = new List<LaserBeam>();
            public List<Stomper> Stompers = new List<Stomper>();
            public List<BouncePad> Pads = new List<BouncePad>();
            public List<CoinPickup> Coins = new List<CoinPickup>();
            public List<PowerUpPickup> PowerUps = new List<PowerUpPickup>();
            public List<RectangleF> IcePlatforms = new List<RectangleF>();
        }

        private class Particle
        {
            public float X, Y;
            public float VX, VY;
            public float Life;
            public float Size;
            public Color Color;
        }

        // Fenster / Vollbild
        private bool _isFullscreen = false;
        private Rectangle _windowedBounds = Rectangle.Empty;
        private FormWindowState _windowedState = FormWindowState.Normal;
    }
}
