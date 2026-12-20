// step 2a. What the display index needs to know about one stored stack, as plain data (no Unity, no game types), so
// the grouping and section logic can be compiled and checked outside the game. GameFacts.cs fills it from ItemDrop.ItemData.
using System;
using System.Collections.Generic;

namespace StorageStructures.Display
{
    public sealed class ItemFacts
    {
        public string Prefab;        // ItemData.m_dropPrefab.name; null when the item has no drop prefab
        public string Token;         // ItemData.m_shared.m_name, e.g. "$item_spear_bronze"
        public string Type;          // ItemDrop.ItemData.ItemType as text, e.g. "OneHandedWeapon"
        public string Skill;         // Skills.SkillType as text, e.g. "Spears"
        public string Ammo;          // m_shared.m_ammoType, e.g. "$ammo_arrows" ("" when none)
        public int Stack = 1;
        public int MaxStack = 1;     // 0.9.0 round 2: m_shared.m_maxStackSize; a stack's fullness = Stack / MaxStack (display only)
        public int Quality = 1;
        public int Variant;
        // Derived facts the game knows but a name does not say (GameFacts.TagsFor): ore (a coal-fired smelter's input), bar (its
        // output), fuel (its fuel), meat (the spit's or griddle's input or output, fish excluded), mead (a fermenter's input or output,
        // or a consumable that is not food), meal (food some recipe or station makes), produce (a crop, or raw food nobody makes),
        // modded (registered by another Jotunn mod), nomesh (the prefab draws nothing), noicon (no inventory icon).
        public HashSet<string> Tags = new HashSet<string>(StringComparer.Ordinal);

        // The grouping key (design-display-r1.md section 3): one shown object per drop prefab. Quality, variant, durability, crafter
        // and custom data never split a key: they do not change the mesh (quality only scales it; a variant only repaints it).
        public string ModelKey => !string.IsNullOrEmpty(Prefab) ? Prefab : "?" + (Token ?? "");

        public bool HasModel => !string.IsNullOrEmpty(Prefab) && !Tags.Contains("nomesh");
    }
}
