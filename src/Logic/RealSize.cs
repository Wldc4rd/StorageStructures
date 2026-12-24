// REAL SIZE AND QUANTITY, as pure logic (no Unity; tests/R15Tests.cs). A game's ground model is made to be seen in grass: a cut gem measures 0.36 m, a hand's
// length and more, and was fitted into its tray at 0.10 to 0.16 m. In a tray a gem is a gem: GemLong at its longest, in every place it is shown in. What
// tells how much is there is then the NUMBER of them: Copies grows with the units a place stands for, one for one while they are few, then slower
// (every doubling adds as many), up to the place's cap. Neither ever draws a thing above its own model's size.
using System;

namespace StorageStructures.Logic
{
    public static class RealSize
    {
        public const float GemLong = 0.045f;    // 1 to 2 inches
        public const int GemCap = 32, GemFull = 500, ShelfGems = 12;
        // Stones by name beside StoreKinds' jewel patterns (never one of its exceptions: hall rooms, ore, seeds).
        public static readonly string[] StonePatterns = { "Ruby", "*_Ruby*", "Amber", "*Pearl*", "*Sapphire*", "*Emerald*", "*Topaz*", "*Amethyst*", "*Diamond*" };
        // A gem by name. A crystal counts only where gems are kept (a lump of crystal in the coal bunker is a lump).
        public static bool IsGem(string prefab, bool gemPlace)
        {
            if (string.IsNullOrEmpty(prefab)) return false;
            foreach (var p in StonePatterns) if (Display.Wild.Match(p, prefab)) return true;
            return StoreKinds.IsJewel(prefab) && (gemPlace || !Display.Wild.Match("*Crystal*", prefab));
        }
        public static bool GemPlace(string typeId) => typeId == StoreUnits.Casket || typeId == CabinetFamilies.Tray || typeId == CabinetFamilies.TrayShelf;

        // SMALL WORN VALUABLES, each sort at the size such a thing has in life (Keepsakes is the one table; KeepsakeCap the one question, asked by Scale for
        // every place: shelf, tray, board, peg, heap and table). A brooch is no pendant: one cap of a hand for all of them drew a brooch 15 cm across.
        // The sort comes from the game's own kinds first (their prefab names say nothing: "TrinketBronzeHealth" is the Heart of the Forest, a brooch), then
        // from a whole word of the name, then, for what sits in the trinket slot, from the model's shape (ByShape). Never a belt, a book or a bag.
        public const float HandLong = 0.18f;    // a player 1.8 m tall has a hand of about this length: a pendant or a necklace, its cord included
        public const float BroochLong = 0.06f, BraceletLong = 0.09f;
        public static readonly (float most, string[] kinds, string[] words)[] Keepsakes =
        {
            // The Heart of the Forest, the Iron Brooch, the Pulsating Earrings (a pair).
            (BroochLong, new[] { "TrinketBronzeHealth", "TrinketIronHealth", "TrinketCarapaceEitr" }, new[] { "Brooch", "Charm", "Earring", "Earrings", "Medal", "Medallion" }),
            // The Nimble Anklet, the Resounding Shackle.
            (BraceletLong, new[] { "TrinketIronStamina", "TrinketScaleStaminaDamage" }, new[] { "Bracelet", "Bangle", "Torc", "Anklet", "Shackle" }),
            // A finger ring that sits in the trinket slot (the Inspiration Rings).
            (WornUnits.RingSize, new[] { "ArmorInspirationTrinket*" }, new string[0]),
            // The Bronze Pendant; the Bracelets of the Brave, a pair side by side, each a bracelet's 9 cm.
            (HandLong, new[] { "TrinketBronzeStamina", "TrinketBlackDamageHealth" }, new[] { "Necklace", "Pendant", "Amulet", "Talisman", "Locket", "Bracelets", "Bangles" }),
        };
        public static readonly string[] NotKeepsakeWords = { "Belt", "Tome", "Book", "Bag", "Backpack", "Saddle", "Quiver", "Lantern", "Ward", "Trophy", "Hall" };
        static bool Word(string prefab, string[] any) { foreach (var w in StoreUnits.Words(prefab)) foreach (var x in any) if (string.Equals(w, x, StringComparison.OrdinalIgnoreCase)) return true; return false; }

