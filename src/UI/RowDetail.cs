// item detail r1. The game-side adapter for the detail columns: reads one ItemDrop.ItemData into the plain numbers that
// Logic/ItemDetail.cs and Logic/StoreView.cs turn into cells and sort values. Read-only: no field of the item is written, nothing is
// restacked or re-serialised. Any failure (a mod's odd item, a missing Game.instance in an unexpected state) leaves that stack's
// detail fields at their defaults (blank cells) and logs ONE error line for the session; the row itself still draws as 0.9.0 did.
// Other mods' data is read by m_customData key only (RarityRules), never by a call into their code; a missing or changed key = blank.
using System;
using BepInEx.Bootstrap;
using StorageStructures.Logic;

namespace StorageStructures.UI
{
    public static class RowDetail
    {
        public const string FoeGuid = "M2Valheim.ForgeOfEnchantment", PovGuid = "treextr.pathofvalheiman";
        static int foe = -1;   // -1 unread, 0 absent, 1 loaded (Forge of Enchantment: a trophy's quality is its rarity)
        static bool failed;

        public static bool FoeLoaded
        {
            get
            {
                if (foe < 0) foe = Chainloader.PluginInfos != null && Chainloader.PluginInfos.ContainsKey(FoeGuid) ? 1 : 0;
                return foe == 1;
            }
        }

        public static void Fill(StackInfo s, ItemDrop.ItemData it)
        {
            try
            {
                var sh = it.m_shared;
                s.MaxQuality = sh.m_maxQuality;
                s.DurabilityPct = sh.m_useDurability ? UnityEngine.Mathf.RoundToInt(it.GetDurabilityPercentage() * 100f) : -1;
                s.Weight = it.GetWeight();
                s.Kind = Columns.KindOf(sh.m_itemType.ToString());
                switch (s.Kind)
                {
                    case StatKind.Damage: s.Stat = it.GetDamage().GetTotalDamage(); break;
                    case StatKind.Armor: s.Stat = it.GetArmor(); break;
                    case StatKind.Block: s.Stat = it.GetBaseBlockPower(); break;
                    case StatKind.Food: s.Stat = sh.m_food; s.StatB = sh.m_foodStamina; s.StatC = sh.m_foodEitr; break;
                }
                if (s.Kind == StatKind.Damage && s.Stat <= 0f) s.Kind = StatKind.None;   // a torch or a mod's tool with no damage: blank, not "0 dmg"
                s.Rarity = RarityRules.Parse(it.m_customData, FoeLoaded && sh.m_itemType == ItemDrop.ItemData.ItemType.Trophy, it.m_quality);
            }
            catch (Exception e)
            {
                if (failed) return;
                failed = true;
                Plugin.Log.LogError($"Storage Structures: item detail columns failed for {it?.m_shared?.m_name ?? "?"} ({e.GetType().Name}: {e.Message}); that item's columns stay blank. Rows, take and deposit are unaffected.");
            }
        }

        // The hover text: the game's own tooltip for this item (every mod's GetTooltip patch shows through), built only on hover.
        public static string Tooltip(ItemDrop.ItemData it) => it.GetTooltip();
    }
}
