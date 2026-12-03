using System;
using System.Drawing;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    public class SettingsForm : Form
    {
        private readonly TrackBar _vol = new TrackBar();
        private readonly CheckBox _fullscreen = new CheckBox();
        private readonly CheckBox _maximized = new CheckBox();
        private readonly CheckBox _autoRun = new CheckBox();
        private readonly Label _volLabel = new Label();
        private readonly Label _player = new Label();

        public SettingsForm()
        {
            Text = "Einstellungen";
            ClientSize = new Size(560, 460);
            MinimumSize = new Size(520, 460);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.Black;

            var title = new Label
            {
                Text = "Einstellungen",
                Dock = DockStyle.Top,
                Height = 60,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Consolas", 16, FontStyle.Bold),
                ForeColor = Color.Lime
            };

            var body = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(30, 20, 30, 20),
                BackColor = Color.Black
            };

            _player.Text = "Spieler: " + (string.IsNullOrWhiteSpace(AppSettings.PlayerName) ? "Spieler" : AppSettings.PlayerName);
            _player.ForeColor = Color.Yellow;
            _player.Font = new Font("Consolas", 12, FontStyle.Bold);
            _player.AutoSize = true;
            _player.Top = 5;
            _player.Left = 10;

            _volLabel.Text = "Lautstärke: " + AppSettings.Volume + "%";
            _volLabel.ForeColor = Color.White;
            _volLabel.Font = new Font("Consolas", 12, FontStyle.Bold);
            _volLabel.AutoSize = true;
            _volLabel.Top = 40;
            _volLabel.Left = 10;

            _vol.Minimum = 0;
            _vol.Maximum = 100;
            _vol.Value = AppSettings.Volume;
            _vol.TickFrequency = 10;
            _vol.Width = 460;
            _vol.Left = 10;
            _vol.Top = 70;
            _vol.Scroll += (_, __) => _volLabel.Text = "Lautstärke: " + _vol.Value + "%";

            _fullscreen.Text = "Vollbild";
            _fullscreen.AutoSize = true;
            _fullscreen.ForeColor = Color.White;
            _fullscreen.Font = new Font("Consolas", 12, FontStyle.Bold);
            _fullscreen.Left = 10;
            _fullscreen.Top = 135;
            _fullscreen.Checked = AppSettings.Fullscreen;

            _maximized.Text = "Fenster maximiert starten";
            _maximized.AutoSize = true;
            _maximized.ForeColor = Color.White;
            _maximized.Font = new Font("Consolas", 12, FontStyle.Bold);
            _maximized.Left = 10;
            _maximized.Top = 175;
            _maximized.Checked = AppSettings.StartMaximized;

            _autoRun.Text = "Hardcore Modus (ständig laufen)";
            _autoRun.AutoSize = true;
            _autoRun.ForeColor = Color.White;
            _autoRun.Font = new Font("Consolas", 12, FontStyle.Bold);
            _autoRun.Left = 10;
            _autoRun.Top = 215;
            _autoRun.Checked = AppSettings.AutoRun;

            var preview = new Button
            {
                Text = "Ton testen", Left = 10, Top = 260, Width = 160, Height = 34,
                ForeColor = Color.White, BackColor = Color.FromArgb(25, 25, 25), FlatStyle = FlatStyle.Flat
            };
            preview.Click += (_, __) => GameAudio.Play(GameSound.Coin, _vol.Value);
            body.Controls.Add(preview);

            var bottom = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 75,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(10),
                BackColor = Color.Black
            };

            var btnBack = new Button
            {
                Text = "Zurück",
                Width = 140,
                Height = 44,
                Font = new Font("Consolas", 12, FontStyle.Bold),
                BackColor = Color.FromArgb(25, 25, 25),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false
            };
            btnBack.FlatAppearance.BorderColor = Color.FromArgb(80, 80, 80);
            btnBack.Click += (_, __) => Close();

            var btnSave = new Button
            {
                Text = "Speichern",
                Width = 140,
                Height = 44,
                Font = new Font("Consolas", 12, FontStyle.Bold),
                BackColor = Color.FromArgb(25, 25, 25),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false
            };
            btnSave.FlatAppearance.BorderColor = Color.FromArgb(80, 80, 80);
            btnSave.Click += (_, __) =>
            {
                AppSettings.Volume = _vol.Value;
                AppSettings.Fullscreen = _fullscreen.Checked;
                AppSettings.StartMaximized = _maximized.Checked;
                AppSettings.AutoRun = _autoRun.Checked;

                bool saved = AppSettings.Save();
                MessageBox.Show(saved
                    ? "Einstellungen übernommen und gespeichert."
                    : "Die Einstellungen sind übernommen, konnten aber noch nicht gespeichert werden. Das Speichern wird automatisch erneut versucht.",
                    saved ? "Gespeichert" : "Speichern fehlgeschlagen", MessageBoxButtons.OK,
                    saved ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            };

            bottom.Controls.Add(btnBack);
            bottom.Controls.Add(btnSave);

            body.Controls.Add(_player);
            body.Controls.Add(_volLabel);
            body.Controls.Add(_vol);
            body.Controls.Add(_fullscreen);
            body.Controls.Add(_maximized);
            body.Controls.Add(_autoRun);

            Controls.Add(body);
            Controls.Add(bottom);
            Controls.Add(title);
        }
    }
}
