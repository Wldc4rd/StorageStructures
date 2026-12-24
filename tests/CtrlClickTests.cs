// a Ctrl-click with one of our buildings open deposits or does nothing, never the game's ground drop.
// The decision (CompatRules.DecideCtrlClick) and the open watch run here; the game side is pinned in the source text at the end.
using System;
using System.IO;
using StorageStructures.Logic;

static class CtrlClickTests
{
    // The plain happy case: a detached building we own, window up, a loose stack from the bag.
    static CtrlFacts Good() => new CtrlFacts { Move = true, PlayerGrid = true, DetachedHeld = true, WindowShowing = true, HasItem = true, Owner = true, InBag = true };
    // The inventory opened by Tab, nothing of ours about.
    static CtrlFacts Tab() => new CtrlFacts { Move = true, PlayerGrid = true, HasItem = true, InBag = true };

    static bool Is(CtrlFacts f, CtrlAct act, CtrlKeep why = CtrlKeep.None) { var v = CompatRules.DecideCtrlClick(f); return v.Act == act && v.Why == why; }

    static CtrlFacts At(OpenWatch w, double now) { var f = Tab(); f.OpenRecent = w.Recent(now); f.OpenPending = w.Pending(now); return f; }

    public static void Run(Action<bool, string> Check)
    {
        CtrlFacts f;
        Check(Is(Good(), CtrlAct.Deposit), "CTRL happy case: building held, owner, loose stack -> Deposit");
        f = Good(); f.DragShown = f.DragRemembered = true; Check(Is(f, CtrlAct.Nothing, CtrlKeep.StackInHand), "CTRL drag in hand + building held -> Nothing, not Vanilla");
        f = Good(); f.DragRemembered = true; Check(Is(f, CtrlAct.Nothing, CtrlKeep.HandNotCleared), "CTRL the game remembers a stack in hand but shows none (its own test then drops) -> Nothing");
        f = Good(); f.DragShown = true; Check(Is(f, CtrlAct.Nothing, CtrlKeep.StackInHand), "CTRL the game's own drag test alone is enough -> Nothing");
        f = Good(); f.DragShown = f.DragRemembered = true; f.HasItem = false; Check(Is(f, CtrlAct.Nothing, CtrlKeep.StackInHand), "CTRL drag in hand over an empty cell -> Nothing, the stack stays in the hand");
        f = Tab(); f.WindowShowing = true; Check(Is(f, CtrlAct.Nothing, CtrlKeep.NoBuilding), "CTRL window showing + no detached building -> Nothing");
        f = Good(); f.WindowShowing = false; Check(Is(f, CtrlAct.Deposit), "CTRL building held, window not drawn yet -> still ours (Deposit)");

        object b = new object(), other = new object();
        var w = new OpenWatch(); w.Asked(b, 100);
        Check(Is(At(w, 103), CtrlAct.Nothing, CtrlKeep.StillOpening), "CTRL slot empty + open asked 3 s ago -> Nothing (still opening)");
        Check(Is(At(w, 110), CtrlAct.Nothing, CtrlKeep.StillOpening) && Is(At(w, 111), CtrlAct.Vanilla), "CTRL open asked 11 s ago + nothing showing -> Vanilla (10 s still ours)");
        w.Answered(b, true, 109);
        Check(Is(At(w, 112), CtrlAct.Nothing, CtrlKeep.NoBuilding), "CTRL granted 3 s ago (asked 12 s ago), building not held -> Nothing");
        Check(Is(At(w, 120), CtrlAct.Vanilla), "CTRL granted 11 s ago, nothing showing -> Vanilla");
        w = new OpenWatch(); w.Asked(b, 100); w.Answered(b, true, 100); w.ScreenHidden(102);
        Check(Is(At(w, 103), CtrlAct.Vanilla), "CTRL opened, closed by the player, then Tab -> Vanilla (drop on purpose)");
        w = new OpenWatch(); w.Asked(b, 100); w.ScreenHidden(101);
        Check(Is(At(w, 103), CtrlAct.Nothing, CtrlKeep.StillOpening), "CTRL screen closed while the open is still unanswered -> stays ours");
        w = new OpenWatch(); w.Asked(b, 100); w.Answered(other, false, 101); w.ScreenHidden(102);
        Check(Is(At(w, 103), CtrlAct.Nothing, CtrlKeep.StillOpening), "CTRL another building's answer does not end this request");
        w = new OpenWatch(); w.Asked(b, 100); w.Answered(b, false, 101);
        Check(Is(At(w, 103), CtrlAct.Nothing, CtrlKeep.NoBuilding), "CTRL refused open (in use), 3 s ago -> Nothing, not called 'still opening'");
        Check(Is(At(new OpenWatch(), 5), CtrlAct.Vanilla), "CTRL inventory by Tab, nothing ever asked -> Vanilla");

        f = Tab(); f.SlotHolds = true; f.OpenRecent = f.WindowShowing = true; Check(Is(f, CtrlAct.Vanilla), "CTRL real container in the slot -> Vanilla (the game moves the stack into it)");
        f = Good(); f.Owner = false; Check(Is(f, CtrlAct.Nothing, CtrlKeep.NotOwner), "CTRL not the owner -> Nothing");
        f = Good(); f.Equipped = true; Check(Is(f, CtrlAct.Nothing, CtrlKeep.Equipped), "CTRL equipped -> Nothing");
        f = Good(); f.Quest = true; Check(Is(f, CtrlAct.Nothing, CtrlKeep.Quest), "CTRL quest item -> Nothing");
        f = Good(); f.InBag = false; Check(Is(f, CtrlAct.Nothing, CtrlKeep.NotInBag), "CTRL item no longer in the bag (a replayed click) -> Nothing");
        f = Good(); f.HasItem = f.InBag = false; Check(Is(f, CtrlAct.Nothing, CtrlKeep.EmptyCell), "CTRL empty cell -> Nothing");
        f = Good(); f.Move = false; Check(Is(f, CtrlAct.Vanilla), "CTRL non-Move modifier -> Vanilla");
        f = Good(); f.PlayerGrid = false; Check(Is(f, CtrlAct.Vanilla), "CTRL chest grid (not the player's) -> Vanilla");

        // Every combination: with a building about and no container in the slot, a Move click on the player's grid is never the game's.
        int bad = 0, deposits = 0;
        for (int i = 0; i < 1 << 15; i++)
        {
            bool B(int n) => (i >> n & 1) != 0;
            f = new CtrlFacts { Move = B(0), PlayerGrid = B(1), SlotHolds = B(2), DetachedHeld = B(3), WindowShowing = B(4), OpenRecent = B(5), OpenPending = B(6), DragShown = B(7), DragRemembered = B(8), HasItem = B(9), Owner = B(10), Equipped = B(11), Quest = B(12), InBag = B(13) };
            var v = CompatRules.DecideCtrlClick(f);
            bool ours = f.Move && f.PlayerGrid && !f.SlotHolds && (f.DetachedHeld || f.WindowShowing || f.OpenRecent);
            if ((v.Act == CtrlAct.Vanilla) == ours) bad++;
            if (v.Act == CtrlAct.Nothing != (v.Why != CtrlKeep.None)) bad++;
            if (v.Act == CtrlAct.Deposit) { deposits++; if (!(f.DetachedHeld && f.Owner && f.HasItem && f.InBag) || f.DragShown || f.DragRemembered || f.Equipped || f.Quest) bad++; }
        }
        Check(bad == 0 && deposits > 0, $"CTRL all combinations: ours is never Vanilla, every Nothing has a reason, Deposit only under all of its conditions ({bad} wrong)");

        // Words and log.
        foreach (CtrlKeep k in Enum.GetValues(typeof(CtrlKeep)))
            if (k != CtrlKeep.None) Check(CompatRules.KeepReason(k) != "" && (CompatRules.KeepMessage(k) != null) == (k != CtrlKeep.EmptyCell && k != CtrlKeep.NotInBag), "CTRL a kept click has log words and a player message (none for an empty cell or an item already gone): " + k);
        Check(CompatRules.MayDrop(Tab(), CompatRules.DecideCtrlClick(Tab())), "CTRL LOG a click left to the game with no container open is logged");
        f = Tab(); f.SlotHolds = true; Check(!CompatRules.MayDrop(f, CompatRules.DecideCtrlClick(f)), "CTRL LOG a click into a real container is not logged");
        f = Tab(); f.HasItem = false; Check(!CompatRules.MayDrop(f, CompatRules.DecideCtrlClick(f)), "CTRL LOG an empty cell is not logged (it would use up the one line per second)");
        var every = new LogEvery(1);
        Check(every.Due(5) && !every.Due(5.9) && every.Due(6), "CTRL LOG at most one line per second");
        w = new OpenWatch(); w.Asked(b, 100); w.Answered(b, true, 100.5); w.ScreenHidden(102);
        Check(w.Describe(103) == "last open asked 3.0 s ago, last granted 2.5 s ago, screen last closed 1.0 s ago" && new OpenWatch().Describe(1).Contains("asked never"), "CTRL LOG the line keeps the times after the screen was closed");

        string hand = CompatRules.KeepMessage(CtrlKeep.StackInHand);
        Check(CompatRules.LineAfterClick("Took 5 Wood.", hand, false) == "Not stored: a stack is in your hand.", "CTRL LINE a kept click writes its sentence into the window's bottom line");
        Check(CompatRules.LineAfterClick(hand, null, true) == "" && CompatRules.LineAfterClick(CompatRules.CannotStore, null, true) == "", "CTRL LINE the next click is stored: the old 'Not stored' does not stay");
        Check(CompatRules.LineAfterClick("Took 5 Wood.", null, true) == "Took 5 Wood." && CompatRules.LineAfterClick("", null, true) == "" && CompatRules.LineAfterClick(hand, null, false) == hand, "CTRL LINE any other line stays; a kept click without a sentence (an empty cell) changes nothing");

        Repeat(Check);
        Late(Check);
        Wiring(Check);
    }

