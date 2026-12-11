using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
#if !MOBILE
using System.Windows.Forms;
#endif

namespace JUMP_and_RUN
{
    public static class AppSettings
    {
        public static int Volume = 70;
        public static bool Fullscreen = false;
        public static bool StartMaximized = false;

        public static bool AutoRun = false;

        public static string PlayerName = "Spieler";

        // --- Profil / Coins / Shop ---
        // Wichtig: Coins + gekaufte Items sind pro Spieler getrennt.
        // (Settings wie Lautstärke/Vollbild bleiben global.)
        public static int TotalCoins = 0;

        public static string EquippedSkinId = "skin_default";
        public static string EquippedTrailId = "trail_none";
        public static string EquippedAuraId = "aura_none";

        private static readonly HashSet<string> _ownedItems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static string _loadedProfileKey;
        private static string _loadedPlayerName;

        private static readonly Timer _saveDebounce = new Timer();
        private static bool _dirty;
        private static bool _settingsDirty;
        private static long _profileRevision, _profileWriteRevision;
        private static BackgroundFileWriter.Request _profileWrite, _settingsWrite;

        static AppSettings()
        {
            _saveDebounce.Interval = 900;
            _saveDebounce.Tick += (_, __) =>
            {
                _saveDebounce.Stop();
                if (_dirty || _settingsDirty)
                {
                    SaveDebounced();
                    if (_dirty || _settingsDirty) _saveDebounce.Start();
                }
            };
        }

        public static bool OwnsItem(string id)
        {
            EnsureProfileLoaded();
            if (string.IsNullOrWhiteSpace(id)) return false;
            return _ownedItems.Contains(id.Trim());
        }

        public static IReadOnlyCollection<string> OwnedItems
        {
            get
            {
                EnsureProfileLoaded();
                return _ownedItems;
            }
        }

        public static void AddCoins(int amount)
        {
            EnsureProfileLoaded();
            if (amount <= 0) return;

            long next = (long)TotalCoins + amount;
            if (next > int.MaxValue) next = int.MaxValue;
            TotalCoins = (int)next;

            MarkDirty();
        }

        public static bool TrySpendCoins(int amount)
        {
            EnsureProfileLoaded();
            if (amount <= 0) return true;
            if (TotalCoins < amount) return false;

            TotalCoins -= amount;
            if (TotalCoins < 0) TotalCoins = 0;

            MarkDirty();
            return true;
        }

        public static void GrantItem(string id)
        {
            EnsureProfileLoaded();
            if (string.IsNullOrWhiteSpace(id)) return;

            id = id.Trim();
            if (id.Length == 0) return;

            _ownedItems.Add(id);
            MarkDirty();
        }

        internal static void EquipItem(string id, ShopItemType type)
        {
            EnsureProfileLoaded();
            if (string.IsNullOrWhiteSpace(id)) return;
            id = id.Trim();

            if (!OwnsItem(id)) return;

            if (type == ShopItemType.Skin) EquippedSkinId = id;
            else if (type == ShopItemType.Trail) EquippedTrailId = id;
            else if (type == ShopItemType.Aura) EquippedAuraId = id;

            MarkDirty();
        }

        private static void EnsureProfileDefaults()
        {
            // Grund-Items sind immer vorhanden
            _ownedItems.Add("skin_default");
            _ownedItems.Add("trail_none");
            _ownedItems.Add("aura_none");

            if (string.IsNullOrWhiteSpace(EquippedSkinId) || !OwnsItem(EquippedSkinId))
                EquippedSkinId = "skin_default";

            if (string.IsNullOrWhiteSpace(EquippedTrailId) || !OwnsItem(EquippedTrailId))
                EquippedTrailId = "trail_none";

            if (string.IsNullOrWhiteSpace(EquippedAuraId) || !OwnsItem(EquippedAuraId))
                EquippedAuraId = "aura_none";

            if (TotalCoins < 0) TotalCoins = 0;
        }

        private static string SanitizePlayerName(string name)
            => PlayerProfiles.CleanName(name);

        private static string ActivePlayerKey()
            => PlayerProfiles.Key(PlayerName);

