// 0.5.0 task B (COMPAT.md C2). The StackKey of a game item: every field a merge into another stack would lose.
// Kept free of Unity calls beyond ItemDrop.ItemData field reads so tests/ItemTests can check it against the real game type.
using StorageStructures.Logic;

namespace StorageStructures
{
    public static class ItemKeys
    {
        public static StackKey Of(ItemDrop.ItemData it)
        {
            if (it == null || it.m_shared == null) return null;
            return new StackKey
            {
                Name = it.m_shared.m_name,
                Prefab = ReferenceEquals(it.m_dropPrefab, null) ? "" : it.m_dropPrefab.name,
                Quality = it.m_quality,
                WorldLevel = it.m_worldLevel,
                Variant = it.m_variant,
                // ItemData.Save keeps (int)(durability * 100); only items that use durability carry a meaningful value.
                Durability100 = it.m_shared.m_useDurability ? (int)(it.m_durability * 100f) : -1,
                CrafterId = it.m_crafterID,
                CrafterName = it.m_crafterName ?? "",
                Cheated = it.m_cheated,
                Custom = StackKey.Canon(it.m_customData),
            };
        }
    }
}
