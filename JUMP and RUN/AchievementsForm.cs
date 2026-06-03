using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    internal sealed class AchievementsForm : Form
        {
            public AchievementsForm()
            {
                Text = "Achievements / Meilensteine";
                ClientSize = new Size(640, 420);
                StartPosition = FormStartPosition.CenterParent;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = false;
                MinimizeBox = false;

                BackColor = Color.Black;

                var title = new Label
                {
                    Text = "Achievements / Meilensteine",
                    Dock = DockStyle.Top,
                    Height = 60,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = new Font("Consolas", 16, FontStyle.Bold),
                    ForeColor = Color.Lime
                };

                var panel = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    Padding = new Padding(18, 10, 18, 12),
                    ColumnCount = 1,
                    AutoScroll = true
                };

                // Snapshot, damit es stabil bleibt während das Fenster offen ist
                var state = AchievementStore.GetSnapshot();

                foreach (var a in AchievementStore.Catalog)
                {
                    bool unlocked = state.TryGetValue(a.Id, out var v) && v;

                    var card = new Panel
                    {
                        Height = 82,
                        Dock = DockStyle.Top,
                        Margin = new Padding(0, 0, 0, 10),
                        BackColor = Color.FromArgb(18, 18, 18)
                    };

                    var icon = new Label
                    {
                        Text = unlocked ? "✔" : "✖",
                        Width = 42,
                        Dock = DockStyle.Left,
                        TextAlign = ContentAlignment.MiddleCenter,
                        Font = new Font("Consolas", 18, FontStyle.Bold),
                        ForeColor = unlocked ? Color.Lime : Color.DarkRed
                    };

                    var t = new Label
                    {
                        Text = a.Title,
                        Dock = DockStyle.Top,
                        Height = 26,
                        Font = new Font("Consolas", 12, FontStyle.Bold),
                        ForeColor = Color.Yellow
                    };

                    var d = new Label
                    {
                        Text = a.Description,
                        Dock = DockStyle.Fill,
                        Font = new Font("Consolas", 10, FontStyle.Regular),
                        ForeColor = Color.Gainsboro
                    };

                    var inner = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 8, 10, 8) };
                    inner.Controls.Add(d);
                    inner.Controls.Add(t);

                    card.Controls.Add(inner);
                    card.Controls.Add(icon);

                    panel.Controls.Add(card);
                }

                var btnClose = new Button
                {
                    Text = "Schließen",
                    Dock = DockStyle.Bottom,
                    Height = 42,
                    BackColor = Color.FromArgb(35, 35, 35),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat
                };
                btnClose.FlatAppearance.BorderColor = Color.FromArgb(80, 80, 80);
                btnClose.FlatAppearance.BorderSize = 1;
                btnClose.Click += (_, __) => Close();

                Controls.Add(panel);
                Controls.Add(btnClose);
                Controls.Add(title);
            }
        }
}
