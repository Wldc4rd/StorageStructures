// Section units, step 3: the SECTION PLAN, what the packer (SectionPacker) produces and the presenter draws. A PLACED UNIT is one
// catalogue spec on a rectangle of whole sections of one run (or a generic board on a run's top strip), with its cells: the same
// cell record the bay plan uses (CellShow), numbered bay-in-unit first (a unit two sections wide has two bays), then level (bottom
// first), then column, so the presenter's per-bay drawing and the pick table work on a unit run exactly as on a building's bay.
// Every furnished section is covered by exactly one unit (generic shelves included); a section no unit covers draws nothing. A unit's
// signature is what it shows; two plans are compared unit by unit at the same place (ChangedUnits), so a unit whose contents and
// place are unchanged is never redrawn. Pure, no Unity; tests/R11Tests.cs.
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageStructures.Logic
{
    public sealed class SectionCell
    {
        public int Cell;                 // bayInUnit * (Levels * CellsPerLevel) + level * CellsPerLevel + column
        public string Key, Prefab, SectionId;
        public int Variant, Models, Stacks;
        public int Room;                 // the stacks the repack gave this cell (0 on a waiting cell): what it holds without being over
        public bool Patched;             // deposits step: shown here on a generic shelf until the next repack (its unit is elsewhere or full)
    }

    public sealed class PlacedUnit
    {
        public string SpecId;            // SectionCatalogue id
        public int Ordinal;              // the unit's number within its spec (0..), kept across repacks
        public int Run, Col, Row;        // bottom-left section (Col counted as the run's bays are; Row 0 = the floor row)
        public int Wide, Tall;
        public bool Strip;               // a generic board on the run's top strip (Row = the run's row count; Tall 0)
        public int Levels; public float Pitch, SlotH, Base, Lift;   // the unit run's geometry
        public bool Promised;            // while a patch is worked out: a waiting kind keeps its place here
        public string GroupId;           // the packer's group (the spec id; a generic unit: "generic")
        public int Signature;
        public readonly List<SectionCell> Cells = new List<SectionCell>();
        public string PlaceKey => $"{Run}:{Col}:{Row}:{(Strip ? "s" : "")}";
        public int CellCount(UnitSpec spec) => (UnitTypes.Get(spec.Draw).Span > 0 ? 1 : Wide) * Levels * UnitTypes.Get(spec.Draw).CellsPerLevel;
        public bool Covers(int run, int col, int row) => run == Run && col >= Col && col < Col + Wide && (Strip ? row == Row : row >= Row && row < Row + Tall);

        // The unit run: a rack over the unit's rectangle with this unit's geometry (SectionCatalogue.UnitRun shape).
        public Rack UnitRun(SectionGrid g)
        {
            var r = g.Runs[Run];
            float w = Wide * SectionGrid.SectionW;
            var u = new Rack { Name = SpecId, FaceX = r.FaceX, FaceZ = r.FaceZ, Outside = r.Outside, Levels = Levels, Pitch = Pitch, SlotHeight = SlotH, Base = Base, Lift = Lift, Cols = Wide * ShelfLayout.ColsPerBay };
            float along0 = r.AlongZ ? r.Z1 - Col * SectionGrid.SectionW : r.X0 + Col * SectionGrid.SectionW;   // the first column's near edge
            if (r.AlongZ) { u.X0 = r.X0; u.X1 = r.X1; u.Z1 = along0; u.Z0 = along0 - w; }
            else { u.Z0 = r.Z0; u.Z1 = r.Z1; u.X0 = along0; u.X1 = along0 + w; }
            return u;
        }
    }

    public sealed class SectionGroup
    {
        public string Id, SpecId;
        public int Kinds, Shown, NotShown, Stacks, Units, Cells, Models, Overflow;   // Overflow: kinds of this group housed on generic shelves (past its units' room)
    }

    public sealed class SectionPlan
    {
        public SectionGrid Grid;
        public int Density, Cap, ModelsPerSlot;
        public int Variant;              // which of the guard's kind lists this plan was packed from (SectionPlanBuild.Guarded)
        public MiddleUse Middle;         // how the middle racks were planned (SectionPacker.PackWallsFirst)
        public int WallFree, NoModel;    // wall and lean-to sections no unit needed; kinds without a model (never drawn, counted)
        public bool Short;               // a unit some family needs found no room
        public bool StoreUnitsGuarded;   // the store units were on but would have left more kinds not shown: this is the plan without them
        public bool Fresh;               // this repack placed every unit anew (no previous plan, or the previous one could not be kept)
        public readonly List<PlacedUnit> Units = new List<PlacedUnit>();
        public readonly List<SectionGroup> Groups = new List<SectionGroup>();
        // The spec each cabinet id with a second choice ("larder+foodboard") took in this plan: a later repack keeps it (SectionPacker).
        public readonly Dictionary<string, string> AltChoice = new Dictionary<string, string>(StringComparer.Ordinal);
        public readonly Dictionary<string, int> SectionNotShown = new Dictionary<string, int>(StringComparer.Ordinal);   // per display section
        public int ModelCount => Units.Sum(u => u.Cells.Sum(c => c.Models));
        public int CellCount => Units.Sum(u => u.Cells.Count);
        public int UnitsUsed => Units.Count(u => u.Cells.Count > 0);
        public int NotShownKinds => SectionNotShown.Values.Sum();   // kinds with no place at all, counted alike by a sort (SectionPacker.FillCells) and by a patch (RestructureRule.Patch)
        public int Patched => Units.Sum(u => u.Cells.Count(c => c.Patched));
        public bool Tight;               // the cap on drawn copies was reached: some places show fewer copies than their stacks would (a patch keeps those numbers)
        public bool Crowded;             // of a patched plan: a kind that is shown has more stacks than its places hold, and no free place for the rest
        public bool Waiting => Patched > 0 || Crowded || NotShownKinds > NoModel;   // of a patched plan: a kind waits on a plain shelf, or for any place at all
        public IEnumerable<PlacedUnit> OfSpec(string spec) => Units.Where(u => u.SpecId == spec && !u.Strip);
        public bool OutsideUsed(int side) => Units.Any(u => u.Cells.Count > 0 && Grid.Runs[u.Run].Outside && (Grid.Runs[u.Run].FaceX < 0 ? -1 : 1) == side);

        // Sections in use on the middle racks / on all racks; a board on a top strip counts none.
        public int SectionsUsed(bool middle) => Units.Where(u => u.Cells.Count > 0 && !u.Strip && (!middle || SectionPacker.InMiddle(Grid, u.Run))).Sum(u => u.Wide * u.Tall);

        // The unit covering a section, or null.
        public PlacedUnit CoverOf(int run, int col, int row) => Units.FirstOrDefault(u => u.Covers(run, col, row));

        public static int Signature(PlacedUnit u)
        {
            unchecked
            {
                int h = 19;
                h = h * 31 + StableHash(u.SpecId); h = h * 31 + u.Run; h = h * 31 + u.Col; h = h * 31 + u.Row; h = h * 31 + u.Wide; h = h * 31 + u.Tall; h = h * 31 + (u.Strip ? 1 : 0);
                foreach (var c in u.Cells) { h = h * 31 + c.Cell; h = h * 31 + StableHash(c.Key); h = h * 31 + c.Variant; h = h * 31 + c.Models; h = h * 31 + StableHash(c.SectionId); }
                return h;
            }
        }

        // The units to redraw between two plans: every unit of `to` whose place has no unit in `from` or a unit with another
        // signature (added or changed), and every place of `from` with no unit in `to` (removed: its root is emptied). Returned as
        // place keys of `to` (draw) and of `from` only (clear).
        public static (List<string> draw, List<string> clear) ChangedUnits(SectionPlan from, SectionPlan to)
        {
            var draw = new List<string>(); var clear = new List<string>();
            var was = new Dictionary<string, int>(StringComparer.Ordinal);
            if (from != null) foreach (var u in from.Units) was[u.PlaceKey] = u.Signature;
            var now = new HashSet<string>(StringComparer.Ordinal);
            if (to != null) foreach (var u in to.Units) { now.Add(u.PlaceKey); if (!was.TryGetValue(u.PlaceKey, out int sg) || sg != u.Signature) draw.Add(u.PlaceKey); }
            foreach (var k in was.Keys) if (!now.Contains(k)) clear.Add(k);
            return (draw, clear);
        }

        // The same units told apart, for the log lines: `moved` stood somewhere and stand elsewhere now, each counted ONCE; `added` are new, `gone` are no longer needed. UnitsMoved
        // below counts places, the old and the new one of a moved unit both: 2 x moved + added + gone.
        public static (int moved, int added, int gone) Moves(SectionPlan from, SectionPlan to)
        {
            var was = new Dictionary<string, string>(StringComparer.Ordinal); int moved = 0, added = 0, kept = 0;
            if (from != null) foreach (var u in from.Units) if (u.SpecId != SectionCatalogue.Generic) was[u.SpecId + "#" + u.Ordinal] = u.PlaceKey;
            if (to != null) foreach (var u in to.Units) if (u.SpecId != SectionCatalogue.Generic) { if (!was.TryGetValue(u.SpecId + "#" + u.Ordinal, out var at)) added++; else { kept++; if (at != u.PlaceKey) moved++; } }
            return (moved, added, was.Count - kept);
        }

        // How many places changed between two plans: of units added, removed, or moved (then two: the old place and the new one).
        public static int UnitsMoved(SectionPlan from, SectionPlan to)
        {
            var a = new HashSet<string>(StringComparer.Ordinal); var b = new HashSet<string>(StringComparer.Ordinal);
            if (from != null) foreach (var u in from.Units) if (u.SpecId != SectionCatalogue.Generic) a.Add(u.SpecId + "#" + u.Ordinal + "@" + u.PlaceKey);
            if (to != null) foreach (var u in to.Units) if (u.SpecId != SectionCatalogue.Generic) b.Add(u.SpecId + "#" + u.Ordinal + "@" + u.PlaceKey);
            return a.Count(k => !b.Contains(k)) + b.Count(k => !a.Contains(k));
        }

        public static int StableHash(string s)
        {
            unchecked { int h = 5381; if (s != null) foreach (char c in s) h = h * 33 ^ c; return h; }
        }
    }
}
