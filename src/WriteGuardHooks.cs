// The owner-side write guard, game side (rule: Logic/WriteGuard.cs). One WriteGuardState per building instance of ours.
//  - Container.Load (private, game code): marks the instance loaded when a load ran to its end, and remembers the `items` bytes it
//    read; a load that threw leaves it NOT loaded (the game's Load has no try/finally: the list may be partial).
//  - Container.Save (private, game code): the only place the game writes a container's `items`; every writer goes through it
//    (Container.OnContainerChanged after any inventory change, our Transfer.Batch, other mods). Refused = skipped: the world keeps
//    its bytes.
//  - Inventory adds (AddItem, three overloads) and CanAddItem on a building's inventory: refused before anything changes, so the
//    item stays with whoever offered it (every caller removes from the source only what the add accepted). Removes are refused by
//    the same rule (a take whose save would be refused would otherwise hand out items the world still holds).
// A refusal logs one Warning per building and reason per 30 s and shows the local player a centre message at most every 5 s.
using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using StorageStructures.Logic;
using UnityEngine;

namespace StorageStructures
{
    public static class WriteGuardHooks
    {
        static readonly ConditionalWeakTable<Container, WriteGuardState> states = new ConditionalWeakTable<Container, WriteGuardState>();
        static readonly ConditionalWeakTable<Inventory, Container> owners = new ConditionalWeakTable<Inventory, Container>();
        public static int Refused;   // count for the log

        public static WriteGuardState StateOf(Container c) => c ? states.GetValue(c, _ => new WriteGuardState()) : null;

        static Container BuildingOf(Inventory inv) => inv != null && owners.TryGetValue(inv, out var c) && c ? c : null;

        // Self-check, run at every load and every write of a building of ours: its inventory must be in the map, else every
        // inventory-side guard (adds, removes, moves, "no room") is silently off for it. Missing = its Awake hook did not run;
        // Replaced = another Inventory object was assigned after Awake (the game assigns m_inventory only in Container.Awake, our
        // code never does; another mod could). Either is logged as an ERROR once per building and repaired on the spot.
        public static void EnsureMapped(Container c)
        {
            var inv = c ? c.GetInventory() : null;
            if (inv == null) return;
            bool mapped = owners.TryGetValue(inv, out var mappedTo);
            var state = HookRules.MapCheck(mapped, mapped && ReferenceEquals(mappedTo, c));
            if (state == MapState.Ok) return;
            owners.Remove(inv);
            owners.Add(inv, c);
            var s = StateOf(c);
            if (s.MapRepaired) return;
            s.MapRepaired = true;
            var zdo = Warehouse.Zdo(c);
            Plugin.Log.LogError($"Storage Structures: the inventory of {Warehouse.SizeOf(c)} {(zdo != null ? Journal.IdOf(zdo.m_uid.UserID, zdo.m_uid.ID) : "?")} was "
                + (state == MapState.Missing ? "never registered with the write guard (its start-up hook did not run)" : "replaced after start-up (another mod assigned a new inventory)")
                + "; registered now. Until this moment the guards on adds, removes and moves were off for this building; the save guard was not.");
        }

        public static int MinRows(Container c)
        {
            var zdo = Warehouse.Zdo(c);
            int rows = Plugin.Rows(Warehouse.Tier(c));
            if (zdo != null) rows = Mathf.Max(rows, zdo.GetInt(Warehouse.RowsKey));
            return Mathf.Clamp(rows, 1, Plugin.MaxRows);
        }

        public static WriteFacts Facts(Container c)
        {
            var inv = c.GetInventory();
            var zdo = Warehouse.Zdo(c);
            return new WriteFacts
            {
                Stored = zdo?.GetByteArray(ZDOVars.s_items), MemoryStacks = inv?.NrOfItems() ?? 0,
                Width = inv?.GetWidth() ?? 0, Height = inv?.GetHeight() ?? 0, ExpectedWidth = Plugin.Width, MinRows = MinRows(c),
                ItemSet = ItemSetCheck.Status, ItemSetMissing = ItemSetCheck.MissingCount,
            };
        }

        static bool IsOwner(Container c) { var nv = c.GetComponent<ZNetView>(); return nv && nv.IsValid() && nv.IsOwner(); }

