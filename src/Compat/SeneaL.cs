// 0.5.0 task A (COMPAT.md section 1, conflict C1). SeneaL UI as a SOFT dependency: nothing here references a SeneaL type.
// Presence is read at run time from BepInEx (Chainloader.PluginInfos, by GUID); no SeneaL API call is made at all, so there is no
// reference (direct or by reflection) that a changed API could break: if SeneaL changes how it decides to show its panel, the worst
// case is the 0.4.0 behaviour (two windows), never an exception. Any failure in our own hooks here logs one warning and falls back.
// SeneaL API features not used, and why (COMPAT.md section 1): containers.dock (does not stop the panel; only titles small bag
// containers and keeps them out of smelter feed), notices (SeneaL already restyles our Player.Message lines by intercepting
// MessageHud.ShowMessage), dialogs (we have no confirmation dialog), theme and settings (cosmetic; not worth an API dependency).
//
// The conflict, read in SeneaL-UI.dll 1.2.10: its Chest panel shows for any container the inventory screen has open and we own
// (ContainerView.Tick, condition at SUI 54977: Slots.Current set, owner, InventoryGui.IsContainerOpen() = m_currentContainer != null),
// so it would draw next to our window. The containers.dock API does not stop that (COMPAT.md section 1), so no dock is registered.
// Fix: while SeneaL UI is loaded, a GRANTED open of one of OUR buildings opens the inventory screen with no container in the game's
// container slot (InventoryGui.Show(null)) and we keep the building ourselves ("detached"). The vanilla ownership hand-off before it
// (Container.RPC_RequestOpen on the owner: in-use refusal, SetOwner(asker), game code) is untouched. Our window, the in-use flag, the
// distance close and Ctrl-click deposit then work from Detached instead of m_currentContainer (UI/WindowHooks.cs). SeneaL sees an
// inventory with no chest and draws no Chest panel. Without SeneaL UI, or with [Compatibility] SeneaL UI chest panel off = false,
// nothing here runs and opening is the 0.4.0 path.
using System;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace StorageStructures.Compat
{
    public static class SeneaL
    {
        public const string UiGuid = "seneaL.valheim.ui", ApiGuid = "seneaL.valheim.api";

        static ConfigEntry<bool> detachSetting, keepExtraRows;
        static int keepState;                    // 0 unread, 1 bound, -1 not available
        static Func<Inventory, ItemDrop.ItemData, bool> keepFn;
        public static bool KeepExtraRows => keepExtraRows == null || keepExtraRows.Value;

        // 0.8.5: SeneaL UI's own rule for what its "Put all" leaves with the player (its equipment, quick-food and locked slots, and the
        // hotbar unless its TransferHotbar setting is on): SeneaLUI.Inv.Transfer.Keep(Inventory, ItemData), public static, read in
        // SeneaL-UI.dll as installed on 12/18. This is the ONE call into SeneaL, by reflection, bound once; when the type or method is
        // not there (another SeneaL version) or it throws, the answer is null and DepositRules.Reserved falls back to "rows past the
        // game's four are kept". Without SeneaL UI: null.
        public static bool? Keeps(Inventory inv, ItemDrop.ItemData it)
        {
            if (!UiLoaded || keepState < 0) return null;
            try
            {
                if (keepState == 0)
                {
                    keepState = -1;
                    var asm = Chainloader.PluginInfos[UiGuid].Instance.GetType().Assembly;
                    var m = asm.GetType("SeneaLUI.Inv.Transfer")?.GetMethod("Keep", BindingFlags.Public | BindingFlags.Static, null,
                        new[] { typeof(Inventory), typeof(ItemDrop.ItemData) }, null);
                    if (m != null && m.ReturnType == typeof(bool))
                    {
                        keepFn = (Func<Inventory, ItemDrop.ItemData, bool>)Delegate.CreateDelegate(typeof(Func<Inventory, ItemDrop.ItemData, bool>), m);
                        keepState = 1;
                        Plugin.Log.LogInfo("SeneaL UI: deposit buttons follow its own kept-slot rule (equipment, quick and locked slots stay with the player).");
                    }
                    else Plugin.Log.LogWarning("SeneaL UI: its kept-slot rule was not found in this version; deposit buttons keep every inventory row past the game's four instead.");
                }
                return keepState == 1 ? keepFn(inv, it) : (bool?)null;
            }
            catch (Exception e)
            {
                keepState = -1;
                Plugin.Log.LogWarning($"SeneaL UI: kept-slot rule failed ({e.GetType().Name}: {e.Message}); deposit buttons keep every inventory row past the game's four instead.");
                return null;
            }
        }
        static int present = -1;                 // -1 unread, 0 absent, 1 loaded (read lazily: every plugin is loaded by then)
        static bool warned;

        // The building our window has open while the game's container slot is empty (only ever set with SeneaL UI loaded).
        public static Container Detached { get; private set; }

        // when an open of one of our buildings was asked for and answered (CtrlClickDeposit below).
        public static readonly Logic.OpenWatch Opens = new Logic.OpenWatch();
        public static double Now => Time.unscaledTime;   // real seconds: other mods change the time scale

        // A building window of ours is open or opening: one of our buildings is held (detached, or in the game's own slot without SeneaL
        // UI), our panel is on screen, or an open was asked for or granted a moment ago.
        public static bool OursUp => UI.GuiAccess.Ours(InventoryGui.instance) || UI.WarehouseWindow.Showing || Opens.Recent(Now);

        // SeneaL UI's "Delete the item?" box is on screen (CompatRules.DeleteBoxPath). Only looked at, never touched.
        static Transform deleteBox;
        public static bool DeleteBoxUp
        {
            get
            {
                if (!UiLoaded || !InventoryGui.instance) return false;
                if (!deleteBox) deleteBox = InventoryGui.instance.transform.Find(Logic.CompatRules.DeleteBoxPath);
                return deleteBox && deleteBox.gameObject.activeInHierarchy;
            }
        }

        // The E press that really asks the building's owner. Runs last, so a refusal by any other prefix is seen (__runOriginal), and
        // before the game's body: when this client already owns the building the answer arrives inside that call.
        [HarmonyPatch(typeof(Container), nameof(Container.Interact))]
        static class AskWatch
        {
            [HarmonyPriority(Priority.Last)]
            static void Prefix(Container __instance, Humanoid character, bool hold, bool __runOriginal)
            {
                if (!__runOriginal || hold || !character || character != Player.m_localPlayer || !Warehouse.Is(__instance)) return;
                if (__instance.m_checkGuardStone && !PrivateArea.CheckAccess(__instance.transform.position, 0f, flash: false)) return;
                Opens.Asked(__instance, Now);
            }
        }

        public static void Bind(ConfigFile config)
        {
            detachSetting = config.Bind("Compatibility", "Hide SeneaL UI chest panel", true,
                "With SeneaL UI installed: open our buildings without SeneaL's own chest panel (our window only). Client only. "
                + "False = the 0.4.0 way (SeneaL may then draw its chest panel next to our window). No effect without SeneaL UI.");
        }

        public static void BindDeposit(ConfigFile config)
        {
            keepExtraRows = config.Bind("Compatibility", "Deposit keeps extra inventory rows", true,
                "Deposit buttons leave alone anything in inventory rows past the game's own four (equipment, food, quiver and ring slots added "
                + "by inventory mods). Client only. With SeneaL UI installed its own rule is used instead. False = those rows are deposited too.");
        }

        public static bool UiLoaded
        {
            get
            {
                if (present < 0)
                {
                    present = Chainloader.PluginInfos != null && Chainloader.PluginInfos.ContainsKey(UiGuid) ? 1 : 0;
                    Plugin.Log.LogInfo(present == 1 ? "SeneaL UI found: our buildings open without its chest panel (setting [Compatibility])."
                                                    : "SeneaL UI not installed; buildings open the 0.4.0 way.");
                }
                return present == 1;
            }
        }

        public static void Warn(string what, Exception e)
        {
            if (warned) return;
            warned = true;
            Plugin.Log.LogWarning($"SeneaL compatibility: {what} failed ({e?.GetType().Name}: {e?.Message}); falling back to the 0.4.0 way.");
        }

        // Owner only: in use for as long as our window has it (vanilla UpdateContainer does the same for the slot container).
        public static void Keep(Container c) { if (c && c.IsOwner()) { WriteGuardHooks.CatchUp(c); c.SetInUse(true); } }

        public static void Release()
        {
            var c = Detached;
            Detached = null;
            try { if (c && c.IsOwner()) c.SetInUse(false); else Reread.DropUse(c); }
            catch (Exception e) { Warn("release", e); }
        }

        // Container.RPC_OpenResponse (private, game code): granted -> InventoryGui.instance.Show(this). For OUR buildings with SeneaL UI
        // loaded we show the inventory without a container and keep the building ourselves. Refusals ($msg_inuse) stay vanilla. Other
        // mods' prefixes and postfixes on this method still run (Harmony); only the original body is skipped.
        [HarmonyPatch(typeof(Container), "RPC_OpenResponse")]
        static class OpenResponse
        {
            [HarmonyPriority(Priority.Low)]
            static bool Prefix(Container __instance, bool granted)
            {
                if (Warehouse.Is(__instance)) Opens.Answered(__instance, granted, Now);
                if (!Logic.CompatRules.Detach(granted, Warehouse.Is(__instance), Player.m_localPlayer && InventoryGui.instance,
                        UiLoaded, detachSetting == null || detachSetting.Value)) return true;
                try
                {
                    Release();
                    // A chest still in the game's slot (vanilla Show would overwrite it without releasing it): release it first.
                    var cur = UI.GuiAccess.Current(InventoryGui.instance);
                    if (cur && cur != __instance && cur.IsOwner()) cur.SetInUse(false);
                    InventoryGui.instance.Show(null);
                    // Another mod may refuse to show the screen (SocialSystem's Show prefix while its windows are open, SocialSystem
                    // 16504): vanilla's own Show(this) would be refused the same way, so nothing opens and nothing is kept.
                    if (!InventoryGui.IsVisible()) return false;
                    Detached = __instance;
                    Keep(__instance);
                    return false;
                }
                catch (Exception e) { Detached = null; Warn("open", e); return true; }
            }
        }

        // Anything that opens a real container or closes the screen ends the detached state.
        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Show))]
        static class ShowPatch
        {
            static void Postfix(Container container) { if (container && Detached && container != Detached) Release(); }
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Hide))]
        static class HidePatch
        {
            static void Postfix(InventoryGui __instance, bool __runOriginal)
            {
                if (Detached && Logic.CloseRules.LetGo(UI.GuiAccess.ScreenUp(__instance))) Release();   // a refused close keeps the building
                if (__runOriginal) Opens.ScreenHidden(Now);   // another mod may refuse to close the screen: then it is still up
            }
        }
    }
}

