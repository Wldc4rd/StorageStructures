// Round 12: A UNIT FOR EVERY STOREHOUSE STORE. Section units (SectionCatalogue) that stand for the other mod's stores our catalogue
// had no analog for, built from vanilla parts only (Layout.Parts), each its own silhouette: an iron lantern cabinet of cubbies with
// their doors swung open (ember), an apothecary's shelves of jars, crocks, baskets and hooks, a cloth rack of bolts, an ossuary bin of
// heaped bones on a stone footing, a coal and stone bunker of heaps behind a high back, a smith's chest of drawers pulled out, a
// cooper's deck of barrels, kegs and tubs, a brewer's cabinet of compartments, a pantry dresser (drawer base, shelves of crocks),
// fletcher's barrels of standing arrows, a stepped bolt crate, a bomb crate of trays, a trophy board, a treasure coffer with its lid
// up, a jeweller's casket of lined trays, an armour cabinet of helmet cubbies, a metal pallet on the floor and a tool wall.
// Drawn only in section mode (UnitTypes.SectionOnly): the bay planner never sees these types, so the switch off is round 10's plan.
// ROUTING (Route, section mode only, after the existing cabinet lookup): the other mod's store title when its lists are installed,
// then our section, then a name pattern within the section, then a name pattern for kinds of the catch-all sections; the combined
// containers that already read as their store (scrolls, bars on the bar pile, weapons and shields, garments) keep their units.
// Pure, no Unity; tests/R12Tests.cs.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public static class StoreUnits
    {
        public const string Ember = "ember", Apothecary = "apothecary", ClothRack = "clothrack", Ossuary = "ossuary", Bunker = "bunker",
            Smith = "smithdrawers", Cooper = "cooper", Brewer = "brewer", Pantry = "pantry", Fletcher = "fletcher", BoltCrate = "boltcrate",
            BombCrate = "bombcrate", TrophyBoard = "trophyboard", Hoard = "hoard", Casket = "casket", ArmourCab = "armourcab", Pallet = "pallet",
            ToolWall = "toolwall", IdolCab = "idolcab";

        // The arrangement ids (UnitType.Arrange) of the new units, drawn by the presenter through Vessel and Copies.
        public const string AHeap = "sheap", AVessel = "svessel", AStand = "sstand", ALie = "slie", ARows = "srows", AHung = "shung", AMount = "smount", ADrawer = "sdrawer", ACubby = "scubby", APile = "spile", ASteps = "ssteps";
        public static bool IsArrange(string a) => a == AHeap || a == AVessel || a == AStand || a == ALie || a == ARows || a == AHung || a == AMount || a == ADrawer || a == ACubby || a == APile || a == ASteps;

        // The unit types (UnitTypes.SectionOnly). CellsPerLevel counts cells a METRE (a unit run's bay); StacksPerCell at density 1.
        static UnitType T(string id, string title, int cells, int stacks, int full, string arrange, int min, float fillH = 0.9f, bool hang = false)
            => new UnitType { Id = id, Title = title, CellsPerLevel = cells, StacksPerCell = stacks, ModelsFull = full, CellFillH = fillH, Upright = !hang, Arrange = arrange, Cabinet = true, Fill = true, MinModels = min, Hang = hang };
        static UnitType Gems(UnitType t) { t.ByUnits = RealSize.GemCap; t.UnitsFull = RealSize.GemFull; t.GemsOnly = true; return t; }   // a gem kind to a tray, as many as there are
        public static readonly UnitType[] Types =
        {
            Cubby(T(Ember, "Ember cabinet", 3, 3, 3, ACubby, 1)),
            T(Apothecary, "Apothecary shelves", 3, 3, 4, AVessel, 2),
            T(ClothRack, "Cloth rack", 2, 3, 4, ALie, 2),
            T(Ossuary, "Ossuary bin", 3, 8, 8, AHeap, 3),
            T(Bunker, "Coal and stone bunker", 2, 8, 8, AHeap, 3),
            T(Smith, "Smith's drawers", 2, 3, 4, ADrawer, 2),
            T(Cooper, "Cooper's row", 3, 6, 3, AVessel, 1),
            T(Brewer, "Brewer's cabinet", 3, 3, 5, ARows, 2),
            T(Pantry, "Pantry dresser", 3, 3, 4, AVessel, 2),
            T(Fletcher, "Fletcher's barrels", 3, 6, 6, AStand, 3, 0.9f, true),
            T(BoltCrate, "Bolt crate", 3, 3, 6, ALie, 3),
            T(BombCrate, "Bomb crate", 3, 3, 5, AHeap, 2),
            T(TrophyBoard, "Trophy board", 2, 1, 1, AMount, 1),
            T(Hoard, "Treasure coffer", 2, 6, 8, AHeap, 3),
            Gems(T(Casket, "Jeweller's casket", 4, 12, 4, ALie, 1)),
            T(ArmourCab, "Armour cabinet", 2, 2, 2, ARows, 1),
            T(Pallet, "Metal pallet", 2, 8, 8, APile, 2),
            T(ToolWall, "Tool wall", 2, 1, 2, AHung, 1, 0.9f, true),
            Idols(T(IdolCab, "Idol cabinet", 2, 12, 8, ASteps, 1, 1f)),
        };
        static UnitType Cubby(UnitType t) { t.ByUnits = EmberCap; t.UnitsFull = EmberFull; return t; }   // the more there are, the more lie in the cubby
        static UnitType Idols(UnitType t) { t.ByUnits = IdolRows * IdolAcross; t.UnitsFull = 120; return t; }
        public static bool IsType(string id) { foreach (var t in Types) if (t.Id == id) return true; return false; }

        // The section specs (SectionCatalogue.All): footprint, floor row, levels, lift, pitch and slot height.
        static UnitSpec S(string id, string title, int wide, int tall, bool floor, int levels, float pitch, float slot, float lift = 0f)
            => new UnitSpec { Id = id, Title = title, Draw = id, Wide = wide, Tall = tall, FloorOnly = floor, Levels = levels, Pitch = pitch, SlotH = slot, Lift = lift };
        public const float BT = ShelfLayout.BoardT;
        public static readonly UnitSpec[] Specs =
        {
            S(Ember, "Ember cabinet", 1, 2, false, 4, 0.45f, 0.40f, 0.12f),
            S(Apothecary, "Apothecary shelves", 1, 2, false, 4, 0.48f, 0.42f),
            S(ClothRack, "Cloth rack", 1, 2, false, 3, 0.62f, 0.55f),
            S(Ossuary, "Ossuary bin", 2, 1, true, 1, 1f, 0.70f, 0.22f),
            S(Bunker, "Coal and stone bunker", 2, 1, true, 1, 1f, 1f - BT),
            S(Smith, "Smith's drawers", 1, 1, false, 3, 0.31f, 0.26f, 0.05f),
            S(Cooper, "Cooper's row", 2, 1, true, 1, 1f, 0.86f, 0.10f),
            S(Brewer, "Brewer's cabinet", 1, 2, false, 5, 0.39f, 0.35f),
            S(Pantry, "Pantry dresser", 1, 2, false, 3, 0.48f, 0.42f, 0.52f),
            S(Fletcher, "Fletcher's barrels", 2, 1, true, 1, 1f, 0.86f, 0.10f),
            S(BoltCrate, "Bolt crate", 1, 1, false, 2, 0.48f, 0.42f),
            S(BombCrate, "Bomb crate", 1, 1, false, 2, 0.48f, 0.40f),
            S(TrophyBoard, "Trophy board", 2, 2, false, 3, 0.64f, 0.58f),
            S(Hoard, "Treasure coffer", 1, 1, true, 1, 1f, 0.60f, 0.08f),
            S(Casket, "Jeweller's casket", 1, 1, false, 2, 0.30f, 0.22f, 0.30f),
            S(ArmourCab, "Armour cabinet", 1, 2, false, 3, 0.64f, 0.58f),
            S(Pallet, "Metal pallet", 2, 1, true, 1, 1f, 0.70f, 0.12f),
            S(ToolWall, "Tool wall", 1, 1, false, 1, 1f, 1f - 2f * BT),
            S(IdolCab, "Idol cabinet", 1, 2, false, 4, 0.48f, 0.42f),
        };

        // ---- Furniture: the parts of ONE metre (bay) of a unit run, vanilla parts only, every part inside the unit's own rectangle and
        // the run's depth (tests/R11Tests.cs walks every spec over every section). Doors, drawers, vessels and plaques are drawn with
        // each kind's cell (Vessel). The iron of the ember cabinet is woodiron; the ossuary stands on a stone footing.
        public const string Iron = "woodiron_pole", IronBeam = "woodiron_beam", Stone = "stone_wall_2x1", Log = "wood_pole_log", Plank = Layout.FallbackRoof;
        public const float CheekT = 0.03f, DividerT = 0.02f, LipH = 0.30f, RimH = 0.08f, PostT = ShelfLayout.RackPostT;

        static float FrontOf(Rack r, float t) => r.AlongZ ? (r.FaceX > 0 ? r.X1 - t : r.X0 + t) : (r.FaceZ > 0 ? r.Z1 - t : r.Z0 + t);
        static float BackOf(Rack r, float t) => r.AlongZ ? (r.FaceX > 0 ? r.X0 + t : r.X1 - t) : (r.FaceZ > 0 ? r.Z0 + t : r.Z1 - t);
        static float Mid(Rack r) => (FrontOf(r, 0f) + BackOf(r, 0f)) / 2f;
        // A box by (along, across, up) centre and size on run r.
        static PartBox P(Rack r, string name, Fit fit, float a, float c, float y, float sa, float sc, float sy)
            => r.AlongZ ? new PartBox { Name = name, Fit = fit, Cx = c, Cy = y, Cz = a, Sx = sc, Sy = sy, Sz = sa }
                        : new PartBox { Name = name, Fit = fit, Cx = a, Cy = y, Cz = c, Sx = sa, Sy = sy, Sz = sc };

        // The unit's top: the top level's slot top (where its lid board's top is).
        public static float TopY(Rack r) => ShelfLayout.LevelY(r, r.Levels - 1) + r.SlotH;
        static bool Raised(Rack r, float y) => r.Outside || y > Layout.FloorT + 0.03f;

        public static List<PartBox> BayParts(UnitType t, Rack r, int bay, Style st)
        {
            var L = new List<PartBox>();
            if (r == null || t == null) return L;
            float used = ShelfLayout.ColsPerBay * ShelfLayout.SlotW, a0, a1;
            if (r.AlongZ) { a1 = r.Z1 - bay * used; a0 = a1 - used; } else { a0 = r.X0 + bay * used; a1 = a0 + used; }
            float am = (a0 + a1) / 2f, al = a1 - a0, dep = r.Depth, mid = Mid(r), bt = ShelfLayout.BoardT, beam = ShelfLayout.BeamT;
            int bays = Math.Max(1, r.Cols / ShelfLayout.ColsPerBay);
            bool first = bay == 0, last = bay == bays - 1;
            // Along-run ends: the start end lies at a0 on x runs and at a1 on z runs (columns count from Z1 down); either way a cheek
            // goes at both ends of the WHOLE unit (first and last bay), none between its metres.
            float y0 = ShelfLayout.LevelY(r, 0), bottom = y0 - r.Lift, top = TopY(r), h = top - bottom;
            void Posts(string name, float yTop)
            {
                foreach (float a in new[] { a0 + PostT / 2f, a1 - PostT / 2f })
                    L.Add(P(r, name, Fit.Post, a, BackOf(r, PostT / 2f), bottom + (yTop - bottom) / 2f, PostT, PostT, yTop - bottom));
            }
            void Cheeks(float yb, float hh, float depth)
            {
                float c = FrontOf(r, depth / 2f);
                if (first) L.Add(P(r, Plank, Fit.Panel, (r.AlongZ ? a1 - CheekT / 2f : a0 + CheekT / 2f), c, yb + hh / 2f, CheekT, depth, hh));
                if (last) L.Add(P(r, Plank, Fit.Panel, (r.AlongZ ? a0 + CheekT / 2f : a1 - CheekT / 2f), c, yb + hh / 2f, CheekT, depth, hh));
            }
            void Back(float yb, float hh) => L.Add(P(r, Plank, Fit.Panel, am, BackOf(r, bt / 2f), yb + hh / 2f, al, bt, hh));
            void Front(float yb, float hh, float sa) => L.Add(P(r, Plank, Fit.Panel, am, FrontOf(r, bt / 2f), yb + hh / 2f, sa, bt, hh));
            void Board(float y, float depth) { if (Raised(r, y)) L.Add(P(r, Plank, Fit.Panel, am, FrontOf(r, depth / 2f), y - bt / 2f, al, depth, bt)); }
            void Boards() { for (int lv = 0; lv < r.Levels; lv++) Board(ShelfLayout.LevelY(r, lv), dep); }
            void Lid() => L.Add(P(r, Plank, Fit.Panel, am, mid, top - bt / 2f, al, dep, bt));
            void AlongBeam(string name, float c, float y, float size) => L.Add(P(r, name, Fit.Beam, am, c, y, al, size, size));
            void Dividers(int cells, float yb, float hh, float depth)
            {
                for (int k = 1; k < cells; k++)
                {
                    float a = r.AlongZ ? a1 - k * al / cells : a0 + k * al / cells;
                    L.Add(P(r, Plank, Fit.Panel, a, FrontOf(r, depth / 2f), yb + hh / 2f, DividerT, depth, hh));
                }
            }
            switch (t.Id)
            {
                case Ember:
                    // An iron lantern cabinet: iron posts, iron bands top and bottom at the front, a back, a board a level, two dividers
                    // the cabinet's height (three cubbies a level), a lid. The cubbies' doors are drawn with each kind (Vessel).
                    Posts(Iron, top);
                    Back(bottom, h);
                    for (int lv = 0; lv < r.Levels; lv++) Board(ShelfLayout.LevelY(r, lv), dep);
                    Dividers(t.CellsPerLevel, y0, top - y0, dep - bt);
                    Lid();
                    AlongBeam(IronBeam, FrontOf(r, beam / 2f), top - beam / 2f, beam);
                    AlongBeam(IronBeam, FrontOf(r, beam / 2f), bottom + Math.Min(r.Lift, beam) / 2f, Math.Min(r.Lift, beam));
                    break;
                case Apothecary:
                    // Open shelves with a back, cheeks at the unit's ends, a lid and a cornice beam: jars, crocks, baskets and hooks.
                    Posts(st.Post, top); Back(bottom, h); Cheeks(bottom, h, dep - bt); Boards(); Lid();
                    AlongBeam(st.Beam, FrontOf(r, beam / 2f), top - beam / 2f, beam);
                    break;
                case ClothRack:
                    // A narrow open frame, no back: cheeks both ends, two poles a level along the run (the bolts lie on them), a top bar.
                    Posts(st.Post, top); Cheeks(bottom, h, dep);
                    for (int lv = 0; lv < r.Levels; lv++)
                    {
                        float y = ShelfLayout.LevelY(r, lv);
                        foreach (float k in new[] { 0.3f, 0.7f }) L.Add(P(r, Log, Fit.Beam, am, FrontOf(r, dep * k), y + 0.03f, al - 2 * CheekT, 0.05f, 0.05f));
                    }
                    AlongBeam(st.Beam, mid, top - beam / 2f, beam);
                    break;
                case Ossuary:
                    // A bin on a STONE footing (the lift), a floor board, a back 0.6 high, two slats across the front and end cheeks.
                    L.Add(P(r, Stone, Fit.Panel, am, mid, bottom + r.Lift / 2f, al, dep, r.Lift));
                    L.Add(P(r, Plank, Fit.Panel, am, mid, y0 - bt / 2f, al, dep, bt));
                    Back(y0, 0.6f);
                    foreach (float k in new[] { 0.12f, 0.36f }) AlongBeam(st.Beam, FrontOf(r, 0.04f), y0 + k, 0.08f);
                    Cheeks(y0, 0.55f, dep - bt);
                    break;
                case Bunker:
                    // Loose heaps in bays: a high back the unit's height, a low front lip, posts and a top beam; the bay walls go with the
                    // kinds (Vessel).
                    Posts(st.Post, top); Back(bottom, h); Board(y0, dep);
                    Front(y0, LipH, al - 2 * PostT);
                    AlongBeam(st.Beam, BackOf(r, bt + beam / 2f), top - beam / 2f, beam);
                    break;
                case Smith:
                    // A chest of drawers: back, cheeks, lid, a board under each row of drawers; the drawers are drawn pulled out (Vessel).
                    Back(bottom, h); Cheeks(bottom, h, dep - bt); Boards(); Lid();
                    break;
                case Cooper:
                case Fletcher:
                    // A plank deck on two bearers (the lift), a rail along the back (cooper) or the front (fletcher) on two short posts.
                    L.Add(P(r, Plank, Fit.Panel, am, mid, y0 - bt / 2f, al, dep, bt));
                    foreach (float a in new[] { a0 + beam / 2f, a1 - beam / 2f }) L.Add(P(r, st.Beam, Fit.Beam, a, mid, bottom + (r.Lift - bt) / 2f, beam, dep, r.Lift - bt));
                    {
                        float railY = y0 + (t.Id == Cooper ? 0.62f : 0.42f), rc = t.Id == Cooper ? BackOf(r, beam / 2f) : FrontOf(r, beam / 2f);
                        foreach (float a in new[] { a0 + PostT / 2f, a1 - PostT / 2f }) L.Add(P(r, st.Post, Fit.Post, a, rc, (bottom + railY + beam / 2f) / 2f, PostT, PostT, railY + beam / 2f - bottom));
                        AlongBeam(st.Beam, rc, railY, beam);
                    }
                    break;
                case Brewer:
                    // A cabinet of compartments: back, cheeks, a board a level, two dividers the full height, a lid.
                    Back(bottom, h); Cheeks(bottom, h, dep - bt); Boards(); Dividers(t.CellsPerLevel, y0, top - y0, dep - bt); Lid();
                    break;
                case Pantry:
                    // A dresser: a closed base with two drawer lines (the lift), three open shelves of crocks above, back, cheeks, lid.
                    Front(bottom, r.Lift - bt, al - 2 * CheekT);
                    foreach (float k in new[] { 0.35f, 0.7f }) L.Add(P(r, Plank, Fit.Panel, am, FrontOf(r, bt + 0.01f), bottom + r.Lift * k, al - 0.14f, 0.02f, 0.02f));
                    Back(bottom, h); Cheeks(bottom, h, dep - bt); Boards(); Lid();
                    break;
                case BoltCrate:
                case BombCrate:
                case Casket:
                    // Crates of cells: a board and a rim front and back a level, cheeks both ends; the casket stands on its posts with
                    // its lid open behind its top (the dividers go with the kinds).
                    for (int lv = 0; lv < r.Levels; lv++)
                    {
                        float y = ShelfLayout.LevelY(r, lv), rim = t.Id == BoltCrate ? 0.16f : RimH;
                        Board(y, dep);
                        L.Add(P(r, Plank, Fit.Panel, am, FrontOf(r, 0.01f), y + rim / 2f, al - 2 * CheekT, 0.02f, rim));
                        L.Add(P(r, Plank, Fit.Panel, am, BackOf(r, 0.01f), y + rim / 2f, al - 2 * CheekT, 0.02f, rim));
                    }
                    Cheeks(y0 - bt, top - y0 + bt, dep);
                    if (t.Id == Casket)
                    {
                        Posts(st.Post, y0 - bt);
                        float lidH = Math.Min(0.16f, bottom + 1f - top - 0.005f);
                        // The back and the open lid are ONE board from the lowest tray's floor up: a lid alone above the trays had nothing under it and read as a loose plank.
                        float backTop = lidH > 0.04f ? top + lidH : top;
                        L.Add(P(r, Plank, Fit.Panel, am, BackOf(r, bt / 2f), (y0 - bt + backTop) / 2f, al, bt, backTop - (y0 - bt)));
                    }
                    break;
                case TrophyBoard:
                    // A free-standing wall of boards: a back the unit's height, a cap and a foot beam, posts; each trophy on a plaque.
                    Posts(st.Post, top); Back(bottom, h);
                    AlongBeam(st.Beam, BackOf(r, bt + beam / 2f), top - beam / 2f, beam);
                    AlongBeam(st.Beam, BackOf(r, bt + beam / 2f), bottom + beam / 2f, beam);
                    break;
                case Hoard:
                    // A coffer on the floor: bottom, four low sides inset from the run's ends and front, an iron band, its lid standing up
                    // open behind it.
                    {
                        float cw = al * 0.84f, cd = dep * 0.8f, sh = 0.42f, cc = FrontOf(r, dep * 0.1f + cd / 2f);
                        L.Add(P(r, Plank, Fit.Panel, am, cc, y0 - bt / 2f, cw, cd, bt));
                        L.Add(P(r, Plank, Fit.Panel, am, cc + (FrontOf(r, 0f) - BackOf(r, 0f)) / dep * (cd / 2f - bt / 2f), y0 + sh / 2f, cw, bt, sh));
                        L.Add(P(r, Plank, Fit.Panel, am, cc - (FrontOf(r, 0f) - BackOf(r, 0f)) / dep * (cd / 2f - bt / 2f), y0 + sh / 2f, cw, bt, sh));
                        foreach (float s in new[] { -1f, 1f }) L.Add(P(r, Plank, Fit.Panel, am + s * (cw / 2f - bt / 2f), cc, y0 + sh / 2f, bt, cd, sh));
                        L.Add(P(r, IronBeam, Fit.Beam, am, cc + (FrontOf(r, 0f) - BackOf(r, 0f)) / dep * (cd / 2f + 0.01f), y0 + sh * 0.55f, cw * 0.95f, 0.02f, 0.06f));
                        float lidH = Math.Min(cd * 0.9f, bottom + 1f - (y0 + sh) - 0.01f);
                        L.Add(P(r, Plank, Fit.Panel, am, BackOf(r, dep * 0.1f), y0 + sh + lidH / 2f, cw, bt, lidH));
                    }
                    break;
                case ArmourCab:
                    // A tall cabinet of helmet cubbies: back, cheeks, a board a level, one divider (two cubbies a metre), a lid, a cornice.
                    Back(bottom, h); Cheeks(bottom, h, dep - bt); Boards(); Dividers(t.CellsPerLevel, y0, top - y0, dep - bt); Lid();
                    AlongBeam(st.Beam, FrontOf(r, beam / 2f), top - beam / 2f, beam);
                    break;
                case Pallet:
                    // A low pallet on the floor: a deck on three bearers across the run; no posts, nothing above the bars.
                    L.Add(P(r, Plank, Fit.Panel, am, mid, y0 - bt / 2f, al, dep, bt));
                    foreach (float a in new[] { a0 + beam / 2f, am, a1 - beam / 2f }) L.Add(P(r, st.Beam, Fit.Beam, a, mid, bottom + (r.Lift - bt) / 2f, beam, dep * 0.9f, r.Lift - bt));
                    break;
                case ToolWall:
                    // A back board with two peg rails and posts: tools hang from the upper rail.
                    Posts(st.Post, top); Back(bottom, h);
                    foreach (float k in new[] { 0.35f, 0.85f }) AlongBeam(st.Beam, BackOf(r, bt + beam / 2f), bottom + h * k, beam);
                    break;
                case IdolCab:
                    // A cabinet of stepped shelves: back, cheeks, lid, cornice, a divider (two kinds a level, eight to a cabinet); on every board three steps rising to
                    // the back, so each row of figures is seen over the one before it.
                    Back(bottom, h); Cheeks(bottom, h, dep - bt); Boards(); Dividers(t.CellsPerLevel, y0, top - y0, dep - bt); Lid();
                    AlongBeam(st.Beam, FrontOf(r, beam / 2f), top - beam / 2f, beam);
                    for (int lv = 0; lv < r.Levels; lv++) for (int k = 1; k < IdolRows; k++)
                        L.Add(P(r, Plank, Fit.Panel, am, FrontOf(r, IdolFront + (k + 0.5f) * IdolRow(dep)), ShelfLayout.LevelY(r, lv) + k * IdolStep / 2f, al - 2f * CheekT, IdolRow(dep), k * IdolStep));
                    break;
            }
            return L;
        }

        // The idol cabinet's steps: IdolRows rows of IdolAcross figures a kind, each row IdolStep higher than the one before it. A figure is at most IdolH high.
        // An ember cubby: EmberCap things at most, that many for EmberFull units; they lie in a heap EmberDeep deep, EmberEdge behind the cubby's front edge.
        public const int EmberCap = 8, EmberFull = 300;   // eight: the most of 12 cm that always lie down in the heap below
        public const float EmberDeep = 0.30f, EmberFew = 0.18f, EmberEdge = 0.02f;   // up to three lie in a strip EmberFew deep
        public const int IdolRows = 4, IdolAcross = 3;
        public const float IdolStep = 0.045f, IdolH = 0.27f, IdolFront = 0.02f;
        public static float IdolRow(float dep) => (dep - IdolFront - BT) / IdolRows;

        // ---- Per kind: the VESSEL parts drawn with a kind's cell and the COPIES in it, relative to the cell's centre (the cell box
        // sx x sy x sz from ShelfLayout.CellPlace, floor at -sy/2), in the cell's frame: along the run, across it (f = the room side),
        // up. Every size, offset and turn is seeded (ScrollRack.Seed / Jit): no two kinds' vessels or heaps are alike and a redraw does
        // not move anything. Every copy and part stays inside the cell, except an ember door or a smith's drawer, which stands out of
        // the cell's front by at most OutMax (a door left open, a drawer pulled).
        public const float OutMax = 0.12f, PlaqueT = 0.03f;   // PlaqueT: a trophy's plaque, on the FRONT of the back board
        static (bool ax, float f, float len, float dep) Frame(float sx, float sz, float faceYaw)
        {
            bool ax = CabinetArrange.RunAlongX(faceYaw);
            double r = faceYaw * Math.PI / 180.0;
            float f = ax ? (float)Math.Round(Math.Cos(r)) : (float)Math.Round(Math.Sin(r));
            if (f == 0f) f = 1f;
            return (ax, f, ax ? sx : sz, ax ? sz : sx);
        }
        static PartBox VP(bool ax, string name, Fit fit, float a, float c, float u, float sa, float sc, float su)
            => ax ? new PartBox { Name = name, Fit = fit, Cx = a, Cy = u, Cz = c, Sx = sa, Sy = su, Sz = sc }
                  : new PartBox { Name = name, Fit = fit, Cx = c, Cy = u, Cz = a, Sx = sc, Sy = su, Sz = sa };
        static CopyBox VC(bool ax, float a, float c, float u, float sa, float sc, float su, float yaw, float tilt = 0f)
            => ax ? new CopyBox { Cx = a, Cy = u, Cz = c, Sx = sa, Sy = su, Sz = sc, Yaw = yaw, Tilt = tilt }
                  : new CopyBox { Cx = c, Cy = u, Cz = a, Sx = sc, Sy = su, Sz = sa, Yaw = yaw, Tilt = tilt };
        static float J(uint seed, int ch) => ScrollRack.Jit(seed, ch);
        static float U(uint seed, int ch) => 0.5f + 0.5f * ScrollRack.Jit(seed, ch);   // 0..1
        static float Cl(float v, float room, float s) { float m = Math.Max(0f, (room - s) / 2f); return Math.Max(-m, Math.Min(m, v)); }

        // The vessel a kind of the apothecary, cooper's row or pantry stands in, by what it is (name patterns, so modded kinds fall in).
        public enum VesselKind { None, Hook, Jar, Crock, Basket, Barrel, Keg, Tub }
        public static readonly string[] HookPatterns = { "*Feather*", "*Hair*", "*Sinew*", "*Bundle*", "*Pelt*", "*Claw*", "*Fang*", "*Tooth*", "*Paw*" };
        public static readonly string[] JarPatterns = { "*Eye*", "*Gland*", "*Heart*", "*Bladder*", "*Sack*", "*Bile*", "*Blood*", "*Ooze*", "*Jelly*", "*Honey*", "*Vial*", "*Essence*", "*Eitr*" };
        public static readonly string[] BarrelPatterns = { "*Tar*", "*Resin*", "*Sap*", "*Guck*", "*Pulp*", "*plasm*", "*Ectoplasm*" };
        static bool Any(string[] pats, string name) { if (string.IsNullOrEmpty(name)) return false; foreach (var p in pats) if (Display.Wild.Match(p, name)) return true; return false; }
        public static VesselKind VesselFor(string typeId, string prefab)
        {
            switch (typeId)
            {
                case Apothecary: return Any(HookPatterns, prefab) ? VesselKind.Hook : Any(JarPatterns, prefab) ? VesselKind.Jar : (ScrollRack.Seed(prefab, 0, 0) & 1) == 0 ? VesselKind.Crock : VesselKind.Basket;
                case Cooper: return Any(BarrelPatterns, prefab) ? VesselKind.Barrel : Any(JarPatterns, prefab) ? VesselKind.Keg : VesselKind.Tub;
                case Pantry: return (ScrollRack.Seed(prefab, 1, 0) % 3) == 0 ? VesselKind.Basket : VesselKind.Crock;
                case Fletcher: return VesselKind.Barrel;
                default: return VesselKind.None;
            }
        }
        public const float StandRoom = 0.11f;   // over a barrel or a keg, for what stands on it
        // A round vessel's (diameter, height) as fractions of the room it may use, seeded within its kind's range.
        static (float d, float h) Round(VesselKind v, float len, float dep, float sy, uint seed)
        {
            float room = Math.Min(len * 0.9f, dep * 0.8f);
            switch (v)
            {
                case VesselKind.Barrel: return (Math.Min(room, 0.34f + 0.10f * U(seed, 61)), Math.Min(sy - StandRoom, 0.52f + 0.18f * U(seed, 62)));
                case VesselKind.Keg: return (Math.Min(room, 0.24f + 0.06f * U(seed, 61)), Math.Min(sy - StandRoom, 0.34f + 0.08f * U(seed, 62)));
                case VesselKind.Tub: return (Math.Min(room, 0.38f + 0.08f * U(seed, 61)), Math.Min(sy * 0.6f, 0.16f + 0.06f * U(seed, 62)));
                case VesselKind.Jar: return (Math.Min(room, 0.10f + 0.04f * U(seed, 61)), Math.Min(sy * 0.75f, 0.20f + 0.06f * U(seed, 62)));
                case VesselKind.Crock: return (Math.Min(room, 0.16f + 0.05f * U(seed, 61)), Math.Min(sy * 0.6f, 0.13f + 0.04f * U(seed, 62)));
                case VesselKind.Basket: return (Math.Min(room, 0.22f + 0.06f * U(seed, 61)), Math.Min(sy * 0.4f, 0.08f + 0.03f * U(seed, 62)));
                default: return (0f, 0f);
            }
        }
        // Where the round vessel stands: toward the front, nudged along and across.
        static (float a, float c) RoundAt(float d, float len, float dep, float f, uint seed)
            => (0.7f * (len - d) / 2f * J(seed, 63), f * Math.Max(0f, (dep - d) / 2f - 0.02f - 0.04f * U(seed, 64)));

        // The round stand (a cut log) a kind of this unit has in its cell; false: it has none (a hook, a drawer, a tray).
        public static bool StandIn(string typeId, string prefab, float sx, float sy, float sz, float faceYaw, uint seed, out StandAt s)
        {
            s = default; var v = VesselFor(typeId, prefab); if (v == VesselKind.None || v == VesselKind.Hook) return false;
            var (_, f, len, dep) = Frame(sx, sz, faceYaw); var (d, h) = Round(v, len, dep, sy, seed); var (a, c) = RoundAt(d, len, dep, f, seed);
            s = new StandAt { A = a, C = c, D = d, H = h }; return true;
        }

        // How far an ember door or a smith's drawer stands out, seeded: never shut, never past OutMax.
        public static float Pulled(uint seed) => 0.05f + (OutMax - 0.05f) * U(seed, 65);

        public static List<PartBox> Vessel(string typeId, string prefab, float sx, float sy, float sz, float faceYaw, uint seed)
        {
            var L = new List<PartBox>();
            if (sx <= 0f || sy <= 0f || sz <= 0f) return L;
            var (ax, f, len, dep) = Frame(sx, sz, faceYaw);
            float floor = -sy / 2f;
            switch (typeId)
            {
                case Ember:
                {
                    // The cubby's door, swung open on its hinge at a seeded end: a thin plank standing out of the cubby's front.
                    float out_ = Pulled(seed), side = J(seed, 66) >= 0f ? 1f : -1f, dh = sy * 0.85f;
                    L.Add(VP(ax, IronBeam, Fit.Panel, side * (len / 2f - 0.015f), f * (dep / 2f + out_ / 2f), floor + dh / 2f + 0.01f, 0.02f, out_, dh));
                    break;
                }
                case Smith:
                {
                    // The drawer pulled out a seeded amount: its bottom, front and two cheeks.
                    var d = Drawer(len, dep, sy, seed);
                    L.Add(VP(ax, Plank, Fit.Panel, 0f, f * d.c, floor + 0.0075f, d.w, d.d, 0.015f));
                    L.Add(VP(ax, Plank, Fit.Panel, 0f, f * (d.c + d.d / 2f - 0.01f), floor + d.h / 2f, d.w, 0.02f, d.h));
                    foreach (float sgn in new[] { -1f, 1f }) L.Add(VP(ax, Plank, Fit.Panel, sgn * (d.w / 2f - 0.01f), f * d.c, floor + d.h * 0.35f, 0.02f, d.d, d.h * 0.7f));
                    break;
                }
                case Apothecary: case Cooper: case Pantry: case Fletcher:
                {
                    var v = VesselFor(typeId, prefab);
                    if (v == VesselKind.Hook)
                    {
                        // A peg under the shelf above, toward the front: what hangs from it hangs in the front of the cell.
                        L.Add(VP(ax, Log, Fit.Beam, 0.3f * len / 2f * J(seed, 67), f * (dep / 2f - 0.10f), sy / 2f - 0.02f, 0.03f, 0.12f, 0.03f));
                        break;
                    }
                    var (d, h) = Round(v, len, dep, sy, seed);
                    var (a, c) = RoundAt(d, len, dep, f, seed);
                    L.Add(VP(ax, Log, Fit.Post, a, c, floor + h / 2f, d, d, h));
                    if (v == VesselKind.Barrel || v == VesselKind.Keg) L.Add(VP(ax, IronBeam, Fit.Panel, a, c, floor + h * 0.7f, d * 1.02f, d * 1.02f, 0.02f));
                    break;
                }
                case Ossuary: case Bunker: case BoltCrate: case BombCrate: case Casket:
                {
                    // The bay wall at the cell's start: heaps, straw cells and trays each get their own bay.
                    float wh = typeId == Bunker ? Math.Min(sy * 0.6f, 0.55f) : typeId == Ossuary ? Math.Min(sy * 0.6f, 0.40f) : Math.Min(sy * 0.5f, typeId == BoltCrate ? 0.15f : 0.08f);
                    L.Add(VP(ax, Plank, Fit.Panel, -(len / 2f - DividerT / 2f), 0f, floor + wh / 2f, DividerT, dep * 0.96f, wh));
                    break;
                }
                case TrophyBoard:
                {
                    // The plaque the trophy is mounted on, against the back board, a seeded size and a slight tilt off square.
                    float pw = len * (0.62f + 0.2f * U(seed, 68)), ph = sy * (0.55f + 0.2f * U(seed, 69));
                    L.Add(VP(ax, Plank, Fit.Panel, 0.1f * (len - pw) * J(seed, 70), -f * (dep / 2f - BT - PlaqueT / 2f), 0.05f * sy * J(seed, 71), pw, PlaqueT, ph));
                    break;
                }
            }
            return L;
        }

        public struct DrawerAt { public float w, d, h, c; }
        // A smith's drawer: the cell's width less its runners, 0.7 of the depth, pulled out Pulled(seed) past the cell's front.
        public static DrawerAt Drawer(float len, float dep, float sy, uint seed)
        {
            float w = len * 0.86f, d = dep * 0.7f, h = Math.Min(sy * 0.6f, 0.14f);
            return new DrawerAt { w = w, d = d, h = h, c = dep / 2f + Pulled(seed) - d / 2f };
        }

        // Whether a kind's copies hang by their top (from a peg, a rail or the tool wall) or stand longest axis up (arrows in a barrel).
        public static bool Hangs(string typeId, string prefab)
            => typeId == ToolWall || typeId == Fletcher || (typeId == Apothecary && VesselFor(typeId, prefab) == VesselKind.Hook);
        // Whether a copy turns its face to the room (a trophy on its plaque).
        public static bool Faces(string typeId) => typeId == TrophyBoard;

        // A settled heap of n copies on a floor at `y0`, inside (len x dep) less `inset` a side: up to Base on the floor, fewer on them,
        // each copy nudged, turned and tipped from the seed (never a grid), every box inside the room.
        public const int HeapBase = 4;
        static void Heap(List<CopyBox> L, bool ax, int n, float a0, float c0, float len, float dep, float y0, float hMax, float sMax, uint seed)
        {
            float s = Math.Min(sMax, Math.Min(len * 0.5f, dep * 0.6f)), h = Math.Min(hMax / 2.2f, s * 0.8f);
            if (s <= 0f || h <= 0f) return;
            int k0 = Math.Min(HeapBase, n), k1 = Math.Min(3, n - k0), k2 = n - k0 - k1;
            int[] per = { k0, k1, k2 };
            int k = 0;
            for (int layer = 0; layer < 3; layer++)
                for (int j = 0; j < per[layer]; j++, k++)
                {
                    double ang = j * 2.0 * Math.PI / Math.Max(1, per[layer]) + Math.PI * J(seed, 72 + layer);
                    float rad = per[layer] == 1 ? 0f : (len - s) / 2f * (layer == 0 ? 0.75f : layer == 1 ? 0.45f : 0.2f) * (0.7f + 0.3f * U(seed, 80 + k));
                    float a = a0 + Cl(rad * (float)Math.Cos(ang), len, s), c = c0 + Cl(rad * 0.6f * (float)Math.Sin(ang), dep, s);
                    float u = y0 + h / 2f + layer * h * 0.6f;
                    L.Add(VC(ax, a, c, u, s, s, h, 180f * J(seed, 90 + k), 12f * J(seed, 100 + k)));
                }
        }

        // LOOSE GOODS THAT LIE IN A PILE (Settle): the room a unit's pile settles in, from the cell's centre: where its middle is along and across the run, how
        // wide and deep it is, its floor and how high it may go, and how large a piece may be. False = the unit's goods are not a pile.
        public struct PileRoom { public float A, C, W, D, Floor, High, Piece; }
        public static bool PileIn(string typeId, float sx, float sy, float sz, float faceYaw, uint seed, out PileRoom p, int n = 99)
        {
            p = default;
            var (_, f, len, dep) = Frame(sx, sz, faceYaw); float floor = -sy / 2f;
            switch (typeId)
            {
                // A tray between its divider and the next: the pile toward its middle, no wider than a heap needs.
                // Gems at their own size heap in the middle of their tray; a necklace or a shard is a hand long at most.
                case Casket: p = new PileRoom { A = DividerT / 2f, C = 0f, W = len - DividerT - 0.02f, D = Math.Min(dep - 0.08f, 0.24f), Floor = floor, High = sy, Piece = 0.12f }; return true;
                case BombCrate: p = new PileRoom { A = DividerT / 2f, C = f * 0.02f, W = len - DividerT - 0.02f, D = Math.Min(dep - 0.08f, 0.34f), Floor = floor, High = sy, Piece = 0.12f }; return true;
                case Hoard: p = new PileRoom { A = 0f, C = f * 0f, W = len * 0.72f, D = dep * 0.62f, Floor = floor, High = sy, Piece = 0.10f }; return true;
                case Ossuary: case Bunker: p = new PileRoom { A = DividerT / 2f, C = 0f, W = len - DividerT - 0.02f, D = dep * 0.8f, Floor = floor, High = sy, Piece = 0.24f }; return true;
                case Ember: float deep = n <= 3 ? EmberFew : EmberDeep; p = new PileRoom { A = 0f, C = f * (dep / 2f - EmberEdge - deep / 2f), W = len * 0.85f, D = deep, Floor = floor, High = sy * 0.9f, Piece = 0.12f }; return true;
                case Smith: { var d = Drawer(len, dep, sy, seed); p = new PileRoom { A = 0f, C = f * d.c, W = d.w - 0.05f, D = d.d - 0.05f, Floor = floor + 0.015f, High = sy - 0.015f, Piece = 0.10f }; return true; }
                default: return false;
            }
        }

        // What the kind's copies stand on, from the cell's centre: the cell's floor, the drawer's bottom, the poles the bolts lie across, or
        // the mouth of its vessel (a round vessel is a cut log: its face is the mouth; the goods sink Sink of the way in).
        public const float Sink = 0.015f, PoleTop = 0.055f;
        public static float SurfaceOf(string typeId, string prefab, float sx, float sy, float sz, float faceYaw, uint seed)
        {
            float floor = -sy / 2f;
            if (typeId == Smith) return floor + 0.015f;
            if (typeId == ClothRack) return floor + PoleTop;
            if (typeId != Apothecary && typeId != Cooper && typeId != Pantry) return floor;
            var (_, _, len, dep) = Frame(sx, sz, faceYaw);
            return floor + Math.Max(0f, Round(VesselFor(typeId, prefab), len, dep, sy, seed).h - Sink);
        }

        public static List<CopyBox> Copies(string typeId, string prefab, int n, float sx, float sy, float sz, float faceYaw, uint seed)
        {
            var L = new List<CopyBox>();
            if (sx <= 0f || sy <= 0f || sz <= 0f || n <= 0) return L;
            UnitType t = null; foreach (var x in Types) if (x.Id == typeId) t = x;
            if (t == null) return L;
            n = Math.Min(t.Arrange == ASteps ? t.ByUnits : CabinetArrange.MaxCopies, n);
            var (ax, f, len, dep) = Frame(sx, sz, faceYaw);
            float floor = -sy / 2f;
            switch (t.Arrange)
            {
                case AHeap:
                {
                    // Bones, coal and stone, coins, bombs: one heap a bay, past the bay wall, toward the front for bombs and coins.
                    float s = typeId == BombCrate ? 0.12f : typeId == Hoard ? 0.10f : 0.24f;
                    Heap(L, ax, n, DividerT / 2f, typeId == Bunker ? f * 0.05f : 0f, len - DividerT - 0.02f, dep * 0.85f, floor, sy, s, seed);
                    break;
                }
                case ACubby:
                    // Glowing things heaped low at the cubby's front edge (its door stands open outside it).
                    Heap(L, ax, n, 0f, f * (dep / 2f - EmberEdge - EmberDeep / 2f), len * 0.85f, EmberDeep, floor, sy * 0.7f, 0.12f, seed);
                    break;
                case ADrawer:
                {
                    // In the pulled-out drawer, a low heap of parts.
                    var d = Drawer(len, dep, sy, seed);
                    Heap(L, ax, n, 0f, f * d.c, d.w - 0.04f, d.d - 0.04f, floor + 0.015f, d.h * 1.5f, 0.10f, seed);
                    break;
                }
                case AVessel:
                {
                    var v = VesselFor(typeId, prefab);
                    if (v == VesselKind.Hook)
                    {
                        // Bunched from the peg at the front, tops at the peg, a little apart and swung.
                        float w = Math.Min(len * 0.3f, 0.14f), h = Math.Min(sy * 0.75f, 0.28f), d = Math.Min(dep * 0.4f, 0.12f), pa = 0.3f * len / 2f * J(seed, 67);
                        for (int k = 0; k < n; k++)
                        {
                            float a = Cl(pa + (k - (n - 1) / 2f) * w * 0.45f + 0.02f * J(seed, 110 + k), len, w);
                            L.Add(VC(ax, a, f * Math.Max(0f, dep / 2f - 0.10f - d / 2f + d / 2f), sy / 2f - 0.03f - h / 2f - 0.02f * U(seed, 120 + k), w, d, h, 40f * J(seed, 130 + k)));
                        }
                        break;
                    }
                    var (vd, vh) = Round(v, len, dep, sy, seed);
                    var (va, vc) = RoundAt(vd, len, dep, f, seed);
                    // Heaped at the vessel's mouth: sunk into it, the heap's top above the rim; a tub or basket's heap spreads wider.
                    float sMax = Math.Min(vd * 0.5f, 0.16f), top = Math.Min(sy / 2f, floor + vh + sMax * 0.6f);
                    float y0 = top - sMax * 1.3f;
                    Heap(L, ax, Math.Min(n, v == VesselKind.Jar ? 3 : n), va, vc, vd, vd, Math.Max(floor, y0), top - Math.Max(floor, y0), sMax, seed);
                    break;
                }
                case AStand:
                {
                    // Arrows standing in their barrel, longest axis up, feet in the barrel, leaning out a little all round.
                    var (vd, vh) = Round(VesselKind.Barrel, len, dep, sy, seed);
                    var (va, vc) = RoundAt(vd, len, dep, f, seed);
                    float w = Math.Min(0.07f, vd * 0.3f), h = Math.Min(sy - 0.02f, vh + 0.30f);
                    for (int k = 0; k < n; k++)
                    {
                        double ang = k * 2.0 * Math.PI / n + Math.PI * J(seed, 140);
                        float rad = (vd - w) / 2f * (0.3f + 0.4f * U(seed, 141 + k));
                        L.Add(VC(ax, va + rad * (float)Math.Cos(ang), vc + rad * (float)Math.Sin(ang), floor + 0.01f + h / 2f, w, w, h, 180f * J(seed, 150 + k), 6f * J(seed, 160 + k)));
                    }
                    break;
                }
                case ALie:
                {
                    // Lying side by side ACROSS the depth, in a bundle that gets a second layer: bolts of cloth on the poles, bolts in
                    // the straw, gems in the lined tray. Each nudged and turned a few degrees.
                    float w = Math.Min(typeId == ClothRack ? 0.12f : 0.07f, dep / 4f), h = Math.Min(sy * 0.4f, typeId == ClothRack ? 0.12f : 0.06f), l = len * (typeId == Casket ? 0.25f : 0.8f);
                    int per = typeId == Casket ? 2 : 3, layers = (n + per - 1) / per;
                    float lift = typeId == ClothRack ? 0.06f : 0f;
                    h = Math.Min(h, (sy - lift) * 0.98f / (1f + 0.85f * (layers - 1)));   // every layer under the cell's top
                    for (int k = 0; k < n; k++)
                    {
                        int row = k % per, layer = k / per;
                        float c = (row - (per - 1) / 2f) * (dep * 0.8f / per) + 0.01f * J(seed, 170 + k);
                        float a = typeId == Casket ? (k % 2 - 0.5f) * len * 0.4f : 0.05f * (len - l) * J(seed, 180 + k);
                        L.Add(VC(ax, Cl(a, len, l), Cl(c, dep, w), floor + lift + h / 2f + layer * h * 0.85f, l, w, h, 5f * J(seed, 190 + k)));
                    }
                    break;
                }
                case ARows:
                {
                    // Brewer: bottles in a row of up to three, a second behind; armour cabinet: helmets one or two a cubby, set down
                    // a little askew.
                    bool helm = typeId == ArmourCab;
                    int cols = helm ? Math.Min(2, n) : Math.Min(3, n);
                    float sa = len * 0.9f / cols, sc = helm ? dep * 0.7f : Math.Min(dep * 0.4f, 0.14f), h = sy * (helm ? 0.75f : 0.85f);
                    for (int k = 0; k < n; k++)
                    {
                        int col = k % cols, row = k / cols;
                        float a = (col - (cols - 1) / 2f) * sa + 0.1f * sa * J(seed, 200 + k), c = f * ((dep - sc) / 2f - 0.02f) - f * row * sc * 1.05f;
                        L.Add(VC(ax, Cl(a, len, sa), Cl(c, dep, sc), floor + h / 2f, sa, sc, h, (helm ? 25f : 10f) * J(seed, 210 + k)));
                    }
                    break;
                }
                case AHung:
                {
                    // Tools hung from the upper rail side by side, each swung a little.
                    // Each a little along from its even place and a little lower or higher on its peg (seeded), so two kinds never hang alike.
                    float w = len / Math.Max(2, n) * 0.85f, h = sy * 0.78f, d = dep * 0.5f;
                    for (int k = 0; k < n; k++)
                        L.Add(VC(ax, Cl((k + 0.5f) * len / n - len / 2f + 0.07f * w * J(seed, 225 + k), len, w), -f * (dep / 2f - d / 2f - 0.05f), sy / 2f - h / 2f - 0.01f - 0.01f * U(seed, 226 + k), w, d, h, 8f * J(seed, 227 + k), 6f * J(seed, 220 + k)));
                    break;
                }
                case AMount:
                {
                    // One trophy on its plaque, face to the room, against the back board.
                    float s = Math.Min(len * 0.8f, sy * 0.85f), d = Math.Min(dep * 0.6f, s);
                    L.Add(VC(ax, 0.05f * len * J(seed, 230), -f * (dep / 2f - BT - PlaqueT - d / 2f), 0.03f * sy * J(seed, 231), s, d, s, 8f * J(seed, 232)));
                    break;
                }
                case ASteps:
                {
                    // Figures in rows, the front row first, then up the steps: each a little off its place and a little turned.
                    float room = len - DividerT - 0.01f, wa = room / IdolAcross, rd = IdolRow(dep), fw = wa * 0.92f, fd = rd * 0.86f, fh = Math.Min(IdolH, sy - (IdolRows - 1) * IdolStep);
                    for (int k = 0; k < n; k++)
                    {
                        int row = k / IdolAcross, col = k % IdolAcross; float a = (col - (IdolAcross - 1) / 2f) * wa + (wa - fw) / 2f * J(seed, 240 + k), c = dep / 2f - IdolFront - (row + 0.5f) * rd + (rd - fd) / 2f * J(seed, 260 + k);
                        L.Add(VC(ax, a, f * c, floor + row * IdolStep + fh / 2f, fw, fd, fh, 9f * J(seed, 280 + k)));
                    }
                    break;
                }
                case APile:
                    return BarStack.Bars(n, sx, sy, sz, faceYaw, seed, 0f);
            }
            return L;
        }

        // ---- ROUTING (section mode). The other mod's store title -> our unit, case-insensitive; the config section names drop the
        // apostrophes ("Coopers Row"), the shown names keep them; both are listed. Null = the round-11 route for that title.
        static readonly Dictionary<string, string> byTitle = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Ember Cabinet"] = Ember, ["Apothecary Rack"] = Apothecary, ["Tall Apothecary Rack"] = Apothecary, ["Apothecary Rack, Tall"] = Apothecary,
            ["Cloth Rack"] = ClothRack, ["Ossuary Bin"] = Ossuary, ["Coal & Stone Bunker"] = Bunker, ["Open Coal & Stone Bunker"] = Bunker,
            ["Smiths Drawers"] = Smith, ["Smith's Drawers"] = Smith, ["Coopers Row"] = Cooper, ["Cooper's Row"] = Cooper, ["Stacking Coopers Row"] = Cooper, ["Stacking Cooper's Row"] = Cooper,
            ["Mead Rack"] = Brewer, ["Brewer's Cabinet"] = Brewer, ["Brewers Cabinet"] = Brewer, ["Pantry Dresser"] = Pantry,
            ["Fletchers Barrels"] = Fletcher, ["Fletcher's Barrels"] = Fletcher, ["Arrow Tubes"] = Fletcher, ["Bolt Crate"] = BoltCrate, ["Bomb Crate"] = BombCrate,
            ["Trophy Hall"] = TrophyBoard, ["Tall Trophy Hall"] = TrophyBoard, ["Trophy Hall 13x5"] = TrophyBoard, ["Treasure Hoard"] = Hoard,
            ["Jewellers Casket"] = Casket, ["Jeweller's Casket"] = Casket, ["Armor Cabinet"] = ArmourCab, ["Armor Coffer"] = ArmourCab, ["Metal Pallet"] = Pallet,
        };
        public static string ForTitle(string title) => title != null && byTitle.TryGetValue(title.Trim(), out var id) ? id : null;

        // Our section -> our unit (the route without the other mod's lists, and for kinds no list names).
        static readonly Dictionary<string, string> bySection = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["glowing"] = Ember, ["apothecary"] = Apothecary, ["bones"] = Ossuary, ["stone"] = Bunker, ["goo"] = Cooper, ["meads"] = Brewer,
            ["pantry"] = Pantry, ["ammo"] = Fletcher, ["bombs"] = BombCrate, ["trophies"] = TrophyBoard, ["tools"] = ToolWall,
        };
        // Name patterns WITHIN a section (a section holds more than one store's goods).
        public static readonly string[] ClothPatterns = { "*Thread*", "*Jute*", "*Wick*", "*Silk*", "*Linen*", "*Cloth*", "*Wool*" };
        public static readonly string[] SmithPatterns = { "*Nail*", "Chain*", "*Chain", "*Hoop*", "*BarrelRing*", "*Spring*", "*AxeHead*", "*Handle*", "*Cogwheel*", "*SharpeningStone*", "*BellFragment*", "*CeramicPlate*", "*Fitting*" };
        public static readonly string[] BoltPatterns = { "*Bolt*", "*bolt*" };
        public static readonly string[] CoinPatterns = { "Coin*", "*Coins", "*Coin", "*AncientCoin*", "Gold", "*GoldBar*" };
        public static readonly string[] HelmetPatterns = { "*Helmet*", "*Hood*", "*Hat*", "*Mask*", "*Visage*", "*Crown*" };
        // WORDS of a name for the CATCH-ALL sections' kinds only (another mod's items, unsorted materials, other): what a name says plainly, as whole words
        // ("Item_ZincOre_RtD" is zinc and ore; read letter by letter it also held "cOre_" and went to the ember cabinet). The first row that has one
        // of the name's words decides, so what a thing is made of comes before what was put on it (resined wood is wood).
        static readonly (string[] words, string unit)[] looseWords =
        {
            (new[] { "Ore", "Ores" }, CabinetFamilies.OreBin),
            (new[] { "Fitting", "Fittings", "Nail", "Nails", "Chain", "Cogwheel" }, Smith),
            (new[] { "Trophy" }, TrophyBoard),
            (new[] { "Flour", "Dough", "Spice", "Spices", "Milk", "Butter", "Meal", "Chopped", "Unbaked", "Uncooked", "Uncured", "Unfermented", "Cooking" }, Pantry),
            (new[] { "Leather", "Hide", "Hides", "Pelt", "Pelts" }, CabinetFamilies.HideRack),
            (new[] { "Wood", "Log", "Logs", "Timber" }, CabinetFamilies.TimberCrib),
            (new[] { "Bone", "Bones", "Skull", "Antler", "Ribcage", "Pelvis", "Vertebra" }, Ossuary),
            (new[] { "Fang", "Fangs", "Claw", "Claws", "Horn", "Horns", "Gland", "Glands", "Heart", "Hearts", "Sinew", "Feather", "Feathers", "Bladder", "Mandible", "Paw", "Tooth" }, Apothecary),
            (new[] { "Core", "Cores", "Ember", "Embers", "Wisp", "Orb", "Orbs", "Essence", "Thunderstone", "Eitr" }, Ember),
            (new[] { "Resin", "Tar", "Sap", "Ooze" }, Cooper),
            (new[] { "Coin", "Coins" }, Hoard),
        };
        // The words of a prefab name: cut at everything that is no letter and where a capital starts a new word.
        public static List<string> Words(string name)
        {
            var L = new List<string>(); int from = 0; name = name ?? "";
            for (int i = 0; i <= name.Length; i++)
            {
                bool end = i == name.Length || !char.IsLetter(name[i]);
                bool cap = !end && i > from && char.IsUpper(name[i]) && (!char.IsUpper(name[i - 1]) || (i + 1 < name.Length && char.IsLower(name[i + 1])));
                if (!end && !cap) continue;
                if (i > from) L.Add(name.Substring(from, i - from));
                from = end ? i + 1 : i;
            }
            return L;
        }
        static string ByWord(string name)
        {
            var w = Words(name);
            foreach (var (words, unit) in looseWords) foreach (var x in words) if (w.Exists(y => string.Equals(x, y, StringComparison.OrdinalIgnoreCase))) return unit;
            return null;
        }
        // Idols and their like by name: the game's and other mods' upgrade idols (their prefabs are named Upgrader...), totems, idols, small figures, and the
        // tokens some mods give for a biome (a keepsake of a hand's width by the size log, hundreds to a kind).
        public static readonly string[] IdolPatterns = { "Upgrader*", "*Totem", "*Totem_*", "*Idol*", "*Effigy*", "*Figurine*", "*Statue*", "*Token", "*Token_*" };
        public static readonly string[] NotLoosePatterns = { "*Bar", "*Bar_*", "*Ingot*", "*HallRoom*", "*Scroll*", "*Map*", "*Seed*", "*Bomb*" };

        // The unit for one kind in section mode, or null (keep the round-11 cabinet id). `store` = the other mod's title for the kind
        // when its lists are installed (null otherwise or when no list names it); `cabinet` = the id the existing routes gave (the
        // combined containers that already read as their store, the scroll rack, the bar pile, the weapon stand, the dresser, keep
        // theirs); `stacks` = the kind's stacks (bulk bars go on the pallet).
        public const int PalletStacks = 8;
        public static string Route(string sectionId, string prefab, string store, string cabinet, int stacks)
        {
            if (string.IsNullOrEmpty(prefab)) return null;
            string first = cabinet == null ? null : cabinet.Split(CabinetFamilies.AltMark)[0];
            // Kept: the combined containers, bars (the pallet takes bulk), weapons and shields.
            if (first == CabinetFamilies.ScrollRack || first == CabinetFamilies.WeaponRack) return null;
            if (first == CabinetFamilies.BarPile || first == CabinetFamilies.MetalRack)
            {
                if (sectionId == CombinedKinds.MetalSection && Any(SmithPatterns, prefab)) return Smith;
                return stacks >= PalletStacks ? Pallet : null;
            }
            if (first == CabinetFamilies.ArmourRack) return Any(HelmetPatterns, prefab) ? ArmourCab : null;
            // 1. The other mod's store.
            var byStore = ForTitle(store);
            if (byStore != null) return byStore;
            // A store of theirs that an older unit of ours stands for (crib, bin, hides, larder): the kind has that unit already, no name of ours moves it.
            if (CombinedKinds.Loose(sectionId) && first != null && first == CabinetFamilies.ForTitle(store)) return null;
            // 2. Name patterns within a section, then the section.
            if (sectionId == "hides" && Any(ClothPatterns, prefab)) return ClothRack;
            if (sectionId == "ammo") return Any(BoltPatterns, prefab) ? BoltCrate : Fletcher;
            if (sectionId == CabinetFamilies.ValuablesSection) return Any(CoinPatterns, prefab) ? Hoard : Casket;
            if (sectionId == CombinedKinds.MetalSection && Any(SmithPatterns, prefab)) return Smith;
            if (sectionId != null && bySection.TryGetValue(sectionId, out var u)) return u;
            // 3. Catch-all sections: idols and their like together, then a plain name pattern.
            if (CombinedKinds.Loose(sectionId) && Any(IdolPatterns, prefab) && !Any(NotLoosePatterns, prefab)) return IdolCab;
            if (StoreKinds.IsJewel(prefab) && first == CabinetFamilies.Tray) return Casket;
            if (CombinedKinds.Loose(sectionId) && !Any(NotLoosePatterns, prefab)) { var w = Any(ClothPatterns, prefab) ? ClothRack : ByWord(prefab); if (w != null) return w; }
            // 4. A kind no list names while the other mod's lists are installed had NO cabinet in round 11 (its lists decide, and they
            // are silent): it takes what our own section route gives it, a bar the bar pile. Nothing found: null (generic).
            if (first == null)
            {
                if (CombinedKinds.IsBar(sectionId, prefab)) return stacks >= PalletStacks ? Pallet : CabinetFamilies.BarPile;
                var own = CabinetFamilies.ForSection(sectionId);
                if (own != null && own != CabinetFamilies.WeaponRack) return own;
            }
            return null;
        }
    }
}
