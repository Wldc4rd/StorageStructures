// lag-r3: the log-only split of one reload's time (ReloadSplit) and the meter's line for it. Pure; nothing in a game.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures;
using StorageStructures.Logic;

static class ReloadSplitTests
{
    public static void Run(Action<bool, string> Check)
    {
        Split(Check);
        MeterLine(Check);
        Markers(Check);
    }

    // One load as the hook's marks see it: T0 at the end of our prefix, then for every Changed() the game raises: the moment our
    // FIRST subscriber ran (the start of the subscriber chain) and the moment our LAST subscriber ran (its end); then the postfix.
    static void Split(Action<bool, string> Check)
    {
        var s = new ReloadSplit();
        s.Begin(1000.0);
        Check(s.Changed == 0 && s.Open, "split: begun, no change call yet");
        // The join-shaped load: one Changed() at the very end, subscribers 2 ms, the rebuild 390 ms before it.
        s.ChainStart(1390.0); s.ChainEnd(1392.0);
        s.End(1399.0);
        Check(s.Changed == 1, "RULE split: counts the Changed() calls the load raised (1 = the game's one call at the end of Inventory.Load)");
        Check(Near(s.BeforeFirstMs, 390) && Near(s.SubscribersMs, 2) && Near(s.AfterLastMs, 7) && Near(s.TotalMs, 399), $"RULE split: before-first {s.BeforeFirstMs}, subscribers {s.SubscribersMs}, after-last {s.AfterLastMs}, total {s.TotalMs}");
        Check(Near(s.BetweenMs, 0), "split: with one call there is nothing between calls");
        Check(!s.Open, "split: ended");

        // The per-stack shape: n+1 calls; the time between the chain ends and the next chain start is the game's rebuild + Changed()'s
        // own work (UpdateTotalWeight and any patch on Changed): not separable here, reported as one figure.
        var p = new ReloadSplit();
        p.Begin(0);
        double t = 10;
        for (int i = 0; i < 1117; i++) { p.ChainStart(t); t += 1.0; p.ChainEnd(t); t += 5.0; }
        p.End(t + 3);
        Check(p.Changed == 1117, "RULE split: 1,117 change calls counted (one per stack placed plus the one at the end: Inventory.cs:76-79 and :888)");
        Check(Near(p.SubscribersMs, 1117 * 1.0) && Near(p.BetweenMs, 1116 * 5.0) && Near(p.BeforeFirstMs, 10) && Near(p.AfterLastMs, 8), $"RULE split: subscribers {p.SubscribersMs:0.0} (sum of all chains), between {p.BetweenMs:0.0} (rebuild + Changed's own work), before {p.BeforeFirstMs}, after {p.AfterLastMs}");
        Check(Near(p.BeforeFirstMs + p.SubscribersMs + p.BetweenMs + p.AfterLastMs, p.TotalMs), "RULE split: the four parts add up to the total exactly (nothing unaccounted inside the span)");

        // A chain end without a start (another mod's subscriber threw before ours ran; or ours was not first): counted, not timed.
        var o = new ReloadSplit(); o.Begin(0); o.ChainEnd(5); o.ChainStart(7); o.End(10);
        Check(o.Changed == 1 && o.Odd == 2 && Near(o.TotalMs, 10), "RULE split: an end without a start and a start without an end are each counted as unpaired, and the total still stands (the stopwatch never lies about the span)");
        // Marks outside a load (the window's own change calls, a move): ignored.
        var q = new ReloadSplit(); q.ChainStart(1); q.ChainEnd(2); q.ChainStart(3); q.ChainStart(4);
        Check(q.Changed == 0 && q.Odd == 0 && !q.Open, "RULE split: change calls outside a load are not counted, not even as unpaired (a player's own move is not a reload)");
        // Reuse: Begin resets.
        q.Begin(100); q.ChainStart(101); q.ChainEnd(102); q.End(110); q.Begin(200); q.End(205);
        Check(q.Changed == 0 && Near(q.TotalMs, 5) && Near(q.BeforeFirstMs, 5), "split: a new load starts clean; a load with no change call at all puts everything in before-first");

        // Text, for the log line.
        string text = s.Text();
        Check(text == "1 change call; game rebuild 390 ms before the first call, 2 ms in subscribers, 7 ms after the last", "RULE split text: the join shape [" + text + "]");
        string pt = p.Text();
        Check(pt.StartsWith("1,117 change calls; game rebuild 10 ms before the first call, ") && pt.Contains("5,580 ms between calls (per-stack rebuild + Changed's own work, not separable without patching the game)") && pt.Contains("1,117 ms in subscribers") && pt.EndsWith("8 ms after the last"), "RULE split text: the per-stack shape names the between-calls figure and says why it is one figure [" + pt + "]");
        Check(o.Text().EndsWith("; 2 unpaired marks"), "split text: odd marks are said [" + o.Text() + "]");
    }