        // A trinket whose name says nothing, by its model: FLAT (no thicker than a quarter of its length) and no longer than FlatLong it is a piece of metal
        // without a cord: a brooch. Longer, its cord lies spread out beside it: a pendant. Thick, its shape does not tell: a hand at most, as before.
        public const float FlatLong = 0.20f, FlatPart = 0.25f;
        public static float ByShape(float bx, float by, float bz)
        {
            float l = Math.Max(bx, Math.Max(by, bz)), t = Math.Min(bx, Math.Min(by, bz));
            return l <= FlatLong && t <= FlatPart * l ? BroochLong : HandLong;
        }
        // The longest a small worn valuable is drawn, anywhere; 0 = the kind is none.
        public static float KeepsakeCap(string prefab, string itemType, float bx, float by, float bz)
        {
            if (string.IsNullOrEmpty(prefab) || Word(prefab, NotKeepsakeWords)) return 0f;
            bool slot = itemType == "Trinket"; if (!slot && !Loose(itemType) && itemType != "Utility" && itemType != "Hands") return 0f;
            foreach (var k in Keepsakes) foreach (var p in k.kinds) if (Display.Wild.Match(p, prefab)) return k.most;
            foreach (var k in Keepsakes) if (Word(prefab, k.words)) return k.most;
            return slot || Word(prefab, new[] { "Trinket" }) ? ByShape(bx, by, bz) : 0f;
        }
        public static bool IsKeepsake(string prefab, string itemType) => KeepsakeCap(prefab, itemType, 1f, 1f, 1f) > 0f;
        static bool Loose(string itemType) => itemType == null || itemType == "Material" || itemType == "Misc" || itemType == "None";
        // COINS: the game's coin model is no single coin (0.32 x 0.11 x 0.36 m: not round, a third as thick as wide): a small pile. A handful, CoinPile long,
        // wherever it lies; the treasure coffer has it at that size by its own cap.
        public const float CoinPile = 0.10f;
        public static readonly string[] CoinNames = { "*Coin", "*Coins", "*Coin_*", "*Coins_*" };
        static bool IsCoins(string prefab) { foreach (var p in CoinNames) if (prefab != null && Display.Wild.Match(p, prefab)) return true; return false; }

        // SERVED DISHES: a bowl, a plate, a pie, a piece of cooked meat is one portion, DishLong across at its longest, at every place (IsDish is the one question,
        // asked by Scale). What counts: the game's own fact first (`meal`: eaten, and made by a recipe or on the fire; ItemLook.Meal), since many dishes have
        // names that say nothing ("VC_Rommegrot"); then, for what is eaten or a dish not yet cooked, a whole word of the name. Never a drink, a trophy or a bait.
        public const float DishLong = 0.20f;
        public static readonly string[] DishWords = { "Stew", "Stewpot", "Soup", "Broth", "Chowder", "Pottage", "Porridge", "Pie", "Cooked", "Unbaked", "Unfermented", "Uncured", "Baked", "Glazed", "Stuffed", "Chips", "Grilled", "Roasted", "Seared", "Skewer", "Wraps", "Salad",
            "Omelette", "Platter", "Feast", "Banquet", "Sausages", "Sauce", "Fondue", "Bread", "Pancake", "Cupcake", "Dessert", "Cookie", "Meal", "Offering" };
        // Raw dishes whose names hold no such word. "Uncooked" alone says nothing: the game's weapon blanks have it too ("AtgeirGoldUncooked").
        public static readonly string[] DishKinds = { "VC_Uncooked*", "MisthareSupremeUncooked" };
        public static readonly string[] NotDishWords = { "Mead", "Wine", "Potion", "Draught", "Bait", "Trophy", "Dough", "Spice", "Bomb", "Hall", "Token", "Scroll" }, FlourWords = { "Bone" };   // bone meal is a flour
        public static bool IsDish(string prefab, string itemType, bool meal)
            => !string.IsNullOrEmpty(prefab) && (itemType == "Consumable" || itemType == "Material") && !Word(prefab, NotDishWords) && (meal || Word(prefab, DishWords) && !Word(prefab, FlourWords) || Array.Exists(DishKinds, p => Display.Wild.Match(p, prefab)));
        public static float DishScale(string prefab, string itemType, bool meal, float bx, float by, float bz)
            => IsDish(prefab, itemType, meal) ? Math.Min(1f, DishLong / Math.Max(1e-4f, Math.Max(bx, Math.Max(by, bz)))) : 1f;

