// lag-r2 (0.9.4). Around the game's own Container.Load on OUR buildings only, on this client only: nothing here is
// stored, sent or agreed with anyone (no ZDO key, no RPC), so a 0.9.3 player beside a 0.9.4 one sees no difference.
// Step 1, measure: time each real load (the game's code, decomp/Container.cs:479-500) with the item-data bytes it read and the
// stacks it left, and write at most one INFO line per building per 10 s ([Performance] Log reloads, off by default).
// Step 2, skip: when a new revision of the building's record carries the SAME items (our door, the in-use flag, a health write
// all rewrite the same record), the game clears and rebuilds every stack (decomp/Inventory.cs:868-889: one prefab Instantiate
// and Destroy per stack, :1064/:1080). Here that rebuild is skipped when, and only when, ReloadTrack.Decide says the cheap
// conditions hold AND ReloadCheck.SameAsStored finds this client's list equal to the stored bytes record for record, field for
// field (the flow is src/ReloadFlow.cs, shared with the tests). Then exactly what the game does around the rebuild is done: m_lastRevision, one Inventory.Changed inside m_loading,
// UpdateRows, result true; our two other Load postfixes run after it as after a real load (Harmony runs postfixes either way).
// Any doubt, any exception: the game's own load runs. ([Performance] Skip identical reloads, on by default.)
// With both [Performance] settings off the prefix and postfix return before reading anything: today's code path exactly.
// lag-r3 (round 3), LOG ONLY, behind "Log reloads": the slowest load's time is split (Logic/ReloadSplit.cs) from two marker
// subscribers of ours on m_onChanged (one prepended, one appended, added only when the setting is on as the state is made), our two
// other Load postfixes report their ms, the shelf pass reports its ms, and a refusal of the skip says what refused and how many
// (ReloadCheck.Explain). Once per building the m_onChanged list is named by declaring type and assembly; once per session the Harmony
// patch owners on the game methods a reload runs through. Nothing of the game's or another mod's is patched for any of it.
// Lag round 4, behind "One change notice per reload" (on by default): when the game's load is about to run on one of our buildings
// the per-stack change call is held back for that building's inventory (Logic/ChangeHold.cs; the two instructions that ask it are
// in src/ReloadOnce.cs) and the game's own last call tells everyone once. The hold ends at that call, and in any case in the
// finalizer below. Setting off = nothing is ever held: the game's own n+1 calls.
using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using HarmonyLib;
using StorageStructures.Logic;

namespace StorageStructures
{
    public static class Reload
    {
        public static ConfigEntry<bool> LogReloads, SkipIdentical, OneNotice;

        public static void Bind(ConfigFile config)
        {
            // Client only: no IsAdminOnly attribute, so Jotunn does not sync these; each player decides for their own game.
            LogReloads = config.Bind("Performance", "Log reloads", false,
                "Write one line to the log, at most every 10 seconds per storage building and only when it happened, saying how many times your game "
                + "re-read the building's contents, the slowest re-read in milliseconds, the size of its item data and its stack count. "
                + "For measuring lag; your own game only.");
            SkipIdentical = config.Bind("Performance", "Skip identical reloads", true,
                "When a storage building's record changes but its items did not (a door swing, someone opening or closing it, a health change), "
                + "keep the contents your game already holds instead of rebuilding every stack. Checked item by item against the stored data "
                + "each time; any difference rebuilds as before. false = the game's own behaviour. Your own game only.");
            OneNotice = config.Bind("Performance", "One change notice per reload", true,
                "When your game re-reads a storage building, tell the game's and other mods' 'contents changed' listeners once, after the last "
                + "stack, instead of once per stack (the game itself does it once whenever a building loads before your character exists). "
                + "The contents, their order and the total weight are the same; a full warehouse re-reads many times faster. "
                + "false = the game's own behaviour. Your own game only.");
        }

        static bool LogOn => ready && LogReloads != null && LogReloads.Value;
        // After ANY failure of ours in this session nothing is skipped again (the timing may go on).
        static bool SkipOn => ReloadRules.SkipOn(SkipIdentical != null && SkipIdentical.Value, ready, faulted);
        // Lag round 4: also needs the two instructions in place in the game's Inventory.AddItem (src/ReloadOnce.cs).
        static bool OnceOn => ReloadRules.Once(OneNotice != null && OneNotice.Value, ready, faulted, ChangeHold.Installed);

        // Private game members, resolved once in Prepare (under Guard.Run): a missing one fails the part with one ERROR line and
        // the hook is then never patched, instead of throwing inside the game's Load every second.
        static AccessTools.FieldRef<Container, uint> lastRevision;
        static AccessTools.FieldRef<Container, bool> loading;
        static Action<Container> updateRows;
        static Action<Inventory, bool, bool> changed;
        static bool ready;   // Prepare completed; until then the hook, even if patched by the leftover net, does nothing

