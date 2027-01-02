// LIKE BESIDE LIKE ON THE PLAIN SHELVES, as pure logic (no Unity; tests/R26Tests.cs). What has no cabinet of its own stood on the plain shelves in the order of its prefab name: a hat, a crate,
// a fish, a mug, a map side by side, one of each. Here every kind has a SORT, and the sorts have one fixed order; the packer (SectionPacker.FillCells) fills the plain shelves by
// sort first and by name inside a sort. No unit, no cabinet and no place is added by it. What a thing is comes from the game's own item type, then our display section, then the words
// of its name (StoreUnits.Words: whole words); what nothing tells stands last, together.
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageStructures.Logic
{
    public static class GoodsSort
    {
        public static readonly string[] Order = { "headgear", "clothing", "worn trinkets", "weapons", "shields", "tools", "ammunition", "trophies", "idols", "papers and books", "keys and tokens", "drinks", "prepared food", "fish", "meat", "produce", "ingredients",
            "coins and gems", "metal", "ore", "stone", "wood", "hides and cloth", "bones", "creature parts", "resin and tar", "glowing things", "vessels", "other" };

        static readonly Dictionary<string, string> byType = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Helmet"] = "headgear", ["Chest"] = "clothing", ["Legs"] = "clothing", ["Shoulder"] = "clothing", ["Hands"] = "clothing", ["Utility"] = "worn trinkets", ["Trinket"] = "worn trinkets", ["Shield"] = "shields",
            ["OneHandedWeapon"] = "weapons", ["TwoHandedWeapon"] = "weapons", ["TwoHandedWeaponLeft"] = "weapons", ["Bow"] = "weapons", ["Attach_Atgeir"] = "weapons", ["Tool"] = "tools", ["Torch"] = "tools",
            ["Ammo"] = "ammunition", ["AmmoNonEquipable"] = "ammunition", ["Trophy"] = "trophies", ["Fish"] = "fish",
        };
        static readonly Dictionary<string, string> bySection = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["trophies"] = "trophies", ["bombs"] = "ammunition", ["ammo"] = "ammunition", ["bows"] = "weapons", ["long"] = "weapons", ["onehanded"] = "weapons", ["tools"] = "tools", ["shields"] = "shields", ["armour"] = "clothing",
            ["utility"] = "worn trinkets", ["pantry"] = "ingredients", ["meads"] = "drinks", ["fish"] = "fish", ["meat"] = "meat", ["meals"] = "prepared food", ["seeds"] = "produce", ["produce"] = "produce", ["valuables"] = "coins and gems",
            ["ore"] = "ore", ["metal"] = "metal", ["stone"] = "stone", ["wood"] = "wood", ["hides"] = "hides and cloth", ["apothecary"] = "creature parts", ["bones"] = "bones", ["goo"] = "resin and tar", ["glowing"] = "glowing things",
        };
        // Only for what the type and the section leave open (another mod's items, "materials", "other"). The first row that has one of the name's words decides.
        static readonly (string sort, string[] words)[] byWord =
        {
            ("papers and books", new[] { "Map", "Maps", "Scroll", "Page", "Pages", "Book", "Books", "Deed", "Parchment", "Letter", "Note", "Recipe", "Tome", "Paper" }),
            ("keys and tokens", new[] { "Key", "Keys", "Cryptkey", "Token", "Tokens", "Seal", "Ticket" }),
            ("idols", new[] { "Upgrader", "Totem", "Idol", "Effigy", "Figurine", "Statue" }),
            ("headgear", new[] { "Helmet", "Hat", "Hats", "Hood", "Crown", "Mask", "Headscarf", "Cap", "Visage" }),
            ("drinks", new[] { "Mead", "Potion", "Wine", "Ale", "Beer", "Juice", "Tea", "Tonic", "Elixir" }),
            ("prepared food", new[] { "Sushi", "Nigiri", "Maki", "Sashimi", "Onigiri", "Soup", "Stew", "Pie", "Bread", "Cake", "Pudding", "Shake", "Salad", "Sandwich", "Cooked", "Roast", "Roasted", "Grilled", "Smoked", "Fried", "Feast", "Porridge", "Ramen", "Bowl", "Jam", "Omelette", "Broth" }),
            ("fish", new[] { "Fish", "Salmon", "Tuna", "Herring", "Pike", "Perch", "Trout", "Crab", "Shrimp", "Squid" }), ("meat", new[] { "Meat", "Sausage", "Sausages", "Ham", "Bacon", "Steak" }),
            ("ingredients", new[] { "Flour", "Dough", "Spice", "Spices", "Milk", "Butter", "Salt", "Sugar", "Uncooked", "Unbaked", "Chopped" }),
            ("produce", new[] { "Seed", "Seeds", "Berry", "Berries", "Mushroom", "Egg", "Eggs", "Fruit", "Rice", "Corn", "Potato", "Cabbage", "Onion", "Carrot", "Turnip", "Apple" }),
            ("coins and gems", new[] { "Coin", "Coins", "Gem", "Gemstone", "Jewel", "Ruby", "Pearl", "Amber", "Diamond", "Emerald", "Sapphire", "Topaz", "Necklace" }),
            ("ore", new[] { "Ore", "Ores", "Scrap", "Scraps" }), ("metal", new[] { "Bar", "Ingot", "Alloy", "Nail", "Nails", "Chain", "Fitting", "Fittings" }), ("wood", new[] { "Wood", "Log", "Logs", "Timber", "Plank", "Bark" }),
            ("hides and cloth", new[] { "Hide", "Hides", "Pelt", "Leather", "Cloth", "Linen", "Silk", "Wool", "Thread" }), ("bones", new[] { "Bone", "Bones", "Skull", "Antler", "Ribcage" }),
            ("creature parts", new[] { "Fang", "Claw", "Horn", "Gland", "Heart", "Sinew", "Feather", "Feathers", "Bladder", "Paw", "Tooth", "Eye", "Bloodbag", "Blood", "Scale" }), ("resin and tar", new[] { "Resin", "Tar", "Sap", "Ooze" }),
            ("glowing things", new[] { "Core", "Ember", "Wisp", "Orb", "Essence", "Thunderstone", "Eitr", "Rune", "Runestone", "Shard" }), ("stone", new[] { "Stone", "Stones", "Rock", "Marble", "Coal" }),
            ("vessels", new[] { "Mug", "Cup", "Tankard", "Bottle", "Vial", "Pot", "Pan", "Cauldron", "Bowls", "Plate", "Jar" }),
        };

        public static string Of(string type, string sectionId, string prefab)
        {
            if (type != null && byType.TryGetValue(type, out var t)) return t;
            if (!string.IsNullOrEmpty(prefab) && CombinedKinds.IsScroll(sectionId, prefab)) return "papers and books";
            if (sectionId != null && bySection.TryGetValue(sectionId, out var s)) return s;
            var w = StoreUnits.Words(prefab);
            foreach (var (sort, words) in byWord) foreach (var x in words) if (w.Exists(y => string.Equals(x, y, StringComparison.OrdinalIgnoreCase))) return sort;
            return type == "Consumable" ? "prepared food" : "other";
        }
        public static int Rank(string sort) { int i = Array.IndexOf(Order, sort); return i < 0 ? Order.Length : i; }
        // What goes into pigeonholes first: small things. What is big by nature, or stands on a plain shelf as a crate with its picture (worn and wielded things), last.
        static readonly string[] big = { "trophies", "wood", "hides and cloth", "ammunition", "tools", "clothing", "headgear", "shields", "weapons" };
        public static int HoleRank(PackKind k) { string s = Of(k.Type, k.SectionId, k.Prefab); int b = Array.IndexOf(big, s); return k.Worn ? 200 : b >= 0 ? 100 + b : Rank(s); }
        public static int Rank(PackKind k) => Rank(Of(k.Type, k.SectionId, k.Prefab));

        // Places in the order a person walks along them: rack by rack (the first used first), from the lowest board up, along each board.
        public static List<(PlacedUnit u, int cell)> Along(List<(PlacedUnit u, int cell)> cells, int perLevel)
        {
            var first = new Dictionary<(int, bool), int>(); foreach (var (u, _) in cells) if (!first.ContainsKey((u.Run, u.Strip))) first[(u.Run, u.Strip)] = first.Count;
            return cells.OrderBy(x => first[(x.u.Run, x.u.Strip)]).ThenBy(x => x.u.Row).ThenBy(x => x.cell / perLevel).ThenBy(x => x.u.Col).ThenBy(x => x.cell % perLevel).ToList();
        }

        // Pairs of neighbours on one board (side by side along the rack, a metre's end and the next one's start among them) that both hold something, and those of two different sorts.
        public static (int pairs, int unlike) Neighbours(SectionPlan plan, Func<SectionCell, string> sortOf)
        {
            var at = new Dictionary<(int run, int row, bool strip, int level, int along), string>(); int per = UnitTypes.Get(SectionCatalogue.Get(SectionCatalogue.Generic).Draw).CellsPerLevel;
            foreach (var u in plan.Units) if (u.SpecId == SectionCatalogue.Generic) foreach (var c in u.Cells) if (!c.Patched) at[(u.Run, u.Row, u.Strip, c.Cell / per, u.Col * per + c.Cell % per)] = sortOf(c);
            int pairs = 0, unlike = 0;
            foreach (var kv in at) if (at.TryGetValue((kv.Key.run, kv.Key.row, kv.Key.strip, kv.Key.level, kv.Key.along + 1), out var o)) { pairs++; if (o != kv.Value) unlike++; }
            return (pairs, unlike);
        }
    }
}
