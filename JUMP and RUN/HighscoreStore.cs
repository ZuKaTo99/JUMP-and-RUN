using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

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
        private static readonly object RunQueueLock = new object(), CacheLock = new object();
        private static readonly Dictionary<string, HighscoreEntry[]> CachedRuns = new Dictionary<string, HighscoreEntry[]>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Task<RunRecordResult>> RunWrites = new Dictionary<string, Task<RunRecordResult>>();
        private static Task runWriteTail = Task.CompletedTask;
        private static int pendingRunWrites;
        internal static Action<string, string[]> RunWriteOverride = null;

        private const int MaxRuns = 5000;

        private static string FolderPath =>
            Path.Combine(GameStorage.LocalAppData, "JUMP_and_RUN");

        private static string FilePath => Path.Combine(FolderPath, "highscores.txt");

        public static List<HighscoreEntry> LoadTop(int keep)
        {
            return SortByScore(LoadAll()).Take(Math.Max(1, keep)).ToList();
        }

        public static List<HighscoreEntry> LoadLatest(int keep)
        {
            return SortByLatest(LoadAll()).Take(Math.Max(1, keep)).ToList();
        }

        public static List<HighscoreEntry> LoadAll()
        {
            string path = FilePath;
            // Menus and new runs can use the last complete archive while a write is pending.
            if (Volatile.Read(ref pendingRunWrites) > 0 || !Monitor.TryEnter(_lock)) return Cached(path);
            try
            {
                try { var entries = LoadAll_NoLock(); Remember(path, entries); return entries; }
                catch { return new List<HighscoreEntry>(); }
            }
            finally { Monitor.Exit(_lock); }
        }

        private static HighscoreEntry Copy(HighscoreEntry entry)
            => new HighscoreEntry {Name=entry.Name,Score=entry.Score,Meters=entry.Meters,Coins=entry.Coins,Deaths=entry.Deaths,
                Mode=entry.Mode,TimeUtcTicks=entry.TimeUtcTicks,IsLegacy=entry.IsLegacy,SourceLine=entry.SourceLine};

        private static void Remember(string path, IEnumerable<HighscoreEntry> entries)
        {
            var snapshot = entries.Select(Copy).ToArray();
            lock (CacheLock) { if(CachedRuns.Count > 8)CachedRuns.Clear(); CachedRuns[path] = snapshot; }
        }

        private static List<HighscoreEntry> Cached(string path)
        {
            lock (CacheLock) return CachedRuns.TryGetValue(path, out var entries) ? entries.Select(Copy).ToList() : new List<HighscoreEntry>();
        }

        internal static Task FlushPendingRunsAsync()
        { lock(RunQueueLock) return runWriteTail; }

        internal static Task<RunRecordResult> RecordRunAsync(RunSummary run, bool retry = false)
        {
            string path = FilePath, key = path + "|" + run.TimeUtcTicks;
            lock (RunQueueLock)
            {
                if(RunWrites.TryGetValue(key,out var existing) && (!retry || !existing.IsCompleted || existing.Result.Saved))return existing;
                Interlocked.Increment(ref pendingRunWrites);
                var task = runWriteTail.ContinueWith(_ => WriteRun(path, run), CancellationToken.None,
                    TaskContinuationOptions.None, TaskScheduler.Default);
                RunWrites[key] = task; runWriteTail = task;
                task.ContinueWith(_ => Interlocked.Decrement(ref pendingRunWrites),CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
                if(RunWrites.Count > 128)
                    foreach(var old in RunWrites.Where(pair=>pair.Key!=key && pair.Value.IsCompleted).Take(64).Select(pair=>pair.Key).ToArray())RunWrites.Remove(old);
                return task;
            }
        }

        private static RunRecordResult WriteRun(string path, RunSummary run)
        {
            if(run.Meters < 1f)return new RunRecordResult(run,true,false,0,0,false);
            bool history = false, previous = false; int bestScore = 0; float bestMeters = 0;
            lock(_lock)
            {
                try
                {
                    var lines = File.Exists(path) ? File.ReadAllLines(path,Encoding.UTF8).ToList() : new List<string>();
                    var entries = ParseLines(lines);
                    string player = PlayerProfiles.Key(run.PlayerName);
                    var prior = entries.Where(e=>PlayerProfiles.Key(e.Name)==player && e.Mode==run.Mode && e.TimeUtcTicks!=run.TimeUtcTicks).ToArray();
                    previous = prior.Length > 0; history = true;
                    if(previous){bestScore=prior.Max(e=>e.Score);bestMeters=prior.Max(e=>e.Meters);}
                    if(!entries.Any(e=>e.TimeUtcTicks==run.TimeUtcTicks && e.Mode==run.Mode && PlayerProfiles.Key(e.Name)==player))
                    {
                        var entry = new HighscoreEntry {Name=run.PlayerName,Score=run.Score,Meters=run.Meters,Coins=run.Coins,
                            Deaths=run.Deaths,Mode=run.Mode,TimeUtcTicks=run.TimeUtcTicks};
                        lines.Add(ToLine(entry)); TrimIfTooLarge(lines);
                        var write=RunWriteOverride;
                        if(write!=null)write(path,lines.ToArray());else PlayerProfiles.WriteAllLines(path,lines);
                    }
                    Remember(path,ParseLines(lines));
                    return new RunRecordResult(run,true,previous,bestScore,bestMeters,true);
                }
                catch { return new RunRecordResult(run,history,previous,bestScore,bestMeters,false); }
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
                    Remember(FilePath, ParseLines(lines));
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
                    Remember(FilePath, Enumerable.Empty<HighscoreEntry>());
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
                    Remember(FilePath, ParseLines(lines));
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
            => ParseLines(ReadLines_NoLock());

        private static List<HighscoreEntry> ParseLines(IEnumerable<string> lines)
        {
            var list = new List<HighscoreEntry>();

            foreach (string raw in lines)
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
