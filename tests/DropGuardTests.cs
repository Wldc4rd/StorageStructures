// safe-r1 B, C, D: the server's drop guard and held copies (src/Logic/DropGuard.cs), rotation that keeps the last full copy
// (Journal.ToPrune with stack counts), and the admin panel's held tag (src/Logic/AdminPanel.cs).
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Logic;

static class DropGuardTests
{
    public static void Run(Action<bool, string> Check)
    {
        var t = new DateTime(2026, 12, 22, 0, 53, 0, DateTimeKind.Utc);
        // --- B: what counts as a drop ---
        Check(DropGuard.IsDrop(1336, 0), "RULE many -> none is a drop (the incident: 1336 -> 0)");
        Check(DropGuard.IsDrop(1336, 600) && !DropGuard.IsDrop(1336, 668) && !DropGuard.IsDrop(1336, 700), "RULE more than half gone at once is a drop; half or less is not");
        Check(DropGuard.IsDrop(10, 0) && !DropGuard.IsDrop(9, 0), "RULE from 10 stacks up; a small chest-sized change is not watched");
        Check(!DropGuard.IsDrop(0, 0) && !DropGuard.IsDrop(100, 100) && !DropGuard.IsDrop(100, 140), "no drop when nothing fell");
        Check(DropGuard.Mask(31415926000004321L) == "…4321" && DropGuard.Mask(42) == "…42" && !DropGuard.Mask(123456789012L).Contains("1234567"), "RULE the writer's session id is masked to its last 4 digits");
        string line = DropGuard.WarningLine("1_170171", "sstruct_warehouse", 1336, 0, 987654321098L);
        Check(line.Contains("1336") && line.Contains(" 0 stacks") && line.Contains("…1098") && !line.Contains("987654321098") && line.Contains("HELD"), "warning line: before/after counts, masked owner, says a held copy was kept");
        var ex = new ExpectedWrites();
        ex.Mark("1_1", t);
        Check(ex.IsExpected("1_1", t.AddSeconds(9)) && !ex.IsExpected("1_1", t.AddSeconds(11)) && !ex.IsExpected("2_2", t), "RULE the server's own restore/evacuate write is expected for 10 s, only for that building");

        // --- B: held copies, at most N per building ---
        var held = new List<string>();
        for (int i = 0; i < 5; i++) held.Add("/b/held/" + Journal.FileName("1_1", t.AddMinutes(i)));
        held.Add("/b/held/" + Journal.FileName("2_2", t));
        var hp = DropGuard.HeldToPrune(held, "1_1", 3);
        Check(hp.Count == 2 && hp[0].Contains("T005300") && hp[1].Contains("T005400"), "RULE at most 3 held copies per building: the 2 oldest of 5 go");
        Check(DropGuard.HeldToPrune(held, "2_2", 3).Count == 0 && DropGuard.HeldToPrune(held, "1_1", 0).Count == 4, "other building untouched; max 0 still keeps one");
        Check(DropGuard.IsHeldPath("/x/backups/held/1_1.20261222T005136959.sstruct") && !DropGuard.IsHeldPath("/x/backups/1_1.20261222T005136959.sstruct"), "held copies are told apart by their folder");

        // --- B across a restart: the id is new, the place is the same ---
        BackupRecord R(string id, float x, int st, int min, string prefab = "sstruct_warehouse") => new BackupRecord { Prefab = prefab, ZdoUser = 1, ZdoId = uint.Parse(id), X = x, Y = 30f, Z = -12f, Stacks = st, Utc = t.AddMinutes(min) };
        var disk = new List<BackupRecord> { R("170171", 100f, 1336, -10), R("170171", 100f, 1336, -9), R("5", 100.02f, 7, -30), R("6", 140f, 900, -1), R("7", 100f, 50, -2, "sstruct_shed") };
        var pr = DropGuard.Predecessor(disk, "sstruct_warehouse", 100f, 30f, -12f, "1_190766", id => false);
        Check(pr != null && pr.Id == "1_170171" && pr.Stacks == 1336 && pr.Utc == t.AddMinutes(-9), "RULE after a restart the building is matched to its newest copy at the same place under the old id");
        Check(DropGuard.IsDrop(pr.Stacks, 0), "MODEL a warehouse saved full and loaded empty after a restart counts as a drop");
        Check(DropGuard.Predecessor(disk, "sstruct_warehouse", 100f, 30f, -12f, "1_190766", id => id == "1_170171").Id == "1_5", "RULE an old id still in the world is not a predecessor");
        Check(DropGuard.Predecessor(disk, "sstruct_warehouse", 100.2f, 30f, -12f, "1_190766", null) == null, "RULE another place (20 cm off) is not a predecessor");
        Check(DropGuard.Predecessor(disk, "sstruct_warehouse", 100f, 30f, -12f, "1_170171", null).Id == "1_5", "the building's own id is never its predecessor");
        Check(DropGuard.RestartLine("1_190766", "1_170171", "sstruct_warehouse", 1336, 0).Contains("1_170171") && DropGuard.RestartLine("1_190766", "1_170171", "sstruct_warehouse", 1336, 0).Contains("HELD"), "restart warning names the old id and the held copy");

        // --- C: rotation never drops the last full copy while the newest is empty ---
        // The incident's rhythm: 4 full copies, then empty ones every minute.
        var files = new List<string>(); var stacks = new Dictionary<string, int>();
        void Add(int min, int n) { var f = "/b/" + Journal.FileName("1_170171", t.AddMinutes(min)); files.Add(f); stacks[f] = n; }
        Add(-5, 1336); Add(-4, 1336); Add(-3, 1336); Add(-2, 1336);
        for (int i = 0; i < 6; i++) Add(i, 0);
        string lastFull = files[3];
        var plain = Journal.ToPrune(files, "1_170171", 5);
        Check(plain.Contains(lastFull), "MODEL today's rotation: five empty copies push the last full one out");
        var kept = Journal.ToPrune(files, "1_170171", 5, f => stacks[f]);
        Check(!kept.Contains(lastFull) && kept.Count == plain.Count - 1, "RULE with stack counts: the newest full copy is kept while the newest copy is empty (keep 5 becomes 6)");
        Check(kept.All(f => stacks[f] == 1336 || stacks[f] == 0) && kept.Contains(files[0]), "older full copies still rotate out");
        // newest becomes full again: normal rotation resumes.
        Add(10, 1336);
        var again = Journal.ToPrune(files, "1_170171", 5, f => stacks[f]);
        Check(again.SequenceEqual(Journal.ToPrune(files, "1_170171", 5)), "RULE newest copy full: rotation as before");
        // unreadable copies are not 'full'.
        var f2 = new List<string> { "/c/" + Journal.FileName("3_3", t), "/c/" + Journal.FileName("3_3", t.AddMinutes(1)), "/c/" + Journal.FileName("3_3", t.AddMinutes(2)) };
        var p2 = Journal.ToPrune(f2, "3_3", 1, f => f == f2[1] ? -1 : f == f2[0] ? 7 : 0);
        Check(!p2.Contains(f2[0]) && p2.Contains(f2[1]), "an unreadable copy does not count as full; the older readable full one is kept");
        Check(Journal.ToPrune(f2, "3_3", 1, f => throw new Exception("io")).Count == 2, "a reader that throws protects nothing (normal rotation, never a crash)");

        // --- D: the admin panel names a held copy ---
        var entries = new List<CopyEntry>
        {
            new CopyEntry { Index = 0, Utc = t.AddMinutes(2), Stacks = 0, ShaPrefix = "8848b45d0e78" },
            new CopyEntry { Index = 1, Utc = t.AddMinutes(1), Stacks = 1336, ShaPrefix = "6ad8fecbeeab", Held = true },
        };
        var back = AdminPanel.ParseList(AdminPanel.EncodeList("1_170171", entries), out _);
        Check(back.Count == 2 && !back[0].Held && back[1].Held && back[1].Stacks == 1336, "RULE the held mark travels in the panel list reply");
        Check(AdminPanel.ParseList("sstruct_panel 1_1\n0\t" + t.Ticks + "\t3\tabc", out _)[0].Held == false, "an older server's reply (4 fields) parses, not held");
        Check(AdminPanel.Tag(back[1], 1) == "held" && AdminPanel.Tag(back[0], 0) == "newest" && AdminPanel.Tag(new CopyEntry { Held = true }, 0) == "newest, held", "RULE the panel tags the held copy 'held'");
        Check(AdminPanel.HeldNote.Contains("held") && AdminPanel.HeldNote.Contains("never"), "the panel explains what held means");
    }
}
