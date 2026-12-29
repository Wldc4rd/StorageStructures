// Round 19: SeneaL UI's chest preview skips our buildings, and only ours. The rule and the search for its method run here; the Harmony patch
// itself needs the game and is pinned in the source text.
using System;
using System.Linq;
using StorageStructures.Logic;

static class R19Tests
{
    // Stand-ins for SeneaL UI's HoverView: the shape read in 1.2.10, and shapes another version might have.
    class AsRead { static bool Previewable(Container c) => true; }
    class Renamed { static bool MayPreview(Container c) => true; }
    class OtherAnswer { static int Previewable(Container c) => 1; }
    class OnInstance { bool Previewable(Container c) => true; }
    class MoreArguments { static bool Previewable(Container c, bool x) => true; }
    class OtherArgument { static bool Previewable(Inventory c) => true; }
    class TwoOfThem { static bool Previewable(Inventory c) => true; static bool Previewable(Container c) => true; }

    public static void Run(Action<bool, string> Check)
    {
        bool Skip(PreviewHook h, bool ours, bool on) => CompatRules.SkipPreview(h, ours, on);
        Check(Skip(PreviewHook.Bound, true, false), "RULE preview: our building, SeneaL UI bound, setting off: skipped");
        Check(!Skip(PreviewHook.Bound, false, false) && !Skip(PreviewHook.Bound, false, true), "RULE preview: any other chest keeps its preview");
        Check(!Skip(PreviewHook.Bound, true, true), "RULE preview: setting on: our building has its preview back");
        Check(!Skip(PreviewHook.Failed, true, false), "RULE preview: the hook failed: SeneaL UI's own answer");
        Check(!Skip(PreviewHook.Absent, true, false) && !Skip(PreviewHook.NotTried, true, false), "RULE preview: no SeneaL UI, or not bound yet: nothing");
        Check(CompatRules.HookFor(false, false) == PreviewHook.Absent && CompatRules.HookFor(false, true) == PreviewHook.Absent, "RULE preview bind: without SeneaL UI nothing is bound and nothing is a failure (no warning)");
        Check(CompatRules.HookFor(true, true) == PreviewHook.Bound, "RULE preview bind: SeneaL UI with the method read: bound");
        Check(CompatRules.HookFor(true, false) == PreviewHook.Failed, "RULE preview bind: SeneaL UI without that method: failed (one warning)");

        string Why(Type t) { var m = CompatRules.PreviewTarget(t, out string why); return m == null ? why : null; }
        Check(Why(typeof(AsRead)) == null, "RULE preview target: static bool Previewable(Container) is found");
        Check(CompatRules.PreviewTarget(typeof(TwoOfThem), out _)?.GetParameters()[0].ParameterType == typeof(Container), "RULE preview target: of two with the name, the one that takes a container");
        Check(Why(null) == "type SeneaLUI.Hud.HoverView not found", "RULE preview target: no such type: said, no throw");
        Check(Why(typeof(Renamed)) != null, "RULE preview target: another name is not taken");
        Check(Why(typeof(OtherAnswer)) != null, "RULE preview target: another answer type is not taken");
        Check(Why(typeof(OnInstance)) != null, "RULE preview target: an instance method is not taken");
        Check(Why(typeof(MoreArguments)) != null, "RULE preview target: more arguments are not taken");
        Check(Why(typeof(OtherArgument)) != null, "RULE preview target: another argument type is not taken");
        Check(CompatRules.PreviewWarning("x y").Contains("(x y)") && CompatRules.PreviewWarning("x").Contains("ChestPreview = false"), "preview: the warning says why, and what the player can do");
        Check(Names.CfgCompatPreview == "SeneaL UI chest preview on storage buildings", "FREEZE [Compatibility] SeneaL UI chest preview on storage buildings");

        string s = CloseTests.Src("Compat/SeneaLPreview.cs"), plugin = CloseTests.Src("Plugin.cs");
        if (s == null) { System.Console.WriteLine("  (skip: sources not found)"); return; }
        Check(s.Contains("config.Bind(Names.CfgCompat, Names.CfgCompatPreview, false,") && s.Contains("a large building makes the game stutter"), "PREVIEW WIRING the setting is off by default and says what it costs");
        Check(s.Contains("static bool Ask(Container __0, ref bool __result) { try { if (!CompatRules.SkipPreview(hook, Warehouse.Is(__0), SettingOn)) return true; __result = false; return false; } catch (Exception e) { Fail(e.GetType().Name + \": \" + e.Message); return true; } }"),
            "PREVIEW WIRING the answer is the rule's; an exception leaves the question to SeneaL UI");
        Check(s.Contains("if (hook != PreviewHook.NotTried) return;") && s.Contains("if (hook == PreviewHook.Failed) return; hook = PreviewHook.Failed; Plugin.Log.LogWarning("), "PREVIEW WIRING bound once, warned once");
        Check(s.Contains("harmony.Patch(target, prefix: new HarmonyMethod(typeof(SeneaLPreview), nameof(Ask)));") && s.Contains("catch (Exception e) { Fail(e.GetType().Name + \": \" + e.Message); } }"), "PREVIEW WIRING a failed patch is caught and is the same one warning");
        Check(plugin.Contains("Compat.SeneaLPreview.Install(harmony);") && plugin.Contains("Compat.SeneaLPreview.Bind(Config);"), "PREVIEW WIRING installed and bound at start");
        Check(!new[] { "CheckAccess", "PrivateArea", "SetInUse", "SetOwner", "GetInventory", "GetComponent", "Transfer.", "WriteGuard", "Reread" }.Any(s.Contains), "PREVIEW WIRING a picture only: no access, owner, in-use or contents call, no component search");

        // By hand: SSTRUCT_SENEAL = a copy of SeneaL-UI.dll. The same search, on the real file (read, not run).
        string dll = Environment.GetEnvironmentVariable("SSTRUCT_SENEAL");
        if (string.IsNullOrEmpty(dll) || !System.IO.File.Exists(dll)) return;
        string refs = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../refs"));
        using (var ctx = new System.Reflection.MetadataLoadContext(new System.Reflection.PathAssemblyResolver(System.IO.Directory.GetFiles(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory(), "*.dll")
            .Concat(System.IO.Directory.GetFiles(refs, "*.dll")).Append(dll).GroupBy(System.IO.Path.GetFileName).Select(g => g.First()))))
        {
            var m = CompatRules.PreviewTarget(ctx.LoadFromAssemblyPath(dll).GetType(CompatRules.PreviewType), out string why);
            Check(m != null && m.IsPrivate, $"BY HAND the real SeneaL-UI.dll has the method ({why ?? m.DeclaringType.FullName + "." + m.Name})");
        }
    }
}
