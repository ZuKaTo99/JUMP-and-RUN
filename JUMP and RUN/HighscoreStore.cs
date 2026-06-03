using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace JUMP_and_RUN
{
    public class HighscoreEntry
    {
        public string Name { get; set; } = "Spieler";
        public int Score { get; set; }
        public float Meters { get; set; }

        // Werte NUR für diesen Run (Bank/Lifetime sind woanders)
        public int Coins { get; set; }
        public int Deaths { get; set; }

        // UTC ticks, damit die Liste stabil bleibt
        public long TimeUtcTicks { get; set; } = DateTime.UtcNow.Ticks;

        // alte Datei hatte ggf. anderes Format
        public bool IsLegacy { get; set; }
    }

    public static class HighscoreStore
    {
        private static readonly object _lock = new object();

        private const int MaxRuns = 5000;

        private static string FolderPath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JUMP_and_RUN");

        private static string FilePath => Path.Combine(FolderPath, "highscores.txt");

        public static List<HighscoreEntry> LoadTop(int keep)
        {
            lock (_lock)
            {
                try
                {
                    var list = LoadAll_NoLock();
                    return SortByScore(list).Take(Math.Max(1, keep)).ToList();
                }
                catch
                {
                    return new List<HighscoreEntry>();
                }
            }
        }

        public static List<HighscoreEntry> LoadLatest(int keep)
        {
            lock (_lock)
            {
                try
                {
                    var list = LoadAll_NoLock();
                    return SortByLatest(list).Take(Math.Max(1, keep)).ToList();
                }
                catch
                {
                    return new List<HighscoreEntry>();
                }
            }
        }

        public static List<HighscoreEntry> LoadAll()
        {
            lock (_lock)
            {
                try { return LoadAll_NoLock(); }
                catch { return new List<HighscoreEntry>(); }
            }
        }

        // Backwards-Compat
        public static void AddRun(string name, int score, float meters)
        {
            AddRun(name, score, meters, 0, 0);
        }

        public static void AddRun(string name, int score, float meters, int coinsThisRun, int deathsThisRun)
        {
            lock (_lock)
            {
                try
                {
                    Directory.CreateDirectory(FolderPath);

                    string n = (name ?? "").Trim();
                    if (string.IsNullOrWhiteSpace(n)) n = "Spieler";

                    var entry = new HighscoreEntry
                    {
                        Name = n,
                        Score = score,
                        Meters = meters,
                        Coins = Math.Max(0, coinsThisRun),
                        Deaths = Math.Max(0, deathsThisRun),
                        TimeUtcTicks = DateTime.UtcNow.Ticks,
                        IsLegacy = false
                    };

                    // Erst append -> das ist am stabilsten und zerstört keine alten Formate.
                    try
                    {
                        File.AppendAllText(FilePath, ToLine(entry) + Environment.NewLine, Encoding.UTF8);
                    }
                    catch
                    {
                        // Fallback: komplett neu schreiben (nur wenn append nicht geht)
                        var list = LoadAll_NoLock();
                        list.Add(entry);
                        TrimIfTooLarge(list);
                        File.WriteAllLines(FilePath, list.Select(ToLine).ToArray(), Encoding.UTF8);
                        return;
                    }

                    // Wenn die Datei extrem groß wird, einmal sauber trimmen.
                    // (Nur parsebare Einträge; alte/unbekannte Zeilen bleiben beim Append sowieso erhalten)
                    var parsed = LoadAll_NoLock();
                    if (parsed.Count > MaxRuns)
                    {
                        TrimIfTooLarge(parsed);
                        File.WriteAllLines(FilePath, parsed.Select(ToLine).ToArray(), Encoding.UTF8);
                    }
                }
                catch
                {
                }
            }
        }

        public static void Reset()
        {
            lock (_lock)
            {
                try
                {
                    if (File.Exists(FilePath))
                        File.Delete(FilePath);
                }
                catch
                {
                }
            }
        }

        public static void DeleteByTicks(long ticks)
        {
            lock (_lock)
            {
                try
                {
                    var list = LoadAll_NoLock();
                    list.RemoveAll(x => x.TimeUtcTicks == ticks);

                    if (list.Count == 0)
                    {
                        if (File.Exists(FilePath))
                            File.Delete(FilePath);

                        return;
                    }

                    File.WriteAllLines(FilePath, list.Select(ToLine).ToArray(), Encoding.UTF8);
                }
                catch
                {
                }
            }
        }

        private static void TrimIfTooLarge(List<HighscoreEntry> list)
        {
            if (list.Count <= MaxRuns) return;

            int remove = list.Count - MaxRuns;

            var oldest = list
                .OrderBy(e => e.TimeUtcTicks)
                .Take(remove)
                .ToList();

            foreach (var o in oldest)
                list.Remove(o);
        }

        private static List<HighscoreEntry> LoadAll_NoLock()
        {
            var list = new List<HighscoreEntry>();

            if (!File.Exists(FilePath))
                return list;

            string[] lines;
            try
            {
                lines = File.ReadAllLines(FilePath, Encoding.UTF8);
            }
            catch
            {
                lines = File.ReadAllLines(FilePath);
            }

            foreach (string raw in lines)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;

                string line = raw.Trim();
                if (line.StartsWith("#", StringComparison.Ordinal)) continue;

                if (TryParseLine(line, out var e))
                    list.Add(e);
            }

            return list;
        }

        private static IEnumerable<HighscoreEntry> SortByScore(IEnumerable<HighscoreEntry> list)
        {
            return list
                .OrderByDescending(x => x.Score)
                .ThenByDescending(x => x.Meters)
                .ThenByDescending(x => x.TimeUtcTicks);
        }

        private static IEnumerable<HighscoreEntry> SortByLatest(IEnumerable<HighscoreEntry> list)
        {
            return list
                .OrderByDescending(x => x.TimeUtcTicks)
                .ThenByDescending(x => x.Score)
                .ThenByDescending(x => x.Meters);
        }

        private static string ToLine(HighscoreEntry e)
        {
            string name = Escape(e.Name ?? "Spieler");
            string score = e.Score.ToString(CultureInfo.InvariantCulture);
            string meters = e.Meters.ToString("R", CultureInfo.InvariantCulture);
            string ticks = e.TimeUtcTicks.ToString(CultureInfo.InvariantCulture);

            // v2: coins + deaths
            string coins = e.Coins.ToString(CultureInfo.InvariantCulture);
            string deaths = e.Deaths.ToString(CultureInfo.InvariantCulture);

            return $"{name}|{score}|{meters}|{ticks}|{coins}|{deaths}";
        }

        private static bool TryParseLine(string line, out HighscoreEntry entry)
        {
            entry = null;

            // Standard: pipe format
            var parts = SplitEscaped(line, '|');

            // v0 alt: name|score|meters (ohne ticks)
            if (parts.Count == 3)
            {
                if (!TryParseNameScoreMeters(parts[0], parts[1], parts[2], out var name, out var score, out var meters))
                    return false;

                entry = new HighscoreEntry
                {
                    Name = name,
                    Score = score,
                    Meters = meters,
                    Coins = 0,
                    Deaths = 0,
                    TimeUtcTicks = 0,
                    IsLegacy = true
                };
                return true;
            }

            // v1: name|score|meters|ticks
            if (parts.Count == 4)
            {
                if (!TryParseNameScoreMeters(parts[0], parts[1], parts[2], out var name, out var score, out var meters))
                    return false;

                if (!long.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks))
                    ticks = 0;

                entry = new HighscoreEntry
                {
                    Name = name,
                    Score = score,
                    Meters = meters,
                    Coins = 0,
                    Deaths = 0,
                    TimeUtcTicks = ticks,
                    IsLegacy = true
                };
                return true;
            }

            // v1.5: (alte "pro Spieler" Datei) name|score|meters|coins|deaths
            if (parts.Count == 5)
            {
                if (!TryParseNameScoreMeters(parts[0], parts[1], parts[2], out var name, out var score, out var meters))
                    return false;

                int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int coins);
                int.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out int deaths);

                entry = new HighscoreEntry
                {
                    Name = name,
                    Score = score,
                    Meters = meters,
                    Coins = Math.Max(0, coins),
                    Deaths = Math.Max(0, deaths),
                    TimeUtcTicks = 0,
                    IsLegacy = true
                };
                return true;
            }

            // v2: name|score|meters|ticks|coins|deaths
            if (parts.Count >= 6)
            {
                if (!TryParseNameScoreMeters(parts[0], parts[1], parts[2], out var name, out var score, out var meters))
                    return false;

                if (!long.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks))
                    return false;

                int.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out int coins);
                int.TryParse(parts[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out int deaths);

                entry = new HighscoreEntry
                {
                    Name = name,
                    Score = score,
                    Meters = meters,
                    Coins = Math.Max(0, coins),
                    Deaths = Math.Max(0, deaths),
                    TimeUtcTicks = ticks,
                    IsLegacy = false
                };
                return true;
            }

            // Fallback: semikolon / tab (ältere Varianten)
            if (TryParseAltSeparated(line, ';', out entry))
                return true;

            if (TryParseAltSeparated(line, '\t', out entry))
                return true;

            return false;
        }

        private static bool TryParseAltSeparated(string line, char sep, out HighscoreEntry entry)
        {
            entry = null;

            if (line.IndexOf(sep) < 0)
                return false;

            var p = line.Split(sep);
            if (p.Length < 3)
                return false;

            string nameRaw = (p[0] ?? "").Trim();
            string scoreRaw = (p[1] ?? "").Trim();
            string metersRaw = (p[2] ?? "").Trim();

            if (!TryParseNameScoreMeters(nameRaw, scoreRaw, metersRaw, out var name, out var score, out var meters))
                return false;

            int coins = 0;
            int deaths = 0;

            if (p.Length >= 5)
            {
                int.TryParse(p[3].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out coins);
                int.TryParse(p[4].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out deaths);
            }

            entry = new HighscoreEntry
            {
                Name = name,
                Score = score,
                Meters = meters,
                Coins = Math.Max(0, coins),
                Deaths = Math.Max(0, deaths),
                TimeUtcTicks = 0,
                IsLegacy = true
            };

            return true;
        }

        private static bool TryParseNameScoreMeters(string nameRaw, string scoreRaw, string metersRaw, out string name, out int score, out float meters)
        {
            // wichtig: out-Parameter müssen immer gesetzt werden (auch wenn wir false returnen)
            name = "Spieler";
            score = 0;
            meters = 0f;

            name = Unescape(nameRaw).Trim();
            if (string.IsNullOrWhiteSpace(name))
                name = "Spieler";

            if (!int.TryParse(scoreRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out score))
                return false;

            if (!float.TryParse(metersRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out meters))
            {
                // falls jemand mal de-DE drin hatte
                if (!float.TryParse(metersRaw, NumberStyles.Float, CultureInfo.GetCultureInfo("de-DE"), out meters))
                    return false;
            }

            return true;
        }

        private static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s))
                return "";

            return s.Replace("\\", "\\\\").Replace("|", "\\|");
        }

        private static string Unescape(string s)
        {
            if (string.IsNullOrEmpty(s))
                return "";

            var sb = new StringBuilder(s.Length);
            bool esc = false;

            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];

                if (!esc && c == '\\')
                {
                    esc = true;
                    continue;
                }

                sb.Append(c);
                esc = false;
            }

            return sb.ToString();
        }

        private static List<string> SplitEscaped(string s, char sep)
        {
            var parts = new List<string>();
            if (s == null) return parts;

            var sb = new StringBuilder();
            bool esc = false;

            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];

                if (!esc && c == '\\')
                {
                    esc = true;
                    sb.Append(c);
                    continue;
                }

                if (!esc && c == sep)
                {
                    parts.Add(sb.ToString());
                    sb.Clear();
                    continue;
                }

                sb.Append(c);
                esc = false;
            }

            parts.Add(sb.ToString());
            return parts;
        }
    }
}