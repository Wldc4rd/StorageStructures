// Cabinets r1 step 2. The Storehouse bridge, game side: when the Storehouse mod (GUID com.joostliebregts.storehouse) is loaded, read
// the "Accepts" entries of its PUBLIC BepInEx config (Chainloader.PluginInfos[guid].Instance.Config, the standard BepInEx API) and
// build the CabinetMap that says which store, if any, takes each item kind. READ ONLY: no entry is set, the file is never saved,
// nothing of the mod's own types or private members is touched (no reflection). Server-synced values arrive in the same entries, so
// a server edit is followed: the table is re-read when asked and the map rebuilt only when the joined string changed.
// Everything is inside try: any failure (mod absent, another version, odd config) gives an EMPTY map, which means every kind keeps
// today's shelf, plus ONE info line per distinct reason. The parsing is pure and tested (src/Logic/StorehouseAccepts.cs).
using System;
using System.Collections.Generic;
using BepInEx.Bootstrap;
using StorageStructures.Logic;

namespace StorageStructures.Compat
{
    public static class StorehouseLists
    {
        public const string Guid = "com.joostliebregts.storehouse";

        static CabinetMap map = CabinetMap.Build(null, null);
        static string joined = "";
        static string lastNote, lastCount;
        public static int Version { get; private set; }   // +1 per rebuilt map, so a presenter can tell the map moved

        static float nextRead = -1f;
        public const float ReadEvery = 5f;   // seconds between config reads (one walk of the other mod's entries)

        // The current map (empty when the mod is absent or its config cannot be read). Never throws. The config is walked at most once
        // every ReadEvery seconds; in between the last map is returned.
        public static CabinetMap Current()
        {
            try
            {
                float now = UnityEngine.Time.realtimeSinceStartup;
                if (now < nextRead) return map;
                nextRead = now + ReadEvery;
                var rows = StorehouseAccepts.Rows(Read());
                string j = StorehouseAccepts.Joined(rows);
                if (j != joined)
                {
                    map = CabinetMap.Build(rows, CabinetFamilies.Preference);
                    joined = j;
                    Version++;
                    Note(rows.Count == 0 ? "Cabinets: no Storehouse accept lists found; every kind uses our own section table." : $"Cabinets: Storehouse accept lists read ({map.Stores} stores with a list).");
                }
            }
            catch (Exception e)
            {
                if (joined != "") { map = CabinetMap.Build(null, null); joined = ""; Version++; }
                Note($"Cabinets: Storehouse lists could not be read ({e.GetType().Name}); every kind uses our own section table.");
            }
            return map;
        }

        static IEnumerable<(string, string, string)> Read()
        {
            var L = new List<(string, string, string)>();
            if (Chainloader.PluginInfos == null || !Chainloader.PluginInfos.TryGetValue(Guid, out var info) || info == null || !info.Instance) return L;
            var cfg = info.Instance.Config;
            if (cfg == null) return L;
            foreach (var kv in cfg)
            {
                if (kv.Key == null || kv.Value == null || kv.Key.Key != StorehouseAccepts.Key) continue;
                L.Add((kv.Key.Section, kv.Key.Key, kv.Value.BoxedValue as string));
            }
            return L;
        }

        static void Note(string line)
        {
            if (line == lastNote) return;
            lastNote = line;
            try { Plugin.Log.LogInfo(line); } catch { }
        }

        // The load-time count line over every item kind the game knows (ObjectDB). Guarded; never throws.
        public static void LogCount()
        {
            try
            {
                var db = ObjectDB.instance;
                if (!db || db.m_items == null) return;
                var names = new List<string>(db.m_items.Count);
                foreach (var go in db.m_items) if (go) names.Add(go.name);
                nextRead = -1f;
                var m = Current();
                var (n, total) = StorehouseAccepts.Count(names, m.For);
                string line = StorehouseAccepts.CountLine(n, total);
                if (line != lastCount) { lastCount = line; Plugin.Log.LogInfo(line); }   // once, again only if the count moved
            }
            catch (Exception e)
            {
                try { Plugin.Log.LogInfo($"Cabinets: count skipped ({e.GetType().Name})."); } catch { }
            }
        }
    }
}