    // r4: one click that reaches us twice (SeneaL UI refuses it at the press and passes it on at the release).
    static void Repeat(Action<bool, string> Check)
    {
        object a = new object(), b = new object();
        var w = new RepeatWatch();
        Check(!w.Again(a, true, true, 10) && w.Again(a, true, false, 10.1), "REPEAT refused at the press, passed on at the release: the same click, one log line");
        Check(!w.Again(a, true, true, 10.2) && w.Again(a, true, false, 10.25), "REPEAT a real second click 0.1 s later is a click of its own, and its own repeat is known again");
        Check(!w.Again(a, true, false, 10.3), "REPEAT only one repeat per press");
        w = new RepeatWatch();
        Check(!w.Again(a, true, false, 20) && !w.Again(a, true, false, 20.1), "REPEAT nothing refused (SeneaL's selection off): two quick clicks are two clicks");
        w = new RepeatWatch(); w.Again(a, true, true, 30);
        Check(!w.Again(b, true, false, 30.1), "REPEAT another stack is another click");
        w = new RepeatWatch(); w.Again(a, true, true, 40);
        Check(!w.Again(a, true, false, 40.31), "REPEAT too late to be the same click");
        w = new RepeatWatch(); w.Again(a, true, true, 50);
        Check(!w.Again(a, false, false, 50.1), "REPEAT a plain click (Ctrl let go early) after a kept one is a click of its own");
        w = new RepeatWatch(); w.Again(a, true, true, 55);
        Check(!w.Again(a, true, true, 55.1), "REPEAT a second press right after the first (refused again, nothing passed on between) is a click of its own");
        w = new RepeatWatch(); w.Again(null, true, true, 60);
        Check(!w.Again(null, true, false, 60.1), "REPEAT an empty cell is never a repeat");
    }