        internal static string LegacyPlayerKey(string name)
        {
            string n = name;
            if (string.IsNullOrWhiteSpace(n)) n = "Spieler";

            n = n.Trim().ToLowerInvariant();

            var chars = new List<char>(n.Length);
            for (int i = 0; i < n.Length; i++)
            {
                char c = n[i];
                if (char.IsLetterOrDigit(c)) chars.Add(c);
                else if (c == '_' || c == '-' || c == ' ') chars.Add('_');
            }

            string key = new string(chars.ToArray());
            while (key.Contains("__")) key = key.Replace("__", "_");
            key = key.Trim('_');

            if (key.Length == 0) key = "spieler";
            if (key.Length > 24) key = key.Substring(0, 24);

            return key;
        }

        private static string BaseDir()
        {
            string dir = Path.Combine(
                GameStorage.LocalAppData,
                "JUMP_and_RUN"
            );

            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            return dir;
        }

        private static string ProfilePath(string playerKey)
        {
            return Path.Combine(BaseDir(), "profile_" + playerKey + ".txt");
        }

        private static void EnsureProfileLoaded()
        {
            string key = ActivePlayerKey();

            if (!string.IsNullOrWhiteSpace(_loadedProfileKey) &&
                string.Equals(_loadedProfileKey, key, StringComparison.OrdinalIgnoreCase))
            {
                _loadedPlayerName = SanitizePlayerName(PlayerName);
                return;
            }

            BackgroundFileWriter.Flush();
            _profileWrite = null; _settingsWrite = null;
            if (_dirty && !SaveProfileNow())
            {
                PlayerName = _loadedPlayerName;
                return;
            }

            if (!LoadProfile(key, null) && _loadedPlayerName != null)
                PlayerName = _loadedPlayerName;
        }

        private sealed class LegacyProfile
        {
            public int Coins;
            public List<string> Owned = new List<string>();
            public string Skin;
            public string Trail;
            public string Aura;
        }

        private static bool LoadProfile(string playerKey, LegacyProfile legacy)
        {
            string path;
            bool needsSave;
            string[] lines;
            try
            {
                path = ProfilePath(playerKey);
                needsSave = !File.Exists(path);
                lines = needsSave
                    ? PlayerProfiles.ReadLegacyFile(ProfilePath(LegacyPlayerKey(PlayerName)), PlayerName, LegacyPlayerKey)
                    : File.ReadAllLines(path);
            }
            catch
            {
                return false;
            }

            _loadedProfileKey = playerKey;
            _loadedPlayerName = SanitizePlayerName(PlayerName);

            // harte Defaults (pro Profil)
            TotalCoins = 0;
            EquippedSkinId = "skin_default";
            EquippedTrailId = "trail_none";
            EquippedAuraId = "aura_none";
            _ownedItems.Clear();

            bool loadedFromFile = false;

            try
            {
                if (lines != null)
                {
                    loadedFromFile = true;
                    foreach (var raw in lines)
                    {
                        string line = (raw ?? "").Trim();
                        if (line.Length == 0) continue;

                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;

                        string k = line.Substring(0, eq).Trim();
                        string v = line.Substring(eq + 1).Trim();

                        if (k.Equals("Coins", StringComparison.OrdinalIgnoreCase))
                        {
                            if (int.TryParse(v, out int c)) TotalCoins = c;
                        }
                        else if (k.Equals("OwnedItems", StringComparison.OrdinalIgnoreCase))
                        {
                            _ownedItems.Clear();

                            var parts = v.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                            for (int p = 0; p < parts.Length; p++)
                            {
                                string id = parts[p].Trim();
                                if (id.Length == 0) continue;
                                if (id.Length > 64) continue;
                                _ownedItems.Add(id);
                            }
                        }
                        else if (k.Equals("EquippedSkin", StringComparison.OrdinalIgnoreCase))
                        {
                            if (!string.IsNullOrWhiteSpace(v)) EquippedSkinId = v.Trim();
                        }
                        else if (k.Equals("EquippedTrail", StringComparison.OrdinalIgnoreCase))
                        {
                            if (!string.IsNullOrWhiteSpace(v)) EquippedTrailId = v.Trim();
                        }
                        else if (k.Equals("EquippedAura", StringComparison.OrdinalIgnoreCase))
                        {
                            if (!string.IsNullOrWhiteSpace(v)) EquippedAuraId = v.Trim();
                        }
                    }
                }
            }
            catch
            {
                // kaputte Datei? dann einfach neu anfangen
            }

            // Migration: alte globale Coins/Items landen einmalig im Profil vom aktuellen Spieler
            if (!loadedFromFile && legacy != null)
            {
                try
                {
                    TotalCoins = legacy.Coins;
                    _ownedItems.Clear();
                    for (int i = 0; i < legacy.Owned.Count; i++)
                        _ownedItems.Add(legacy.Owned[i]);

                    if (!string.IsNullOrWhiteSpace(legacy.Skin)) EquippedSkinId = legacy.Skin;
                    if (!string.IsNullOrWhiteSpace(legacy.Trail)) EquippedTrailId = legacy.Trail;
                    if (!string.IsNullOrWhiteSpace(legacy.Aura)) EquippedAuraId = legacy.Aura;
                }
                catch
                {
                    // egal
                }
            }

            EnsureProfileDefaults();

            // Wenn wir migriert haben oder die Datei noch nicht existiert: einmal raus schreiben.
            if (needsSave)
            {
                _dirty = !SaveProfileNow();
                if (_dirty || _settingsDirty) _saveDebounce.Start();
            }
            return true;
        }

