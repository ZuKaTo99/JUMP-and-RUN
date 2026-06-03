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
        public Form1()
        {
            InitializeComponent();

            Text = "Jump_and_Run - Game" + AppBuildInfo.WindowTitleSuffix;
            ClientSize = new Size(900, 500);

            DoubleBuffered = true;
            KeyPreview = true;

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            UpdateStyles();

            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;

            FormClosed += (_, __) =>
            {
                // letzte Writes sauber flushen (Stats/Coins/etc.)
                try { PlayerStatsStore.Flush(); } catch { }
                try { AppSettings.Save(); } catch { }

                try { DisposeAchievementPopups(); } catch { }

                _hudFont.Dispose();
                _cpFont.Dispose();
                _pickupFont.Dispose();
                _particleBrush.Dispose();
                _laserOffBrush.Dispose();
                _platformBrush.Dispose();
                _fallBrush.Dispose();
                _moveBrush.Dispose();
                _lavaBrush.Dispose();
                _lavaGlowBrush.Dispose();
                _lavaSurfaceGlowBrush.Dispose();
                _lavaWaveBrush.Dispose();
                _lavaBubbleBrush.Dispose();

                _fireballOuterBrush.Dispose();
                _fireballMidBrush.Dispose();
                _fireballCoreBrush.Dispose();
                _neonRedBrush.Dispose();
                _wineRedBrush.Dispose();
                _hudShadowBrush.Dispose();
                _hudBoxBrush.Dispose();
                _hudBorderPen.Dispose();

                _dashUiFont.Dispose();
                _dashUiKeyFont.Dispose();
                _dashUiCdFont.Dispose();
                _dashUiFillBrush.Dispose();
                _dashUiFillReadyBrush.Dispose();
                _dashUiOverlayBrush.Dispose();
                _dashUiTextBrush.Dispose();
                _dashUiCyanBrush.Dispose();
                _dashUiBarBackBrush.Dispose();
                _dashUiBarFillBrush.Dispose();
                _dashUiBorderPen.Dispose();
                _dashUiBorderReadyPen.Dispose();
                _dashUiIconPen.Dispose();

                _toastFont.Dispose();
                _summaryFont.Dispose();
                _toastBgBrush.Dispose();

                try { _bgGradientBrush?.Dispose(); } catch { }

                _bgFogBrush.Dispose();
                _bgStarBrush.Dispose();

                _bgNeonBrushA.Dispose();
                _bgNeonBrushB.Dispose();
                _bgNeonBrushGrid.Dispose();

                _bgScanlineBrush.Dispose();
                _bgGridPen.Dispose();

                _bgSkyFillBrush.Dispose();
                _bgSkyPen.Dispose();

                _playerBrush?.Dispose();
                _playerOuterPen?.Dispose();
                _playerInnerPen?.Dispose();
                _trailPen?.Dispose();
                _auraFillBrush?.Dispose();
                _auraRingPen?.Dispose();
            };

            _bestRuns = HighscoreStore.LoadTop(BestRunsKeep);

            KeyDown += Form1_KeyDown;
            KeyUp += Form1_KeyUp;
            Paint += Form1_Paint;

            Resize += Form1_Resize;

            _timer.Interval = 10;
            _timer.Tick += Timer_Tick;
            

            Shown += Form1_Shown;
        }

        private void Form1_Shown(object sender, EventArgs e)
        {
            AutoRunner = AppSettings.AutoRun;

            EnsurePlayerName();
            ApplyWindowSettings();

            CreateLevel();
            InitBackground();
            ApplyCosmeticsFromSettings();

            _accum = 0f;
            _sw.Restart();
            _timer.Start();
        }

        private void Form1_Resize(object sender, EventArgs e)
        {
            HandleViewportChanged();
        }

        private void EnsurePlayerName()
        {
            bool askEveryTime = false;

            if (!askEveryTime && !string.IsNullOrWhiteSpace(AppSettings.PlayerName))
                return;

            using (var f = new Form())
            {
                f.Text = "Spielername";
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = FormStartPosition.CenterParent;
                f.ClientSize = new Size(380, 170);
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.ShowInTaskbar = false;
                f.TopMost = true;
                f.BackColor = Color.Black;

                var lbl = new Label
                {
                    Text = "Bitte gib deinen Spielernamen ein:",
                    Dock = DockStyle.Top,
                    Height = 45,
                    ForeColor = Color.White,
                    Font = new Font("Consolas", 11, FontStyle.Bold),
                    TextAlign = ContentAlignment.MiddleLeft,
                    Padding = new Padding(12, 10, 12, 0)
                };

                var tb = new TextBox
                {
                    Dock = DockStyle.Top,
                    Height = 30,
                    Font = new Font("Consolas", 12, FontStyle.Regular),
                    Text = string.IsNullOrWhiteSpace(AppSettings.PlayerName) ? "" : AppSettings.PlayerName,
                    BackColor = Color.FromArgb(25, 25, 25),
                    ForeColor = Color.White,
                    BorderStyle = BorderStyle.FixedSingle
                };

                var p = new FlowLayoutPanel
                {
                    Dock = DockStyle.Bottom,
                    Height = 60,
                    FlowDirection = FlowDirection.RightToLeft,
                    Padding = new Padding(10),
                    BackColor = Color.Black
                };

                var ok = new Button
                {
                    Text = "Bestätigen",
                    Width = 140,
                    Height = 40,
                    Font = new Font("Consolas", 11, FontStyle.Bold),
                    BackColor = Color.FromArgb(25, 25, 25),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    UseVisualStyleBackColor = false,
                    DialogResult = DialogResult.OK
                };
                ok.FlatAppearance.BorderColor = Color.FromArgb(80, 80, 80);

                var cancel = new Button
                {
                    Text = "Zurück",
                    Width = 140,
                    Height = 40,
                    Font = new Font("Consolas", 11, FontStyle.Bold),
                    BackColor = Color.FromArgb(25, 25, 25),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    UseVisualStyleBackColor = false,
                    DialogResult = DialogResult.Cancel
                };
                cancel.FlatAppearance.BorderColor = Color.FromArgb(80, 80, 80);

                p.Controls.Add(ok);
                p.Controls.Add(cancel);

                f.Controls.Add(p);
                f.Controls.Add(tb);
                f.Controls.Add(lbl);

                f.AcceptButton = ok;
                f.CancelButton = cancel;

                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    string name = (tb.Text ?? "").Trim();
                    if (string.IsNullOrWhiteSpace(name)) name = "Spieler";
                    if (name.Length > 18) name = name.Substring(0, 18);
                    name = name.Replace("|", "_").Replace("\t", " ");

                    AppSettings.PlayerName = name;
                    AppSettings.Save();
                }
            }
        }

        private void ApplyWindowSettings()
        {
            if (AppSettings.Fullscreen)
            {
                if (!_isFullscreen)
                {
                    _windowedBounds = Bounds;
                    _windowedState = WindowState;
                }

                _isFullscreen = true;
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Maximized;
            }
            else
            {
                if (_isFullscreen)
                {
                    _isFullscreen = false;

                    FormBorderStyle = FormBorderStyle.FixedSingle;
                    MaximizeBox = false;

                    WindowState = FormWindowState.Normal;
                    if (_windowedBounds != Rectangle.Empty) Bounds = _windowedBounds;

                    WindowState = _windowedState == FormWindowState.Minimized ? FormWindowState.Normal : _windowedState;
                }
                else
                {
                    FormBorderStyle = FormBorderStyle.FixedSingle;
                    MaximizeBox = false;

                    WindowState = AppSettings.StartMaximized ? FormWindowState.Maximized : FormWindowState.Normal;
                }
            }
        }

        private void ToggleFullscreen()
        {
            AppSettings.Fullscreen = !AppSettings.Fullscreen;
            AppSettings.Save();
            ApplyWindowSettings();

            // Nach Vollbild-Wechsel: Welt-Y sauber nachziehen, damit Boden/Plattformen fair bleiben.
            HandleViewportChanged(force: true);
        }

        private void ShowPauseMenu()
        {
            _timer.Stop();

            string name = string.IsNullOrWhiteSpace(AppSettings.PlayerName) ? "Spieler" : AppSettings.PlayerName;

            using (var pm = new PauseMenuForm(AppSettings.Fullscreen, name))
            {
                pm.ShowDialog(this);

                if (pm.Action == PauseAction.Resume)
                {
                }
                else if (pm.Action == PauseAction.Restart)
                {
                    RecordRunIfMeaningful();
                    CreateLevel();
                }
                else if (pm.Action == PauseAction.OpenSettings)
                {
                    using (var s = new SettingsForm())
                        s.ShowDialog(this);

                    ApplyWindowSettings();
                    AutoRunner = AppSettings.AutoRun;
                }
                else if (pm.Action == PauseAction.ToggleFullscreen)
                {
                    ToggleFullscreen();
                }
                else if (pm.Action == PauseAction.ExitToMenu)
                {
                    RecordRunIfMeaningful();
                    Close();
                    return;
                }
            }

            _accum = 0f;
            _sw.Restart();
            if (!IsDisposed) _timer.Start();
        }
    }
}
