// storage core (step 1a), display index (2a), window, paid upgrades, three sizes and self-test (2b). Native Containers,
// 10 columns, rows by tier.
// Own GUID, own prefab and token names; nothing is shared with Storehouse (whose source was read for the Container.Awake
// size idea only, MIT). Dev build: not run anywhere yet.
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using Jotunn.Utils;
using StorageStructures.Logic;
using UnityEngine;

namespace StorageStructures
{
    [BepInPlugin(Guid, "Storage Structures", Version)]
    [BepInDependency(Jotunn.Main.ModGuid)]
    // 0.5.0: load after SeneaL UI when it is installed; the mod runs unchanged without it (Compat/SeneaL.cs).
    [BepInDependency(Compat.SeneaL.ApiGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Compat.SeneaL.UiGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Compat.StorehouseLists.Guid, BepInDependency.DependencyFlags.SoftDependency)]   // cabinets: read its accept lists when present
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = Names.Guid;
        public const string Version = "0.9.3";   // 0.9.0: shown contents (Minor step: server and every client switch together). 0.9.1: cabinets (patch step, client-side look only). 0.9.2: lag round 1 (display skips identical reloads, server backup hash skip) and hover above the window (patch step). 0.9.3: item names under the crosshair, trophies on the gables, lumber in the rafters (patch step, client-side look only)

        // Prefab and token names are ours alone. A prefab name is stored in every placed piece's ZDO: never rename it.
        public const string BaseChest = Names.BaseChest;   // cloned for its components; its look is replaced (Models.cs) or, as fallback, scaled

        public const int Width = Names.Width;     // fixed forever: rows grow, columns never change
        public const int MaxRows = Names.MaxRows;  // ItemData.Save writes grid x and y as one byte each (game code)

        internal static BepInEx.Logging.ManualLogSource Log;
        internal static ConfigEntry<int>[] TierCapacity;
        internal static ConfigEntry<bool> DevCommands;
        internal static readonly int[] DefaultCapacity = { 120, 240, 600, 1200, 2400 };

        Harmony harmony;

        // 0.6.0 (RESILIENCE.md, task A): every part runs under Guard.Run and Harmony classes are patched PER PART in priority order,
        // so one failing part logs one ERROR line with its consequence and the rest still loads. Order: config, prefabs (hooked, run
        // when Jotunn says vanilla prefabs are there), the size hooks, the no-spill guards, then everything else. A failed size
        // part makes every building read-only-safe (Guard.Refusal). The self-check line at the end says which parts are active.
        void Awake()
        {
            Log = Logger;
            Guard.Run(Part.Config, BindConfig);
            Guard.Run(Part.Prefabs, () => PrefabManager.OnVanillaPrefabsAvailable += AddPieces);
            harmony = new Harmony(Guid);
            Guard.PatchNested(harmony, Part.Size, typeof(Warehouse), "ContainerAwake", "ContainerLoad");
            Guard.PatchNested(harmony, Part.Guards, typeof(Warehouse), "ContainerCanBeRemoved");
            if (Guard.Report.Ok(Part.Guards)) Guard.PatchNested(harmony, Part.Guards, typeof(Tough), "ApplyDamagePatch");
            Guard.PatchNested(harmony, Part.DataVersion, typeof(DataGate), "AwakeStamp", "LoadStamp", "InteractGate");
            Guard.PatchNested(harmony, Part.Toughness, typeof(Tough), "AwakePatch");
            Guard.Patch(harmony, Part.Window, UiTypes("StorageStructures.UI.UpdateContainerPatch", "StorageStructures.UI.InventoryGuiUpdatePatch",
                "StorageStructures.UI.HidePatch", "StorageStructures.UI.HoverTextPatch", "StorageStructures.UI.RemoveMessage+RemovePiecePatch",
                "StorageStructures.UI.RemoveMessage+MessagePatch"));
            Guard.Patch(harmony, Part.SeneaL, UiTypes("StorageStructures.Compat.SeneaL+OpenResponse", "StorageStructures.Compat.SeneaL+ShowPatch",
                "StorageStructures.Compat.SeneaL+HidePatch", "StorageStructures.Compat.CtrlClickDeposit"));
            Guard.PatchNested(harmony, Part.Display, typeof(Display.IndexBinding), "BindOnAwake");
            // 0.9.0: shelf layouts checked now (one ERROR line and no racks / shown models if they fail; storage unaffected).
            Guard.Run(Part.Shown, Display.ShownPart.Prepare);
            // Cabinets r1: one info line per item registration, how many item kinds have a cabinet store. Display only; never throws.
            try { ItemManager.OnItemsRegistered += Compat.StorehouseLists.LogCount; } catch { }
            Guard.PatchNested(harmony, Part.Commands, typeof(SelfTest), "GameStart");
            Guard.PatchNested(harmony, Part.Backups, typeof(Rescue), "GameStart");   // 0.6.0 E/F: rescue RPCs (server checks admin)
            // Always registered: each command checks DevCommands when it runs (Dev.Gate), so a client whose own file says false still
            // gets the command once the server (admin-only synced setting) turns it on. The game still treats them as cheats (IsCheat).
            Guard.Run(Part.Commands, () =>
            {
                CommandManager.Instance.AddConsoleCommand(new FillCommand());
                CommandManager.Instance.AddConsoleCommand(new StatCommand());
                CommandManager.Instance.AddConsoleCommand(new UpgradeCommand());
                CommandManager.Instance.AddConsoleCommand(new BackupsCommand());    // 0.6.0 E/F (admin, not cheats)
                CommandManager.Instance.AddConsoleCommand(new RestoreCommand());
                CommandManager.Instance.AddConsoleCommand(new SpillCommand());
                CommandManager.Instance.AddConsoleCommand(new EvacuateCommand());
            });
            Guard.Run(Part.Backups, () => Backups.Start(this));
            Guard.PatchLeftovers(harmony);
            Log.LogInfo($"Storage Structures {Version} loaded; tiers {string.Join("/", Capacities())}.");
            Log.LogInfo(Guard.Report.Summary(Version));
            if (Guard.Report.Failed > 0) Log.LogError(Guard.Report.Summary(Version));
        }

