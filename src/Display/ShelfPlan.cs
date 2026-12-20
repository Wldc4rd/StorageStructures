// 0.9.0 ROUND 1 PLANNER, SUPERSEDED in round 2 by UnitPlan.cs (the presenter no longer calls it). Kept because its tests in
// tests/ShelfTests.cs stay (no test is deleted); nothing in the mod references ShelfPlanner any more. From the display index (sections -> item models -> stacks) to a SHELF PLAN: which slot
// of which bay shows which item kind at which fill level. Plain C#, no Unity, checked in tests/ShelfTests.cs. The presenter
// (src/Display/ShelfPresenter.cs, client only) only draws what this says; it never reads the inventory itself.
//
// The rule (design-shown-r1.md section 2):
// - Bays are given to sections in the index's table order. A section needs ceil(kinds / slotsPerBay) bays; when the building has
//   that many, every section gets its need and the bays left over go round the sections in table order, one each. When it
//   has fewer, bays go to the sections with the most kinds, one each, then round those sections up to their need; a section
//   that got none is UNPLACED (listed on the door sign). Bay
//   allotment depends on KIND counts only, never on stack counts, so adding or taking stacks of a kind already there moves nothing.
// - Inside a section the shown kinds (the most plentiful first when there are more kinds than slots) stand in prefab-name order,
//   each kind one unit, then the plentiful kinds get extra units (one per StacksPerExtraUnit stacks, at most MaxUnitsPerKind) while
//   the section's slots and the building's cap allow. The units of one kind stand side by side.
// - Fill level 1..4 per kind from its stack count (FillLevel): one stack looks like one thing, ten or more like a full shelf.
// - A kind that does not fit is counted in its section's NotShown (the bay sign says "+N more kinds"); a section with no bay is in
//   Unplaced; a kind with no model is counted, never drawn. Nothing is silent, nothing is refused: storage is untouched.
// - Cap: at most `cap` units in the whole building. One unit per shown kind first (sections in order), extras after; past the cap
//   the remaining kinds are counted as not shown.
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageStructures.Display
{
    public sealed class ShelfUnit
    {
        public int Slot;            // ShelfLayout slot index (plan order)
        public int Bay;
        public string SectionId;
        public string Key, Prefab;  // ModelEntry.Key / Prefab
        public int Variant;
        public int Fill;            // 1..4
        public int Stacks;
        public long Total;
    }

    public sealed class BayShow
    {
        public int Bay;
        public string SectionId;    // null = empty bay
        public int Signature;       // what is drawn in this bay; the presenter rebuilds a bay only when this moved
        public int NotShown;        // the sign on this bay (the section's last bay carries it)
        public readonly List<ShelfUnit> Units = new List<ShelfUnit>();
    }

    public sealed class SectionShow
    {
        public string Id;
        public int FirstBay, Bays;
        public int Kinds, Shown, NotShown, Units;
    }

    public sealed class ShelfPlan
    {
        public int BayCount, SlotsPerBay, Cap;
        public readonly List<BayShow> Bays = new List<BayShow>();
        public readonly List<SectionShow> Sections = new List<SectionShow>();
        public readonly List<(string id, int kinds)> Unplaced = new List<(string, int)>();   // sections with contents and no bay
        public IEnumerable<ShelfUnit> Units => Bays.SelectMany(b => b.Units);
        public int UnitCount => Bays.Sum(b => b.Units.Count);
        public int NotShownKinds => Sections.Sum(s => s.NotShown) + Unplaced.Sum(u => u.kinds);
        public SectionShow Section(string id) => Sections.FirstOrDefault(s => s.Id == id);
    }

    public static class ShelfPlanner
    {
        public const int StacksPerExtraUnit = 20, MaxUnitsPerKind = 4, Fills = 4;

        // 1 stack: 1; 2-3: 2; 4-9: 3; 10 or more: 4 (a full shelf).
        public static int FillLevel(int stacks) => stacks <= 1 ? 1 : stacks <= 3 ? 2 : stacks <= 9 ? 3 : Fills;

        public static int UnitsWanted(int stacks) => Math.Min(MaxUnitsPerKind, 1 + Math.Max(0, stacks) / StacksPerExtraUnit);

        public static ShelfPlan Plan(DisplayIndex idx, int bays, int slotsPerBay, int cap)
        {
            var plan = new ShelfPlan { BayCount = Math.Max(0, bays), SlotsPerBay = Math.Max(0, slotsPerBay), Cap = Math.Max(0, cap) };
            for (int b = 0; b < plan.BayCount; b++) plan.Bays.Add(new BayShow { Bay = b });
            if (idx == null || plan.BayCount == 0 || plan.SlotsPerBay == 0) { if (idx != null) foreach (var se in idx.Sections) plan.Unplaced.Add((se.Section.Id, se.Models.Count)); return plan; }

            // Kinds with a model per section (a kind without one is counted on the sign, never placed).
            var secs = idx.Sections;
            int n = secs.Count;
            var drawable = new List<ModelEntry>[n];
            var kinds = new int[n];
            for (int i = 0; i < n; i++) { drawable[i] = secs[i].Models.Where(m => m.HasModel).ToList(); kinds[i] = secs[i].Models.Count; }

            // Bay allotment from kind counts only.
            var give = new int[n];
            var need = new int[n];
            int needSum = 0;
            for (int i = 0; i < n; i++) { need[i] = Math.Max(1, (drawable[i].Count + plan.SlotsPerBay - 1) / plan.SlotsPerBay); needSum += need[i]; }
            var byKinds = Enumerable.Range(0, n).OrderByDescending(i => kinds[i]).ThenBy(i => i).ToList();   // most kinds first, then table order
            if (needSum <= plan.BayCount)
            {
                // Every section its need; the bays left over go round in TABLE order (not by size), so a new kind in one section
                // moves another section only when the first one's need grew by a whole bay.
                for (int i = 0; i < n; i++) give[i] = need[i];
                int left = plan.BayCount - needSum;
                for (int k = 0; left > 0 && n > 0; k++, left--) give[k % n]++;
            }
            else
            {
                // Not enough for every need: one bay each to the sections with the most kinds, then the bays left go round those
                // sections in table order until each has its need. Every bay is used; what still does not fit is on the signs.
                int left = plan.BayCount;
                foreach (int i in byKinds) if (left > 0) { give[i] = 1; left--; }
                bool any = true;
                while (left > 0 && any)
                {
                    any = false;
                    for (int i = 0; i < n && left > 0; i++) if (give[i] > 0 && give[i] < need[i]) { give[i]++; left--; any = true; }
                }
            }

            // Place, section by section in table order.
            int bay = 0, unitsLeft = plan.Cap;
            var placed = new List<(int sec, ModelEntry m, int units)>();
            for (int i = 0; i < n; i++)
            {
                var ss = new SectionShow { Id = secs[i].Section.Id, Kinds = kinds[i], FirstBay = bay, Bays = give[i] };
                if (give[i] == 0) { plan.Unplaced.Add((ss.Id, kinds[i])); continue; }
                int slots = give[i] * plan.SlotsPerBay;
                // Shown kinds: the most plentiful first (index order: Total desc, then key), as many as fit the slots and the cap.
                int showN = Math.Min(Math.Min(drawable[i].Count, slots), unitsLeft);
                var shown = drawable[i].Take(showN).OrderBy(m => m.Key, StringComparer.Ordinal).ToList();
                var units = shown.ToDictionary(m => m.Key, m => 1, StringComparer.Ordinal);
                unitsLeft -= showN;
                int room = Math.Min(slots - showN, unitsLeft);
                // Extra units for the plentiful kinds, one round at a time, most stacks first, while slots and cap allow.
                var byStacks = shown.OrderByDescending(m => m.Stacks).ThenBy(m => m.Key, StringComparer.Ordinal).ToList();
                bool any = true;
                while (room > 0 && any)
                {
                    any = false;
                    foreach (var m in byStacks)
                    {
                        if (room <= 0) break;
                        if (units[m.Key] < UnitsWanted(m.Stacks)) { units[m.Key]++; room--; unitsLeft--; any = true; }
                    }
                }
                int slot = 0;
                foreach (var m in shown)
                {
                    for (int u = 0; u < units[m.Key]; u++, slot++)
                    {
                        int b = bay + slot / plan.SlotsPerBay;
                        var unit = new ShelfUnit { Slot = b * plan.SlotsPerBay + slot % plan.SlotsPerBay, Bay = b, SectionId = ss.Id, Key = m.Key, Prefab = m.Prefab,
                            Variant = m.ShownVariant, Fill = FillLevel(m.Stacks), Stacks = m.Stacks, Total = m.Total };
                        plan.Bays[b].Units.Add(unit);
                        ss.Units++;
                    }
                }
                ss.Shown = showN;
                ss.NotShown = kinds[i] - showN;
                for (int b = bay; b < bay + give[i]; b++) plan.Bays[b].SectionId = ss.Id;
                plan.Bays[bay + give[i] - 1].NotShown = ss.NotShown;   // the sign hangs on the section's last bay
                plan.Sections.Add(ss);
                bay += give[i];
            }
            foreach (var b in plan.Bays) b.Signature = Signature(b);
            return plan;
        }

        // What a bay shows, as one number: its section, every unit's slot, key, variant and fill, and its sign.
        public static int Signature(BayShow b)
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + StableHash(b.SectionId ?? "");
                foreach (var u in b.Units)
                {
                    h = h * 31 + u.Slot;
                    h = h * 31 + StableHash(u.Key);
                    h = h * 31 + u.Variant;
                    h = h * 31 + u.Fill;
                }
                return h * 31 + b.NotShown;
            }
        }

        // The bays whose look differs between two plans (both over the same layout): what the presenter rebuilds.
        public static List<int> ChangedBays(ShelfPlan from, ShelfPlan to)
        {
            var L = new List<int>();
            int n = Math.Max(from?.Bays.Count ?? 0, to?.Bays.Count ?? 0);
            for (int b = 0; b < n; b++)
            {
                int a = from != null && b < from.Bays.Count ? from.Bays[b].Signature : 0;
                int c = to != null && b < to.Bays.Count ? to.Bays[b].Signature : 0;
                if (a != c) L.Add(b);
            }
            return L;
        }

        static int StableHash(string s)
        {
            unchecked
            {
                int h = 5381;
                if (s != null) foreach (char c in s) h = h * 33 ^ c;
                return h;
            }
        }
    }
}
