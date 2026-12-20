// 0.6.0 task B. The stored-data layout version of a placed building (ZDO int `sstruct_data`, Names.ZdoData) and the
// migration runner, as plain C# (tests/ResilienceTests.cs). Rules:
//  - Version 1 = the 0.2.x..0.5.0 layout: vanilla `items` bytes + sstruct_tier/sstruct_rows/sstruct_maxhp. Nothing stored
//    changed between 0.2.0 and 0.5.0 (0.3.0 renamed prefabs and keys, which is a different world; 0.4.0 added sstruct_maxhp,
//    optional; 0.5.0 stored nothing new), so an absent key means version 1 and is stamped, never migrated.
//  - Steps run only on the ZDO owner, in order N -> N+1, each pure over an IStore; the version is written after each step so a
//    crash mid-way resumes at the right step. Never downgrades.
//  - A building NEWER than the running mod is not modified at all and refuses to open (the caller shows Plan.Message).
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    // The few ZDO operations a step may use. Keys are names; the game side hashes them.
    public interface IStore
    {
        int GetInt(string key, int fallback);
        void SetInt(string key, int value);
        float GetFloat(string key, float fallback);
        void SetFloat(string key, float value);
        string GetString(string key, string fallback);
        void SetString(string key, string value);
        byte[] GetBytes(string key);
        void SetBytes(string key, byte[] value);
    }

    public enum DataVerdict { Current, Stamp, Migrate, Newer, NotOwner }

    public sealed class DataPlan
    {
        public DataVerdict Verdict;
        public int From, To;
        public string Message;   // plain words for the player when Verdict == Newer
    }

    public sealed class MigrationStep
    {
        public int From;              // applies to a building at this version and takes it to From + 1
        public string Name;
        public Action<IStore> Apply;
    }

    public static class DataVersion
    {
        public const int Current = 1;

        // The ordered steps from 1 upward. EMPTY in 0.6.0: there is nothing to migrate yet. A future layout change adds a step
        // here, raises Current, and adds a test in tests/ResilienceTests.cs.
        public static readonly List<MigrationStep> Steps = new List<MigrationStep>();

        public static DataPlan Plan(int stored, bool owner) => Plan(stored, Current, owner);

        public static DataPlan Plan(int stored, int running, bool owner)
        {
            var p = new DataPlan { From = stored, To = running };
            if (stored > running)
            {
                p.Verdict = DataVerdict.Newer;
                p.Message = $"This building was saved by a newer Storage Structures (data version {stored}; this one reads up to {running}). Update the mod to open it.";
                return p;
            }
            if (stored == running) { p.Verdict = DataVerdict.Current; return p; }
            if (!owner) { p.Verdict = DataVerdict.NotOwner; return p; }
            p.Verdict = stored <= 0 ? DataVerdict.Stamp : DataVerdict.Migrate;
            if (p.Verdict == DataVerdict.Stamp) p.From = 1;   // absent key = the version-1 layout
            return p;
        }

        // True when `steps` can take a building from `from` to `to`: one step per version, contiguous.
        public static bool Covers(IList<MigrationStep> steps, int from, int to, out string error)
        {
            error = null;
            for (int v = from; v < to; v++)
            {
                if (Find(steps, v) == null) { error = $"no migration step from data version {v} to {v + 1}"; return false; }
            }
            return true;
        }

        static MigrationStep Find(IList<MigrationStep> steps, int from)
        {
            foreach (var s in steps) if (s.From == from) return s;
            return null;
        }

        // Apply the plan to the store. Returns the version the store is at afterwards; `error` set when a step is missing or threw
        // (the store is then left at the last version that completed, never half-migrated: each step writes its version last).
        public static int Run(IStore store, DataPlan plan, IList<MigrationStep> steps, out string error)
        {
            error = null;
            if (plan.Verdict == DataVerdict.Newer || plan.Verdict == DataVerdict.NotOwner || plan.Verdict == DataVerdict.Current)
                return store.GetInt(Names.ZdoData, plan.Verdict == DataVerdict.Current ? plan.To : plan.From);
            int at = plan.From;
            if (plan.Verdict == DataVerdict.Stamp) store.SetInt(Names.ZdoData, at);
            if (!Covers(steps, at, plan.To, out error)) return at;
            while (at < plan.To)
            {
                var step = Find(steps, at);
                try { step.Apply(store); }
                catch (Exception ex) { error = $"migration step '{step.Name}' ({at} -> {at + 1}) failed: {ex.Message}"; return at; }
                at++;
                store.SetInt(Names.ZdoData, at);
            }
            return at;
        }
    }
}
