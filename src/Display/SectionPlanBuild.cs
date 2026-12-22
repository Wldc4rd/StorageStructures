// Section units, step 3: from the display index to the packer's kinds and back to a SectionPlan, with the SAME cabinet lookup the
// bay planner uses (ShownRules.CabinetLookup: another mod's accept lists or our sections, the combined containers first), so a kind
// takes in section mode the family it takes today. Kinds on the extra places (gable mounts, rafters, hooks) are planned by the bay
// planner's Extras as today and left out of the sections; the bay plan is still built for them and for the switch-off path.
// Plain C#, no Unity; tests/R11Tests.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Logic;

namespace StorageStructures.Display
{
    public static class SectionPlanBuild
    {
        // The packer's kinds from the index: every kind of every section, its cabinet id by `cabinetOf` (null = none), the kinds in
        // `taken` (shown on an extra place) left out.
        public static List<PackKind> Kinds(DisplayIndex idx, Func<ModelEntry, string, string> cabinetOf, UnitPlan bayPlan) => Kinds(idx, cabinetOf, bayPlan, false, null);

        // Round 12: `storeUnits` on = after the cabinet lookup, StoreUnits.Route may name a storehouse-store unit for the kind (by the
        // other mod's store title through `storeOf` when its lists are installed, else our section, else a name pattern); off = round 11.
        public static List<PackKind> Kinds(DisplayIndex idx, Func<ModelEntry, string, string> cabinetOf, UnitPlan bayPlan, bool storeUnits, Func<string, string> storeOf)
        {
            var L = new List<PackKind>();
            if (idx == null) return L;
            var extra = new HashSet<string>(StringComparer.Ordinal);
            if (bayPlan != null) { foreach (var e in bayPlan.Mounts) extra.Add(e.Key); foreach (var e in bayPlan.Rafters) extra.Add(e.Key); foreach (var e in bayPlan.Hooks) if (!(bayPlan.BunchesOnly && StoreKinds.HasBulk(e.Total))) extra.Add(e.Key); }
            foreach (var se in idx.Sections)
            {
                string sid = se.Section.Id;
                foreach (var m in se.Models)
                {
                    if (extra.Contains(m.Key)) continue;
                    string cab = null;
                    if (m.HasModel && cabinetOf != null) { try { cab = cabinetOf(m, sid); } catch { cab = null; } }
                    if (cab != null && !cab.Split(CabinetFamilies.AltMark).Any(UnitTypes.IsCabinet)) cab = null;
                    if (storeUnits && m.HasModel)
                    {
                        string store = null;
                        try { store = storeOf != null && m.Prefab != null ? storeOf(m.Prefab) : null; } catch { store = null; }
                        string unit = null;
                        try { unit = StoreUnits.Route(sid, m.Prefab, store, cab, m.Stacks); } catch { unit = null; }
                        if (unit != null) cab = unit;
                    }
                    L.Add(new PackKind { Key = m.Key, Prefab = m.Prefab, SectionId = sid, Cabinet = cab, Variant = m.ShownVariant, Stacks = m.Stacks, Fullness = m.Fullness, HasModel = m.HasModel });
                }
            }
            return L;
        }

        public static SectionPlan Plan(DisplayIndex idx, SectionGrid grid, Func<ModelEntry, string, string> cabinetOf, UnitPlan bayPlan, int modelsPerSlot, int cap, SectionPlan previous = null)
            => SectionPacker.Pack(grid, Kinds(idx, cabinetOf, bayPlan), modelsPerSlot, cap, previous);
        public static SectionPlan Plan(DisplayIndex idx, SectionGrid grid, Func<ModelEntry, string, string> cabinetOf, UnitPlan bayPlan, int modelsPerSlot, int cap, SectionPlan previous, bool storeUnits, Func<string, string> storeOf)
            => Guarded(grid, Kinds(idx, cabinetOf, bayPlan, storeUnits, storeOf), storeUnits ? Kinds(idx, cabinetOf, bayPlan) : null, modelsPerSlot, cap, previous);

        // GUARD (as the cabinets' guard in UnitPlanner): the store units never mean more kinds not shown. With them on, the plan is packed
        // both ways; when the plan with store units would count more kinds not shown than the plan without (a small, crowded building
        // where more families each claim a unit), the plan without is used for this repack. `without` null = no comparison.
        public static SectionPlan Guarded(SectionGrid grid, List<PackKind> with, List<PackKind> without, int modelsPerSlot, int cap, SectionPlan previous)
        {
            var a = SectionPacker.Pack(grid, with, modelsPerSlot, cap, previous);
            if (without == null) return a;
            var b = SectionPacker.Pack(grid, without, modelsPerSlot, cap, previous);
            if (a.NotShownKinds <= b.NotShownKinds) return a;
            b.StoreUnitsGuarded = true;
            return b;
        }
    }
}
