// 0.6.0 task D: checks of src/Logic/Journal.cs and src/Logic/ItemBytes.cs. The item bytes used here are written by a
// local copy of the game's ItemData.Save layout (decomp/ItemDrop.cs 465-519), so a round trip through ItemBytes.Parse proves the
// reader against that layout; when the real game assembly is present (refs/), ItemTests already checks the field list.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using StorageStructures.Logic;

static class JournalTests
{
    // Writes one item exactly as ItemDrop.ItemData.Save does (version 110).
    static void WriteItem(BinaryWriter w, int durHundredths, int x, int y, int worldLevel, int quality, int stack, int variant, long crafter, string crafterName, int prefabHash, List<KeyValuePair<string, string>> custom, bool cheated)
    {
        int f = 0;
        if (quality != 1) f |= 4; if (stack != 1) f |= 8; if (variant != 0) f |= 16; if (crafter != 0) f |= 32; if (prefabHash != 0) f |= 64; if (custom.Count != 0) f |= 128;
        w.Write(durHundredths); w.Write((byte)x); w.Write((byte)y); w.Write((byte)worldLevel); w.Write((byte)f);
        if ((f & 4) != 0) w.Write((ushort)quality);
        if ((f & 8) != 0) w.Write((ushort)stack);
        if ((f & 16) != 0) w.Write(variant);
        if ((f & 32) != 0) { w.Write(crafter); w.Write(crafterName); }
        if ((f & 64) != 0) w.Write(prefabHash);
        if ((f & 128) != 0) { if (custom.Count < 128) w.Write((byte)custom.Count); else { w.Write((byte)((custom.Count >> 8) | 0x80)); w.Write((byte)custom.Count); } }
        foreach (var kv in custom) { w.Write(kv.Key); w.Write(kv.Value); }
        w.Write((byte)(cheated ? 1 : 0));
    }

