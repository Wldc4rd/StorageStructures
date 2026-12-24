// COMBINED CONTAINERS, as pure logic (no Unity; tests/R6Tests.cs). A household keeps many kinds of one family in one container:
// scrolls and maps rolled in a pigeonhole rack, several kinds to a rack, instead of one closed crate per stack in a grid.
// The family comes from the SECTION first (only the catch-all sections that hold other mods' and unsorted things), then a NAME
// pattern (case-insensitive globs, as StoreKinds), never a list of item names, so a modded "XY_TreasureMap_Swamp" falls in.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    [Flags]
    public enum Combined { None = 0, Scrolls = 1, Armour = 2, Bars = 4, Tubs = 8, Trays = 16, Bottles = 32, Food = 64, Arrows = 128, Weapons = 256 }

    public static class CombinedKinds
    {
        // Sections whose kinds may be scrolls or books: other mods' items, unsorted materials and the catch-all. Weapons, armour,
        // food, ore and the like never reach the name test (their own sections decide).
        public static readonly string[] LooseSections = { "modded", "materials", "other", "utility" };
        public static readonly string[] ScrollPatterns = { "*Scroll*", "*HallRoom*", "*TreasureMap*", "*Map", "*Map_*", "Map*", "*Deed*", "*Parchment*", "*Page*" };
        public static readonly string[] NotScrollPatterns = { "*Maple*", "*Bomb*", "*Seed*", "*Mapping*" };

        static bool Any(string[] pats, string name) { foreach (var p in pats) if (Display.Wild.Match(p, name)) return true; return false; }
        public static bool Loose(string sectionId) => sectionId != null && Array.IndexOf(LooseSections, sectionId) >= 0;

        // Armour, helmets, capes: hung on pegs in a row, several kinds to one rack. The armour SECTION decides (the game's item type:
        // helmet, chest, legs, hands, shoulder); no name test, so every modded piece of armour falls in.
        public const string ArmourSection = "armour";
        public static bool IsArmour(string sectionId, string prefab) => sectionId == ArmourSection && !string.IsNullOrEmpty(prefab);

        // Bars, ingots, alloys: stacked in a pile, several kinds to one pile rack. The metal section's bars by name, and modded bars
        // that land in a catch-all section (no bar tag) by the same name test.
        public const string MetalSection = "metal";
        public static readonly string[] BarPatterns = { "*Bar", "*Bar_*", "*Ingot*", "*Alloy*" };
        public static readonly string[] NotBarPatterns = { "*Barley*", "*Barrel*", "*Bark*", "*Bomb*", "*Barber*", "*Bard*" };
        public static bool IsBar(string sectionId, string prefab)
            => (sectionId == MetalSection || Loose(sectionId)) && !string.IsNullOrEmpty(prefab) && !Any(NotBarPatterns, prefab) && Any(BarPatterns, prefab);

        // Family shelves (FamilyShelf): small loose things of one family, four kinds a level, each in a vessel. SECTION decides; the
        // trinket tray leaves out saddles and backpacks by name (they are big, and the shelf keeps them as one-offs).
        public static readonly string[] TubSections = { "apothecary", "glowing" };
        public const string UtilitySection = "utility";
        public static readonly string[] NotTrayPatterns = { "*Saddle*", "*backpack*" };
        public static bool IsTub(string sectionId, string prefab) => !string.IsNullOrEmpty(prefab) && sectionId != null && Array.IndexOf(TubSections, sectionId) >= 0;
        public static bool IsTrinket(string sectionId, string prefab) => sectionId == UtilitySection && !string.IsNullOrEmpty(prefab) && !Any(NotTrayPatterns, prefab);

        // FOOD in a household's vessels (FamilyShelf): the food SECTIONS decide, then a name pattern. Meat and fish not cooked, and any
        // sausage, hang from a rail; cooked meat and fish and the meals lie on a board; the pantry (flour, spices, dough) sits in a tub
        // (a basket). Null = not food. Bombs and one-offs never reach this (their sections are not food).
        public static readonly string[] FoodSections = { "meals", "meat", "fish", "pantry" };
        public static readonly string[] HungFoodPatterns = { "*Sausage*" };
        public static readonly string[] CookedPatterns = { "*Cooked*", "*Roast*", "*Grilled*", "*Smoked*", "*Dried*" };
        public static string FoodVessel(string sectionId, string prefab)
        {
            if (string.IsNullOrEmpty(prefab) || sectionId == null || Array.IndexOf(FoodSections, sectionId) < 0) return null;
            if (sectionId == "pantry") return CabinetFamilies.TubShelf;
            if (Any(HungFoodPatterns, prefab)) return CabinetFamilies.FoodHooks;
            if ((sectionId == "meat" || sectionId == "fish") && !Any(CookedPatterns, prefab)) return CabinetFamilies.FoodHooks;
            return CabinetFamilies.FoodBoard;
        }
        // Arrows and bolts stand in a quiver tub: the ammo SECTION decides (any modded arrow falls in); bombs are their own section.
        public const string AmmoSection = "ammo";
        public static bool IsArrow(string sectionId, string prefab) => sectionId == AmmoSection && !string.IsNullOrEmpty(prefab);

        public static bool IsScroll(string sectionId, string prefab)
            => Loose(sectionId) && !string.IsNullOrEmpty(prefab) && !Any(NotScrollPatterns, prefab) && Any(ScrollPatterns, prefab);
    }

    // The scroll rack: the bay's levels split into Holes pigeonholes along the run, a back panel and full-height dividers between the
    // holes (vanilla wood_floor panels), each hole holding ROLLS: round log parts laid ACROSS the run, the roll ends to the room,
    // stacked two side by side then up. The rolls are furniture parts, not the item's model: most scroll-like kinds share one
    // lump model, which reads as a stone, not a scroll.
    public static class ScrollRack
    {
        public const int Holes = 4;                 // pigeonholes a level (0.25 m each in a 1 m bay)
        public const int StacksPerHole = 24;        // a hole stands for this many stacks at density 1 (many kinds per rack)
        public const int RollMin = 2, RollMax = 6, RollStep = 3;
        public const float RollD = 0.06f;           // a roll's thickness
        public const float BackClear = 0.15f;       // the back of a hole left free (back panel, posts)
        public const float FrontClear = 0.02f;
        public const string RollPart = "wood_pole_log";
        public const float TagSize = 0.08f;          // the kind's picture tag on the board edge above the hole

        // Rolls shown for `stacks` stacks in a hole: 2, one more per RollStep stacks, never above RollMax; 0 only when empty.
        public static int Rolls(int stacks) => stacks <= 0 ? 0 : Math.Max(RollMin, Math.Min(RollMax, RollMin + stacks / RollStep));

        // Stable 32-bit FNV-1a over a string and two ints: the same on every client and every run (never string.GetHashCode).
        public static uint Seed(string key, int a, int b)
        {
            uint h = 2166136261;
            if (key != null) foreach (char ch in key) { h ^= ch; h *= 16777619; }
            h ^= (uint)a; h *= 16777619; h ^= (uint)b; h *= 16777619;
            return h;
        }
        // A number in [-1, 1] from the seed and a channel.
        public static float Jit(uint seed, int ch) { uint x = seed ^ (uint)(ch * 0x9E3779B1); x ^= x >> 15; x *= 0x2C1B3C6D; x ^= x >> 12; return (x & 0xFFFF) / 32767.5f - 1f; }

        // Rolls a hole shows: Rolls(stacks) nudged by one up or down from the seed (never under RollMin, never over RollMax), so two
        // holes with the same stock do not look the same and the rack is not a grid of equal piles.
        public static int RollsVaried(int stacks, uint seed)
        {
            int n = Rolls(stacks);
            if (n <= 0) return 0;
            float j = Jit(seed, 7);
            int d = j > 0.45f ? 1 : j < -0.45f ? -1 : 0;
            return Math.Max(RollMin, Math.Min(RollMax, n + d));
        }

        // PARCHMENT. A roll is drawn as a matt, warm round rod: the engine's built-in cylinder mesh with ONE material shared by every roll,
        // made once: a copy of the shelf board's own material (RollShaderFrom: the shader the boards around the rolls are lit with), every
        // texture slot cleared, no emission, no gloss, and as its albedo a RampRows x 1 texture made in code: the parchment colour
        // ParchR/G/B with the two end rows EndDark darker (the cylinder's side runs its texture's v along its length, so a roll's ends
        // are a little darker). No item's material is borrowed (an item's atlas drew stripes and its shader glowed). The log part only
        // when the board piece is not in the game.
        public const string RollShaderFrom = Layout.FallbackRoof;
        public const float ParchR = 0.80f, ParchG = 0.70f, ParchB = 0.50f, EndDark = 0.72f;
        public const int RampRows = 8;
        // The ramp's rows, end to end: (r, g, b) a row; rows 0 and RampRows-1 darker by EndDark.
        public static float[][] Ramp()
        {
            var L = new float[RampRows][];
            for (int i = 0; i < RampRows; i++)
            {
                float k = i == 0 || i == RampRows - 1 ? EndDark : 1f;
                L[i] = new[] { ParchR * k, ParchG * k, ParchB * k };
            }
            return L;
        }
        public const float LenMin = 0.72f;      // a roll is 0.72-1.00 of the hole's usable depth (seeded)
        public const float ThickMin = 0.80f;    // and 0.80-1.00 of RollD thick
        public const float MaxSkew = 5f;        // turned within +-5 degrees of square across the run

        // The rolls of one hole, relative to the hole's centre (the hole box sx x sy x sz, its floor at -sy/2); `faceYaw` = the slot's
        // facing (0 = +z is the room side). Each roll: a rod pitched 90 degrees so its length (its own y) runs across the run, stacked two
        // side by side then up; its length, thickness, skew and how far its end stands back are seeded per roll.
        public static List<PartBox> RollParts(int n, float sx, float sy, float sz, float faceYaw, uint seed)
        {
            var L = new List<PartBox>();
            if (n <= 0 || sx <= 0f || sy <= 0f || sz <= 0f) return L;
            n = Math.Min(RollMax, n);
            bool alongX = CabinetArrange.RunAlongX(faceYaw);
            double r = faceYaw * Math.PI / 180.0;
            float f = alongX ? (float)Math.Round(Math.Cos(r)) : (float)Math.Round(Math.Sin(r));   // the room side along the across axis
            float width = alongX ? sx : sz, depth = alongX ? sz : sx;
            float d = Math.Min(RollD, width * 0.9f / 2f);
            float full = Math.Max(d, depth - BackClear - FrontClear - 0.02f);
            for (int k = 0; k < n; k++)
            {
                int col = k % 2, row = k / 2;
                float t = d * (ThickMin + (1f - ThickMin) * (0.5f + 0.5f * Jit(seed, 60 + k)));
                float len = full * (LenMin + (1f - LenMin) * (0.5f + 0.5f * Jit(seed, 70 + k)));
                float skew = MaxSkew * Jit(seed, 80 + k);
                float along = (col - 0.5f) * d * 1.05f;
                // The bottom row lies on the floor; the rows above sit on the full roll pitch, so a thinner roll never sinks into one below.
                float up = row == 0 ? -sy / 2f + t / 2f : -sy / 2f + d / 2f + row * d * 0.95f;
                float push = 0.01f * (1f + Jit(seed, k));                               // 0..0.02 m: the ends are not flush
                float across = f * (depth / 2f - FrontClear - push - len / 2f);
                var b = new PartBox { Name = RollPart, Fit = Fit.Beam, Sx = t, Sy = len, Sz = t, Pitch = 90f, Cy = up };
                if (alongX) { b.Cx = along; b.Cz = across; b.Yaw = skew; }
                else { b.Cx = across; b.Cz = along; b.Yaw = 90f + skew; }
                L.Add(b);
            }
            return L;
        }

        // The picture tag (legacy, unpinned): at the top of the hole's front plane, square to the room.
        public const float TagTilt = 8f;
        public static CopyBox Tag(float sx, float sy, float sz, float faceYaw)
        {
            bool alongX = CabinetArrange.RunAlongX(faceYaw);
            double r = faceYaw * Math.PI / 180.0;
            float f = alongX ? (float)Math.Round(Math.Cos(r)) : (float)Math.Round(Math.Sin(r));
            float w = alongX ? sx : sz;
            float s = Math.Min(TagSize, Math.Min(w * 0.8f, sy * 0.3f));
            float depth = alongX ? sz : sx;
            float a = f * (depth / 2f - 0.005f);
            return new CopyBox { Cx = alongX ? 0f : a, Cy = sy / 2f - s / 2f - 0.01f, Cz = alongX ? a : 0f, Sx = s, Sy = s, Sz = s, Yaw = SizeCap.CardYaw(faceYaw) };
        }

        // THE TAG ON WOOD. Each hole's picture tag hangs on a BACKING PLATE: a thin plank (PlateT thick, the tilted tag plus PlateMargin on
        // every side) whose top edge is against the underside of the board above the hole (a label board hung under the shelf edge), flat
        // in the hole's front plane, PlateIn behind the rack's front; the tag lies TagGap in front of the plate, centred on it, askew
        // within TagTilt degrees, so from the side it lies flush on wood and from behind the plate (and the rack's back) hides it. The plate
        // sits a seeded distance along the hole. `ceil` = the height of the board's underside above the hole's floor (CeilAbove).
        // Relative to the hole's centre (box sx x sy x sz, floor at -sy/2); the hole box is ShelfLayout.CellPlace's.
        public const float TagS = 0.07f, PlateT = 0.012f, PlateMargin = 0.012f, TagGap = 0.003f, PlateIn = 0.005f;
        // The underside of the board above a hole, from the hole's floor: the next level's board, or on the top level the rack's lid
        // (ScrollRackParts lays it inside the top slot, BoardT thick, under the top of the back panel).
        public static float CeilAbove(bool topLevel) => topLevel ? ShelfLayout.SlotH - ShelfLayout.BoardT : ShelfLayout.SlotH;
        // The tag square's half extent in its plane when tilted by up to TagTilt (s (cos + sin) / 2).
        public static float TagHalf(float s) => s * (float)(Math.Cos(TagTilt * Math.PI / 180.0) + Math.Sin(TagTilt * Math.PI / 180.0)) / 2f;
        public static (CopyBox tag, PartBox plate) TagOnPlate(float sx, float sy, float sz, float faceYaw, uint seed, float ceil)
        {
            bool alongX = CabinetArrange.RunAlongX(faceYaw);
            double r = faceYaw * Math.PI / 180.0;
            float f = alongX ? (float)Math.Round(Math.Cos(r)) : (float)Math.Round(Math.Sin(r));
            if (f == 0f) f = 1f;
            float w = alongX ? sx : sz, depth = alongX ? sz : sx;
            float s = Math.Min(TagS, w * 0.5f);
            float side = 2f * TagHalf(s) + 2f * PlateMargin;
            float top = -sy / 2f + ceil, cy = top - side / 2f;
            float room = Math.Max(0f, w / 2f - side / 2f - DividerClear);
            float along = room * 0.8f * Jit(seed, 91);
            float face = depth / 2f - PlateIn;                      // the plate's front face, from the hole's centre toward the room
            float pc = f * (face - PlateT / 2f), tc = f * (face + TagGap);
            var plate = new PartBox { Name = Layout.FallbackRoof, Fit = Fit.Panel, Cy = cy, Sy = side };
            if (alongX) { plate.Cx = along; plate.Cz = pc; plate.Sx = side; plate.Sz = PlateT; }
            else { plate.Cx = pc; plate.Cz = along; plate.Sx = PlateT; plate.Sz = side; }
            var tag = new CopyBox { Cx = alongX ? along : tc, Cy = cy, Cz = alongX ? tc : along, Sx = s, Sy = s, Sz = s, Yaw = SizeCap.CardYaw(faceYaw), Tilt = TagTilt * Jit(seed, 90) };
            return (tag, plate);
        }
        public const float DividerClear = 0.012f;   // half a divider plus a hair: the plate never reaches into a divider
    }
}