namespace StorageStructures.Compat
{
    // r4: remembers when Ctrl was last down. Called every frame from the InventoryGui.Update prefix (UI/WindowHooks.cs), which
    // also runs while the search box has the keyboard. The keys are the ones the game's own InventoryGrid.OnLeftDown asks.
    static class CtrlKey
    {
        static readonly Logic.CtrlWatch watch = new Logic.CtrlWatch();
        public static bool Held => watch.Held;

        public static void EachFrame()
        {
            try { if (!listening) Listen(); if (SeneaL.OursUp) Look(); else edge = false; }
            catch (Exception e) { SeneaL.Warn("ctrl key", e); }
        }

        // "Went down / went up in this frame" holds only until the input system's next step, and the game steps it a second time in most frames
        // (ZInput's WorkaroundEnabled: InputSystem.Update from the fixed or the plain update). So the two are asked after every step and kept for the
        // next look: a key pressed and let go within one long frame is seen too. No time is taken here: inside a fixed step Unity's clock is another.
        static bool listening, edge;
        static void Listen() { listening = true; UnityEngine.InputSystem.InputSystem.onAfterUpdate += AfterStep; }
        static void AfterStep()
        {
            try
            {
                if (edge || UnityEngine.InputSystem.LowLevel.InputState.currentUpdateType == UnityEngine.InputSystem.LowLevel.InputUpdateType.BeforeRender || !SeneaL.OursUp) return;
                edge = ZInput.GetKeyDown(KeyCode.LeftControl) || ZInput.GetKeyDown(KeyCode.RightControl) || ZInput.GetKeyUp(KeyCode.LeftControl) || ZInput.GetKeyUp(KeyCode.RightControl);
            }
            catch (Exception e) { UnityEngine.InputSystem.InputSystem.onAfterUpdate -= AfterStep; SeneaL.Warn("ctrl key step", e); }
        }
        public static double Frame => Time.unscaledDeltaTime;
        public static double Seen => watch.Seen(SeneaL.Now);

