using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace JUMP_and_RUN
{
    public enum RunMode {Unknown,Normal,Hardcore}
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
        public RunMode Mode {get;set;}

        internal string SourceLine;
        internal bool Deleted;
    }

    public static class HighscoreStore
    {
        private static readonly object _lock = new object();

        private const int MaxRuns = 5000;

        private static string FolderPath =>
            Path.Combine(GameStorage.LocalAppData, "JUMP_and_RUN");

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

        public static List<HighscoreEntry> LoadTopForMode(int keep,RunMode mode)
            => SortByScore(LoadAll().Where(run=>run.Mode==mode)).Take(Math.Max(1,keep)).ToList();

        // Backwards-Compat
        public static void AddRun(string name, int score, float meters)
        {
            AddRun(name, score, meters, 0, 0);
        }

        public static void AddRun(string name, int score, float meters, int coinsThisRun, int deathsThisRun)
            => AddRun(name,score,meters,coinsThisRun,deathsThisRun,RunMode.Unknown);

        public static void AddRun(string name, int score, float meters, int coinsThisRun, int deathsThisRun,RunMode mode)
        {
            if (float.IsNaN(meters) || float.IsInfinity(meters)) return;

            lock (_lock)
            {
                try
                {
                    Directory.CreateDirectory(FolderPath);

                    string n = new string((name ?? "").Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
                    if (string.IsNullOrWhiteSpace(n)) n = "Spieler";

                    var entry = new HighscoreEntry
                    {
                        Name = n,
                        Score = score,
                        Meters = Math.Max(0f, meters),
                        Coins = Math.Max(0, coinsThisRun),
                        Deaths = Math.Max(0, deathsThisRun),
                        TimeUtcTicks = DateTime.UtcNow.Ticks,
                        IsLegacy = false,
                        Mode=Enum.IsDefined(typeof(RunMode),mode)?mode:RunMode.Unknown
                    };

                    var lines = ReadLines_NoLock();
                    lines.Add(ToLine(entry));
                    TrimIfTooLarge(lines);
                    PlayerProfiles.WriteAllLines(FilePath, lines);
                }
                catch
                {
                }
            }
        }

        public static bool Reset()
        {
            lock (_lock)
            {
                try
                {
                    if (File.Exists(FilePath))
                        File.Delete(FilePath);
                    return true;
                }
                catch
                {
                    return false;
                }
            }
        }

        public static void DeleteByTicks(long ticks)
        {
            lock (_lock)
            {
                try
                {
                    var entry = LoadAll_NoLock().FirstOrDefault(run => run.TimeUtcTicks == ticks);
                    if (entry != null) DeleteEntry(entry);
                }
                catch
                {
                }
            }
        }

        public static bool DeleteEntry(HighscoreEntry entry)
        {
            if (entry == null || entry.SourceLine == null) return false;

            lock (_lock)
            {
                if (entry.Deleted) return true;
                try
                {
                    var lines = ReadLines_NoLock();
                    int index = lines.FindIndex(line => line == entry.SourceLine);
                    if (index < 0) return false;
                    lines.RemoveAt(index);
                    PlayerProfiles.WriteAllLines(FilePath, lines);
                    entry.Deleted = true;
                    return true;
                }
                catch
                {
                    return false;
                }
            }
        }

        private static List<string> ReadLines_NoLock()
            => File.Exists(FilePath) ? File.ReadAllLines(FilePath, Encoding.UTF8).ToList() : new List<string>();

        private static void TrimIfTooLarge(List<string> lines)
        {
            var entries = new List<(int Index, long Ticks)>();
            for (int i = 0; i < lines.Count; i++)
                if (TryParseLine(lines[i].Trim(), out var entry))
                    entries.Add((i, entry.TimeUtcTicks));

            foreach (int index in entries.OrderBy(entry => entry.Ticks)
                .ThenBy(entry => entry.Index)
                .Take(Math.Max(0, entries.Count - MaxRuns))
                .Select(entry => entry.Index)
                .OrderByDescending(index => index))
                lines.RemoveAt(index);
        }

        private static List<HighscoreEntry> LoadAll_NoLock()
        {
            var list = new List<HighscoreEntry>();

            foreach (string raw in ReadLines_NoLock())
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;

                string line = raw.Trim();
                if (line.StartsWith("#", StringComparison.Ordinal)) continue;

                if (TryParseLine(line, out var e))
                {
                    e.SourceLine = raw;
                    list.Add(e);
                }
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

            return $"{name}|{score}|{meters}|{ticks}|{coins}|{deaths}|{e.Mode}";
        }

        private static bool TryParseLine(string line, out HighscoreEntry entry)
        {
            entry = null;
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal)) return false;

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
                ticks = ValidTicks(ticks);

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

                long.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks);
                ticks = ValidTicks(ticks);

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
                    IsLegacy = ticks == 0,
                    Mode=parts.Count>=7 && Enum.TryParse(parts[6],true,out RunMode mode) && Enum.IsDefined(typeof(RunMode),mode)?mode:RunMode.Unknown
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

        private static long ValidTicks(long ticks)
            => ticks > 0 && ticks <= DateTime.MaxValue.Ticks ? ticks : 0;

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

            if (float.IsNaN(meters) || float.IsInfinity(meters)) return false;
            meters = Math.Max(0f, meters);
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
