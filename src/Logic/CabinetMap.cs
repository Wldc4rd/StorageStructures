// Cabinet map: item kind -> store. Which Storehouse
// store (cabinet kind) a shown item kind belongs in, from Storehouse's OWN accept lists as the running game has them, with null =
// our generic shelf. Pure logic (no Unity, no BepInEx), tests/CabinetTests.cs. The table is read at run time from the public BepInEx
// config of com.joostliebregts.storehouse (section "<n> - <store title>", key "Accepts"; server-synced there, so a server change
// follows); nothing of Storehouse is copied here.
// Matching follows what Storehouse 0.8.8's own filter does with a list (read in its decompiled Filter.Resolve/Allows, not copied):
// comma-separated, trimmed, empty entries skipped; an entry with '*' is a pattern, '*' = any letters, anchored, case-sensitive; a
// plain entry is a prefab name, resolved case-insensitively. Its TYPE rules (e.g. "one-handed weapons" for a list left empty) are
// code, not config, and are NOT reproduced: such kinds fall back to our shelf (design section 3).
// Choice when several stores take a kind: a store that NAMES it beats one that only matches a pattern; within each, the caller's
// preference order (the stores we can draw well), then table order. Deterministic.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace StorageStructures.Logic
{
    public sealed class CabinetMap
    {
        sealed class Store { public string Name; public int Rank; public HashSet<string> Names; public List<Regex> Patterns; }

        readonly List<Store> stores = new List<Store>();
        readonly Dictionary<string, string> memo = new Dictionary<string, string>(StringComparer.Ordinal);

        public int Stores => stores.Count;

        public static CabinetMap Build(IEnumerable<KeyValuePair<string, string>> accepts, IList<string> preference)
        {
            var m = new CabinetMap();
            if (accepts == null) return m;
            int order = 0;
            foreach (var row in accepts)
            {
                order++;
                if (string.IsNullOrEmpty(row.Key) || string.IsNullOrEmpty(row.Value)) continue;
                var s = new Store { Name = row.Key, Names = new HashSet<string>(StringComparer.OrdinalIgnoreCase), Patterns = new List<Regex>() };
                foreach (var raw in row.Value.Split(','))
                {
                    string e = raw.Trim();
                    if (e.Length == 0) continue;
                    if (e.Contains("*")) s.Patterns.Add(new Regex("^" + Regex.Escape(e).Replace("\\*", ".*") + "$", RegexOptions.CultureInvariant));
                    else s.Names.Add(e);
                }
                if (s.Names.Count == 0 && s.Patterns.Count == 0) continue;
                int p = preference == null ? -1 : preference.IndexOf(row.Key);
                s.Rank = (p >= 0 ? p : 100000) * 1000 + order;   // preferred stores first, then table order
                m.stores.Add(s);
            }
            m.stores.Sort((a, b) => a.Rank.CompareTo(b.Rank));
            return m;
        }

        // The store for this item prefab name, or null (our generic shelf). Never throws.
        public string For(string prefab)
        {
            if (string.IsNullOrEmpty(prefab)) return null;
            if (memo.TryGetValue(prefab, out var hit)) return hit;
            string found = null;
            foreach (var s in stores) if (s.Names.Contains(prefab)) { found = s.Name; break; }
            if (found == null)
                foreach (var s in stores)
                {
                    foreach (var r in s.Patterns) if (r.IsMatch(prefab)) { found = s.Name; break; }
                    if (found != null) break;
                }
            memo[prefab] = found;
            return found;
        }
    }
}
