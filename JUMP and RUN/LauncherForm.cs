using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    public class LauncherForm : Form
    {
        private Label _nameLabel;
        private ComboBox _playerCombo;

        private string _lastAppliedPlayer = "";

        public LauncherForm()
        {
            Text = "Jump_and_Run ® - Launcher" + AppBuildInfo.WindowTitleSuffix;

            // ein bisschen Luft, damit bei DPI/Scaling unten nichts abgeschnitten wird
            ClientSize = new Size(520, 630);
            MinimumSize = new Size(520, 630);

            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;

            BackColor = Color.Black;

            var title = new Label
            {
                Text = "JUMP and RUN ®",
                Dock = DockStyle.Top,
                Height = 85,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Consolas", 26, FontStyle.Bold),
                ForeColor = Color.Lime
            };

            var sub = new Label
            {
                Text = "Launcher  /  Menü",
                Dock = DockStyle.Top,
                Height = 32,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Consolas", 12, FontStyle.Regular),
                ForeColor = Color.White
            };

            var versionInfo = new Label
            {
                Text = AppBuildInfo.DisplayVersion,
                Dock = DockStyle.Bottom,
                Height = 24,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Consolas", 9, FontStyle.Regular),
                ForeColor = Color.Gainsboro
            };

            _nameLabel = new Label
            {
                Dock = DockStyle.Top,
                Height = 32,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Consolas", 11, FontStyle.Bold),
                ForeColor = Color.Yellow
            };
            UpdateNameLabel();

            // Layout: Spielerfeld oben + 6 Buttons
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(40, 16, 40, 22),
                ColumnCount = 1,
                RowCount = 7
            };

            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            panel.RowStyles.Clear();

            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 74f));
            for (int i = 0; i < 6; i++)
                panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 6f));

            var playerRow = BuildPlayerRow();

            var btnPlay = MakeButton("Spielen");
            var btnHigh = MakeButton("Bestenliste");
            var btnAchievements = MakeButton("Achievements / Meilensteine");
            var btnShop = MakeButton("Offline Shop");
            var btnSettings = MakeButton("Einstellungen");
            var btnExit = MakeButton("Beenden");

            btnPlay.Margin = new Padding(0, 0, 0, 10);
            btnHigh.Margin = new Padding(0, 0, 0, 10);
            btnAchievements.Margin = new Padding(0, 0, 0, 10);
            btnShop.Margin = new Padding(0, 0, 0, 10);
            btnSettings.Margin = new Padding(0, 0, 0, 10);
            btnExit.Margin = new Padding(0);

            btnPlay.Click += (_, __) =>
            {
                if (!ApplySelectedPlayer()) return;

                Hide();
                using (var game = new Form1())
                {
                    game.ShowDialog();
                }
                Show();

                ReloadKnownPlayers(keepText: true);
                UpdateNameLabel();
            };

            btnHigh.Click += (_, __) =>
            {
                using (var hs = new HighscoresForm())
                {
                    hs.ShowDialog();
                }
            };

            btnAchievements.Click += (_, __) =>
            {
                if (!ApplySelectedPlayer()) return;
                using (var a = new AchievementsForm())
                {
                    a.ShowDialog();
                }
            };

            btnShop.Click += (_, __) =>
            {
                if (!ApplySelectedPlayer()) return;
                using (var s = new ShopForm())
                {
                    s.ShowDialog();
                }
                UpdateNameLabel();
            };

            btnSettings.Click += (_, __) =>
            {
                if (!ApplySelectedPlayer()) return;
                using (var s = new SettingsForm())
                {
                    s.ShowDialog();
                }
                UpdateNameLabel();
            };

            btnExit.Click += (_, __) => Close();

            panel.Controls.Add(playerRow, 0, 0);
            panel.Controls.Add(btnPlay, 0, 1);
            panel.Controls.Add(btnHigh, 0, 2);
            panel.Controls.Add(btnAchievements, 0, 3);
            panel.Controls.Add(btnShop, 0, 4);
            panel.Controls.Add(btnSettings, 0, 5);
            panel.Controls.Add(btnExit, 0, 6);

            Controls.Add(panel);
            Controls.Add(versionInfo);
            Controls.Add(_nameLabel);
            Controls.Add(sub);
            Controls.Add(title);

            Shown += (_, __) =>
            {
                ReloadKnownPlayers(keepText: false);
                ApplySelectedPlayer();
            };
        }

        private Panel BuildPlayerRow()
        {
            var p = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(10, 10, 10)
            };

            var lbl = new Label
            {
                Text = "Spielername (auswählen oder tippen):",
                Left = 2,
                Top = 6,
                Width = 1200,
                Height = 18,
                ForeColor = Color.Gainsboro,
                Font = new Font("Consolas", 10, FontStyle.Bold)
            };

            _playerCombo = new ComboBox
            {
                Left = 2,
                Top = 28,
                Width = 1200,
                Height = 30,
                Font = new Font("Consolas", 12, FontStyle.Regular),
                DropDownStyle = ComboBoxStyle.DropDown,
                IntegralHeight = false,
                MaxDropDownItems = 10,
                DropDownHeight = 240,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.FromArgb(25, 25, 25),
                ForeColor = Color.White
            };

            _playerCombo.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            _playerCombo.AutoCompleteSource = AutoCompleteSource.ListItems;

            _playerCombo.SelectionChangeCommitted += (_, __) => ApplySelectedPlayer();

            _playerCombo.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.Handled = true;
                e.SuppressKeyPress = true;
                ApplySelectedPlayer();
            };

            _playerCombo.Leave += (_, __) =>
            {
                // beim Rausklicken übernehmen, damit es sich "sicher" anfühlt
                ApplySelectedPlayer();
            };

            p.Controls.Add(_playerCombo);
            p.Controls.Add(lbl);

            return p;
        }

        private void ReloadKnownPlayers(bool keepText)
        {
            if (_playerCombo == null) return;

            string keep = keepText ? (_playerCombo.Text ?? "") : null;

            var known = CollectKnownPlayerNames();

            // falls noch gar nichts existiert, wenigstens der aktuelle Name
            if (known.Count == 0)
            {
                string cur = (AppSettings.PlayerName ?? "Spieler").Trim();
                if (cur.Length == 0) cur = "Spieler";
                known.Add(cur);
            }

            _playerCombo.BeginUpdate();
            try
            {
                _playerCombo.Items.Clear();
                _playerCombo.Items.AddRange(known.Cast<object>().ToArray());
            }
            finally
            {
                _playerCombo.EndUpdate();
            }

            if (keep != null)
            {
                _playerCombo.Text = keep;
            }
            else
            {
                _playerCombo.Text = string.IsNullOrWhiteSpace(AppSettings.PlayerName) ? "Spieler" : AppSettings.PlayerName;
                _playerCombo.SelectionStart = _playerCombo.Text.Length;
            }
        }

        private bool ApplySelectedPlayer()
        {
            if (_playerCombo == null) return false;

            string name = PlayerProfiles.CleanName(_playerCombo.Text);

            if (PlayerProfiles.Key(AppSettings.PlayerName) == PlayerProfiles.Key(name)
                && string.Equals(_lastAppliedPlayer, name, StringComparison.OrdinalIgnoreCase))
                return true;

            if (!AppSettings.UsePlayer(name))
            {
                MessageBox.Show(this, "Das Profil konnte nicht geladen oder gespeichert werden. Bitte versuche den Spielerwechsel erneut.",
                    "Spielerwechsel", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            _lastAppliedPlayer = AppSettings.PlayerName;
            _playerCombo.Text = AppSettings.PlayerName;
            UpdateNameLabel();
            return true;
        }

        private void UpdateNameLabel()
        {
            string n = AppSettings.PlayerName;
            if (string.IsNullOrWhiteSpace(n)) n = "Spieler";
            _nameLabel.Text = "Spieler: " + n + "   |   Coins: " + AppSettings.TotalCoins;
        }

        private Button MakeButton(string text)
        {
            var b = new Button
            {
                Text = text,
                Dock = DockStyle.Fill,
                Font = new Font("Consolas", 14, FontStyle.Bold),
                BackColor = Color.FromArgb(25, 25, 25),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(70, 70, 70);
            return b;
        }

        private static List<string> CollectKnownPlayerNames()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1) player_stats.txt -> ist am verlässlichsten, weil Display-Name drin steht
            try
            {
                foreach (var n in PlayerStatsStore.GetKnownDisplayNames())
                    AddClean(set, n);
            }
            catch { }

            // 2) highscores.txt -> global, also auch gut zum "finden" von Spielern
            try
            {
                var runs = HighscoreStore.LoadAll();
                if (runs != null)
                {
                    foreach (var r in runs)
                        AddClean(set, r?.Name);
                }
            }
            catch { }

            // 3) Fallback: falls Stats/Highscores bei jemandem leer sind,
            //    versuchen wir aus den vorhandenen Profil-/Achievement-Dateien Keys zu lesen.
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JUMP_and_RUN");
                if (Directory.Exists(dir))
                {
                    foreach (var file in Directory.GetFiles(dir, "profile_*.txt"))
                        AddStoredPlayer(set, file, "profile_");

                    foreach (var file in Directory.GetFiles(dir, "achievements_*.txt"))
                    {
                        var key = ExtractKey(file, "achievements_");

                        // achievements_legacy / migrated flag etc. rausfiltern
                        if (key.Equals("legacy", StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (key.Equals("migrated", StringComparison.OrdinalIgnoreCase))
                            continue;

                        AddStoredPlayer(set, file, "achievements_");
                    }
                }
            }
            catch { }

            AddClean(set, AppSettings.PlayerName);

            var list = set
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            list.Sort(StringComparer.OrdinalIgnoreCase);

            // letzter Spieler möglichst nach oben
            string last = (AppSettings.PlayerName ?? "").Trim();
            if (!string.IsNullOrWhiteSpace(last))
            {
                int idx = list.FindIndex(s => string.Equals(s, last, StringComparison.OrdinalIgnoreCase));
                if (idx > 0)
                {
                    var tmp = list[idx];
                    list.RemoveAt(idx);
                    list.Insert(0, tmp);
                }
            }

            return list;
        }

        private static void AddClean(HashSet<string> set, string name)
        {
            if (set == null) return;

            if (string.IsNullOrWhiteSpace(name)) return;
            string n = PlayerProfiles.CleanName(name);
            if (set.Any(existing => PlayerProfiles.Key(existing) == PlayerProfiles.Key(n))) return;
            set.Add(n);
        }

        private static void AddStoredPlayer(HashSet<string> set, string path, string prefix)
        {
            try
            {
                string key = ExtractKey(path, prefix);
                string name = PlayerProfiles.StoredName(File.ReadLines(path));
                name = name ?? PlayerProfiles.NameFromKey(key);
                if (name == null && !set.Any(existing =>
                    string.Equals(prefix == "profile_" ? AppSettings.LegacyPlayerKey(existing) : AchievementStore.LegacyPlayerKey(existing),
                        key, StringComparison.OrdinalIgnoreCase)))
                    name = PrettyNameFromKey(key);
                if (name != null) AddClean(set, name);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static string ExtractKey(string path, string prefix)
        {
            try
            {
                string name = Path.GetFileNameWithoutExtension(path) ?? "";
                if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return "";
                return name.Substring(prefix.Length);
            }
            catch
            {
                return "";
            }
        }

        private static string PrettyNameFromKey(string key)
        {
            key = (key ?? "").Trim();
            if (key.Length == 0) return "";

            key = key.Replace('_', ' ').Replace('-', ' ');
            while (key.Contains("  ")) key = key.Replace("  ", " ");
            key = key.Trim();

            if (key.Length == 0) return "";

            // nicht zu "smart" werden – lieber simpel, damit es nicht künstlich wirkt
            // erster Buchstabe groß, Rest lassen wie er ist
            string first = key.Substring(0, 1).ToUpper(CultureInfo.CurrentCulture);
            string rest = key.Length > 1 ? key.Substring(1) : "";

            string pretty = first + rest;
            if (pretty.Length > 18) pretty = pretty.Substring(0, 18);

            return pretty;
        }
    }

}
