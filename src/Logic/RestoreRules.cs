// 0.6.0 task E. The refusal rules of sstruct_restore and sstruct_spill as plain C# (tests/ResilienceTests.cs). The game
// side (src/Rescue.cs) gathers the facts and acts only on Verdict.Ok. A restore writes a backup's raw `items` bytes into the ZDO
// of an EMPTY building of ours; it never duplicates: if the building the copy came from still exists in the world and still holds
// items, the restore is refused unless `force` was given (and then logged).
namespace StorageStructures.Logic
{
    public enum RestoreVerdict { Ok, NoSuchBackup, BadCopy, ShaMismatch, TargetMissing, TargetNotOurs, TargetNotEmpty, TargetInUse, TargetNewerData, SourceStillHolds, NotAdmin, WrongSize }

    public sealed class RestoreFacts
    {
        public bool Admin = true;
        public bool BackupFound = true;
        public string CopyError;            // Journal.Decode / ItemBytes.Parse error, null when the copy read fine
        public bool ShaOk = true;
        public bool TargetExists = true;
        public bool TargetIsOurs = true;
        public int TargetStacks;            // stacks in the target's current items bytes (0 = empty or no items key)
        public bool TargetInUse;
        public int TargetDataVersion;       // sstruct_data of the target (0 = absent)
        public bool SourceExists;           // the ZDO the copy was taken from is still in the world
        public int SourceStacks;            // and holds this many stacks
        public bool SameBuilding;           // target IS the source (restoring a building's own copy): never a duplicate
        public int CopyRows, TargetMaxRows; // rows the copy needs vs the most the target's size can show (Plugin.Rows(Tiers.Max(size)))
        public bool Force;
    }

    public static class RestoreRules
    {
        public static RestoreVerdict Decide(RestoreFacts f, int runningDataVersion)
        {
            if (!f.Admin) return RestoreVerdict.NotAdmin;
            if (!f.BackupFound) return RestoreVerdict.NoSuchBackup;
            if (f.CopyError != null) return RestoreVerdict.BadCopy;
            if (!f.ShaOk) return RestoreVerdict.ShaMismatch;
            if (!f.TargetExists) return RestoreVerdict.TargetMissing;
            if (!f.TargetIsOurs) return RestoreVerdict.TargetNotOurs;
            if (f.TargetDataVersion > runningDataVersion) return RestoreVerdict.TargetNewerData;
            if (f.TargetInUse) return RestoreVerdict.TargetInUse;
            if (f.TargetStacks > 0 && !f.Force) return RestoreVerdict.TargetNotEmpty;
            if (!f.SameBuilding && f.SourceExists && f.SourceStacks > 0 && !f.Force) return RestoreVerdict.SourceStillHolds;
            if (f.CopyRows > f.TargetMaxRows) return RestoreVerdict.WrongSize;
            return RestoreVerdict.Ok;
        }

        // 0.8.2: a restore over a building that HOLDS items (force) first saves what is there (Backups.CopyNow in Rescue.RPC_Restore).
        // It proceeds only when that copy is on disk: just written, or an identical verified copy already held. A failed copy
        // refuses the restore and nothing is written. A restore into an empty building needs no copy first.
        public static bool NeedsCopyFirst(RestoreFacts f) => f.TargetStacks > 0;
        public static bool OverwriteMayProceed(CopyOutcome o) => o == CopyOutcome.Written || o == CopyOutcome.IdenticalHeld;
        public const string SavedFirstMark = "it held were saved first";
        public const string PreCopyFailedMark = "could not be saved first";
        public static string SavedFirst(int stacks, string file) => $" The {stacks} stack(s) {SavedFirstMark} ({file}).";
        public static string PreCopyFailed(int stacks, string detail) => $"The {stacks} stack(s) that building holds {PreCopyFailedMark} ({detail ?? "see the server log"}); nothing was changed.";

        // Spill (drop the copy's items at the admin's feet) has no target; it needs only a readable copy and an admin.
        public static RestoreVerdict DecideSpill(RestoreFacts f)
        {
            if (!f.Admin) return RestoreVerdict.NotAdmin;
            if (!f.BackupFound) return RestoreVerdict.NoSuchBackup;
            if (f.CopyError != null) return RestoreVerdict.BadCopy;
            if (!f.ShaOk) return RestoreVerdict.ShaMismatch;
            return RestoreVerdict.Ok;
        }

        public static string Message(RestoreVerdict v, RestoreFacts f, string id)
        {
            switch (v)
            {
                case RestoreVerdict.Ok: return f.Force && (f.TargetStacks > 0 || (f.SourceExists && f.SourceStacks > 0 && !f.SameBuilding)) ? "restored with force (logged)" : "restored";
                case RestoreVerdict.NotAdmin: return "Only a server admin (adminlist.txt) may do this.";
                case RestoreVerdict.NoSuchBackup: return $"No backup copy '{id}' in the server's backup folder (sstruct_backups lists them).";
                case RestoreVerdict.BadCopy: return $"Backup '{id}' cannot be read: {f.CopyError}";
                case RestoreVerdict.ShaMismatch: return $"Backup '{id}' failed its SHA-256 check; the copy is damaged and was not used.";
                case RestoreVerdict.TargetMissing: return "Look at one of our buildings (shed, storehouse, warehouse) to restore into.";
                case RestoreVerdict.TargetNotOurs: return "That is not a Storage Structures building.";
                case RestoreVerdict.TargetNewerData: return "That building was saved by a newer mod version; it is not touched.";
                case RestoreVerdict.TargetInUse: return "Close the building first (someone has it open).";
                case RestoreVerdict.TargetNotEmpty: return $"That building still holds {f.TargetStacks} stack(s). Restore only into an EMPTY building (add `force` to overwrite; what it holds is saved as a backup copy first).";
                case RestoreVerdict.SourceStillHolds: return $"The building this copy came from still exists and holds {f.SourceStacks} stack(s); restoring it elsewhere would duplicate items. Add `force` only if you are sure (logged).";
                case RestoreVerdict.WrongSize: return $"The copy needs {f.CopyRows} rows; this building's size shows at most {f.TargetMaxRows}. Restore into a bigger size.";
                default: return v.ToString();
            }
        }
    }
}