        private static void MarkDirty()
        {
            _profileRevision++;
            _dirty = true;
            if (!_saveDebounce.Enabled)
                _saveDebounce.Start();
        }

        private static string SettingsPath()
        {
            return Path.Combine(GameStorage.SettingsDirectory, "settings.txt");
        }

        public static void Load()
        {
            string path = SettingsPath();
            var inputValues=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);

            // Legacy: früher waren Coins/Shop in settings.txt.
            // Jetzt ist das pro Spieler im Profil gespeichert.
            var legacy = new LegacyProfile();
            bool hasLegacy = false;

            if (!File.Exists(path))
            {
                KeyboardBindings.ResetDefaults();
                PlayerName = SanitizePlayerName(PlayerName);
                LoadProfile(ActivePlayerKey(), null);
                return;
            }

            try
            {
                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0) continue;

                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;

                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();
                    if(key.StartsWith("Input.",StringComparison.OrdinalIgnoreCase))inputValues[key]=val;

                    if (key.Equals("Lautstärke", StringComparison.OrdinalIgnoreCase))
                    {
                        if (int.TryParse(val, out int v))
                        {
                            if (v < 0) v = 0;
                            if (v > 100) v = 100;
                            Volume = v;
                        }
                    }
                    else if (key.Equals("Fullscreen", StringComparison.OrdinalIgnoreCase))
                    {
                        if (bool.TryParse(val, out bool b))
                            Fullscreen = b;
                    }
                    else if (key.Equals("StartMaximized", StringComparison.OrdinalIgnoreCase))
                    {
                        if (bool.TryParse(val, out bool b))
                            StartMaximized = b;
                    }
                    else if (key.Equals("AutoRun", StringComparison.OrdinalIgnoreCase) ||
                             key.Equals("AutoRunner", StringComparison.OrdinalIgnoreCase))
                    {
                        if (bool.TryParse(val, out bool b))
                            AutoRun = b;
                    }
                    else if (key.Equals("SpielerName", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!string.IsNullOrWhiteSpace(val))
                            PlayerName = val;
                    }
                    else if (key.Equals("Coins", StringComparison.OrdinalIgnoreCase))
                    {
                        if (int.TryParse(val, out int c))
                        {
                            legacy.Coins = c;
                            hasLegacy = true;
                        }
                    }
                    else if (key.Equals("OwnedItems", StringComparison.OrdinalIgnoreCase))
                    {
                        legacy.Owned.Clear();

                        var parts = val.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                        for (int p = 0; p < parts.Length; p++)
                        {
                            string id = parts[p].Trim();
                            if (id.Length == 0) continue;
                            if (id.Length > 64) continue;
                            legacy.Owned.Add(id);
                        }

                        if (legacy.Owned.Count > 0)
                            hasLegacy = true;
                    }
                    else if (key.Equals("EquippedSkin", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!string.IsNullOrWhiteSpace(val))
                        {
                            legacy.Skin = val.Trim();
                            hasLegacy = true;
                        }
                    }
                    else if (key.Equals("EquippedTrail", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!string.IsNullOrWhiteSpace(val))
                        {
                            legacy.Trail = val.Trim();
                            hasLegacy = true;
                        }
                    }
                    else if (key.Equals("EquippedAura", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!string.IsNullOrWhiteSpace(val))
                        {
                            legacy.Aura = val.Trim();
                            hasLegacy = true;
                        }
                    }
                }