    static bool Near(double a, double b) => Math.Abs(a - b) < 0.01;

    // The meter: the slowest load's split rides on the 10 s line; the after-load display pass (index, shelves) is the slowest seen.
    static void MeterLine(Action<bool, string> Check)
    {
        var m = new ReloadMeter();
        var fast = new ReloadSplit(); fast.Begin(0); fast.ChainStart(50); fast.ChainEnd(51); fast.End(60);
        var slow = new ReloadSplit(); slow.Begin(0); for (int i = 0; i < 3; i++) { slow.ChainStart(100 + i * 10); slow.ChainEnd(101 + i * 10); } slow.End(130);
        // Our other two postfixes run after the hook's postfix: they report after each Load, and only the slowest load's are kept.
        m.Load(0, 60, 1000, 10, false, fast.Snapshot(), 0, 0); m.PostfixRows(0.5); m.PostfixStamp(0.2);
        m.Load(1, 130, 1000, 10, true, slow.Snapshot(), 0, 0); m.PostfixRows(0.4); m.PostfixStamp(0.1);
        m.Load(2, 70, 1000, 10, true, fast.Snapshot(), 0, 0); m.PostfixRows(0.6); m.PostfixStamp(0.3);
        m.Display(3, 12.5, 40.25);
        m.Display(4, 3.0, 50.0);
        string line = m.Due(10, "warehouse 1:2");
        Check(line.StartsWith("warehouse 1:2: 3 reloads in 10 s (2 brought the same items), slowest 130 ms, 1,000 B, 10 stacks; 0 identical skipped"), "meter: the old line is the prefix, unchanged [" + line + "]");
        Check(line.Contains("; slowest reload: 3 change calls; game rebuild 100 ms before the first call, 3 ms in subscribers, 18 ms between calls"), "RULE meter: the split shown is the SLOWEST load's, not the latest [" + line + "]");
        Check(line.Contains("our other postfixes 0.4+0.1 ms"), "RULE meter: our two other Load postfixes' time is the slowest load's, not the latest's [" + line + "]");
        Check(line.Contains("; after a load, slowest display pass: index 12.5 ms, shelves 50.0 ms"), "RULE meter: the display pass figures are each the slowest in the window [" + line + "]");
        line = m.Due(20, "w");
        Check(line == null, "meter: nothing after the window closed");
        m.Load(21, 5, 10, 1, false);
        line = m.Due(31, "shed 3:4");
        Check(line == "shed 3:4: 1 reload in 10 s (0 brought the same items), slowest 5.0 ms, 10 B, 1 stack; 0 identical skipped", "RULE meter: a load without a split (the old call) writes exactly the old line; the split and display figures do not leak from the last window [" + line + "]");
        var d = new ReloadMeter(); d.Display(0, 1, 2);
        Check(d.Due(10, "x") == null, "RULE meter: a display pass alone (no load, no skip) writes no line: a quiet building stays quiet");
        d.Load(11, 5, 10, 1, false, null, 0, 0);
        Check(!d.Due(21, "x").Contains("display pass"), "RULE meter: a display pass BEFORE the window opened is not 'after a load' and is not kept");
        var e = new ReloadMeter(); e.Skip(0, 0.3, 10, 1); e.Display(1, 2.0, 0);
        Check(e.Due(10, "x").EndsWith("after a load, slowest display pass: index 2.0 ms, shelves 0.0 ms"), "meter: a pass after a skip is kept too (the window is open)");
        var pf = new ReloadMeter(); pf.PostfixRows(9); pf.PostfixStamp(9); pf.Load(0, 5, 10, 1, false, new ReloadSplit().Snapshot(), 0, 0);
        Check(pf.Due(10, "x").Contains("our other postfixes 0.0+0.0 ms"), "RULE meter: postfix marks before any load belong to no load and are dropped");
        var r = new ReloadMeter(); r.Load(0, 5, 10, 1, false, null, 0, 0);
        Check(r.Due(10, "y") == "y: 1 reload in 10 s (0 brought the same items), slowest 5.0 ms, 10 B, 1 stack; 0 identical skipped", "meter: a null split and zero postfix times add nothing");
    }

