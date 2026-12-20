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
    }

    public static class UnitTypes
    {
        public const string Shelf = "shelf", Crib = "crib", Bin = "bin", Basket = "basket", Rail = "rail";

        public static readonly UnitType[] All =
        {
            new UnitType { Id = Shelf,  Title = "Shelf rack",   CellsPerLevel = 2, StacksPerCell = 1, ModelsFull = 1, PreferOutside = false, CellFillH = 0.9f, Upright = true },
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
            new UnitType { Id = CabinetFamilies.WeaponRack, Title = "Weapon rack",    CellsPerLevel = 2, StacksPerCell = 1, ModelsFull = 1, PreferOutside = false, CellFillH = 0.9f, Upright = false, Arrange = CabinetArrange.Rack, Cabinet = true },
        };

        public static UnitType Get(string id)
        {
            foreach (var t in All) if (t.Id == id) return t;
            return All[0];
        }

        public static bool IsCabinet(string id) { foreach (var t in All) if (t.Id == id) return t.Cabinet; return false; }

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

        // The furniture of ONE bay of this type: vanilla parts (Layout.Parts) in footprint space. Shelf: a board per level and a post
        // at each end of the bay. Crib: posts at each end and a beam front and back at each level (an open log crib). Bin and basket:
        // a board per level and an upright front board (a lip, LipH high) so a heap is held. Rail: posts and one beam per level under
        // the level above, hides hang from it. Outside runs: the same, standing on the ground (Rack.BaseY).
        public const float LipH = 0.25f;
        public static List<PartBox> BayParts(UnitType t, Rack r, int bay, Style st)
        {
            var L = new List<PartBox>();
            if (r == null || t == null) return L;
            float a0, a1;   // the bay's extent along the run
            float used = ShelfLayout.ColsPerBay * ShelfLayout.SlotW;
            if (r.AlongZ) { a1 = r.Z1 - bay * used; a0 = a1 - used; } else { a0 = r.X0 + bay * used; a1 = a0 + used; }
            float across = r.AlongZ ? (r.X0 + r.X1) / 2f : (r.Z0 + r.Z1) / 2f;
            float topY = ShelfLayout.LevelY(r, r.Levels - 1);
            float postH = topY + (t.Id == Rail || t.Id == CabinetFamilies.HideRack || t.Id == CabinetFamilies.WeaponRack ? ShelfLayout.SlotH : 0f) - r.BaseY;
            // Posts at the bay's two ends, on the wall side (an island's shared centre line for its two faces).
            float back = r.AlongZ ? (r.FaceX > 0 ? r.X0 + ShelfLayout.RackPostT / 2f : r.X1 - ShelfLayout.RackPostT / 2f)
                                  : (r.FaceZ > 0 ? r.Z0 + ShelfLayout.RackPostT / 2f : r.Z1 - ShelfLayout.RackPostT / 2f);
            foreach (float a in new[] { a0 + ShelfLayout.RackPostT / 2f, a1 - ShelfLayout.RackPostT / 2f })
            {
                if (r.AlongZ) L.Add(Box(st.Post, Fit.Post, back, r.BaseY + postH / 2f, a, ShelfLayout.RackPostT, postH, ShelfLayout.RackPostT));
                else L.Add(Box(st.Post, Fit.Post, a, r.BaseY + postH / 2f, back, ShelfLayout.RackPostT, postH, ShelfLayout.RackPostT));
            }
            if (t.Cabinet) { CabinetLevels(L, t, r, a0, a1, across, st); return L; }
            for (int lv = 0; lv < r.Levels; lv++)
            {
                float y = ShelfLayout.LevelY(r, lv);
                if (t.Id == Crib || t.Id == Rail)
                {
                    // Beams across the bay: crib at the level's board height front and back; rail one beam at the level's top (the
                    // level above's board height), from which the hides hang.
                    float by = t.Id == Rail ? y + ShelfLayout.SlotH - ShelfLayout.BoardT / 2f : y + ShelfLayout.BeamT / 2f;   // a crib's beams sit on the level's board
                    // One beam per level: the rail's on the centre line, the crib's at the front only (the wall or the island's other face
                    // is behind), to keep the parts per bay low (the cost table in design-shown-r2.md section 5).
                    var acrossAt = new[] { t.Id == Rail ? across : Front(r, ShelfLayout.BeamT / 2f) };
                    foreach (float c in acrossAt)
                    {
                        if (r.AlongZ) L.Add(Box(st.Beam, Fit.Beam, c, by, (a0 + a1) / 2f, ShelfLayout.BeamT, ShelfLayout.BeamT, a1 - a0));
                        else L.Add(Box(st.Beam, Fit.Beam, (a0 + a1) / 2f, by, c, a1 - a0, ShelfLayout.BeamT, ShelfLayout.BeamT));
                    }
                    if (t.Id == Rail) continue;
                    if (lv > 0 || r.Outside)   // a crib's level board (skipped at the floor inside: the floor slab is there)
                        AddBoard(L, r, y, a0, a1, across);
                    continue;
                }
                if (lv > 0 || r.Outside) AddBoard(L, r, y, a0, a1, across);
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
        static void CabinetLevels(List<PartBox> L, UnitType t, Rack r, float a0, float a1, float across, Style st)
        {
            float am = (a0 + a1) / 2f, al = a1 - a0, bt = ShelfLayout.BeamT, ft = ShelfLayout.BoardT;
            for (int lv = 0; lv < r.Levels; lv++)
            {
                float y = ShelfLayout.LevelY(r, lv);
                bool board = lv > 0 || r.Outside;   // inside at the floor the floor slab is the board
                switch (t.Id)
                {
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
                        AlongBeam(L, r, st.Beam, Front(r, bt / 2f), y + ShelfLayout.SlotH * 0.5f, am, al);
                        break;
                    case CabinetFamilies.MeadRack:
                        if (board) AddBoard(L, r, y, a0, a1, across);
                        AlongBeam(L, r, st.Beam, Front(r, bt / 2f), y + MeadRailY, am, al);
                        break;
                    case CabinetFamilies.Larder:
                        if (board) AddBoard(L, r, y, a0, a1, across);
                        AlongPanel(L, r, Back(r, ft / 2f), y + ShelfLayout.SlotH / 2f, am, al, ShelfLayout.SlotH);
                        break;
                    case CabinetFamilies.HideRack:
                        float py = y + ShelfLayout.SlotH - bt / 2f;
                        AlongBeam(L, r, st.Beam, Front(r, bt / 2f), py, am, al);
                        AlongBeam(L, r, st.Beam, Back(r, bt / 2f), py, am, al);
                        break;
                    case CabinetFamilies.WeaponRack:
                        AlongPanel(L, r, Back(r, ft / 2f), y + ShelfLayout.SlotH / 2f, am, al, ShelfLayout.SlotH);
                        foreach (float k in new[] { RackRailLo, RackRailHi })
                        {
                            float c = Back(r, ft + RackRailT / 2f), ry = y + ShelfLayout.SlotH * k;
                            if (r.AlongZ) L.Add(Box(st.Beam, Fit.Beam, c, ry, am, RackRailT, RackRailT, al));
                            else L.Add(Box(st.Beam, Fit.Beam, am, ry, c, al, RackRailT, RackRailT));
                        }
                        break;
                }
            }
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
