// step 2b. Every move between the player and a building, through the vanilla Inventory of the building's Container
// (the author's choice 4), so saving, ownership and other mods see a chest. A batch of moves sets Container.m_loading (private, game
// code: OnContainerChanged skips Save while it is set) and saves once at the end, instead of re-serialising 2,400 stacks per stack.
// No slot is ever rewritten for ordering: items go where the vanilla AddItem puts them.
using System;
using System.Collections.Generic;
using StorageStructures.Logic;

namespace StorageStructures
{
    public static class Transfer
    {
        public const string PinsKey = Names.PlayerPins;   // Player.m_customData: saved in the player's own profile (game code, Player save)

        // Run `work` as one change: one Save of the container at the end. Owner only (the window is open only for the owner).
        public static void Batch(Container c, Action work)
        {
            // safe-r1: nothing moves while the building's contents are not loaded (the guard logs and tells the player).
            if (!WriteGuardHooks.MayChange(c)) return;
            bool was = Dev.Loading(c);
            Dev.Loading(c) = true;
            try { work(); }
            finally { Dev.Loading(c) = was; }
            if (!was && c.IsOwner()) Dev.ContainerSave.Invoke(c, null);
        }

        // Add `amount` of `item` (a stack in `from`) to `to`, through a clone, and remove from `from` exactly what `to` took.
        // Inventory.AddItem (game code) merges a stackable unit by unit into free stacks and only then needs an empty slot; if that
        // last step fails it returns false although part of the clone was already merged, leaving clone.m_stack = the part NOT added.
        // So the amount to remove is amount - clone.m_stack on failure, never 0 (that would duplicate items) and never all.
        public static int Move(Inventory from, Inventory to, ItemDrop.ItemData item, int amount)
        {
            if (item == null || !from.ContainsItem(item) || amount <= 0) return 0;
            amount = Math.Min(amount, item.m_stack);
            var copy = item.Clone();
            copy.m_stack = amount;
            if (!to.CanAddItem(copy)) return 0;   // free stack space + empty slots (Inventory.CanAddItem, game code)
            bool ok = to.AddItem(copy);
            int added = ok ? amount : amount - copy.m_stack;
            if (added > 0) from.RemoveItem(item, added);
            return added;
        }

        // 0.5.0 (COMPAT.md C2): a deposit INTO one of our buildings. When the game's merge (name, quality, world level) could land this
        // item on a stack with other custom data, crafter, variant or durability, the item is placed by us instead: merged only into
        // stacks with an equal ItemKeys key, then into empty cells, each through the public Inventory.MoveItemToThis(from, item,
        // amount, x, y), which moves exactly what it placed and takes it from `from` (game code). Otherwise the game's path, as before.
        // `partial` = move what fits (deposit all); else all or nothing (like Move). Returns the amount moved.
        public static int Deposit(Inventory from, Inventory to, ItemDrop.ItemData item, int amount, bool partial)
        {
            if (item == null || !from.ContainsItem(item) || amount <= 0) return 0;
            amount = Math.Min(amount, item.m_stack);
            int max = item.m_shared.m_maxStackSize;
            var key = ItemKeys.Of(item);
            var held = new List<Held>();
            var used = new List<Cell>();
            foreach (var it in to.GetAllItems())
            {
                used.Add(new Cell(it.m_gridPos.x, it.m_gridPos.y));
                held.Add(new Held { X = it.m_gridPos.x, Y = it.m_gridPos.y, Stack = it.m_stack, Max = it.m_shared.m_maxStackSize, Key = ItemKeys.Of(it) });
            }
            if (!StackPlan.GameMergeWouldLose(held, key, max))
            {
                // The game's path. Whole stack with `partial`: vanilla MoveItemToThis (adds what fits, removes the item only if all of it
                // went in; a partly merged item keeps the rest, game code). Anything else: Move (all or nothing).
                if (!partial || amount < item.m_stack) return Move(from, to, item, amount);
                int before = item.m_stack;
                to.MoveItemToThis(from, item);
                return from.ContainsItem(item) ? before - item.m_stack : before;
            }
            var free = StackPlan.EmptyCells(used, to.GetWidth(), to.GetHeight());
            int room = StackPlan.Room(held, key, max, free.Count);
            if (room < amount) { if (!partial) return 0; amount = room; }
            int start = item.m_stack, left = amount;
            foreach (var s in StackPlan.Merges(held, key, amount, max))
            {
                if (left <= 0) break;
                to.MoveItemToThis(from, item, Math.Min(left, s.Amount), s.X, s.Y);
                left = amount - (start - item.m_stack);
            }
            foreach (var c in free)
            {
                if (left <= 0 || item.m_stack <= 0) break;
                to.MoveItemToThis(from, item, Math.Min(left, Math.Max(1, max)), c.X, c.Y);
                left = amount - (start - item.m_stack);
            }
            return start - item.m_stack;
        }

