using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace JUMP_and_RUN
{
    internal static class PlayerProfiles
    {
        internal static string CleanName(string name)
        {
            name = new string((name ?? "").Select(c => char.IsWhiteSpace(c) || char.IsControl(c) ? ' ' : c).ToArray());
            name = name.Replace('|', '_').Trim();
            if (name.Length == 0) return "Spieler";
            return name.Length > 18 ? name.Substring(0, 18).TrimEnd() : name;
        }

        internal static string Key(string name)
        {
            var key = new StringBuilder("v2~");
            foreach (char c in PlayerStatsStore.NormalizeName(CleanName(name)))
            {
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
                    key.Append(c);
                else
                    key.Append('~').Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
            }
            return key.ToString();
        }

        internal static string StoredName(IEnumerable<string> lines)
        {
            foreach (string line in lines)
            {
                int separator = line.IndexOf('=');
                if (separator > 0 && line.Substring(0, separator).Trim().Equals("PlayerName", StringComparison.OrdinalIgnoreCase))
                    return CleanName(line.Substring(separator + 1));
            }
            return null;
        }

        internal static string NameFromKey(string key)
        {
            if (!key.StartsWith("v2~", StringComparison.Ordinal)) return null;
            var name = new StringBuilder();
            for (int i = 3; i < key.Length; i++)
            {
                if (key[i] != '~')
                {
                    name.Append(key[i]);
                    continue;
                }

                if (i + 4 >= key.Length || !ushort.TryParse(key.Substring(i + 1, 4), NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture, out ushort c))
                    return null;
                name.Append((char)c);
                i += 4;
            }
            return name.Length == 0 ? null : CleanName(name.ToString());
        }

        internal static string[] ReadLegacyFile(string path, string name, Func<string, string> legacyKey)
        {
            if (!File.Exists(path)) return null;
            string[] lines = File.ReadAllLines(path);
            string owner = StoredName(lines);
            if (owner == null)
            {
                string key = legacyKey(name);
                var knownOwners = PlayerStatsStore.GetKnownDisplayNames(int.MaxValue)
                    .Concat(HighscoreStore.LoadAll().Select(run => run.Name))
                    .Where(candidate => legacyKey(candidate).Equals(key, StringComparison.OrdinalIgnoreCase))
                    .GroupBy(Key)
                    .Select(group => group.First())
                    .Take(2)
                    .ToList();
                owner = knownOwners.Count == 1 ? CleanName(knownOwners[0]) : CleanName(name);
                WriteAllLines(path, lines.Concat(new[] { "PlayerName=" + owner }));
            }
            return Key(owner) == Key(name) ? lines : null;
        }

        internal static void WriteAllLines(string path, IEnumerable<string> lines)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllLines(temporary, lines);
                if (File.Exists(path))
                    File.Replace(temporary, path, null);
                else
                    File.Move(temporary, path);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }
    }
}
