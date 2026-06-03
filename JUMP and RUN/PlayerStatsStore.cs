using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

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
        private static bool _dirty;

        private static readonly Timer _saveDebounce = new Timer();

        static PlayerStatsStore()
        {
            _saveDebounce.Interval = 1200;
            _saveDebounce.Tick += (_, __) =>
            {
                _saveDebounce.Stop();
                if (_dirty) SaveNow();
            };
        }

        private static string FolderPath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JUMP_and_RUN");

        private static string FilePath => Path.Combine(FolderPath, "player_stats.txt");

        public static string NormalizeName(string name)
        {
            string n = (name ?? "").Trim();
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
                // ignorieren (wir wollen niemals wegen Stats crashen)
            }

            return dict;
        }

        private static void EnsureLoaded_NoLock()
        {
            if (_cache != null) return;
            _cache = LoadAll_NoLock();
        }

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
                    if (!string.IsNullOrWhiteSpace(display))
                        stats.Name = display;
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

                long next = stats.CoinsLifetime + amount;
                if (next < 0) next = 0;
                stats.CoinsLifetime = next;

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

                long next = stats.DeathsLifetime + amount;
                if (next < 0) next = 0;
                stats.DeathsLifetime = next;

                MarkDirty_NoLock();
            }
        }

        public static void AddMeters(string name, float meters)
        {
            if (meters <= 0f) return;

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

                float next = stats.MetersLifetime + meters;
                if (next < 0f) next = 0f;
                stats.MetersLifetime = next;

                MarkDirty_NoLock();
            }
        }

        public static void Flush()
        {
            lock (_lock)
            {
                if (_dirty) SaveNow();
            }
        }

        private static void MarkDirty_NoLock()
        {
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

                var ordered = _cache.Values
                    .OrderByDescending(v => v.CoinsLifetime)
                    .ThenBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var sb = new StringBuilder();
                sb.AppendLine("# name\tcoinsLifetime\tdeathsLifetime\tmetersLifetime");

                foreach (var s in ordered)
                {
                    string name = (s.Name ?? "Spieler").Replace('\t', ' ').Trim();
                    if (string.IsNullOrWhiteSpace(name)) name = "Spieler";

                    sb.Append(name);
                    sb.Append('\t');
                    sb.Append(s.CoinsLifetime.ToString(CultureInfo.InvariantCulture));
                    sb.Append('\t');
                    sb.Append(s.DeathsLifetime.ToString(CultureInfo.InvariantCulture));
                    sb.Append('\t');
                    sb.Append(s.MetersLifetime.ToString("0.00", CultureInfo.InvariantCulture));
                    sb.AppendLine();
                }

                File.WriteAllText(FilePath, sb.ToString(), Encoding.UTF8);

                _dirty = false;
            }
            catch
            {
                // ignorieren
            }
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
                return v;

            if (float.TryParse((s ?? "").Trim(), NumberStyles.Float, CultureInfo.GetCultureInfo("de-DE"), out v))
                return v;

            return 0f;
        }
    }
}
