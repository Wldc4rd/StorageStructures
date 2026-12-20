// 0.4.0: checks of the pure pieces of task A (src/Logic/SmallRules.cs).
using System;
using StorageStructures.Logic;

static class FixTests
{
    public static void RunA(Action<bool, string> Check)
    {
        Check(SmallRules.RemoveMessage("$msg_cantremovenow", true, true) == "$sstruct_msg_notempty", "RULE remove msg: our refused building inside RemovePiece -> our sentence");
        Check(SmallRules.RemoveMessage("$msg_cantremovenow", true, false) == "$msg_cantremovenow", "RULE remove msg: another piece refused -> vanilla message kept");
        Check(SmallRules.RemoveMessage("$msg_cantremovenow", false, true) == "$msg_cantremovenow", "RULE remove msg: outside RemovePiece -> unchanged");
        Check(SmallRules.RemoveMessage("$msg_privatezone", true, true) == "$msg_privatezone", "RULE remove msg: any other message unchanged");

        string h = SmallRules.HoverText("$sstruct_shed", false);
        Check(!h.Contains("stackall") && h.Contains("$piece_container_open") && h.StartsWith("$sstruct_shed\n"), "RULE hover: no hold-to-stack hint, open hint kept");
        Check(SmallRules.HoverText("$sstruct_shed", true).StartsWith("$sstruct_shed ( $piece_container_empty )"), "hover: empty marker as vanilla");

        Check(SmallRules.RowClickTake(true, true) == 0, "RULE ctrl-click: left + Ctrl takes the whole stack (All = 0)");
        Check(SmallRules.RowClickTake(true, false) == -1 && SmallRules.RowClickTake(false, true) == -1, "RULE ctrl-click: plain click or right click does nothing");

        string full = "Upgrade to 240 stacks: 60 Corewood, 30 Fine wood, 10 Bronze; needs Forge level 1";
        string s = SmallRules.UpgradeShort(full, 48);
        Check(s == "Upgrade to 240 stacks (hover for cost)" && s.Length <= 48, "RULE labels: long upgrade quote shortened to fit, cost in the hover");
        Check(SmallRules.UpgradeShort("No further upgrade.", 48) == "No further upgrade.", "labels: a short text is kept whole");
        Check(SmallRules.UpgradeShort(new string('x', 60), 48).Length <= 48, "labels: a long text without a colon is cut to fit, never overflows");
        // 0.7.0: the largest-size line was cut mid-word in the author's pictures ("Build a b…"); it now ends at a sentence or a word.
        string largest = "This building is at its largest size. Build a bigger one to grow further (empty this one first).";
        string ls = SmallRules.UpgradeShort(largest, 48);
        Check(ls == "This building is at its largest size." && ls.Length <= 48, $"RULE labels: the largest-size line is cut at its first sentence, whole ('{ls}')");
        string ws = SmallRules.UpgradeShort("The server's upgrade cost setting for tier 3 is malformed (no colon); ask an admin.", 48);
        Check(ws.Length <= 48 && ws.EndsWith("…") && !ws.EndsWith(" …") && "The server's upgrade cost setting for tier 3 is malformed (no colon); ask an admin.".StartsWith(ws.TrimEnd('…') + " "), $"RULE labels: a long line without a sentence end is cut at a word ('{ws}')");
        Check(SmallRules.DepositKindsShort.Length <= 22 && SmallRules.DepositAllShort.Length <= 30, "labels: deposit labels short enough for their buttons (about 7 px per char at 16 px)");
        // 0.8.0 check (not a redo of the 0.7.0 fix): the bottom button's label for every tier and size, with the shipped default costs
        // and stations and the two refusal lines, is shown whole on the 505 px button (48 chars x 7 px at 16 px = 336 px; it also
        // best-fits down to 10 px). The texts are the ones Upgrades.Describe / QuoteFor build from Settings' defaults.
        string[] perTier =
        {
            "Upgrade to 240 stacks: 60 Round log, 30 Fine wood, 10 Bronze; needs Forge level 1",       // shed tier 0 -> 1
            "This building is at its largest size. Build a bigger one to grow further (empty this one first).",   // shed tier 1, warehouse tier 4
            "Upgrade to 1,200 stacks: 80 Fine wood, 40 Iron, 10 Silver; needs Forge level 2",         // storehouse tier 2 -> 3
            "The server's upgrade cost setting for tier 3 is malformed (no colon); ask an admin.",
            "The upgrade cost names an unknown item 'BronzeNailz'; ask an admin.",
            "The upgrade station setting names 'forge_ext1', which is not a crafting station; ask an admin.",
        };
        foreach (var t in perTier)
        {
            string lbl = SmallRules.UpgradeShort(t, 48);
            // whole = the full text, or the designed "<head> (hover for cost)" form, or a cut exactly at a sentence end or at a space (the
            // character after the kept part in the full text is a space); never a cut inside a word ("Build a b…").
            string kept = lbl.EndsWith("…") ? lbl.Substring(0, lbl.Length - 1) : lbl.EndsWith(" (hover for cost)") ? lbl.Substring(0, lbl.Length - 17) : lbl;
            bool atBoundary = kept == t || (t.StartsWith(kept) && (t[kept.Length] == ' ' || t[kept.Length] == ':'));
            bool whole = lbl.Length <= 48 && lbl.Length * 7 <= 505 && atBoundary;
            Check(whole, $"RULE bottom button label never cut mid-word and fits 505 px for '{t.Substring(0, 30)}…' -> '{lbl}'");
        }
    }
}
