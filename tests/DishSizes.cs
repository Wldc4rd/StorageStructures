// Ground-model sizes (x, y, z in metres) of the food kinds in the size logs of the test games (rounds 3 to 17): prefab | x | y | z; of two sizes the larger.
static class DishSizes
{
    public static readonly string[] Served =
    {
        "CookedAsksvinMeat|0.372|0.580|0.854", "CookedDeerMeat|0.280|0.094|0.430", "CookedFaeWolfMeat_RtD|0.389|0.245|0.957",
        "CookedMeat|0.285|0.260|0.616", "CookedSealBlubber|0.344|0.176|0.538", "FeastAshlands_Material|1.650|1.175|1.507", "FeastDeepNorth_Material|2.377|1.417|1.311",
        "FeastSwamps_Material|3.656|0.571|1.637", "FishCooked|0.315|0.355|0.591", "FishCooked11_RtD|0.242|0.486|0.802", "FishCooked3_RtD|0.331|0.717|1.741",
        "FishCooked5_RtD|0.395|0.412|1.412", "FishCooked6_RtD|0.221|0.397|0.918", "FishCooked9_RtD|0.697|0.754|0.929", "FishSoup|0.612|0.187|0.612",
        "FishWraps3_RtD|0.379|0.210|0.571", "FishWraps4_RtD|0.379|0.210|0.571", "FishWraps5_RtD|0.379|0.210|0.571", "FishWraps8_RtD|0.379|0.210|0.571",
        "FoodEitrBlackforestCookieRiko_DO|0.185|0.043|0.165", "FoodEitrMountainCookieRiko_DO|0.185|0.043|0.165", "FoodEitrSwampDessert_DO|0.521|0.258|0.523",
        "Item_Soup_Miso_RtD|0.226|0.100|0.223", "Item_Stew_Pumpkin_RtD|0.217|0.100|0.214", "LoxPie|0.775|0.246|0.770", "MeatPlatter|0.900|0.203|0.506",
        "MeatballsMashedPoteitr|0.599|0.159|0.599", "MinceMeatSauce|0.590|0.148|0.566", "MisthareSupremeUncooked|0.564|0.210|0.589", "MushroomOmelette|0.564|0.163|0.564",
        "PiquantPie|0.759|0.182|0.698", "SOnionSoup_RtD|0.632|0.351|0.521", "Salad|0.576|0.358|0.662", "Sausages|0.612|0.131|0.783", "SeaMonsterStew_RtD|0.546|0.199|0.546",
        "SealSoup|0.495|0.324|0.495", "SerpentStew|0.546|0.199|0.546", "SharkMeatCooked_RtD|1.251|0.752|1.336",
        "SweetFishWithCarrot|0.623|0.265|0.415",
        "SweetFishWithOnion|0.623|0.265|0.415", "VC_Aeblekage|0.704|0.306|0.697", "VC_Aebleskiver|0.872|0.239|0.841", "VC_AegirOffering|3.219|1.154|2.103",
        "VC_AegirOffering_Mat|3.220|1.154|2.082", "VC_AlfablotStew|0.473|0.205|0.473", "VC_Biksemad|0.507|0.100|0.522", "VC_Blodpolse|0.904|0.396|0.377",
        "VC_BloodmoonStew|0.546|0.199|0.546", "VC_BloodyBroth|0.308|0.137|0.308", "VC_BoarStew|0.473|0.205|0.473", "VC_BonemawChowder|0.473|0.205|0.473",
        "VC_BonemawHakarl|0.430|0.379|0.443", "VC_BonemawStew|0.546|0.199|0.546", "VC_ChickenBucket|0.686|0.627|0.737", "VC_ColdCuredNeck|0.328|0.122|0.247",
        "VC_CrispyPuffers|0.465|0.151|0.484", "VC_CuredPork|0.256|0.102|0.374", "VC_FineMeatPie|0.660|0.141|0.645", "VC_FulingRootStew|0.469|0.184|0.469",
        "VC_GlazedCarrots|0.721|0.385|0.751", "VC_GlazedCod|0.579|0.219|0.733", "VC_GlowingStew|0.473|0.205|0.473", "VC_Gravlaks|0.585|0.095|0.428",
        "VC_GrouperPottage|0.473|0.205|0.473", "VC_HareJerky|0.235|0.058|0.394", "VC_HatchlingSoup|0.473|0.205|0.473", "VC_HeavyFishStew|0.473|0.205|0.473",
        "VC_HrodvitnirStewpot|0.525|0.223|0.680", "VC_HunterStew|0.546|0.199|0.546", "VC_HuskarlLox|0.915|0.397|1.147", "VC_JarlSearedMeat|0.720|0.173|0.718",
        "VC_KettleWorms|0.628|0.092|0.589", "VC_LoxHam|0.604|0.525|1.038", "VC_Lutefisk|0.427|0.031|0.317", "VC_LyngbakrChowder|0.546|0.199|0.546",
        "VC_MagmafishSkewer|1.042|1.372|0.582", "VC_MarinatedBerries|0.611|0.189|0.611", "VC_MistyFondue|0.308|0.137|0.308", "VC_ModsognirBanquet_Mat|1.479|0.735|1.474",
        "VC_MorgenJerky|0.374|0.040|0.673", "VC_Morrpolse|0.681|0.417|0.394", "VC_MushroomSoup|0.308|0.137|0.308", "VC_MyrkalfarStew|0.546|0.199|0.546",
        "VC_NeckSoup|0.308|0.137|0.308", "VC_NeckStew|0.473|0.205|0.473", "VC_Ollebrod|0.546|0.199|0.546", "VC_PeasantDagmal|0.840|0.454|1.096", "VC_PerryBroth|0.473|0.205|0.473",
        "VC_PikeFillets|0.508|0.050|0.371", "VC_PorkRibs|0.626|0.144|0.653", "VC_Pottage|0.473|0.205|0.473", "VC_RatatoskrDesire|0.564|0.210|0.564",
        "VC_Rommegrot|0.546|0.199|0.546", "VC_SappedEyes|0.273|0.432|0.273", "VC_SauteMushrooms|0.419|0.064|0.419", "VC_ShroomChowder|0.473|0.205|0.473",
        "VC_SkilfingarMeal_Mat|2.132|1.773|2.132", "VC_SmokedBird|0.380|0.233|0.516", "VC_SmokedBoar|0.285|0.260|0.616", "VC_SmokedBonemaw|0.959|0.651|1.429",
        "VC_SmokedChicken|0.429|0.120|0.287", "VC_SmokedFish|0.315|0.355|0.591", "VC_SmokedKraken|1.934|0.465|1.788", "VC_SmokedLoxHam|0.604|0.532|1.600",
        "VC_SmokedSausages|0.612|0.131|0.783", "VC_StuffedTurnips|0.845|0.615|0.842", "VC_SweetPorridge|0.361|0.237|0.308", "VC_TrollJerky|0.496|0.124|0.614",
        "VC_TunaWHerbs|0.799|0.174|0.412", "VC_UnbakedOozedSerpent|0.665|0.321|0.722", "VC_UnbakedRaspberryPie|0.564|0.204|0.564", "VC_UnbakedStuffedHeart|0.665|0.542|0.706",
        "VC_UncookedHuskarlLox|0.662|0.165|1.124", "VC_UncookedJuggedHare|0.430|0.248|0.430", "VC_UncookedJuggedNeck|0.430|0.248|0.430", "VC_UncookedPorkRibs|0.419|0.138|0.647",
        "VC_UncuredMorrpolse|0.615|0.129|0.293", "VC_UnfermentedPickledBerries|0.473|0.205|0.473", "VC_UnfermentedSappedEyes|0.473|0.205|0.473",
        "VC_VarangianDagmal|1.250|0.486|0.845", "VC_VegetableSoup|0.546|0.199|0.546", "VC_VigridrSkause|0.473|0.205|0.473", "VC_VikingStew|0.546|0.199|0.546",
        "VC_WinghunterPorridge|0.473|0.205|0.473", "VC_WolfSalami|1.018|0.245|0.264", "VC_WolfWraps|0.391|0.194|0.785", "VC_WrappedTetra|0.531|0.241|0.731",
        "VC_YdalirStew_Mat|1.353|0.759|1.319", "WolfMeatSkewer|0.146|0.169|0.765",
    };
    public static readonly string[] Raw =
    {
        "AsksvinMeat|0.372|0.580|0.854", "BarleyFlour|0.386|0.695|0.627", "Blueberries|0.309|0.254|0.303", "BreadDough|0.386|0.194|0.520", "BugMeat|1.281|0.409|0.446",
        "Meat_Crab_RtD|0.325|0.033|0.190", "Meat_Turtle_RtD|0.325|0.033|0.190", "MushroomYellow|0.298|0.306|0.275", "NeckTail|0.219|0.270|0.650", "RawMeat|0.285|0.260|0.616",
        "Vegetable_Chantenay_RtD|0.125|0.401|0.123", "Vegetable_Pumpkin_RtD|0.572|0.458|0.576", "Vegetable_RedBeet_RtD|0.132|0.396|0.133",
        "Vegetable_RiceSack_RtD|0.286|0.220|0.219", "Vegetable_Tomato_RtD|0.134|0.144|0.136", "Vegetable_Watermelon_RtD|0.388|0.369|0.388",
    };
}
