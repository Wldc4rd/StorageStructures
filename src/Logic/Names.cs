// 0.6.0 task C. Every name a PLACED building or a saved world depends on, in one place, as plain constants (no Unity).
// tests/FreezeTests.cs holds a second, literal copy of this list and fails when one of these is renamed or removed; adding is
// allowed. RESILIENCE.md section 6 says what each rename would do; README "CHANGES THAT NEED A MIGRATION" says what to do instead.
namespace StorageStructures.Logic
{
    public static class Names
    {
        // Plugin identity (BepInEx GUID = config file name = Harmony id).
        public const string Guid = "storage.structures";

        // Prefab names: stored as a hash in every placed piece's ZDO. Renaming one = the mod is absent for every such building.
        public const string PrefabShed = "sstruct_shed";
        public const string PrefabStorehouse = "sstruct_storehouse";
        public const string PrefabWarehouse = "sstruct_warehouse";
        public static readonly string[] Prefabs = { PrefabShed, PrefabStorehouse, PrefabWarehouse };

        // Container name tokens: Container.m_name on the prefab; Warehouse.Is(c) keys on them (a renamed token = our hooks skip the building).
        public const string TokenShed = "$sstruct_shed";
        public const string TokenStorehouse = "$sstruct_storehouse";
        public const string TokenWarehouse = "$sstruct_warehouse";

        // Grid: the game writes grid x and y as one byte each (ItemData.Save); Inventory.Load DROPS items at x >= width (RESILIENCE.md L3).
        public const int Width = 10;
        public const int MaxRows = 256;

        // ZDO keys (GetStableHashCode at use). All optional for reading the items (RESILIENCE.md section 5).
        public const string ZdoTier = "sstruct_tier";
        public const string ZdoRows = "sstruct_rows";
        public const string ZdoMaxHp = "sstruct_maxhp";
        public const string ZdoData = "sstruct_data";          // 0.6.0: stored-data layout version (DataVersion.cs)
        public const string ZdoSelfTest = "sstruct_selftest";
        public const string ZdoSelfTestSha = "sstruct_selftest_sha";
        public const string ZdoSelfTestCanon = "sstruct_selftest_canon";
        public const string ZdoSelfTestStacks = "sstruct_selftest_stacks";
        public const string ZdoDoor = "sstruct_door";          // 0.7.0: door state (DoorRules: 0 closed, 1 open in, -1 open out; absent = closed)
        public static readonly string[] ZdoKeys = { ZdoTier, ZdoRows, ZdoMaxHp, ZdoData, ZdoSelfTest, ZdoSelfTestSha, ZdoSelfTestCanon, ZdoSelfTestStacks, ZdoDoor };

        // Player profile custom data.
        public const string PlayerPins = "sstruct_pins";

        // RPC names (ZNetView and routed).
        public const string RpcUpgrade = "sstruct_RPC_Upgrade";
        public const string RpcBackups = "sstruct_RPC_Backups";        // 0.6.0 (E): client -> server, list
        public const string RpcBackupsReply = "sstruct_RPC_BackupsReply";
        public const string RpcRestore = "sstruct_RPC_Restore";        // 0.6.0 (E)
        public const string RpcSpill = "sstruct_RPC_Spill";            // 0.6.0 (E)
        public const string RpcEvacuate = "sstruct_RPC_Evacuate";      // 0.6.0 (F)
        public const string RpcDoor = "sstruct_RPC_Door";              // 0.7.0: user -> owner, wanted door state (src/Door.cs)
        public const string RpcItemSet = "sstruct_RPC_ItemSet";        // safe-r3: client -> server, the client's sorted item-type hashes (src/ItemSetCheck.cs)
        public const string RpcItemSetReply = "sstruct_RPC_ItemSetReply";   // safe-r3: server -> client, verdict and the missing names

        // Vanilla prefabs we lean on.
        public const string BaseChest = "piece_chest_wood";
        public const string Crate = "CargoCrate";

        // Config sections and keys (a rename resets that setting to its default; never loses items).
        public const string CfgDev = "Dev", CfgDevCommands = "Console commands", CfgDevSelfTest = "Self test";
        public const string CfgTiers = "Tiers", CfgTierStacks = "Tier {0} stacks";
        public const string CfgSizes = "Sizes", CfgSizeBuildCost = "{0} build cost";
        public const string CfgToughness = "Toughness", CfgToughHealth = "{0} health", CfgToughSpill = "While it holds items";
        public const string CfgUpgrades = "Upgrades", CfgUpgradeCost = "Tier {0} cost", CfgUpgradeStation = "Tier {0} station";
        public const string CfgWindow = "Window", CfgWindowDistance = "Close distance";
        public const string CfgCompat = "Compatibility", CfgCompatSeneaL = "Hide SeneaL UI chest panel", CfgCompatPreview = "SeneaL UI chest preview on storage buildings";
        public const string CfgDisplay = "Display", CfgDisplayShow = "Show contents", CfgDisplayDistance = "Contents distance", CfgDisplaySections = "Display sections";
        public const string CfgBackups = "Backups", CfgBackupsOn = "Enabled", CfgBackupsFolder = "Folder", CfgBackupsKeep = "Copies per building", CfgBackupsInterval = "Seconds between copies",
            CfgBackupsDropGuard = "Drop guard", CfgBackupsHeld = "Held copies per building";   // safe-r1 B
        public const string CfgGuards = "Guards", CfgGuardsItemSet = "Item set check";   // safe-r3: server-synced, admin-only

        // Console commands.
        public const string CmdFill = "sstruct_fill", CmdStat = "sstruct_stat", CmdUpgrade = "sstruct_upgrade";
        public const string CmdBackups = "sstruct_backups", CmdRestore = "sstruct_restore", CmdSpill = "sstruct_spill", CmdEvacuate = "sstruct_evacuate";
    }
}
