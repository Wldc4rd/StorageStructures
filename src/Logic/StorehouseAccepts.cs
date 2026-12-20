// Cabinets r1 step 2, the pure half of the Storehouse bridge (src/Compat/StorehouseLists.cs reads the game). Input: the
// (section, key, value) triples of another mod's public BepInEx config, as the running game has them. Output: the (store title,
// accept list) rows CabinetMap is built from, a joined string that says whether anything changed (the map is rebuilt only then),
// and the one load-time count line. Only entries whose key is exactly "Accepts" are used; a section "<n> - <Title>" gives the title
// "<Title>" (the number is the other mod's ordering and may change). Never throws on null or odd input. Tests: tests/CabinetBridgeTests.cs.
using System;
using System.Collections.Generic;
using System.Text;

namespace StorageStructures.Logic
{
    public static class StorehouseAccepts
    {
        public const string Key = "Accepts";

        // "4 - Metal Rack (tall)" -> "Metal Rack (tall)"; a section without the "<digits> - " head is kept as it is (trimmed).
        public static string Title(string section)
        {
            if (section == null) return null;
            string t = section.Trim();
            int i = 0;
            while (i < t.Length && char.IsDigit(t[i])) i++;
            if (i == 0 || i >= t.Length) return t;
            int j = i;
            while (j < t.Length && t[j] == ' ') j++;
            if (j == i || j >= t.Length || t[j] != '-') return t;
            string rest = t.Substring(j + 1);
            if (rest.Length == 0 || rest[0] != ' ') return t;
            rest = rest.Trim();
            return rest.Length == 0 ? t : rest;
        }

        // Rows in a stable order (by section name, ordinal), so the same config read in any order gives the same map.
        public static List<KeyValuePair<string, string>> Rows(IEnumerable<(string section, string key, string value)> entries)
        {
            var found = new List<(string section, string value)>();
            if (entries != null)
                foreach (var (section, key, value) in entries)
                {
                    if (string.IsNullOrEmpty(section) || key != Key) continue;
                    found.Add((section, value ?? ""));
                }
            found.Sort((a, b) => string.CompareOrdinal(a.section, b.section));
            var rows = new List<KeyValuePair<string, string>>(found.Count);
            foreach (var f in found) rows.Add(new KeyValuePair<string, string>(Title(f.section), f.value));
            return rows;
        }

        // One string for the whole table: equal strings = nothing to rebuild.
        public static string Joined(IEnumerable<KeyValuePair<string, string>> rows)
        {
            if (rows == null) return "";
            var sb = new StringBuilder();
            // Length-prefixed, so no title or list can run into the next one.
            foreach (var r in rows) sb.Append(r.Key?.Length ?? -1).Append(':').Append(r.Key).Append(r.Value?.Length ?? -1).Append(':').Append(r.Value).Append('\n');
            return sb.ToString();
        }

        // How many distinct item kinds (non-empty prefab names) have a store by `storeOf`, of how many.
        public static (int withStore, int total) Count(IEnumerable<string> prefabs, Func<string, string> storeOf)
        {
            if (prefabs == null) return (0, 0);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            int with = 0;
            foreach (var p in prefabs)
            {
                if (string.IsNullOrEmpty(p) || !seen.Add(p)) continue;
                string store = null;
                try { store = storeOf?.Invoke(p); } catch { store = null; }
                if (store != null) with++;
            }
            return (with, seen.Count);
        }

        public static string CountLine(int withStore, int total)
            => $"Cabinets: {withStore} of {total} item kinds have a store, {Math.Max(0, total - withStore)} fall back.";
    }
}