        public static string KeyOf(ItemDrop.ItemData it) => it.m_dropPrefab ? it.m_dropPrefab.name : "?" + it.m_shared.m_name;

        // Move `amount` of one stored stack to the player. Moves nothing when the player has no room for all of it.
        public static int TakeStack(Container c, Player p, ItemDrop.ItemData stored, int amount) => Move(c.GetInventory(), p.GetInventory(), stored, amount);

        // Take up to `want` of a group, best quality first (StoreView.TakePlan). Returns what moved.
        public static long TakeGroup(Container c, Player p, GroupInfo g, long want)
        {
            long moved = 0;
            Batch(c, () =>
            {
                foreach (var (s, n) in StoreView.TakePlan(g, want))
                {
                    int got = TakeStack(c, p, (ItemDrop.ItemData)s.Ref, n);
                    moved += got;
                    if (got < n) break;   // player full
                }
            });
            return moved;
        }

        // 0.8.5: a stack in a slot the player's inventory mod keeps out of chest transfers (equipment, quick, quiver, trinket cells).
        public static bool IsReserved(Player p, ItemDrop.ItemData it)
            => DepositRules.Reserved(it.m_gridPos.y, Compat.SeneaL.Keeps(p.GetInventory(), it), Compat.SeneaL.KeepExtraRows);

        public static List<PlayerStack> PlayerStacks(Player p)
        {
            var list = new List<PlayerStack>();
            foreach (var it in p.GetInventory().GetAllItems())
                list.Add(new PlayerStack { Key = KeyOf(it), Row = it.m_gridPos.y, Equipped = p.IsItemEquiped(it), Quest = it.m_shared.m_questItem, Reserved = IsReserved(p, it), Ref = it });
            return list;
        }