    // r4: Ctrl let go before the game handles the click.
    static void Late(Action<bool, string> Check)
    {
        const double Fr = 0.02;   // an ordinary frame
        var k = new CtrlWatch();
        Check(double.IsPositiveInfinity(k.Ago(5, Fr)), "LATE KEY never seen down: infinitely long ago");
        k.See(true, false, false, 10, Fr); bool held = k.Held; k.See(false, false, false, 10.02, Fr); k.See(false, false, false, 10.2, Fr);
        Check(held && !k.Held && k.Ago(10.02, Fr) == 0 && Math.Abs(k.Ago(10.2, Fr) - 0.16) < 1e-9 && Math.Abs(k.Seen(10.2) - 0.18) < 1e-9, "LATE KEY held at 10.0, first seen up at 10.02, click at 10.2: 0.16 s surely passed");
        k = new CtrlWatch(); k.See(false, true, true, 20, Fr);
        Check(k.Ago(20, Fr) == 0 && !k.Held, "LATE KEY pressed and let go inside one slow frame: counts as down now, although it reads as up");
        k = new CtrlWatch(); k.See(true, false, false, 30, Fr); k.See(false, false, true, 30.5, 0.5);
        Check(k.Ago(30.5, 0.5) == 0, "LATE KEY let go inside a frame of 0.5 s: counts as down now, not 0.5 s ago");
        k = new CtrlWatch(); k.See(true, false, false, 30, Fr); k.See(false, false, false, 30.5, 0.5);
        Check(k.Ago(30.5, 0.5) == 0 && k.Seen(30.5) == 0, "LATE KEY the same without the key's own 'went up' (lost when the input system steps twice): held at the look before is enough");
        k = new CtrlWatch(); k.See(true, false, false, 30, Fr); k.See(false, false, false, 40, Fr);
        Check(k.Ago(40, Fr) > 9, "LATE KEY held when we last looked, ten seconds ago (the window was closed since): not a moment ago");
        k = new CtrlWatch(); k.See(false, true, false, 40, Fr);
        Check(k.Ago(40, Fr) == 0, "LATE KEY the frame in which it goes down counts");
        // Ctrl let go at 50.05, click at 50.15, whatever the frames are: the click must read as within 300 ms; a click 500 ms after at 60 frames a second must not.
        bool Taken(double up, double click, params double[] frames) { var w = new CtrlWatch(); double last = frames[0]; for (int i = 1; i < frames.Length; i++) { double t = frames[i]; w.See(t < up, false, false, t, t - last); if (click <= t) return w.Ago(t, t - last) <= CompatRules.LateCtrlSeconds; last = t; } return false; }
        double[] Even(double from, double step) { var L = new double[(int)(2.5 / step) + 2]; for (int i = 0; i < L.Length; i++) L[i] = from + i * step; return L; }
        Check(Taken(50.05, 50.15, 49.98, 50.0, 50.02, 50.06, 50.45) && Taken(50.05, 50.15, 49.98, 50.0, 50.02, 50.4) && Taken(50.05, 50.15, 49.98, 50.0, 50.02, 50.14, 50.9), "LATE LONG FRAME Ctrl let go 100 ms before the click, one frame of 0.38 to 0.76 s between or around them: still a Ctrl-click");
        int wrong = 0; for (int step = 4; step <= 250; step++) for (int o = 0; o < 20; o++) { double from = 49.0 + o * step / 20000.0; if (!Taken(50.05, 50.15, Even(from, step / 1000.0)) || !Taken(50.05, 50.34, Even(from, step / 1000.0))) wrong++; }
        Check(wrong == 0, $"LATE ANY FRAME RATE from 4 to 250 ms a frame, a click 100 or 290 ms after Ctrl is let go is always a Ctrl-click ({wrong} wrong)");
        wrong = 0; for (int step = 4; step <= 95; step++) for (int o = 0; o < 20; o++) if (Taken(50.05, 50.55, Even(49.0 + o * step / 20000.0, step / 1000.0))) wrong++;
        Check(wrong == 0, $"LATE ANY FRAME RATE up to 95 ms a frame, a click 500 ms after Ctrl is let go is never one: the game lifts ({wrong} wrong)");
        Check(CompatRules.TimingLine(true, false, 0.104, 0.247, 0.143, CompatRules.PlainBranch) == "Ctrl-click timing: came as a plain click; Ctrl last down 104 ms ago (247 by frame starts); this frame 143 ms, clock unscaledTime; limit 300 ms; a plain click: left to the game, which lifts the stack."
            && CompatRules.TimingLine(false, true, 0, 0, 0.02, CompatRules.Branch(new CtrlVerdict(CtrlAct.Deposit))) == "Ctrl-click timing: came as a Ctrl-click; Ctrl reads down; this frame 20 ms, clock unscaledTime; limit 300 ms; taken as a Ctrl-click: to be stored."
            && CompatRules.TimingLine(true, false, double.PositiveInfinity, double.PositiveInfinity, 0.02, "x").Contains("Ctrl never seen down;") && CompatRules.Branch(new CtrlVerdict(CtrlAct.Nothing, CtrlKeep.StackInHand)) == "taken as a Ctrl-click: kept (a stack is in hand)" && CompatRules.Branch(new CtrlVerdict(CtrlAct.Vanilla)) == "left to the game", "LATE TIMING LOG gap, clock, frame and branch in one line, no name in it");

        // The rule: the same click as Good(), but it arrived as a plain one.
        CtrlFacts Plain() { var g = Good(); g.Move = false; g.Select = true; return g; }
        bool Late(CtrlFacts g, double ago) => CompatRules.LateCtrl(g, ago);
        Check(CompatRules.LateCtrlSeconds == 0.3 && Late(Plain(), 0) && Late(Plain(), 0.02) && Late(Plain(), 0.3), "LATE RULE plain click, Ctrl down now, 20 ms ago or 300 ms ago -> a Ctrl-click");
        Check(!Late(Plain(), 0.301) && !Late(Plain(), double.PositiveInfinity), "LATE RULE Ctrl last down 301 ms ago, or never -> a plain click, the game lifts as today");
        var f = Plain(); f.Select = false; Check(!Late(f, 0), "LATE RULE Shift (Split) or the pad's Drop is never touched");
        f = Plain(); f.Move = true; Check(!Late(f, 0), "LATE RULE a click that came with Ctrl is not a late one");
        f = Plain(); f.PlayerGrid = false; Check(!Late(f, 0), "LATE RULE another grid -> the game's business");
        f = Plain(); f.HasItem = false; Check(!Late(f, 0), "LATE RULE an empty cell -> the game's business (it puts a held stack down there)");
        f = Plain(); f.Refused = true; Check(!Late(f, 0), "LATE RULE another mod has already refused the click -> not handled a second time");
        f = Plain(); f.DetachedHeld = f.WindowShowing = false; Check(!Late(f, 0), "LATE RULE no window of ours -> the game's business");
        f.DetachedHeld = true; Check(Late(f, 0), "LATE RULE a held building alone is enough");
        f.DetachedHeld = false; f.WindowShowing = true; Check(Late(f, 0), "LATE RULE our window alone is enough");
        f.WindowShowing = false; f.OpenRecent = true; Check(Late(f, 0), "LATE RULE an open under way alone is enough");
        f.OpenRecent = false; f.SlotHolds = f.SlotOurs = true; Check(Late(f, 0), "LATE RULE our building in the game's own slot (no SeneaL UI) alone is enough");
        f.SlotOurs = false; f.OpenRecent = true; Check(!Late(f, 0), "LATE RULE another container in the game's slot -> the game's business, also shortly after one of ours was asked for");
        f = Plain(); f.DragShown = f.DragRemembered = true;
        bool late = Late(f, 0); f.Move = true; Check(late && Is(f, CtrlAct.Nothing, CtrlKeep.StackInHand), "LATE RULE a stack already in the hand: kept in the hand, as for a Ctrl-click");

        Check(!CompatRules.GameAfterError(true, false, true) && !CompatRules.GameAfterError(true, true, true), "LATE ERROR a plain click, our own code failed, a window of ours is up: the game's method does not run (no lift)");
        Check(CompatRules.GameAfterError(true, false, false), "LATE ERROR a plain click with no window of ours: the game's business");
        Check(!CompatRules.GameAfterError(false, false, true) && !CompatRules.GameAfterError(false, false, false) && CompatRules.GameAfterError(false, true, true), "LATE ERROR a Ctrl-click: the game only with a container in its slot, as before");

        // Every combination: a late click, decided as the Ctrl-click it is, never reaches the game unless our building is in its slot.
        int bad = 0, seen = 0;
        for (int i = 0; i < 1 << 14; i++)
        {
            bool B(int n) => (i >> n & 1) != 0;
            f = new CtrlFacts { Select = B(0), PlayerGrid = B(1), SlotHolds = B(2) || B(3), SlotOurs = B(3), DetachedHeld = B(4), WindowShowing = B(5), OpenRecent = B(6), OpenPending = B(7), DragShown = B(8), DragRemembered = B(9), HasItem = B(10), Owner = B(11), Equipped = B(12), InBag = B(13) };
            if (!Late(f, 0.1)) continue;
            seen++; f.Move = true;
            if (CompatRules.DecideCtrlClick(f).Act == CtrlAct.Vanilla && !f.SlotOurs) bad++;
        }
        Check(bad == 0 && seen > 0, $"LATE RULE all combinations: a late click never reaches the game with an empty slot ({bad} of {seen} wrong)");
        Check(CompatRules.LateNote(false, 0.0214) == "taken as a Ctrl-click with Ctrl already up, last down 21 ms ago" && CompatRules.LateNote(true, 0) == "taken as a Ctrl-click: the click came as a plain one with Ctrl down", "LATE LOG the words name the late Ctrl and the milliseconds");
    }

