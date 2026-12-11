using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
#if !MOBILE
using System.Windows.Forms;
#endif

namespace JUMP_and_RUN
{
    public sealed class PlayerStats
    {
        public string Name { get; set; } = "Spieler";

        public long CoinsLifetime { get; set; }
        public long DeathsLifetime { get; set; }
        public float MetersLifetime { get; set; }
    }

    public static class PlayerStatsStore
    {
        private static readonly object _lock = new object();

        private static Dictionary<string, PlayerStats> _cache;
        private static bool _loadedFromDisk;
        private static bool _dirty;
        private static long _revision, _writeRevision;
        private static BackgroundFileWriter.Request _pendingWrite;

        private static readonly Timer _saveDebounce = new Timer();

        static PlayerStatsStore()
        {
            _saveDebounce.Interval = 1200;
            _saveDebounce.Tick += (_, __) =>
            {
                _saveDebounce.Stop();
                lock (_lock)
                {
                    if (_pendingWrite != null && _pendingWrite.Completed)
                    {
                        if (_pendingWrite.Succeeded && _writeRevision == _revision) _dirty = false;
                        _pendingWrite = null;
                    }
                    if (_dirty && !_loadedFromDisk) EnsureLoaded_NoLock();
                    if (_dirty && _pendingWrite == null && _loadedFromDisk)
                    {
                        _writeRevision = _revision;
                        _pendingWrite = BackgroundFileWriter.Enqueue(FilePath, SnapshotLines());
                    }
                    if (_dirty) _saveDebounce.Start();
                }
            };
        }

        private static string FolderPath =>
            Path.Combine(GameStorage.LocalAppData, "JUMP_and_RUN");

        private static string FilePath => Path.Combine(FolderPath, "player_stats.txt");

        public static string NormalizeName(string name)
        {
            string n = new string((name ?? "").Select(c => char.IsWhiteSpace(c) || char.IsControl(c) ? ' ' : c).ToArray()).Trim();
            if (string.IsNullOrWhiteSpace(n)) n = "Spieler";

            // einfache Normalisierung: gleiche Namen -> gleiche Stats (egal Groß/Klein + extra Spaces)
            var parts = n.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            n = string.Join(" ", parts);

            return n.ToLowerInvariant();
        }

        private static Dictionary<string, PlayerStats> LoadAll_NoLock()
        {
            var dict = new Dictionary<string, PlayerStats>(StringComparer.OrdinalIgnoreCase);

            try
            {
                if (!File.Exists(FilePath))
                    return dict;

                string[] lines = File.ReadAllLines(FilePath, Encoding.UTF8);

                foreach (string raw in lines)
                {
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    if (raw.StartsWith("#")) continue;

                    string[] p = raw.Split('\t');
                    if (p.Length < 4) continue;

                    string displayName = (p[0] ?? "").Trim();
                    string key = NormalizeName(displayName);

                    long coins = ParseLong(p[1]);
                    long deaths = ParseLong(p[2]);
                    float meters = ParseFloat(p[3]);

                    dict[key] = new PlayerStats
                    {
                        Name = string.IsNullOrWhiteSpace(displayName) ? "Spieler" : displayName,
                        CoinsLifetime = Math.Max(0, coins),
                        DeathsLifetime = Math.Max(0, deaths),
                        MetersLifetime = Math.Max(0f, meters)
                    };
                }
            }
            catch
            {
                return null;
            }

            return dict;
        }

        private static void EnsureLoaded_NoLock()
        {
            if (_loadedFromDisk && _cache != null) return;

            var loaded = LoadAll_NoLock();
            if (loaded == null)
            {
                if (_cache == null) _cache = new Dictionary<string, PlayerStats>(StringComparer.OrdinalIgnoreCase);
                return;
            }

            // Bis zum ersten erfolgreichen Lesen enthält der Cache nur neue Änderungen.
            if (_cache != null)
            {
                foreach (var pending in _cache)
                {
                    if (!loaded.TryGetValue(pending.Key, out PlayerStats stats))
                        loaded[pending.Key] = pending.Value;
                    else
                    {
                        stats.Name = pending.Value.Name;
                        stats.CoinsLifetime = AddCounter(stats.CoinsLifetime, pending.Value.CoinsLifetime);
                        stats.DeathsLifetime = AddCounter(stats.DeathsLifetime, pending.Value.DeathsLifetime);
                        stats.MetersLifetime = AddDistance(stats.MetersLifetime, pending.Value.MetersLifetime);
                    }
                }
            }
            _cache = loaded;
            _loadedFromDisk = true;
        }

        private static long AddCounter(long current, long amount)
            => amount > long.MaxValue - current ? long.MaxValue : current + amount;

        private static float AddDistance(float current, float amount)
            => Math.Min(float.MaxValue, current + amount);

        public static PlayerStats Get(string name)
        {
            lock (_lock)
            {
                EnsureLoaded_NoLock();

                string display = (name ?? "").Trim();
                if (string.IsNullOrWhiteSpace(display)) display = "Spieler";
                string key = NormalizeName(display);

                if (!_cache.TryGetValue(key, out PlayerStats stats))
                {
                    stats = new PlayerStats { Name = display };
                    _cache[key] = stats;
                    MarkDirty_NoLock();
                }
                else
                {
                    // Name aktualisieren, falls jemand später andere Groß/Klein-Schreibung nutzt
                    if (stats.Name != display)
                    {
                        stats.Name = display;
                        MarkDirty_NoLock();
                    }
                }

                return new PlayerStats
                {
                    Name = stats.Name,
                    CoinsLifetime = stats.CoinsLifetime,
                    DeathsLifetime = stats.DeathsLifetime,
                    MetersLifetime = stats.MetersLifetime
                };
            }
        }

