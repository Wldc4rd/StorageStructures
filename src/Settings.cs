// step 2b. Server-synced, admin-only settings for the three sizes and the paid upgrades, plus the dev self-test switch.
// Defaults from design-note-r1.md section 4 (the costs table); stations beyond the first two rows are our choice (labelled there).
using BepInEx.Configuration;
using StorageStructures.Logic;
using Jotunn.Managers;

namespace StorageStructures
{
    public sealed class SizeDef
    {
        public Size Size;
        public string Prefab, Token, Title, Desc;
        public float W, D, H;               // placeholder outer footprint in metres (fixed; a footprint is a model, not a setting)
        public string DefaultBuildCost;
        public ConfigEntry<string> BuildCost;
        public ConfigEntry<float> Health;   // 0.4.0 task C: maximum health (before the game's world-level multiplier)
    }

    public static class Settings
    {
        // Prefab names are stored in every placed piece's ZDO: never rename again (0.3.0 renamed them once; only test worlds existed).
        public static readonly SizeDef[] Sizes =
        {
            new SizeDef { Size = Size.Shed, Prefab = Names.PrefabShed, Token = Names.TokenShed, Title = "Storage shed",
                Desc = "A timber shed: 120 stacks, upgradeable to 240.", W = 4, D = 4, H = 3, DefaultBuildCost = "Wood:120,Stone:20" },
            new SizeDef { Size = Size.Storehouse, Prefab = Names.PrefabStorehouse, Token = Names.TokenStorehouse, Title = "Storehouse",
                Desc = "A storehouse: 600 stacks, upgradeable to 1,200.", W = 6, D = 8, H = 4, DefaultBuildCost = "Wood:180,RoundLog:80,Stone:60,Iron:30" },
            new SizeDef { Size = Size.Warehouse, Prefab = Names.PrefabWarehouse, Token = Names.TokenWarehouse, Title = "Warehouse",
                Desc = "A warehouse: 2,400 stacks.", W = 10, D = 12, H = 6, DefaultBuildCost = "Wood:240,RoundLog:120,Stone:100,Iron:60,BlackMetal:30" },
        };

        // Upgrades exist only inside a size: tier 0 -> 1 (shed) and 2 -> 3 (storehouse). Index = the tier reached.
        public static readonly ConfigEntry<string>[] UpgradeCost = new ConfigEntry<string>[Tiers.Count];
        public static readonly ConfigEntry<string>[] UpgradeStation = new ConfigEntry<string>[Tiers.Count];
        static readonly string[] defaultCost = { null, "RoundLog:60,FineWood:30,Bronze:10", null, "FineWood:80,Iron:40,Silver:10", null };
        static readonly string[] defaultStation = { null, "forge:1", null, "forge:2", null };

        public static ConfigEntry<SpillMode> Spill;
        public static ConfigEntry<bool> SelfTest;
        public static ConfigEntry<float> WindowDistance;

        public static SizeDef Def(Size s) => Sizes[(int)s];

        public static SizeDef ByToken(string token)
        {
            foreach (var d in Sizes) if (d.Token == token) return d;
            return null;
        }

        public static void Bind(ConfigFile config)
        {
            var synced = new ConfigurationManagerAttributes { IsAdminOnly = true };
            foreach (var d in Sizes)
                d.BuildCost = config.Bind("Sizes", d.Title + " build cost", d.DefaultBuildCost, new ConfigDescription(
                    "Materials to build it, as Prefab:amount joined by commas. Read when the piece is registered and when the value changes.", null, synced));
            foreach (var d in Sizes)
                d.Health = config.Bind("Toughness", d.Title + " health", Toughness.DefaultHealth[(int)d.Size], new ConfigDescription(
                    "Maximum health of the building (the game still multiplies it by its world-level setting). Applied to new and already "
                    + "placed buildings; a damaged building keeps its fraction of health when this changes.",
                    new AcceptableValueRange<float>(Toughness.MinHealthSetting, Toughness.MaxHealthSetting), synced));
            Spill = config.Bind("Toughness", "While it holds items", SpillMode.KeepWhileHolding, new ConfigDescription(
                "KeepWhileHolding: damage stops at 1% health and the building does not break while it holds anything. "
                + "DropInCrates: it can be destroyed and its items drop in crates like a vanilla chest. An empty building can always be destroyed.",
                null, synced));
            for (int t = 0; t < Tiers.Count; t++)
            {
                if (defaultCost[t] == null) continue;
                UpgradeCost[t] = config.Bind("Upgrades", $"Tier {t} cost", defaultCost[t], new ConfigDescription(
                    $"Materials for the upgrade to tier {t}, as Prefab:amount joined by commas; paid from the player's inventory first, then from "
                    + "what the building stores. A malformed value refuses the upgrade (never a guessed cost).", null, synced));
                UpgradeStation[t] = config.Bind("Upgrades", $"Tier {t} station", defaultStation[t], new ConfigDescription(
                    "Crafting station the player must stand in range of, as stationPrefab:level (e.g. forge:2); blank for none.", null, synced));
            }
            WindowDistance = config.Bind("Window", "Close distance", 4f, new ConfigDescription(
                "The window closes when the player is farther than this from the building's nearest surface (metres; client only).",
                new AcceptableValueRange<float>(2f, 10f)));
            SelfTest = config.Bind("Dev", "Self test", false,
                "Dedicated server only, TEST WORLDS ONLY: after world load place one piece of each size at a fixed spot, raise and fill them, "
                + "log sizes, hashes and timings, save the world; on the next start check the contents again and log SSTRUCT SELFTEST PASS/FAIL. "
                + "Does nothing when false or when not a headless server.");
        }
    }
}
