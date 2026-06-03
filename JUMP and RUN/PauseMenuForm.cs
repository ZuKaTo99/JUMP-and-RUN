using System;
using System.Drawing;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    public enum PauseAction
    {
        Resume,
        Restart,
        OpenSettings,
        ToggleFullscreen,
        ExitToMenu
    }

    public class PauseMenuForm : Form
    {
        public PauseAction Action { get; private set; } = PauseAction.Resume;

        public PauseMenuForm(bool isFullscreen, string playerName)
        {
            // Pause-Menü immer gut sichtbar \\
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Font;

            // genug Höhe für alle Buttons (auch bei Windows-Skalierung) \\
            ClientSize = new Size(460, 420);
            MinimumSize = new Size(460, 420);

            // falls es trotzdem größer wird (DPI), dann scrollbar statt abgeschnitten \\
            AutoScroll = true;

            Text = "Pause";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;

            BackColor = Color.Black;

            var title = new Label
            {
                Text = "PAUSE",
                Dock = DockStyle.Top,
                Height = 70,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Consolas", 22, FontStyle.Bold),
                ForeColor = Color.Lime
            };

            var info = new Label
            {
                Text = "Spieler: " + (string.IsNullOrWhiteSpace(playerName) ? "Spieler" : playerName) +
                       "\nMode: " + (isFullscreen ? "Vollbild" : "Fenster"),
                Dock = DockStyle.Top,
                Height = 60,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Consolas", 11, FontStyle.Bold),
                ForeColor = Color.White
            };

            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(30, 15, 30, 20),
                ColumnCount = 1,
                RowCount = 5,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink
            };

            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));

            var btnResume = MakeBtn("Weiter");
            var btnRestart = MakeBtn("Neustart (Run)");
            var btnSettings = MakeBtn("Einstellungen");
            var btnToggleFs = MakeBtn("Vollbild umschalten (F11)");
            var btnExit = MakeBtn("Zurück zum Menü");

            btnResume.Click += (_, __) => { Action = PauseAction.Resume; DialogResult = DialogResult.OK; };
            btnRestart.Click += (_, __) => { Action = PauseAction.Restart; DialogResult = DialogResult.OK; };
            btnSettings.Click += (_, __) => { Action = PauseAction.OpenSettings; DialogResult = DialogResult.OK; };
            btnToggleFs.Click += (_, __) => { Action = PauseAction.ToggleFullscreen; DialogResult = DialogResult.OK; };
            btnExit.Click += (_, __) => { Action = PauseAction.ExitToMenu; DialogResult = DialogResult.OK; };

            panel.Controls.Add(btnResume, 0, 0);
            panel.Controls.Add(btnRestart, 0, 1);
            panel.Controls.Add(btnSettings, 0, 2);
            panel.Controls.Add(btnToggleFs, 0, 3);
            panel.Controls.Add(btnExit, 0, 4);

            Controls.Add(panel);
            Controls.Add(info);
            Controls.Add(title);

            KeyPreview = true;
            KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    Action = PauseAction.Resume;
                    DialogResult = DialogResult.OK;
                }
            };
        }

        private Button MakeBtn(string text)
        {
            var b = new Button
            {
                Text = text,
                Dock = DockStyle.Fill,
                Font = new Font("Consolas", 12, FontStyle.Bold),
                BackColor = Color.FromArgb(25, 25, 25),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(80, 80, 80);
            return b;
        }
    }
}