        // The verdict for a change (add/remove) or a write of building `c`; logs and tells the player when refused.
        public static WriteVerdict Check(Container c, bool write)
        {
            var s = StateOf(c);
            if (write) EnsureMapped(c);
            var f = Facts(c);
            if (write && f.Height < f.MinRows) { try { Warehouse.ApplyRows(c); f = Facts(c); } catch (Exception) { } }
            WriteGuard.Refresh(s, f.Stored);
            WriteVerdict v;
            if (write) v = WriteGuard.Decide(s, f);
            else v = WriteGuard.DecideChange(s, f, IsOwner(c));
            if (v != WriteVerdict.Ok) Report(c, s, v, f, write);
            return v;
        }

        static void Report(Container c, WriteGuardState s, WriteVerdict v, WriteFacts f, bool write)
        {
            Refused++;
            double now = Time.time;
            var zdo = Warehouse.Zdo(c);
            string id = zdo != null ? Journal.IdOf(zdo.m_uid.UserID, zdo.m_uid.ID) : "?";
            if (WriteGuard.ShouldWarn(s, v, now))
                Plugin.Log.LogWarning($"Storage Structures: refused to {(write ? "write the contents of" : "change")} {Warehouse.SizeOf(c)} {id}: {WriteGuard.Reason(v, f, s)}. "
                    + $"Nothing was changed; the stored contents stay as they are ({WriteGuard.StacksOf(f.Stored)} stacks).");
            var p = Player.m_localPlayer;
            if (!p || Reread.Ask(c, s, v)) return;   // r2: the open window reads the changed contents again and tells the player
            if (WriteGuard.ShouldTell(s, now)) p.Message(MessageHud.MessageType.Center, WriteGuard.MessageFor(v));
        }

        // Before a window marks the building in use (Container.Load is skipped while in use, game code Container.cs 485), read any
        // newer contents now, so a window opened right after an ownership hand-over works on what is stored.
        static readonly System.Reflection.MethodInfo containerLoad = AccessTools.Method(typeof(Container), "Load");
        public static void CatchUp(Container c)
        {
            if (!Warehouse.Is(c) || c.IsInUse()) return;
            try { containerLoad.Invoke(c, null); }
            catch (Exception e) { Plugin.Log.LogWarning($"Storage Structures: reading the contents of {c.m_name} before opening failed ({e.GetType().Name}); the write guard keeps it unchanged."); }
        }

        // For our own moves (Transfer.Batch): true when the building may be changed now.
        public static bool MayChange(Container c) => !Warehouse.Is(c) || Check(c, write: false) == WriteVerdict.Ok;

        // Removal and damage rules: an unloaded building may hold items.
        public static bool MayHold(Container c)
        {
            if (!Warehouse.Is(c)) return c && c.GetInventory()?.NrOfItems() > 0;
            states.TryGetValue(c, out var s);
            return WriteGuard.MayHold(s, c.GetInventory()?.NrOfItems() ?? 0, ItemSetCheck.Status);
        }

        [HarmonyPatch(typeof(Container), "Awake")]
        static class GuardAwake
        {
            static void Postfix(Container __instance)
            {
                if (!Warehouse.Is(__instance) || __instance.GetInventory() == null) return;
                StateOf(__instance);
                owners.Remove(__instance.GetInventory());
                owners.Add(__instance.GetInventory(), __instance);
            }
        }

        [HarmonyPatch(typeof(Container), "Load")]
        static class GuardLoad
        {
            [HarmonyPriority(Priority.First)]
            static void Prefix(Container __instance, out bool __state)
            {
                __state = false;
                if (Warehouse.Is(__instance)) __state = WriteGuard.LoadStarting(StateOf(__instance));
            }

            [HarmonyPriority(Priority.First)]
            static void Postfix(Container __instance, bool __result, bool __state)
            {
                if (!Warehouse.Is(__instance)) return;
                EnsureMapped(__instance);
                WriteGuard.LoadEnded(StateOf(__instance), __result, __state, Warehouse.Zdo(__instance)?.GetByteArray(ZDOVars.s_items), __instance.GetInventory()?.NrOfItems() ?? 0);
            }

            static Exception Finalizer(Container __instance, Exception __exception)
            {
                if (__exception != null && Warehouse.Is(__instance))
                {
                    WriteGuard.LoadFailed(StateOf(__instance));
                    Plugin.Log.LogError($"Storage Structures: loading the contents of {__instance.m_name} failed ({__exception.GetType().Name}: {__exception.Message}); it will not be written until a load succeeds.");
                }
                return __exception;
            }
        }

