// 0.8.0: checks of src/Logic/AdminPanel.cs (the storage window's admin panel: list order, labels, local time, admin
// gate, button rules, confirm boxes, the plain-words reply line, and the list request/answer on the sstruct_backups RPC pair).
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Logic;

static class AdminPanelTests
{
    static CopyEntry E(int idx, DateTime utc, int stacks) => new CopyEntry { Index = idx, Utc = utc, Stacks = stacks, ShaPrefix = "abcdef012345" };

    public static void Run(Action<bool, string> Check)
    {
        // The mock-up's clock: Today 11:18 local; player at UTC-8.
        var off = TimeSpan.FromHours(-8);
        var nowLocal = new DateTime(2026, 12, 17, 11, 20, 0);
        DateTime L(int day, int h, int m) => new DateTime(2026, 12, day, h, m, 0, DateTimeKind.Utc) - off;   // local time -> utc

        // --- admin gate (client side: hide only) ---
        Check(AdminPanel.ShowButton(true, true), "RULE admin button shown for a player the server says is an admin");
        Check(!AdminPanel.ShowButton(false, true), "RULE admin button hidden for everyone else");
        Check(!AdminPanel.ShowButton(true, false), "admin button only with the window open");
        // the server decision for a forged RPC from a non-admin (the same facts the commands use)
        Check(RestoreRules.Decide(new RestoreFacts { Admin = false }, DataVersion.Current) == RestoreVerdict.NotAdmin
            && RestoreRules.DecideSpill(new RestoreFacts { Admin = false }) == RestoreVerdict.NotAdmin
            && EvacuateRules.Decide(new EvacuateFacts { Admin = false, Stacks = 5, Copy = CopyOutcome.Written }) == EvacuateVerdict.NotAdmin,
            "RULE a non-admin who forges any of the three RPCs is refused by the server's decision (Admin fact first)");

        // --- 0.8.1: Restore and Empty release the building first (the 0.8.0 defect: the admin's own open window made the server refuse both) ---
        Check(AdminPanel.ReleasesFirst(PanelAction.Empty), "RULE 0.8.1 Empty closes the building before it asks (the server refuses a building in use, and the open window IS the use)");
        Check(AdminPanel.ReleasesFirst(PanelAction.Restore), "RULE 0.8.1 Restore closes the building before it asks");
        Check(!AdminPanel.ReleasesFirst(PanelAction.List), "0.8.1 List writes nothing into the building and is asked with the window open");
        Check(!AdminPanel.SendDue(10.5f, 10f), "RULE 0.8.1 the request is held back until the in-use flag has had time to reach the server (0.5 s after release: not yet)");
        Check(AdminPanel.SendDue(10f + AdminPanel.ReleaseDelaySeconds, 10f) && AdminPanel.ReleaseDelaySeconds >= 0.5f, "0.8.1 the request goes out once the delay has passed, and the delay is at least ten ZDO send ticks");
        Check(AdminPanel.AnswerStillAwaited(20f, 10f) && !AdminPanel.AnswerStillAwaited(10f + AdminPanel.AnswerWaitSeconds + 0.1f, 10f), "0.8.1 a reply long after the request is not taken as its answer");
        // the server rule is unchanged: a building in use is still refused, whoever asks
        var inUse = new EvacuateFacts { Admin = true, Ours = true, Stacks = 5, InUse = true, Copy = CopyOutcome.Written };
        Check(EvacuateRules.Decide(inUse) == EvacuateVerdict.InUse && RestoreRules.Decide(new RestoreFacts { Admin = true, TargetInUse = true, TargetMaxRows = 24 }, DataVersion.Current) == RestoreVerdict.TargetInUse,
            "RULE 0.8.1 the server still refuses a building that is open on a screen (another player's)");

        // --- order and labels ---
        var utcs = new[] { L(17, 11, 12), L(17, 11, 18), L(16, 20, 5), L(17, 9, 41), L(17, 11, 17) };
        var stacks = new[] { 128, 6, 96, 127, 1 };
        var entries = utcs.Select((u, i) => E(i, u, stacks[i])).ToList();
        var ordered = AdminPanel.Order(entries);
        Check(ordered.Select(e => e.Stacks).SequenceEqual(new[] { 6, 1, 128, 127, 96 }), "RULE list newest first (mock-up order: 11:18, 11:17, 11:12, 9:41, yesterday 20:05)");
        var labels = ordered.Select(e => AdminPanel.WhenLabel(e.Utc + off, nowLocal)).ToList();
        Check(labels.SequenceEqual(new[] { "Today 11:18", "Today 11:17", "Today 11:12", "Today 9:41", "Yesterday 20:05" }), $"RULE time labels in the player's local time as drawn ({string.Join(" | ", labels)})");
        Check(AdminPanel.WhenLabel(new DateTime(2026, 12, 15, 9, 41, 0), nowLocal) == "Dec 15 9:41", "older copies show month and day");
        Check(AdminPanel.WhenLabel(new DateTime(2026, 12, 17, 0, 5, 0), nowLocal) == "Today 0:05", "midnight hour shows as 0:05");
        Check(AdminPanel.StacksLabel(1) == "1 stack" && AdminPanel.StacksLabel(128) == "128 stacks" && AdminPanel.StacksLabel(1200) == "1,200 stacks", "RULE stack count label: singular for 1, thousands separator");
        Check(AdminPanel.Tag(0) == "newest" && AdminPanel.Tag(1) == "" && AdminPanel.Tag(4) == "", "RULE only the first (newest) row carries the 'newest' tag");
        Check(AdminPanel.SelectedLine(ordered[2], nowLocal, off) == "Selected: Today 11:12, 128 stacks", "selected line as drawn");
        Check(AdminPanel.SelectedLine(null, nowLocal, off) == "No copy selected.", "selected line without a selection");

        // --- the request and answer on the existing RPC pair ---
        string req = AdminPanel.ListRequest("1_12846");
        Check(AdminPanel.IsListRequest(req, out string rid) && rid == "1_12846", "RULE the panel's list request rides sstruct_RPC_Backups as filter 'panel:<id>'");
        Check(!AdminPanel.IsListRequest("shed", out _) && !AdminPanel.IsListRequest("", out _) && !AdminPanel.IsListRequest(null, out _) && !AdminPanel.IsListRequest("panel:", out _),
            "a console filter word is not a panel request (the console listing is unchanged)");
        string wire = AdminPanel.EncodeList("1_12846", entries);
        Check(AdminPanel.IsListReply(wire) && !AdminPanel.IsListReply("3 copies in /x") && !AdminPanel.IsListReply(null), "a list answer is marked for the panel; command replies are not");
        var back = AdminPanel.ParseList(wire, out string bid);
        Check(bid == "1_12846" && back.Count == 5 && back.Select(e => e.Stacks).SequenceEqual(new[] { 6, 1, 128, 127, 96 }) && back[2].Utc == L(17, 11, 12) && back[2].Utc.Kind == DateTimeKind.Utc && back[0].ShaPrefix == "abcdef012345",
            "RULE list answer round-trips: id, newest first, UTC ticks, stacks, sha prefix");
        Check(AdminPanel.ParseList("sstruct_panel 1_1\n0\tnotanumber\t3\n1\t" + L(17, 1, 0).Ticks + "\t2", out _).Count == 1, "an unreadable line is skipped, the rest kept");
        Check(AdminPanel.ParseList("Only a server admin (adminlist.txt) may do this.", out _) == null, "a refusal is not a list");
        Check(AdminPanel.ParseList(AdminPanel.EncodeList("1_1", new List<CopyEntry>()), out _).Count == 0, "no copies -> empty list");

        // --- button rules ---
        var b = AdminPanel.Buttons(hasSelection: true, stacksNow: 0, busy: false);
        Check(b.Restore && !b.Empty, "RULE empty building + a selected copy: Restore on, Empty off");
        b = AdminPanel.Buttons(true, 128, false);
        Check(b.Restore && b.Empty, "RULE 0.8.2 building holding items: Restore on (it warns, then overwrites), Empty on");
        b = AdminPanel.Buttons(false, 128, false);
        Check(!b.Restore && b.Empty, "RULE no copy selected: Restore off");
        b = AdminPanel.Buttons(true, 0, true);
        Check(!b.Restore && !b.Empty, "while a request is out nothing is pressable");
        b = AdminPanel.Buttons(true, 128, true);
        Check(!b.Restore && !b.Empty, "while a request is out nothing is pressable on a full building either");

        // --- 0.8.2: overwrite is asked for only after the overwrite warning, and the server saves the contents first ---
        Check(AdminPanel.RestoreOverwrites(131) && AdminPanel.RestoreOverwrites(1), "RULE 0.8.2 a building holding items is restored as an overwrite");
        Check(!AdminPanel.RestoreOverwrites(0), "RULE 0.8.2 an empty building is asked WITHOUT overwrite (items arriving after the box make the server refuse)");
        var own = new RestoreFacts { TargetStacks = 131, SameBuilding = true, SourceExists = true, SourceStacks = 131, TargetMaxRows = 99 };
        Check(RestoreRules.Decide(own, DataVersion.Current) == RestoreVerdict.TargetNotEmpty, "RULE 0.8.2 without the overwrite flag a full building is still refused");
        own.Force = true;
        Check(RestoreRules.Decide(own, DataVersion.Current) == RestoreVerdict.Ok, "RULE 0.8.2 with the overwrite flag a building's own copy goes into it while it holds items");
        own.TargetInUse = true;
        Check(RestoreRules.Decide(own, DataVersion.Current) == RestoreVerdict.TargetInUse, "RULE 0.8.2 the overwrite flag does not get past a building in use");
        own.TargetInUse = false; own.Admin = false;
        Check(RestoreRules.Decide(own, DataVersion.Current) == RestoreVerdict.NotAdmin, "RULE 0.8.2 the overwrite flag does not get past the admin check");
        Check(RestoreRules.NeedsCopyFirst(new RestoreFacts { TargetStacks = 1 }) && !RestoreRules.NeedsCopyFirst(new RestoreFacts { TargetStacks = 0 }), "RULE 0.8.2 a building holding anything is copied before it is overwritten; an empty one needs no copy");
        Check(RestoreRules.OverwriteMayProceed(CopyOutcome.Written) && RestoreRules.OverwriteMayProceed(CopyOutcome.IdenticalHeld), "0.8.2 overwrite proceeds once the contents are on disk (new copy or identical one held)");
        Check(!RestoreRules.OverwriteMayProceed(CopyOutcome.Failed), "RULE 0.8.2 no copy of the current contents, no overwrite");
        Check(AdminPanel.RestoreHint(131) == "Replaces what the building holds now (131 stacks). Those are saved as a new copy first." && AdminPanel.RestoreHint(0) == AdminPanel.RestoreHintEmpty, "RULE 0.8.2 the Restore hint says what will be replaced, as drawn");

        // --- confirm boxes ---
        var ce = AdminPanel.ConfirmEmpty("Storage shed", 128);
        Check(ce.Title == "Empty this building?" && ce.Body == "All 128 stacks in Storage shed move into crates in front of its door. A backup copy is saved first." && ce.Yes == "Empty into crates" && ce.No == "Cancel",
            "RULE the Empty confirm box reads as drawn");
        var cr = AdminPanel.ConfirmRestore("Storage shed", 0, ordered[2], nowLocal, off);
        Check(cr.Title == "Restore this copy?" && cr.Body == "The 128 stacks saved Today 11:12 go into Storage shed, which is empty." && cr.Yes == "Restore" && cr.No == "Cancel",
            "RULE the Restore confirm box for an empty building reads as drawn");
        var co = AdminPanel.ConfirmRestore("Storage shed", 131, ordered[2], nowLocal, off);
        Check(co.Title == "Replace this building's contents?" && co.Body == "The 131 stacks now in Storage shed will be REPLACED by the 128 stacks saved Today 11:12. What is in the building now is saved as a new backup copy first." && co.Yes == "Replace contents" && co.No == "Cancel",
            "RULE 0.8.2 the overwrite warning names both counts, the building and the copy, as drawn");
        Check(co.Yes.Length * 8 <= 190 && co.Body.Length * 7.0 <= 3 * 388 + 388, "0.8.2 the overwrite warning fits its box (four lines of 388 px at 14 px)");

        // --- the bottom line in plain words (no ids, no 'see log') ---
        string evac = "1:12846: 128 stacks -> 3 crate(s) outside, in front of its door (backup copy written).\nsstruct_evacuate: 1 building(s) emptied into 3 crate(s) by 5; backup copies: 1 written, 0 already held.";
        Check(AdminPanel.Plain(evac) == "Saved a copy, moved 128 stacks into 3 crates in front of the door.", $"RULE evacuate success as drawn ('{AdminPanel.Plain(evac)}')");
        string evacHeld = "1:12846: 1 stacks -> 1 crate(s) outside, in front of its door (an identical backup copy already existed).\nsstruct_evacuate: ...";
        Check(AdminPanel.Plain(evacHeld) == "A copy already existed; moved 1 stack into 1 crate in front of the door.", "evacuate with an identical copy held says so");
        Check(AdminPanel.Plain("1:12846: in use, skipped; close it first.\nsstruct_evacuate: 0 building(s)...") == "Close the building on the other player's screen first.", "RULE in-use refusal as drawn");
        Check(AdminPanel.Plain("1:12846: no backup copy could be written (the server log names the error), not evacuated.\n...") == "No backup copy could be written, so nothing was moved (the server log names the error).", "copy failure in plain words");
        Check(AdminPanel.Plain("1:12846: already empty.\n...") == "This building is already empty.", "already empty");
        Check(AdminPanel.Plain("sstruct_restore: restored: 128 stacks from 1_12846 copy 0 (2026-12-17 19:12Z, sha abcdef012345) into sstruct_shed 1:12846") == "Restored 128 stacks into this building.", "restore success without ids");
        Check(AdminPanel.Plain("sstruct_restore: That building still holds 3 stack(s). Restore only into an EMPTY building (add `force` to overwrite; what it holds is saved as a backup copy first).") == "This building still holds items; restore only into an empty building.", "RULE restore refusal: no force hint in the panel");
        Check(AdminPanel.Plain("sstruct_restore: Close the building first (someone has it open).") == "Close the building on the other player's screen first.", "restore in-use refusal");
        Check(AdminPanel.Plain("sstruct_restore: The copy needs 240 rows; this building's size shows at most 24. Restore into a bigger size.") == "The copy needs 240 rows; this building's size shows at most 24. Restore into a bigger size.", "wrong size passes through whole");
        Check(AdminPanel.Plain("sstruct_spill: 128 stacks from 1_12846 copy 0 placed in 3 crate(s) at (1.0, 2.0, 3.0) by 5. The copy stays on disk.") == "Dropped 128 stacks into 3 crates at your feet. The copy stays in the list.", "spill success as drawn");
        Check(AdminPanel.Plain("sstruct_spill: refused: the game has no CargoCrate container prefab") == "Could not drop the crates: the game has no CargoCrate container prefab", "spill refusal");
        Check(AdminPanel.Plain("Only a server admin (adminlist.txt) may do this.") == "Only a server admin may do this.", "non-admin refusal (forged RPC)");
        Check(AdminPanel.Plain("sstruct_spill: No backup copy '1_1' in the server's backup folder (sstruct_backups lists them).") == "That copy is no longer in the server's backup folder.", "missing copy without the id");
        foreach (var s in new[] { evac, evacHeld, "sstruct_restore: Backup '1_12846' cannot be read: truncated", "sstruct_restore: Backup '1_1' failed its SHA-256 check; the copy is damaged and was not used." })
        {
            string p = AdminPanel.Plain(s);
            Check(!p.Contains("12846") && !p.Contains("1_1") && !p.Contains("see log") && !p.Contains("sstruct_"), "RULE plain line carries no id, command name or 'see log': " + p);
        }
        Check(AdminPanel.Plain("") == "No answer from the server." && AdminPanel.Plain("sstruct_x: something new") == "something new", "fallbacks");

        // --- labels fit their buttons (about 7 px per character at 16 px; the panel is 300 px wide, buttons 268 px) ---
        foreach (var l in new[] { AdminPanel.RestoreLabel, AdminPanel.EmptyLabel }) Check(l.Length * 7 <= 268, "panel button label fits 268 px at 16 px: " + l);
        foreach (var l in new[] { AdminPanel.RestoreHint(0), AdminPanel.RestoreHint(12345), AdminPanel.EmptyHint }) Check(l.Length * 5.5 <= 2 * 264, "panel hint fits two lines of 264 px at 12 px: " + l);
        Check(AdminPanel.ListHeading.Length * 6 <= 268 && AdminPanel.NowHeading.Length * 8 <= 268 && AdminPanel.RestoreGroup.Length * 8 <= 268 && AdminPanel.PutBackHeading.Length * 6 <= 268, "panel headings fit");
        string okOver = "sstruct_restore: restored with force (logged): 128 stacks from 1_12846 copy 2 (2026-12-17 19:12Z, sha abcdef012345) into sstruct_shed 1:12846 FORCE by 5: target held 131, source holds 131" + RestoreRules.SavedFirst(131, "1_12846-x.sstruct");
        Check(AdminPanel.Plain(okOver) == "Restored 128 stacks into this building. What it held before is saved as a new copy.", $"RULE 0.8.2 an overwrite's answer says the old contents were saved ('{AdminPanel.Plain(okOver)}')");
        Check(AdminPanel.Plain("sstruct_restore: " + RestoreRules.PreCopyFailed(131, "disk full")) == "What the building holds could not be saved first, so nothing was changed (the server log names the error).", "RULE 0.8.2 a failed save-first is told as nothing changed");
        Check(AdminPanel.AdminButton.Length * 8 <= 90, "Admin button label fits its 90 px slot");
        Check(ce.Yes.Length * 8 <= 190 && ce.No.Length * 8 <= 190, "confirm buttons fit 190 px");
    }
}
