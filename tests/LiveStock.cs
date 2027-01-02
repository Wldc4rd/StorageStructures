// A real warehouse's stock as a test fixture: 1,336 stacks of 272 kinds, one row a kind: prefab | item type | skill | tags | stacks | units.
// The names, stacks and units are read from a building copy; the TYPE, skill and tags are worked out from the name (the copy does not hold
// them), so a kind whose name misleads may sit in another section than in the game. A kind whose name the reader did not know is "Unknown<hash>".
using System.Collections.Generic;
using StorageStructures.Display;

static class LiveStock
{
    public static readonly string[] Rows =
    {
        "Unknownm134734395|Material|None||1|2", "Unknownm1598788432|Material|None||2|2", "ArmorMushroomcallerHelmet_DO|Helmet|None|modded|2|2",
        "Unknownm1968912380|Material|None||1|2", "Unknownm200532950|Material|None||3|3", "StaffTotemcallerTotem_DO|TwoHandedWeapon|ElementalMagic|modded|1|1", "SwordDualBlackmetal_DO|TwoHandedWeapon|None|modded|1|1",
        "Unknownm718791596|Material|None||5|5", "Unknownm732543638|Material|None||1|1", "Unknownm853715638|Material|None||2|59", "PlainsDualMaces|TwoHandedWeapon|None||1|1",
        "Unknown1717422631|Material|None||1|1", "Unknown1798132030|Material|None||1|3", "Unknown1853682017|Material|None||2|71", "Unknown330485270|Material|None||1|1",
        "Unknown388316152|Material|None||3|7", "Unknown753764211|Material|None||1|11", "DaggerDualIron_DO|TwoHandedWeapon|None|modded|1|1", "Unknown943653099|Material|None||1|4",
        "Unknown971942405|Material|None||1|7", "AncientSeed|Material|None||1|9", "ArmorBerserkerChest|Chest|None||2|2", "ArmorBogCultistLegs_DO|Legs|None|modded|2|2",
        "ArmorBronzeChest|Chest|None||2|2", "ArmorCaptainCape_DO|Shoulder|None|modded|1|1", "ArmorDeathcallerHelmet_DO|Helmet|None|modded|2|2",
        "ArmorEmirCape_DO|Shoulder|None|modded|1|1", "ArmorFrostcallerChest_DO|Chest|None|modded|2|2", "ArmorFrostcallerHelmet_DO|Helmet|None|modded|2|2",
        "ArmorFrostpeakHarrierLegs_DO|Legs|None|modded|2|2", "ArmorGraveMercenaryChest_DO|Chest|None|modded|1|1",
        "ArmorInspirationTrinketBlackforest_DO|Trinket|None|modded|3|3", "ArmorLoxLegs|Legs|None||1|1", "ArmorMinerBag_DO|Utility|None|modded|1|1",
        "ArmorMinerChest_DO|Chest|None|modded|4|4", "ArmorMushroomcallerChest_DO|Chest|None|modded|1|1", "ArmorMushroomcallerLegs_DO|Legs|None|modded|1|1",
        "ArmorPlagueChest_DO|Chest|None|modded|1|1", "ArmorRootLegs|Legs|None||1|1", "ArmorSailorChest_DO|Chest|None|modded|1|1",
        "ArmorSilentThornHelmet_DO|Helmet|None|modded|2|2", "ArmorTotemcallerLegs_DO|Legs|None|modded|2|2", "AtgeirBlackmetal|TwoHandedWeapon|Polearms||1|1",
        "AtgeirWood|TwoHandedWeapon|Polearms||7|7", "AxeStone|OneHandedWeapon|None||1|1", "BattleaxeWood|TwoHandedWeapon|None||1|1",
        "BlackForestClub_RtD|OneHandedWeapon|None|modded|1|1", "BlackForestDualMaces|TwoHandedWeapon|None||1|1", "BlackForestMageLegs_RtD|Legs|None|modded|2|2",
        "BlackForestSledge_RtD|TwoHandedWeapon|None|modded|1|1", "BlackForestToken_RtD|Material|None|modded|13|633", "BlackMetal|Material|None|bar|19|559",
        "BowDraugrFang|Bow|None||2|2", "BowEvoCoreSwamp_DO|Bow|None|modded|1|1", "BowHuntsman|Bow|None||1|1", "Bronze|Material|None|bar|15|437",
        "CandleWick|Material|None||1|40", "Carapace|Material|None||3|113", "ClubHeavyIronDO|TwoHandedWeapon|None||1|1", "Copper|Material|None|bar|7|205",
        "CryptKey|Material|None||2|2", "Cultivator|Tool|None||3|3", "DimEitrRemnant_DO|Material|None|modded|29|1450", "EikthyrDualDaggers|TwoHandedWeapon|None||2|2",
        "Feathers|Material|None||18|1669", "FistBjornClaw|TwoHandedWeapon|None||3|3", "FistBjornUndeadClaw|TwoHandedWeapon|None||1|1",
        "FistFenrirClaw|TwoHandedWeapon|None||2|2", "FoodEitrMountainCookieRiko_DO|Consumable|None|meal+modded|2|14", "GoblinTotem|Material|None||1|11",
        "GreydwarfEye|Material|None||13|608", "Hammer|Tool|None||2|2", "HardAntler|Material|None||1|3", "HealingStaff_T2_RtD|TwoHandedWeapon|ElementalMagic|modded|1|1",
        "HealingStaff_T3_RtD|TwoHandedWeapon|ElementalMagic|modded|1|1", "HelmetCelebration|Helmet|None||3|3", "HelmetTrollLeather|Helmet|None||2|2",
        "Iron|Material|None|bar|13|387", "Item_BloodironBar_RtD|Material|None|bar+modded|1|1", "Item_BrightsteelBar_RtD|Material|None|bar+modded|2|58",
        "Item_CelestialBronzeBar_RtD|Material|None|bar+modded|8|239", "Item_GoldBar_RtD|Material|None|bar+modded|17|484",
        "Item_MoonironBar_RtD|Material|None|bar+modded|7|190", "Item_NetheriteBar_RtD|Material|None|bar+modded|1|16",
        "Item_OrichalcumBar_RtD|Material|None|bar+modded|2|31", "Item_QuicksilverBar_RtD|Material|None|bar+modded|3|89", "KnifeChitin|OneHandedWeapon|None||2|2",
        "KnifeCopper|OneHandedWeapon|None||1|1", "MeadowsAirWand_RtD|TwoHandedWeapon|ElementalMagic|modded|1|1", "MeadowsAtgeir_RtD|TwoHandedWeapon|Polearms|modded|1|1",
        "MeadowsAxe2H_RtD|TwoHandedWeapon|None|modded|1|1", "MeadowsClub_RtD|OneHandedWeapon|None|modded|3|3", "MeadowsToken_RtD|Material|None|modded|16|755",
        "MountainArcherChest_RtD|Chest|None|modded|1|1", "MountainToken_RtD|Material|None|modded|4|169", "PT_AlloyRimeSteel|Material|None||1|1",
        "PT_AlloyWayfarer|Material|None||1|1", "PT_AmberWard|Shield|None||1|1", "PT_BombTar|OneHandedWeapon|None||1|4", "PT_BrandEikthyr|OneHandedWeapon|None||1|7",
        "PT_BrandElder|OneHandedWeapon|None||1|7", "PT_BriarWard|Shield|None||1|1", "PT_ElderEyeWard|Shield|None||1|1", "PT_EnchantScroll|Material|None||88|88",
        "PT_EnchantScrollBoss|Material|None||1|1", "PT_FirstWardenVisage|Helmet|None||6|26", "PT_GemUncutEffect|Material|None||3|12",
        "PT_GemUncutSupport|Material|None||2|5", "PT_GemUncutTrigger|Material|None||3|19", "PT_HallRoomU_BlightHall|Material|None||6|6",
        "PT_HallRoomU_MarinerTomb|Material|None||7|7", "PT_HallRoomU_MonolithHall|Material|None||12|12", "PT_HallRoom_Armory_Forest|Material|None||2|39",
        "PT_HallRoom_Armory_Mist|Material|None||1|8", "PT_HallRoom_Armory_Mountain|Material|None||1|12", "PT_HallRoom_Armory_Plains|Material|None||2|26",
        "PT_HallRoom_Armory_Swamp|Material|None||2|22", "PT_HallRoom_BossRoom_Brenna|Material|None||3|58", "PT_HallRoom_BossRoom_Forest|Material|None||1|4",
        "PT_HallRoom_BossRoom_Geirrhafa|Material|None||1|11", "PT_HallRoom_BossRoom_Meadows|Material|None||1|7", "PT_HallRoom_BossRoom_Mountain|Material|None||1|2",
        "PT_HallRoom_BossRoom_Swamp|Material|None||1|2", "PT_HallRoom_BossRoom_ZilThungr|Material|None||1|8", "PT_HallRoom_Burial_Forest|Material|None||3|42",
        "PT_HallRoom_Burial_Mountain|Material|None||1|9", "PT_HallRoom_Burial_Plains|Material|None||2|22", "PT_HallRoom_Cartographer_Forest|Material|None||2|28",
        "PT_HallRoom_Cartographer_Meadows|Material|None||4|79", "PT_HallRoom_Cartographer_Mountain|Material|None||1|6",
        "PT_HallRoom_Cartographer_Plains|Material|None||1|15", "PT_HallRoom_Cartographer_Swamp|Material|None||2|22", "PT_HallRoom_Forge_Forest|Material|None||1|16",
        "PT_HallRoom_Forge_Mist|Material|None||1|7", "PT_HallRoom_Forge_Mountain|Material|None||1|9", "PT_HallRoom_Forge_Plains|Material|None||1|17",
        "PT_HallRoom_Forge_Swamp|Material|None||1|13", "PT_HallRoom_Gemcutter_Forest|Material|None||1|13", "PT_HallRoom_Gemcutter_Mist|Material|None||1|9",
        "PT_HallRoom_Gemcutter_Plains|Material|None||1|13", "PT_HallRoom_Gemcutter_Swamp|Material|None||1|1", "PT_HallRoom_OreHall_Forest|Material|None||2|31",
        "PT_HallRoom_OreHall_Mountain|Material|None||1|6", "PT_HallRoom_OreHall_Plains|Material|None||2|22", "PT_HallRoom_OreHall_Swamp|Material|None||1|11",
        "PT_HallRoom_Treasury_Forest|Material|None||2|26", "PT_HallRoom_Treasury_Plains|Material|None||1|16", "PT_HallRoom_Treasury_Swamp|Material|None||1|16",
        "PT_IronChisel|Tool|None||2|2", "PT_Jewel_AmberOfTheFirstRoot|Material|None||3|3", "PT_Jewel_BloodSeal|Material|None||11|11",
        "PT_Jewel_ChoirOfTheUnburied|Material|None||1|1", "PT_Jewel_DuskEye|Material|None||14|14", "PT_Jewel_MirrorFacet|Material|None||1|1",
        "PT_Jewel_RootSeed|Material|None||11|11", "PT_Jewel_StormKnot|Material|None||11|11", "PT_Jewel_SunSplinter|Material|None||13|13",
        "PT_Jewel_TideShell|Material|None||14|14", "PT_MirrorTotem|Material|None||12|12", "PT_ReflectionVisage|Helmet|None||6|119", "PT_Ring_Frost|Utility|None||2|2",
        "PT_Ring_Lightning|Utility|None||1|1", "PT_Ring_Physical|Utility|None||17|17", "PT_SiegeHammer|Tool|None||2|2",
        "PT_StaffFrostboneCall|TwoHandedWeapon|ElementalMagic||1|1", "PT_StaffKindling|TwoHandedWeapon|ElementalMagic||2|2",
        "PT_StaffWarboneCall|TwoHandedWeapon|ElementalMagic||1|1", "PT_Unique_RingFirstSwarm|Utility|None||11|11", "PageArcane_DO|Material|None|modded|16|453",
        "PickaxeDualMinerIron_DO|TwoHandedWeapon|Pickaxes|modded|1|1", "PineCone|Material|None||1|1", "PlainsCore_RtD|Material|None|modded|1|2",
        "PlainsToken_RtD|Material|None|modded|6|271", "PlantSeedMountain_RtD|Material|None|modded|1|15", "PoV_TreasureMap_BlackForest|Material|None||71|71",
        "PoV_TreasureMap_Meadows|Material|None||12|12", "PoV_TreasureMap_Mountain|Material|None||35|35", "PoV_TreasureMap_Plains|Material|None||38|38",
        "PoV_TreasureMap_Swamp|Material|None||39|39", "QueenBee|Material|None||14|263", "RedPineSeeds_RtD|Material|None|modded|1|1", "ShieldSilver|Shield|None||1|1",
        "ShieldThrowingIron_DO|Shield|None|modded|1|1", "ShieldWood|Shield|None||2|2", "ShieldWoodTower|Shield|None||1|1", "Silver|Material|None|bar|16|450",
        "Softtissue|Material|None||1|16", "SpearWood|OneHandedWeapon|Spears||12|12", "SurtlingCore|Material|None||40|400",
        "SwampAssassinHelmet_RtD|Helmet|None|modded|3|3", "SwampBow_RtD|Bow|None|modded|2|2", "SwampMageCape_RtD|Shoulder|None|modded|1|1",
        "SwampMageHood_RtD|Helmet|None|modded|2|2", "SwampMonkChest_RtD|Chest|None|modded|2|2", "SwampMonkHelmet_RtD|Helmet|None|modded|2|2",
        "SwampMonkLegs_RtD|Legs|None|modded|1|1", "SwampPoisonWand_RtD|TwoHandedWeapon|ElementalMagic|modded|1|1", "SwampSledge_RtD|TwoHandedWeapon|None|modded|1|1",
        "SwampToken_RtD|Material|None|modded|4|181", "SwordBronze|OneHandedWeapon|None||2|2", "SwordSilver|OneHandedWeapon|None||1|1",
        "Thunderstone|Material|None||1|10", "Tin|Material|None|bar|5|138", "Torch|Torch|None||3|3", "TrinketBronzeHealth|Trinket|None||1|1",
        "TrinketBronzeStamina|Trinket|None||1|1", "TrophyAbomination|Trophy|None||5|29", "TrophyBjorn|Trophy|None||6|25", "TrophyBjornUndead|Trophy|None||2|6",
        "TrophyBlob|Trophy|None||5|67", "TrophyBoar|Trophy|None||8|130", "TrophyBonemass|Trophy|None||1|1", "TrophyCultist|Trophy|None||5|37",
        "TrophyDeathsquito|Trophy|None||6|113", "TrophyDeer|Trophy|None||7|86", "TrophyDragonQueen|Trophy|None||1|2", "TrophyDraugr|Trophy|None||11|257",
        "TrophyDraugrElite|Trophy|None||6|34", "TrophyEikthyr|Trophy|None||2|24", "TrophyFenring|Trophy|None||6|18", "TrophyFrostTroll|Trophy|None||5|56",
        "TrophyGhost|Trophy|None||3|8", "TrophyGjall|Trophy|None||3|4", "TrophyGoblin|Trophy|None||13|310", "TrophyGoblinBrute|Trophy|None||5|23",
        "TrophyGoblinShaman|Trophy|None||4|27", "TrophyGreydwarf|Trophy|None||25|808", "TrophyGreydwarfBrute|Trophy|None||8|91",
        "TrophyGreydwarfShaman|Trophy|None||9|152", "TrophyGrowth|Trophy|None||4|25", "TrophyHare|Trophy|None||4|27", "TrophyHatchling|Trophy|None||6|48",
        "TrophyLeech|Trophy|None||6|81", "TrophyLox|Trophy|None||5|79", "TrophyNeck|Trophy|None||15|339", "TrophySGolem|Trophy|None||5|20",
        "TrophySeeker|Trophy|None||4|43", "TrophySeekerBrute|Trophy|None||3|10", "TrophySkeleton|Trophy|None||14|378", "TrophySkeletonPoison|Trophy|None||1|2",
        "TrophySurtling|Trophy|None||4|18", "TrophyTheElder|Trophy|None||1|9", "TrophyTick|Trophy|None||4|23", "TrophyUlv|Trophy|None||6|49",
        "TrophyWolf|Trophy|None||8|103", "TrophyWraith|Trophy|None||3|9", "TrophyWrithan|Trophy|None||3|9", "Upgrader0Armor|Material|None||4|61",
        "Upgrader0Weapon|Material|None||5|100", "Upgrader1Armor|Material|None||6|114", "Upgrader1Weapon|Material|None||7|140", "Upgrader2Armor|Material|None||4|63",
        "Upgrader2Weapon|Material|None||6|107", "Upgrader3Armor|Material|None||2|37", "Upgrader3Weapon|Material|None||4|73", "Upgrader4Armor|Material|None||3|41",
        "Upgrader4Weapon|Material|None||4|73", "Upgrader5Armor|Material|None||2|21", "Upgrader5Weapon|Material|None||2|35",
        "VC_FulingMedicine|Consumable|None|mead+modded|1|10", "VC_Hammer|Tool|None|modded|1|1", "WinterPineSeeds1_RtD|Material|None|modded|1|2",
        "Wishbone|Utility|None||3|3", "Wood|Material|None||15|725", "YuleGingerbread|Material|None|modded|16|310", "YuleGumdrop|Material|None|modded|1|28",
        "YuleIcing|Material|None|modded|2|83", "YuleSnowball|Material|None|modded|2|67", "YuleTrophyGingerbreadBrute|Trophy|None|modded|2|6",
        "YuleTrophyGingerbreadWarrior|Trophy|None|modded|5|21", "odin_hammer|Tool|None|modded|6|6", "pov_staff_link_wood|TwoHandedWeapon|ElementalMagic||7|7",
    };

    public static List<ItemFacts> Items() => Items(Rows);
    public static List<ItemFacts> Items(string[] rows)
    {
        var L = new List<ItemFacts>();
        foreach (var r in rows)
        {
            var p = r.Split('|'); int stacks = int.Parse(p[4]), units = int.Parse(p[5]);
            for (int i = 0; i < stacks; i++)
            {
                int u = units / stacks + (i < units % stacks ? 1 : 0);
                var f = new ItemFacts { Prefab = p[0], Token = "$" + p[0].ToLowerInvariant(), Type = p[1], Skill = p[2], Ammo = "", Stack = u, MaxStack = System.Math.Max(1, u), Quality = 1 };
                foreach (var t in p[3].Split('+')) if (t.Length > 0) f.Tags.Add(t);
                L.Add(f);
            }
        }
        return L;
    }
}
