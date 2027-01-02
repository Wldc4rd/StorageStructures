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
        public const string Version = "0.9.34";   // 0.9.34: the published build after 0.9.32 (display only: a full building shows every kind, pigeonhole cabinets, the shed's wood on its beams); test file 0.9.33 was never published. 0.9.32: the published build after 0.9.24 (display only: goods the right way up, one cabinet per kind, a layout that stays); test files 0.9.25 to 0.9.31 were never published. 0.9.24: with SeneaL UI, its chest preview skips our buildings. 0.9.23: the published build after 0.9.4 (sizes of shown goods, new racks, Ctrl-click fix, delete box); test files 0.9.17 to 0.9.22 were never published. 0.9.22: test file, round 17, with the Ctrl-click lift fix. 0.9.21: test file, round 16 (client-side look only). 0.9.20: test file, the warehouse look round 15 (client-side look only). 0.9.19: test file, round 14 with its first fixes. 0.9.18: test file, the warehouse look round 14 (client-side look, two synced display settings). 0.9.17: test file, round 13. 0.9.4: the published build after 0.9.3: write guards, the join-time item-type check, the lag fix and the section units (built and tested as test files 0.9.4 to 0.9.21, never published under those numbers). 0.9.21: release candidate 2: adds the section units (0.9.5 to 0.9.16, client-side look only). 0.9.20: release candidate: write guards (0.9.17, 0.9.18) together with lag round 4 (0.9.4: one change notice per reload). 0.9.18: write guards round 2: partial-load guard, hook self-check (test file). 0.9.17: write guards after a loss on a live server (test file). 0.9.0: shown contents (Minor step: server and every client switch together). 0.9.1: cabinets (patch step, client-side look only). 0.9.2: lag round 1 (display skips identical reloads, server backup hash skip) and hover above the window (patch step). 0.9.3: item names under the crosshair, trophies on the gables, lumber in the rafters (patch step, client-side look only)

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
            // safe-r1: the write guard (no save of contents that were not loaded; adds and removes refused until loaded).
            Guard.PatchNested(harmony, Part.Guards, typeof(WriteGuardHooks), "GuardAwake", "GuardLoad", "GuardSave", "GuardAddAt", "GuardAdd", "GuardAddPos", "GuardCanAdd",
                "GuardRemove", "GuardRemoveN", "GuardRemoveOne", "GuardRemoveName", "GuardRemoveIndex", "GuardRemoveAll",
                "GuardDestroyed", "GuardMoveAll", "GuardMoveItem", "GuardMoveItemAt", "GuardStackAll",
                "GuardRemoveUnequipped", "GuardToGrave", "GuardInvLoad", "GuardInvLoad2");
            if (Guard.Report.Ok(Part.Guards)) Guard.PatchNested(harmony, Part.Guards, typeof(Tough), "ApplyDamagePatch");
            Guard.PatchNested(harmony, Part.DataVersion, typeof(DataGate), "AwakeStamp", "LoadStamp", "InteractGate");
            Guard.PatchNested(harmony, Part.Toughness, typeof(Tough), "AwakePatch");
            Guard.Patch(harmony, Part.Window, UiTypes("StorageStructures.UI.UpdateContainerPatch", "StorageStructures.UI.InventoryGuiUpdatePatch",
                "StorageStructures.UI.HidePatch", "StorageStructures.UI.HoverTextPatch", "StorageStructures.UI.RemoveMessage+RemovePiecePatch",
                "StorageStructures.UI.RemoveMessage+MessagePatch"));
            Guard.Patch(harmony, Part.SeneaL, UiTypes("StorageStructures.Compat.SeneaL+OpenResponse", "StorageStructures.Compat.SeneaL+ShowPatch",
                "StorageStructures.Compat.SeneaL+HidePatch", "StorageStructures.Compat.CtrlClickDeposit", "StorageStructures.Compat.SeneaL+AskWatch"));
            Compat.SeneaLPreview.Install(harmony);   // round 19: a picture only; its failure is one warning, never a failed part
            Guard.PatchNested(harmony, Part.Display, typeof(Display.IndexBinding), "BindOnAwake", "ForgetOnLeave");
            // 0.9.0: shelf layouts checked now (one ERROR line and no racks / shown models if they fail; storage unaffected).
            Guard.Run(Part.Shown, Display.ShownPart.Prepare);
            // Cabinets r1: one info line per item registration, how many item kinds have a cabinet store. Display only; never throws.
            try { ItemManager.OnItemsRegistered += Compat.StorehouseLists.LogCount; } catch { }
            Guard.PatchNested(harmony, Part.Commands, typeof(SelfTest), "GameStart");
            Guard.PatchNested(harmony, Part.Backups, typeof(Rescue), "GameStart");   // 0.6.0 E/F: rescue RPCs (server checks admin)
            Guard.PatchNested(harmony, Part.Guards, typeof(ItemSetCheck), "GameStart");   // safe-r3: join-time item-type check (routed RPCs + poll)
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
            // 0.9.4 lag-r2: private game members are resolved first; if one is missing the hook is not patched at all.
            // Lag round 4: then the two instructions in the game's Inventory.AddItem (one change notice per reload). If that fails the
            // part says so in one ERROR line and nothing is ever held back; the timing and the skip above go on.
            if (Guard.Run(Part.Reload, Reload.Prepare) && Guard.PatchNested(harmony, Part.Reload, typeof(Reload), "LoadWatch"))
                Guard.Run(Part.Reload, () => ReloadOnce.Install(harmony));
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
            Compat.SeneaLPreview.Bind(Config);  // round 19: SeneaL UI chest preview on our buildings (client only, off by default)
            Compat.SeneaLRecycle.Bind(Config);  // recycle r2: [Recycling] Recycle from the storage window (client only, on by default)
            Reload.Bind(Config);                  // 0.9.4 lag-r2: [Performance] (client only)
            Backups.Bind(Config);                 // 0.6.0 task D: [Backups] (server only)
            ItemSetCheck.Bind(Config);            // safe-r3: [Guards] Item set check (server decides, synced, admin-only; default on; OFF logged at start)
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
