// WORN THINGS AT WORN SIZE (weapons, tools, shields, helmets, trinkets), as pure logic (no Unity; tests/R13Tests.cs). The game draws an equipped item by
// instantiating the item prefab's own "attach" child at the joint with its world scale kept (VisEquipment.AttachItem), so the size on the character
// IS that child's own size: no joint scale, no quality scale. A shown copy is drawn from the same child at scale 1 and is never shrunk to a cell:
// the UNIT follows the item. Pick chooses, from the measured size, the smallest unit it hangs, lies or stands in:
// - ToolWall 1x1, two places a metre: up to 0.88 m long and half a metre wide.        - WidePeg 1x1, one place: as long, up to 0.94 m wide.
// - WeaponWall 1x2, two places: up to 1.86 m.                                         - WideWall 1x2, one place: bows, sledges, tower shields.
// - ShieldRack 1x1: shields up to 0.88 m.                                             - BigWall 2x2, one place over both metres: a great shield.
// - LongRack 3x1, two levels, one place over all three metres: spears and atgeirs lying on arms, up to 2.9 m.
// - LongWall 3x1, one place over all three metres: a long broad thing (a great bow) flat on the wall, its length along it.
// - RingTray 1x1: finger rings pushed upright into a dark felt bed that leans to the room (RingBed), at the size they have on a finger.
// - GreatWall 3x2, one place over all of it: what is long AND broad (a great crossbow, a war scythe), flat on the wall, its length along it.
// CROSSBOWS hang level, all of them (ShownOrient.FitLevel): upright, two metres of rack hold those of 1.86 m and less, and half of them are longer. Up to 1.96 m long
//   on the two metre BigWall, longer on a LongWall or GreatWall, a small one for the other hand on a WidePeg.
// - LongWall4, LongWall6: the same over four and six metres.                           - BigStand 2x2 on the floor, along a side wall: a thing deep in every way.
// - HelmShelf: open boards, each helmet on a stand, its front to the room, two a metre. - HelmWide: the same for helmets over half a metre wide, one a metre.
// - TrinketBoard 1x1: belts and trinkets laid flat.
// A deep thing may stand out of its rack by Out, as an open drawer does.
// Nothing fits: null, and the kind is shown as a small crate with its picture. A copy stands for one stored item: never more copies than stacks.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public enum WornClass { None, Weapon, Shield, Helmet, Trinket, Ring, Crossbow }

    public static class WornUnits
    {
        public const string ToolWall = "wornpegs", WidePeg = "wornwidepeg", WeaponWall = "wornwall", WideWall = "wornwidewall", ShieldRack = "wornshields",
            BigWall = "wornbigwall", LongRack = "wornlongrack", LongWall = "wornlongwall", HelmShelf = "wornhelms", HelmWide = "wornwidehelms", LongWall4 = "wornlongwall4", LongWall6 = "wornlongwall6", GreatWall = "worngreatwall", BigStand = "wornbigstand", TrinketBoard = "worntrinkets", RingTray = "wornrings";
        public const string AWorn = "worn";
        const float BT = ShelfLayout.BoardT, PostT = ShelfLayout.RackPostT, Beam = ShelfLayout.BeamT;

        static UnitType T(string id, string title, int cells, bool hang, int span = 0)
            => new UnitType { Id = id, Title = title, CellsPerLevel = cells, StacksPerCell = 4, ModelsFull = 8, CellFillH = 1f, Upright = !hang, Arrange = AWorn, Cabinet = true, Fill = true, MinModels = 1, Hang = hang, OnePerStack = true, Span = span };
        public static readonly UnitType[] Types =
        {
            T(ToolWall, "Tool pegs", 2, true), T(WidePeg, "Wide pegs", 1, true), T(WeaponWall, "Weapon wall", 2, true), T(WideWall, "Wide weapon wall", 1, true),
            T(ShieldRack, "Shield rack", 1, true), T(BigWall, "Great shield wall", 1, true, 2), T(LongRack, "Long rack", 1, false, 3), T(LongWall, "Long wall", 1, true, 3),
            T(LongWall4, "Long wall, four metres", 1, true, 4), T(LongWall6, "Long wall, six metres", 1, true, 6), T(GreatWall, "Great wall", 1, true, 3), T(BigStand, "Floor stand", 1, false, 2),
            T(HelmShelf, "Helmet stands", 2, false), T(HelmWide, "Wide helmet stands", 1, false), T(TrinketBoard, "Trinket board", 2, false), new UnitType { Id = RingTray, Title = "Ring tray", CellsPerLevel = 4, StacksPerCell = RingBed.Full, ModelsFull = RingBed.Full, MaxCopies = RingBed.Full, CellFillH = 1f, Upright = true, Arrange = AWorn, Cabinet = true, Fill = true, MinModels = 1, OnePerStack = true },
        };
        static UnitSpec S(string id, string title, int wide, int tall, int levels, float pitch, float slot)
            => new UnitSpec { Id = id, Title = title, Draw = id, Wide = wide, Tall = tall, Levels = levels, Pitch = pitch, SlotH = slot };
        public static readonly UnitSpec[] Specs =
        {
            S(ToolWall, "Tool pegs", 1, 1, 1, 1f, 0.95f), S(WidePeg, "Wide pegs", 1, 1, 1, 1f, 0.95f), S(WeaponWall, "Weapon wall", 1, 2, 1, 2f, 1.95f), S(WideWall, "Wide weapon wall", 1, 2, 1, 2f, 1.95f),
            S(ShieldRack, "Shield rack", 1, 1, 1, 1f, 0.95f), S(BigWall, "Great shield wall", 2, 2, 1, 2f, 1.95f), new UnitSpec { Id = LongRack, Title = "Long rack", Draw = LongRack, Wide = 3, Tall = 1, Levels = 2, Lift = 0.10f, Pitch = 0.45f, SlotH = 0.39f }, S(LongWall, "Long wall", 3, 1, 1, 1f, 0.95f),
            S(LongWall4, "Long wall, four metres", 4, 1, 1, 1f, 0.95f), S(LongWall6, "Long wall, six metres", 6, 1, 1, 1f, 0.95f), S(GreatWall, "Great wall", 3, 2, 1, 2f, 1.95f),
            new UnitSpec { Id = BigStand, Title = "Floor stand", Draw = BigStand, Wide = 2, Tall = 2, FloorOnly = true, WallOnly = true, Levels = 1, Pitch = 2f, SlotH = 1.95f },
            S(HelmShelf, "Helmet stands", 1, 2, 3, 0.64f, 0.58f), S(HelmWide, "Wide helmet stands", 1, 2, 3, 0.64f, 0.58f), S(TrinketBoard, "Trinket board", 1, 1, 3, 0.32f, 0.26f), new UnitSpec { Id = RingTray, Title = "Ring tray", Draw = RingTray, Wide = 1, Tall = 1, MaxRow = 1, Levels = 2, Pitch = 0.5f, SlotH = 0.45f },
        };
        public static bool IsType(string id) { foreach (var t in Types) if (t.Id == id) return true; return false; }

        // What a kind is worn as, from the game's item type (never a list of names), leaving out what is not an item worn or held: the bombs,
        // ammunition and trophies sections, and saddles and backpacks (big things kept as one-offs). Garments (chest, legs, cape) have no free
        // model: the game skins them to the body; they stay folded or rolled.
        public static readonly string[] NotWornSections = { "bombs", "ammo", "trophies" };
        public static bool IsCrossbow(string itemType, string skill) => skill == "Crossbows" && (itemType == "Shield" || Array.IndexOf(TwinWeapons.HeldTypes, itemType) >= 0 || itemType == "Bow");
        public static WornClass ClassOf(string itemType, string sectionId, string prefab, string skill)
        {
            var c = ClassOf(itemType, sectionId, prefab); return c != WornClass.None && IsCrossbow(itemType, skill) ? WornClass.Crossbow : c;
        }
        public static WornClass ClassOf(string itemType, string sectionId, string prefab)
        {
            if (string.IsNullOrEmpty(itemType) || string.IsNullOrEmpty(prefab) || (sectionId != null && Array.IndexOf(NotWornSections, sectionId) >= 0)) return WornClass.None;
            foreach (var p in CombinedKinds.NotTrayPatterns) if (Display.Wild.Match(p, prefab)) return WornClass.None;
            switch (itemType)
            {
                case "OneHandedWeapon": case "TwoHandedWeapon": case "TwoHandedWeaponLeft": case "Bow": case "Tool": case "Torch": case "Attach_Atgeir": return WornClass.Weapon;
                case "Shield": return WornClass.Shield;
                case "Helmet": return WornClass.Helmet;
                case "Utility": case "Trinket": case "Hands": return IsRing(prefab) ? WornClass.Ring : WornClass.Trinket;
                default: return WornClass.None;
            }
        }

        // A finger ring: worn in a utility or trinket slot (the item type, asked first) and the WORD "Ring" in its name (PT_Ring_Frost, RingFirstSwarm, not
        // a spring, a string or ringmail).
        public static bool IsRing(string prefab)
        {
            for (int i = prefab == null ? -1 : prefab.IndexOf("Ring", StringComparison.Ordinal); i >= 0; i = prefab.IndexOf("Ring", i + 1, StringComparison.Ordinal))
            {
                int e = i + 4; if (e < prefab.Length && prefab[e] == 's') e++;
                if (e >= prefab.Length || !char.IsLower(prefab[e])) return true;
            }
            return false;
        }
        // The mod that adds rings re-sizes its 0.16 m ground model to about the length of the finger bone it sits on. 0.05 m is WORKED OUT, not measured
        // on a character: its worn meshes are 0.0005 units wide in a rig taken to be scaled by 100. A ring already smaller is left.
        public const float RingSize = 0.05f;
        public static float RingScale(float bx, float by, float bz) => Math.Min(1f, RingSize / Math.Max(1e-4f, Math.Max(bx, Math.Max(by, bz))));

        // The room a unit offers, on the shallowest rack (0.5 m deep): Edge = the widest thing that hangs edge-on, Deep = the deepest that stands.
        public const float Gap = 0.02f, Back = 0.06f, Edge = 0.42f, Deep = 0.46f, Half = 0.46f, Full = 0.94f, TallOne = 0.88f, TallTwo = 1.86f, LongMax = 2.995f, LongTwo = 1.96f, LongH = 0.38f, WallH = 0.92f;
        // How far a deep thing may stand out of its rack into the aisle, and the deepest that hangs so (the back board's thickness behind it); the floor stand's
        // own reach (only along the side walls and lean-tos, where no other rack's stand can face it); a helmet's stand and the highest helmet on it.
        public const float Out = 0.125f, EdgeOut = 0.575f, BigOut = 0.45f, BigDeep = 0.93f, StandH = 0.14f, HelmH = 0.42f;
        public static bool IsLongWall(string id) => id == LongWall || id == LongWall4 || id == LongWall6 || id == GreatWall;
        public static bool IsHelm(string id) => id == HelmShelf || id == HelmWide;
        public static float OutOf(string id) => id == BigStand ? BigOut : Out;

        // The size of a model hung longest axis down, broad face to the room: along the run, up, away from the wall.
        public static (float a, float u, float c) HungSize(float bx, float by, float bz)
        {
            var p = ShownOrient.FitHungFace(bx, by, bz, 99f, 99f, 99f, 0f);
            return p.FootX >= p.FootZ ? (p.FootX, p.Height, p.FootZ) : (p.FootZ, p.Height, p.FootX);
        }
        // The size of a model standing or lying as it is, its longer side along the run.
        public static (float a, float u, float c) StoodSize(float bx, float by, float bz) { var p = ShownOrient.Fit(bx, by, bz, 99f, 99f, 99f, 0f, 1f); return (p.FootX, p.Height, p.FootZ); }

        // The unit for a worn kind of this size, or null when none holds it at full size.
        public static string Pick(WornClass k, float bx, float by, float bz)
        {
            if (k == WornClass.None || bx <= 0f || by <= 0f || bz <= 0f) return null;
            if (k == WornClass.Ring) return RingTray;
            if (k == WornClass.Helmet && by <= HelmH && bz <= EdgeOut && bx <= Full) return bx <= Half ? HelmShelf : HelmWide;   // as worn: x across the face, z to the front
            if (k == WornClass.Trinket) { var s = StoodSize(bx, by, bz); if (s.a <= Half && s.u <= 0.22f && s.c <= Deep) return TrinketBoard; }
            if (k == WornClass.Crossbow && by <= EdgeOut)   // level: z along the run, x up, y away from the wall
            {
                if (bz <= Full && bx <= WallH) return WidePeg;
                if (bz <= LongTwo && bx <= TallTwo) return BigWall;
                if (bz <= LongMax && bx <= TallTwo) return bx <= WallH ? LongWall : GreatWall;
            }
            var h = HungSize(bx, by, bz);
            bool narrow = h.c <= Edge && (h.a <= Half || (h.a <= Edge && h.c <= Half));
            if (h.u <= TallOne && h.c <= EdgeOut && h.a <= Full) return k == WornClass.Shield ? ShieldRack : narrow ? ToolWall : WidePeg;
            if (h.u <= TallTwo && h.c <= EdgeOut && h.a <= Full) return narrow ? WeaponWall : WideWall;
            if (h.u <= TallTwo && h.c <= EdgeOut && h.a <= TallTwo) return BigWall;
            var l = StoodSize(bx, by, bz);
            if (l.a <= LongMax && l.u <= LongH && l.c <= Deep) return LongRack;
            var w = ShownOrient.FitAlongWall(bx, by, bz, 99f, 99f, 99f, 0f);
            if (w.Height <= WallH && w.FootZ <= EdgeOut && w.FootX <= LongMax + 3f) return w.FootX <= LongMax ? LongWall : w.FootX <= LongMax + 1f ? LongWall4 : LongWall6;
            if (w.Height <= TallTwo && w.FootZ <= EdgeOut && w.FootX <= LongMax) return GreatWall;
            return l.a <= TallTwo && l.u <= TallTwo && l.c <= BigDeep ? BigStand : null;
        }

        // The copies of one kind at full size in a cell (sx x sy x sz, floor at -sy/2): as many of `n` as the place holds, at least one. Each box
        // is the model's own size, so the fit gives scale 1. A row that is too wide face-on hangs edge-on, side by side.
        public struct Placed { public CopyBox Box; public bool Hang, Face, Edge, Helm, Felt; }
        const float Slack = 1.0005f;
        // Where a thing hung on a back board starts, from the board's own back: its usual air, less when it is deep, never inside the board.
        static float BackAt(float dep, float sc) => Math.Max(BT, Math.Min(Back, dep - sc));
        public static List<Placed> Copies(string typeId, int n, float bx, float by, float bz, float sx, float sy, float sz, float faceYaw, uint seed, bool level = false)
        {
            var L = new List<Placed>();
            if (n <= 0 || sx <= 0f || sy <= 0f || sz <= 0f || bx <= 0f || by <= 0f || bz <= 0f) return L;
            bool ax = CabinetArrange.RunAlongX(faceYaw); double r = faceYaw * Math.PI / 180.0;
            float f = ax ? (float)Math.Round(Math.Cos(r)) : (float)Math.Round(Math.Sin(r)); if (f == 0f) f = 1f;
            float len = ax ? sx : sz, dep = ax ? sz : sx, floor = -sy / 2f;
            int asked = n; n = Math.Min(CabinetArrange.MaxCopies, n);
            void Add(float a, float c, float u, float sa, float sc, float su, float yaw, bool hang)
            {
                sa *= Slack; sc *= Slack; su *= Slack;
                var q = ax ? new CopyBox { Cx = a, Cy = u, Cz = c, Sx = sa, Sy = su, Sz = sc, Yaw = yaw } : new CopyBox { Cx = c, Cy = u, Cz = a, Sx = sc, Sy = su, Sz = sa, Yaw = yaw };
                L.Add(new Placed { Box = q, Hang = hang, Face = hang });
            }
            UnitType t = null; foreach (var x in Types) if (x.Id == typeId) t = x;
            if (t == null) return L;
            if (typeId == RingTray)
            {
                // Pushed into the felt, face to the room, the front row first; the box is the upright ring's, turned with the bed (Tilt).
                float k = RingScale(bx, by, bz), rw = bx * k * Slack, rh = by * k * Slack, rt = bz * k * Slack;
                for (int i = 0; i < Math.Min(asked, RingBed.Full); i++)
                {
                    var q = RingBed.Ring(i, asked, len, dep, rh);
                    var c = new CopyBox { Cx = ax ? q.a : f * q.room, Cy = floor + q.up, Cz = ax ? f * q.room : q.a, Sx = rw, Sy = rh, Sz = rt, Yaw = 5f * ScrollRack.Jit(seed, 360 + i), Tilt = RingBed.Lean };
                    L.Add(new Placed { Box = c, Felt = true });
                }
                return L;
            }
            if (IsLongWall(typeId) || (level && t.Hang))
            {
                // One, or two one above the other, flat on the wall.
                var w = level ? ShownOrient.FitLevel(bx, by, bz, 99f, 99f, 99f, 0f) : ShownOrient.FitAlongWall(bx, by, bz, 99f, 99f, 99f, 0f);
                int m2 = Math.Max(1, Math.Min(n, (int)((sy + 1e-4f) / (w.Height + Gap))));
                for (int i = 0; i < m2; i++) Add(0.3f * Math.Max(0f, len - w.FootX) * ScrollRack.Jit(seed, 340 + i), -f * (dep / 2f - BackAt(dep, w.FootZ) - w.FootZ / 2f), sy / 2f - (i + 0.5f) * sy / m2, w.FootX, w.FootZ, w.Height, 0f, true);
                return L;
            }
            if (t.Hang)
            {
                var h = HungSize(bx, by, bz);
                // Which way the thinner footprint side lies before any extra turn: FitHungFace may leave the broad side across the run.
                var p0 = ShownOrient.FitHungFace(bx, by, bz, 99f, 99f, 99f, 0f); float turn0 = p0.FootX >= p0.FootZ ? 0f : 90f;
                int faceOn = Math.Max(1, (int)((len + 1e-4f) / (h.a + Gap)));
                bool edge = h.a > len || (n > faceOn && h.a <= dep - Back && (int)(len / (h.c + Gap)) > faceOn);
                float sa = edge ? h.c : h.a, sc = edge ? h.a : h.c;
                int fit = Math.Max(1, Math.Min(n, (int)((len + 1e-4f) / (sa + Gap))));
                float step = len / fit, room = Math.Max(0f, step - sa - Gap);
                for (int i = 0; i < fit; i++)
                {
                    float a = (i + 0.5f) * step - len / 2f + 0.35f * room * ScrollRack.Jit(seed, 300 + i);
                    // A shield hangs with its middle at the rack's middle; anything else by its top at the peg rail, a finger up or down.
                    float top = typeId == ShieldRack || typeId == BigWall ? h.u / 2f : sy / 2f - 0.02f - 0.02f * (0.5f + 0.5f * ScrollRack.Jit(seed, 310 + i));
                    top = Math.Min(top, sy / 2f);
                    Add(a, -f * (dep / 2f - BackAt(dep, sc) - sc / 2f), top - h.u / 2f, sa, sc, h.u, turn0 + (edge ? 90f : 0f), true);
                }
                return L;
            }
            if (IsHelm(typeId))
            {
                // On its stand, its own front to the room, at the front of the board (a deep one a little over it): one, or as many as stand side by side.
                int m4 = Math.Max(1, Math.Min(n, (int)((len + 1e-4f) / (bx + Gap))));
                for (int i = 0; i < m4; i++)
                {
                    float free = Math.Max(0f, len / m4 - bx - Gap);
                    Add((i + 0.5f) * len / m4 - len / 2f + 0.3f * free * ScrollRack.Jit(seed, 320 + i), f * (Math.Max(dep / 2f - 0.02f - bz / 2f, -dep / 2f + BT + bz / 2f)), floor + StandH + by / 2f, bx, bz, by, 0f, false);
                    var q = L[L.Count - 1]; q.Helm = true; L[L.Count - 1] = q;
                }
                return L;
            }
            if (typeId == BigStand)
            {
                var g = StoodSize(bx, by, bz); int m5 = Math.Max(1, Math.Min(n, (int)((len + 1e-4f) / (g.a + Gap))));
                for (int i = 0; i < m5; i++) Add((i + 0.5f) * len / m5 - len / 2f, -f * (dep / 2f - 0.02f - g.c / 2f), floor + g.u / 2f, g.a, g.c, g.u, 0f, false);
                return L;
            }
            // Lying on the arms, or standing on the shelf: side by side along the run where the length allows, else one behind the other.
            var s = StoodSize(bx, by, bz);
            int along = Math.Max(1, (int)((len + 1e-4f) / (s.a + Gap))), deep = Math.Max(1, (int)((dep + 1e-4f) / (s.c + Gap)));
            int m = Math.Min(n, along * deep), rows = (m + along - 1) / along;
            for (int i = 0; i < m; i++)
            {
                int col = i % along, row = i / along, here = Math.Min(along, m - row * along);
                float a = (col + 0.5f) * len / here - len / 2f + 0.3f * Math.Max(0f, len / here - s.a - Gap) * ScrollRack.Jit(seed, 320 + i);
                float c = f * ((rows - 1) / 2f - row) * dep / rows + 0.3f * Math.Max(0f, dep / rows - s.c - Gap) * ScrollRack.Jit(seed, 330 + i);
                Add(a, c, floor + s.u / 2f, s.a, s.c, s.u, 0f, false);
            }
            return L;
        }

        // THE ARMS UNDER A LONG THING FLAT ON A LONG WALL. Such a wall had a board and one rail near its top; the thing lay in front of the board with nothing under it. Two arms, as the long rack
        // has them, from the board to the thing's front: in the thing's own frame (x along the wall, y up, z to the room, from the middle of its box `len` x `high` x `deep`).
        // How high: under the shaft. The hand holds a thing by its shaft (`gripX`, `gripY`; null = not known), which is taken to run level through the hand, Shaft to its underside; not known:
        // under the thing's lowest point. `hold` = half the way between the arms (a bow's limbs bend away from its grip, a crossbow's stock is short); 0 = ArmAt of the length each side.
        // `floor` = the place's floor in the same frame: no arm goes into it.
        public const float Shaft = 0.03f, ArmAt = 0.22f, BowHold = 0.10f, StockHold = 0.20f, ArmW = 0.07f, ArmT = 0.04f;
        public static List<PartBox> Arms(float len, float high, float deep, float? gripX, float? gripY, float hold, float floor)
        {
            var L = new List<PartBox>(); float top = Math.Max(Math.Max(-high / 2f, (gripY ?? -99f) - Shaft), floor + ArmT), z0 = -deep / 2f - (Back - BT), z1 = deep / 2f + 0.01f, most = Math.Max(0f, len / 2f - ArmW), mid = hold > 0f ? gripX ?? 0f : 0f, off = hold > 0f ? hold : ArmAt * len;
            foreach (int s in new[] { -1, 1 }) L.Add(new PartBox { Name = Layout.FallbackRoof, Fit = Fit.Panel, Cx = Math.Max(-most, Math.Min(most, mid + s * off)), Cy = top - ArmT / 2f, Cz = (z0 + z1) / 2f, Sx = ArmW, Sy = ArmT, Sz = z1 - z0 });
            return L;
        }

        // A helmet's stand, from the cell's centre, under and inside the helmet's own box: a post, a collar the rim rests on, and a head form of the
        // ring tray's near-black felt in the helmet's BACK half: through the opening of a hood a round of pale wood read as a board. `faceYaw` = the room side.
        public const float FormW = 0.36f, FormH = 0.40f, FormBack = 0.021f;
        public static List<PartBox> Stand(CopyBox q, float sy, float faceYaw)
        {
            var L = new List<PartBox>(); float foot = -sy / 2f, rim = q.Cy - q.Sy / 2f, w = Math.Min(q.Sx, q.Sz);
            void Round(float d, float y0, float y1) => L.Add(new PartBox { Name = StoreUnits.Log, Fit = Fit.Post, Cx = q.Cx, Cz = q.Cz, Cy = (y0 + y1) / 2f, Sx = d, Sz = d, Sy = y1 - y0 });
            Round(0.07f, foot, rim - 0.02f); Round(Math.Min(0.16f, w * 0.6f), rim - 0.02f, rim);
            bool ax = CabinetArrange.RunAlongX(faceYaw); double r = faceYaw * Math.PI / 180.0; float f = ax ? (float)Math.Round(Math.Cos(r)) : (float)Math.Round(Math.Sin(r)); if (f == 0f) f = 1f;
            float d = w * FormW, back = -f * (FormBack + d / 2f);
            L.Add(new PartBox { Name = RingBed.Felt, Fit = Fit.Panel, Cx = q.Cx + (ax ? 0f : back), Cz = q.Cz + (ax ? back : 0f), Cy = rim + q.Sy * FormH / 2f, Sx = d, Sz = d, Sy = q.Sy * FormH });
            return L;
        }

        // The furniture of one metre, vanilla parts: the walls a back board with a peg rail near the top (and one lower), the long rack two posts and
        // an arm across the depth a level in every metre, the helmet stands and the trinket board open boards.
        static float FrontOf(Rack r, float t) => r.AlongZ ? (r.FaceX > 0 ? r.X1 - t : r.X0 + t) : (r.FaceZ > 0 ? r.Z1 - t : r.Z0 + t);
        static float BackOf(Rack r, float t) => r.AlongZ ? (r.FaceX > 0 ? r.X0 + t : r.X1 - t) : (r.FaceZ > 0 ? r.Z0 + t : r.Z1 - t);
        static PartBox P(Rack r, string name, Fit fit, float a, float c, float y, float sa, float sc, float sy)
            => r.AlongZ ? new PartBox { Name = name, Fit = fit, Cx = c, Cy = y, Cz = a, Sx = sc, Sy = sy, Sz = sa } : new PartBox { Name = name, Fit = fit, Cx = a, Cy = y, Cz = c, Sx = sa, Sy = sy, Sz = sc };
        public static List<PartBox> BayParts(UnitType t, Rack r, int bay, Style st)
        {
            var L = new List<PartBox>();
            if (r == null || t == null) return L;
            float used = ShelfLayout.ColsPerBay * ShelfLayout.SlotW, a0, a1;
            if (r.AlongZ) { a1 = r.Z1 - bay * used; a0 = a1 - used; } else { a0 = r.X0 + bay * used; a1 = a0 + used; }
            float am = (a0 + a1) / 2f, al = a1 - a0, dep = r.Depth, mid = (FrontOf(r, 0f) + BackOf(r, 0f)) / 2f, y0 = ShelfLayout.LevelY(r, 0), top = ShelfLayout.LevelY(r, r.Levels - 1) + r.SlotH, h = top - y0;
            void Panel(float a, float c, float y, float sa, float sc, float sy) => L.Add(P(r, Layout.FallbackRoof, Fit.Panel, a, c, y, sa, sc, sy));
            if (t.Hang)
            {
                // Over another unit the board reaches down to where a shelf would have its board: else a strip of stone shows between two racks.
                float down = y0 > Layout.FloorT + 0.03f ? BT : 0f;
                Panel(am, BackOf(r, BT / 2f), y0 + (h - down) / 2f, al, BT, h + down);
                foreach (float k in h > 1.2f ? new[] { 0.45f, 0.97f } : new[] { 0.95f }) L.Add(P(r, st.Beam, Fit.Beam, am, BackOf(r, BT + 0.02f), y0 + h * k, al, 0.04f, 0.06f));
                bool shields = t.Id == ShieldRack || t.Id == BigWall;
                if (shields) L.Add(P(r, Layout.FallbackRoof, Fit.Panel, am, BackOf(r, BT + 0.02f), y0 + h * 0.5f, al, 0.03f, 0.12f));
                if (t.Id == WeaponWall || t.Id == WideWall || t.Id == BigWall || t.Id == GreatWall) foreach (float a in new[] { a0 + PostT / 2f, a1 - PostT / 2f }) L.Add(P(r, st.Post, Fit.Post, a, BackOf(r, PostT / 2f), y0 + h / 2f, PostT, PostT, h));
                return L;
            }
            if (t.Id == LongRack)
            {
                // The lowest arms stand Lift over the floor: at the floor's own height they lay inside the floor slab, and the lowest spear had no holder to be seen.
                L.Add(P(r, st.Post, Fit.Post, am, BackOf(r, PostT / 2f), y0 + (h - r.Lift) / 2f, PostT, PostT, h + r.Lift));
                for (int lv = 0; lv < r.Levels; lv++) Panel(am, mid, ShelfLayout.LevelY(r, lv) - 0.02f, 0.07f, dep, 0.04f);
                return L;
            }
            if (t.Id == BigStand)
            {
                // A low rail at the back on two short posts; the thing stands on the floor (outside on a board).
                foreach (float a in new[] { a0 + PostT / 2f, a1 - PostT / 2f }) L.Add(P(r, st.Post, Fit.Post, a, BackOf(r, PostT / 2f), y0 + 0.25f, PostT, PostT, 0.5f));
                L.Add(P(r, st.Beam, Fit.Beam, am, BackOf(r, 0.03f), y0 + 0.53f, al, 0.06f, 0.06f));
                if (UnitTypes.NeedsBoard(r, y0)) Panel(am, mid, y0 - BT / 2f, al, dep, BT);
                return L;
            }
            // Helmets, trinkets and rings: open boards on two posts at the wall; the helmets have a back board too. No lid, no side, no lip.
            if (IsHelm(t.Id) || t.Id == RingTray) Panel(am, BackOf(r, BT / 2f), y0 + h / 2f, al, BT, h);
            foreach (float a in new[] { a0 + PostT / 2f, a1 - PostT / 2f }) L.Add(P(r, st.Post, Fit.Post, a, BackOf(r, PostT / 2f), y0 + h / 2f, PostT, PostT, h));
            for (int lv = 0; lv < r.Levels; lv++) { float y = ShelfLayout.LevelY(r, lv); if (UnitTypes.NeedsBoard(r, y)) Panel(am, mid, y - BT / 2f, al, dep, BT); }
            return L;
        }
    }
}
