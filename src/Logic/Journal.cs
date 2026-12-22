// 0.6.0 task D. The backup journal's file format, retention and debounce, as plain C# (tests/JournalTests.cs). The game
// side (src/Backups.cs) only supplies the bytes and the clock and does the atomic write (temp file + rename).
// One FILE per copy, named `<zdoUser>_<zdoId>.<utc yyyyMMddTHHmmssfff>.sstruct`; the last N copies per building are kept. A building
// that vanished from the world is never written again, so its last copies are never pruned (pruning happens only after a write).
// Layout (little-endian BinaryWriter): magic "SSTB", int32 format (1), string prefab, int64 zdoUser, uint32 zdoId, float x y z,
// int32 tier, int32 rows, int32 dataVersion, string modVersion, int32 itemFormat (the version int inside the items), int64 utcTicks,
// int32 stacks, int32 itemBytes length, the raw `items` bytes, 32 bytes SHA-256 of those bytes.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace StorageStructures.Logic
{
    public sealed class BackupRecord
    {
        public string Prefab;
        public long ZdoUser;
        public uint ZdoId;
        public float X, Y, Z;
        public int Tier, Rows, DataVersion, ItemFormat, Stacks;
        public string ModVersion;
        public DateTime Utc;
        public byte[] Items;
        public byte[] Sha;
        public string Id => Journal.IdOf(ZdoUser, ZdoId);
        public string ShaHex => Journal.Hex(Sha);
    }

    // 0.6.1: what the server remembers about a building's last copy (Backups.last). Lives in memory; Journal.Seed fills it from disk
    // on the first look after a process start.
    public sealed class CopyState
    {
        public byte[] Sha;       // SHA-256 of the items of the last copy (null = none known)
        public DateTime? Utc;    // when that copy was written
        public bool Warned;      // a write failure was logged for this building
        public bool Seeded;      // Seed ran (whether or not it found a usable file)
        // perf-r1: the very items array object whose content was known to equal the last copy (a copy was written, or the bytes
        // hashed equal to it). The game never edits that array in place: every write to the key (ZDO.Set) and every received
        // revision (ZDO.Deserialize) puts a NEW array there. So while the same object is there, the items cannot have changed.
        public object SettledBytes;
    }

    public static class Journal
    {
        public const int Format = 1;
        public const string Extension = ".sstruct";
        static readonly byte[] Magic = { (byte)'S', (byte)'S', (byte)'T', (byte)'B' };
        const string Stamp = "yyyyMMddTHHmmssfff";

        public static byte[] Sha256(byte[] bytes) { using (var sha = SHA256.Create()) return sha.ComputeHash(bytes ?? Array.Empty<byte>()); }
        public static string Hex(byte[] b) => b == null ? "" : BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();

        public static string IdOf(long zdoUser, uint zdoId) => zdoUser.ToString(CultureInfo.InvariantCulture) + "_" + zdoId.ToString(CultureInfo.InvariantCulture);
        public static string FileName(string id, DateTime utc) => id + "." + utc.ToString(Stamp, CultureInfo.InvariantCulture) + Extension;

        // Parses `<id>.<stamp>.sstruct`; false for anything else (never touches a foreign file).
        public static bool ParseFileName(string name, out string id, out DateTime utc)
        {
            id = null; utc = default;
            if (name == null || !name.EndsWith(Extension, StringComparison.Ordinal)) return false;
            string core = name.Substring(0, name.Length - Extension.Length);
            int dot = core.LastIndexOf('.');
            if (dot <= 0 || dot == core.Length - 1) return false;
            id = core.Substring(0, dot);
            return DateTime.TryParseExact(core.Substring(dot + 1), Stamp, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out utc);
        }

        public static byte[] Encode(BackupRecord r)
        {
            if (r.Items == null) throw new ArgumentException("no item bytes");
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write(Magic); w.Write(Format);
                w.Write(r.Prefab ?? ""); w.Write(r.ZdoUser); w.Write(r.ZdoId);
                w.Write(r.X); w.Write(r.Y); w.Write(r.Z);
                w.Write(r.Tier); w.Write(r.Rows); w.Write(r.DataVersion); w.Write(r.ModVersion ?? ""); w.Write(r.ItemFormat);
                w.Write(r.Utc.ToUniversalTime().Ticks); w.Write(r.Stacks);
                w.Write(r.Items.Length); w.Write(r.Items);
                w.Write(Sha256(r.Items));
                return ms.ToArray();
            }
        }

        // Decodes and verifies; throws InvalidDataException (magic, format, truncation, SHA mismatch) — a bad copy is never "mostly read".
        public static BackupRecord Decode(byte[] file)
        {
            if (file == null || file.Length < 8) throw new InvalidDataException("file too short");
            using (var ms = new MemoryStream(file))
            using (var rd = new BinaryReader(ms, Encoding.UTF8))
            {
                try
                {
                    var m = rd.ReadBytes(4);
                    for (int i = 0; i < 4; i++) if (m[i] != Magic[i]) throw new InvalidDataException("not a Storage Structures backup (bad magic)");
                    int fmt = rd.ReadInt32();
                    if (fmt != Format) throw new InvalidDataException($"backup format {fmt} is not readable by this build (reads {Format})");
                    var r = new BackupRecord { Prefab = rd.ReadString(), ZdoUser = rd.ReadInt64(), ZdoId = rd.ReadUInt32(), X = rd.ReadSingle(), Y = rd.ReadSingle(), Z = rd.ReadSingle() };
                    r.Tier = rd.ReadInt32(); r.Rows = rd.ReadInt32(); r.DataVersion = rd.ReadInt32(); r.ModVersion = rd.ReadString(); r.ItemFormat = rd.ReadInt32();
                    r.Utc = new DateTime(rd.ReadInt64(), DateTimeKind.Utc); r.Stacks = rd.ReadInt32();
                    int len = rd.ReadInt32();
                    if (len < 0 || len > ms.Length - ms.Position) throw new InvalidDataException("item bytes truncated");
                    r.Items = rd.ReadBytes(len);
                    r.Sha = rd.ReadBytes(32);
                    if (r.Sha.Length != 32) throw new InvalidDataException("SHA-256 missing");
                    var actual = Sha256(r.Items);
                    for (int i = 0; i < 32; i++) if (actual[i] != r.Sha[i]) throw new InvalidDataException("SHA-256 mismatch: the copy is damaged");
                    if (ms.Position != ms.Length) throw new InvalidDataException("trailing bytes");
                    return r;
                }
                catch (EndOfStreamException) { throw new InvalidDataException("file truncated"); }
            }
        }

        // Which of a building's existing copies to delete so that at most `keep` remain, oldest first. Called only right after a
        // new copy was written (so a vanished building, which gets no new copy, keeps everything it has).
        public static List<string> ToPrune(IEnumerable<string> fileNames, string id, int keep)
        {
            var mine = new List<KeyValuePair<DateTime, string>>();
            foreach (var f in fileNames)
                if (ParseFileName(Path.GetFileName(f), out var fid, out var utc) && fid == id) mine.Add(new KeyValuePair<DateTime, string>(utc, f));
            mine.Sort((a, b) => a.Key.CompareTo(b.Key));
            var gone = new List<string>();
            for (int i = 0; i < mine.Count - Math.Max(1, keep); i++) gone.Add(mine[i].Value);
            return gone;
        }

        // safe-r1 C: the same, except that while the building's NEWEST copy holds no stacks, its newest copy that does hold stacks is
        // never pruned (so `keep` empty copies in a row cannot push the last full one out). `stacksOf` reads a copy's stack count
        // (the header; -1 = unreadable, treated as not full); it is asked only when the newest copy is empty, newest first, and stops
        // at the first full one.
        public static List<string> ToPrune(IEnumerable<string> fileNames, string id, int keep, Func<string, int> stacksOf)
        {
            var gone = ToPrune(fileNames, id, keep);
            if (gone.Count == 0 || stacksOf == null) return gone;
            var mine = new List<KeyValuePair<DateTime, string>>();
            foreach (var f in fileNames)
                if (ParseFileName(Path.GetFileName(f), out var fid, out var utc) && fid == id) mine.Add(new KeyValuePair<DateTime, string>(utc, f));
            mine.Sort((a, b) => b.Key.CompareTo(a.Key));
            if (SafeStacks(stacksOf, mine[0].Value) != 0) return gone;
            for (int i = 1; i < mine.Count; i++)
                if (SafeStacks(stacksOf, mine[i].Value) > 0) { gone.Remove(mine[i].Value); break; }
            return gone;
        }

        static int SafeStacks(Func<string, int> stacksOf, string f) { try { return stacksOf(f); } catch (Exception) { return -1; } }

        // Debounce: a copy is due when the content changed since the last copy AND (forced, or no copy yet, or the interval passed).
        public static bool Due(byte[] lastSha, byte[] nowSha, DateTime? lastUtc, DateTime nowUtc, TimeSpan interval, bool force)
        {
            if (Same(lastSha, nowSha)) return false;
            if (force || lastUtc == null) return true;
            return nowUtc - lastUtc.Value >= interval;
        }

        // 0.6.1: the same decision against what the server remembers (seeded from disk on the first look, Seed below).
        public static bool Due(CopyState state, byte[] nowSha, DateTime nowUtc, TimeSpan interval, bool force)
            => Due(state.Sha, nowSha, state.Utc, nowUtc, interval, force);

        // perf-r1: the server's once-a-second look at one building. Skips the SHA-256 of its items while the items array object is
        // the one already settled (CopyState.SettledBytes). Otherwise hashes, and returns the hash when a copy is due (the caller writes it and calls
        // Written), or null. Content equal to the last copy settles it; a change still waiting for the interval does NOT, so it is
        // looked at again every second and copied at the interval or the next world save (the backup guarantee is unchanged).
        public static byte[] Look(CopyState s, byte[] items, DateTime nowUtc, TimeSpan interval, bool force, Func<byte[], byte[]> sha256)
        {
            if (Settled(s, items)) return null;
            var sha = sha256(items);
            if (Due(s, sha, nowUtc, interval, force)) return sha;
            if (Same(s.Sha, sha)) s.SettledBytes = items;
            return null;
        }

        public static bool Settled(CopyState s, byte[] items) => items != null && ReferenceEquals(s.SettledBytes, items);

        // A copy of `items` (hash `sha`) was written.
        public static void Written(CopyState s, byte[] items, byte[] sha, DateTime utc)
        {
            s.Sha = sha; s.Utc = utc; s.Warned = false;
            s.SettledBytes = items;
        }

        // 0.6.1: this building's newest copy on disk by the stamp in its name (null if none). Foreign names are ignored.
        public static string NewestFile(IEnumerable<string> fileNames, string id)
        {
            string best = null; DateTime bestUtc = DateTime.MinValue;
            foreach (var f in fileNames)
                if (ParseFileName(Path.GetFileName(f), out var fid, out var utc) && fid == id && (best == null || utc > bestUtc)) { best = f; bestUtc = utc; }
            return best;
        }

        // 0.6.1: on the first look at a building after a process start, take the NEWEST copy on disk as "the last copy" (its items'
        // SHA-256 and its time), so a restart with nothing changed writes nothing. 0.6.0 remembered the last copy in memory only and
        // wrote one identical copy per building at every start, so `keep` copies were spent by `keep` restarts. Only the newest file
        // is tried: if it does not decode and verify (Decode: magic, format, truncation, SHA-256) nothing is seeded, so a new good
        // copy IS written; the file is not deleted here (pruning after the next write handles it as any other old copy). No file =
        // nothing seeded = the first copy is written as before. Returns null, or a reason for the log when the newest file was unusable.
        // `read` is File.ReadAllBytes in the game; anything it or Decode throws counts as "not usable". Never throws itself.
        public static string Seed(CopyState state, IEnumerable<string> fileNames, string id, Func<string, byte[]> read)
        {
            state.Seeded = true;
            string newest;
            try { newest = NewestFile(fileNames, id); } catch (Exception ex) { return "could not list the copies: " + ex.Message; }
            if (newest == null) return null;
            try
            {
                var r = Decode(read(newest));
                state.Sha = r.Sha; state.Utc = r.Utc;
                return null;
            }
            catch (Exception ex) { return Path.GetFileName(newest) + ": " + ex.Message; }
        }

        // 0.8.0 (sstruct_evacuate): is a copy of building `id` with exactly these item bytes (SHA-256) ON DISK now? Every copy of the
        // building is read and verified (Decode), newest first; the first match is returned with its time. A remembered hash
        // (CopyState.Sha) is deliberately not consulted: if the file is gone, the answer is "no" and the caller writes a new copy.
        // Unreadable files are skipped. `read` is File.ReadAllBytes in the game; a listing failure propagates (the caller decides).
        public static string HeldOnDisk(IEnumerable<string> fileNames, string id, byte[] sha, Func<string, byte[]> read, out DateTime utc)
        {
            utc = default;
            if (sha == null) return null;
            var mine = new List<KeyValuePair<DateTime, string>>();
            foreach (var f in fileNames)
                if (ParseFileName(Path.GetFileName(f), out var fid, out var t) && fid == id) mine.Add(new KeyValuePair<DateTime, string>(t, f));
            mine.Sort((a, b) => b.Key.CompareTo(a.Key));
            foreach (var m in mine)
            {
                BackupRecord r;
                try { r = Decode(read(m.Value)); } catch (Exception) { continue; }
                if (Same(r.Sha, sha)) { utc = r.Utc; return m.Value; }
            }
            return null;
        }

        public static bool Same(byte[] a, byte[] b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        // Worst-case bytes on disk per building: `keep` copies of header (~100 B) + the items (LIMITS.md 6: 2,400 all-crafted ~86 KB).
        public static long WorstCaseBytes(int keep, int itemBytes) => (long)Math.Max(1, keep) * (itemBytes + 128);
    }
}
