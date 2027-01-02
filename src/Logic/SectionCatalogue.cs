// Section units, step 2: the CATALOGUE of modular units a run's sections can be furnished as. Each unit covers a rectangle of
// whole sections (Wide x Tall, 1 m each), some only on the floor row, and is DRAWN by an existing unit type's furniture and
// arrangement (Draw: a UnitTypes id; no id of today is renamed) over a UNIT RUN: a rack the unit's width with its own base, level
// count, level pitch and slot height (UnitRun), so a dresser has one level on its top at 0.6 m and a metal rack three levels over
// two sections. Which unit a kind takes follows from the cabinet id the existing routes give it (CabinetFamilies: another mod's
// accept lists or our sections, the combined containers first), by SpecFor; kinds with no cabinet, and every kind past the room
// of its units, go to the generic shelf. Pure data, no Unity; tests/R11Tests.cs.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public sealed class UnitSpec
    {
        public string Id, Title;
        public string Draw;          // the UnitTypes id whose furniture and arrangement draw it
        public int Wide, Tall;       // footprint in sections
        public bool FloorOnly;       // must stand on the floor row (heavy, or stood on the floor)
        public bool WallOnly;        // only along the building's side walls, inside or outside (it stands out into the aisle)
        public int MaxRow = 99;      // the highest row its foot may stand on (a thing to be looked into stands at or under eye height)
        public int Levels;           // levels of the unit run
        public bool MayStandOn(Rack r, int row) => row <= (FloorOnly ? 0 : MaxRow) && (!WallOnly || r.Outside || r.Name == "left" || r.Name == "right");
        public float Lift;           // the first level's board above the unit's bottom (a dresser's top; 0 = the section's bottom)
        public float Pitch, SlotH;   // the unit run's level pitch and slot height
        public bool Outside => UnitTypes.Get(Draw).PreferOutside;
        public int CellsPerLevel => UnitTypes.Get(Draw).CellsPerLevel;
        public int Cells => Levels * CellsPerLevel * (UnitTypes.Get(Draw).Span > 0 ? 1 : Wide);                     // cells of one unit (a cell is per 1 m bay)
        public int StacksPerCell => UnitTypes.Get(Draw).StacksPerCell;
        public int Area => Wide * Tall;
    }

    public static class SectionCatalogue
    {
        public const string Generic = "genericshelf", Dresser = "dresser", MetalRack = "metalrack", WeaponStand = "weaponstand", ScrollRack = "scrollrack",
            TubStack = "tubstack", Larder = "larder", FoodBoard = "foodboard", MeatRail = "meatrail", TimberCrib = "timbercrib", OreBin = "orebin",
            ProduceCrate = "producecrate", TrayShelf = "trayshelf", Tray = "tray", Bottles = "bottles", Quivers = "quivers", HideRack = "hiderack", Pigeonholes = "pigeonholes";

        public const float GenericSlotH = 0.45f, GenericPitch = 0.5f;   // two boards a section
        public const float ThirdPitch = 1f / 3f, ThirdSlotH = 0.30f;     // three a section (tubs, trays, bottles, quivers)
        public const float DresserTop = 0.60f;                            // the dresser's top board above the floor of its section

        public static UnitSpec[] All { get; private set; } = new[]
        {
            new UnitSpec { Id = Generic,      Title = "Generic shelf",            Draw = UnitTypes.Shelf,               Wide = 1, Tall = 1, Levels = 2, Pitch = GenericPitch, SlotH = GenericSlotH },
            new UnitSpec { Id = Dresser,      Title = "Dresser",                  Draw = UnitTypes.Dresser,             Wide = 2, Tall = 1, Levels = 1, Lift = DresserTop, Pitch = 1f, SlotH = 1f - DresserTop - ShelfLayout.BoardT },
            new UnitSpec { Id = MetalRack,    Title = "Metal rack",               Draw = CabinetFamilies.BarPile,       Wide = 1, Tall = 2, Levels = 3, Pitch = 2f / 3f, SlotH = 0.60f },
            new UnitSpec { Id = WeaponStand,  Title = "Shield and weapon stand",  Draw = UnitTypes.WeaponStand,         Wide = 2, Tall = 2, FloorOnly = true, Levels = 1, Pitch = 2f, SlotH = 2f - ShelfLayout.BoardT },
            new UnitSpec { Id = ScrollRack,   Title = "Scroll rack",              Draw = CabinetFamilies.ScrollRack,    Wide = 1, Tall = 1, Levels = 2, Pitch = GenericPitch, SlotH = GenericSlotH },
            new UnitSpec { Id = TubStack,     Title = "Tub stack",                Draw = CabinetFamilies.TubShelf,      Wide = 1, Tall = 1, Levels = 3, Pitch = ThirdPitch, SlotH = ThirdSlotH },
            new UnitSpec { Id = Larder,       Title = "Larder",                   Draw = CabinetFamilies.Larder,        Wide = 1, Tall = 2, Levels = 4, Pitch = 0.5f, SlotH = GenericSlotH },
            new UnitSpec { Id = FoodBoard,    Title = "Food boards",              Draw = CabinetFamilies.FoodBoard,     Wide = 1, Tall = 1, Levels = 2, Pitch = GenericPitch, SlotH = GenericSlotH },
            new UnitSpec { Id = MeatRail,     Title = "Meat rail",                Draw = CabinetFamilies.FoodHooks,     Wide = 1, Tall = 1, Levels = 1, Pitch = 1f, SlotH = 1f - 2f * ShelfLayout.BoardT },
            new UnitSpec { Id = TimberCrib,   Title = "Timber crib",              Draw = CabinetFamilies.TimberCrib,    Wide = 2, Tall = 1, FloorOnly = true, Levels = 1, Pitch = 1f, SlotH = 1f - ShelfLayout.BoardT },
            new UnitSpec { Id = OreBin,       Title = "Ore bin",                  Draw = CabinetFamilies.OreBin,        Wide = 1, Tall = 1, FloorOnly = true, Levels = 1, Pitch = 1f, SlotH = 1f - ShelfLayout.BoardT },
            new UnitSpec { Id = ProduceCrate, Title = "Produce crates",           Draw = CabinetFamilies.ProduceCrate,  Wide = 1, Tall = 1, Levels = 2, Pitch = GenericPitch, SlotH = GenericSlotH },
            new UnitSpec { Id = TrayShelf,    Title = "Trinket trays",            Draw = CabinetFamilies.TrayShelf,     Wide = 1, Tall = 1, Levels = 3, Pitch = ThirdPitch, SlotH = ThirdSlotH },
            new UnitSpec { Id = Tray,         Title = "Tray",                     Draw = CabinetFamilies.Tray,          Wide = 1, Tall = 1, Levels = 2, Pitch = GenericPitch, SlotH = GenericSlotH },
            new UnitSpec { Id = Bottles,      Title = "Bottle crates",            Draw = CabinetFamilies.BottleShelf,   Wide = 1, Tall = 1, Levels = 3, Pitch = ThirdPitch, SlotH = ThirdSlotH },
            new UnitSpec { Id = Quivers,      Title = "Quiver tubs",              Draw = CabinetFamilies.QuiverShelf,   Wide = 1, Tall = 1, Levels = 2, Pitch = GenericPitch, SlotH = GenericSlotH },
            new UnitSpec { Id = HideRack,     Title = "Hide rack",                Draw = CabinetFamilies.HideRack,      Wide = 1, Tall = 2, Levels = 2, Pitch = 1f, SlotH = 1f - ShelfLayout.BoardT },
        };

        // Round 12: the units for the other mod's stores (StoreUnits.Specs), after the round-11 seventeen.
        public static readonly UnitSpec[] Round11 = All;
        static SectionCatalogue() { var L = new List<UnitSpec>(All); L.AddRange(StoreUnits.Specs); L.AddRange(WornUnits.Specs);
            L.Add(new UnitSpec { Id = Pigeonholes, Title = "Pigeonholes", Draw = UnitTypes.Pigeonhole, Wide = 1, Tall = 1, Levels = 3, Pitch = ThirdPitch, SlotH = ThirdSlotH }); All = L.ToArray(); }

        public static UnitSpec Get(string id) { foreach (var s in All) if (s.Id == id) return s; return All[0]; }

        // Cabinet id (UnitTypes id, as the routes give it) -> the spec that holds such kinds; null = the generic shelf.
        static readonly Dictionary<string, string> bySpec = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [CabinetFamilies.ArmourRack] = Dresser,
            [CabinetFamilies.MetalRack] = MetalRack, [CabinetFamilies.BarPile] = MetalRack,
            [CabinetFamilies.WeaponRack] = WeaponStand,
            [CabinetFamilies.ScrollRack] = ScrollRack,
            [CabinetFamilies.TubShelf] = TubStack,
            [CabinetFamilies.Larder] = Larder, [CabinetFamilies.FoodBoard] = FoodBoard, [CabinetFamilies.FoodHooks] = MeatRail,
            [CabinetFamilies.TimberCrib] = TimberCrib, [UnitTypes.Crib] = TimberCrib,
            [CabinetFamilies.OreBin] = OreBin, [UnitTypes.Bin] = OreBin,
            [CabinetFamilies.ProduceCrate] = ProduceCrate,
            [CabinetFamilies.TrayShelf] = TrayShelf, [CabinetFamilies.Tray] = Tray,
            [CabinetFamilies.BottleShelf] = Bottles, [CabinetFamilies.MeadRack] = Bottles,
            [CabinetFamilies.QuiverShelf] = Quivers,
            [CabinetFamilies.HideRack] = HideRack, [UnitTypes.Rail] = HideRack,
        };
        static bool Own(string id) { foreach (var s in StoreUnits.Specs) if (s.Id == id) return true; foreach (var s in WornUnits.Specs) if (s.Id == id) return true; return false; }

        // The spec for a cabinet id as the routes give it, which may carry a second choice ("producecrate+tubshelf"): a SMALL family
        // (FamilyShelf.Small over the group's kinds and stacks) takes the second (the vessel: tubs, bottles, boards), a bulk the first.
        // Null or unknown = the generic shelf.
        public static string SpecFor(string cabinetId, int kinds, int stacks)
        {
            if (string.IsNullOrEmpty(cabinetId)) return Generic;
            var ids = cabinetId.Split(CabinetFamilies.AltMark);
            string pick = ids.Length > 1 && FamilyShelf.Small(kinds, stacks) ? ids[1] : ids[0];
            if (Own(pick)) return pick;   // round 12: a storehouse-store unit is named by its own id (StoreUnits.Route)
            return bySpec.TryGetValue(pick, out var s) ? s : Generic;
        }

        // The unit run for a spec placed with its bottom-left section at `s` on run `r`: a rack over `Wide` sections of that run, from
        // the section's bottom (plus Lift) up, Levels levels at the spec's pitch and slot height; the run's facing and depth.
        public static Rack UnitRun(UnitSpec spec, Rack r, GridSection s)
        {
            float w = spec.Wide * SectionGrid.SectionW;
            float bottom = s.Cy - s.Sy / 2f;
            var u = new Rack { Name = spec.Id, FaceX = r.FaceX, FaceZ = r.FaceZ, Outside = r.Outside, Levels = spec.Levels, Pitch = spec.Pitch, SlotHeight = spec.SlotH, Base = bottom + spec.Lift, Lift = spec.Lift, Cols = spec.Wide * ShelfLayout.ColsPerBay };
            if (r.AlongZ)
            {
                // Columns count from Z1 downward (ShelfLayout.Places): the unit's first column is section s, so its Z1 is s's far edge.
                u.X0 = r.X0; u.X1 = r.X1; u.Z1 = s.Cz + s.Sz / 2f; u.Z0 = u.Z1 - w;
            }
            else { u.Z0 = r.Z0; u.Z1 = r.Z1; u.X0 = s.Cx - s.Sx / 2f; u.X1 = u.X0 + w; }
            return u;
        }

        // Where the goods of a cell may reach above its top board: the unit's own sections, never the one above (the unit run's top).
        public static float TopOf(UnitSpec spec, GridSection s) => s.Cy - s.Sy / 2f + spec.Tall * SectionGrid.SectionH;
    }
}