    public static byte[] SampleItems(int count = 3)
    {
        using (var ms = new MemoryStream())
        using (var w = new BinaryWriter(ms, Encoding.UTF8))
        {
            w.Write(110); w.Write((ushort)count);
            var cd = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("pov.sockets", "3:ruby,emerald"), new KeyValuePair<string, string>("note", "héllo ✓") };
            if (count > 0) WriteItem(w, 12345, 0, 0, 0, 1, 50, 0, 0, "", ItemBytes.StableHash("Wood"), new List<KeyValuePair<string, string>>(), false);
            if (count > 1) WriteItem(w, 9876, 3, 239, 2, 4, 1, 1, 1_000_077, "Tester7", ItemBytes.StableHash("SwordIron"), cd, true);
            for (int i = 2; i < count; i++) WriteItem(w, 0, i % 10, i / 10, 0, 1, 20, 0, 0, "", ItemBytes.StableHash("Stone"), new List<KeyValuePair<string, string>>(), false);
            return ms.ToArray();
        }
    }

    public static void Run(Action<bool, string> Check)
    {
        // --- ItemBytes ---
        Check(ItemBytes.StableHash("piece_chest_wood") == 328745978 && ItemBytes.StableHash("sstruct_shed") == -888335431, "StableHash matches the game's GetStableHashCode (two known values)");
        var bytes = SampleItems();
        var list = ItemBytes.Parse(bytes);
        Check(list.Version == 110 && list.Stacks == 3 && list.Units == 71, "parses version, count, stacks and units");
        var sword = list.Items[1];
        Check(sword.X == 3 && sword.Y == 239 && sword.WorldLevel == 2 && sword.Quality == 4 && sword.Stack == 1 && sword.Variant == 1 && sword.CrafterId == 1_000_077 && sword.CrafterName == "Tester7"
            && sword.PrefabHash == ItemBytes.StableHash("SwordIron") && sword.Cheated && sword.DurabilityHundredths == 9876, "every item field survives (grid y 239 = row 240, world level, quality, variant, crafter, cheat, durability)");
        Check(sword.Custom.Count == 2 && sword.Custom[0].Key == "pov.sockets" && sword.Custom[0].Value == "3:ruby,emerald" && sword.Custom[1].Value == "héllo ✓", "custom data pairs in order, UTF-8 intact");
        Check(list.Items[0].PrefabHash == ItemBytes.StableHash("Wood") && list.Items[0].Stack == 50 && list.Items[0].Custom.Count == 0, "plain stack");
        var names = new Dictionary<int, string> { [ItemBytes.StableHash("SwordIron")] = "SwordIron" };
        string d = ItemBytes.Describe(sword, names);
        Check(d.Contains("SwordIron") && d.Contains("q4") && d.Contains("Tester7") && d.Contains("pov.sockets=3:ruby,emerald") && d.Contains("cheated"), "Describe prints name, quality, crafter, custom data, cheat");
        Check(ItemBytes.Describe(list.Items[0], null).Contains("#" + ItemBytes.StableHash("Wood")), "unknown name prints the hash");
        bool threw = false; try { ItemBytes.Parse(bytes.Take(bytes.Length - 5).ToArray()); } catch (InvalidDataException) { threw = true; }
        Check(threw, "RULE truncated item bytes throw (never a partial read)");
        threw = false; try { ItemBytes.Parse(bytes.Concat(new byte[] { 1 }).ToArray()); } catch (InvalidDataException) { threw = true; }
        Check(threw, "trailing bytes throw");
        threw = false; try { ItemBytes.Parse(BitConverter.GetBytes(101).Concat(new byte[] { 0, 0 }).ToArray()); } catch (InvalidDataException) { threw = true; }
        Check(threw, "pre-108 layout is refused with a message, not guessed");
        var empty = ItemBytes.Parse(BitConverter.GetBytes(110).Concat(new byte[] { 0, 0 }).ToArray());
        Check(empty.Stacks == 0, "an empty container parses to zero stacks");
        var big = ItemBytes.Parse(SampleItems(2400));
        Check(big.Stacks == 2400 && big.Items[2399].Y == 239, "2,400 stacks parse; last at row 240");

        // --- Journal: file names ---
        var t = new DateTime(2026, 12, 17, 6, 1, 2, 345, DateTimeKind.Utc);
        string fn = Journal.FileName("12345_678", t);
        Check(fn == "12345_678.20261217T060102345.sstruct", "file name = id.stamp.sstruct");
        Check(Journal.ParseFileName(fn, out var id, out var utc) && id == "12345_678" && utc == t && utc.Kind == DateTimeKind.Utc, "file name round trip");
        Check(!Journal.ParseFileName("other.txt", out _, out _) && !Journal.ParseFileName("x.sstruct", out _, out _) && !Journal.ParseFileName("a.b.notadate.sstruct", out _, out _), "foreign names are never ours");

        // --- Journal: encode/decode ---
        var rec = new BackupRecord { Prefab = "sstruct_shed", ZdoUser = 12345, ZdoId = 678, X = 1.5f, Y = 30f, Z = -2.25f, Tier = 1, Rows = 24, DataVersion = 1, ModVersion = "0.6.1", ItemFormat = 110, Utc = t, Stacks = 3, Items = bytes };
        var file = Journal.Encode(rec);
        var back = Journal.Decode(file);
        Check(back.Prefab == "sstruct_shed" && back.Id == "12345_678" && back.X == 1.5f && back.Z == -2.25f && back.Tier == 1 && back.Rows == 24 && back.DataVersion == 1 && back.ModVersion == "0.6.1"
            && back.ItemFormat == 110 && back.Utc == t && back.Stacks == 3 && Journal.Same(back.Items, bytes) && back.ShaHex == Journal.Hex(Journal.Sha256(bytes)), "RULE every header field and the raw item bytes round-trip; SHA verified");
        Check(ItemBytes.Parse(back.Items).Items[1].Custom[0].Value == "3:ruby,emerald", "items with custom data read back from the journal copy");
        threw = false; try { Journal.Decode(file.Take(file.Length - 10).ToArray()); } catch (InvalidDataException) { threw = true; }
        Check(threw, "RULE truncated backup file refused");
        var bad = (byte[])file.Clone(); bad[file.Length - 40] ^= 0xFF;   // flip a byte inside the items
        threw = false; try { Journal.Decode(bad); } catch (InvalidDataException ex) { threw = ex.Message.Contains("SHA"); }
        Check(threw, "RULE a damaged copy fails the SHA check with a message");
        var bad2 = (byte[])file.Clone(); bad2[0] = (byte)'X';
        threw = false; try { Journal.Decode(bad2); } catch (InvalidDataException) { threw = true; }
        Check(threw, "bad magic refused");
        var bad3 = (byte[])file.Clone(); bad3[4] = 9;
        threw = false; try { Journal.Decode(bad3); } catch (InvalidDataException ex) { threw = ex.Message.Contains("format 9"); }
        Check(threw, "RULE a newer backup format is refused by name, never guessed");
        threw = false; try { Journal.Decode(new byte[3]); } catch (InvalidDataException) { threw = true; }
        Check(threw, "tiny file refused");
        Check(file.Length > bytes.Length + 60 && file.Length < bytes.Length + 128, "header is small (items + under 128 bytes)");

        // --- Journal: retention ---
        var files = new List<string>();
        for (int i = 0; i < 7; i++) files.Add("/b/" + Journal.FileName("1_1", t.AddMinutes(i)));
        files.Add("/b/" + Journal.FileName("2_2", t)); files.Add("/b/notes.txt");
        var prune = Journal.ToPrune(files, "1_1", 5);
        Check(prune.Count == 2 && prune[0].EndsWith(Journal.FileName("1_1", t)) && prune[1].EndsWith(Journal.FileName("1_1", t.AddMinutes(1))), "RULE keep the newest 5: the two oldest of 7 go, others untouched");
        Check(Journal.ToPrune(files, "2_2", 5).Count == 0 && Journal.ToPrune(files, "1_1", 0).Count == 6, "a single copy is never pruned; keep=0 still keeps one");
        Check(Journal.ToPrune(files, "3_3", 1).Count == 0, "unknown id: nothing");

        // --- Journal: debounce ---
        byte[] s1 = Journal.Sha256(bytes), s2 = Journal.Sha256(SampleItems(2));
        var iv = TimeSpan.FromSeconds(60);
        Check(!Journal.Due(s1, s1, t, t.AddHours(1), iv, force: true), "RULE unchanged content: no copy, even forced (world save)");
        Check(Journal.Due(null, s1, null, t, iv, false), "first copy: due at once");
        Check(!Journal.Due(s1, s2, t, t.AddSeconds(30), iv, false) && Journal.Due(s1, s2, t, t.AddSeconds(60), iv, false), "changed: not before the interval, due at the interval");
        Check(Journal.Due(s1, s2, t, t.AddSeconds(1), iv, force: true), "changed + forced (save/shutdown): due at once");
        Check(Journal.WorstCaseBytes(5, 86_400) == 5L * (86_400 + 128), "worst case per building = copies x (items + header)");
    }
}

