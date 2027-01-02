// 0.9.0 round 2 (design-shown-r2.md section 1). The CATALOGUE of storage unit types a bay can become, as pure data (no
// Unity). the author 12/18 14:50Z: "each type of item should have one or more shelf/units that it can fit in and the mod should
// dynamically figure out the optimal way to generate the right units in the right places so that everything has a place ... It
// just needs to look reasonable." A bay (ColsPerBay columns x the run's levels) is furnished at run time as ONE of these types by the
// planner (src/Display/UnitPlan.cs) from what is stored; the furniture is vanilla parts from Layout.Parts (BayParts), the goods are
// item-model copies in the type's CELLS. A cell is the unit of capacity: a shelf has two cells per level (one slot each), a bulk unit
// one cell per level (a compartment the bay's whole width). StacksPerCell is the "looks reasonable" density: how many stacks one
// full compartment stands for at density 1 (the planner raises the density when a building is fuller than its bays; UnitPlan).
// ModelsFull is how many model copies a full cell draws (the shelf takes the [Display] Models per slot setting instead).
// Nothing here is a count a player can read: the models say "some", "half" and "full", not numbers.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public sealed class UnitType
    {
        public string Id;             // shelf, crib, bin, basket, rail
        public string Title;
        public int CellsPerLevel;     // 2 = one cell per slot (shelf); 1 = one compartment per level (bulk)
        public int StacksPerCell;     // stacks one full cell stands for at density 1
        public int ModelsFull;        // copies drawn in a full cell (shelf: Models per slot setting)
        public bool PreferOutside;    // takes the outside lean-to bays first (timber and ore live under a lean-to, not in the room)
        public float CellFillH;       // the part of the cell's height the models may use (heaps are low, hung hides are tall)
        public bool Upright;          // models stand on the cell floor (shelf, bin, basket, crib) or hang from the level above (rail)
        public string Arrange;        // cabinets r1: CabinetArrange rule for the copies in a cell (lie, heap, rows, hang); null = the presenter's grid
        public bool Cabinet;          // cabinets r1: chosen per kind by CabinetFamilies, never by a section's TypesFor list
        public bool Fill;             // a combined container: its kinds share as few bays as hold them (the planner does not spread it)
        public int MinModels;         // copies a stocked cell never shows fewer of (0 = the usual 1); a pile is never one bar alone
        public int MaxCopies = 8;     // the most copies a cell of this type ever draws
        public bool OnePerStack;      // a copy stands for one stack (worn things): never more copies than stacks, all of them while they fit
        public int Span;              // > 0: a cell runs over the whole width of the unit (this many metres), not one metre
        public int ByUnits, UnitsFull; // > 0: the copies follow the UNITS the cell stands for (RealSize.Copies), at most ByUnits, full at UnitsFull
        public bool GemsOnly;         // ... for gems only; the other goods of the unit keep the usual count
        public float FrontDeep;       // > 0: a cell is only this deep, at the front edge of its board (a hole half a metre deep hides what stands in its middle)
        public bool Hang;             // copies hung by their top (ShownOrient.FitHung), not standing
    }

    public static class UnitTypes
    {
        public const string Shelf = "shelf", Crib = "crib", Bin = "bin", Basket = "basket", Rail = "rail";
        // Section units: the dresser (garments rolled on its top, drawers below) and the shield and weapon stand (a foot rail on the
        // floor, shields on edge side-on, long weapons upright, blades hung). Drawn only over a unit run (SectionCatalogue); the bay
        // planner never chooses them (not in any section's list; CabinetFamilies never names them).
        public const string Dresser = "dresser", WeaponStand = "weaponstand";
        // The dense cabinet of a full building (SectionPacker.Pack, `dense`): the scroll rack's furniture with a board more, twelve small places a metre, goods of any kind drawn as on the plain shelf.
        public const string Pigeonhole = "pigeonhole";

        public static readonly UnitType[] All =
        {
            new UnitType { Id = Shelf,  Title = "Shelf rack",   CellsPerLevel = 2, StacksPerCell = 1, ModelsFull = 1, PreferOutside = false, CellFillH = 0.9f, Upright = true, ByUnits = RealSize.ShelfGems, UnitsFull = RealSize.GemFull, GemsOnly = true },
            new UnitType { Id = Crib,   Title = "Timber crib",  CellsPerLevel = 1, StacksPerCell = 8, ModelsFull = 2, PreferOutside = true,  CellFillH = 0.9f, Upright = true },
            new UnitType { Id = Bin,    Title = "Bin",          CellsPerLevel = 1, StacksPerCell = 8, ModelsFull = 2, PreferOutside = true,  CellFillH = 0.7f, Upright = true },
            new UnitType { Id = Basket, Title = "Basket crate", CellsPerLevel = 1, StacksPerCell = 6, ModelsFull = 2, PreferOutside = false, CellFillH = 0.7f, Upright = true },
            new UnitType { Id = Rail,   Title = "Hide rail",    CellsPerLevel = 1, StacksPerCell = 4, ModelsFull = 2, PreferOutside = false, CellFillH = 0.9f, Upright = false },
            // Cabinets r1 (vanilla parts only, BayParts): picked per kind by CabinetFamilies (another mod's accept lists, or our section
            // route); the six ids equal CabinetFamilies' unit ids.
            new UnitType { Id = CabinetFamilies.MetalRack,  Title = "Metal rack",     CellsPerLevel = 1, StacksPerCell = 8, ModelsFull = 4, PreferOutside = false, CellFillH = 0.8f, Upright = true,  Arrange = CabinetArrange.Lie,  Cabinet = true },
            new UnitType { Id = CabinetFamilies.OreBin,     Title = "Ore bin",        CellsPerLevel = 1, StacksPerCell = 8, ModelsFull = 4, PreferOutside = true,  CellFillH = 0.7f, Upright = true,  Arrange = CabinetArrange.Heap, Cabinet = true },
            new UnitType { Id = CabinetFamilies.TimberCrib, Title = "Timber crib",    CellsPerLevel = 1, StacksPerCell = 8, ModelsFull = 4, PreferOutside = true,  CellFillH = 0.9f, Upright = true,  Arrange = CabinetArrange.Lie,  Cabinet = true },
            new UnitType { Id = CabinetFamilies.MeadRack,   Title = "Mead rack",      CellsPerLevel = 1, StacksPerCell = 6, ModelsFull = 4, PreferOutside = false, CellFillH = 0.8f, Upright = true,  Arrange = CabinetArrange.Rows, Cabinet = true },
            new UnitType { Id = CabinetFamilies.Larder,     Title = "Larder shelves", CellsPerLevel = 1, StacksPerCell = 6, ModelsFull = 4, PreferOutside = false, CellFillH = 0.8f, Upright = true,  Arrange = CabinetArrange.Rows, Cabinet = true },
            new UnitType { Id = CabinetFamilies.HideRack,   Title = "Hide rack",      CellsPerLevel = 1, StacksPerCell = 4, ModelsFull = 3, PreferOutside = false, CellFillH = 0.9f, Upright = false, Arrange = CabinetArrange.Hang, Cabinet = true },
            // Weapon racks r1: the SHELF's capacity (two cells a level, one stack a cell, Models per slot copies, inside first), so for the
            // same kinds it never needs more bays than the shelf and the planner's tie goes to it; only the furniture and the hang differ.
            // real-r1 step 2: the open produce crate: a crate the bay's width per level (bottom board, a low front side and two end
            // cheeks, CrateSideH high), a heap of up to 6 copies in it by how full it is; 8 stacks a crate at density 1 (as a bin).
            new UnitType { Id = CabinetFamilies.ProduceCrate, Title = "Produce crate", CellsPerLevel = 1, StacksPerCell = 8, ModelsFull = 6, PreferOutside = false, CellFillH = 0.7f, Upright = true, Arrange = CabinetArrange.Crate, Cabinet = true },
            // real-r1: the valuables tray: the crate's furniture and heap (4 copies full; 6 stacks a tray so a hoard spreads over more trays).
            new UnitType { Id = CabinetFamilies.Tray, Title = "Tray", CellsPerLevel = 1, StacksPerCell = 6, ModelsFull = 4, PreferOutside = false, CellFillH = 0.6f, Upright = true, Arrange = CabinetArrange.Crate, Cabinet = true, ByUnits = RealSize.GemCap, UnitsFull = RealSize.GemFull, GemsOnly = true },
            new UnitType { Id = CabinetFamilies.WeaponRack, Title = "Weapon rack",    CellsPerLevel = 2, StacksPerCell = 1, ModelsFull = 1, PreferOutside = false, CellFillH = 0.9f, Upright = false, Arrange = CabinetArrange.Rack, Cabinet = true },
            // The scroll rack: four pigeonholes a level, many kinds to one rack, each hole a pile of rolls (CombinedKinds.ScrollRack).
            new UnitType { Id = CabinetFamilies.ScrollRack, Title = "Scroll rack", CellsPerLevel = ScrollRack.Holes, StacksPerCell = ScrollRack.StacksPerHole, ModelsFull = ScrollRack.RollMax, PreferOutside = false, CellFillH = 0.9f, Upright = true, Arrange = CabinetArrange.Scroll, Cabinet = true, Fill = true },
            // The armour peg rack: a pole under each level's top, three pieces of armour hung in a row a level (one kind a peg place).
            new UnitType { Id = CabinetFamilies.ArmourRack, Title = "Armour pegs", CellsPerLevel = 3, StacksPerCell = 2, ModelsFull = 2, PreferOutside = false, CellFillH = 0.9f, Upright = false, Arrange = CabinetArrange.Hang, Cabinet = true, Fill = true, Hang = true },
            // The bar pile: the metal rack's furniture, two kinds a level, each a pile of at least two bars lying along the run.
            // Family shelves (FamilyShelf): four kinds a level (pigeonhole cells, as the scroll rack's), each in a vessel on the board;
            // 3 stacks a cell at density 1 so 1-2 stacks show 2 copies and 3 or more show 3 (never one alone; a heap, not a count). Filled, not spread.
            new UnitType { Id = CabinetFamilies.TubShelf, Title = "Tubs", CellsPerLevel = 4, StacksPerCell = 3, ModelsFull = 3, PreferOutside = false, CellFillH = 0.9f, Upright = true, Arrange = FamilyShelf.Tub, Cabinet = true, Fill = true, MinModels = 2 },
            new UnitType { Id = CabinetFamilies.TrayShelf, Title = "Trinket trays", CellsPerLevel = 4, StacksPerCell = 3, ModelsFull = 3, PreferOutside = false, CellFillH = 0.9f, Upright = true, Arrange = FamilyShelf.Tray, Cabinet = true, Fill = true, MinModels = 2, ByUnits = RealSize.ShelfGems, UnitsFull = RealSize.GemFull, GemsOnly = true },
            new UnitType { Id = CabinetFamilies.BottleShelf, Title = "Bottle crates", CellsPerLevel = 4, StacksPerCell = 3, ModelsFull = 3, PreferOutside = false, CellFillH = 0.9f, Upright = true, Arrange = FamilyShelf.Bottles, Cabinet = true, Fill = true, MinModels = 2 },
            // Food and arrows (FamilyShelf): four kinds a level. A board of cooked food, meat hung from a rail under the board above,
            // arrows standing in a quiver tub (3 to 5, never fewer than 3: a quiver of one arrow is not a quiver).
            new UnitType { Id = CabinetFamilies.FoodBoard, Title = "Food boards", CellsPerLevel = 4, StacksPerCell = 3, ModelsFull = 3, PreferOutside = false, CellFillH = 0.9f, Upright = true, Arrange = FamilyShelf.Board, Cabinet = true, Fill = true, MinModels = 2 },
            new UnitType { Id = CabinetFamilies.FoodHooks, Title = "Meat rail", CellsPerLevel = 4, StacksPerCell = 3, ModelsFull = 3, PreferOutside = false, CellFillH = FamilyShelf.HooksFillH, Upright = false, Arrange = FamilyShelf.Hooks, Cabinet = true, Fill = true, MinModels = 2, Hang = true },
            new UnitType { Id = CabinetFamilies.QuiverShelf, Title = "Quiver tubs", CellsPerLevel = 4, StacksPerCell = 3, ModelsFull = 5, PreferOutside = false, CellFillH = 0.9f, Upright = true, Arrange = FamilyShelf.Quiver, Cabinet = true, Fill = true, MinModels = 3 },
            new UnitType { Id = CabinetFamilies.BarPile, Title = "Bar pile", CellsPerLevel = 2, StacksPerCell = 4, ModelsFull = 4, PreferOutside = false, CellFillH = 0.8f, Upright = true, Arrange = CabinetArrange.Lie, Cabinet = true, Fill = true, MinModels = 2 },
        };

        // Section units: types drawn ONLY over a unit run (SectionCatalogue.UnitRun), never over a building's full-height bay, so they
        // are kept out of `All` (which the bay planner and the per-bay furniture checks walk). Dresser: one level (its top), three
        // places a metre, each a kind rolled in two or three bundles; 2 stacks a place. Weapon stand: one tall level, three cells a metre,
        // three cells a metre (weapons are narrow), 2 stacks a cell and 2-3 copies (several shields lean on each other).
        public static readonly UnitType[] SectionOnly =
        {
            new UnitType { Id = Dresser, Title = "Dresser", CellsPerLevel = 3, StacksPerCell = 2, ModelsFull = 3, PreferOutside = false, CellFillH = 0.9f, Upright = true, Arrange = SectionArrange.Rolled, Cabinet = true, Fill = true, MinModels = 2 },
            new UnitType { Id = Pigeonhole, Title = "Pigeonholes", CellsPerLevel = ScrollRack.Holes, StacksPerCell = ScrollRack.StacksPerHole, ModelsFull = 1, PreferOutside = false, CellFillH = 0.9f, Upright = true, Fill = true, FrontDeep = 0.28f, ByUnits = RealSize.ShelfGems, UnitsFull = RealSize.GemFull, GemsOnly = true },
            new UnitType { Id = WeaponStand, Title = "Shield and weapon stand", CellsPerLevel = 3, StacksPerCell = 2, ModelsFull = 3, PreferOutside = false, CellFillH = 0.9f, Upright = false, Arrange = SectionArrange.Stand, Cabinet = true, Fill = true, MinModels = 2 },
        };

        public static UnitType Get(string id)
        {
            foreach (var t in All) if (t.Id == id) return t;
            foreach (var t in SectionOnly) if (t.Id == id) return t;
            foreach (var t in StoreUnits.Types) if (t.Id == id) return t;
            foreach (var t in WornUnits.Types) if (t.Id == id) return t;
            return All[0];
        }

        public static bool IsCabinet(string id) { foreach (var t in All) if (t.Id == id) return t.Cabinet; foreach (var t in SectionOnly) if (t.Id == id) return t.Cabinet; foreach (var t in StoreUnits.Types) if (t.Id == id) return t.Cabinet; foreach (var t in WornUnits.Types) if (t.Id == id) return t.Cabinet; return false; }

        // Section id (DefaultSections) -> the unit types it may sit in, preferred first. A section not listed sits on the shelf; a
        // kind whose section's types all fail still goes to the shelf (UnitPlan's sharing fallback): nothing is left without a place.
        static readonly Dictionary<string, string[]> bySection = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["wood"] = new[] { Crib, Shelf },
            ["ore"] = new[] { Bin, Shelf },
            ["stone"] = new[] { Bin, Shelf },
            ["metal"] = new[] { Bin, Shelf },
            ["bones"] = new[] { Bin, Shelf },
            ["valuables"] = new[] { Bin, Shelf },
            ["goo"] = new[] { Basket, Shelf },          // tar, resin, sap: tubs (drawn as a basket crate; no vanilla barrel part is in Layout.Parts)
            ["glowing"] = new[] { Basket, Shelf },
            ["apothecary"] = new[] { Basket, Shelf },   // greydwarf eyes, feathers, bait
            ["seeds"] = new[] { Basket, Shelf },
            ["produce"] = new[] { Basket, Shelf },
            ["pantry"] = new[] { Basket, Shelf },
            ["fish"] = new[] { Basket, Shelf },
            ["meat"] = new[] { Basket, Shelf },
            ["meals"] = new[] { Basket, Shelf },
            ["meads"] = new[] { Basket, Shelf },
            ["hides"] = new[] { Rail, Shelf },
        };

        public static string[] TypesFor(string sectionId)
            => sectionId != null && bySection.TryGetValue(sectionId, out var t) ? t : new[] { Shelf };

        public static UnitType Preferred(string sectionId) => Get(TypesFor(sectionId)[0]);

        // Cells in one bay of this type on a run with `levels` levels.
        public static int CellsPerBay(UnitType t, int levels) => Math.Max(0, levels) * t.CellsPerLevel;

        // Copies drawn in a cell that stands for `stacks` stacks of a kind at `density` (StacksPerCell x density stacks make a full
        // cell), `modelsFull` copies when full, never fewer than 1 while anything is there. Shelf at density 1: one stack per cell,
        // `fullness` (count / max stack size, 0..1) decides between 1 and modelsFull copies (the author 3.1).
        public static int Models(int stacks, int stacksPerCell, int density, int modelsFull, float fullness)
        {
            if (stacks <= 0 || modelsFull <= 0) return 0;
            float fill;
            if (stacksPerCell * density <= 1) fill = fullness;
            else fill = Math.Min(1f, stacks / (float)(stacksPerCell * density));
            int n = (int)Math.Ceiling(modelsFull * Math.Max(0f, Math.Min(1f, fill)) - 1e-4f);
            return Math.Max(1, Math.Min(modelsFull, n));
        }

        // The copies a full cell of this type draws at the models-per-slot setting.
        public static int FullOf(UnitType t, int modelsPerSlot) => t.Id == Shelf ? modelsPerSlot : Math.Min(t.MaxCopies, t.ModelsFull * modelsPerSlot);

        // The copies of a cell that stands for `stacks` stacks: as Models, never under MinModels; a type of one copy a stack shows them all, to its full.
        public static int CopiesOf(UnitType t, int stacks, int density, int modelsFull, float fullness)
        {
            if (t.OnePerStack) return Math.Max(1, Math.Min(modelsFull, stacks));
            int n = Models(stacks, t.StacksPerCell, density, modelsFull, fullness);
            return t.MinModels > 0 ? Math.Min(modelsFull, Math.Max(n, t.MinModels)) : n;
        }

        // The same where the units are known: a type that counts by units (gems in a tray, idols on their steps) shows them by RealSize.Copies.
        public static bool CountsUnits(UnitType t, string prefab) => t.ByUnits > 0 && (!t.GemsOnly || RealSize.IsGem(prefab, RealSize.GemPlace(t.Id)));
        public static int CopiesOf(UnitType t, int stacks, int density, int modelsFull, float fullness, string prefab, long units, bool worn)
            => units > 0 && !worn && CountsUnits(t, prefab) ? RealSize.Copies(units, t.ByUnits, t.UnitsFull) : CopiesOf(t, stacks, density, modelsFull, fullness);
        // The most copies the presenter draws in a cell of this type.
        public static int MostCopies(UnitType t, string prefab) => CountsUnits(t, prefab) ? t.ByUnits : t.MaxCopies;

        // The furniture of ONE bay of this type: vanilla parts (Layout.Parts) in footprint space. Shelf: a board per level and a post
        // at each end of the bay. Crib: posts at each end and a beam front and back at each level (an open log crib). Bin and basket:
        // a board per level and an upright front board (a lip, LipH high) so a heap is held. Rail: posts and one beam per level under
        // the level above, hides hang from it. Outside runs: the same, standing on the ground (Rack.BaseY).
        // A level has its own board wherever something else does not carry it: everywhere but on the floor slab. (A unit standing on another
        // section has its lowest level a metre or two up: without a board its goods stood on nothing.)
        public static bool NeedsBoard(Rack r, float y) => r.Outside || y > Layout.FloorT + 0.03f;

        public const float LipH = 0.25f;
        public static List<PartBox> BayParts(UnitType t, Rack r, int bay, Style st)
        {
            if (t != null && StoreUnits.IsType(t.Id)) return StoreUnits.BayParts(t, r, bay, st);   // round 12: the storehouse-store units
            if (t != null && WornUnits.IsType(t.Id)) return WornUnits.BayParts(t, r, bay, st);   // worn things at worn size
            var L = new List<PartBox>();
            if (r == null || t == null) return L;
            float a0, a1;   // the bay's extent along the run
            float used = ShelfLayout.ColsPerBay * ShelfLayout.SlotW;
            if (r.AlongZ) { a1 = r.Z1 - bay * used; a0 = a1 - used; } else { a0 = r.X0 + bay * used; a1 = a0 + used; }
            float across = r.AlongZ ? (r.X0 + r.X1) / 2f : (r.Z0 + r.Z1) / 2f;
            float topY = ShelfLayout.LevelY(r, r.Levels - 1);
            float postH = topY + (t.Id == Rail || t.Id == CabinetFamilies.HideRack || t.Id == CabinetFamilies.WeaponRack || t.Id == WeaponStand || t.Id == CabinetFamilies.ScrollRack || t.Id == Pigeonhole || t.Id == CabinetFamilies.ArmourRack ? r.SlotH : t.Id == CabinetFamilies.FoodHooks ? r.SlotH + ShelfLayout.BoardT : 0f) - r.BaseY;
            // Posts at the bay's two ends, on the wall side (an island's shared centre line for its two faces).
            float back = r.AlongZ ? (r.FaceX > 0 ? r.X0 + ShelfLayout.RackPostT / 2f : r.X1 - ShelfLayout.RackPostT / 2f)
                                  : (r.FaceZ > 0 ? r.Z0 + ShelfLayout.RackPostT / 2f : r.Z1 - ShelfLayout.RackPostT / 2f);
            foreach (float a in new[] { a0 + ShelfLayout.RackPostT / 2f, a1 - ShelfLayout.RackPostT / 2f })
            {
                if (r.AlongZ) L.Add(Box(st.Post, Fit.Post, back, r.BaseY + postH / 2f, a, ShelfLayout.RackPostT, postH, ShelfLayout.RackPostT));
                else L.Add(Box(st.Post, Fit.Post, a, r.BaseY + postH / 2f, back, ShelfLayout.RackPostT, postH, ShelfLayout.RackPostT));
            }
            if (t.Id == CabinetFamilies.ScrollRack || t.Id == Pigeonhole) { ScrollRackParts(L, r, a0, a1, across); return L; }
            if (t.Cabinet) { CabinetLevels(L, t, r, a0, a1, across, st); return L; }
            for (int lv = 0; lv < r.Levels; lv++)
            {
                float y = ShelfLayout.LevelY(r, lv);
                if (t.Id == Crib || t.Id == Rail)
                {
                    // Beams across the bay: crib at the level's board height front and back; rail one beam at the level's top (the
                    // level above's board height), from which the hides hang.
                    float by = t.Id == Rail ? y + r.SlotH - ShelfLayout.BoardT / 2f : y + ShelfLayout.BeamT / 2f;   // a crib's beams sit on the level's board
                    // One beam per level: the rail's on the centre line, the crib's at the front only (the wall or the island's other face
                    // is behind), to keep the parts per bay low (the cost table in design-shown-r2.md section 5).
                    var acrossAt = new[] { t.Id == Rail ? across : Front(r, ShelfLayout.BeamT / 2f) };
                    foreach (float c in acrossAt)
                    {
                        if (r.AlongZ) L.Add(Box(st.Beam, Fit.Beam, c, by, (a0 + a1) / 2f, ShelfLayout.BeamT, ShelfLayout.BeamT, a1 - a0));
                        else L.Add(Box(st.Beam, Fit.Beam, (a0 + a1) / 2f, by, c, a1 - a0, ShelfLayout.BeamT, ShelfLayout.BeamT));
                    }
                    if (t.Id == Rail) continue;
                    if (NeedsBoard(r, y))   // a crib's level board (skipped at the floor inside: the floor slab is there)
                        AddBoard(L, r, y, a0, a1, across);
                    continue;
                }
                if (NeedsBoard(r, y)) AddBoard(L, r, y, a0, a1, across);
                if (t.Id == Bin || t.Id == Basket)
                {
                    float fc = Front(r, ShelfLayout.BoardT / 2f);
                    if (r.AlongZ) L.Add(Box(Layout.FallbackRoof, Fit.Panel, fc, y + LipH / 2f, (a0 + a1) / 2f, ShelfLayout.BoardT, LipH, a1 - a0));
                    else L.Add(Box(Layout.FallbackRoof, Fit.Panel, (a0 + a1) / 2f, y + LipH / 2f, fc, a1 - a0, LipH, ShelfLayout.BoardT));
                }
            }
            return L;
        }

        // Cabinets r1: the furniture of each level of a cabinet bay (the two end posts are already in L), at most 3 parts a level:
        // metal rack: a board and two rails along the run, front and back (the bars lie on the board between them);
        // ore bin: a board, a tall front lip (CabLipH) and one end cheek at the bay's start (the next bay's cheek closes the other end);
        // timber crib: two bearers ACROSS the run at the bay's ends (the logs lie along the run on them) and a front stake beam;
        // mead rack: a board and a low front rail (bottles stand in rows behind it);
        // larder: a board and an upright back board (a hutch back);
        // hide rack: two poles along the run under the level above, front and back (hides hang over them);
        // weapon rack (weapon racks r1): an upright back board the level's full height on the wall side and two thin rails along the
        // run just in front of it, at RackRailLo and RackRailHi of the level (the pegs the weapons hang on); no shelf board.
        public const float CabLipH = 0.35f, MeadRailY = 0.12f;
        public const float RackRailT = 0.06f, RackRailLo = 0.30f, RackRailHi = 0.70f;
        public const float CrateSideH = 0.18f;   // real-r1: a produce crate's side height (a low open crate, the heap shows above it)
        public const float DrawerLineT = 0.02f, DrawerOut = 0.12f;   // section units: the dresser's drawer lines and how far the open drawer stands out
        public const float FootRailT = 0.06f, FootRailH = 0.05f;      // section units: the weapon stand's foot rail
        static void CabinetLevels(List<PartBox> L, UnitType t, Rack r, float a0, float a1, float across, Style st)
        {
            float am = (a0 + a1) / 2f, al = a1 - a0, bt = ShelfLayout.BeamT, ft = ShelfLayout.BoardT;
            for (int lv = 0; lv < r.Levels; lv++)
            {
                float y = ShelfLayout.LevelY(r, lv);
                bool board = NeedsBoard(r, y);   // inside at the floor the floor slab is the board
                switch (t.Id)
                {
                    case CabinetFamilies.BarPile:
                        // No beam over the bars: two thin battens along the run (a low pallet) on the board, a quarter of the depth in from
                        // the front and the back; the bars lie on them in courses (BarStack).
                        if (board) AddBoard(L, r, y, a0, a1, across);
                        foreach (float k in new[] { 0.25f, 0.75f })
                        {
                            float c = Front(r, r.Depth * k);
                            if (r.AlongZ) L.Add(Box(BarStack.BattenPart, Fit.Panel, c, y + BarStack.BattenH / 2f, am, BarStack.BattenW, BarStack.BattenH, al - 2 * ShelfLayout.RackPostT));
                            else L.Add(Box(BarStack.BattenPart, Fit.Panel, am, y + BarStack.BattenH / 2f, c, al - 2 * ShelfLayout.RackPostT, BarStack.BattenH, BarStack.BattenW));
                        }
                        break;
                    case CabinetFamilies.MetalRack:
                        if (board) AddBoard(L, r, y, a0, a1, across);
                        AlongBeam(L, r, st.Beam, Front(r, bt / 2f), y + bt / 2f, am, al);
                        AlongBeam(L, r, st.Beam, Back(r, bt / 2f), y + bt / 2f, am, al);
                        break;
                    case CabinetFamilies.OreBin:
                        if (board) AddBoard(L, r, y, a0, a1, across);
                        AlongPanel(L, r, Front(r, ft / 2f), y + CabLipH / 2f, am, al, CabLipH);
                        {
                            float e = a0 + ShelfLayout.RackPostT + ft / 2f;
                            if (r.AlongZ) L.Add(Box(Layout.FallbackRoof, Fit.Panel, across, y + CabLipH / 2f, e, r.Depth - 2 * ft, CabLipH, ft));
                            else L.Add(Box(Layout.FallbackRoof, Fit.Panel, e, y + CabLipH / 2f, across, ft, CabLipH, r.Depth - 2 * ft));
                        }
                        break;
                    case CabinetFamilies.TimberCrib:
                        foreach (float e in new[] { a0 + ShelfLayout.RackPostT + bt / 2f, a1 - ShelfLayout.RackPostT - bt / 2f })
                        {
                            if (r.AlongZ) L.Add(Box(st.Beam, Fit.Beam, across, y + bt / 2f, e, r.Depth, bt, bt));
                            else L.Add(Box(st.Beam, Fit.Beam, e, y + bt / 2f, across, bt, bt, r.Depth));
                        }
                        AlongBeam(L, r, st.Beam, Front(r, bt / 2f), y + r.SlotH * 0.5f, am, al);
                        break;
                    case CabinetFamilies.MeadRack:
                        if (board) AddBoard(L, r, y, a0, a1, across);
                        AlongBeam(L, r, st.Beam, Front(r, bt / 2f), y + MeadRailY, am, al);
                        break;
                    case CabinetFamilies.Larder:
                        if (board) AddBoard(L, r, y, a0, a1, across);
                        AlongPanel(L, r, Back(r, ft / 2f), y + r.SlotH / 2f, am, al, r.SlotH);
                        break;
                    case CabinetFamilies.ArmourRack:
                        // One pole along the run under the level's top, PegIn from the front edge (CabinetArrange.FrontHang): the pegs the
                        // pieces hang from, where the aisle's light reaches them.
                        AlongBeam(L, r, st.Beam, Front(r, CabinetArrange.PegIn), y + r.SlotH - bt / 2f, am, al);
                        break;
                    case CabinetFamilies.HideRack:
                        float py = y + r.SlotH - bt / 2f;
                        AlongBeam(L, r, st.Beam, Front(r, bt / 2f), py, am, al);
                        AlongBeam(L, r, st.Beam, Back(r, bt / 2f), py, am, al);
                        break;
                    case CabinetFamilies.ProduceCrate:
                    case CabinetFamilies.Tray:
                        // real-r1: board, low front side, and one low cheek at the bay's start (the next bay's cheek or the end post closes
                        // the other end, as the ore bin does): 3 parts a level, within the cabinet budget.
                        if (board) AddBoard(L, r, y, a0, a1, across);
                        AlongPanel(L, r, Front(r, ft / 2f), y + CrateSideH / 2f, am, al, CrateSideH);
                        {
                            float e = a0 + ShelfLayout.RackPostT + ft / 2f;
                            if (r.AlongZ) L.Add(Box(Layout.FallbackRoof, Fit.Panel, across, y + CrateSideH / 2f, e, r.Depth - 2 * ft, CrateSideH, ft));
                            else L.Add(Box(Layout.FallbackRoof, Fit.Panel, e, y + CrateSideH / 2f, across, ft, CrateSideH, r.Depth - 2 * ft));
                        }
                        break;
                    case CabinetFamilies.TubShelf:
                    case CabinetFamilies.FoodBoard:
                    case CabinetFamilies.QuiverShelf:
                        // A plain board; each tub, food board or quiver is drawn with its kind's cell (FamilyShelf.Vessel).
                        if (board) AddBoard(L, r, y, a0, a1, across);
                        break;
                    case CabinetFamilies.FoodHooks:
                        // A plain board, and a thin rail the bay's length tight under the board above (on the top level under a lid board
                        // of its own), RailIn from the front: the meat, sausages and fish hang from it.
                        if (board) AddBoard(L, r, y, a0, a1, across);
                        {
                            float rt = FamilyShelf.RailT, ry = y + r.SlotH - rt / 2f, rc = Front(r, FamilyShelf.RailIn);
                            if (r.AlongZ) L.Add(Box(Layout.FallbackRoof, Fit.Panel, rc, ry, am, rt, rt, al));
                            else L.Add(Box(Layout.FallbackRoof, Fit.Panel, am, ry, rc, al, rt, rt));
                            if (lv == r.Levels - 1) AddBoard(L, r, y + r.SlotH + ShelfLayout.BoardT, a0, a1, across);
                        }
                        break;
                    case CabinetFamilies.TrayShelf:
                    case CabinetFamilies.BottleShelf:
                        // The board and the vessel's front and back sides along the run (a shallow tray, or a bottle crate's higher sides),
                        // the vessel the front FrontUse of the depth; the bottle crate's dividers are drawn with each kind's cell.
                        if (board) AddBoard(L, r, y, a0, a1, across);
                        {
                            float rh = t.Id == CabinetFamilies.TrayShelf ? FamilyShelf.TrayRimH : FamilyShelf.BottleRimH, rt = FamilyShelf.RimT;
                            float use = r.Depth * FamilyShelf.FrontUse;
                            AlongPanelT(L, r, Front(r, rt / 2f), y + rh / 2f, am, al - 2 * ShelfLayout.RackPostT, rh, rt);
                            AlongPanelT(L, r, Front(r, use - rt / 2f), y + rh / 2f, am, al - 2 * ShelfLayout.RackPostT, rh, rt);
                        }
                        break;
                    case Dresser:
                        // A chest of drawers under the top board: a front panel from the unit's bottom to the board, two drawer battens
                        // across it (the drawer fronts' lines) and ONE drawer pulled open (a shallow box standing out DrawerOut, its front
                        // board and two cheeks); the top board itself. The bottom is the level's board minus the lift (the run's Base).
                        {
                            float lift = Math.Max(0.2f, r.Lift);   // the dresser's body height below its top (the unit run's lift)
                            float bottom = y - lift, bodyH = lift - ft;
                            AddBoard(L, r, y, a0, a1, across);
                            AlongPanel(L, r, Front(r, ft / 2f), bottom + bodyH / 2f, am, al - 2 * ShelfLayout.RackPostT, bodyH);
                            foreach (float k in new[] { 0.36f, 0.68f })
                                AlongPanelT(L, r, Front(r, ft + DrawerLineT / 2f), bottom + bodyH * k, am, al - 2 * ShelfLayout.RackPostT - 0.1f, DrawerLineT, DrawerLineT);
                            // The open drawer: the lower drawer's front stands out, with its two cheeks, at the bay's seeded end.
                            float dw = (al - 2 * ShelfLayout.RackPostT) * 0.42f, dc = ScrollRack.Jit((uint)(Math.Round(am * 100f) * 7919 + lv), 3) >= 0f ? am + dw * 0.55f : am - dw * 0.55f, dh = bodyH * 0.28f, dy = bottom + bodyH * 0.18f;
                            float fo = Front(r, ft / 2f) + (Front(r, 0f) - Back(r, 0f)) / r.Depth * DrawerOut;
                            if (r.AlongZ) L.Add(Box(Layout.FallbackRoof, Fit.Panel, fo, dy, dc, ft, dh, dw));
                            else L.Add(Box(Layout.FallbackRoof, Fit.Panel, dc, dy, fo, dw, dh, ft));
                            foreach (float e in new[] { dc - dw / 2f + ft / 2f, dc + dw / 2f - ft / 2f })
                            {
                                float cheekC = Front(r, ft / 2f) + (Front(r, 0f) - Back(r, 0f)) / r.Depth * DrawerOut / 2f;
                                if (r.AlongZ) L.Add(Box(Layout.FallbackRoof, Fit.Panel, cheekC, dy, e, DrawerOut, dh * 0.8f, ft));
                                else L.Add(Box(Layout.FallbackRoof, Fit.Panel, e, dy, cheekC, ft, dh * 0.8f, DrawerOut));
                            }
                        }
                        break;
                    case WeaponStand:
                        // A back board the stand's height on the wall side, two thin rails across it (the pegs blades hang from), and a
                        // FOOT RAIL on the stand's floor near the front (the shields' feet stand in it); long weapons stand on the floor.
                        if (board) AddBoard(L, r, y, a0, a1, across);
                        AlongPanel(L, r, Back(r, ft / 2f), y + r.SlotH / 2f, am, al, r.SlotH);
                        foreach (float k in new[] { RackRailLo, RackRailHi })
                        {
                            float c = Back(r, ft + RackRailT / 2f), ry = y + r.SlotH * k;
                            if (r.AlongZ) L.Add(Box(st.Beam, Fit.Beam, c, ry, am, RackRailT, RackRailT, al));
                            else L.Add(Box(st.Beam, Fit.Beam, am, ry, c, al, RackRailT, RackRailT));
                        }
                        {
                            float rc = Front(r, SectionPose.FootIn), ry = y + FootRailH / 2f;
                            if (r.AlongZ) L.Add(Box(st.Beam, Fit.Beam, rc, ry, am, FootRailT, FootRailH, al - 2 * ShelfLayout.RackPostT));
                            else L.Add(Box(st.Beam, Fit.Beam, am, ry, rc, al - 2 * ShelfLayout.RackPostT, FootRailH, FootRailT));
                        }
                        break;
                    case CabinetFamilies.WeaponRack:
                        AlongPanel(L, r, Back(r, ft / 2f), y + r.SlotH / 2f, am, al, r.SlotH);
                        foreach (float k in new[] { RackRailLo, RackRailHi })
                        {
                            float c = Back(r, ft + RackRailT / 2f), ry = y + r.SlotH * k;
                            if (r.AlongZ) L.Add(Box(st.Beam, Fit.Beam, c, ry, am, RackRailT, RackRailT, al));
                            else L.Add(Box(st.Beam, Fit.Beam, am, ry, c, al, RackRailT, RackRailT));
                        }
                        break;
                }
            }
        }

        // The scroll rack's furniture: one back panel the rack's full height, (Holes - 1) dividers across the depth the full height
        // between the pigeonholes, and a board a level where the floor slab is not. 2 posts + 1 + 3 + boards + the lid: at most 13 parts a bay.
        public const float DividerT = 0.02f;
        static void ScrollRackParts(List<PartBox> L, Rack r, float a0, float a1, float across)
        {
            float am = (a0 + a1) / 2f, al = a1 - a0, ft = ShelfLayout.BoardT;
            float top = ShelfLayout.LevelY(r, r.Levels - 1) + r.SlotH, h = top - r.BaseY, cy = r.BaseY + h / 2f;
            AlongPanel(L, r, Back(r, ft / 2f), cy, am, al, h);
            float dd = r.Depth - ft;   // from the back panel to the front edge
            float dc = (Back(r, ft) + Front(r, 0f)) / 2f;
            for (int k = 1; k < ScrollRack.Holes; k++)
            {
                float e = r.AlongZ ? a1 - k * al / ScrollRack.Holes : a0 + k * al / ScrollRack.Holes;
                if (r.AlongZ) L.Add(Box(Layout.FallbackRoof, Fit.Panel, dc, cy, e, dd, h, DividerT));
                else L.Add(Box(Layout.FallbackRoof, Fit.Panel, e, cy, dc, DividerT, h, dd));
            }
            for (int lv = 0; lv < r.Levels; lv++)
                if (NeedsBoard(r, ShelfLayout.LevelY(r, lv))) AddBoard(L, r, ShelfLayout.LevelY(r, lv), a0, a1, across);
            // The lid: a board inside the top slot, its top at the back panel's top, so the top holes' tags hang under wood too
            // (ScrollRack.CeilAbove).
            AddBoard(L, r, top, a0, a1, across);
        }

        static void AlongBeam(List<PartBox> L, Rack r, string name, float c, float y, float am, float al)
        {
            float bt = ShelfLayout.BeamT;
            if (r.AlongZ) L.Add(Box(name, Fit.Beam, c, y, am, bt, bt, al));
            else L.Add(Box(name, Fit.Beam, am, y, c, al, bt, bt));
        }

        static void AlongPanel(List<PartBox> L, Rack r, float c, float y, float am, float al, float h)
        {
            float ft = ShelfLayout.BoardT;
            if (r.AlongZ) L.Add(Box(Layout.FallbackRoof, Fit.Panel, c, y, am, ft, h, al));
            else L.Add(Box(Layout.FallbackRoof, Fit.Panel, am, y, c, al, h, ft));
        }

        static void AlongPanelT(List<PartBox> L, Rack r, float c, float y, float am, float al, float h, float t)
        {
            if (r.AlongZ) L.Add(Box(Layout.FallbackRoof, Fit.Panel, c, y, am, t, h, al));
            else L.Add(Box(Layout.FallbackRoof, Fit.Panel, am, y, c, al, h, t));
        }

        static void AddBoard(List<PartBox> L, Rack r, float y, float a0, float a1, float across)
        {
            float by = y - ShelfLayout.BoardT / 2f;
            if (r.AlongZ) L.Add(Box(Layout.FallbackRoof, Fit.Panel, across, by, (a0 + a1) / 2f, r.Depth, ShelfLayout.BoardT, a1 - a0));
            else L.Add(Box(Layout.FallbackRoof, Fit.Panel, (a0 + a1) / 2f, by, across, a1 - a0, ShelfLayout.BoardT, r.Depth));
        }

        // The run's front (walkway side) and back (wall side) coordinate across the run, inset by `t`.
        static float Front(Rack r, float t) => r.AlongZ ? (r.FaceX > 0 ? r.X1 - t : r.X0 + t) : (r.FaceZ > 0 ? r.Z1 - t : r.Z0 + t);
        static float Back(Rack r, float t) => r.AlongZ ? (r.FaceX > 0 ? r.X0 + t : r.X1 - t) : (r.FaceZ > 0 ? r.Z0 + t : r.Z1 - t);

        static PartBox Box(string n, Fit fit, float cx, float cy, float cz, float sx, float sy, float sz)
            => new PartBox { Name = n, Fit = fit, Cx = cx, Cy = cy, Cz = cz, Sx = sx, Sy = sy, Sz = sz };
    }
}