        static System.Type[] UiTypes(params string[] names)
        {
            var list = new List<System.Type>();
            foreach (var n in names) list.Add(typeof(Plugin).Assembly.GetType(n) ?? throw new System.TypeLoadException(n));
            return list.ToArray();
        }

        void OnDestroy() => harmony?.UnpatchSelf();

        void BindConfig()
        {
            // IsAdminOnly: Jotunn syncs these from the server to every client and locks them for non-admins.
            var synced = new ConfigurationManagerAttributes { IsAdminOnly = true };
            DevCommands = Config.Bind("Dev", "Console commands", false, new ConfigDescription(
                "Allow sstruct_fill, sstruct_stat and sstruct_upgrade (test worlds only; they are also cheat commands, so the game wants devcommands too). "
                + "Server-synced and admin-only: the server's value decides on every client, at run time.", null, synced));
            TierCapacity = new ConfigEntry<int>[DefaultCapacity.Length];
            for (int i = 0; i < DefaultCapacity.Length; i++)
            {
                TierCapacity[i] = Config.Bind("Tiers", $"Tier {i} stacks", DefaultCapacity[i],
                    new ConfigDescription($"Stack slots at tier {i} (rounded up to whole rows of {Width}; at most {Width * MaxRows}). "
                        + "Lowering a value never shrinks a placed warehouse below the rows its items occupy.",
                        new AcceptableValueRange<int>(Width, Width * MaxRows), synced));
            }
            Display.DisplayConfig.Bind(Config);
            Compat.SeneaL.Bind(Config);         // 0.5.0: [Compatibility] (client only)
            Compat.SeneaL.BindDeposit(Config);  // 0.8.5: deposit buttons keep inventory mods' slot rows (client only)
            Compat.SeneaLHover.Bind(Config);    // item detail r1: SeneaL UI item card on row hover (client only, off by default)
            Compat.SeneaLRecycle.Bind(Config);  // recycle r2: [Recycling] Recycle from the storage window (client only, on by default)
            Backups.Bind(Config);                 // 0.6.0 task D: [Backups] (server only)
            Settings.Bind(Config);                // step 2b: sizes, build and upgrade costs (admin-only, synced), window, self-test   // step 2a: the section table (admin-only, synced) and the client's draw settings
        }

        public static bool DevCommandsOn => DevCommands != null && DevCommands.Value;

        public static int TierCount => DefaultCapacity.Length;

        public static IEnumerable<int> Capacities()
        {
            for (int i = 0; i < TierCount; i++) yield return Capacity(i);
        }

        public static int Capacity(int tier)
        {
            tier = Mathf.Clamp(tier, 0, TierCount - 1);
            int value = TierCapacity?[tier]?.Value ?? DefaultCapacity[tier];
            return Mathf.Clamp(value, Width, Width * MaxRows);
        }

        public static int Rows(int tier) => Mathf.Clamp((Capacity(tier) + Width - 1) / Width, 1, MaxRows);

        void AddPieces()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= AddPieces;
            // Jotunn SafeInvokes this event (an exception here is a Jotunn warning); Guard makes it OUR error line with the consequence.
            Guard.Run(Part.Prefabs, Pieces.Register);
            Log.LogInfo(Guard.Report.Summary(Version));
        }
    }
}
