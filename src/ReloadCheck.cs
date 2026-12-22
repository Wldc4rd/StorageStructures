// lag-r2 step 2: the exact check behind "skip the re-read". Game types only (no Unity call), so tests/ReloadTests.cs runs
// it on real ItemDrop.ItemData. It answers ONE question: does this client's list hold exactly what the stored item bytes say,
// record for record, in every field the game stores (ItemDrop.ItemData.Save, decomp/ItemDrop.cs:465-519) and as the game's own
// reader would set it (ItemData.Load :527-557, Inventory.AddItem by hash decomp/Inventory.cs:1051-1082, the placing AddItem
// :40-84)? Any doubt is "no", and "no" only ever costs the game's own full re-read.
using System;
using System.Collections.Generic;
using StorageStructures.Logic;

namespace StorageStructures
{
    public static class ReloadCheck
    {
        public const int Format = 110;   // Version.Item.NewCheats: what Inventory.Save writes (Inventory.cs:837) and this was read against

        // A float32 memory cell: the stored durability is compared exactly as the game's reader computes it, (float)int * 0.01f
        // assigned to a float FIELD (ItemDrop.cs:530), not in a wider register.
        static readonly float[] cell = new float[1];

        // `prefabOf(item, hash)`: the shared data of the prefab the game's item table gives for `hash` NOW (in the game:
        // ObjectDB.GetItemPrefab(hash), the lookup Inventory.cs:1057 makes), or null when there is none or it is not this item's
        // own drop prefab. The game's reader clamps the stack and checks the variant against THAT prefab (Inventory.cs:1064-1076).
        public static bool SameAsStored(IList<ItemDrop.ItemData> items, byte[] bytes, int width, Func<ItemDrop.ItemData, int, ItemDrop.ItemData.SharedData> prefabOf, out string why)
        {
            why = null;
            if (items == null || bytes == null || prefabOf == null) { why = "nothing to compare"; return false; }
            ItemList list;
            try { list = ItemBytes.Parse(bytes); }
            catch (Exception e) { why = "stored item data not readable here (" + e.GetType().Name + ")"; return false; }
            if (list.Version != Format) { why = "item format " + list.Version + ", not " + Format; return false; }
            if (list.Items.Count != items.Count) { why = "stored " + list.Items.Count + " stacks, held " + items.Count; return false; }
            var cells = new HashSet<int>();
            for (int i = 0; i < items.Count; i++)
            {
                string field = Differs(items[i], list.Items[i], width, prefabOf);
                if (field == null && !cells.Add(list.Items[i].Y * 256 + list.Items[i].X)) field = "cell used twice";
                if (field != null) { why = "stack " + i + ": " + field; return false; }
            }
            return true;
        }

        // lag-r3, LOG ONLY (called after SameAsStored said no and only when Log reloads is on): `why` with, in brackets, the refusing
        // stack's item named by its PREFAB (`nameOf`; never crafter name or id), its held maximum stack against the prefab's now, whether
        // the held item's m_shared IS the prefab's SharedData object (as a real load leaves it, by the game's own presumption:
        // ObjectDB.m_itemByData keys on it) or its own copy, and then the scan FINISHED: how many stacks refuse, per reason. The verdict
        // is SameAsStored's and is not touched here. Any failure returns `why` as given; this never costs the load.
        public static string Explain(IList<ItemDrop.ItemData> items, byte[] bytes, int width, Func<ItemDrop.ItemData, int, ItemDrop.ItemData.SharedData> prefabOf, Func<ItemDrop.ItemData, string> nameOf, string why)
        {
            if (nameOf == null || items == null || bytes == null || prefabOf == null || why == null) return why;
            try
            {
                var list = ItemBytes.Parse(bytes);
                if (list.Version != Format || list.Items.Count != items.Count) return why;
                var counts = new Dictionary<string, int>();
                var order = new List<string>();
                string first = null;
                var cells = new HashSet<int>();
                for (int i = 0; i < items.Count; i++)
                {
                    string field = Differs(items[i], list.Items[i], width, prefabOf);
                    if (field == null && !cells.Add(list.Items[i].Y * 256 + list.Items[i].X)) field = "cell used twice";
                    if (field == null) continue;
                    if (!counts.ContainsKey(field)) { counts[field] = 0; order.Add(field); }
                    counts[field]++;
                    if (first == null) first = Describe(items[i], list.Items[i], prefabOf, nameOf);
                }
                if (first == null) return why;
                order.Sort((a, b) => counts[b] != counts[a] ? counts[b].CompareTo(counts[a]) : order.IndexOf(a).CompareTo(order.IndexOf(b)));
                int total = 0; foreach (var n in counts.Values) total += n;
                var sb = new System.Text.StringBuilder(why).Append(" (").Append(first).Append("); ")
                    .Append(total.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)).Append(" of ").Append(items.Count.ToString("N0", System.Globalization.CultureInfo.InvariantCulture))
                    .Append(items.Count == 1 ? " stack refuses: " : " stacks refuse: ");
                for (int k = 0; k < order.Count; k++) sb.Append(k > 0 ? ", " : "").Append(counts[order[k]].ToString("N0", System.Globalization.CultureInfo.InvariantCulture)).Append(' ').Append(order[k]);
                return sb.ToString();
            }
            catch (Exception) { return why; }
        }

