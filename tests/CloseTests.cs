// r2, part A: a close of the screen that another mod refused keeps the building; a real close lets go.
using System;
using System.IO;
using StorageStructures.Logic;

static class CloseTests
{
    internal static string Norm(string t) => System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(t, @"[ \t]*//[^\n]*", ""), @"\s+", " ");
    internal static string Src(string f) { string p = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../src/", f)); return File.Exists(p) ? Norm(File.ReadAllText(p)) : null; }

    public static void Run(Action<bool, string> Check)
    {
        Check(!CloseRules.LetGo(screenStillUp: true), "CLOSE refused close (the screen is still up): building kept, window stays");
        Check(CloseRules.LetGo(screenStillUp: false), "CLOSE real close: building released, window hidden");
        // the player's case: refused close, 60 s later a Ctrl-click
        bool held = !CloseRules.LetGo(true);
        var f = new CtrlFacts { Move = true, PlayerGrid = true, DetachedHeld = held, WindowShowing = held, HasItem = true, Owner = true, InBag = true };
        Check(CompatRules.DecideCtrlClick(f).Act == CtrlAct.Deposit, "CLOSE a Ctrl-click long after a refused close still deposits, never the ground drop");

        Check(CloseRules.BuildingGone(true, false), "CLOSE the building's object is gone under the open window: close");
        Check(!CloseRules.BuildingGone(true, true) && !CloseRules.BuildingGone(false, false), "CLOSE a living building, or no window open: nothing to do");

        Check(CloseRules.AskClose(true, double.PositiveInfinity), "CLOSE too far away: the screen is asked to close at once");
        Check(!CloseRules.AskClose(true, 4.9) && CloseRules.AskClose(true, 5), "CLOSE refused while too far: asked again after 5 s, not every frame");
        Check(!CloseRules.AskClose(false, double.PositiveInfinity), "CLOSE near enough: never asked");

        Check(AdminPanel.WhyNotSent(true) == "Not sent: the inventory screen is still open, so the building is still in use. Close it first.", "CLOSE Restore / Empty after a refused close: the panel says why nothing was sent");
        Check(AdminPanel.WhyNotSent(false) == null, "CLOSE Restore / Empty after a real close: sent, no such sentence");

        string sen = Src("Compat/SeneaL.cs"), hooks = Src("UI/WindowHooks.cs"), logic = Src("UI/WindowLogic.cs"), win = Src("UI/WarehouseWindow.cs"), admin = Src("UI/AdminPanelView.cs");
        if (sen == null) { System.Console.WriteLine("  (skip: sources not found)"); return; }
        Check(hooks.Contains("FieldRefAccess<InventoryGui, Animator>(\"m_animator\")") && hooks.Contains("ScreenUp(InventoryGui g) => g && screen(g) && screen(g).GetBool(\"visible\");"), "CLOSE WIRING 'still up' is the animator flag the game's own Show, Hide and Update use");
        Check(sen.Contains("if (Detached && Logic.CloseRules.LetGo(UI.GuiAccess.ScreenUp(__instance))) Release();"), "CLOSE WIRING the building is released only on the rule's word");
        Check(hooks.Contains("static void Postfix(InventoryGui __instance) { if (CloseRules.LetGo(GuiAccess.ScreenUp(__instance))) WarehouseWindow.Hide(); }"), "CLOSE WIRING the window is hidden only on the rule's word");
        Check(hooks.Contains("if (!tooFar) farAsked = double.NegativeInfinity; else if (!detached) { WarehouseWindow.Hide(); GuiAccess.CloseContainer(__instance); } else if (CloseRules.AskClose(tooFar, Compat.SeneaL.Now - farAsked)) { farAsked = Compat.SeneaL.Now; __instance.Hide(); if (CloseRules.LetGo(GuiAccess.ScreenUp(__instance))) farAsked = double.NegativeInfinity; }"),
            "CLOSE WIRING the distance close asks the screen and lets the same Hide postfixes decide; a real close forgets the wait");
        Check(!hooks.Contains("SeneaL.Release()"), "CLOSE WIRING the distance close no longer releases the building by itself");
        Check(logic.Contains("if (InventoryGui.instance) InventoryGui.instance.Hide(); if (CloseRules.LetGo(GuiAccess.ScreenUp(InventoryGui.instance))) Close(); }"), "CLOSE WIRING the window's Close button keeps the window when the close was refused");
        Check(admin.Contains("CloseFromButton(); string why = AdminPanel.WhyNotSent(GuiAccess.ScreenUp(InventoryGui.instance)); if (why != null) { SetPanelStatus(why); return; } releasedSend = send;"), "CLOSE WIRING Restore / Empty is not sent when the close was refused, and the panel says why");
        Check(logic.Contains("PumpReleased(); if (CloseRules.BuildingGone(!ReferenceEquals(open, null), open)) { CloseGone(); return; }"), "CLOSE WIRING a building that is gone is looked for before the early return");
        Check(logic.Contains("Compat.SeneaL.Release(); var g = InventoryGui.instance; if (GuiAccess.ScreenUp(g)) g.Hide(); Close(); }"), "CLOSE WIRING a building that is gone: hold dropped, screen closed, panel hidden in any case");
        Check(logic.Contains("void CloseGone() { Plugin.Log.LogInfo(\"Storage Structures: the building of the open window is no longer there (unloaded or destroyed); the window was closed.\");"), "CLOSE WIRING a window closed because its building is gone says so in the log");
        Check(logic.Contains("if (p && !open) { string why = CompatRules.KeepMessage(CtrlKeep.NoBuilding); SetStatus(why); p.Message(MessageHud.MessageType.Center, why); return; }"), "CLOSE WIRING Store held with no building says so");
    }
}
