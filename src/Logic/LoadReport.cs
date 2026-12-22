// 0.6.0 task A. The record of which parts of the mod loaded, as plain C# (tests/ResilienceTests.cs). Plugin.Awake runs
// each part under Guard.Run; a failing part is logged once as ERROR with its consequence and the rest still loads. The report
// decides two things from the outcome: the one-line self-check in the log, and whether a building may OPEN (the size hooks are
// what keep every row reachable; RESILIENCE.md section 3 shows opening small keeps the items, so "read-only-safe" means the
// window refuses only when the SIZE part failed, because then an upgrade or deposit would be reasoning about rows that do not exist).
using System.Collections.Generic;
using System.Text;

namespace StorageStructures.Logic
{
    public enum Part
    {
        Config,        // settings bound
        Prefabs,       // the three pieces registered (1st priority: ZDOs owned by a real object)
        Size,          // Container.Awake/Load size hooks (2nd priority: every stored row reachable)
        Guards,        // CanBeRemoved + ApplyDamage: no spill while holding items
        Window,        // our storage window
        Upgrades,      // paid upgrade + RPC
        Toughness,     // health, modifiers
        Display,       // the display index (sections -> kinds -> totals)
        Shown,         // 0.9.0: shelves, racks and shown item models (client only)
        SeneaL,        // SeneaL UI compatibility
        Commands,      // console commands
        DataVersion,   // sstruct_data stamp/migration hook
        Backups,       // server-side journal (D)
        Reload,        // 0.9.4: reload timing in the log, identical reloads skipped (client only)
        Other,         // Harmony classes no part claimed (safety net, warned)
    }

    public sealed class PartState
    {
        public Part Part;
        public bool Ok;
        public string Error;   // exception message when !Ok
    }

    public sealed class LoadReport
    {
        readonly Dictionary<Part, PartState> states = new Dictionary<Part, PartState>();

        public static readonly Dictionary<Part, string> Consequence = new Dictionary<Part, string>
        {
            [Part.Config] = "settings fall back to defaults; nothing stored is affected",
            [Part.Prefabs] = "placed buildings have NO prefab: invisible on a dedicated server (kept in the save), DELETED on a listen server (RESILIENCE.md L1); restore from the backup folder",
            [Part.Size] = "containers open at their size's minimum rows; items beyond stay in the save (RESILIENCE.md section 3) but our window is refused to avoid acting on missing rows",
            [Part.Guards] = "a full building CAN be dismantled or destroyed and spills its items into crates (RESILIENCE.md L2), and the write guard is off: contents that were never loaded can be saved over what is stored",
            [Part.Window] = "the vanilla chest grid shows instead of our window",
            [Part.Upgrades] = "no upgrades (buildings keep their rows)",
            [Part.Toughness] = "vanilla chest health and damage rules",
            [Part.Display] = "no display index, so no shown contents",
            [Part.Shown] = "no shelves or shown item models; buildings work as storage exactly as before",
            [Part.SeneaL] = "SeneaL UI's chest panel may draw over our window",
            [Part.Commands] = "sstruct_* console commands missing",
            [Part.DataVersion] = "no data-version stamp or migration; buildings open as version 1",
            [Part.Backups] = "no server-side backup copies are written",
            [Part.Reload] = "reload timing in the log, skipping of identical reloads, or the single change notice per reload is off (the reason above says which step failed); such reloads are the game's own, as before 0.9.4",
            [Part.Other] = "an unclassified hook is missing; see the warning naming it",
        };

        public void Set(Part part, bool ok, string error = null) => states[part] = new PartState { Part = part, Ok = ok, Error = error };

        // 0.8.4: notes that ride the self-check line without failing a part (a hammer-menu picture that was not rendered).
        readonly List<string> warnings = new List<string>();
        public void Warn(string text) { if (!string.IsNullOrEmpty(text)) warnings.Add(text); }
        public IEnumerable<string> Warnings => warnings;

        public bool Ok(Part part) => states.TryGetValue(part, out var s) && s.Ok;

        public bool Known(Part part) => states.ContainsKey(part);

        public IEnumerable<PartState> All => states.Values;

        public int Failed { get { int n = 0; foreach (var s in states.Values) if (!s.Ok) n++; return n; } }

        // Buildings may open through our window only when the size hooks are in place (and the prefabs, trivially: no prefab, no building).
        public bool MayOpen => Ok(Part.Prefabs) && Ok(Part.Size);

        public string RefusalMessage => Ok(Part.Size)
            ? null
            : "Storage Structures loaded with its size hook missing; this building is read-only until the mod is repaired (its items are safe in the world file).";

        // One ERROR line for a failed part.
        public static string ErrorLine(Part part, string error) =>
            $"Storage Structures: part {part} FAILED ({error}). Consequence: {Consequence[part]}.";

        // The self-check line at the end of start-up.
        public string Summary(string version)
        {
            var sb = new StringBuilder();
            sb.Append("Storage Structures ").Append(version).Append(" self-check: ");
            if (Failed == 0) sb.Append("all parts active");
            else sb.Append(Failed).Append(" part(s) FAILED");
            sb.Append(" [");
            bool first = true;
            foreach (Part p in System.Enum.GetValues(typeof(Part)))
            {
                if (!states.TryGetValue(p, out var s)) continue;
                if (!first) sb.Append(", ");
                first = false;
                sb.Append(p).Append(s.Ok ? " ok" : " FAILED");
            }
            sb.Append("]; buildings ").Append(MayOpen ? "open normally" : "are READ-ONLY-SAFE (window refused)").Append('.');
            if (warnings.Count > 0) sb.Append(" Warnings: ").Append(string.Join("; ", warnings)).Append('.');
            return sb.ToString();
        }
    }
}
