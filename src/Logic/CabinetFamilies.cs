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
        {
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
