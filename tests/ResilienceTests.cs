// 0.6.0: checks of src/Logic/DataVersion.cs (B) and src/Logic/LoadReport.cs (A). Journal tests are in JournalTests.cs (D).
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Logic;

sealed class MemStore : IStore
{
    public readonly Dictionary<string, object> Map = new Dictionary<string, object>();
    public int Writes;
    T Get<T>(string k, T f) => Map.TryGetValue(k, out var v) && v is T t ? t : f;
    public int GetInt(string key, int fallback) => Get(key, fallback);
    public void SetInt(string key, int value) { Map[key] = value; Writes++; }
    public float GetFloat(string key, float fallback) => Get(key, fallback);
    public void SetFloat(string key, float value) { Map[key] = value; Writes++; }
    public string GetString(string key, string fallback) => Get(key, fallback);
    public void SetString(string key, string value) { Map[key] = value; Writes++; }
    public byte[] GetBytes(string key) => Get<byte[]>(key, null);
    public void SetBytes(string key, byte[] value) { Map[key] = value; Writes++; }
}

static class ResilienceTests
{
    public static void Run(Action<bool, string> Check)
    {
        // --- B: data version plans ---
        var p = DataVersion.Plan(0, owner: true);
        Check(p.Verdict == DataVerdict.Stamp && p.From == 1 && p.To == DataVersion.Current, "RULE absent sstruct_data (0.2.x-0.5.0 building) = version 1, stamped by the owner");
        Check(DataVersion.Plan(0, owner: false).Verdict == DataVerdict.NotOwner, "RULE a non-owner never writes the stamp");
        Check(DataVersion.Plan(DataVersion.Current, owner: false).Verdict == DataVerdict.Current, "current version: nothing to do, owner or not");
        var newer = DataVersion.Plan(DataVersion.Current + 1, owner: true);
        Check(newer.Verdict == DataVerdict.Newer && newer.Message.Contains("newer") && newer.Message.Contains((DataVersion.Current + 1).ToString()),
            "RULE a newer building refuses with a plain message naming the versions");
        Check(DataVersion.Plan(1, 3, owner: true).Verdict == DataVerdict.Migrate && DataVersion.Plan(1, 3, true).From == 1, "older stamped building: migrate");
        Check(DataVersion.Plan(2, 1, owner: true).Verdict == DataVerdict.Newer, "RULE never downgrade: 2 under a mod that reads 1 is 'newer'");

        // --- B: the runner ---
        var s = new MemStore();
        int at = DataVersion.Run(s, DataVersion.Plan(0, true), DataVersion.Steps, out string err);
        Check(at == DataVersion.Current && err == null && s.GetInt("sstruct_data", -1) == DataVersion.Current, "stamp writes sstruct_data = current (no steps needed in 0.6.0)");
        Check(DataVersion.Steps.Count == 0 && DataVersion.Current == 1, "0.6.0 ships data version 1 with no migration steps (layout unchanged since 0.2.x)");
        s = new MemStore(); s.SetInt("sstruct_data", 1); s.Writes = 0;
        at = DataVersion.Run(s, DataVersion.Plan(1, true), DataVersion.Steps, out err);
        Check(at == 1 && s.Writes == 0, "current building: zero writes");
        s = new MemStore(); s.SetInt("sstruct_data", 5); s.Writes = 0;
        at = DataVersion.Run(s, DataVersion.Plan(5, true), DataVersion.Steps, out err);
        Check(at == 5 && s.Writes == 0 && err == null, "RULE newer building: not modified at all");
        s = new MemStore(); s.Writes = 0;
        at = DataVersion.Run(s, DataVersion.Plan(0, false), DataVersion.Steps, out err);
        Check(s.Writes == 0, "RULE non-owner: not modified at all");

        // Simulated future steps: 1 -> 2 renames a key, 2 -> 3 throws; the store ends at 2, stamped 2, never half-done.
        var steps = new List<MigrationStep>
        {
            new MigrationStep { From = 1, Name = "tier to level", Apply = st => { st.SetInt("sstruct_level", st.GetInt("sstruct_tier", 0)); } },
            new MigrationStep { From = 2, Name = "boom", Apply = st => throw new InvalidOperationException("nope") },
        };
        s = new MemStore(); s.SetInt("sstruct_tier", 3);
        at = DataVersion.Run(s, DataVersion.Plan(0, 3, true), steps, out err);
        Check(at == 2 && s.GetInt("sstruct_data", -1) == 2 && s.GetInt("sstruct_level", -1) == 3 && err != null && err.Contains("boom"),
            "runner: ordered steps, version written after each, a failing step leaves the store at the last completed version with an error");
        Check(!DataVersion.Covers(steps, 1, 5, out string cov) && cov.Contains("3 to 4"), "runner: a missing step is named, nothing runs past it");
        s = new MemStore(); s.SetInt("sstruct_data", 1);
        at = DataVersion.Run(s, DataVersion.Plan(1, 5, true), steps, out err);
        Check(at == 1 && err != null && s.GetInt("sstruct_data", -1) == 1, "runner: a gap in the steps refuses before touching anything");

        // --- A: load report ---
        var r = new LoadReport();
        foreach (Part part in Enum.GetValues(typeof(Part))) r.Set(part, true);
        Check(r.Failed == 0 && r.MayOpen && r.RefusalMessage == null && r.Summary("0.6.0").Contains("all parts active"), "self-check: all parts ok -> opens normally");
        r.Set(Part.Window, false, "x");
        Check(r.MayOpen && r.Summary("0.6.0").Contains("Window FAILED") && r.Summary("0.6.0").Contains("open normally"), "window failure alone: still opens (vanilla grid)");
        r.Set(Part.Shown, false, "x");
        Check(r.MayOpen && r.Summary("0.9.0").Contains("Shown FAILED") && r.Summary("0.9.0").Contains("open normally") && LoadReport.Consequence[Part.Shown].Contains("storage"),
            "RULE 0.9.0 shown-contents failure alone: one FAILED entry, buildings still open and store");
        r.Set(Part.Size, false, "MissingMethodException");
        Check(!r.MayOpen && r.RefusalMessage.Contains("read-only") && r.Summary("0.6.0").Contains("READ-ONLY-SAFE"), "RULE size hook failure -> read-only-safe, window refused with a plain message");
        Check(LoadReport.ErrorLine(Part.Prefabs, "boom").Contains("Prefabs FAILED") && LoadReport.ErrorLine(Part.Prefabs, "boom").Contains("DELETED on a listen server"),
            "error line names the part and its consequence");
        foreach (Part part in Enum.GetValues(typeof(Part))) Check(LoadReport.Consequence.ContainsKey(part), $"every part has a stated consequence: {part}");
        var none = new LoadReport();
        Check(!none.MayOpen, "an empty report (Awake never got there) is read-only-safe");
    }
}

