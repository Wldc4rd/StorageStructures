// The server's drop guard and the held copies, as plain C# (tests/DropGuardTests.cs). The game side (src/Backups.cs) looks at every
// building's `items` bytes once a second; when a new array arrives whose stack count fell from many to none, or lost most of its
// stacks, in ONE step that the server did not make itself (restore, evacuate), it logs a Warning and writes the bytes from just
// before the drop as a HELD copy (folder `held` beside the copies), which the normal rotation never deletes. At most N held copies
// per building are kept, oldest first out. Nothing in the world is changed by the guard.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace StorageStructures.Logic
{
    public static class DropGuard
    {
        public const string HeldFolder = "held";
        public const int MinStacks = 10;       // a drop is noticed only from at least this many stacks
        public const int DefaultHeld = 3;

        // Many -> none, or more than half of the stacks gone at once.
        public static bool IsDrop(int before, int after) => before >= MinStacks && (after == 0 || after * 2 < before);

        // The writer's session id, masked to its last 4 digits.
        public static string Mask(long session)
        {
            string s = Math.Abs(session).ToString(CultureInfo.InvariantCulture);
            return "…" + (s.Length <= 4 ? s : s.Substring(s.Length - 4));
        }

        public static string WarningLine(string id, string prefab, int before, int after, long owner)
            => $"Storage Structures: {prefab} {id} went from {before} to {after} stacks in one change (owner session {Mask(owner)}). "
             + "The contents from just before are kept as a HELD copy (sstruct_backups lists it, sstruct_restore can put it back).";

        // Held copies of `id` to delete so that at most `max` remain (oldest first).
        public static List<string> HeldToPrune(IEnumerable<string> heldFiles, string id, int max) => Journal.ToPrune(heldFiles, id, Math.Max(1, max));

        // A building's id is NOT stable across a server restart on this world format: ZDO.Load gives every object a new id at each
        // load (game code decomp/ZDO.cs 1321, m_uid.SetID(++ZDOID.m_loadID)). Its prefab and position are stable. So a building seen
        // for the first time since the process started is matched to its copies under an older id by prefab and position: the
        // newest copy at the same place (within PlaceTolerance metres) whose id is no longer in the world.
        public const float PlaceTolerance = 0.05f;

        public static bool SamePlace(BackupRecord r, string prefab, float x, float y, float z)
            => r != null && r.Prefab == prefab && Math.Abs(r.X - x) <= PlaceTolerance && Math.Abs(r.Y - y) <= PlaceTolerance && Math.Abs(r.Z - z) <= PlaceTolerance;

        public static BackupRecord Predecessor(IEnumerable<BackupRecord> copies, string prefab, float x, float y, float z, string currentId, Func<string, bool> idAlive)
        {
            BackupRecord best = null;
            foreach (var r in copies)
            {
                if (r == null || r.Id == currentId || !SamePlace(r, prefab, x, y, z)) continue;
                if (idAlive != null && idAlive(r.Id)) continue;
                if (best == null || r.Utc > best.Utc) best = r;
            }
            return best;
        }

        public static string RestartLine(string id, string oldId, string prefab, int before, int after)
            => $"Storage Structures: {prefab} {id} holds {after} stacks at its first look since the server started; its last copy before (as {oldId}) held {before}. "
             + "That copy is kept as a HELD copy under the new id (sstruct_backups lists it, sstruct_restore can put it back).";

        public static bool IsHeldPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string dir = Path.GetFileName(Path.GetDirectoryName(path) ?? "");
            return string.Equals(dir, HeldFolder, StringComparison.Ordinal);
        }
    }

    // Writes the server made itself (restore, evacuate): a drop right after one of them is expected. Remembered for a few seconds.
    public sealed class ExpectedWrites
    {
        readonly Dictionary<string, DateTime> until = new Dictionary<string, DateTime>();
        public static readonly TimeSpan Window = TimeSpan.FromSeconds(10);
        public void Mark(string id, DateTime nowUtc) => until[id] = nowUtc + Window;
        public bool IsExpected(string id, DateTime nowUtc) => until.TryGetValue(id, out var u) && nowUtc <= u;
    }
}
