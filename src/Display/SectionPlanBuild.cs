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
                    string cab = CabinetFor(m, sid, cabinetOf, storeUnits, storeOf);
                    L.Add(new PackKind { Key = m.Key, Prefab = m.Prefab, SectionId = sid, Cabinet = cab, Variant = m.ShownVariant, Stacks = m.Stacks, Fullness = m.Fullness, HasModel = m.HasModel, Units = m.Total, Type = m.Type });
                }
            }
            return L;
        }

        // The cabinet id of one kind by those routes (null = the plain shelves).
        static string CabinetFor(ModelEntry m, string sid, Func<ModelEntry, string, string> cabinetOf, bool storeUnits, Func<string, string> storeOf)
        {
            string cab = null;
            if (m.HasModel && cabinetOf != null) { try { cab = cabinetOf(m, sid); } catch { cab = null; } }
            if (cab != null && !cab.Split(CabinetFamilies.AltMark).Any(UnitTypes.IsCabinet)) cab = null;
            if (!storeUnits || !m.HasModel) return cab;
            string store = null, unit = null;
            try { store = storeOf != null && m.Prefab != null ? storeOf(m.Prefab) : null; } catch { store = null; }
            try { unit = StoreUnits.Route(sid, m.Prefab, store, cab, m.Stacks); } catch { unit = null; }
            return unit ?? cab;
        }
        // The place a kind is drawn at once it is sorted ("ember cell"), as if it were alone of its family: the size it has there is the size it has while it
        // waits (RealSize.LooseScale). How many there are does not change it, so a heap does not change its sizes as goods come in.
        public static string PlaceOf(ModelEntry m, string sid, Func<ModelEntry, string, string> cabinetOf, bool storeUnits, Func<string, string> storeOf)
            => SectionCatalogue.Get(SectionCatalogue.SpecFor(CabinetFor(m, sid, cabinetOf, storeUnits, storeOf), 1, 1)).Draw + " cell";

        // WORN SIZE (after the routes above, before the packer): a kind the game wears or wields takes the unit its measured size fits (WornUnits.Pick),
        // whatever store or section it has; none fits, or `units` false (a building too crowded for them), and it goes to a plain shelf as a
        // crate with its picture (Worn). `sizeOf` = the worn model's size, null when unknown (then the kind keeps its route).
        public static List<PackKind> WornRoutes(List<PackKind> kinds, DisplayIndex idx, Func<string, (float x, float y, float z)?> sizeOf, bool units)
        {
            if (kinds == null || sizeOf == null || idx == null) return kinds;
            var types = new Dictionary<string, (string type, string skill)>(StringComparer.Ordinal);
            foreach (var se in idx.Sections) foreach (var m in se.Models) types[m.Key] = (m.Type, m.Skill);
            foreach (var k in kinds)
            {
                if (!k.HasModel || !types.TryGetValue(k.Key, out var type)) continue;
                var cls = WornUnits.ClassOf(type.type, k.SectionId, k.Prefab, type.skill);
                if (cls == WornClass.None) continue;
                var s = sizeOf(k.Prefab);
                if (s == null) continue;
                k.Worn = true; k.Cabinet = units ? WornUnits.Pick(cls, s.Value.x, s.Value.y, s.Value.z) : null;
            }
            return kinds;
        }

        // A kind whose model would be drawn magenta (`broken`) takes a plain shelf, where the presenter draws it as a small crate with its picture. Scrolls and
        // maps are drawn as rolls, never by their own model: they keep their rack.
        public static List<PackKind> BrokenRoutes(List<PackKind> kinds, Func<string, bool> broken)
        {
            if (kinds != null && broken != null) foreach (var k in kinds) if (k.HasModel && !CombinedKinds.IsScroll(k.SectionId, k.Prefab) && broken(k.Prefab)) { k.Cabinet = null; k.Worn = true; }
            return kinds;
        }

        public static SectionPlan Plan(DisplayIndex idx, SectionGrid grid, Func<ModelEntry, string, string> cabinetOf, UnitPlan bayPlan, int modelsPerSlot, int cap, SectionPlan previous = null)
            => SectionPacker.Pack(grid, Kinds(idx, cabinetOf, bayPlan), modelsPerSlot, cap, previous);
        public static SectionPlan Plan(DisplayIndex idx, SectionGrid grid, Func<ModelEntry, string, string> cabinetOf, UnitPlan bayPlan, int modelsPerSlot, int cap, SectionPlan previous, bool storeUnits, Func<string, string> storeOf)
            => Guarded(grid, Kinds(idx, cabinetOf, bayPlan, storeUnits, storeOf), storeUnits ? Kinds(idx, cabinetOf, bayPlan) : null, modelsPerSlot, cap, previous);

        // The same guard with the worn units in front: `worn` = the kinds with the worn units, `with` and `without` as below, their worn kinds as
        // crates. The first plan that leaves the fewest kinds unshown is used; its number is kept (Variant) so the patches between repacks
        // route the kinds the same way.
        public static SectionPlan Guarded(SectionGrid grid, List<PackKind> worn, List<PackKind> with, List<PackKind> without, int modelsPerSlot, int cap, SectionPlan previous)
        {
            SectionPlan best = null; int i = 0;
            foreach (var kinds in new[] { worn, with, without })
            {
                int v = i++;
                if (kinds == null) continue;
                var p = SectionPacker.PackWallsFirst(grid, kinds, modelsPerSlot, cap, previous); p.Variant = v; p.StoreUnitsGuarded = v == 2;
                if (best == null || p.NotShownKinds < best.NotShownKinds) best = p;
                if (best.NotShownKinds == 0) break;
            }
            if (best == null || best.NotShownKinds <= best.NoModel) return best;
            // A kind is left without a place: the dense cabinets (SectionPacker.Dense), by the first list of kinds under which they show everything, the weapons on racks of their own if it can be.
            i = 0;
            foreach (var kinds in new[] { worn, with, without })
            {
                int v = i++; if (kinds == null) continue;
                var p = SectionPacker.Dense(grid, kinds, modelsPerSlot, cap, previous); p.Variant = v; p.StoreUnitsGuarded = v == 2;
                if (p.NotShownKinds < best.NotShownKinds) best = p;
                if (best.NotShownKinds <= best.NoModel) break;
            }
            return best;
        }

        // GUARD (as the cabinets' guard in UnitPlanner): the store units never mean more kinds not shown. With them on, the plan is packed
        // both ways; when the plan with store units would count more kinds not shown than the plan without (a small, crowded building
        // where more families each claim a unit), the plan without is used for this repack. `without` null = no comparison.
        public static SectionPlan Guarded(SectionGrid grid, List<PackKind> with, List<PackKind> without, int modelsPerSlot, int cap, SectionPlan previous)
        {
            var a = SectionPacker.Pack(grid, with, modelsPerSlot, cap, previous);
            if (without == null || a.NotShownKinds == 0) return a;   // nothing left out: no second pack
            var b = SectionPacker.Pack(grid, without, modelsPerSlot, cap, previous);
            if (a.NotShownKinds <= b.NotShownKinds) return a;
            b.StoreUnitsGuarded = true;
            return b;
        }
    }
}