        // Reads the keys now; answers how many seconds have surely passed since Ctrl was last down (0 = down, or let go in this frame or the one before).
        public static double Look()
        {
            double now = SeneaL.Now;
            watch.See(ZInput.GetKey(KeyCode.LeftControl) | ZInput.GetKey(KeyCode.RightControl) | ZInput.GetButton("JoyLBumper"),
                edge | ZInput.GetKeyDown(KeyCode.LeftControl) | ZInput.GetKeyDown(KeyCode.RightControl) | ZInput.GetButtonDown("JoyLBumper"),
                ZInput.GetKeyUp(KeyCode.LeftControl) | ZInput.GetKeyUp(KeyCode.RightControl) | ZInput.GetButtonUp("JoyLBumper"), now, Frame);
            edge = false;
            return watch.Ago(now, Frame);
        }
    }

    // Ctrl+click (InventoryGrid.Modifier.Move) on a stack in the player's grid: vanilla InventoryGui.OnSelectedItem moves it into
    // m_currentContainer, or DROPS IT ON THE GROUND when that slot is empty (game code, client assembly InventoryGui 970-992). In the
    // detached mode the slot is empty, so for the player's grid we deposit into the detached building instead and never let the
    // vanilla drop run. SeneaL UI's own Ctrl+click selection replays this same method later (SUI 73374-73380); the replay lands here
    // too, finds the stack already stored, and is blocked as well. Equipped and quest items stay (our deposit rules).
    // the decision is CompatRules.DecideCtrlClick. A click that is ours but cannot be stored is kept, logged and told to the
    // player; a click left to the game with no container open is logged too, so a ground drop names itself in the log.
    // r4: a plain click that CompatRules.LateCtrl calls a Ctrl-click (Ctrl let go before the game handled it) goes the same way.
    [HarmonyPatch(typeof(InventoryGui), "OnSelectedItem")]
    static class CtrlClickDeposit
    {
        static readonly Logic.LogEvery vanillaLog = new Logic.LogEvery(1.0);
        static readonly Logic.RepeatWatch repeats = new Logic.RepeatWatch();

