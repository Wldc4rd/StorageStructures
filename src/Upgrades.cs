// step 2b. The paid upgrade: cost and station from the synced admin settings (Settings.UpgradeCost/UpgradeStation), paid
// from the player's inventory first and then from what the building stores (Cost.Plan), applied only on the ZDO owner. The window is
// open only for the owner (vanilla Container.RPC_RequestOpen hands ownership to the opener, game code), so the payer IS the owner:
// payment and the tier write happen in the same frame on the same machine, never shrink, and are refused with a message when the
// materials, the station, or the setting itself are missing.
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Logic;
using UnityEngine;

namespace StorageStructures
{
    public static class Upgrades
    {
        public sealed class Quote
        {
            public int From, To;
            public List<CostLine> Cost;
            public string StationPrefab, StationName;
            public int StationLevel;
            public string Error;   // a refusal reason, already in plain words
        }

        public static Quote QuoteFor(Container c)
        {
            var q = new Quote { From = Warehouse.Tier(c) };
            if (!Warehouse.CanUpgrade(c)) { q.Error = "This building is at its largest size. Build a bigger one to grow further (empty this one first)."; return q; }
            q.To = Tiers.Next(Warehouse.SizeOf(c), q.From);
            q.Cost = Cost.Parse(Settings.UpgradeCost[q.To]?.Value, out string err);
            if (q.Cost == null) { q.Error = $"The server's upgrade cost setting for tier {q.To} is malformed ({err}); ask an admin."; return q; }
            foreach (var line in q.Cost)
                if (!ObjectDB.instance || !ObjectDB.instance.GetItemPrefab(line.Prefab)) { q.Error = $"The upgrade cost names an unknown item '{line.Prefab}'; ask an admin."; return q; }
            string st = Settings.UpgradeStation[q.To]?.Value?.Trim();
            if (!string.IsNullOrEmpty(st))
            {
                var parts = st.Split(':');
                q.StationPrefab = parts[0].Trim();
                q.StationLevel = parts.Length > 1 && int.TryParse(parts[1], out int lv) ? Mathf.Max(1, lv) : 1;
                var go = ZNetScene.instance ? ZNetScene.instance.GetPrefab(q.StationPrefab) : null;
                var cs = go ? go.GetComponent<CraftingStation>() : null;
                if (!cs) { q.Error = $"The upgrade station setting names '{q.StationPrefab}', which is not a crafting station; ask an admin."; return q; }
                q.StationName = cs.m_name;
            }
            return q;
        }

        public static int Count(Inventory inv, string prefab)
        {
            int n = 0;
            foreach (var it in inv.GetAllItems()) if (Transfer.KeyOf(it) == prefab) n += it.m_stack;
            return n;
        }

        // Remove `amount` of a prefab from an inventory, smallest stacks first (keeps full stacks whole). Caller has checked the count.
        static void Remove(Inventory inv, string prefab, int amount)
        {
            foreach (var it in inv.GetAllItems().Where(i => Transfer.KeyOf(i) == prefab).OrderBy(i => i.m_stack).ToList())
            {
                if (amount <= 0) break;
                int n = Mathf.Min(amount, it.m_stack);
                inv.RemoveItem(it, n);
                amount -= n;
            }
        }

        // Station check from the building's own position, the way a piece checks its build station (CraftingStation.HaveBuildStationInRange,
        // game code), plus the level (CraftingStation.GetLevel = 1 + extensions, game code). Returns null when satisfied.
        public static string StationProblem(Container c, Quote q)
        {
            if (q.StationName == null) return null;
            var near = new List<CraftingStation>();
            CraftingStation.FindStationsInRange(q.StationName, c.transform.position, 40f, near);
            bool inRange = false;
            foreach (var s in near)
            {
                var p = c.transform.position; p.y = s.transform.position.y;
                if (Vector3.Distance(s.transform.position, p) >= s.GetStationBuildRange()) continue;
                inRange = true;
                if (s.GetLevel() >= q.StationLevel) return null;
            }
            string name = Localization.instance != null ? Localization.instance.Localize(q.StationName) : q.StationName;
            return inRange ? $"Needs a level {q.StationLevel} {name} in range of the building (the one in range is lower)."
                           : $"Needs a {name} (level {q.StationLevel}) in range of the building.";
        }

        // Returns the message to show. Changes nothing unless every check passes.
        public static string TryPaid(Container c, Player p)
        {
            var q = QuoteFor(c);
            if (q.Error != null) return q.Error;
            if (!c.IsOwner()) return "Close and reopen the building, then try again (you are not its current owner).";
            string st = StationProblem(c, q);
            if (st != null) return st;
            var store = c.GetInventory();
            var mine = p.GetInventory();
            var plan = Cost.Plan(q.Cost, k => Count(mine, k), k => Count(store, k));
            if (!Cost.Affordable(plan))
                return "Missing: " + string.Join(", ", plan.Where(x => x.Missing > 0).Select(x => $"{x.Missing} {ItemName(x.Prefab)}"));
            Transfer.Batch(c, () =>
            {
                foreach (var x in plan)
                {
                    if (x.FromPlayer > 0) Remove(mine, x.Prefab, x.FromPlayer);
                    if (x.FromStore > 0) Remove(store, x.Prefab, x.FromStore);
                }
                Warehouse.RaiseAsOwner(c, p.GetPlayerName());
            });
            string paid = string.Join(", ", plan.Select(x => $"{x.FromPlayer + x.FromStore} {ItemName(x.Prefab)}"
                + (x.FromStore > 0 ? $" ({x.FromStore} from storage)" : "")));
            return $"Upgraded to {Plugin.Capacity(q.To)} stacks. Paid {(paid.Length > 0 ? paid : "nothing")}.";
        }

        public static string ItemName(string prefab)
        {
            var go = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(prefab) : null;
            var drop = go ? go.GetComponent<ItemDrop>() : null;
            return drop && Localization.instance != null ? Localization.instance.Localize(drop.m_itemData.m_shared.m_name) : prefab;
        }

        public static string Describe(Quote q)
        {
            if (q.Error != null) return q.Error;
            string cost = q.Cost.Count == 0 ? "free" : string.Join(", ", q.Cost.Select(l => $"{l.Amount} {ItemName(l.Prefab)}"));
            string st = q.StationName == null ? "" : $"; needs {(Localization.instance != null ? Localization.instance.Localize(q.StationName) : q.StationName)} level {q.StationLevel}";
            return $"Upgrade to {Plugin.Capacity(q.To)} stacks: {cost}{st}";
        }
    }
}
