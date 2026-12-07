using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace JUMP_and_RUN
{
    // Achievements / Meilensteine
    // simple Datei-Logik: robust + reicht völlig für einen Arcade-Runner

    internal enum AchievementId
    {
        // Distanz (egal wie)
        Meters100,
        Meters250,
        Meters500,
        Meters750,
        Meters1000,
        Meters1500,
        Meters2000,
        Meters3000,
        Meters4000,
        Meters5000,
        Meters7500,
        Meters10000,

        // Distanz ohne Tod
        NoDeath300m,
        NoDeath500m,
        NoDeath800m,
        NoDeath1200m,
        NoDeath2000m,
        NoDeath3000m,

        // Coins (in einem Run)
        Coins5,
        Coins10,
        Coins15,
        Coins20,
        Coins30,
        Coins40,
        Coins50,

        // Coin-Combo (Best in Run)
        Combo3,
        Combo5,
        Combo8,
        Combo10,
        Combo12,
        Combo15,

        // Checkpoints (in einem Run)
        Checkpoints1,
        Checkpoints3,
        Checkpoints5,
        Checkpoints8,
        Checkpoints12,

        // Checkpoint-Streak (ohne Tod)
        CheckpointStreak3,
        CheckpointStreak5,
        CheckpointStreak8,

        // Difficulty Tier (in einem Run)
        Tier2,
        Tier4,
        Tier6,
        Tier8,
        Tier10,
        Tier12,
        Tier15,
        Tier20,

        // Speed Tier (in einem Run)
        SpeedTier2,
        SpeedTier4,
        SpeedTier6,
        SpeedTier8,
        SpeedTier10,

        // PowerUps (in einem Run)
        PickMagnet,
        PickShield,
        PickScoreX2,
        PickAllThree,
        ShieldSave1,

        // Dash (in einem Run)
        Dash1,
        Dash5,
        Dash10,
        AirDash1,
        AirDash5,

        // Bounce Pads (in einem Run)
        PadBounce1,
        PadBounce5,
        PadBounce10,

        // Mini-Events (in einem Run)
        EventLaser1,
        EventStomper1,
        EventWind1,
        EventAllThree
    }

    internal sealed class AchievementInfo
    {
        public AchievementId Id;
        public string Title;
        public string Description;

        public AchievementInfo(AchievementId id, string title, string description)
        {
            Id = id;
            Title = title;
            Description = description;
        }
    }

    internal static class AchievementStore
    {
        private static readonly object _lock = new object();
        private static Dictionary<AchievementId, bool> _state;
        private static string _loadedForKey;

        private static readonly Dictionary<AchievementId, AchievementInfo> _catalogById;

        public static List<AchievementInfo> Catalog { get; } = new List<AchievementInfo>
        {
            // Distanz
            new AchievementInfo(AchievementId.Meters100, "100m", "Warm-up. Erreiche 100 Meter."),
            new AchievementInfo(AchievementId.Meters250, "250m", "Kleine Runde: 250 Meter schaffen."),
            new AchievementInfo(AchievementId.Meters500, "500m", "Halber Kilometer – weiter so."),
            new AchievementInfo(AchievementId.Meters750, "750m", "Schon ordentlich Strecke gemacht."),
            new AchievementInfo(AchievementId.Meters1000, "1000m", "1 Kilometer in einem Run."),
            new AchievementInfo(AchievementId.Meters1500, "1500m", "Das wird langsam ernst."),
            new AchievementInfo(AchievementId.Meters2000, "2000m", "2 Kilometer – stabil."),
            new AchievementInfo(AchievementId.Meters3000, "3000m", "3 Kilometer, du bist im Flow."),
            new AchievementInfo(AchievementId.Meters4000, "4000m", "4 Kilometer – Respekt."),
            new AchievementInfo(AchievementId.Meters5000, "5000m", "5 Kilometer. Maschine."),
            new AchievementInfo(AchievementId.Meters7500, "7500m", "7,5 km – Ausdauer pur."),
            new AchievementInfo(AchievementId.Meters10000, "10000m", "10 km – das ist ein Statement."),

            // No-Death
            new AchievementInfo(AchievementId.NoDeath300m, "300m ohne Tod", "Erreiche 300 Meter ohne zu sterben."),
            new AchievementInfo(AchievementId.NoDeath500m, "500m ohne Tod", "Erreiche 500 Meter in einem Run ohne zu sterben."),
            new AchievementInfo(AchievementId.NoDeath800m, "800m ohne Tod", "800 Meter ohne einen einzigen Fehler."),
            new AchievementInfo(AchievementId.NoDeath1200m, "1200m ohne Tod", "1,2 km ohne Tod."),
            new AchievementInfo(AchievementId.NoDeath2000m, "2000m ohne Tod", "2 km ohne Tod – richtig clean."),
            new AchievementInfo(AchievementId.NoDeath3000m, "3000m ohne Tod", "3 km ohne Tod. Stark."),

            // Coins
            new AchievementInfo(AchievementId.Coins5, "5 Coins", "Sammle 5 Coins in einem Run."),
            new AchievementInfo(AchievementId.Coins10, "10 Coins", "Sammle 10 Coins, ohne dass der Run neu startet."),
            new AchievementInfo(AchievementId.Coins15, "15 Coins", "15 Coins in einem Run."),
            new AchievementInfo(AchievementId.Coins20, "20 Coins", "20 Coins in einem Run."),
            new AchievementInfo(AchievementId.Coins30, "30 Coins", "30 Coins – jetzt wird’s greedy."),
            new AchievementInfo(AchievementId.Coins40, "40 Coins", "40 Coins in einem Run."),
            new AchievementInfo(AchievementId.Coins50, "50 Coins", "50 Coins… okay, du sammelst alles ein."),

            // Coin-Combos
            new AchievementInfo(AchievementId.Combo3, "Combo x3", "Sammle 3 Coins schnell hintereinander."),
            new AchievementInfo(AchievementId.Combo5, "Combo x5", "5er Coin-Combo im Run."),
            new AchievementInfo(AchievementId.Combo8, "Combo x8", "8er Coin-Combo im Run."),
            new AchievementInfo(AchievementId.Combo10, "Combo x10", "10er Coin-Combo. Nice."),
            new AchievementInfo(AchievementId.Combo12, "Combo x12", "12er Coin-Combo – der Magnet ist neidisch."),
            new AchievementInfo(AchievementId.Combo15, "Combo x15", "15er Combo. Du bist nicht mehr aufzuhalten."),

            // Checkpoints
            new AchievementInfo(AchievementId.Checkpoints1, "Checkpoint", "Aktiviere deinen ersten Checkpoint."),
            new AchievementInfo(AchievementId.Checkpoints3, "3 Checkpoints", "Erreiche 3 Checkpoints in einem Run."),
            new AchievementInfo(AchievementId.Checkpoints5, "5 Checkpoints", "Erreiche 5 Checkpoints in einem Run."),
            new AchievementInfo(AchievementId.Checkpoints8, "8 Checkpoints", "Erreiche 8 Checkpoints in einem Run."),
            new AchievementInfo(AchievementId.Checkpoints12, "12 Checkpoints", "12 Checkpoints in einem Run. Marathon."),

            // Checkpoint-Streak
            new AchievementInfo(AchievementId.CheckpointStreak3, "3 Checkpoints am Stück", "Aktiviere 3 Checkpoints hintereinander, ohne zu sterben."),
            new AchievementInfo(AchievementId.CheckpointStreak5, "5 Checkpoints am Stück", "5 Checkpoints ohne Tod am Stück."),
            new AchievementInfo(AchievementId.CheckpointStreak8, "8 Checkpoints am Stück", "8 Checkpoints ohne Tod – ultra clean."),

            // Tier
            new AchievementInfo(AchievementId.Tier2, "Tier 2", "Erreiche Difficulty Tier 2."),
            new AchievementInfo(AchievementId.Tier4, "Tier 4", "Erreiche Difficulty Tier 4."),
            new AchievementInfo(AchievementId.Tier6, "Tier 6", "Erreiche Difficulty Tier 6."),
            new AchievementInfo(AchievementId.Tier8, "Tier 8", "Erreiche Difficulty Tier 8."),
            new AchievementInfo(AchievementId.Tier10, "Tier 10", "Erreiche Difficulty Tier 10."),
            new AchievementInfo(AchievementId.Tier12, "Tier 12", "Erreiche Difficulty Tier 12."),
            new AchievementInfo(AchievementId.Tier15, "Tier 15", "Erreiche Difficulty Tier 15."),
            new AchievementInfo(AchievementId.Tier20, "Tier 20", "Erreiche Difficulty Tier 20. Aua."),

            // Speed
            new AchievementInfo(AchievementId.SpeedTier2, "Speed Tier 2", "Werde schneller: Speed Tier 2 erreichen."),
            new AchievementInfo(AchievementId.SpeedTier4, "Speed Tier 4", "Speed Tier 4 erreichen."),
            new AchievementInfo(AchievementId.SpeedTier6, "Speed Tier 6", "Speed Tier 6 erreichen."),
            new AchievementInfo(AchievementId.SpeedTier8, "Speed Tier 8", "Speed Tier 8 erreichen."),
            new AchievementInfo(AchievementId.SpeedTier10, "Speed Tier 10", "Speed Tier 10 erreichen."),

            // PowerUps
            new AchievementInfo(AchievementId.PickMagnet, "Magnet eingesammelt", "Sammle einen Coin-Magneten ein."),
            new AchievementInfo(AchievementId.PickShield, "Shield eingesammelt", "Sammle ein Shield ein."),
            new AchievementInfo(AchievementId.PickScoreX2, "Score x2", "Sammle ein Score-x2 PowerUp ein."),
            new AchievementInfo(AchievementId.PickAllThree, "Alle PowerUps", "Sammle Magnet, Shield und Score-x2 im selben Run."),
            new AchievementInfo(AchievementId.ShieldSave1, "Gerettet!", "Das Shield rettet dich vor einem Treffer."),

            // Dash
            new AchievementInfo(AchievementId.Dash1, "Dash", "Nutze Dash zum ersten Mal."),
            new AchievementInfo(AchievementId.Dash5, "Dash x5", "Nutze Dash 5x in einem Run."),
            new AchievementInfo(AchievementId.Dash10, "Dash x10", "Nutze Dash 10x in einem Run."),
            new AchievementInfo(AchievementId.AirDash1, "AirDash", "Dash in der Luft (1x)."),
            new AchievementInfo(AchievementId.AirDash5, "AirDash x5", "5 AirDashes in einem Run."),

            // Pads
            new AchievementInfo(AchievementId.PadBounce1, "Bounce!", "Nutze ein Bounce Pad."),
            new AchievementInfo(AchievementId.PadBounce5, "Bounce x5", "Nutze 5 Bounce Pads in einem Run."),
            new AchievementInfo(AchievementId.PadBounce10, "Bounce x10", "10 Bounces in einem Run."),

            // Events
            new AchievementInfo(AchievementId.EventLaser1, "Laser-Phase", "Überstehe eine komplette Laser-Phase."),
            new AchievementInfo(AchievementId.EventStomper1, "Stomper-Phase", "Überstehe eine komplette Stomper-Phase."),
            new AchievementInfo(AchievementId.EventWind1, "Wind-Phase", "Überstehe eine komplette Wind-Phase."),
            new AchievementInfo(AchievementId.EventAllThree, "Alle Phasen", "Überstehe Laser, Stomper und Wind im selben Run."),
        };

        static AchievementStore()
        {
            _catalogById = new Dictionary<AchievementId, AchievementInfo>();
            foreach (var a in Catalog)
                _catalogById[a.Id] = a;
        }

        public static string TitleOf(AchievementId id)
        {
            if (_catalogById.TryGetValue(id, out var info))
                return info.Title;
            return id.ToString();
        }

        private static string ActivePlayerKey()
            => PlayerProfiles.Key(AppSettings.PlayerName);

        internal static string LegacyPlayerKey(string name)
            => NormalizeKey(PlayerProfiles.CleanName(name));

        private static string NormalizeKey(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "spieler";

            var sb = new System.Text.StringBuilder(name.Length);

            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];

                if (char.IsLetterOrDigit(c))
                {
                    sb.Append(char.ToLowerInvariant(c));
                }
                else if (c == '-' || c == '_')
                {
                    sb.Append(c);
                }
                else if (char.IsWhiteSpace(c))
                {
                    sb.Append('_');
                }
                else
                {
                    sb.Append('_');
                }
            }

            string key = sb.ToString().Trim('_');
            if (key.Length == 0) key = "spieler";
            if (key.Length > 24) key = key.Substring(0, 24);

            return key;
        }

        private static string BaseDir()
        {
            string dir = System.IO.Path.Combine(
                GameStorage.LocalAppData,
                "JUMP_and_RUN"
            );

            return dir;
        }

        private static string LegacyPath()
        {
            return System.IO.Path.Combine(BaseDir(), "achievements.txt");
        }

        private static string LegacyBackupPath()
        {
            return System.IO.Path.Combine(BaseDir(), "achievements_legacy.txt");
        }

        private static string MigrateFlagPath()
        {
            return System.IO.Path.Combine(BaseDir(), "achievements_migrated.flag");
        }

        private static string PlayerPath(string playerKey)
        {
            return System.IO.Path.Combine(BaseDir(), "achievements_" + playerKey + ".txt");
        }

        private static void EnsureMigrated(string playerKey)
        {
            try
            {
                string target = PlayerPath(playerKey);
                if (System.IO.File.Exists(target)) return;

                string name = PlayerProfiles.CleanName(AppSettings.PlayerName);
                string[] previous = PlayerProfiles.ReadLegacyFile(PlayerPath(LegacyPlayerKey(name)), name, LegacyPlayerKey);
                if (previous != null)
                {
                    PlayerProfiles.WriteAllLines(target, new[] { "PlayerName=" + name }.Concat(previous));
                    return;
                }

                string legacy = LegacyPath();
                if (!System.IO.File.Exists(legacy)) return;

                string flag = MigrateFlagPath();
                if (System.IO.File.Exists(flag)) return;

                // einmalig migrieren: alt -> Spieler-Datei
                PlayerProfiles.WriteAllLines(target, new[] { "PlayerName=" + name }.Concat(System.IO.File.ReadAllLines(legacy)));

                try
                {
                    // Alte globale Datei behalten wir als Backup (damit nichts verloren geht)
                    System.IO.File.Move(legacy, LegacyBackupPath());
                }
                catch
                {
                    // egal
                }

                try
                {
                    System.IO.File.WriteAllText(flag, DateTime.UtcNow.ToString("O"));
                }
                catch
                {
                    // egal
                }
            }
            catch
            {
                // egal
            }
        }

        private static void EnsureLoaded()
        {
            string key = ActivePlayerKey();

            lock (_lock)
            {
                if (_state != null && string.Equals(_loadedForKey, key, StringComparison.OrdinalIgnoreCase))
                    return;

                _loadedForKey = key;

                _state = new Dictionary<AchievementId, bool>();
                foreach (var a in Catalog) _state[a.Id] = false;

                string path = PlayerPath(key);

                try
                {
                    string[] lines;
                    if (!_snapshots.TryGetValue(path,out lines))
                    {
                        EnsureMigrated(key);
                        if (!System.IO.File.Exists(path)) return;
                        lines=System.IO.File.ReadAllLines(path);
                    }
                    foreach (var line in lines)
                    {
                        string s = (line ?? "").Trim();
                        if (s.Length == 0 || s.StartsWith("#")) continue;

                        var parts = s.Split('=');
                        if (parts.Length != 2) continue;

                        if (Enum.TryParse(parts[0].Trim(), out AchievementId id))
                        {
                            string v = parts[1].Trim();
                            bool val = v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase);
                            if (_state.ContainsKey(id)) _state[id] = val;
                        }
                    }
                }
                catch
                {
                    // kaputte Datei? egal -> leer starten
                }
            }
        }


        private static readonly Dictionary<string,string[]> _snapshots = new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string,string[]> _pendingWrites = new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> _failedWrites = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static bool _writerRunning;
        internal static Action<string,string[]> WriteOverride { get; set; }

        private static void StartWriter_NoLock()
        {
            if (_writerRunning || _pendingWrites.Count==0) return;
            _writerRunning=true;
            ThreadPool.QueueUserWorkItem(_=>WritePending());
        }

        private static void WritePending()
        {
            while (true)
            {
                KeyValuePair<string,string[]> entry;
                lock (_lock)
                {
                    if (_pendingWrites.Count==0)
                    {
                        _writerRunning=false; Monitor.PulseAll(_lock); return;
                    }
                    entry=_pendingWrites.First(); _pendingWrites.Remove(entry.Key);
                }
                bool saved=false;
                try
                {
                    var writer=WriteOverride;
                    if (writer!=null) writer(entry.Key,entry.Value);
                    else PlayerProfiles.WriteAllLines(entry.Key,entry.Value);
                    saved=true;
                }
                catch { /* Beim nächsten Flush erneut versuchen; Zustand bleibt im Speicher. */ }
                lock (_lock)
                {
                    if (saved) _failedWrites.Remove(entry.Key);
                    else _failedWrites.Add(entry.Key);
                }
            }
        }

        internal static bool Flush()
        {
            lock (_lock)
            {
                foreach (string path in _failedWrites) _pendingWrites[path]=_snapshots[path];
                _failedWrites.Clear(); StartWriter_NoLock();
                while (_writerRunning) Monitor.Wait(_lock);
                return _failedWrites.Count==0;
            }
        }

        private static void Save()
        {
            lock (_lock)
            {
                EnsureLoaded();

                try
                {
                    var lines = new List<string>();
                    lines.Add("# JUMP_and_RUN Achievements");
                    lines.Add("PlayerName=" + PlayerProfiles.CleanName(AppSettings.PlayerName));

                    foreach (var a in Catalog)
                    {
                        bool unlocked = _state.TryGetValue(a.Id, out var v) && v;
                        lines.Add(a.Id + "=" + (unlocked ? "1" : "0"));
                    }

                    string path=PlayerPath(_loadedForKey ?? ActivePlayerKey());
                    var snapshot=lines.ToArray();
                    _snapshots[path]=snapshot; _pendingWrites[path]=snapshot;
                    StartWriter_NoLock();
                }
                catch
                {
                    // write fail -> ignorieren (nicht kritisch)
                }
            }
        }

        public static bool IsUnlocked(AchievementId id)
        {
            EnsureLoaded();
            lock (_lock) return _state.TryGetValue(id, out var v) && v;
        }

        public static bool Unlock(AchievementId id)
        {
            EnsureLoaded();

            lock (_lock)
            {
                if (_state.TryGetValue(id, out var v) && v) return false;
                _state[id] = true;
                Save();
                return true;
            }
        }

        public static Dictionary<AchievementId, bool> GetSnapshot()
        {
            EnsureLoaded();
            lock (_lock)
                return new Dictionary<AchievementId, bool>(_state);
        }
    }
}
