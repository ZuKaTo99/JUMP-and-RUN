using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    public partial class LauncherForm : GameMenuForm
    {
        private Label _nameLabel;
        private ComboBox _playerCombo;

        private string _lastAppliedPlayer = "";

        private bool _waitingForRunWrites, _finishedRunWrites;
        public LauncherForm()
        {
            BuildMainMenu();
            FormClosing += FinishRunWritesBeforeClosing;
        }

        private async void FinishRunWritesBeforeClosing(object sender, FormClosingEventArgs e)
        {
            var pending = HighscoreStore.FlushPendingRunsAsync();
            if (_finishedRunWrites || pending.IsCompleted) return;
            e.Cancel = true;
            if (_waitingForRunWrites) return;
            _waitingForRunWrites = true; Enabled = false;
            try { await pending; }
            finally
            {
                _finishedRunWrites = true;
                if (!IsDisposed) { Enabled = true; Close(); }
            }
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
            _nameLabel.Text = n + "  ·  " + AppSettings.TotalCoins.ToString("N0") + " Coins";
            _hero?.RefreshAppearance();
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
                string dir = Path.Combine(GameStorage.LocalAppData, "JUMP_and_RUN");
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
