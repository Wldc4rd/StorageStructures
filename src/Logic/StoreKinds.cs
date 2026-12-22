// real-r1 step 2. HOW A KIND IS REALLY KEPT, as pure logic (no Unity; tests/RealTests.cs). 12/20: "Think about how
// kinds of items would actually be stored. For one example, berries would more likely be stored in a basket or produce crate."
// The class comes from the SECTION first (DefaultSections: produce, seeds) and then a NAME pattern (the section table's Wild.Match globs,
// case-insensitive), never from a list of item names, so a modded "PT_Snowberries" or "Carrot_Golden" falls in the right class:
// - Bunch: what a larder hangs from a peg in a bunch of several at natural size, tops to the peg: onions and garlic-like bulbs,
//   carrots and turnips, flax and barley sheaves, herbs. Only in the produce section.
// - Crate: small loose things that go in an open produce crate on a shelf, as a heap of several copies: every seeds-section kind
//   (seeds, acorns, cones) and every produce kind that is not a bunch (berries, mushrooms, eggs, any other vegetable).
// - Other: not produce or seeds; today's units.
// Mushrooms are NOT bunched: a string of mushrooms cannot be made to read as one without a look in a game, so they go in a crate.
using System;

namespace StorageStructures.Logic
{
    public enum StoreClass { Other, Crate, Bunch }

    public static class StoreKinds
    {
        public const string ProduceSection = "produce", SeedsSection = "seeds";
        public static readonly string[] BunchPatterns = { "Onion*", "*Garlic*", "Carrot*", "Turnip*", "Flax*", "Barley*", "*Herb*", "Thistle*", "Dandelion*", "*Leek*" };

        public static StoreClass Classify(string sectionId, string prefab)
        {
            if (sectionId == SeedsSection) return StoreClass.Crate;
            if (sectionId != ProduceSection) return StoreClass.Other;
            if (!string.IsNullOrEmpty(prefab))
                foreach (var p in BunchPatterns) if (Display.Wild.Match(p, prefab)) return StoreClass.Bunch;
            return StoreClass.Crate;
        }

        // real-r4 step 2: GEM-LIKE kinds of any section (a jeweller keeps them in a lined tray, several to a tray, never one slab a pace
        // on a board): by name pattern, so modded jewels fall in. Not the hall-room tokens ("Gemcutter" rooms share the Stone model and
        // are boxed), not ore, not a gem-studded weapon or armour piece (those sections never reach this: see CabinetFamilies.For).
        public static readonly string[] JewelPatterns = { "*Jewel*", "*Gem*", "*Crystal*" };
        public static readonly string[] NotJewelPatterns = { "*HallRoom*", "*Ore", "*Ore_*", "*Seed*" };
        public static bool IsJewel(string prefab)
        {
            if (string.IsNullOrEmpty(prefab)) return false;
            foreach (var p in NotJewelPatterns) if (Display.Wild.Match(p, prefab)) return false;
            foreach (var p in JewelPatterns) if (Display.Wild.Match(p, prefab)) return true;
            return false;
        }

        // Copies in a hung bunch: two for a few, one more per BunchStep units, never above BunchMax (a bunch is "several", never a
        // count a player could read; never one copy alone, which read as a giant single fruit in 0.9.3).
        // real-r2 step 4: a bunch kind with this many units or more has a BULK beyond the one bunch hung (18,000 barley is not a bunch):
        // the bulk is heaped in produce crates on the shelves as well. Under it the hook shows the whole kind, as round 1.
        public const long BulkMin = 500;
        public static bool HasBulk(long units) => units >= BulkMin;
        public const int BunchMin = 2, BunchMax = 6;
        public const long BunchStep = 200;
        public static int BunchCopies(long units)
        {
            long n = BunchMin + Math.Max(0L, units) / BunchStep;
            return (int)Math.Max(BunchMin, Math.Min(BunchMax, n));
        }
    }
}