// Every [HarmonyPatch] class in the built mod DLL must be claimed by a load part in Plugin.Awake (else it is patched as Other
// with a warning). Read from the Release DLL by name only (no game code is run; Harmony's attribute type is matched by name).
static class HarmonyClaimTests
{
    public static void Run(Action<bool, string> Check)
    {
        string dll = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../src/bin/Release/netstandard2.1/StorageStructures.dll"));
        string plugin = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../src/Plugin.cs"));
        if (!System.IO.File.Exists(dll) || !System.IO.File.Exists(plugin)) { System.Console.WriteLine("  (skip: mod DLL or Plugin.cs not found: " + dll + ")"); return; }
        string src = System.IO.File.ReadAllText(plugin);
        var ctx = new System.Reflection.MetadataLoadContext(new System.Reflection.PathAssemblyResolver(
            System.IO.Directory.GetFiles(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory(), "*.dll")
            .Concat(System.IO.Directory.GetFiles(System.IO.Path.GetDirectoryName(dll) + "/../../../../refs", "*.dll")).Concat(new[] { dll })), "netstandard");
        var asm = ctx.LoadFromAssemblyPath(dll);
        int found = 0;
        foreach (var t in asm.GetTypes())
        {
            bool harmony = false;
            foreach (var a in t.GetCustomAttributesData()) if (a.AttributeType.Name == "HarmonyPatch") harmony = true;
            if (!harmony) continue;
            found++;
            string full = t.FullName;                       // e.g. StorageStructures.Warehouse+ContainerAwake
            string nested = full.Contains("+") ? full.Substring(full.LastIndexOf('+') + 1) : full;
            bool claimed = src.Contains("\"" + full + "\"") || (full.Contains("+") && src.Contains("\"" + nested + "\""));
            Check(claimed, "Harmony class claimed by a load part: " + full);
        }
        Check(found >= 19, $"found {found} Harmony classes in the DLL (0.6.0 has at least 19)");
    }
}

