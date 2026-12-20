// step 2a. The default section table (design-display-r1.md section 4). Order matters: the first section whose rule
// takes an item wins, so the narrow, name-based sections come before the broad, type-based ones. Every rule is a config value
// (Plugin.BindDisplayConfig: [Display sections] <id> = <rule>); the admin can re-map any of them without a new build.
// Name lists are drawn from Storehouse's Accepts defaults (MIT, (c) 2026 Joost Liebregts) and from the game's prefab names.
namespace StorageStructures.Display
{
    public static class DefaultSections
    {
        // id, title, look (fixture family; Storehouse store it borrows from), rule
        public static readonly string[][] Rows =
        {
            new[] { "trophies", "Trophies", "trophyhall", "type:Trophy" },
            new[] { "bombs", "Bombs and fireworks", "bombcrate", "Bomb*,PT_Bomb*,VC_*Bomb,FireworksRocket_*,Sparkler" },
            new[] { "ammo", "Arrows and bolts", "arrowtubes", "type:Ammo,type:AmmoNonEquipable,TurretBolt*,Catapult_*" },
            new[] { "bows", "Bows and crossbows", "arsenalkit_bow", "type:Bow,skill:Crossbows" },
            new[] { "tools", "Tools", "utilitywall", "type:Tool,type:Torch,skill:Pickaxes,skill:Fishing" },
            new[] { "long", "Spears, polearms, two-handed weapons and staffs", "arsenalkit_long",
                "skill:Spears,skill:Polearms,type:TwoHandedWeapon,type:TwoHandedWeaponLeft,skill:ElementalMagic,skill:BloodMagic" },
            new[] { "onehanded", "Swords, axes, maces and knives", "arsenalkit_spine", "type:OneHandedWeapon" },
            new[] { "shields", "Shields", "arsenalkit_shield", "type:Shield" },
            new[] { "armour", "Armour and capes", "armorcoffer", "type:Helmet,type:Chest,type:Legs,type:Hands,type:Shoulder,!*backpack*" },
            new[] { "utility", "Trinkets, belts, backpacks and saddles", "utilitywall",
                "type:Utility,type:Trinket,type:Customization,*backpack*,Saddle*,PT_Ring_*,PT_Belt*,Belt*" },
            new[] { "pantry", "Flour, spices and uncooked dishes", "pantry", "Spice*,*Flour,BreadDough,FragrantBundle,Feast*_Material,*Uncooked*" },
            new[] { "meads", "Meads and potions", "meadrack", "tag:mead" },
            new[] { "fish", "Fish", "meatrack", "type:Fish" },
            new[] { "meat", "Meat, raw and roasted", "meatrack", "tag:meat" },
            new[] { "meals", "Meals", "larder", "tag:meal" },
            new[] { "seeds", "Seeds and cones", "rootbin", "*Seed*,Acorn,FirCone*,PineCone" },
            new[] { "produce", "Vegetables, berries, mushrooms and eggs", "rootbin", "tag:produce,ChickenEgg,VoltureEgg,AsksvinEgg" },
            new[] { "valuables", "Coins, gold and gems", "treasure",
                "Coins,AncientCoin,Gold,Amber,Ruby,AmberPearl,Gemstone*,AncientGemstone*,SilverNecklace,CrownJewel,Pot_Shard*" },
            new[] { "ore", "Ore and scrap", "orebin", "tag:ore,CopperOre,TinOre,IronOre,SilverOre,FlametalOre,FlametalOreNew,GoldOre,IronScrap,CopperScrap,BronzeScrap,BlackMetalScrap" },
            new[] { "metal", "Metal bars and smith's parts", "metalrack",
                "tag:bar,BronzeNails,IronNails,Chain,BarrelRings,MechanicalSpring,AxeHead*,ScytheHandle,CeramicPlate,CharredCogwheel,SharpeningStone,BellFragment" },
            new[] { "stone", "Stone, coal and minerals", "bunker",
                "tag:fuel,Coal,Stone,Flint,Grausten,BlackMarble,Obsidian,SulfurStone,StoneRock,PungentPebbles,BFP_Clay,Ice,Crystal" },
            new[] { "wood", "Wood", "crib", "Wood,FineWood,RoundLog,ElderBark,YggdrasilWood,Blackwood,Frostwood,Root,WrithanRoots,BarkaBranch" },
            new[] { "hides", "Hides, leather and cloth", "hiderack",
                "TrollHide,WolfPelt,LoxPelt,DeerHide,LeatherScraps,AskHide,ScaleHide,BjornHide,MooseHide,SealHide,Leatherstraps,LinenThread,JuteRed,JuteBlue,NornThread,CandleWick" },
            new[] { "apothecary", "Creature parts, bait and powders", "apothecary",
                "Feathers,Needle,GreydwarfEye,GiantBloodSack,AskBladder,WolfFang,Carapace,WolfHairBundle,ElakingHairBundle,Chitin,CelestialFeather,MooseSinew,BjornPaw,WolfClaw,MorgenHeart,Bilebag,MorgenSinew,Mandible,SerpentScale,BonemawSerpentScale,FreezeGland,MoleClaws,FishingBait*,Hook,QueenBee,DvergrNeedle,CuredSquirrelHamstring,PowderedDragonEgg,Softtissue,Larva,DragonTear" },
            new[] { "bones", "Bones and skulls", "ossuary",
                "BoneFragments,CharredBone,WitheredBone,Charredskull,HardAntler,AsksvinCarrion*,BonemawSerpentTooth,UndeadBjornRibcage,LargeBone*,GhostSkull" },
            new[] { "goo", "Tar, resin, sap and goo", "coopersrow",
                "Tar,Resin,Sap,Guck,Ooze,RoyalJelly,Honey,CharcoalResin,OozeMork,HatefulBlood,Voidplasm,BlobVial,Ectoplasm,ProustitePowder" },
            new[] { "glowing", "Cores, embers and orbs", "embercabinet",
                "Wisp,GlowWorm,FaderEmber,MemorialCoal,MoltenCore,BlackCore,FrostCore,ShieldCore,Orb*,SurtlingCore,FrozenFuel,Thunderstone,Eitr" },
            new[] { "modded", "Other mods' items", "shelf", "tag:modded" },
            new[] { "materials", "Other materials", "crates", "type:Material" },
            new[] { SectionTable.OtherId, "Other", "shelf", "all" },
        };
    }
}