// End to end on disk: encode a copy to a temp folder, prune through the same rule the server uses, run the standalone reader if built.
static class JournalDiskTests
{
    public static void Run(Action<bool, string> Check)
    {
        string dir = Path.Combine(Path.GetTempPath(), "h495-journal-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var t0 = new DateTime(2026, 12, 17, 7, 0, 0, DateTimeKind.Utc);
        var items = JournalTests.SampleItems(5);
        for (int i = 0; i < 7; i++)
        {
            var rec = new BackupRecord { Prefab = "sstruct_storehouse", ZdoUser = 42, ZdoId = 7, Tier = 2, Rows = 60, DataVersion = 1, ModVersion = "0.6.0", ItemFormat = 110, Utc = t0.AddMinutes(i), Stacks = 5, Items = items };
            string final = Path.Combine(dir, Journal.FileName(rec.Id, rec.Utc));
            string tmp = final + ".tmp";
            File.WriteAllBytes(tmp, Journal.Encode(rec));
            File.Move(tmp, final);
            foreach (var old in Journal.ToPrune(Directory.GetFiles(dir, "*" + Journal.Extension), rec.Id, 5)) File.Delete(old);
        }
        var left = Directory.GetFiles(dir, "*" + Journal.Extension);
        Check(left.Length == 5 && !File.Exists(Path.Combine(dir, Journal.FileName("42_7", t0))) && File.Exists(Path.Combine(dir, Journal.FileName("42_7", t0.AddMinutes(6)))), "on disk: 7 writes with keep=5 leave the newest 5; no .tmp left");
        Check(Directory.GetFiles(dir, "*.tmp").Length == 0, "no temp file remains after the move");
        var back = Journal.Decode(File.ReadAllBytes(Path.Combine(dir, Journal.FileName("42_7", t0.AddMinutes(6)))));
        Check(back.Prefab == "sstruct_storehouse" && ItemBytes.Parse(back.Items).Stacks == 5, "a copy read back from disk parses");
        // The reader tool, when built (tools/sstruct-backup-read/bin/Release/net10.0/sstruct-backup-read.dll).
        string tool = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../tools/sstruct-backup-read/bin/Release/net10.0/sstruct-backup-read.dll"));
        if (File.Exists(tool))
        {
            var psi = new System.Diagnostics.ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet", $"\"{tool}\" \"{dir}\"") { RedirectStandardOutput = true, UseShellExecute = false };
            using (var p = System.Diagnostics.Process.Start(psi))
            {
                string outp = p.StandardOutput.ReadToEnd(); p.WaitForExit(60000);
                Check(p.ExitCode == 0 && outp.Contains("building sstruct_storehouse zdo 42_7") && outp.Contains("items: 5 stacks") && outp.Contains("Tester7") && outp.Contains("pov.sockets=3:ruby,emerald"),
                    "standalone reader prints the header, stacks and items with custom data (no game assembly)");
                File.WriteAllBytes(Path.Combine(dir, "42_7.20261217T080000000.sstruct"), new byte[] { 1, 2, 3 });
                using (var p2 = System.Diagnostics.Process.Start(psi)) { string o2 = p2.StandardOutput.ReadToEnd(); p2.WaitForExit(60000); Check(p2.ExitCode == 1 && o2.Contains("CANNOT READ"), "reader: a damaged file is reported and the exit code says so"); }
            }
        }
        else System.Console.WriteLine("  (reader tool not built; skipped: " + tool + ")");
        Directory.Delete(dir, true);
    }
}