namespace StorageStructures.Logic
{
    // THE BAR PILE, as a smith keeps ingots: no beam lying over the bars. Each level of a pile bay has two thin battens along the run (a
    // low pallet, BattenH high, wood_floor planks) on its board; the bars lie on them in COURSES of two, the first course ACROSS the
    // battens (across the run), the next along the run, alternating, CourseH a course, so the pile grows with stock. Each bar a little
    // nudged and turned from the seed (ScrollRack.Seed / Jit), every bar inside its cell. Relative to the cell's centre; the cell box
    // sx x sy x sz has its floor (the level's board top) at -sy/2.
    public static class BarStack
    {
        public const float BattenH = 0.04f, BattenW = 0.06f, CourseH = 0.07f, Use = 0.85f, MaxTurn = 4f;
        public const string BattenPart = Layout.FallbackRoof;

        public static int Courses(int n) => (Math.Max(0, n) + 1) / 2;

        // The bars: n boxes (1..CabinetArrange.MaxCopies). Course c (from 0) = bars 2c and 2c+1. Even courses lie across the run (Yaw 90 on
        // the copy: the presenter adds it to the slot's facing, and ShownOrient lays the bar's long side along the turned run).
        public static List<CopyBox> Bars(int n, float sx, float sy, float sz, float faceYaw, uint seed) => Bars(n, sx, sy, sz, faceYaw, seed, BattenH);
        // `under` = the height of what the first course lies on above the cell's floor (the battens of the pile rack; 0 on a pallet's own deck).
        public static List<CopyBox> Bars(int n, float sx, float sy, float sz, float faceYaw, uint seed, float under)
        {
            var L = new List<CopyBox>();
            if (n <= 0 || sx <= 0f || sy <= 0f || sz <= 0f) return L;
            n = Math.Min(CabinetArrange.MaxCopies, n);
            bool ax = CabinetArrange.RunAlongX(faceYaw);
            float len = (ax ? sx : sz) * Use, dep = (ax ? sz : sx) * Use;
            float floor = -sy / 2f + under;
            for (int k = 0; k < n; k++)
            {
                int c = k / 2, side = k % 2;
                bool across = c % 2 == 0;
                float u = floor + c * CourseH + CourseH / 2f;
                // Across: two bars side by side ALONG the run, each the depth long. Along: two side by side ACROSS, each the run's length.
                float sa = across ? len / 2f : len, sc = across ? dep : dep / 2f;
                float a = across ? (side - 0.5f) * len / 2f : 0f, cc = across ? 0f : (side - 0.5f) * dep / 2f;
                // A seeded nudge (a quarter of the room left in the cell along each axis) and a small turn.
                float roomA = ((ax ? sx : sz) - sa) / 2f - Math.Abs(a), roomC = ((ax ? sz : sx) - sc) / 2f - Math.Abs(cc);
                a += 0.25f * Math.Max(0f, roomA) * ScrollRack.Jit(seed, 100 + k);
                cc += 0.25f * Math.Max(0f, roomC) * ScrollRack.Jit(seed, 110 + k);
                float yaw = (across ? 90f : 0f) + MaxTurn * ScrollRack.Jit(seed, 120 + k);
                L.Add(ax ? new CopyBox { Cx = a, Cy = u, Cz = cc, Sx = sa, Sy = CourseH, Sz = sc, Yaw = yaw }
                         : new CopyBox { Cx = cc, Cy = u, Cz = a, Sx = sc, Sy = CourseH, Sz = sa, Yaw = yaw });
            }
            return L;
        }

        // The top of the pile above the cell's floor for n bars.
        public static float Height(int n) => n <= 0 ? 0f : BattenH + Courses(Math.Min(CabinetArrange.MaxCopies, n)) * CourseH;
    }
}