        // The most a copy may be scaled at a place: 1 for everything but a loose gem, a ring, a small worn valuable, coins and a served dish (a gem-named weapon or ring is worn, not kept in a tray).
        public static float Scale(string prefab, string itemType, string place, float bx, float by, float bz, bool meal = false)
        {
            float dish = DishScale(prefab, itemType, meal, bx, by, bz); if (dish < 1f) return dish;
            if (WornUnits.ClassOf(itemType, null, prefab) == WornClass.Ring) return WornUnits.RingScale(bx, by, bz);   // in the unsorted heap too
            float longest = Math.Max(1e-4f, Math.Max(bx, Math.Max(by, bz)));
            float keep = KeepsakeCap(prefab, itemType, bx, by, bz); if (keep > 0f) return Math.Min(1f, keep / longest);
            if (!Loose(itemType)) return 1f;
            if (IsCoins(prefab) && place != StoreUnits.Hoard + " cell") return Math.Min(1f, CoinPile / longest);
            string type = place != null && place.EndsWith(" cell", StringComparison.Ordinal) ? place.Substring(0, place.Length - 5) : place;
            if (!IsGem(prefab, GemPlace(type))) return 1f;
            return Math.Min(1f, GemLong / longest);
        }

        // THE SIZE OF A THING LYING LOOSE among the unsorted goods (table, floor pile, open crate): never larger than it is on the shelves. It is the size the
        // plain shelf draws it at (ShownOrient.AtPlace over a shelf place), and no larger than the unit it is sorted into allows (`place`: SizeCap's rule of
        // that unit), so nothing shrinks or grows when it is put away. What the shelves show at its own size does so here too: a thing worn or wielded (no
        // longer than on its rack or board, `wornLong`), and logs, which lie full length in their crib.
        // Seen in a game: a bowl of stew on the table 55 cm wide, the raw model, 14 to 35 cm on every shelf.
        public const float ShelfW = 0.5f * ShelfLayout.FillBox, ShelfD = 0.5f * ShelfLayout.FillBox, ShelfH = 0.9f * SectionCatalogue.GenericSlotH * ShelfLayout.FillBox;   // a place of the generic shelf, on the shallowest rack
        public static float LooseScale(string prefab, string itemType, string sectionId, string place, float bx, float by, float bz, float wornLong, bool cap, bool meal = false)
        {
            float own = Math.Min(Scale(prefab, itemType, null, bx, by, bz, meal), Scale(prefab, itemType, place, bx, by, bz, meal)), longest = Math.Max(1e-4f, Math.Max(bx, Math.Max(by, bz)));
            if (WornUnits.ClassOf(itemType, sectionId, prefab) != WornClass.None) return wornLong > 0f ? Math.Min(own, wornLong / longest) : own;
            if (place == CabinetFamilies.TimberCrib + " cell" || place == UnitTypes.Crib + " cell") return own;
            own = Math.Min(own, ShownOrient.AtPlace(bx, by, bz, ShelfW, ShelfH, ShelfD, 0f, UnitTypes.Shelf + " cell", cap).Scale);
            if (cap && place != null && SizeCap.TryRule(place, out var r))
            {
                // The unit's ceiling with the thing turned as it fits best there (an arrow stands in its barrel, a hide hangs): the longest side against the longest.
                float hi = Math.Max(r.Abs, r.AbsY), lo = r.AbsY > 0f ? Math.Min(r.Abs, r.AbsY) : r.Abs; var m = new[] { bx, by, bz }; Array.Sort(m);
                own = Math.Min(own, Math.Min(hi / Math.Max(1e-4f, m[2]), Math.Min((r.AbsY > r.Abs ? lo : hi) / Math.Max(1e-4f, m[1]), lo / Math.Max(1e-4f, m[0]))));
            }
            return own;
        }

        // How wide a heap of n small things of this size lies: a heap, not a layer over the whole tray.
        public static float Spread(int n, float x, float z, float room) => Math.Min(room, (float)Math.Sqrt(0.2 * Math.Max(1, n) * x * z) + Math.Max(x, z));

        // How many copies stand for `units` things in a place of at most `cap`, full at `full` units: one for one up to a third of the cap, then as many more
        // for every doubling. Never fewer for more, never more than there are.
        public static int Copies(long units, int cap, int full)
        {
            if (units <= 0 || cap <= 0) return 0;
            int even = Math.Max(1, cap / 3);
            if (units <= even) return (int)units;
            double k = Math.Log(units / (double)even) / Math.Log(Math.Max(2.0, full / (double)even));
            return (int)Math.Min(Math.Min(cap, units), even + (int)Math.Floor((cap - even) * k + 1e-6));
        }
    }
}
