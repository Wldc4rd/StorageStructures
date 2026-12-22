// The warehouse's own rules on top of the vanilla Container: size from the tier in the piece's ZDO, three sizes (shed, storehouse,
// warehouse) each with its own tier range, upgrade that never shrinks, and no dismantling while it holds anything. Everything is keyed
// on the container name (one of our three tokens).
using StorageStructures.Logic;
using HarmonyLib;
using UnityEngine;

namespace StorageStructures
{
    public static class Warehouse
    {
        // ZDO keys. The tier is the level paid for; Rows is the most rows ever granted, so a lower config value later
        // never takes rows away from a placed building.
        public static readonly int TierKey = Names.ZdoTier.GetStableHashCode();
        public static readonly int RowsKey = Names.ZdoRows.GetStableHashCode();
        public const string UpgradeRpc = Names.RpcUpgrade;

        public static bool Is(Container c) => c && Settings.ByToken(c.m_name) != null;

        public static Size SizeOf(Container c) => Settings.ByToken(c.m_name)?.Size ?? Size.Warehouse;

        public static ZDO Zdo(Container c)
        {
            var nview = c ? c.GetComponent<ZNetView>() : null;
            return nview && nview.IsValid() ? nview.GetZDO() : null;
        }

        // The tier the building runs at: the stored tier raised to its size's first tier (a step 1a sstruct_warehouse stored tier 0 and
        // now runs at tier 4, its size's only tier).
        public static int Tier(Container c) => Tiers.Effective(SizeOf(c), Zdo(c)?.GetInt(TierKey) ?? 0);

        public static int Capacity(Container c) => Plugin.Width * WantedRows(c);

        // Rows this building should show: its tier, the most rows it was ever granted, and the rows its items occupy.
        public static int WantedRows(Container c)
        {
            var zdo = Zdo(c);
            int rows = Plugin.Rows(Tier(c));
            if (zdo != null) rows = Mathf.Max(rows, zdo.GetInt(RowsKey));
            var inv = c.GetInventory();
            if (inv != null)
                foreach (var item in inv.GetAllItems())
                    rows = Mathf.Max(rows, item.m_gridPos.y + 1);
            return Mathf.Clamp(rows, 1, Plugin.MaxRows);
        }

        public static void ApplyRows(Container c)
        {
            int rows = WantedRows(c);
            c.m_height = rows;
            var inv = c.GetInventory();
            if (inv != null && inv.GetHeight() != rows) inv.SetHeight(rows);   // Inventory.SetHeight: public, game code
        }

        public static bool CanUpgrade(Container c) => Is(c) && Tiers.CanUpgrade(SizeOf(c), Zdo(c)?.GetInt(TierKey) ?? 0);

        // Ask the owner to raise the tier by one (free: the dev command). The paid route is Upgrades.TryPaid, which runs as owner.
        public static bool RequestUpgrade(Container c)
        {
            if (!CanUpgrade(c)) return false;
            c.GetComponent<ZNetView>().InvokeRPC(UpgradeRpc);
            return true;
        }

        // Owner only, so two players cannot race the write. Tier and rows only ever go up. Returns the new tier, or -1.
        public static int RaiseAsOwner(Container c, string who)
        {
            var nview = c.GetComponent<ZNetView>();
            if (!nview || !nview.IsValid() || !nview.IsOwner() || !CanUpgrade(c)) return -1;
            var zdo = nview.GetZDO();
            int tier = Tier(c);
            int next = Tiers.Next(SizeOf(c), tier);
            int rows = Mathf.Max(zdo.GetInt(RowsKey), Plugin.Rows(next), c.GetInventory().GetHeight());
            zdo.Set(TierKey, next);
            zdo.Set(RowsKey, rows);
            ApplyRows(c);
            Plugin.Log.LogInfo($"{SizeOf(c)} {zdo.m_uid} upgraded by {who}: tier {tier} -> {next}, {rows} rows.");
            return next;
        }

        // The free RPC is the dev command's route only. Since upgrades are paid (step 2b), the owner honours it only when
        // [Dev] Console commands is on (server-synced, admin-only since 0.3.0, so the owner reads the server's value); otherwise any
        // client could raise a building without paying. Kept as a second check even though the command itself refuses when off.
        static void RPC_Upgrade(Container c, long sender)
        {
            if (!Plugin.DevCommandsOn) { Plugin.Log.LogWarning($"Free upgrade request from {sender} ignored (dev commands off)."); return; }
            RaiseAsOwner(c, sender.ToString());
        }

        [HarmonyPatch(typeof(Container), "Awake")]
        static class ContainerAwake
        {
            // Before the inventory exists: Container.Awake builds it from m_width/m_height (game code).
            static void Prefix(Container __instance)
            {
                if (!Is(__instance)) return;
                __instance.m_width = Plugin.Width;
                var nview = __instance.m_rootObjectOverride ? __instance.m_rootObjectOverride : __instance.GetComponent<ZNetView>();
                var zdo = nview ? nview.GetZDO() : null;
                int tier = Tiers.Effective(SizeOf(__instance), zdo?.GetInt(TierKey) ?? 0);
                int rows = Plugin.Rows(tier);
                if (zdo != null) rows = Mathf.Max(rows, zdo.GetInt(RowsKey));
                __instance.m_height = Mathf.Clamp(rows, 1, Plugin.MaxRows);
            }

            static void Postfix(Container __instance)
            {
                if (!Is(__instance)) return;
                var nview = __instance.GetComponent<ZNetView>();
                if (!nview || nview.GetZDO() == null) return;
                var c = __instance;
                nview.Register(UpgradeRpc, sender => RPC_Upgrade(c, sender));
            }
        }

        // Container.Load (private) runs whenever the ZDO's data revision moves, e.g. after another player's upgrade, and
        // its UpdateRows only grows to the lowest occupied row; we add the tier's rows on top.
        [HarmonyPatch(typeof(Container), "Load")]
        static class ContainerLoad
        {
            static void Postfix(Container __instance, bool __result)
            {
                if (!__result || !Is(__instance)) return;
                // lag-r3, log only: this postfix's own time goes to the reload meter (nothing when Log reloads is off).
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                ApplyRows(__instance);
                Reload.ReportRows(__instance, Reload.Ms(t0));
            }
        }

        // Vanilla only refuses removal of a Private chest that holds items (Container.CanBeRemoved, game code). Ours refuses
        // whenever it holds anything; Player.RemovePiece then shows "$msg_cantremovenow", which UI/WindowFixes.cs swaps for our
        // $sstruct_msg_notempty when this postfix refused it inside that call (0.4.0). This is also the
        // "empty the old building first" rule between sizes (the author's choice 2): a full shed cannot be taken down.
        // Side effect (game code, WearNTear): a piece that cannot be removed also takes no weather/support wear.
        // Enemy damage still destroys it and Container.OnDestroyed still drops every item: not handled yet.
        [HarmonyPatch(typeof(Container), nameof(Container.CanBeRemoved))]
        static class ContainerCanBeRemoved
        {
            static void Postfix(Container __instance, ref bool __result)
            {
                if (__result && Is(__instance) && WriteGuardHooks.MayHold(__instance))   // safe-r1: contents not loaded count as holding
                {
                    __result = false;
                    if (UI.RemoveMessage.InRemove) UI.RemoveMessage.RefusedOurs = true;
                }
            }
        }
    }
}
