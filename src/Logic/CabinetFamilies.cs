// Cabinets r1 step 3. OUR OWN data: which of our cabinet unit types draws a kind, by two routes.
// (1) Storehouse installed: the store title its accept lists give for the kind (CabinetMap over StorehouseAccepts rows) -> our unit
//     id, by the family table below. No store, or a title we do not know -> no cabinet (the kind keeps its section's own unit).
// (2) Storehouse absent: our own section id (DefaultSections) -> the same unit ids, when the section
//     route is on. Route off and an empty map = no cabinet for any kind = today's plan exactly (tests/CabinetPlanTests.cs).
// The titles are the only strings matched against the other mod; nothing else of it is used here.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public static class CabinetFamilies
    {
        public const string MetalRack = "metalrack", OreBin = "orebin", TimberCrib = "timbercrib", MeadRack = "meadrack",
            Larder = "larder", HideRack = "hiderack";
        // Weapon racks r1: our own weapon rack (no store of the other mod maps to it; see For).
        public const string WeaponRack = "weaponrack";
        // real-r1 step 2: our own open produce crate (berries, mushrooms, eggs, seeds, loose produce: StoreKinds.Crate). No store of
        // the other mod maps to it; with crates on it is chosen by the kind's class BEFORE any other route (see For).
        public const string ProduceCrate = "producecrate";
        // real-r1 step 2 (second kind built): a low open TRAY for coins, gold and gems (the valuables section): the same low crate look,
        // a heap of a few copies, instead of the ore bin's bunker heap. Chosen by the section before any other route when trays are on.
        public const string Tray = "tray";
        public const string ValuablesSection = "valuables";
        // The scroll rack (pigeonholes of rolls) for scrolls, maps, deeds and hall-room tokens (CombinedKinds.IsScroll).
        public const string ScrollRack = "scrollrack";
        // The armour peg rack (pieces hung in a row, three kinds a level) and the bar pile (bars lying in piles, two kinds a level).
        public const string ArmourRack = "armourrack", BarPile = "barpile";
        // Family shelves (FamilyShelf): four kinds a level, each in a tub, in a tray, or standing in a bottle crate.
        public const string TubShelf = "tubshelf", TrayShelf = "trayshelf", BottleShelf = "bottleshelf";
        // Food and arrows (FamilyShelf): cooked food on a board, meat and fish hung from a rail, arrows standing in a quiver tub.
        public const string FoodBoard = "foodboard", FoodHooks = "foodhooks", QuiverShelf = "quivershelf";
        // A cabinet id may carry a second choice after AltMark ("producecrate+tubshelf"): the planner takes whichever of the two needs
        // fewer bays (ties to the first), then the shelf. So a family of many small one-stack kinds sits in tubs four kinds a level
        // instead of loose on the shelf, while a few kinds of many stacks keep their wide crate (the storehouse look).
        public const char AltMark = '+';

        // The combined containers, chosen BEFORE every other route when their switch is on (flags in `on`); null = no combined
        // container for the kind, the other routes as before.
        public static string ForCombined(string prefab, string sectionId, Combined on)
        {
            if ((on & Combined.Scrolls) != 0 && CombinedKinds.IsScroll(sectionId, prefab)) return ScrollRack;
            if ((on & Combined.Armour) != 0 && CombinedKinds.IsArmour(sectionId, prefab)) return ArmourRack;
            if ((on & Combined.Bars) != 0 && CombinedKinds.IsBar(sectionId, prefab)) return BarPile;
            if ((on & Combined.Tubs) != 0 && CombinedKinds.IsTub(sectionId, prefab)) return TubShelf;
            if ((on & Combined.Trays) != 0 && CombinedKinds.IsTrinket(sectionId, prefab)) return TrayShelf;
            if ((on & Combined.Arrows) != 0 && CombinedKinds.IsArrow(sectionId, prefab)) return QuiverShelf;
            // Weapons stood and hung: shields lean on the weapon rack too (the shelf otherwise); the rack's own sections are unchanged.
            if ((on & Combined.Weapons) != 0 && WeaponPose.Classify(sectionId, prefab) == WeaponKind.Shield) return WeaponRack;
            return null;
        }

        // The second choice for a cabinet a kind already takes (null = none): seeds and loose produce may sit in tubs, meads and
        // potions in bottle crates, gems and coins in the shared tray shelf, each only with its switch on.
        public static string AltFor(string cabinet, Combined on)
        {
            if (cabinet == ProduceCrate && (on & Combined.Tubs) != 0) return TubShelf;
            if (cabinet == MeadRack && (on & Combined.Bottles) != 0) return BottleShelf;
            if (cabinet == Tray && (on & Combined.Trays) != 0) return TrayShelf;
            return null;
        }
        // With the kind: food that takes the larder may sit in its household vessel instead (CombinedKinds.FoodVessel), with Food on.
        public static string AltFor(string cabinet, Combined on, string sectionId, string prefab)
        {
            if (cabinet == Larder && (on & Combined.Food) != 0) return CombinedKinds.FoodVessel(sectionId, prefab);
            return AltFor(cabinet, on);
        }
        public static string WithAlt(string cabinet, Combined on, string sectionId, string prefab)
        {
            var alt = cabinet == null ? null : AltFor(cabinet, on, sectionId, prefab);
            return alt == null ? cabinet : cabinet + AltMark + alt;
        }
        // For a SMALL family the second choice comes FIRST when the first is a one-kind-a-level row of loose copies (the larder, the mead
        // rack): with few kinds the two need the same bays and the tie went to the row, drawn as one piece alone on a bare level.
        // Bulk keeps the first only (the planner drops the second choice for a family that is not small).
        public static bool AltFirst(string first) => first == Larder || first == MeadRack;
        public static string WithAlt(string cabinet, Combined on)
        {
            var alt = cabinet == null ? null : AltFor(cabinet, on);
            return alt == null ? cabinet : cabinet + AltMark + alt;
        }

        // Store title -> our unit id. Case-insensitive on the title; trimmed.
        static readonly string[][] byTitle =
        {
            new[] { "Metal Pallet", MetalRack }, new[] { "Metal Rack (tall)", MetalRack }, new[] { "Metal Rack (low)", MetalRack },
            new[] { "Metal Rack (tall, half)", MetalRack }, new[] { "Metal Rack (low, half)", MetalRack },
            new[] { "Ore Bin", OreBin }, new[] { "Coal & Stone Bunker", OreBin }, new[] { "Open Coal & Stone Bunker", OreBin },
            new[] { "Ossuary Bin", OreBin }, new[] { "Treasure Hoard", OreBin },
            new[] { "Timber Crib", TimberCrib },
            new[] { "Mead Rack", MeadRack },
            new[] { "Larder Hutch", Larder }, new[] { "Pantry Dresser", Larder }, new[] { "Produce Crates", Larder }, new[] { "Meat Rack", Larder },
            new[] { "Hide Rack", HideRack }, new[] { "Cloth Rack", HideRack },
        };

        // Section id -> our unit id (the route used without Storehouse, and for kinds no store takes).
        static readonly string[][] bySection =
        {
            new[] { "wood", TimberCrib }, new[] { "metal", MetalRack }, new[] { "ore", OreBin }, new[] { "stone", OreBin },
            new[] { "bones", OreBin }, new[] { "valuables", OreBin }, new[] { "meads", MeadRack }, new[] { "pantry", Larder },
            new[] { "produce", Larder }, new[] { "meals", Larder }, new[] { "meat", Larder }, new[] { "fish", Larder }, new[] { "hides", HideRack },
            // Weapon racks r1: one-handed weapons, the long and two-handed ones, bows and crossbows. Shields and tools stay on the shelf.
            new[] { "onehanded", WeaponRack }, new[] { "long", WeaponRack }, new[] { "bows", WeaponRack },
        };

        static readonly Dictionary<string, string> titles = Dict(byTitle, StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, string> sections = Dict(bySection, StringComparer.Ordinal);

        static Dictionary<string, string> Dict(string[][] rows, StringComparer cmp)
        {
            var d = new Dictionary<string, string>(cmp);
            foreach (var r in rows) d[r[0]] = r[1];
            return d;
        }

        // The store titles we draw, in table order: CabinetMap's preference (a store we can draw beats one we cannot).
        public static readonly List<string> Preference = Titles();
        static List<string> Titles() { var L = new List<string>(); foreach (var r in byTitle) L.Add(r[0]); return L; }

        public static string ForTitle(string title)
            => title != null && titles.TryGetValue(title.Trim(), out var id) ? id : null;

        public static string ForSection(string sectionId)
            => sectionId != null && sections.TryGetValue(sectionId, out var id) ? id : null;

        // The cabinet unit for one kind. With Storehouse's lists (`lists` true: its map has at least one store) the lists decide: the
        // kind's store's family, or null when it has a store we do not draw. A kind with NO store gets null too, with one exception
        // (weapon racks r1): when its section's own route is the weapon rack (and the section route is on), it takes the rack, because
        // the other mod's weapon stores have empty accept lists (it takes weapons by a code rule we do not reproduce), so no weapon
        // ever has a store by its lists. Every other kind with no store: null, as before. Without lists, and with the section route
        // on, its section's family. Otherwise null: no cabinet, the section's own unit as today (the generic shelf for most).
        public static string For(string prefab, string sectionId, Func<string, string> storeOf, bool lists, bool sectionRoute)
            => For(prefab, sectionId, storeOf, lists, sectionRoute, false);

        // real-r1 step 2: `crates` on = a Crate-class kind (StoreKinds.Classify: every seeds kind, and produce that is not a bunch)
        // takes the produce crate whatever the other routes say; everything else as before. Off = exactly the rule above.
        public static string For(string prefab, string sectionId, Func<string, string> storeOf, bool lists, bool sectionRoute, bool crates)
            => For(prefab, sectionId, storeOf, lists, sectionRoute, crates, false);

        public static string For(string prefab, string sectionId, Func<string, string> storeOf, bool lists, bool sectionRoute, bool crates, bool trays)
            => For(prefab, sectionId, storeOf, lists, sectionRoute, crates, trays, false);

        // real-r2 step 4: `bunchCrates` = [Display] Produce bulk in crates: a Bunch-class kind's BULK (what no hook took: the hooks hang
        // one bunch per kind, the rest of 18,000 barley sat in larder rows) is heaped in produce crates too; off = the larder as round 1.
        public static string For(string prefab, string sectionId, Func<string, string> storeOf, bool lists, bool sectionRoute, bool crates, bool trays, bool bunchCrates)
            => For(prefab, sectionId, storeOf, lists, sectionRoute, crates, trays, bunchCrates, false);

        // real-r4 step 2: `jewels` = [Display] Jewels in trays (needs Gem trays): a gem-like kind of ANY section (StoreKinds.IsJewel: modded
        // jewels, uncut gems, crystals) is kept in the low tray with a few small copies, as the valuables are, instead of one copy per shelf
        // cell (seen in a client as rows of single gems lying on a rack's top board, one a pace). Off = exactly the rule above.
        public static string For(string prefab, string sectionId, Func<string, string> storeOf, bool lists, bool sectionRoute, bool crates, bool trays, bool bunchCrates, bool jewels)
        {
            var cls = crates ? StoreKinds.Classify(sectionId, prefab) : StoreClass.Other;
            if (crates && cls == StoreClass.Crate) return ProduceCrate;
            if (crates && bunchCrates && cls == StoreClass.Bunch) return ProduceCrate;
            if (trays && sectionId == ValuablesSection) return Tray;
            if (trays && jewels && StoreKinds.IsJewel(prefab)) return Tray;
            if (lists)
            {
                string store = null;
                try { store = storeOf != null && !string.IsNullOrEmpty(prefab) ? storeOf(prefab) : null; } catch { store = null; }
                if (store == null && sectionRoute && ForSection(sectionId) == WeaponRack) return WeaponRack;
                return ForTitle(store);
            }
            return sectionRoute ? ForSection(sectionId) : null;
        }
    }
}