        [HarmonyPatch(typeof(Container), "Save")]
        static class GuardSave
        {
            [HarmonyPriority(Priority.First)]
            static bool Prefix(Container __instance, out bool __state)
            {
                __state = !Warehouse.Is(__instance) || Check(__instance, write: true) == WriteVerdict.Ok;
                return __state;
            }

            static void Postfix(Container __instance, bool __state)
            {
                if (Warehouse.Is(__instance)) WriteGuard.SaveEnded(StateOf(__instance), __state, Warehouse.Zdo(__instance)?.GetByteArray(ZDOVars.s_items));
            }
        }

        // The decisions are HookRules (Logic): each hook hands it the facts and does what it says.
        static bool AddAllowed(Inventory inv)
        {
            var c = BuildingOf(inv);
            return HookRules.ChangeAllowed(c, c ? Check(c, write: false) : WriteVerdict.Ok);
        }

        static bool RemoveAllowed(Inventory inv) => HookRules.RemoveAllowed(destroying, AddAllowed(inv));

        // A move between two inventories where either is a building of ours: decided BEFORE anything moves (Inventory.MoveAll,
        // MoveItemToThis, StackAll add to the target first and remove from the source second: game code).
        static bool MoveAllowed(Inventory target, Inventory source, bool destroyBypass) => HookRules.MoveAllowed(destroyBypass ? destroying : 0, AddAllowed(target), AddAllowed(source));

        // Container.OnDestroyed drops every item into the world as owner and then the object is gone; refusing its removes there
        // would make Container.DropAllItems(prefab) loop (it repeats while the inventory holds items, game code Container.cs 120-127).
        // An unloaded building is never destroyed by damage while the guards part is active (MayHold counts it as holding).
        static int destroying;

