// The goods of the test shed that drew nothing (found in a test): 115 stacks, 110 kinds, read from the building copy kept in the minute of the error. Names, stacks and units are read; TYPE, skill and
// tags are worked out from the name (the copy does not hold them). A kind whose name the reader did not know is "Unknown<hash>", taken as another mod's material.
using System.Collections.Generic;
using StorageStructures.Display;

static class ShedStock
{
    public static readonly string[] Rows =
    {
        "Unknownm1677020888|Material|None|modded|1|10", "Unknown1023275796|Material|None|modded|1|10", "Unknown1211883190|Material|None|modded|1|1",
        "Unknown121364634|Material|None|modded|1|1", "Unknown1495801961|Material|None|modded|1|1", "Unknown473673659|Material|None|modded|1|10",
        "Unknown870466070|Material|None|modded|1|10", "ArmorCaptainChest_DO|Chest|None|modded|1|1", "ArmorDemonHunterQuiver_DO|Utility|None|modded|1|1",
        "ArmorFrostcallerHelmet_DO|Helmet|None|modded|1|1", "ArmorGraveMercenaryBag_DO|Utility|None|modded|1|1",
        "ArmorShogunChest_DO|Chest|None|modded|1|1", "ArrowObsidian|Ammo|None||1|100", "AshLandsArcherHelmet_RtD|Helmet|None|modded|1|1",
        "AshLandsAxe2H_RtD|TwoHandedWeapon|Axes|modded|1|1", "AshLandsShieldBow_RtD|Bow|Bows|modded|1|1",
        "AtgeirGold_FrostFire|TwoHandedWeapon|Polearms||1|1", "BattleaxeBlackmetal|TwoHandedWeapon|Axes||1|1",
        "BattleaxeCrystal|TwoHandedWeapon|Axes||1|1", "BlackForestHardLeatherCape_RtD|Shoulder|None|modded|1|1", "BowDraugrFang|Bow|Bows||1|1",
        "CuredSquirrelHamstring|Material|None||1|50", "DvergerArbalest_shoot|Bow|Crossbows||1|1", "Eyescream|Consumable|None|food+meal|1|10",
        "FW_CapeWolf|Shoulder|None|modded|1|1", "FW_StaffLightning|TwoHandedWeapon|ElementalMagic|modded|1|1",
        "FairyCoreSwamp_RtD|Material|None|modded|1|10", "FalchionSilver_DO|OneHandedWeapon|Swords|modded|1|1",
        "FeastBlackforest_Material|Material|None||1|5", "Feaster|Tool|None||1|1", "FishingBaitOcean|AmmoNonEquipable|None||1|100",
        "IoV_GrimrAxe_charge|TwoHandedWeapon|Axes|modded|1|1", "IoV_SaltedFish|Consumable|None|food+meal+modded|2|40",
        "IoV_StormGlass|Material|None|modded|1|10", "IoV_StoryMap1|Material|None|modded|1|1", "Ironpit|Material|None||1|10",
        "Item_GoldBar_RtD|Material|None|bar+modded|1|30", "Item_Stew_Corn_RtD|Consumable|None|food+meal+modded|2|40",
        "Item_ZincBar_RtD|Material|None|bar+modded|1|30", "Kale|Consumable|None|food+produce|1|50",
        "KnifeGold_BloodLightning|OneHandedWeapon|Knives||1|1", "LoxMeat|Material|None|meat|1|20",
        "MWL_skillBook_ElementalMagic_bookTier1|Material|None|modded|1|10", "MWL_skillBook_ElementalMagic_bookTier2|Material|None|modded|1|10",
        "MaceNeedle|OneHandedWeapon|Clubs||1|1", "MaceWood|OneHandedWeapon|Clubs||1|1", "MeadowsCrystal_RtD|Material|None|modded|1|50",
        "MistlandsArcherChest_RtD|Chest|None|modded|1|1", "MooseMeat|Material|None|meat|1|20", "MountainAssassinLegs_RtD|Legs|None|modded|1|1",
        "MountainAxe1H_RtD|OneHandedWeapon|Axes|modded|1|1", "MountainDualSwords|TwoHandedWeapon|Swords||1|1",
        "MountainHybridCape_RtD|Shoulder|None|modded|1|1", "PT_AlloyBogBronze|Material|None|modded|1|50", "PT_BeltDeepNorth|Utility|None|modded|1|1",
        "PT_BrandBonemass|Material|None|modded|1|10", "PT_Gem_aura_murder|Material|None|modded|1|1",
        "PT_Gem_aura_thought_memory|Material|None|modded|1|1", "PT_Gem_bat_proc|Material|None|modded|1|1",
        "PT_Gem_spell_unkindness|Material|None|modded|1|1", "PT_Gem_support_elemental_force|Material|None|modded|1|1",
        "PT_Gem_tech_hook|Material|None|modded|1|1", "PT_Gem_tech_rage_whirl|Material|None|modded|1|1",
        "PT_GreatRuneOfReturn|Material|None|modded|1|10", "PT_HallRoom_Armory_Mist|Material|None|modded|1|20",
        "PT_Jewel_EmberHeart|Material|None|modded|1|1", "PT_Jewel_TearOfTheMistMother|Material|None|modded|1|1",
        "PT_OilLightning|Material|None|modded|2|40", "PT_PackedShip_VikingShip|Material|None|modded|1|1", "PT_SigilLastFlame|Material|None|modded|1|5",
        "PT_SigilMistHive_Undying|Material|None|modded|2|10", "PT_SigilOfFrost|Material|None|modded|1|5",
        "PT_SigilOfPoison_Smouldering|Material|None|modded|1|5", "PT_SporeJotunPuff|Material|None|modded|1|100",
        "PT_StaffCinder|TwoHandedWeapon|ElementalMagic|modded|1|1", "PickaxeAntler|TwoHandedWeapon|Pickaxes||1|1",
        "PlainsDualMaces|TwoHandedWeapon|Clubs||1|1", "PlainsMonkLegs_RtD|Legs|None|modded|1|1", "PoV_TreasureMap_Plains|Material|None|modded|1|1",
        "SOnionSoup_RtD|Consumable|None|food+meal+modded|1|10", "ScytheHandle|Material|None||1|20", "SilverNecklace|Material|None||1|20",
        "SlingshotMeadows_DO|Bow|Bows|modded|1|1", "Softtissue|Material|None||1|40", "Sparkler|Torch|Clubs||1|1",
        "SpiritMushroom_DO|Consumable|None|food+produce+modded|1|50", "StaffFirecallerRing_DO|TwoHandedWeaponLeft|ElementalMagic|modded|1|1",
        "SwampMageHood_RtD|Helmet|None|modded|1|1", "SwordBronze|OneHandedWeapon|Swords||1|1", "SwordDualBronze_DO|TwoHandedWeapon|Swords|modded|1|1",
        "Torch|Torch|Clubs||1|1", "TurretBoltBloodgold|AmmoNonEquipable|None||1|100", "VC_BrawlerMeadBase|Material|None|mead+modded|2|2",
        "VC_EinherjarKeg_Mat|Material|None|modded|1|5", "VC_GoK|Consumable|None|mead+modded|1|1", "VC_GodiBrew|Consumable|None|mead+modded|1|10",
        "VC_HeidrunMilk|Consumable|None|mead+modded|1|10", "VC_IcelandicFritters|Consumable|None|food+meal+modded|1|10",
        "VC_IronfangCordialBase|Material|None|mead+modded|1|1", "VC_NoatunFeast|Material|None|modded|1|1",
        "VC_RatatoskStew|Consumable|None|food+meal+modded|1|10", "VC_Revelry|Consumable|None|mead+modded|1|1",
        "VC_TravellerPorridge|Consumable|None|food+meal+modded|1|10", "VC_UnfermentedBogButter|Material|None|mead+modded|1|5",
        "VC_UnfermentedSappedEyes|Material|None|mead+modded|1|20", "VC_ValhallaFeast_Mat|Material|None|modded|1|5",
        "VC_VorEggnog|Consumable|None|mead+modded|1|10", "VC_WinghunterPorridge|Consumable|None|food+meal+modded|1|10", "Wood|Material|None||1|50",
        "YggdrasilPorridge|Consumable|None|food+meal|1|10",
    };
    public static List<ItemFacts> Items()
    {
        var L = new List<ItemFacts>();
        foreach (var r in Rows)
        {
            var p = r.Split('|'); int stacks = int.Parse(p[4]), units = int.Parse(p[5]);
            for (int i = 0; i < stacks; i++)
            {
                int u = units / stacks + (i < units % stacks ? 1 : 0);
                var f = new ItemFacts { Prefab = p[0], Token = "$" + p[0].ToLowerInvariant(), Type = p[1], Skill = p[2], Ammo = "", Stack = u, MaxStack = u, Quality = 1 };
                foreach (var t in p[3].Split('+')) if (t.Length > 0) f.Tags.Add(t);
                L.Add(f);
            }
        }
        return L;
    }
}