        // Runs last, so a click another mod has already refused (__runOriginal) is seen: a plain one of those is not ours to handle again.
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(InventoryGui __instance, InventoryGrid grid, ItemDrop.ItemData item, ref InventoryGrid.Modifier mod, bool __runOriginal)
        {
            var p = Player.m_localPlayer;
            bool plain = mod == InventoryGrid.Modifier.Select;
            if (mod != InventoryGrid.Modifier.Move && !plain || !grid || !p) return true;   // Shift, the pad's Drop: the game's business
            try
            {
                if (plain && !SeneaL.OursUp) return true;
                var f = Facts(__instance, grid, item, p, SeneaL.Detached);
                string late = null;
                if (plain)
                {
                    f.Select = true; f.Move = false; f.Refused = !__runOriginal;
                    double ago = CtrlKey.Look();
                    bool isLate = Logic.CompatRules.LateCtrl(f, ago);
                    if (Plugin.DevCommandsOn && f.PlayerGrid && f.HasItem) Say(true, ago, isLate ? Judged(f) : Logic.CompatRules.PlainBranch);
                    if (!isLate) return true;   // a real plain click
                    late = Logic.CompatRules.LateNote(CtrlKey.Held, ago);
                    f.Move = true;
                    mod = InventoryGrid.Modifier.Move;   // should the game's method run after all (our building in its slot), it moves the stack, never lifts it
                }
                else if (Plugin.DevCommandsOn && f.PlayerGrid && f.HasItem && SeneaL.OursUp) Say(false, CtrlKey.Look(), Logic.CompatRules.Branch(Logic.CompatRules.DecideCtrlClick(f)));
                bool again = f.PlayerGrid && repeats.Again(item, !plain, !__runOriginal, SeneaL.Now);
                return Handle(__instance, item, p, SeneaL.Detached, f, again ? Logic.CompatRules.AgainNote : late, again);
            }
            catch (Exception e)
            {
                SeneaL.Warn("ctrl-click", e);   // fail closed: never a lift or a drop with a window of ours about
                return Logic.CompatRules.GameAfterError(plain, UI.GuiAccess.Current(__instance), SeneaL.OursUp);
            }
        }