        static string Describe(ItemDrop.ItemData it, ItemRecord r, Func<ItemDrop.ItemData, int, ItemDrop.ItemData.SharedData> prefabOf, Func<ItemDrop.ItemData, string> nameOf)
        {
            string name = nameOf(it) ?? "?";
            if (it?.m_shared == null) return name + ": no shared data on the held item";
            var now = prefabOf(it, r.PrefabHash);
            string held = it.m_shared.m_maxStackSize.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (now == null) return name + ": held maximum " + held + ", no prefab for the stored hash now";
            string s = name + ": held maximum " + held + ", the prefab's now " + now.m_maxStackSize.ToString(System.Globalization.CultureInfo.InvariantCulture) + "; ";
            s += ReferenceEquals(it.m_shared, now) ? "the held item's shared data is the prefab's object" : "the held item carries its own copy of the shared data, not the prefab's object";
            return s;
        }

        // Null when the held item equals the stored record in every stored field AND the game's reader would keep the record as it
        // is (known prefab, a cell inside the width, a stack within the item's maximum, a variant the item has).
        static string Differs(ItemDrop.ItemData it, ItemRecord r, int width, Func<ItemDrop.ItemData, int, ItemDrop.ItemData.SharedData> prefabOf)
        {
            if (it == null || it.m_shared == null) return "no item";
            if (r.PrefabHash == 0) return "no prefab stored";                       // Inventory.cs:877-880: the game drops such a record
            var now = prefabOf(it, r.PrefabHash);
            if (now == null) return "prefab";
            // The kind's own facts the game copies from the prefab at each load: the ones stacking and weight rest on must still
            // be what this item was loaded with (another mod may edit a prefab while the game runs).
            if (!string.Equals(it.m_shared.m_name, now.m_name, StringComparison.Ordinal)) return "item name changed on the prefab";
            if (it.m_shared.m_maxStackSize != now.m_maxStackSize) return "maximum stack changed on the prefab";
            if (it.m_shared.m_weight != now.m_weight) return "weight changed on the prefab";
            if (it.m_gridPos.x != r.X || it.m_gridPos.y != r.Y) return "cell";
            if (r.X >= width) return "cell outside the width";                    // Inventory.cs:43: the game drops such a record
            if (it.m_stack != r.Stack) return "stack";
            if (r.Stack > now.m_maxStackSize) return "stack above the maximum";   // Inventory.cs:1072: the game would clamp it
            if (it.m_quality != r.Quality) return "quality";
            if (it.m_variant != r.Variant) return "variant";
            if (r.Variant > 0 && r.Variant >= now.m_variants) return "variant the item does not have";   // ItemDrop.cs:1344-1348
            if (it.m_worldLevel != r.WorldLevel) return "world level";
            if (it.m_pickedUp != r.PickedUp) return "picked up";
            if (it.m_equipped != r.Equipped) return "equipped";
            if (it.m_cheated != r.Cheated) return "cheated";
            if (it.m_crafterID != r.CrafterId) return "crafter id";
            if (!string.Equals(it.m_crafterName, r.CrafterName, StringComparison.Ordinal)) return "crafter name";
            cell[0] = (float)r.DurabilityHundredths * 0.01f;
            if (it.m_durability != cell[0]) return "durability";
            var cd = it.m_customData;
            if (cd == null || cd.Count != r.Custom.Count) return "custom data count";
            int k = 0;
            foreach (var kv in cd)
            {
                var s = r.Custom[k++];
                if (!string.Equals(kv.Key, s.Key, StringComparison.Ordinal)) return "custom data key";
                if (!string.Equals(kv.Value, s.Value, StringComparison.Ordinal)) return "custom data value";
            }
            return null;
        }
    }
}