                if (string.IsNullOrWhiteSpace(PlayerName))
                    PlayerName = "Spieler";
            }
            catch
            {
                // wenn die Datei kaputt ist: lieber weiter spielen als crashen
            }

            PlayerName = SanitizePlayerName(PlayerName);

            KeyboardBindings.Load(inputValues);
            LoadProfile(ActivePlayerKey(), hasLegacy ? legacy : null);
        }

        public static bool Save()
        {
            // wird z.B. von SettingsForm benutzt -> direkt raus schreiben
            _saveDebounce.Stop();
            BackgroundFileWriter.Flush();
            _profileWrite = null; _settingsWrite = null;
            SaveNow();
            if (_dirty || _settingsDirty) _saveDebounce.Start();
            return !_dirty && !_settingsDirty;
        }

        private static bool SaveSettingsOnlyNow()
        {
            string path = SettingsPath();

            try
            {
                Directory.CreateDirectory(GameStorage.SettingsDirectory);

                string[] lines = SettingsLines();

                PlayerProfiles.WriteAllLines(path, lines);
                _settingsDirty = false;
                return true;
            }
            catch
            {
                _settingsDirty = true;
                return false;
            }
        }

        private static void SaveNow()
        {
            try
            {
                // Profil separat (Coins/Shop)
                EnsureProfileLoaded();
                _dirty = !SaveProfileNow();
                _settingsDirty = !SaveSettingsOnlyNow();
            }
            catch
            {
                _dirty = true;
                _settingsDirty = true;
            }
        }

        private static string[] SettingsLines() => new[]
        {
            "Lautstärke=" + Volume, "Fullscreen=" + Fullscreen,
            "StartMaximized=" + StartMaximized, "AutoRun=" + AutoRun,
            "SpielerName=" + SanitizePlayerName(PlayerName)
        }.Concat(KeyboardBindings.SettingsLines()).ToArray();

        private static string[] ProfileLines() => new[]
        {
            "PlayerName=" + _loadedPlayerName, "Coins=" + TotalCoins,
            "OwnedItems=" + string.Join(",", _ownedItems.OrderBy(s => s)),
            "EquippedSkin=" + (EquippedSkinId ?? "skin_default"),
            "EquippedTrail=" + (EquippedTrailId ?? "trail_none"),
            "EquippedAura=" + (EquippedAuraId ?? "aura_none")
        };

        private static void SaveDebounced()
        {
            if (_profileWrite != null && _profileWrite.Completed)
            {
                if (_profileWrite.Succeeded && _profileWriteRevision == _profileRevision) _dirty = false;
                _profileWrite = null;
            }
            if (_settingsWrite != null && _settingsWrite.Completed)
            {
                if (_settingsWrite.Succeeded && _settingsWrite.Lines.SequenceEqual(SettingsLines())) _settingsDirty = false;
                _settingsWrite = null;
            }
            if (_dirty && _profileWrite == null && !string.IsNullOrEmpty(_loadedProfileKey))
            {
                _profileWriteRevision = _profileRevision;
                _profileWrite = BackgroundFileWriter.Enqueue(ProfilePath(_loadedProfileKey), ProfileLines());
            }
            if (_settingsDirty && _settingsWrite == null)
                _settingsWrite = BackgroundFileWriter.Enqueue(SettingsPath(), SettingsLines());
        }

        private static bool SaveProfileNow()
        {
            try
            {
                if (string.IsNullOrEmpty(_loadedProfileKey)) return true;

                string path = ProfilePath(_loadedProfileKey);

                string[] lines = ProfileLines();

                PlayerProfiles.WriteAllLines(path, lines);
                _dirty = false;
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool UsePlayer(string name)
        {
            BackgroundFileWriter.Flush();
            _profileWrite = null; _settingsWrite = null;
            name = SanitizePlayerName(name);

            // Wenn noch ungespeicherte Profiländerungen offen sind: erst flushen, dann umschalten.
            // (Wichtig bei schnellem Spielerwechsel im Launcher.)
            if (_dirty && !SaveProfileNow())
            {
                PlayerName = _loadedPlayerName;
                _saveDebounce.Start();
                return false;
            }

            PlayerName = name;
            if (!LoadProfile(ActivePlayerKey(), null))
            {
                PlayerName = _loadedPlayerName ?? "Spieler";
                return false;
            }

            // Spielerwahl einmal global sichern (ohne extra Profil-Write oben drauf).
            SaveSettingsOnlyNow();
            if (_settingsDirty) _saveDebounce.Start();
            return true;
        }
    }
}