        public static void Prepare()
        {
            lastRevision = AccessTools.FieldRefAccess<Container, uint>("m_lastRevision");
            loading = AccessTools.FieldRefAccess<Container, bool>("m_loading");
            // Open delegates on the game's own private methods (plain reflection; a changed signature throws here, at start-up).
            const System.Reflection.BindingFlags priv = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var rows = typeof(Container).GetMethod("UpdateRows", priv, null, Type.EmptyTypes, null) ?? throw new MissingMethodException("Container", "UpdateRows");
            var chg = typeof(Inventory).GetMethod("Changed", priv, null, new[] { typeof(bool), typeof(bool) }, null) ?? throw new MissingMethodException("Inventory", "Changed");
            updateRows = (Action<Container>)Delegate.CreateDelegate(typeof(Action<Container>), rows);
            changed = (Action<Inventory, bool, bool>)Delegate.CreateDelegate(typeof(Action<Inventory, bool, bool>), chg);
            if (AccessTools.Method(typeof(Container), "Load") == null) throw new MissingMethodException("Container", "Load");
            ready = true;
        }

        // One building's state on this client, and the game's objects behind ReloadFlow's interface.
        sealed class State : IReloadHost
        {
            public readonly ReloadTrack Track = new ReloadTrack();
            public readonly ReloadMeter Meter = new ReloadMeter();
            public ReloadSplit Split;   // lag-r3: null unless Log reloads was on when the state was made (then the two markers exist)
            public string Name;
            public bool Named;          // lag-r3: the m_onChanged census line was written once
            // Set once when the state is made and never cleared, so nothing in a skip can meet a null half-way (a throw between
            // "m_loading = true" and its restore would leave the building unable to save). The table holding this state is an
            // ephemeron table: these references do not keep the Container alive.
            public Container C; public ZDO Zdo; public Inventory Inv;

            public uint Revision => Zdo.DataRevision;
            public uint LastRevision { get => lastRevision(C); set => lastRevision(C) = value; }
            public bool InUse => C.IsInUse();
            public bool Loading { get => loading(C); set => loading(C) = value; }
            public byte[] StoredItems() => Zdo.GetByteArray(ZDOVars.s_items);
            public System.Collections.Generic.IList<ItemDrop.ItemData> Held => Inv.GetAllItems();
            public int Width => Inv.GetWidth();
            // The game's own lookup for a stored prefab hash (Inventory.cs:1057) must give this item's own prefab, alive; its
            // shared data as it is now is what the game's reader would clamp the stack and check the variant against.
            public ItemDrop.ItemData.SharedData PrefabOf(ItemDrop.ItemData it, int hash)
            {
                var p = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(hash) : null;
                if (!p || it.m_dropPrefab != p) return null;
                var drop = p.GetComponent<ItemDrop>();
                return drop ? drop.m_itemData?.m_shared : null;
            }
            // lag-r3, log only: the game's own prefab name for the item (ItemDrop.m_dropPrefab is the prefab Inventory.AddItem set,
            // Inventory.cs:1040/ItemDrop.cs:1287); never m_crafterName or m_crafterID.
            public string NameOf(ItemDrop.ItemData it) => it?.m_dropPrefab ? it.m_dropPrefab.name : (it?.m_shared?.m_name ?? "?");
            public void RaiseChanged() => changed(Inv, false, false);
            public void UpdateRows() => updateRows(C);
            public object ChangeKey => Inv;   // the object the game's AddItem passes as `this`
            // The two marks (methods, not lambdas, so the census below names them plainly).
            public void MarkChainStart() => Split.ChainStart(ClockMs());
            public void MarkChainEnd() => Split.ChainEnd(ClockMs());
            // Every Inventory.Changed on this building's list: counted, and a hold on it (lag round 4) ends at the first one raised.
            public void Heard() { Track.Touch(); ChangeHold.Notice(Inv); }
        }

        static readonly ConditionalWeakTable<Container, State> states = new ConditionalWeakTable<Container, State>();
        static bool faulted;

        // What the prefix hands the postfix for one call of Load.
        public struct Call { public bool Timed; public long T0; public byte[] Bytes; public bool Same; public bool Held; }

        static State Make(Container c, ZDO zdo, Inventory inv, bool log)
        {
            var st = new State { Name = Warehouse.SizeOf(c).ToString().ToLowerInvariant() + " " + zdo.m_uid, C = c, Zdo = zdo, Inv = inv };
            // lag-r3: the FIRST subscriber (prepended: Delegate.Combine(ours, list), the game's own idiom at Container.cs:71) and the
            // LAST (appended) take a clock mark each; everything between them in one Inventory.Changed() is "subscribers". Only with
            // Log reloads on at this moment; off = the one Touch below, as before.
            if (ReloadRules.Markers(log))
            {
                st.Split = new ReloadSplit();
                inv.m_onChanged = (Action)Delegate.Combine(new Action(st.MarkChainStart), inv.m_onChanged);
            }
            inv.m_onChanged += st.Heard;   // every Inventory.Changed on this building's list, the game's load's own included
            if (st.Split != null) inv.m_onChanged += st.MarkChainEnd;
            return st;
        }