// E: restore/spill refusals.
static class RestoreTests
{
    static RestoreFacts Good() => new RestoreFacts { Admin = true, BackupFound = true, TargetExists = true, TargetIsOurs = true, TargetStacks = 0, SourceExists = false, CopyRows = 24, TargetMaxRows = 24 };
    public static void Run(Action<bool, string> Check)
    {
        int v = DataVersion.Current;
        Check(RestoreRules.Decide(Good(), v) == RestoreVerdict.Ok, "restore: admin, readable copy, empty target of ours, source gone -> ok");
        var f = Good(); f.Admin = false; Check(RestoreRules.Decide(f, v) == RestoreVerdict.NotAdmin && RestoreRules.DecideSpill(f) == RestoreVerdict.NotAdmin, "RULE non-admin refused (restore and spill)");
        f = Good(); f.BackupFound = false; Check(RestoreRules.Decide(f, v) == RestoreVerdict.NoSuchBackup, "unknown id refused");
        f = Good(); f.CopyError = "truncated"; Check(RestoreRules.Decide(f, v) == RestoreVerdict.BadCopy && RestoreRules.Message(RestoreVerdict.BadCopy, f, "x").Contains("truncated"), "unreadable copy refused with the reason");
        f = Good(); f.ShaOk = false; Check(RestoreRules.Decide(f, v) == RestoreVerdict.ShaMismatch && RestoreRules.DecideSpill(f) == RestoreVerdict.ShaMismatch, "RULE SHA mismatch refused before anything else about the target");
        f = Good(); f.TargetExists = false; Check(RestoreRules.Decide(f, v) == RestoreVerdict.TargetMissing, "no hovered building");
        f = Good(); f.TargetIsOurs = false; Check(RestoreRules.Decide(f, v) == RestoreVerdict.TargetNotOurs, "a vanilla chest is not a target");
        f = Good(); f.TargetDataVersion = v + 1; Check(RestoreRules.Decide(f, v) == RestoreVerdict.TargetNewerData, "RULE a newer-data target is never written");
        f = Good(); f.TargetInUse = true; Check(RestoreRules.Decide(f, v) == RestoreVerdict.TargetInUse, "open building refused");
        f = Good(); f.TargetStacks = 3; Check(RestoreRules.Decide(f, v) == RestoreVerdict.TargetNotEmpty, "RULE non-empty target refused");
        f.Force = true; Check(RestoreRules.Decide(f, v) == RestoreVerdict.Ok && RestoreRules.Message(RestoreVerdict.Ok, f, "x").Contains("force"), "force overrides a non-empty target and says so");
        f = Good(); f.SourceExists = true; f.SourceStacks = 10; Check(RestoreRules.Decide(f, v) == RestoreVerdict.SourceStillHolds, "RULE source building still holds its items -> no duplicate without force");
        f.SameBuilding = true; f.TargetStacks = 10; Check(RestoreRules.Decide(f, v) == RestoreVerdict.TargetNotEmpty, "restoring a building's own copy onto itself while it holds items is the non-empty case, not a duplicate");
        f = Good(); f.SourceExists = true; f.SourceStacks = 0; Check(RestoreRules.Decide(f, v) == RestoreVerdict.Ok, "source exists but is empty: fine (items were taken out; restoring puts them back)");
        f = Good(); f.CopyRows = 240; f.TargetMaxRows = 24; Check(RestoreRules.Decide(f, v) == RestoreVerdict.WrongSize, "a warehouse copy does not fit a shed");
        f = Good(); f.TargetStacks = 5; f.SourceExists = true; f.SourceStacks = 5; f.Force = true; Check(RestoreRules.Decide(f, v) == RestoreVerdict.Ok, "force clears both refusals");
        f = Good(); f.ShaOk = false; f.Admin = false; Check(RestoreRules.Decide(f, v) == RestoreVerdict.NotAdmin, "order: admin first");
        f = Good(); f.TargetExists = false; Check(RestoreRules.DecideSpill(f) == RestoreVerdict.Ok, "spill needs no target");
        foreach (RestoreVerdict rv in Enum.GetValues(typeof(RestoreVerdict))) Check(!string.IsNullOrEmpty(RestoreRules.Message(rv, Good(), "id")), "every verdict has words: " + rv);
    }
}