    // Logging off = nothing new subscribed, nothing timed: today's code path exactly.
    static void Markers(Action<bool, string> Check)
    {
        Check(!ReloadRules.Markers(false) && ReloadRules.Markers(true), "RULE markers: the two timing subscribers exist only while Log reloads is on at the moment the building's state is made");
        // The hook's source: the markers are added only under ReloadRules.Markers(log); the early return for both settings off is
        // the lag-r2 line unchanged; the reporters do nothing without LogOn; no patch on anything new.
        string src = Source("src/Reload.cs");
        if (src == null) { System.Console.WriteLine("  (skip: src/Reload.cs not found)"); return; }
        Check(src.Contains("if (ReloadRules.Markers(log))") && src.Contains("inv.m_onChanged = (Action)Delegate.Combine(new Action(st.MarkChainStart), inv.m_onChanged);") && src.Contains("if (st.Split != null) inv.m_onChanged += st.MarkChainEnd;"),
            "RULE markers source: prepended and appended marks are inside the Markers(log) gate");
        Check(src.Contains("if (!ReloadRules.Watch(log, skip, once) || !Warehouse.Is(__instance)) return true;"), "RULE markers source: the all-settings-off early return is the lag-r2 line with the third setting (lag round 4)");
        Check(System.Text.RegularExpressions.Regex.Matches(src, @"\[HarmonyPatch\(").Count == 1, "RULE markers source: Reload.cs still patches exactly one method (Container.Load); the census reads Harmony.GetPatchInfo, it patches nothing");
        foreach (var r in new[] { "ReportRows", "ReportStamp", "ReportDisplay" })
            Check(System.Text.RegularExpressions.Regex.IsMatch(src, @"public static void " + r + @"\([^)]*\) \{ if \(LogOn && c && states\.TryGetValue\(c, out var st\)\)"), "RULE markers source: " + r + " does nothing unless Log reloads is on and the hook already knows the building");
        string code = System.Text.RegularExpressions.Regex.Replace(src, @"//[^\n]*", "");
        string describe = Source("src/ReloadCheck.cs"); int at = describe.IndexOf("static string Describe("); describe = describe.Substring(at, describe.IndexOf("static string Differs(") - at);
        Check(!code.Contains("m_crafter") && !describe.Contains("m_crafter") && !describe.Contains("Crafter"), "RULE privacy source: neither the hook's code nor the explanation's Describe reads a crafter name or id");
    }

    static string Source(string rel)
    {
        string p = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../", rel));
        return System.IO.File.Exists(p) ? System.IO.File.ReadAllText(p) : null;
    }
}