        static double Now => UnityEngine.Time.realtimeSinceStartupAsDouble;
        static double ClockMs() => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;
        static readonly Func<double> Clock = ClockMs;

        static void Fault(string where, Exception e)
        {
            if (faulted) return;
            faulted = true;   // read by SkipOn and OnceOn
            ChangeHold.Drop();   // nothing stays held after a failure of ours
            Plugin.Log.LogError($"Storage Structures: reload watch failed in {where} ({e.GetType().Name}: {e.Message}); nothing is skipped or held back for the rest of this session, the game's own reload runs as always. Storage is unaffected.");
        }

        [HarmonyPatch(typeof(Container), "Load")]
        static class LoadWatch
        {
            [HarmonyPriority(Priority.First)]
            static bool Prefix(Container __instance, ref bool __result, out Call __state)
            {
                __state = default(Call);
                try
                {
                    bool log = LogOn, skip = SkipOn, once = OnceOn;
                    if (!ReloadRules.Watch(log, skip, once) || !Warehouse.Is(__instance)) return true;
                    var zdo = Warehouse.Zdo(__instance);
                    var inv = __instance.GetInventory();
                    if (zdo == null || inv == null) return true;
                    if (!states.TryGetValue(__instance, out var st)) { st = Make(__instance, zdo, inv, log); states.Add(__instance, st); }
                    if (!ReferenceEquals(st.Zdo, zdo) || !ReferenceEquals(st.Inv, inv)) return true;   // not the objects this state was made for: hands off
                    double now = Now;
                    if (log) { string line = st.Meter.Due(now, st.Name); if (line != null) Plugin.Log.LogInfo(line); }
                    var step = ReloadFlow.Before(st, st.Track, st.Meter, log, skip, once, now, Clock, out byte[] bytes, out bool same, out Exception fault);
                    if (fault != null) Fault("a skipped reload", fault);
                    if (step == ReloadStep.Skipped) { __result = true; return false; }   // postfixes still run, with this result
                    if (step != ReloadStep.Load) return true;
                    if (log) ReloadCensus.Once(st.Name, inv, ref st.Named);   // lag-r3: who is on m_onChanged, who patched the load path
                    __state.Held = once && ChangeHold.Active;                 // lag round 4: this load runs with the per-stack call held back
                    __state.Timed = true; __state.Bytes = bytes; __state.Same = same; __state.T0 = Stopwatch.GetTimestamp();
                    if (st.Split != null) st.Split.Begin(ClockMs());          // lag-r3: the same instant as T0, on the same clock
                    return true;
                }
                catch (Exception e) { Fault("the prefix", e); __state = default(Call); return true; }
            }

            // First among the postfixes, so the time is the game's load alone (our row and data-version postfixes come after).
            // Not run when the game's load threw (Harmony runs no postfix then): the building then has no "previous load".
            // __runOriginal (HarmonyX): false when another mod's prefix replaced the game's load; then nothing is remembered.
            [HarmonyPriority(Priority.First)]
            static void Postfix(Container __instance, bool __result, bool __runOriginal, Call __state)
            {
                if (!__state.Timed) return;
                try
                {
                    double ms = (Stopwatch.GetTimestamp() - __state.T0) * 1000.0 / Stopwatch.Frequency;
                    if (!states.TryGetValue(__instance, out var st)) return;
                    ReloadSplit split = null;
                    if (st.Split != null) { st.Split.End(ClockMs()); st.Split.HeldBack = ReloadRules.HeldBack(__state.Held, ChangeHold.Withheld); split = st.Split.Snapshot(); }
                    ReloadFlow.After(st.Track, st.Meter, LogOn, Now, ms, __state.Bytes, __state.Same, __runOriginal && __result, __instance.GetInventory()?.NrOfItems() ?? 0, split, 0, 0);
                }
                catch (Exception e) { Fault("the postfix", e); }
            }

            // Lag round 4: the game's Load is over for this container, however it ended (returned, threw, replaced by another mod's
            // prefix, a prefix that threw): no hold is left on its inventory. One static test when nothing is held, which is every
            // call but ours. Returns nothing, so an exception goes on exactly as it was.
            static void Finalizer(Container __instance)
            {
                if (!ChangeHold.Active) return;
                try { ReloadFlow.Finally(__instance ? __instance.GetInventory() : null); }
                catch (Exception) { ChangeHold.Drop(); }
            }
        }

