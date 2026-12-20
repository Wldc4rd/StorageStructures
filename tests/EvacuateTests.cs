// 0.8.0: checks of src/Logic/EvacuateRules.cs and Journal.HeldOnDisk (the sstruct_evacuate "backup copy FAILED" defect
// the author met on 12/17: a shed whose contents equalled a 40 s old copy on disk was refused).
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Logic;

static class EvacuateTests
{
    static BackupRecord Rec(byte[] items, DateTime utc) => new BackupRecord { Prefab = "sstruct_shed", ZdoUser = 1, ZdoId = 777, Tier = 1, Rows = 24, DataVersion = 1, ModVersion = "0.8.0", ItemFormat = 110, Utc = utc, Stacks = 3, Items = items };

    static EvacuateFacts Good(CopyOutcome o) => new EvacuateFacts { Admin = true, Ours = true, Stacks = 5, InUse = false, Copy = o, BackupsOn = true };

    public static void Run(Action<bool, string> Check)
    {
        var t0 = new DateTime(2026, 12, 17, 18, 40, 0, DateTimeKind.Utc);
        var a = JournalTests.SampleItems(3); var b = JournalTests.SampleItems(4);
        const string id = "1_777";
        var disk = new Dictionary<string, byte[]>();
        string f0 = "/b/" + Journal.FileName(id, t0);
        disk[f0] = Journal.Encode(Rec(a, t0));

        // --- the defect, at the level the product decided it (0.6.0-0.7.0 Rescue.cs: TryCopy(force) false = refuse; TryCopy's gate is Journal.Due) ---
        var st = new CopyState();
        Journal.Seed(st, disk.Keys, id, f => disk[f]);
        bool oldRuleCopied = Journal.Due(st, Journal.Sha256(a), t0.AddSeconds(40), TimeSpan.FromSeconds(60), force: true);
        Check(!oldRuleCopied, "0.6.1 debounce: contents equal to the newest copy -> no new copy even when forced (correct for the journal; the evacuate defect read it as a failure)");

        // --- the fix: the decision over the three-way outcome ---
        Check(EvacuateRules.Decide(Good(CopyOutcome.Written)) == EvacuateVerdict.Ok, "RULE evacuate: copy written now -> go ahead");
        Check(EvacuateRules.Decide(Good(CopyOutcome.IdenticalHeld)) == EvacuateVerdict.Ok, "RULE evacuate: an identical copy already on disk -> go ahead (the 12/17 defect: contents equal to the newest copy must be evacuated)");
        Check(EvacuateRules.Decide(Good(CopyOutcome.Failed)) == EvacuateVerdict.CopyFailed, "RULE evacuate: no copy could be written -> refused");
        var off = Good(CopyOutcome.Failed); off.BackupsOn = false;
        Check(EvacuateRules.Decide(off) == EvacuateVerdict.Ok, "RULE evacuate: backups disabled -> evacuated even without a copy (today's behaviour kept)");
        var f = Good(CopyOutcome.Written); f.Admin = false; Check(EvacuateRules.Decide(f) == EvacuateVerdict.NotAdmin, "RULE evacuate: non-admin refused (a forged RPC)");
        f = Good(CopyOutcome.Written); f.Ours = false; Check(EvacuateRules.Decide(f) == EvacuateVerdict.NotOurs, "evacuate: a vanilla chest is not ours");
        f = Good(CopyOutcome.Written); f.Stacks = 0; Check(EvacuateRules.Decide(f) == EvacuateVerdict.Empty, "evacuate: an empty building is reported, not copied");
        f = Good(CopyOutcome.Written); f.InUse = true; Check(EvacuateRules.Decide(f) == EvacuateVerdict.InUse, "evacuate: an open building is skipped");
        f = Good(CopyOutcome.Failed); f.Admin = false; Check(EvacuateRules.Decide(f) == EvacuateVerdict.NotAdmin, "evacuate: order, admin first");
        foreach (EvacuateVerdict v in Enum.GetValues(typeof(EvacuateVerdict))) Check(!string.IsNullOrEmpty(EvacuateRules.Message(v, Good(CopyOutcome.Failed))), "every evacuate verdict has words: " + v);
        string cf = EvacuateRules.Message(EvacuateVerdict.CopyFailed, Good(CopyOutcome.Failed));
        Check(cf.Contains("no backup copy could be written") && !cf.Contains("FAILED") && !cf.Contains("see log"), "RULE the refusal says what happened (no copy could be written), not 'FAILED (see log)'");

        // --- the words are true of each case ---
        Check(EvacuateRules.CopyNote(CopyOutcome.Written, true) == "backup copy written", "note: written");
        Check(EvacuateRules.CopyNote(CopyOutcome.IdenticalHeld, true) == "an identical backup copy already existed", "RULE note: an identical copy is reported as such, never as 'written'");
        Check(EvacuateRules.CopyNote(CopyOutcome.Failed, false).Contains("backups are off"), "note: backups off");
        string closing = EvacuateRules.Closing(2, 5, 42, written: 1, held: 1, none: 0);
        Check(closing.Contains("2 building(s)") && closing.Contains("5 crate(s)") && closing.Contains("1 written, 1 already held") && !closing.Contains("written first"), $"RULE closing line counts written and held copies, never 'backup copies written first' when one was held ('{closing}')");
        Check(EvacuateRules.Closing(0, 0, 1, 0, 0, 0).Contains("no backup copies needed"), "closing: nothing done");
        Check(EvacuateRules.Closing(1, 2, 1, 0, 0, 1).Contains("1 without a copy (backups off)"), "closing: backups off counted");

        // --- "identical copy held" means a verified file ON DISK, not a remembered hash ---
        string held = Journal.HeldOnDisk(disk.Keys, id, Journal.Sha256(a), p => disk[p], out var heldUtc);
        Check(held == f0 && heldUtc == t0, "RULE held on disk: the copy with the same SHA-256 is found and its time returned");
        Check(Journal.HeldOnDisk(disk.Keys, id, Journal.Sha256(b), p => disk[p], out _) == null, "held on disk: different contents -> none (a copy is written)");
        var gone = new Dictionary<string, byte[]>();   // the file was deleted; the server still remembers the hash (CopyState) - that is not enough
        Check(Journal.HeldOnDisk(gone.Keys, id, Journal.Sha256(a), p => gone[p], out _) == null && Journal.Same(st.Sha, Journal.Sha256(a)),
            "RULE remembered hash but the file is gone -> not held (a new copy must be written)");
        var damaged = new Dictionary<string, byte[]> { [f0] = disk[f0].Take(disk[f0].Length - 7).ToArray() };
        Check(Journal.HeldOnDisk(damaged.Keys, id, Journal.Sha256(a), p => damaged[p], out _) == null, "held on disk: a damaged copy of the same contents does not count");
        var two = new Dictionary<string, byte[]>(disk);
        string f1 = "/b/" + Journal.FileName(id, t0.AddMinutes(5));
        two[f1] = Journal.Encode(Rec(b, t0.AddMinutes(5)));   // newer copy with other contents; the older one still matches
        Check(Journal.HeldOnDisk(two.Keys, id, Journal.Sha256(a), p => two[p], out var u2) == f0 && u2 == t0, "held on disk: an OLDER copy with the same contents counts (any verified copy on disk)");
        var other = new Dictionary<string, byte[]> { ["/b/" + Journal.FileName("1_778", t0)] = Journal.Encode(Rec(a, t0)) };
        Check(Journal.HeldOnDisk(other.Keys, id, Journal.Sha256(a), p => other[p], out _) == null, "held on disk: another building's identical copy does not count");
        Check(Journal.HeldOnDisk(disk.Keys, id, null, p => disk[p], out _) == null, "held on disk: no hash -> none");
    }
}