        public static HashSet<string> StoredKinds(Container c)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var it in c.GetInventory().GetAllItems()) set.Add(KeyOf(it));
            return set;
        }

        // Deposit every allowed stack (DepositRules). Vanilla MoveItemToThis: AddItem then remove from the player; what does not fit
        // stays with the player. Returns the number of whole stacks moved.
        public static int DepositMany(Container c, Player p, DepositMode mode)
        {
            var pins = Pins(p);
            var picked = DepositRules.Select(PlayerStacks(p), mode, StoredKinds(c), pins);
            int moved = 0;
            var store = c.GetInventory();
            var mine = p.GetInventory();
            Batch(c, () =>
            {
                foreach (var s in picked)
                {
                    var it = (ItemDrop.ItemData)s.Ref;
                    if (!mine.ContainsItem(it)) continue;
                    Deposit(mine, store, it, it.m_stack, partial: true);
                    if (!mine.ContainsItem(it)) moved++;
                }
            });
            return moved;
        }

        // Deposit one item of a kind from the player's inventory (the "+1" on a row). Never from an equipped, quest or reserved-slot stack.
        public static bool DepositOne(Container c, Player p, string key)
        {
            foreach (var it in p.GetInventory().GetAllItems())
            {
                if (KeyOf(it) != key || p.IsItemEquiped(it) || it.m_shared.m_questItem || IsReserved(p, it)) continue;
                return Deposit(p.GetInventory(), c.GetInventory(), it, 1, partial: false) == 1;
            }
            return false;
        }

        // Deposit a given stack (the stack the player is holding), `amount` of it.
        public static int DepositStack(Container c, Player p, ItemDrop.ItemData it, int amount)
        {
            if (it == null || p.IsItemEquiped(it) || it.m_shared.m_questItem) return 0;
            return Deposit(p.GetInventory(), c.GetInventory(), it, amount, partial: false);
        }

        // Recycle r2: take one stored stack apart into the materials SeneaL Recycle says it gives (Compat/SeneaLRecycle.cs), inside the
        // SAME building, all or nothing, in one Batch on the owner (RecycleRules.Execute: remove first, add after, roll back on a short
        // add). The adds are the game's own AddItem path for a prefab (Inventory.AddItem(GameObject, int), game code: a clone with the
        // world level, merged into free stacks of the same name / quality / world level, then an empty cell). Returns null when done.
        public static string Recycle(Container c, ItemDrop.ItemData it, RecycleAsk a)
        {
            var inv = c.GetInventory();
            if (!c.IsOwner()) return "Close and reopen the building, then try again (you are not its current owner).";
            if (!inv.ContainsItem(it)) return "That item is no longer in the building.";
            int amount = RecycleRules.RemoveAmount(a);
            if (amount <= 0 || amount > it.m_stack) return "Nothing to recycle in that stack.";
            if (!RecycleRules.Fits(a.Gives, Room(inv, a.Gives), inv.GetEmptySlots(), amount == it.m_stack))
                return RecycleRules.NoRoom(a.Gives, Room(inv, a.Gives), inv.GetEmptySlots(), amount == it.m_stack);
            string result = null;
            Batch(c, () => result = RecycleRules.Execute(a.Gives, new RecycleOps(inv, it, amount)));
            if (result != null && result.StartsWith("ITEM LOST")) Plugin.Log.LogError($"Storage Structures: recycle of {it.m_shared.m_name} x{amount} in {c.m_name}: {result}");
            else if (result != null && (result.Contains("failed (") || result.EndsWith("See the log."))) Plugin.Log.LogWarning($"Storage Structures: recycle of {it.m_shared.m_name} x{amount} in {c.m_name} hit an exception from the store: {result}");
            return result;
        }

        // Free units on stacks the game would merge each material into (FindFreeStackItem: same name, quality and world level, game code).
        public static Dictionary<string, int> Room(Inventory inv, IList<Yield> gives)
        {
            var room = new Dictionary<string, int>(StringComparer.Ordinal);
            if (gives == null) return room;
            foreach (var g in gives)
            {
                var drop = g?.Ref as ItemDrop;
                if (drop == null || g.Name == null || room.ContainsKey(g.Name)) continue;
                int free = 0;
                foreach (var s in inv.GetAllItems())
                    if (s.m_shared.m_name == g.Name && s.m_quality == drop.m_itemData.m_quality && s.m_worldLevel == (byte)Game.m_worldLevel && s.m_stack < s.m_shared.m_maxStackSize)
                        free += s.m_shared.m_maxStackSize - s.m_stack;
                room[g.Name] = free;
            }
            return room;
        }

        sealed class RecycleOps : RecycleRules.IOps
        {
            readonly Inventory inv; readonly ItemDrop.ItemData it; readonly int amount;
            ItemDrop.ItemData copy; Vector2i cell;
            public RecycleOps(Inventory inv, ItemDrop.ItemData it, int amount) { this.inv = inv; this.it = it; this.amount = amount; }
            public bool RemoveItem()
            {
                copy = it.Clone(); copy.m_stack = amount; cell = it.m_gridPos;
                return inv.ContainsItem(it) && inv.RemoveItem(it, amount);
            }
            // Exactly what Inventory.AddItem(GameObject, int) does (game code), kept apart so the part NOT added is known on a failure.
            public int Add(Yield y, int n)
            {
                var drop = (ItemDrop)y.Ref;
                var data = drop.m_itemData.Clone();
                data.m_dropPrefab = drop.gameObject;
                data.m_stack = Math.Min(n, Math.Max(1, data.m_shared.m_maxStackSize));
                data.m_worldLevel = (byte)Game.m_worldLevel;
                int want = data.m_stack;
                if (!inv.CanAddItem(data)) return 0;
                return inv.AddItem(data) ? want : want - data.m_stack;
            }
            public void UndoAdd(Yield y, int n) => inv.RemoveItem(y.Name, n, ((ItemDrop)y.Ref).m_itemData.m_quality);
            // Back into its own cell when that is free (the whole stack left), else merged / any free cell (Inventory.AddItem, game code).
            public bool RestoreItem() => inv.GetItemAt(cell.x, cell.y) == null ? inv.AddItem(copy, cell) : inv.AddItem(copy);
        }

        public static HashSet<string> Pins(Player p)
        {
            if (!p) return new HashSet<string>();
            p.m_customData.TryGetValue(PinsKey, out var s);
            return DepositRules.ParsePins(s);
        }

        public static void TogglePin(Player p, string key)
        {
            var pins = Pins(p);
            if (!pins.Remove(key)) pins.Add(key);
            p.m_customData[PinsKey] = DepositRules.FormatPins(pins);
        }
    }
}