        // lag-r3, log only: our two other Container.Load postfixes (src/Warehouse.cs ApplyRows, src/Resilience.cs LoadStamp) and the
        // shelf pass (src/Display/ShelfPresenter.cs) hand their milliseconds to the building's meter. No state is made here: a building
        // the hook has not seen (both settings off) gets nothing, and nothing is kept.
        public static void ReportRows(Container c, double ms) { if (LogOn && c && states.TryGetValue(c, out var st)) st.Meter.PostfixRows(ms); }
        public static void ReportStamp(Container c, double ms) { if (LogOn && c && states.TryGetValue(c, out var st)) st.Meter.PostfixStamp(ms); }
        public static void ReportDisplay(Container c, double indexMs, double shelvesMs) { if (LogOn && c && states.TryGetValue(c, out var st)) st.Meter.Display(Now, indexMs, shelvesMs); }
        public static double Ms(long t0) => (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
    }

    // lag-r3, log only, read only: who else is on the path a reload runs through. Once per building: the m_onChanged invocation list
    // by declaring type and assembly (reading the public field; no patch). Once per session: the Harmony patch owners (and kinds)
    // on the game methods Container.Load runs through, from Harmony.GetPatchInfo. Names only; no cause is asserted.
    static class ReloadCensus
    {
        static bool patchesSaid;

        public static void Once(string building, Inventory inv, ref bool named)
        {
            try
            {
                if (!named)
                {
                    named = true;
                    var list = inv.m_onChanged?.GetInvocationList();
                    var sb = new System.Text.StringBuilder(building).Append(": ").Append(list?.Length ?? 0).Append(" subscribers on its inventory's change event, in order:");
                    if (list != null) foreach (var d in list) sb.Append(' ').Append(Who(d.Method)).Append(';');
                    Plugin.Log.LogInfo(sb.ToString());
                }
                if (!patchesSaid)
                {
                    patchesSaid = true;
                    const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                    var targets = new System.Reflection.MethodBase[]
                    {
                        AccessTools.Method(typeof(Container), "Load"),
                        AccessTools.Method(typeof(Container), "OnContainerChanged"),
                        AccessTools.Method(typeof(Inventory), "Load", new[] { typeof(ZPackage) }),
                        AccessTools.Method(typeof(Inventory), "Changed"),
                        AccessTools.Method(typeof(Inventory), "UpdateTotalWeight"),
                        AccessTools.Method(typeof(Inventory), "AddItem", new[] { typeof(ItemDrop.ItemData), typeof(int), typeof(int), typeof(int), typeof(bool) }),
                        typeof(Inventory).GetMethod("AddItem", all, null, new[] { typeof(int), typeof(int), typeof(float), typeof(Vector2i), typeof(bool), typeof(int), typeof(int), typeof(long), typeof(string), typeof(System.Collections.Generic.Dictionary<string, string>), typeof(int), typeof(bool), typeof(bool), typeof(bool) }, null),
                        AccessTools.Method(typeof(ItemDrop), "Awake"),
                        AccessTools.Method(typeof(ItemDrop.ItemData), "GetWeight", new[] { typeof(int) }),
                    };
                    var sb = new System.Text.StringBuilder("Reload path patches (Harmony owners; read only, names only):");
                    foreach (var m in targets)
                    {
                        if (m == null) { sb.Append(" [a method not found];"); continue; }
                        var info = Harmony.GetPatchInfo(m);
                        sb.Append(' ').Append(m.DeclaringType?.Name).Append('.').Append(m.Name).Append(": ");
                        if (info == null) { sb.Append("none;"); continue; }
                        Add(sb, "prefix", info.Prefixes); Add(sb, "postfix", info.Postfixes); Add(sb, "transpiler", info.Transpilers); Add(sb, "finalizer", info.Finalizers);
                        sb.Append(';');
                    }
                    Plugin.Log.LogInfo(sb.ToString());
                }
            }
            catch (Exception e) { Plugin.Log.LogInfo("Reload census not written (" + e.GetType().Name + "); the timing goes on."); }
        }

        static void Add(System.Text.StringBuilder sb, string kind, System.Collections.ObjectModel.ReadOnlyCollection<Patch> patches)
        {
            if (patches == null) return;
            foreach (var p in patches) sb.Append(kind).Append(' ').Append(p.owner).Append(" (").Append(Who(p.PatchMethod)).Append(", priority ").Append(p.priority).Append(") ");
        }

        static string Who(System.Reflection.MethodInfo m)
        {
            if (m == null) return "?";
            var t = m.DeclaringType;
            return (t?.FullName ?? "?") + "." + m.Name + " [" + (t?.Assembly.GetName().Name ?? "?") + "]";
        }
    }
}