// Repack (spill/evacuate): byte-exact item records moved into crate-sized arrays.
static class RepackTests
{
    public static void Run(Action<bool, string> Check)
    {
        var src = JournalTests.SampleItems(45);          // 45 stacks, incl. the custom-data sword at (3,239)
        var parts = ItemBytes.Repack(src, 20, 5);        // crates of 20 slots, 5 wide
        Check(parts.Count == 3, "45 stacks into 20-slot crates = 3 crates");
        var p0 = ItemBytes.Parse(parts[0]); var p2 = ItemBytes.Parse(parts[2]);
        Check(p0.Stacks == 20 && p2.Stacks == 5 && p0.Version == 110, "20 + 20 + 5; version kept");
        Check(p0.Items[1].X == 1 && p0.Items[1].Y == 0 && p0.Items[19].X == 4 && p0.Items[19].Y == 3, "positions rewritten row-major in the crate grid");
        var sword = p0.Items[1];
        Check(sword.PrefabHash == ItemBytes.StableHash("SwordIron") && sword.Quality == 4 && sword.CrafterName == "Tester7" && sword.Custom.Count == 2 && sword.Custom[0].Value == "3:ruby,emerald" && sword.Cheated && sword.DurabilityHundredths == 9876,
            "RULE every field of a moved item is byte-identical except its grid cell (custom data, crafter, cheat, durability)");
        long units = 0; foreach (var p in parts) units += ItemBytes.Parse(p).Units;
        Check(units == ItemBytes.Parse(src).Units, "no unit lost or duplicated across the crates");
        Check(ItemBytes.Repack(BitConverter.GetBytes(110).Concat(new byte[] { 0, 0 }).ToArray(), 20, 5).Count == 0, "empty source -> no crates");
        bool threw = false; try { ItemBytes.Repack(src.Take(30).ToArray(), 20, 5); } catch (InvalidDataException) { threw = true; }
        Check(threw, "RULE a damaged source is refused, never partly repacked");
        Check(ItemBytes.RowsUsed(ItemBytes.Parse(src)) == 240 && ItemBytes.RowsUsed(p0) == 4, "rows used");
    }
}

// 0.6.1 : the restart case. 0.6.0 remembered the last copy in memory only, so every process start wrote one identical copy
// per building. Journal.Seed now fills the memory from the newest file on disk on the first look. These drive Seed + Due exactly as
// Backups.TryCopy does after a start (fresh CopyState -> Seed -> Due), with the files given as names + a read function (logic tests)
// and once against a real temp folder with Directory.GetFiles/File.ReadAllBytes (the game's own calls).
static class SeedTests
{
    static BackupRecord Rec(byte[] items, DateTime utc) => new BackupRecord { Prefab = "sstruct_shed", ZdoUser = 1, ZdoId = 12846, Tier = 1, Rows = 24, DataVersion = 1, ModVersion = "0.6.1", ItemFormat = 110, Utc = utc, Stacks = 3, Items = items };

    // One restart: what 0.6.1 remembers after the first look, and whether a copy is due for `nowItems` at `now` (forced = the start sweep is not forced; plain tick).
    static bool DueAfterRestart(Dictionary<string, byte[]> disk, string id, byte[] nowItems, DateTime now, out CopyState st, out string why)
    {
        st = new CopyState();
        why = Journal.Seed(st, disk.Keys, id, f => disk[f]);
        return Journal.Due(st, Journal.Sha256(nowItems), now, TimeSpan.FromSeconds(60), force: false);
    }