        public static List<string> GetKnownDisplayNames(int max = 80)
        {
            lock (_lock)
            {
                EnsureLoaded_NoLock();

                try
                {
                    var names = _cache
                        .Values
                        .Select(s => (s.Name ?? "").Trim())
                        .Where(n => !string.IsNullOrWhiteSpace(n))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                        .Take(Math.Max(1, max))
                        .ToList();

                    return names;
                }
                catch
                {
                    return new List<string>();
                }
            }
        }

        public static Dictionary<string, PlayerStats> GetMany(IEnumerable<string> names)
        {
            var result = new Dictionary<string, PlayerStats>(StringComparer.OrdinalIgnoreCase);
            if (names == null) return result;

            lock (_lock)
            {
                EnsureLoaded_NoLock();

                foreach (string n in names)
                {
                    string key = NormalizeName(n);
                    if (_cache.TryGetValue(key, out PlayerStats s))
                    {
                        result[key] = new PlayerStats
                        {
                            Name = s.Name,
                            CoinsLifetime = s.CoinsLifetime,
                            DeathsLifetime = s.DeathsLifetime,
                            MetersLifetime = s.MetersLifetime
                        };
                    }
                    else
                    {
                        string display = (n ?? "").Trim();
                        if (string.IsNullOrWhiteSpace(display)) display = "Spieler";
                        result[key] = new PlayerStats { Name = display, CoinsLifetime = 0, DeathsLifetime = 0, MetersLifetime = 0f };
                    }
                }
            }

            return result;
        }

        public static void AddCoins(string name, long amount)
        {
            if (amount <= 0) return;

            lock (_lock)
            {
                EnsureLoaded_NoLock();

                string display = (name ?? "").Trim();
                if (string.IsNullOrWhiteSpace(display)) display = "Spieler";
                string key = NormalizeName(display);

                if (!_cache.TryGetValue(key, out PlayerStats stats))
                {
                    stats = new PlayerStats { Name = display };
                    _cache[key] = stats;
                }

                stats.Name = display;

                stats.CoinsLifetime = AddCounter(stats.CoinsLifetime, amount);

                MarkDirty_NoLock();
            }
        }

        public static void AddDeaths(string name, long amount)
        {
            if (amount <= 0) return;

            lock (_lock)
            {
                EnsureLoaded_NoLock();

                string display = (name ?? "").Trim();
                if (string.IsNullOrWhiteSpace(display)) display = "Spieler";
                string key = NormalizeName(display);

                if (!_cache.TryGetValue(key, out PlayerStats stats))
                {
                    stats = new PlayerStats { Name = display };
                    _cache[key] = stats;
                }

                stats.Name = display;

                stats.DeathsLifetime = AddCounter(stats.DeathsLifetime, amount);

                MarkDirty_NoLock();
            }
        }

        public static void AddMeters(string name, float meters)
        {
            if (meters <= 0f || float.IsNaN(meters) || float.IsInfinity(meters)) return;

            lock (_lock)
            {
                EnsureLoaded_NoLock();

                string display = (name ?? "").Trim();
                if (string.IsNullOrWhiteSpace(display)) display = "Spieler";
                string key = NormalizeName(display);

                if (!_cache.TryGetValue(key, out PlayerStats stats))
                {
                    stats = new PlayerStats { Name = display };
                    _cache[key] = stats;
                }

                stats.Name = display;

                stats.MetersLifetime = AddDistance(stats.MetersLifetime, meters);

                MarkDirty_NoLock();
            }
        }

        public static void Flush()
        {
            BackgroundFileWriter.Flush();
            lock (_lock)
            {
                _pendingWrite = null;
                if (_dirty) SaveNow();
            }
        }

        private static void MarkDirty_NoLock()
        {
            _revision++;
            _dirty = true;
            _saveDebounce.Stop();
            _saveDebounce.Start();
        }

        private static void SaveNow()
        {
            try
            {
                Directory.CreateDirectory(FolderPath);

                EnsureLoaded_NoLock();
                if (!_loadedFromDisk) return;

                PlayerProfiles.WriteAllLines(FilePath, SnapshotLines());
                _dirty = false;
            }
            catch
            {
                // Retry from the existing debounce/explicit flush path.
            }
        }

        private static string[] SnapshotLines()
        {
                var ordered = _cache.Values
                    .OrderByDescending(v => v.CoinsLifetime)
                    .ThenBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var lines = new List<string> { "# name\tcoinsLifetime\tdeathsLifetime\tmetersLifetime" };

                foreach (var s in ordered)
                {
                    string name = new string((s.Name ?? "Spieler").Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
                    if (string.IsNullOrWhiteSpace(name)) name = "Spieler";

                    lines.Add(string.Join("\t", name,
                        s.CoinsLifetime.ToString(CultureInfo.InvariantCulture),
                        s.DeathsLifetime.ToString(CultureInfo.InvariantCulture),
                        s.MetersLifetime.ToString("R", CultureInfo.InvariantCulture)));
                }

                return lines.ToArray();
        }

        private static long ParseLong(string s)
        {
            if (long.TryParse((s ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long v))
                return v;

            if (long.TryParse((s ?? "").Trim(), out v))
                return v;

            return 0;
        }

        private static float ParseFloat(string s)
        {
            if (float.TryParse((s ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
                return float.IsNaN(v) || float.IsInfinity(v) ? 0f : v;

            if (float.TryParse((s ?? "").Trim(), NumberStyles.Float, CultureInfo.GetCultureInfo("de-DE"), out v))
                return float.IsNaN(v) || float.IsInfinity(v) ? 0f : v;

            return 0f;
        }
    }
}
