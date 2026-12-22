// 0.6.0 task C: the frozen names. This file is the LITERAL list as of 0.5.0 (plus the 0.6.0 additions); it must not be
// edited to make a test pass. A rename or removal in src/Logic/Names.cs (or in the places that still spell a name out) fails here.
// README "CHANGES THAT NEED A MIGRATION" explains why: a prefab name is a hash in every placed piece's ZDO, a ZDO key is how a
// placed building finds its tier, and Width is how Inventory.Load decides which items to keep (RESILIENCE.md section 6).
using System;
using System.Linq;
using StorageStructures.Logic;

static class FreezeTests
{
    public static void Run(Action<bool, string> Check)
    {
        Check(Names.Guid == "storage.structures", "FREEZE plugin GUID storage.structures");
        Check(Names.PrefabShed == "sstruct_shed" && Names.PrefabStorehouse == "sstruct_storehouse" && Names.PrefabWarehouse == "sstruct_warehouse",
            "FREEZE prefab names sstruct_shed / sstruct_storehouse / sstruct_warehouse");
        Check(Names.Prefabs.SequenceEqual(new[] { "sstruct_shed", "sstruct_storehouse", "sstruct_warehouse" }), "FREEZE prefab list order (Size enum order)");
        Check(Names.TokenShed == "$sstruct_shed" && Names.TokenStorehouse == "$sstruct_storehouse" && Names.TokenWarehouse == "$sstruct_warehouse",
            "FREEZE container tokens $sstruct_*");
        Check(Names.Width == 10 && Names.MaxRows == 256, "FREEZE grid width 10, max rows 256 (Inventory.Load drops items at x >= width)");
        Check(Names.ZdoTier == "sstruct_tier" && Names.ZdoRows == "sstruct_rows" && Names.ZdoMaxHp == "sstruct_maxhp" && Names.ZdoData == "sstruct_data",
            "FREEZE ZDO keys sstruct_tier / sstruct_rows / sstruct_maxhp / sstruct_data");
        Check(Names.ZdoSelfTest == "sstruct_selftest" && Names.ZdoSelfTestSha == "sstruct_selftest_sha" && Names.ZdoSelfTestCanon == "sstruct_selftest_canon"
            && Names.ZdoSelfTestStacks == "sstruct_selftest_stacks", "FREEZE self-test ZDO keys");
        var zdo = new[] { "sstruct_tier", "sstruct_rows", "sstruct_maxhp", "sstruct_data", "sstruct_selftest", "sstruct_selftest_sha", "sstruct_selftest_canon", "sstruct_selftest_stacks" };
        Check(zdo.All(k => Names.ZdoKeys.Contains(k)), "FREEZE every 0.5.0/0.6.0 ZDO key is still in Names.ZdoKeys (adding is fine)");
        Check(Names.ZdoDoor == "sstruct_door" && Names.ZdoKeys.Contains("sstruct_door") && Names.RpcDoor == "sstruct_RPC_Door", "FREEZE 0.7.0 door key sstruct_door and RPC sstruct_RPC_Door");
        Check(Names.PlayerPins == "sstruct_pins", "FREEZE player custom data key sstruct_pins");
        Check(Names.RpcUpgrade == "sstruct_RPC_Upgrade", "FREEZE RPC sstruct_RPC_Upgrade");
        Check(Names.RpcItemSet == "sstruct_RPC_ItemSet" && Names.RpcItemSetReply == "sstruct_RPC_ItemSetReply" && Names.CfgGuards == "Guards" && Names.CfgGuardsItemSet == "Item set check",
            "FREEZE safe-r3 RPC names sstruct_RPC_ItemSet / sstruct_RPC_ItemSetReply and the [Guards] Item set check key");
        Check(Names.RpcBackups == "sstruct_RPC_Backups" && Names.RpcBackupsReply == "sstruct_RPC_BackupsReply" && Names.RpcRestore == "sstruct_RPC_Restore"
            && Names.RpcSpill == "sstruct_RPC_Spill" && Names.RpcEvacuate == "sstruct_RPC_Evacuate", "FREEZE 0.6.0 RPC names");
        Check(Names.BaseChest == "piece_chest_wood" && Names.Crate == "CargoCrate", "FREEZE vanilla prefabs piece_chest_wood / CargoCrate");
        Check(Names.CmdFill == "sstruct_fill" && Names.CmdStat == "sstruct_stat" && Names.CmdUpgrade == "sstruct_upgrade", "FREEZE 0.5.0 commands");
        Check(Names.CmdBackups == "sstruct_backups" && Names.CmdRestore == "sstruct_restore" && Names.CmdSpill == "sstruct_spill" && Names.CmdEvacuate == "sstruct_evacuate",
            "FREEZE 0.6.0 commands");
        // Config: a rename only resets a setting, but admins' files must keep working.
        Check(Names.CfgDev == "Dev" && Names.CfgDevCommands == "Console commands" && Names.CfgDevSelfTest == "Self test", "FREEZE [Dev] keys");
        Check(Names.CfgTiers == "Tiers" && Names.CfgTierStacks == "Tier {0} stacks", "FREEZE [Tiers] Tier N stacks");
        Check(Names.CfgSizes == "Sizes" && Names.CfgSizeBuildCost == "{0} build cost", "FREEZE [Sizes] <Title> build cost");
        Check(Names.CfgToughness == "Toughness" && Names.CfgToughHealth == "{0} health" && Names.CfgToughSpill == "While it holds items", "FREEZE [Toughness] keys");
        Check(Names.CfgUpgrades == "Upgrades" && Names.CfgUpgradeCost == "Tier {0} cost" && Names.CfgUpgradeStation == "Tier {0} station", "FREEZE [Upgrades] keys");
        Check(Names.CfgWindow == "Window" && Names.CfgWindowDistance == "Close distance", "FREEZE [Window] Close distance");
        Check(Names.CfgCompat == "Compatibility" && Names.CfgCompatSeneaL == "Hide SeneaL UI chest panel", "FREEZE [Compatibility] key");
        Check(Names.CfgDisplay == "Display" && Names.CfgDisplayShow == "Show contents" && Names.CfgDisplayDistance == "Contents distance" && Names.CfgDisplaySections == "Display sections",
            "FREEZE [Display] keys");
        Check(Names.CfgBackups == "Backups" && Names.CfgBackupsOn == "Enabled" && Names.CfgBackupsFolder == "Folder" && Names.CfgBackupsKeep == "Copies per building"
            && Names.CfgBackupsInterval == "Seconds between copies", "FREEZE [Backups] keys (0.6.0)");
        // The tier ladder a placed building's stored tier is read against.
        Check(Tiers.Min(Size.Shed) == 0 && Tiers.Max(Size.Shed) == 1 && Tiers.Min(Size.Storehouse) == 2 && Tiers.Max(Size.Storehouse) == 3
            && Tiers.Min(Size.Warehouse) == 4 && Tiers.Max(Size.Warehouse) == 4, "FREEZE tier ranges shed 0-1, storehouse 2-3, warehouse 4 (a stored tier means the same forever)");
        Check((int)Size.Shed == 0 && (int)Size.Storehouse == 1 && (int)Size.Warehouse == 2, "FREEZE Size enum values");
        Check(DataVersion.Current >= 1, "data version is at least 1 (never reset)");
    }
}