        [HarmonyPatch(typeof(Inventory), "AddItem", new[] { typeof(ItemDrop.ItemData), typeof(int), typeof(int), typeof(int), typeof(bool) })]
        static class GuardAddAt
        {
            [HarmonyPriority(Priority.First)]
            static bool Prefix(Inventory __instance, ref bool __result) { if (AddAllowed(__instance)) return true; __result = false; return false; }
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.AddItem), new[] { typeof(ItemDrop.ItemData) })]
        static class GuardAdd
        {
            [HarmonyPriority(Priority.First)]
            static bool Prefix(Inventory __instance, ref bool __result) { if (AddAllowed(__instance)) return true; __result = false; return false; }
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.AddItem), new[] { typeof(ItemDrop.ItemData), typeof(Vector2i) })]
        static class GuardAddPos
        {
            [HarmonyPriority(Priority.First)]
            static bool Prefix(Inventory __instance, ref bool __result) { if (AddAllowed(__instance)) return true; __result = false; return false; }
        }

        // "No room" while the contents are not loaded: callers that ask first (our Transfer.Move, the game's drag code) then do not try.
        [HarmonyPatch(typeof(Inventory), nameof(Inventory.CanAddItem), new[] { typeof(ItemDrop.ItemData), typeof(int) })]
        static class GuardCanAdd
        {
            static void Postfix(Inventory __instance, ref bool __result)
            {
                var c = BuildingOf(__instance);
                __result = HookRules.CanAdd(__result, c, c && __result ? WriteGuard.DecideChange(StateOf(c), Facts(c), IsOwner(c)) : WriteVerdict.Ok);
            }
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.RemoveItem), new[] { typeof(ItemDrop.ItemData) })]
        static class GuardRemove
        {
            [HarmonyPriority(Priority.First)]
            static bool Prefix(Inventory __instance, ref bool __result) { if (RemoveAllowed(__instance)) return true; __result = false; return false; }
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.RemoveItem), new[] { typeof(ItemDrop.ItemData), typeof(int) })]
        static class GuardRemoveN
        {
            [HarmonyPriority(Priority.First)]
            static bool Prefix(Inventory __instance, ref bool __result) { if (RemoveAllowed(__instance)) return true; __result = false; return false; }
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.RemoveOneItem))]
        static class GuardRemoveOne
        {
            [HarmonyPriority(Priority.First)]
            static bool Prefix(Inventory __instance, ref bool __result) { if (RemoveAllowed(__instance)) return true; __result = false; return false; }
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.RemoveItem), new[] { typeof(string), typeof(int), typeof(int), typeof(bool) })]
        static class GuardRemoveName
        {
            [HarmonyPriority(Priority.First)]
            static bool Prefix(Inventory __instance) => RemoveAllowed(__instance);
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.RemoveItem), new[] { typeof(int) })]
        static class GuardRemoveIndex
        {
            [HarmonyPriority(Priority.First)]
            static bool Prefix(Inventory __instance, ref bool __result) { if (RemoveAllowed(__instance)) return true; __result = false; return false; }
        }

        [HarmonyPatch(typeof(Container), "OnDestroyed")]
        static class GuardDestroyed
        {
            static void Prefix(Container __instance) { if (Warehouse.Is(__instance)) destroying++; }
            static Exception Finalizer(Container __instance, Exception __exception) { if (Warehouse.Is(__instance) && destroying > 0) destroying--; return __exception; }
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.MoveAll))]
        static class GuardMoveAll
        {
            [HarmonyPriority(Priority.First)]
            static bool Prefix(Inventory __instance, Inventory fromInventory) => MoveAllowed(__instance, fromInventory, destroyBypass: true);
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.MoveItemToThis), new[] { typeof(Inventory), typeof(ItemDrop.ItemData) })]
        static class GuardMoveItem
        {
            [HarmonyPriority(Priority.First)]
            static bool Prefix(Inventory __instance, Inventory fromInventory) => MoveAllowed(__instance, fromInventory, destroyBypass: false);
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.MoveItemToThis), new[] { typeof(Inventory), typeof(ItemDrop.ItemData), typeof(int), typeof(int), typeof(int) })]
        static class GuardMoveItemAt
        {
            [HarmonyPriority(Priority.First)]
            static bool Prefix(Inventory __instance, Inventory fromInventory, ref bool __result) { if (MoveAllowed(__instance, fromInventory, destroyBypass: false)) return true; __result = false; return false; }
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.StackAll))]
        static class GuardStackAll
        {
            [HarmonyPriority(Priority.First)]
            static bool Prefix(Inventory __instance, Inventory fromInventory, ref int __result) { if (MoveAllowed(__instance, fromInventory, destroyBypass: false)) return true; __result = 0; return false; }
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.RemoveAll))]
        static class GuardRemoveAll
        {
            [HarmonyPriority(Priority.First)]
            static bool Prefix(Inventory __instance) => RemoveAllowed(__instance);
        }

        // The remaining public mutators of Inventory (game code), called by the game only on a player's inventory, but public: a
        // building of ours is covered the same way. RemoveUnequipped clears the list; MoveInventoryToGrave clears `this` AND removes
        // from `original` without RemoveItem (both sides must allow); Inventory.Load outside the game's Container.Load (which sets
        // InLoad) would replace the list with bytes the guard did not see.
        [HarmonyPatch(typeof(Inventory), nameof(Inventory.RemoveUnequipped))]
        static class GuardRemoveUnequipped
        {
            [HarmonyPriority(Priority.First)]
            static bool Prefix(Inventory __instance) => RemoveAllowed(__instance);
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.MoveInventoryToGrave))]
        static class GuardToGrave
        {
            [HarmonyPriority(Priority.First)]
            static bool Prefix(Inventory __instance, Inventory original) => MoveAllowed(__instance, original, destroyBypass: false);
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.Load), new[] { typeof(ZPackage) })]
        static class GuardInvLoad
        {
            [HarmonyPriority(Priority.First)]
            static bool Prefix(Inventory __instance) => LoadAllowed(__instance);
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.Load), new[] { typeof(ZPackage), typeof(bool) })]
        static class GuardInvLoad2
        {
            [HarmonyPriority(Priority.First)]
            static bool Prefix(Inventory __instance) => LoadAllowed(__instance);
        }

        // Inventory.Load on a building's inventory: only the game's Container.Load (InLoad) may run it; anyone else is refused and
        // logged (the list would no longer be what the guard knows the world holds).
        static bool LoadAllowed(Inventory inv)
        {
            var c = BuildingOf(inv);
            if (!c) return true;
            if (HookRules.LoadAllowed(StateOf(c).InLoad)) return true;
            Refused++;
            Plugin.Log.LogWarning($"Storage Structures: refused to load bytes into the inventory of {Warehouse.SizeOf(c)} outside the game's own container load; the contents in memory and in the world are left as they are.");
            return false;
        }
    }
}