        // Dev only, one line a click (SeneaL UI passes some on a second time: two lines): what the next look needs to prove the timing.
        static void Say(bool plain, double ago, string branch) => Plugin.Log.LogInfo(Logic.CompatRules.TimingLine(plain, CtrlKey.Held, ago, CtrlKey.Seen, CtrlKey.Frame, branch));
        static string Judged(Logic.CtrlFacts f) { f.Move = true; return Logic.CompatRules.Branch(Logic.CompatRules.DecideCtrlClick(f)); }

        // true = the game's own method runs.
        // `extra`: the log's words for a click that is not an ordinary Ctrl-click (Ctrl let go early, or passed on a second time); else null.
        // `again`: this click was already answered once: still never the game's, but if it is kept again that is not told or logged twice.
        static bool Handle(InventoryGui __instance, ItemDrop.ItemData item, Player p, Container c, Logic.CtrlFacts f, string extra, bool again)
        {
            string note = extra == null ? "" : "; " + extra;
            var v = Logic.CompatRules.DecideCtrlClick(f);
            if (v.Act == Logic.CtrlAct.Vanilla)
            {
                if (Logic.CompatRules.MayDrop(f, v) && vanillaLog.Due(SeneaL.Now))
                    Plugin.Log.LogInfo($"Ctrl-click left to the game with no container open (the game drops the stack on the ground unless another mod stops it): {Name(__instance, item)}; {SeneaL.Opens.Describe(SeneaL.Now)}.");
                if (extra != null) Plugin.Log.LogInfo($"Ctrl-click left to the game with the building in its own container slot: {Name(__instance, item)}{note}.");
                return true;
            }
            if (v.Act == Logic.CtrlAct.Nothing)
            {
                if (again) return false;
                Plugin.Log.LogInfo($"Ctrl-click kept in your bag: {Logic.CompatRules.KeepReason(v.Why)}: {Name(__instance, item)}{note}; {SeneaL.Opens.Describe(SeneaL.Now)}.");
                string msg = Logic.CompatRules.KeepMessage(v.Why);
                if (msg != null) p.Message(MessageHud.MessageType.Center, msg);
                UI.WarehouseWindow.ClickLine(msg, stored: false);
                return false;
            }
            try
            {
                int n = 0;
                string what = Name(__instance, item);
                Transfer.Batch(c, () => n = Transfer.DepositStack(c, p, item, item.m_stack));
                if (n > 0) __instance.m_moveItemEffects.Create(__instance.transform.position, Quaternion.identity);
                if (n > 0) UI.WarehouseWindow.ClickLine(null, stored: true);
                if (n > 0 && extra != null) Plugin.Log.LogInfo($"Ctrl-click stored: {what}{note}.");
                if (n <= 0 && !again) Plugin.Log.LogInfo($"Ctrl-click kept in your bag: the building took nothing (full, or its contents may not be changed right now): {what}{note}.");
            }
            catch (Exception e) { SeneaL.Warn("ctrl-click deposit", e); }
            return false;   // never the vanilla ground drop while one of our buildings is open
        }

        static Logic.CtrlFacts Facts(InventoryGui g, InventoryGrid grid, ItemDrop.ItemData item, Player p, Container c)
        {
            var slot = UI.GuiAccess.Current(g);
            var bag = p.GetInventory();
            return new Logic.CtrlFacts
            {
                Move = true, PlayerGrid = grid.GetInventory() == bag,
                SlotHolds = slot && slot != c, SlotOurs = Warehouse.Is(slot),
                DetachedHeld = c, WindowShowing = UI.WarehouseWindow.Showing,
                OpenRecent = SeneaL.Opens.Recent(SeneaL.Now), OpenPending = SeneaL.Opens.Pending(SeneaL.Now),
                DragShown = UI.GuiAccess.DragGo(g), DragRemembered = UI.GuiAccess.DragItem(g) != null,
                HasItem = item != null, Owner = c && c.IsOwner(),
                Equipped = item != null && p.IsItemEquiped(item), Quest = item != null && item.m_shared.m_questItem,
                InBag = item != null && bag.ContainsItem(item),
                DeleteBox = SeneaL.DeleteBoxUp,
            };
        }

        // The clicked stack, or the one in hand when the clicked cell is empty: prefab name and size only.
        static string Name(InventoryGui g, ItemDrop.ItemData item)
        {
            var it = item ?? UI.GuiAccess.DragItem(g);
            return it == null ? "no item" : $"{Transfer.KeyOf(it)} x{it.m_stack}";
        }
    }
}