    public static void Run(Action<bool, string> Check)
    {
        var t0 = new DateTime(2026, 12, 17, 6, 51, 23, 390, DateTimeKind.Utc);
        var a = JournalTests.SampleItems(3); var b = JournalTests.SampleItems(4);
        const string id = "1_12846";
        var disk = new Dictionary<string, byte[]>();
        string f0 = "/b/" + Journal.FileName(id, t0);
        disk[f0] = Journal.Encode(Rec(a, t0));

        // (1) unchanged contents after a restart = no new copy
        bool due = DueAfterRestart(disk, id, a, t0.AddMinutes(6), out var st, out var why);
        Check(!due && why == null && Journal.Same(st.Sha, Journal.Sha256(a)) && st.Utc == t0, "RULE 0.6.1 restart, contents unchanged: the newest copy on disk seeds the memory (sha + time) and NO new copy is due");
        Check(!Journal.Due(st, Journal.Sha256(a), t0.AddHours(2), TimeSpan.FromSeconds(60), force: true), "restart, unchanged: not even a forced sweep (world save / shutdown) writes a copy");

        // (2) changed contents after a restart = new copy
        due = DueAfterRestart(disk, id, b, t0.AddMinutes(6), out st, out why);
        Check(due && why == null, "RULE 0.6.1 restart, contents changed since the newest copy: a copy IS due");
        Check(!DueAfterRestart(disk, id, b, t0.AddSeconds(30), out _, out _) && DueAfterRestart(disk, id, b, t0.AddSeconds(60), out _, out _), "restart, changed: the seeded time drives the debounce (not due 30 s after the copy on disk, due at 60 s)");

        // (3) newest file corrupt = new copy written, corrupt file left alone (Seed deletes nothing; it only reads)
        var disk3 = new Dictionary<string, byte[]>(disk);
        string f1 = "/b/" + Journal.FileName(id, t0.AddMinutes(1));
        var good1 = Journal.Encode(Rec(a, t0.AddMinutes(1)));
        disk3[f1] = good1.Take(good1.Length - 10).ToArray();   // truncated newest
        int before = disk3.Count;
        due = DueAfterRestart(disk3, id, a, t0.AddMinutes(6), out st, out why);
        Check(due && st.Sha == null && st.Seeded && why != null && why.Contains(Path.GetFileName(f1)), "RULE 0.6.1 newest copy damaged (truncated): nothing seeded, a new copy is due, the reason names the file");
        Check(disk3.Count == before && disk3.ContainsKey(f1) && disk3.ContainsKey(f0), "the damaged file (and the older good one) are left in place by the seeding");
        var disk3b = new Dictionary<string, byte[]>(disk);
        var bad = (byte[])good1.Clone(); bad[bad.Length - 40] ^= 0xFF;   // SHA mismatch inside the items
        disk3b[f1] = bad;
        due = DueAfterRestart(disk3b, id, a, t0.AddMinutes(6), out st, out why);
        Check(due && st.Sha == null && why != null && why.Contains("SHA"), "RULE 0.6.1 newest copy fails its SHA-256: not used for seeding (the older good copy is NOT consulted); a new copy is due");

        // (4) several copies on disk = the newest one seeds, not the oldest
        var disk4 = new Dictionary<string, byte[]>();
        disk4["/b/" + Journal.FileName(id, t0)] = Journal.Encode(Rec(a, t0));
        disk4["/b/" + Journal.FileName(id, t0.AddMinutes(1))] = Journal.Encode(Rec(b, t0.AddMinutes(1)));
        disk4["/b/" + Journal.FileName(id, t0.AddMinutes(2))] = Journal.Encode(Rec(a, t0.AddMinutes(2)));
        disk4["/b/" + Journal.FileName(id, t0.AddMinutes(3))] = Journal.Encode(Rec(b, t0.AddMinutes(3)));   // newest holds b
        disk4["/b/" + Journal.FileName("2_2", t0.AddMinutes(9))] = Journal.Encode(new BackupRecord { Prefab = "sstruct_shed", ZdoUser = 2, ZdoId = 2, ModVersion = "0.6.1", Utc = t0.AddMinutes(9), Items = a });
        disk4["/b/notes.txt"] = new byte[] { 1 };
        due = DueAfterRestart(disk4, id, b, t0.AddMinutes(9), out st, out why);
        Check(!due && Journal.Same(st.Sha, Journal.Sha256(b)) && st.Utc == t0.AddMinutes(3), "RULE 0.6.1 four copies on disk: the NEWEST (by the stamp in the name) seeds; contents equal to it = no copy");
        Check(DueAfterRestart(disk4, id, a, t0.AddMinutes(9), out _, out _), "four copies: contents equal to an OLDER copy but not the newest = a copy is due");
        Check(Journal.NewestFile(disk4.Keys, id) == "/b/" + Journal.FileName(id, t0.AddMinutes(3)) && Journal.NewestFile(disk4.Keys, "3_3") == null, "NewestFile picks by stamp, per building, ignoring foreign names");
        var unordered = new List<string>(disk4.Keys); unordered.Reverse();
        Check(Journal.NewestFile(unordered, id) == "/b/" + Journal.FileName(id, t0.AddMinutes(3)), "NewestFile does not depend on the listing order");

        // (5) no file = copy written
        due = DueAfterRestart(new Dictionary<string, byte[]>(), id, a, t0, out st, out why);
        Check(due && st.Seeded && st.Sha == null && why == null, "RULE 0.6.1 no copy on disk: nothing seeded, the first copy is due at once (0.6.0 behaviour)");
        Check(DueAfterRestart(disk, "9_9", a, t0, out _, out _), "copies of OTHER buildings only: nothing seeded for this one, copy due");

        // a read that throws (permissions, I/O) is "not usable", never an exception into the caller
        var st6 = new CopyState();
        string why6 = null; bool threw = false;
        try { why6 = Journal.Seed(st6, disk.Keys, id, f => throw new IOException("boom")); } catch { threw = true; }
        Check(!threw && why6 != null && why6.Contains("boom") && st6.Sha == null && st6.Seeded, "RULE Seed never throws: a read error is returned as the reason and nothing is seeded");

        // after a seeded start, the normal cycle continues: a change writes, then the memory is the written copy
        due = DueAfterRestart(disk, id, b, t0.AddMinutes(6), out st, out _);
        st.Sha = Journal.Sha256(b); st.Utc = t0.AddMinutes(6);
        Check(due && !Journal.Due(st, Journal.Sha256(b), t0.AddMinutes(7), TimeSpan.FromSeconds(60), true), "after the post-restart copy is written the memory moves on as in 0.6.0");

        // On disk, the game's own calls (Directory.GetFiles + File.ReadAllBytes), six restarts with nothing changed, keep 5.
        string dir = Path.Combine(Path.GetTempPath(), "h495-seed-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string oldest = Path.Combine(dir, Journal.FileName(id, t0));
            File.WriteAllBytes(oldest, Journal.Encode(Rec(a, t0)));
            int writes = 0;
            for (int restart = 1; restart <= 6; restart++)
            {
                var s = new CopyState();
                string w = Journal.Seed(s, Directory.GetFiles(dir, "*" + Journal.Extension), id, File.ReadAllBytes);
                var now = t0.AddMinutes(10 * restart);
                if (Journal.Due(s, Journal.Sha256(a), now, TimeSpan.FromSeconds(60), force: false))
                {
                    writes++;
                    File.WriteAllBytes(Path.Combine(dir, Journal.FileName(id, now)), Journal.Encode(Rec(a, now)));
                    foreach (var old in Journal.ToPrune(Directory.GetFiles(dir, "*" + Journal.Extension), id, 5)) File.Delete(old);
                }
            }
            Check(writes == 0 && Directory.GetFiles(dir, "*" + Journal.Extension).Length == 1 && File.Exists(oldest), "RULE 0.6.1 on disk: six restarts, nothing changed = 0 copies written, the one copy still there");
            // then the newest is truncated by hand: exactly one new copy, the damaged file still present
            File.WriteAllBytes(oldest, File.ReadAllBytes(oldest).Take(40).ToArray());
            var s2 = new CopyState();
            string w2 = Journal.Seed(s2, Directory.GetFiles(dir, "*" + Journal.Extension), id, File.ReadAllBytes);
            bool d2 = Journal.Due(s2, Journal.Sha256(a), t0.AddHours(2), TimeSpan.FromSeconds(60), force: false);
            Check(d2 && w2 != null && File.Exists(oldest), "on disk: newest truncated -> a copy is due; the truncated file is not removed by the seeding");
        }
        finally { Directory.Delete(dir, true); }
    }
}