    static string Norm(string t) => System.Text.RegularExpressions.Regex.Replace(t, @"\s+", " ");

    // The game side cannot run here: its key lines are pinned in the source.
    static void Wiring(Action<bool, string> Check)
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../src/"));
        if (!File.Exists(root + "Compat/SeneaL.cs")) { System.Console.WriteLine("  (skip: sources not found)"); return; }
        string s = Norm(File.ReadAllText(root + "Compat/SeneaL.cs")), hooks = Norm(File.ReadAllText(root + "UI/WindowHooks.cs")), win = Norm(File.ReadAllText(root + "UI/WarehouseWindow.cs"));
        Check(s.Contains("bool plain = mod == InventoryGrid.Modifier.Select; if (mod != InventoryGrid.Modifier.Move && !plain || !grid || !p) return true;") && s.Contains("var v = Logic.CompatRules.DecideCtrlClick(f); if (v.Act == Logic.CtrlAct.Vanilla) {"), "CTRL WIRING the prefix leaves a Ctrl-click to the game only on the rule's Vanilla");
        Check(s.Contains("return Handle(__instance, item, p, SeneaL.Detached, f, again ? Logic.CompatRules.AgainNote : late, again); } catch (Exception e)") && CloseTests.Norm(File.ReadAllText(root + "Compat/SeneaL.cs")).Contains("SeneaL.Warn(\"ctrl-click\", e); return Logic.CompatRules.GameAfterError(plain, UI.GuiAccess.Current(__instance), SeneaL.OursUp); }"), "CTRL WIRING an error in our own code never lets the ground drop run (only a real container in the slot goes to the game)");
        string plugin = File.ReadAllText(root + "Plugin.cs");
        Check(plugin.IndexOf("Compat.CtrlClickDeposit\"") > 0 && plugin.IndexOf("Compat.CtrlClickDeposit\"") < plugin.IndexOf("Compat.SeneaL+AskWatch\""), "CTRL WIRING the takeover is installed before the open watch, so a failure of the watch cannot remove it");
        int at = s.IndexOf("static class CtrlClickDeposit"), end = s.IndexOf("static Logic.CtrlFacts Facts(");
        Check(at > 0 && end > at && s.Substring(at, end - at).Split(new[] { "return true;" }, StringSplitOptions.None).Length == 5, "CTRL WIRING exactly four 'return true' in the prefix (Shift or Drop; no window of ours; a real plain click; the rule's Vanilla)");
        Check(s.Contains("if (n > 0) UI.WarehouseWindow.ClickLine(null, stored: true);") && CloseTests.Src("UI/WindowLogic.cs").Contains("if (Showing) inst.SetStatus(CompatRules.LineAfterClick(inst.lastStatus, kept, stored));"), "CTRL WIRING the window's bottom line follows the rule after a kept and after a stored click, only while the window is on screen");
        string code = CloseTests.Norm(File.ReadAllText(root + "Compat/SeneaL.cs"));
        Check(code.Contains("if (v.Act == Logic.CtrlAct.Nothing) { if (again) return false; Plugin.Log.LogInfo(") && code.Contains("if (n <= 0 && !again) Plugin.Log.LogInfo("), "REPEAT WIRING a click kept twice is logged and told once; the second pass never reaches the game either");
        Check(code.Contains("[HarmonyPriority(Priority.Last)] static bool Prefix(InventoryGui __instance, InventoryGrid grid, ItemDrop.ItemData item, ref InventoryGrid.Modifier mod, bool __runOriginal)"), "LATE WIRING the takeover runs after every other mod's prefix and sees a refused click");
        Check(code.Contains("if (plain && !SeneaL.OursUp) return true; var f = Facts(__instance, grid, item, p, SeneaL.Detached); string late = null; if (plain) { f.Select = true; f.Move = false; f.Refused = !__runOriginal; double ago = CtrlKey.Look(); bool isLate = Logic.CompatRules.LateCtrl(f, ago); if (Plugin.DevCommandsOn && f.PlayerGrid && f.HasItem) Say(true, ago, isLate ? Judged(f) : Logic.CompatRules.PlainBranch); if (!isLate) return true; late = Logic.CompatRules.LateNote(CtrlKey.Held, ago); f.Move = true; mod = InventoryGrid.Modifier.Move; } else if (Plugin.DevCommandsOn && f.PlayerGrid && f.HasItem && SeneaL.OursUp) Say(false, CtrlKey.Look(), Logic.CompatRules.Branch(Logic.CompatRules.DecideCtrlClick(f))); bool again = f.PlayerGrid && repeats.Again(item, !plain, !__runOriginal, SeneaL.Now); return Handle("), "LATE WIRING a plain click is judged by the rule with the key read at the click, then goes the Ctrl-click's own way; the game would see it as Move too");
        Check(code.Contains("if (n > 0 && extra != null) Plugin.Log.LogInfo($\"Ctrl-click stored: {what}{note}.\");") && code.Contains("{Name(__instance, item)}{note}; {SeneaL.Opens") && code.Contains("right now): {what}{note}.\");") && code.Contains("if (extra != null) Plugin.Log.LogInfo($\"Ctrl-click left to the game with the building in its own container slot: {Name(__instance, item)}{note}.\");") && code.Contains("string note = extra == null ? \"\" : \"; \" + extra;"), "LATE WIRING every way such a click can end is logged with the words of the rule");
        Check(s.Contains("if (msg != null) p.Message(MessageHud.MessageType.Center, msg); UI.WarehouseWindow.ClickLine(msg, stored: false); return false; }"), "CTRL WIRING a kept click tells the player and never reaches the game");
        Check(s.Contains("Transfer.Batch(c, () => n = Transfer.DepositStack(c, p, item, item.m_stack));"), "CTRL WIRING the deposit call is the one of 0.9.4");
        Check(s.Contains("Move = true, PlayerGrid = grid.GetInventory() == bag, SlotHolds = slot && slot != c, SlotOurs = Warehouse.Is(slot), DetachedHeld = c, WindowShowing = UI.WarehouseWindow.Showing, OpenRecent = SeneaL.Opens.Recent(SeneaL.Now), OpenPending = SeneaL.Opens.Pending(SeneaL.Now), DragShown = UI.GuiAccess.DragGo(g), DragRemembered = UI.GuiAccess.DragItem(g) != null, HasItem = item != null, Owner = c && c.IsOwner(), Equipped = item != null && p.IsItemEquiped(item), Quest = item != null && item.m_shared.m_questItem, InBag = item != null && bag.ContainsItem(item),"),
            "CTRL WIRING every fact is read from the game's own state");
        Check(s.Contains("[HarmonyPriority(Priority.Last)] static void Prefix(Container __instance, Humanoid character, bool hold, bool __runOriginal) { if (!__runOriginal || hold || !character || character != Player.m_localPlayer || !Warehouse.Is(__instance)) return;") && s.Contains("Opens.Asked(__instance, Now);"), "CTRL WIRING the E press on our building is recorded before the game asks its owner");
        Check(s.Contains("static bool Prefix(Container __instance, bool granted) { if (Warehouse.Is(__instance)) Opens.Answered(__instance, granted, Now); if (!Logic.CompatRules.Detach("), "CTRL WIRING the answer is recorded before anything else");
        Check(s.Contains("if (__runOriginal) Opens.ScreenHidden(Now);"), "CTRL WIRING the watch is cleared only when the screen really closed");
        Check(s.Contains("public static bool OursUp => UI.GuiAccess.Ours(InventoryGui.instance) || UI.WarehouseWindow.Showing || Opens.Recent(Now);"), "LATE WIRING a window of ours is open or opening: held (detached or in the game's slot), shown, or asked for a moment ago");
        Check(hooks.Contains("static bool Prefix() { Compat.CtrlKey.EachFrame();") && hooks.Contains("return !WarehouseWindow.Typing && !WarehouseWindow.SwallowFrame; }") && s.Contains("try { if (!listening) Listen(); if (SeneaL.OursUp) Look(); else edge = false; } catch (Exception e) { SeneaL.Warn("), "LATE WIRING the key is looked at every frame, also while typing, only with a window of ours open or opening; an error there never stops the game's Update");
        Check(s.Contains("watch.See(ZInput.GetKey(KeyCode.LeftControl) | ZInput.GetKey(KeyCode.RightControl) | ZInput.GetButton(\"JoyLBumper\"), edge | ZInput.GetKeyDown(KeyCode.LeftControl) | ZInput.GetKeyDown(KeyCode.RightControl) | ZInput.GetButtonDown(\"JoyLBumper\"), ZInput.GetKeyUp(KeyCode.LeftControl) | ZInput.GetKeyUp(KeyCode.RightControl) | ZInput.GetButtonUp(\"JoyLBumper\"), now, Frame); edge = false; return watch.Ago(now, Frame);") && s.Contains("double now = SeneaL.Now;"), "LATE WIRING the same three keys the game asks, held, pressed and let go, on the unscaled clock");
        Check(code.Contains("InputSystem.onAfterUpdate += AfterStep; }") && code.Contains("InputUpdateType.BeforeRender || !SeneaL.OursUp) return; edge = ZInput.GetKeyDown(KeyCode.LeftControl) || ZInput.GetKeyDown(KeyCode.RightControl) || ZInput.GetKeyUp(KeyCode.LeftControl) || ZInput.GetKeyUp(KeyCode.RightControl); }") && code.Contains("public static double Frame => Time.unscaledDeltaTime;"), "LATE WIRING a Ctrl press or release is asked for after every step of the input system and kept for the next look; the frame's own length is the game's");
        Check(hooks.Contains("DragGo = AccessTools.FieldRefAccess<InventoryGui, GameObject>(\"m_dragGo\")") && win.Contains("public static bool Showing => inst && inst.panel && inst.panel.activeInHierarchy;"), "CTRL WIRING the drag object is the game's own; the window counts as showing while its panel is on screen, even over a destroyed building");
    }
}
