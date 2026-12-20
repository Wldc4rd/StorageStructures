// 0.8.0. The decision "may sstruct_evacuate go ahead on this building" as plain C# (tests/EvacuateTests.cs). The game side
// (src/Rescue.cs RPC_Evacuate) gathers the facts, takes the backup copy (Backups.CopyNow, a three-way outcome) and acts only on Ok.
// the author's game of 12/17 (reported 19:21Z): a shed holding wood answered "backup copy FAILED, not evacuated (see log)" although
// the log had no write error and a copy of the same contents, 40 s old, was on disk. 0.6.0-0.7.0 took Backups.TryCopy's false
// for a failure, but TryCopy also returns false when Journal.Due finds the contents equal to the last copy (even when forced).
// Now the copy step has three outcomes and only a real failure refuses:
//  Written        a new copy was written now
//  IdenticalHeld  a copy with the same SHA-256 is on disk (read and verified now; a remembered hash alone is not enough: if the
//                 file is gone, a new copy is written instead)
//  Failed         no copy could be written (write error, or no item bytes to copy)
// Backups disabled keeps the old behaviour: the copy is still attempted, and the building is evacuated whatever the outcome.
namespace StorageStructures.Logic
{
    public enum CopyOutcome { Written, IdenticalHeld, Failed }

    public enum EvacuateVerdict { Ok, NotAdmin, NotOurs, Empty, InUse, CopyFailed }

    public sealed class EvacuateFacts
    {
        public bool Admin = true;
        public bool Ours = true;          // the ZDO's prefab is one of our three sizes
        public int Stacks;                // stacks in the building's items bytes now
        public bool InUse;                // ZDOVars.s_inUse == 1 (someone has it open)
        public CopyOutcome Copy;          // what Backups.CopyNow did
        public bool BackupsOn = true;     // [Backups] Enabled
    }

    public static class EvacuateRules
    {
        // Ok on Written and IdenticalHeld; CopyFailed only on Failed, and only while backups are on.
        public static EvacuateVerdict Decide(EvacuateFacts f)
        {
            if (!f.Admin) return EvacuateVerdict.NotAdmin;
            if (!f.Ours) return EvacuateVerdict.NotOurs;
            if (f.Stacks == 0) return EvacuateVerdict.Empty;
            if (f.InUse) return EvacuateVerdict.InUse;
            if (f.BackupsOn && f.Copy == CopyOutcome.Failed) return EvacuateVerdict.CopyFailed;
            return EvacuateVerdict.Ok;
        }

        // The per-building line of a refusal (the caller prefixes the building id).
        public static string Message(EvacuateVerdict v, EvacuateFacts f)
        {
            switch (v)
            {
                case EvacuateVerdict.Ok: return "evacuated";
                case EvacuateVerdict.NotAdmin: return RestoreRules.Message(RestoreVerdict.NotAdmin, null, "");
                case EvacuateVerdict.NotOurs: return "not one of our buildings.";
                case EvacuateVerdict.Empty: return "already empty.";
                case EvacuateVerdict.InUse: return "in use, skipped; close it first.";
                case EvacuateVerdict.CopyFailed: return "no backup copy could be written (the server log names the error), not evacuated.";
                default: return v.ToString();
            }
        }

        // What the copy step did, in words that are true of that case (the per-building success line and the closing line).
        public static string CopyNote(CopyOutcome o, bool backupsOn)
        {
            if (!backupsOn) return o == CopyOutcome.Written ? "backup copy written (backups are off)" : o == CopyOutcome.IdenticalHeld ? "an identical backup copy already existed (backups are off)" : "no backup copy (backups are off)";
            switch (o)
            {
                case CopyOutcome.Written: return "backup copy written";
                case CopyOutcome.IdenticalHeld: return "an identical backup copy already existed";
                default: return "no backup copy";
            }
        }

        // Closing line of the command: counts what was written and what was already held, never "written first" when none was.
        public static string Closing(int buildings, int crates, long sender, int written, int held, int none)
        {
            string copies = written + held + none == 0 ? "no backup copies needed"
                : $"backup copies: {written} written, {held} already held" + (none > 0 ? $", {none} without a copy (backups off)" : "");
            return $"sstruct_evacuate: {buildings} building(s) emptied into {crates} crate(s) by {sender}; {copies}.";
        }
    }
}
