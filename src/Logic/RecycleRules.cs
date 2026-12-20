// recycle r2 (internal design note design-recycle-r1.md). The storage window's Recycle action as plain C# so tests reach it: whether
// the action is offered, the refusal order (SeneaL Recycle's own order, Logic.List / Blocked in its decompile), the group-row rule, the
// all-or-nothing fit check against a snapshot of the store, the remove-then-add sequence with rollback, and the confirm text.
// The RULES are SeneaL Recycle's: every input here (may this item be recycled, what it gives back) is that mod's own answer, read by
// reflection in src/Compat/SeneaLRecycle.cs. Nothing here invents a yield, a rate or a refusal of its own.
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageStructures.Logic
{
    // One material that comes back: SeneaL Recycle's Gains entry, as plain fields (Ref = the game's ItemDrop, never read here).
    public sealed class Yield
    {
        public string Name = "";   // m_shared.m_name (the game's merge key, with quality 1 and the current world level)
        public string Shown = "";  // localised name for the confirm text
        public int Amount, MaxStack = 1;
        public object Ref;
    }

    // Everything the decision needs, gathered by the bridge from the mod and the game. Plain so a test can build one.
    public sealed class RecycleAsk
    {
        public bool Offered;            // setting on, bridge bound, the mod's own On (client Enabled, server AllowRecycle, no other recycler)
        public string OffReason;        // the mod's Why() when not Offered (may be null)
        public bool Raw;                // the mod's Raw(): a material, trophy or stackable misc item; it never lists these
        public bool HasRecipe;          // an enabled recipe with an item and resources was found
        public bool Known, AllowUnknown;
        public string Blocked;          // the mod's Blocked() text (station, station level, magic) or null
        public int Batches, RecipeAmount = 1, Stack = 1;
        public bool Stackable;
        public List<Yield> Gives = new List<Yield>();
    }

    public static class RecycleRules
    {
        public const string Label = "Rcy", Hint = "Recycle: take this item apart into materials (SeneaL Recycle's rules; asks first).";

        // Shown at all only when all three hold: our setting, a working bridge, and the mod's own On.
        public static bool Offered(bool setting, bool bridgeBound, bool modOn) => setting && bridgeBound && modOn;

        // Why the item may not be recycled, in the mod's own order (Logic.List: raw, recipe, known; Blocked: station, level, magic;
        // then an empty yield). Null = allowed. Never allowed when not Offered.
        public static string Refusal(RecycleAsk a)
        {
            if (a == null) return "Recycling is not available.";
            if (!a.Offered) return string.IsNullOrEmpty(a.OffReason) ? "Recycling is not available." : a.OffReason;
            if (a.Raw) return "This is a raw material; it cannot be taken apart.";
            if (!a.HasRecipe) return "No recipe is known for this item.";
            if (!a.Known && !a.AllowUnknown) return "You do not know this item's recipe.";
            if (!string.IsNullOrEmpty(a.Blocked)) return a.Blocked;
            if (a.Gives == null || a.Gives.Count == 0 || a.Gives.All(g => g.Amount <= 0))
                return a.Batches <= 0 ? $"Needs at least {Math.Max(1, a.RecipeAmount)} in the stack." : "It would give nothing back at this rate.";
            return null;
        }

        // What leaves the store: the mod's own Take amount (Logic.Take): a stackable item loses whole recipe batches; anything else goes whole.
        public static int RemoveAmount(RecycleAsk a) => a.Stackable ? Math.Max(0, a.Batches) * Math.Max(1, a.RecipeAmount) : a.Stack;

        // A group row offers Recycle only when every stack would recycle identically: same quality, durability, rarity and amount.
        // Otherwise the group row has no action and the expanded stack rows do.
        public static bool GroupUniform(IList<StackInfo> stacks)
        {
            if (stacks == null || stacks.Count == 0) return false;
            var f = stacks[0];
            foreach (var s in stacks)
                if (s.Quality != f.Quality || s.DurabilityPct != f.DurabilityPct || s.Stack != f.Stack || (s.Rarity?.Text ?? "") != (f.Rarity?.Text ?? "")) return false;
            return true;
        }

        // All-or-nothing room check on a snapshot: `room[name]` = free units on stacks of that material already in the store (same name,
        // quality 1, world level: the game's FindFreeStackItem), `freeCells` = empty cells, `itemCellFreed` = the recycled stack leaves
        // the store whole (its cell becomes free). Each material merges first, the rest needs ceil(rest / max) empty cells.
        public static int CellsNeeded(IList<Yield> gives, IDictionary<string, int> room, bool itemCellFreed)
        {
            int cells = 0;
            if (gives == null) return 0;
            foreach (var g in gives)
            {
                if (g == null || g.Amount <= 0) continue;
                int have = room != null && room.TryGetValue(g.Name ?? "", out int r) ? Math.Max(0, r) : 0;
                int rest = Math.Max(0, g.Amount - have);
                int max = Math.Max(1, g.MaxStack);
                cells += (rest + max - 1) / max;
            }
            return Math.Max(0, cells - (itemCellFreed ? 1 : 0));
        }

        public static bool Fits(IList<Yield> gives, IDictionary<string, int> room, int freeCells, bool itemCellFreed)
            => CellsNeeded(gives, room, itemCellFreed) <= Math.Max(0, freeCells);

        public static string NoRoom(IList<Yield> gives, IDictionary<string, int> room, int freeCells, bool itemCellFreed)
            => $"Not enough room in this building for the materials ({CellsNeeded(gives, room, itemCellFreed)} free cell(s) needed, {Math.Max(0, freeCells)} free). Nothing was changed.";

        // What the bridge does to the store, in this order and no other (Execute). The item is removed FIRST; materials are added only
        // after that succeeded; any short add, or any exception from an add (the game's AddItem is patched by other mods), undoes every
        // add and puts the item back. Nothing is destroyed without its materials landing, and no material appears without the item gone.
        public interface IOps
        {
            bool RemoveItem();                 // the whole recycle amount; false = nothing changed
            int Add(Yield y, int amount);      // returns what landed
            void UndoAdd(Yield y, int amount); // take a landed amount back out
            bool RestoreItem();                // put the removed item back; false = it could not (logged by the caller)
        }

        // Null = done. A text = the reason, with the store as it was (or, after a failed restore, "ITEM LOST" in the text).
        public static string Execute(IList<Yield> gives, IOps ops)
        {
            if (ops == null) return "Recycling is not available.";
            if (gives == null || gives.Count == 0 || gives.All(g => g == null || g.Amount <= 0)) return "It would give nothing back at this rate.";
            try { if (!ops.RemoveItem()) return "The item could not be removed from the building; nothing was changed."; }
            catch (Exception e) { return $"Recycling failed ({e.GetType().Name}) while removing the item; whether it is still in the building is not known. See the log."; }
            var landed = new List<(Yield y, int n)>();
            foreach (var g in gives)
            {
                if (g == null || g.Amount <= 0) continue;
                int max = Math.Max(1, g.MaxStack), left = g.Amount;
                while (left > 0)
                {
                    int chunk = Math.Min(left, max);
                    int got;
                    try { got = ops.Add(g, chunk); }
                    catch (Exception e) { return Rollback(ops, landed, $"recycling failed ({e.GetType().Name})", g.Shown); }
                    if (got > 0) landed.Add((g, got));
                    if (got < chunk) return Rollback(ops, landed, $"the building had no room for {g.Shown}");
                    left -= got;
                }
            }
            return null;
        }

        // Undo every landed amount, each on its own (one undo throwing stops neither the other undos nor the restore), then put the item
        // back; a restore that throws counts as failed. `why` starts lower-case. "nothing was changed" is said only on a SHORT add (no
        // exception anywhere) with every undo run. `threwOn` = the material whose Add threw: that chunk is not in `landed` (the throw came
        // before landed.Add), yet a patch that throws AFTER the game placed the stack (a postfix) leaves it in the building, unknown to us
        // and never undone; so that path says the item is back but some of that material may be left, and never "nothing was changed".
        static string Rollback(IOps ops, List<(Yield y, int n)> landed, string why, string threwOn = null)
        {
            bool undoThrew = false;
            foreach (var (y, n) in landed) { try { ops.UndoAdd(y, n); } catch { undoThrew = true; } }
            bool back;
            try { back = ops.RestoreItem(); } catch { back = false; }
            if (!back) return $"ITEM LOST: {why} and the item could not be put back. See the log.";
            string lead = char.ToUpperInvariant(why[0]) + why.Substring(1);
            if (undoThrew) return $"{lead}; the item is back but some materials may be left in the building. See the log.";
            return threwOn != null ? $"{lead}; the item is back, but the step that failed may have left some {threwOn} in the building. See the log."
                                   : $"{lead}; nothing was changed.";
        }

        // The confirm box: what is destroyed (name, quality, amount), exactly what comes back, one line when an enchantment is lost.
        public static ConfirmBox Confirm(string name, int quality, int maxQuality, int amount, IList<Yield> gives, string rarityText)
        {
            string q = quality > 1 || maxQuality > 1 ? $" (quality {quality})" : "";
            string back = gives == null || gives.Count == 0 ? "nothing" : string.Join(", ", gives.Where(g => g != null && g.Amount > 0).Select(g => $"{g.Amount} {g.Shown}"));
            string body = $"Destroys {amount:N0} {name}{q}. You get back: {back}.";
            if (!string.IsNullOrEmpty(rarityText)) body += $" Its {rarityText} enchantment is lost.";
            return new ConfirmBox { Title = "Recycle this item?", Body = body, Yes = "Recycle", No = "Cancel" };
        }

        public static string Done(string name, int amount, IList<Yield> gives)
            => $"Recycled {amount:N0} {name} into {string.Join(", ", gives.Where(g => g != null && g.Amount > 0).Select(g => $"{g.Amount} {g.Shown}"))}.";
    }
}
