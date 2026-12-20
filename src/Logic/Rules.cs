// step 2b. The three sizes, their tier ranges, and the upgrade cost arithmetic, as plain C# (checked in tests/).
// Tiers are global indexes into the capacity ladder (Plugin.TierCapacity: 120/240/600/1,200/2,400 by default). Each size owns a
// range of them (the author's choice 1, 12/15): shed 0..1, storehouse 2..3, warehouse 4..4.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public enum Size { Shed = 0, Storehouse = 1, Warehouse = 2 }

    public static class Tiers
    {
        public const int Count = 5;
        static readonly int[] min = { 0, 2, 4 };
        static readonly int[] max = { 1, 3, 4 };

        public static int Min(Size s) => min[(int)s];
        public static int Max(Size s) => max[(int)s];

        // The tier a placed building runs at: what its ZDO says, raised to its size's first tier. Never lowered, even if the stored
        // value is above the size's range (a building is never made smaller by a rule change).
        public static int Effective(Size s, int stored) => Math.Max(Math.Max(0, stored), Min(s));

        public static bool CanUpgrade(Size s, int stored) => Effective(s, stored) < Max(s);

        public static int Next(Size s, int stored) => CanUpgrade(s, stored) ? Effective(s, stored) + 1 : Effective(s, stored);
    }

    public sealed class CostLine
    {
        public string Prefab;
        public int Amount;
        public override string ToString() => Prefab + ":" + Amount;
    }

    public static class Cost
    {
        // "Wood:120,Stone:20" -> lines. Blank -> free. Any malformed part is an error: the caller refuses the upgrade and says so,
        // rather than charging a guessed cost. The same prefab twice is summed.
        public static List<CostLine> Parse(string text, out string error)
        {
            error = null;
            var lines = new List<CostLine>();
            if (string.IsNullOrWhiteSpace(text)) return lines;
            foreach (var raw in text.Split(','))
            {
                var part = raw.Trim();
                if (part.Length == 0) continue;
                int colon = part.IndexOf(':');
                if (colon <= 0 || colon == part.Length - 1) { error = $"'{part}' is not Prefab:amount"; return null; }
                string name = part.Substring(0, colon).Trim();
                if (!int.TryParse(part.Substring(colon + 1).Trim(), out int n) || n <= 0) { error = $"'{part}' has no positive amount"; return null; }
                var same = lines.Find(l => l.Prefab == name);
                if (same != null) same.Amount += n; else lines.Add(new CostLine { Prefab = name, Amount = n });
            }
            return lines;
        }

        public sealed class Pay
        {
            public string Prefab;
            public int FromPlayer, FromStore, Missing;
        }

        // Who pays what: the player's own inventory first, then the stock in the building. Missing > 0 on any line = refuse.
        public static List<Pay> Plan(IEnumerable<CostLine> cost, Func<string, int> inPlayer, Func<string, int> inStore)
        {
            var plan = new List<Pay>();
            foreach (var c in cost)
            {
                int p = Math.Max(0, inPlayer(c.Prefab));
                int s = Math.Max(0, inStore(c.Prefab));
                int fromP = Math.Min(p, c.Amount);
                int fromS = Math.Min(s, c.Amount - fromP);
                plan.Add(new Pay { Prefab = c.Prefab, FromPlayer = fromP, FromStore = fromS, Missing = c.Amount - fromP - fromS });
            }
            return plan;
        }

        public static bool Affordable(List<Pay> plan) => plan != null && plan.TrueForAll(p => p.Missing == 0);
    }
}
