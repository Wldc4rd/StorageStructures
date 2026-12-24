// Ground-model sizes (x, y, z in metres) of more kinds of the test stocks, from the size logs of the test games (rounds 2 to 16): prefab | x | y | z.
// Apart from MeasuredSizes, whose kinds the planner tests count on.
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

static class GroundSizes
{
    public static readonly string[] Rows =
    {
        "Amber|0.272|0.136|0.380", "AncientCoin|0.494|0.073|0.482", "ArmorCrusaderChest_DO|0.564|0.272|0.589", "ArmorPlagueBelt_DO|0.421|0.400|0.527",
        "ArrowFlint|0.176|0.302|1.839", "ArrowWood|0.113|0.228|1.716", "AskBladder|0.384|0.360|0.407", "AskHide|0.570|0.487|1.718",
        "AsksvinCarrionNeck|1.074|0.883|0.261", "AsksvinCarrionRibcage|0.982|0.975|0.925", "AsksvinCarrionSkull|0.765|0.445|0.580",
        "AsksvinMeat|0.372|0.580|0.854", "AxeHead2|0.266|0.048|0.227", "BarkaBranch|3.035|0.480|0.887", "BarleyFlour|0.386|0.695|0.627",
        "BarrelRings|0.910|0.169|0.914", "BeechSeeds|0.395|0.352|0.391", "BellFragment|0.912|0.935|0.480", "Bilebag|1.135|0.741|1.070",
        "BjornHide|0.677|0.578|2.043", "BlackMarble|0.494|0.590|0.456", "BlackMetal|0.305|0.124|0.623", "Blackwood|0.352|0.207|2.102",
        "BlobVial|0.215|0.412|0.215", "Blueberries|0.309|0.254|0.303", "BreadDough|0.386|0.194|0.520", "Bronze|0.305|0.124|0.623",
        "BronzeNails|0.592|0.254|0.694", "BronzeScrap|0.350|0.220|0.634", "BugMeat|1.281|0.409|0.446", "Carapace|0.785|0.486|0.747",
        "CarrotSeeds|0.239|0.061|0.240", "CelestialFeather|0.404|0.030|1.117", "CeramicPlate|0.381|0.046|0.240", "Chain|0.121|0.673|0.121",
        "CharredCogwheel|1.135|0.399|1.135", "Charredskull|0.273|0.315|0.360", "ChickenMeat|0.429|0.120|0.287", "Cloudberry|0.216|0.248|0.266",
        "Coal|0.313|0.333|0.534", "Coins|0.318|0.108|0.362", "Copper|0.305|0.124|0.623", "DaggerDualIron_DO|0.237|0.023|0.532", "Dandelion|0.625|0.480|0.496",
        "DeerHide|0.445|0.326|2.453", "DeerMeat|0.280|0.094|0.430", "DragonTear|0.700|0.700|0.700", "Eitr|0.200|0.200|0.200",
        "ElakingHairBundle|0.490|0.236|0.391", "ElderBark|0.589|0.122|1.695", "Entrails|0.593|0.252|0.588", "FeastAshlands_Material|1.650|1.175|1.507",
        "FeastDeepNorth_Material|2.377|1.417|1.311", "FeastMeadows_Material|2.193|0.682|1.244", "FeastMountains_Material|1.636|0.682|1.039",
        "FeastPlains_Material|2.228|0.516|1.788", "FeastSwamps_Material|3.656|0.571|1.637", "FelmetalBar_RtD|0.305|0.124|0.623",
        "Fiddleheadfern|0.340|0.335|0.396", "FirCone|0.339|0.858|0.339", "Flametal|0.305|0.124|0.623", "FlametalOre|0.790|0.669|0.925",
        "FlametalOreNew|1.273|0.783|1.278", "Flint|0.322|0.194|0.651", "FreezeGland|0.521|0.243|0.555", "FreshSeaweed|0.201|0.606|0.186",
        "FrostCore|0.717|0.598|0.713", "Frostwood|0.399|0.329|2.071", "GemstoneBlue|0.263|0.061|0.241", "GoblinTotem|0.395|0.741|0.302",
        "Gold|0.305|0.124|0.623", "Grausten|1.022|0.461|0.539", "Guck|0.519|0.418|0.480", "Honey|0.453|0.135|0.594", "Hook|0.234|0.277|1.193",
        "Iron|0.305|0.124|0.623", "IronNails|0.592|0.254|0.694", "IronScrap|0.350|0.220|0.634", "Item_ZincBar_RtD|0.305|0.124|0.623",
        "Item_ZincOre_RtD|0.510|0.464|0.638", "KaleSeeds|0.163|0.055|0.137", "LeatherScraps|0.843|0.178|0.838", "LinenThread|0.172|0.582|0.182",
        "Lingonberry|0.196|0.196|0.272", "MWL_skillBook_Sneak_bookTier1|0.454|0.402|0.186", "Mandible|0.414|0.258|1.088", "MapleSeed_RtD|0.764|0.775|0.944",
        "MeadEitrMinor|0.222|0.375|0.216", "MeadFrostResist|0.161|0.437|0.401", "MeadHealthMinor|0.184|0.285|0.189", "MeadLightfoot|0.270|0.397|0.289",
        "MeadPoisonResist|0.165|0.446|0.296", "MeadStaminaMinor|0.117|0.316|0.210", "MeadTasty|0.136|0.372|0.341", "MeatPlatterUncooked|0.900|0.203|0.506",
        "MemorialCoal|0.445|0.603|0.444", "MisthareSupremeUncooked|0.564|0.210|0.589", "MoleClaws|0.935|0.252|0.446", "MorgenHeart|0.324|0.370|0.278",
        "Mushroom|0.357|0.368|0.330", "MushroomYellow|0.298|0.306|0.275", "NeckTail|0.219|0.270|0.650", "OatFlour|0.435|0.304|0.404",
        "Obsidian|0.542|0.149|0.628", "OnionSeeds|0.276|0.047|0.284", "OrbThunderBlood|0.277|0.277|0.277", "PT_GemUncutSupport|0.229|0.107|0.364",
        "PT_GemUncutTrigger|0.229|0.107|0.364", "PT_GlyphMemory|0.322|0.194|0.651", "PT_HallRoom_Gemcutter_Mountain|0.530|0.321|0.502",
        "PT_SeedLingonberry|0.239|0.061|0.240", "PT_SeedRaspberry|0.239|0.061|0.240", "PT_SeedThistle|0.239|0.061|0.240", "PlainsCore_RtD|0.700|0.700|0.700",
        "PlantSeedMistlands_RtD|0.146|0.274|0.163", "PungentPebbles|0.249|0.072|0.249", "Raspberry|0.197|0.273|0.217", "RawMeat|0.285|0.260|0.616",
        "RedPineSeeds_RtD|0.395|0.643|0.395", "Resin|0.519|0.418|0.480", "RoundLog|2.218|0.518|0.551", "Ruby|0.229|0.107|0.364", "SaddleLox|1.023|1.129|1.645",
        "ScaleHide|0.403|0.345|1.217", "Seed_Cucumber_RtD|0.063|0.052|0.225", "SerpentMeat|1.251|0.752|1.336", "SerpentScale|0.516|0.098|0.749",
        "ShieldCore|0.261|0.545|0.343", "Silver|0.305|0.124|0.623", "SilverNecklace|0.366|0.063|0.709", "Softtissue|0.738|0.493|0.774",
        "SpiceAshlands|0.329|0.096|0.340", "SpiceForests|0.329|0.096|0.340", "SpiceMountains|0.329|0.096|0.340", "SpicePlains|0.329|0.096|0.340",
        "Stone|0.530|0.321|0.502", "StoneRock|0.651|0.475|0.673", "StorehouseBoard|0.220|0.060|0.900", "Thistle|0.322|0.914|0.280", "Tin|0.305|0.124|0.623",
        "TrophyGjall|1.826|1.022|3.915", "TrophySeekerBrute|1.310|0.826|2.519", "TrophyTick|0.297|0.262|0.566", "Turnip|0.595|0.935|0.595",
        "TurretBolt|0.333|0.385|2.930", "Upgrader5Armor|0.221|0.413|0.165", "VC_BonemawStew|0.546|0.199|0.546", "VC_HerbalRemedy|0.202|0.166|0.204",
        "VC_ShroomMead|0.225|0.400|0.334", "VC_TyrBoozyMead|0.342|0.341|0.256", "VC_VitkiMead|0.365|0.599|0.363", "Vegetable_Corn_RtD|0.147|0.422|0.173",
        "VikingCupcakeUncooked|0.270|0.182|0.265", "WinterPineSeeds1_RtD|0.395|0.643|0.395", "Wisp|0.100|0.100|0.100", "WitheredBone|0.410|0.366|1.982",
        "WolfFang|0.075|0.437|0.167", "WolfHairBundle|0.988|0.438|0.668", "WrithanRoots|0.356|0.230|0.783", "YggdrasilWood|2.093|0.342|0.374",
    };
    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    static readonly Dictionary<string, (float x, float y, float z)> by = Rows.Select(r => r.Split('|')).ToDictionary(p => p[0], p => (F(p[1]), F(p[2]), F(p[3])));
    public static (float x, float y, float z)? Of(string prefab) => MeasuredSizes.Of(prefab) ?? (by.TryGetValue(prefab, out var v) ? v : ((float, float, float)?)null);
}
