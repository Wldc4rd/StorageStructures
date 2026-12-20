// 0.5.0 task B (COMPAT.md C2). Where one of OUR moves puts an item, as plain C# (checked in tests/).
// The game's Inventory.AddItem merges a stackable into the first free stack with the same name, quality and world level
// (FindFreeStackItem, game code) and drops the arriving item's custom data, crafter and cheat flag in the merge. Our moves pick
// the target themselves for deposits INTO our buildings (withdrawals into the player's inventory keep the game's AddItem: SeneaL
// UI, Path of Valheiman and slot mods steer the player's grid, e.g. SeneaL's FindEmptySlot prefix): merge only into stacks whose StackKey is equal (every field an item carries that a merge could lose),
// then empty cells top row first. Other mods' moves (quick stack, hold-E) still follow the game's or Path of Valheiman's rule.
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageStructures.Logic
{
    // The fields that must be equal for two stacks to become one. Durability counts only when the item uses it, in the saved
    // precision (ItemData.Save writes (int)(durability * 100), game code). pickedUp and equipped are per-stack state, not identity.
    public sealed class StackKey : IEquatable<StackKey>
    {
        public string Name;          // m_shared.m_name
        public string Prefab = "";   // m_dropPrefab name (two prefabs may share a display token)
        public int Quality, WorldLevel, Variant, Durability100 = -1;
        public long CrafterId;
        public string CrafterName = "";
        public bool Cheated;
        public string Custom = "";   // m_customData as "k=v" lines, ordinal key order (Canon)

        public static string Canon(IEnumerable<KeyValuePair<string, string>> data)
        {
            if (data == null) return "";
            return string.Join("\n", data.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key.Length + ":" + kv.Key + "=" + kv.Value));
        }

        public bool Equals(StackKey o) => o != null && Name == o.Name && (Prefab ?? "") == (o.Prefab ?? "") && Quality == o.Quality && WorldLevel == o.WorldLevel
            && Variant == o.Variant && Durability100 == o.Durability100 && CrafterId == o.CrafterId
            && (CrafterName ?? "") == (o.CrafterName ?? "") && Cheated == o.Cheated && (Custom ?? "") == (o.Custom ?? "");
        public override bool Equals(object o) => Equals(o as StackKey);
        public override int GetHashCode() => (Name ?? "").GetHashCode() ^ Quality * 31 ^ (Custom ?? "").GetHashCode();
    }

    public struct Cell { public int X, Y; public Cell(int x, int y) { X = x; Y = y; } }

    public sealed class Held             // one stack already in the target inventory
    {
        public int X, Y, Stack, Max;
        public StackKey Key;
    }

    public struct Step { public int X, Y, Amount; }

    public static class StackPlan
    {
        // Merge steps for `amount` of an item with key `key` into the stacks `held` of the target inventory: only into stacks with an
        // equal key and free room, in list order. What is left over goes to empty cells (EmptyCells), one max stack each, by the caller.
        public static List<Step> Merges(IList<Held> held, StackKey key, int amount, int max)
        {
            var steps = new List<Step>();
            if (amount <= 0 || key == null || max <= 1 || held == null) return steps;
            int left = amount;
            foreach (var h in held)
            {
                if (left <= 0) break;
                if (h == null || h.Key == null || !h.Key.Equals(key) || h.Stack >= h.Max) continue;
                int n = Math.Min(left, h.Max - h.Stack);
                steps.Add(new Step { X = h.X, Y = h.Y, Amount = n });
                left -= n;
            }
            return steps;
        }

        // Free cells of a width x height grid, rows top to bottom, each left to right (the game's top-first order).
        public static List<Cell> EmptyCells(IEnumerable<Cell> used, int width, int height)
        {
            var taken = new HashSet<int>();
            if (used != null) foreach (var c in used) if (c.X >= 0 && c.X < width && c.Y >= 0 && c.Y < height) taken.Add(c.Y * width + c.X);
            var free = new List<Cell>();
            for (int y = 0; y < height; y++) for (int x = 0; x < width; x++) if (!taken.Contains(y * width + x)) free.Add(new Cell(x, y));
            return free;
        }

        // True when the game's own merge (FindFreeStackItem: same name, quality and world level, room left) could put this item onto a
        // stack with a DIFFERENT key, losing fields. Only then do our moves place items themselves; otherwise the game's AddItem
        // runs unchanged (so other mods' hooks on it, e.g. a coin purse, still see our moves).
        public static bool GameMergeWouldLose(IList<Held> held, StackKey key, int max)
        {
            if (max <= 1 || held == null || key == null) return false;
            foreach (var h in held)
                if (h?.Key != null && h.Stack < h.Max && h.Key.Name == key.Name && h.Key.Quality == key.Quality
                    && h.Key.WorldLevel == key.WorldLevel && !h.Key.Equals(key)) return true;
            return false;
        }

        // How much of `amount` fits: merges into equal keys plus one max stack per free cell.
        public static int Room(IList<Held> held, StackKey key, int max, int freeCells)
        {
            long room = (long)Math.Max(0, freeCells) * Math.Max(1, max);
            if (max > 1 && held != null && key != null)
                foreach (var h in held) if (h?.Key != null && h.Key.Equals(key) && h.Stack < h.Max) room += h.Max - h.Stack;
            return (int)Math.Min(int.MaxValue, room);
        }
    }
}
