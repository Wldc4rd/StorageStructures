// safe-r1: the game-side wiring of the guards cannot run here (no game), so its key lines are pinned in the source text: each
// guard is called where it must be, with the verdict that refuses. A change that loosens one of these lines fails here.
using System;
using System.IO;

static class GuardWiringTests
{
    static string Src(string rel)
    {
        string p = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../src/" + rel));
        return File.Exists(p) ? File.ReadAllText(p) : null;
    }

    static string Norm(string t) => System.Text.RegularExpressions.Regex.Replace(t, @"\s+", " ").Trim();

    // The text of one member of the hooks file: a nested `static class <name>` or a method whose name is <name>, from its header to
    // its matching closing brace (or the `;` of an expression body).
    static string Member(string src, string name)
    {
        int start = src.IndexOf("static class " + name + "\n", StringComparison.Ordinal);
        if (start < 0) start = src.IndexOf("static class " + name + " ", StringComparison.Ordinal);
        if (start < 0) { var m = System.Text.RegularExpressions.Regex.Match(src, @"\n[ \t]*(public |private |internal )?static [^\n=;{(]*\b" + name + @"\s*(\(|=>|\{)"); if (!m.Success) return null; start = m.Index; while (start < src.Length && (src[start] == ' ' || src[start] == '\n')) start++; }
        int depth = 0; bool seen = false;
        for (int i = start; i < src.Length; i++)
        {
            char ch = src[i];
            if (ch == '{') { depth++; seen = true; }
            else if (ch == '}') { depth--; if (seen && depth == 0) return src.Substring(start, i + 1 - start); }
            else if (ch == ';' && depth == 0 && !seen) return src.Substring(start, i + 1 - start);
        }
        return null;
    }

    // Every member of a game-side file that can carry logic: nested `static class X` and static methods declared at the outer class's
    // level (`static <type> Name(` with any access modifier, not inside a nested class). Fields and constants are not members with a body.
    public static System.Collections.Generic.List<string> Members(string src)
    {
        var list = new System.Collections.Generic.List<string>();
        // walk the braces: a `static class` header, a `static ... Name(` method header or a `static ... Name =>` / `Name {` property header
        // seen at depth 2 (namespace { outer class { HERE ) is a member; `static readonly` fields and plain fields (`Name;`, `Name =`) are not
        int depth = 0;
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(src, @"[{}]|\n[ \t]*(?:public |private |internal )?static (?:class (\w+)|(?!readonly\b|event\b)[^\n=;({]*?\b(\w+)\s*(?:\(|=>|\{))"))
        {
            if (m.Value == "{") depth++;
            else if (m.Value == "}") depth--;
            else if (depth == 2) list.Add(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value);
        }
        return list;
    }

    public static void Run(Action<bool, string> Check)
    {
        string hooks = Src("WriteGuardHooks.cs"), transfer = Src("Transfer.cs"), wh = Src("Warehouse.cs"), tough = Src("Tough.cs"), backups = Src("Backups.cs"), rescue = Src("Rescue.cs"), plugin = Src("Plugin.cs");
        if (hooks == null || transfer == null || wh == null || tough == null || backups == null || rescue == null || plugin == null) { System.Console.WriteLine("  (skip: sources not found)"); return; }
        Check(hooks.Contains("__state = !Warehouse.Is(__instance) || Check(__instance, write: true) == WriteVerdict.Ok;\n                return __state;"), "WIRING A: Container.Save runs only when the write verdict is Ok");
        Check(hooks.Contains("if (Warehouse.Is(__instance)) WriteGuard.SaveEnded(StateOf(__instance), __state, Warehouse.Zdo(__instance)?.GetByteArray(ZDOVars.s_items));") && !hooks.Contains("WriteGuard.Saved("),
            "WIRING S7: Container.Save's postfix hands the rule whether the save RAN (__state); a refused save records nothing");
        string rule = Src("Logic/WriteGuard.cs");
        Check(rule != null && !rule.Contains("KnownSet") && rule.Contains("if (s == null || !s.Loaded) return WriteVerdict.NotLoaded;") && rule.Contains("if (!owner) return s == null || !s.Loaded ? WriteVerdict.NotLoaded : ItemSetVerdictOf(f.ItemSet) != WriteVerdict.Ok ? ItemSetVerdictOf(f.ItemSet) : s.Partial ? WriteVerdict.PartialLoad : WriteVerdict.Ok;"),
            "RULE S14: no separate 'known' flag on the guard; Loaded alone gates (a completed load always sets Known, walked above)");
        Check(hooks.Contains("if (write) v = WriteGuard.Decide(s, f);") && hooks.Contains("else v = WriteGuard.DecideChange(s, f, IsOwner(c));"), "WIRING A: writes use Decide, changes use DecideChange with the real owner flag");
        // safe-r2: every hook and helper in WriteGuardHooks.cs is pinned WHOLE (whitespace-normalised), not by one line: a mutant that
        // turns any hook into a pass-through (S4, S5, S13, S15 of the round-1 check) fails here naming the hook. Regenerated on purpose
        // by the generator script when a hook changes; a change that was not meant fails.
        var pinned = new System.Collections.Generic.HashSet<string>();
        void Pin(string name, string expected)
        {
            pinned.Add(name);
            string got = Member(hooks, name);
            Check(got != null && Norm(got) == expected, "WIRING whole hook " + name + " is exactly as reviewed" + (got != null && Norm(got) != expected ? " (now: " + Norm(got) + ")" : ""));
        }
        // --- GENERATED whole-hook pins (tools: s3-genpins.py regenerates on purpose) ---
        Pin("StateOf", "public static WriteGuardState StateOf(Container c) => c ? states.GetValue(c, _ => new WriteGuardState()) : null;");
        Pin("BuildingOf", "static Container BuildingOf(Inventory inv) => inv != null && owners.TryGetValue(inv, out var c) && c ? c : null;");
        Pin("EnsureMapped", "public static void EnsureMapped(Container c) { var inv = c ? c.GetInventory() : null; if (inv == null) return; bool mapped = owners.TryGetValue(inv, out var mappedTo); var state = HookRules.MapCheck(mapped, mapped && ReferenceEquals(mappedTo, c)); if (state == MapState.Ok) return; owners.Remove(inv); owners.Add(inv, c); var s = StateOf(c); if (s.MapRepaired) return; s.MapRepaired = true; var zdo = Warehouse.Zdo(c); Plugin.Log.LogError($\"Storage Structures: the inventory of {Warehouse.SizeOf(c)} {(zdo != null ? Journal.IdOf(zdo.m_uid.UserID, zdo.m_uid.ID) : \"?\")} was \" + (state == MapState.Missing ? \"never registered with the write guard (its start-up hook did not run)\" : \"replaced after start-up (another mod assigned a new inventory)\") + \"; registered now. Until this moment the guards on adds, removes and moves were off for this building; the save guard was not.\"); }");
        Pin("MinRows", "public static int MinRows(Container c) { var zdo = Warehouse.Zdo(c); int rows = Plugin.Rows(Warehouse.Tier(c)); if (zdo != null) rows = Mathf.Max(rows, zdo.GetInt(Warehouse.RowsKey)); return Mathf.Clamp(rows, 1, Plugin.MaxRows); }");
        Pin("Facts", "public static WriteFacts Facts(Container c) { var inv = c.GetInventory(); var zdo = Warehouse.Zdo(c); return new WriteFacts { Stored = zdo?.GetByteArray(ZDOVars.s_items), MemoryStacks = inv?.NrOfItems() ?? 0, Width = inv?.GetWidth() ?? 0, Height = inv?.GetHeight() ?? 0, ExpectedWidth = Plugin.Width, MinRows = MinRows(c), ItemSet = ItemSetCheck.Status, ItemSetMissing = ItemSetCheck.MissingCount, }; }");
        Pin("IsOwner", "static bool IsOwner(Container c) { var nv = c.GetComponent<ZNetView>(); return nv && nv.IsValid() && nv.IsOwner(); }");
        Pin("Check", "public static WriteVerdict Check(Container c, bool write) { var s = StateOf(c); if (write) EnsureMapped(c); var f = Facts(c); if (write && f.Height < f.MinRows) { try { Warehouse.ApplyRows(c); f = Facts(c); } catch (Exception) { } } WriteGuard.Refresh(s, f.Stored); WriteVerdict v; if (write) v = WriteGuard.Decide(s, f); else v = WriteGuard.DecideChange(s, f, IsOwner(c)); if (v != WriteVerdict.Ok) Report(c, s, v, f, write); return v; }");
        Pin("Report", "static void Report(Container c, WriteGuardState s, WriteVerdict v, WriteFacts f, bool write) { Refused++; double now = Time.time; var zdo = Warehouse.Zdo(c); string id = zdo != null ? Journal.IdOf(zdo.m_uid.UserID, zdo.m_uid.ID) : \"?\"; if (WriteGuard.ShouldWarn(s, v, now)) Plugin.Log.LogWarning($\"Storage Structures: refused to {(write ? \"write the contents of\" : \"change\")} {Warehouse.SizeOf(c)} {id}: {WriteGuard.Reason(v, f, s)}. \" + $\"Nothing was changed; the stored contents stay as they are ({WriteGuard.StacksOf(f.Stored)} stacks).\"); var p = Player.m_localPlayer; if (!p || Reread.Ask(c, s, v)) return; // r2: the open window reads the changed contents again and tells the player if (WriteGuard.ShouldTell(s, now)) p.Message(MessageHud.MessageType.Center, WriteGuard.MessageFor(v)); }");
        Pin("CatchUp", "public static void CatchUp(Container c) { if (!Warehouse.Is(c) || c.IsInUse()) return; try { containerLoad.Invoke(c, null); } catch (Exception e) { Plugin.Log.LogWarning($\"Storage Structures: reading the contents of {c.m_name} before opening failed ({e.GetType().Name}); the write guard keeps it unchanged.\"); } }");
        Pin("MayChange", "public static bool MayChange(Container c) => !Warehouse.Is(c) || Check(c, write: false) == WriteVerdict.Ok;");
        Pin("MayHold", "public static bool MayHold(Container c) { if (!Warehouse.Is(c)) return c && c.GetInventory()?.NrOfItems() > 0; states.TryGetValue(c, out var s); return WriteGuard.MayHold(s, c.GetInventory()?.NrOfItems() ?? 0, ItemSetCheck.Status); }");
        Pin("GuardAwake", "static class GuardAwake { static void Postfix(Container __instance) { if (!Warehouse.Is(__instance) || __instance.GetInventory() == null) return; StateOf(__instance); owners.Remove(__instance.GetInventory()); owners.Add(__instance.GetInventory(), __instance); } }");
        Pin("GuardLoad", "static class GuardLoad { [HarmonyPriority(Priority.First)] static void Prefix(Container __instance, out bool __state) { __state = false; if (Warehouse.Is(__instance)) __state = WriteGuard.LoadStarting(StateOf(__instance)); } [HarmonyPriority(Priority.First)] static void Postfix(Container __instance, bool __result, bool __state) { if (!Warehouse.Is(__instance)) return; EnsureMapped(__instance); WriteGuard.LoadEnded(StateOf(__instance), __result, __state, Warehouse.Zdo(__instance)?.GetByteArray(ZDOVars.s_items), __instance.GetInventory()?.NrOfItems() ?? 0); } static Exception Finalizer(Container __instance, Exception __exception) { if (__exception != null && Warehouse.Is(__instance)) { WriteGuard.LoadFailed(StateOf(__instance)); Plugin.Log.LogError($\"Storage Structures: loading the contents of {__instance.m_name} failed ({__exception.GetType().Name}: {__exception.Message}); it will not be written until a load succeeds.\"); } return __exception; } }");
        Pin("GuardSave", "static class GuardSave { [HarmonyPriority(Priority.First)] static bool Prefix(Container __instance, out bool __state) { __state = !Warehouse.Is(__instance) || Check(__instance, write: true) == WriteVerdict.Ok; return __state; } static void Postfix(Container __instance, bool __state) { if (Warehouse.Is(__instance)) WriteGuard.SaveEnded(StateOf(__instance), __state, Warehouse.Zdo(__instance)?.GetByteArray(ZDOVars.s_items)); } }");
        Pin("AddAllowed", "static bool AddAllowed(Inventory inv) { var c = BuildingOf(inv); return HookRules.ChangeAllowed(c, c ? Check(c, write: false) : WriteVerdict.Ok); }");
        Pin("RemoveAllowed", "static bool RemoveAllowed(Inventory inv) => HookRules.RemoveAllowed(destroying, AddAllowed(inv));");
        Pin("MoveAllowed", "static bool MoveAllowed(Inventory target, Inventory source, bool destroyBypass) => HookRules.MoveAllowed(destroyBypass ? destroying : 0, AddAllowed(target), AddAllowed(source));");
        Pin("GuardAddAt", "static class GuardAddAt { [HarmonyPriority(Priority.First)] static bool Prefix(Inventory __instance, ref bool __result) { if (AddAllowed(__instance)) return true; __result = false; return false; } }");
        Pin("GuardAdd", "static class GuardAdd { [HarmonyPriority(Priority.First)] static bool Prefix(Inventory __instance, ref bool __result) { if (AddAllowed(__instance)) return true; __result = false; return false; } }");
        Pin("GuardAddPos", "static class GuardAddPos { [HarmonyPriority(Priority.First)] static bool Prefix(Inventory __instance, ref bool __result) { if (AddAllowed(__instance)) return true; __result = false; return false; } }");
        Pin("GuardCanAdd", "static class GuardCanAdd { static void Postfix(Inventory __instance, ref bool __result) { var c = BuildingOf(__instance); __result = HookRules.CanAdd(__result, c, c && __result ? WriteGuard.DecideChange(StateOf(c), Facts(c), IsOwner(c)) : WriteVerdict.Ok); } }");
        Pin("GuardRemove", "static class GuardRemove { [HarmonyPriority(Priority.First)] static bool Prefix(Inventory __instance, ref bool __result) { if (RemoveAllowed(__instance)) return true; __result = false; return false; } }");
        Pin("GuardRemoveN", "static class GuardRemoveN { [HarmonyPriority(Priority.First)] static bool Prefix(Inventory __instance, ref bool __result) { if (RemoveAllowed(__instance)) return true; __result = false; return false; } }");
        Pin("GuardRemoveOne", "static class GuardRemoveOne { [HarmonyPriority(Priority.First)] static bool Prefix(Inventory __instance, ref bool __result) { if (RemoveAllowed(__instance)) return true; __result = false; return false; } }");
        Pin("GuardRemoveName", "static class GuardRemoveName { [HarmonyPriority(Priority.First)] static bool Prefix(Inventory __instance) => RemoveAllowed(__instance); }");
        Pin("GuardRemoveIndex", "static class GuardRemoveIndex { [HarmonyPriority(Priority.First)] static bool Prefix(Inventory __instance, ref bool __result) { if (RemoveAllowed(__instance)) return true; __result = false; return false; } }");
        Pin("GuardDestroyed", "static class GuardDestroyed { static void Prefix(Container __instance) { if (Warehouse.Is(__instance)) destroying++; } static Exception Finalizer(Container __instance, Exception __exception) { if (Warehouse.Is(__instance) && destroying > 0) destroying--; return __exception; } }");
        Pin("GuardMoveAll", "static class GuardMoveAll { [HarmonyPriority(Priority.First)] static bool Prefix(Inventory __instance, Inventory fromInventory) => MoveAllowed(__instance, fromInventory, destroyBypass: true); }");
        Pin("GuardMoveItem", "static class GuardMoveItem { [HarmonyPriority(Priority.First)] static bool Prefix(Inventory __instance, Inventory fromInventory) => MoveAllowed(__instance, fromInventory, destroyBypass: false); }");
        Pin("GuardMoveItemAt", "static class GuardMoveItemAt { [HarmonyPriority(Priority.First)] static bool Prefix(Inventory __instance, Inventory fromInventory, ref bool __result) { if (MoveAllowed(__instance, fromInventory, destroyBypass: false)) return true; __result = false; return false; } }");
        Pin("GuardStackAll", "static class GuardStackAll { [HarmonyPriority(Priority.First)] static bool Prefix(Inventory __instance, Inventory fromInventory, ref int __result) { if (MoveAllowed(__instance, fromInventory, destroyBypass: false)) return true; __result = 0; return false; } }");
        Pin("GuardRemoveAll", "static class GuardRemoveAll { [HarmonyPriority(Priority.First)] static bool Prefix(Inventory __instance) => RemoveAllowed(__instance); }");
        Pin("GuardRemoveUnequipped", "static class GuardRemoveUnequipped { [HarmonyPriority(Priority.First)] static bool Prefix(Inventory __instance) => RemoveAllowed(__instance); }");
        Pin("GuardToGrave", "static class GuardToGrave { [HarmonyPriority(Priority.First)] static bool Prefix(Inventory __instance, Inventory original) => MoveAllowed(__instance, original, destroyBypass: false); }");
        Pin("GuardInvLoad", "static class GuardInvLoad { [HarmonyPriority(Priority.First)] static bool Prefix(Inventory __instance) => LoadAllowed(__instance); }");
        Pin("GuardInvLoad2", "static class GuardInvLoad2 { [HarmonyPriority(Priority.First)] static bool Prefix(Inventory __instance) => LoadAllowed(__instance); }");
        Pin("LoadAllowed", "static bool LoadAllowed(Inventory inv) { var c = BuildingOf(inv); if (!c) return true; if (HookRules.LoadAllowed(StateOf(c).InLoad)) return true; Refused++; Plugin.Log.LogWarning($\"Storage Structures: refused to load bytes into the inventory of {Warehouse.SizeOf(c)} outside the game's own container load; the contents in memory and in the world are left as they are.\"); return false; }");
        // --- END GENERATED hook ---
        Check(Member(hooks, "Check")?.Contains("if (write) EnsureMapped(c);") == true && Member(hooks, "GuardLoad")?.Contains("EnsureMapped(__instance);") == true,
            "WIRING S9: the inventory map is self-checked at every load and every write of our building (a missed or replaced registration is logged and repaired)");
        // every [HarmonyPatch] class in the hooks file is pinned above and registered in Plugin.cs (an unregistered hook is a pass-through too)
        int patchClasses = 0, missing = 0; string unpinned = "";
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(hooks, @"\[HarmonyPatch\([^\n]*\)\]\s*static class (\w+)"))
        {
            patchClasses++;
            if (!pinned.Contains(m.Groups[1].Value)) { missing++; unpinned += m.Groups[1].Value + " "; }
            if (!plugin.Contains("\"" + m.Groups[1].Value + "\"")) { missing++; unpinned += m.Groups[1].Value + "(not patched) "; }
        }
        Check(patchClasses >= 22 && missing == 0, $"WIRING every [HarmonyPatch] class in the hooks file ({patchClasses}) is pinned whole and patched in Plugin.cs {unpinned}");
        // safe-r3: EVERY member of the hooks file (every nested static class and every static method at class level, hook or helper) must
        // have a whole-text pin; a helper between a pinned hook and a tested rule is otherwise covered by nothing (the round-2 check's
        // survivor was exactly such a helper). The enumeration is mechanical, so a new member cannot be forgotten.
        {
            var members = Members(hooks);
            string notPinned = "";
            foreach (var n in members) if (!pinned.Contains(n)) notPinned += n + " ";
            Check(members.Count >= 37 && notPinned == "", $"WIRING every member of WriteGuardHooks.cs ({members.Count}) has a whole-text pin{(notPinned != "" ? ": NOT pinned: " + notPinned : "")}");
        }
        int adds = 0; foreach (var n in new[] { "GuardAddAt", "GuardAdd", "GuardAddPos" }) if (hooks.Contains("static class " + n) && plugin.Contains("\"" + n + "\"")) adds++;
        Check(adds == 3, "WIRING A: all three AddItem overloads are guarded and patched");
        // safe-r3: the join-time item-type check's game side, pinned whole member by member (same enumerator), and its key lines
        string isc = Src("ItemSetCheck.cs");
        Check(isc != null, "WIRING J: src/ItemSetCheck.cs exists");
        if (isc != null)
        {
            var pinnedJ = new System.Collections.Generic.HashSet<string>();
            void PinJ(string name, string expected)
            {
                pinnedJ.Add(name);
                string got = Member(isc, name);
                Check(got != null && Norm(got) == expected, "WIRING J whole member " + name + " is exactly as reviewed" + (got != null && Norm(got) != expected ? " (now: " + Norm(got) + ")" : ""));
            }
            // --- GENERATED whole-itemset pins (tools: s3-genpins.py regenerates on purpose) ---
            PinJ("Bind", "public static void Bind(ConfigFile config) { Enabled = config.Bind(Names.CfgGuards, Names.CfgGuardsItemSet, true, new ConfigDescription( \"At join, compare each player's list of item types with the server's; a player whose game lacks item types the server has \" + \"sees every Storage Structures building as read-only (a save from that game would drop those stacks) until the lists match. \" + \"Nobody is kicked. OFF is logged at start. Server-synced and admin-only: the server's value decides on every client.\", null, new ConfigurationManagerAttributes { IsAdminOnly = true })); }");
            PinJ("GameStart", "static class GameStart { static void Postfix() { Reset(); Register(); Start(); } }");
            PinJ("Reset", "static void Reset() { State.Reset(); MissingCount = 0; serverDigest = 0; peerSets.Clear(); running = false; loggedOff = false; toldCentre = false; }");
            PinJ("Register", "public static void Register() { if (ZRoutedRpc.instance == null || ReferenceEquals(registeredOn, ZRoutedRpc.instance)) return; registeredOn = ZRoutedRpc.instance; ZRoutedRpc.instance.Register<long, int, ZPackage>(Names.RpcItemSet, RPC_ItemSet); ZRoutedRpc.instance.Register<long, int, int, int, ZPackage, int>(Names.RpcItemSetReply, RPC_ItemSetReply); }");
            PinJ("Start", "static void Start() { if (running || !Game.instance) return; running = true; if (IsServer && Enabled != null && !Enabled.Value) Plugin.Log.LogInfo(ItemCheck.OffLine(server: true)); if (!IsServer && Enabled != null && !Enabled.Value) Plugin.Log.LogInfo(ItemCheck.OffLine(server: false)); try { Step(); } catch (System.Exception ex) { Plugin.Log.LogWarning(\"Storage Structures: item-type check first step failed: \" + ex.Message); } // a server is clean at once; a client asks now when its peer is ready Game.instance.StartCoroutine(Poll()); }");
            PinJ("IsServer", "static bool IsServer => ZNet.instance && ZNet.instance.IsServer();");
            PinJ("Status", "public static ItemSetStatus Status => State.Status;");
            PinJ("LocalSet", "public static int[] LocalSet() { var db = ObjectDB.instance; if (db == null || db.m_items == null) return new int[0]; var list = new List<int>(db.m_items.Count); foreach (var go in db.m_items) if (go) list.Add(go.name.GetStableHashCode()); return ItemSet.Sorted(list); }");
            PinJ("Poll", "static IEnumerator Poll() { var fast = new WaitForSeconds(1f); var slow = new WaitForSeconds(5f); while (true) { yield return State.Status == ItemSetStatus.Unknown ? fast : slow; if (!ZNet.instance || ZRoutedRpc.instance == null) { running = false; yield break; } try { Step(); } catch (System.Exception ex) { Plugin.Log.LogWarning(\"Storage Structures: item-type check step failed: \" + ex.Message); } } }");
            PinJ("Step", "static void Step() { var set = LocalSet(); long digest = ItemSet.Digest(set); if (IsServer) { ItemCheck.Tick(State, digest, Time.time, true, false, Enabled?.Value ?? true); if (digest != serverDigest && serverDigest != 0 && peerSets.Count > 0) { Plugin.Log.LogInfo($\"Storage Structures: this server's item set changed ({set.Length} types); re-answering {peerSets.Count} peer(s).\"); foreach (var kv in new List<KeyValuePair<long, int[]>>(peerSets)) Answer(kv.Key, ItemSet.Digest(kv.Value), kv.Value, set); } serverDigest = digest; return; } var peer = ZNet.instance.GetServerPeer(); var act = ItemCheck.Tick(State, digest, Time.time, false, peer != null && peer.IsReady(), Enabled?.Value ?? true); if (act == ItemCheckAction.Send && peer != null) { var pkg = new ZPackage(); foreach (var h in set) pkg.Write(h); ZRoutedRpc.instance.InvokeRoutedRPC(peer.m_uid, Names.RpcItemSet, digest, set.Length, pkg); Plugin.Log.LogInfo($\"Storage Structures: item-type check sent to the server: {set.Length} types, digest {digest:x16}.\"); } else if (act == ItemCheckAction.GiveUp) Plugin.Log.LogWarning(ItemCheck.GiveUpWarning); }");
            PinJ("RPC_ItemSet", "static void RPC_ItemSet(long sender, long digest, int count, ZPackage pkg) { if (!IsServer) return; var list = new List<int>(count < 0 ? 0 : count > 4096 ? 4096 : count); for (int i = 0; i < count && pkg.GetPos() < pkg.Size(); i++) list.Add(pkg.ReadInt()); var client = ItemSet.Sorted(list); peerSets[sender] = client; Answer(sender, digest, client, LocalSet()); }");
            PinJ("Answer", "static void Answer(long peer, long digest, int[] client, int[] server) { var d = ItemCheck.ServerVerdict(Enabled?.Value ?? true, server, client); var names = new ZPackage(); int shown = d.Missing.Count < ItemSet.NameLimit ? d.Missing.Count : ItemSet.NameLimit; names.Write(shown); var nameList = new List<string>(shown); for (int i = 0; i < shown; i++) { var go = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(d.Missing[i]) : null; string n = go ? go.name : d.Missing[i].ToString(); nameList.Add(n); names.Write(d.Missing[i]); names.Write(n); } if (ItemCheck.ServerShouldWarn(d.Verdict)) Plugin.Log.LogWarning(ItemCheck.ServerWarning(peer, client.Length, server.Length, nameList, d.Missing.Count, d.Extra.Count)); else if (d.Verdict == ItemSetVerdict.ExtraOnClient) Plugin.Log.LogInfo(ItemCheck.ExtraInfo(true, peer, d.Extra.Count)); else Plugin.Log.LogInfo($\"Storage Structures: item-type check for peer session {peer}: {d.Verdict} ({client.Length} types, server {server.Length}).\"); if (peer == ZDOMan.GetSessionID()) { RPC_ItemSetReply(peer, digest, (int)d.Verdict, server.Length, client.Length, names, d.Extra.Count); return; } ZRoutedRpc.instance.InvokeRoutedRPC(peer, Names.RpcItemSetReply, digest, (int)d.Verdict, server.Length, client.Length, names, d.Extra.Count); }");
            PinJ("RPC_ItemSetReply", "static void RPC_ItemSetReply(long sender, long digest, int verdictCode, int serverCount, int clientCount, ZPackage names, int extra) { var verdict = (ItemSetVerdict)verdictCode; var nameList = new List<string>(); int shown = names.GetPos() < names.Size() ? names.ReadInt() : 0; for (int i = 0; i < shown && names.GetPos() < names.Size(); i++) { names.ReadInt(); nameList.Add(names.ReadString()); } int missing = verdict == ItemSetVerdict.MissingOnClient ? System.Math.Max(shown, serverCount - clientCount + extra) : 0; if (!ItemCheck.Answered(State, digest, verdict)) { Plugin.Log.LogInfo($\"Storage Structures: item-type answer for an older set ignored ({verdict}).\"); return; } MissingCount = missing; switch (verdict) { case ItemSetVerdict.MissingOnClient: Plugin.Log.LogWarning(ItemCheck.ClientWarning(verdict, clientCount, serverCount, nameList, missing, extra)); var p = Player.m_localPlayer; if (p && !toldCentre) { toldCentre = true; p.Message(MessageHud.MessageType.Center, ItemCheck.ClientCentre); } break; case ItemSetVerdict.ExtraOnClient: Plugin.Log.LogInfo(ItemCheck.ExtraInfo(false, 0, extra) + $\" Item-type check clean otherwise ({clientCount} types, server {serverCount}).\"); break; case ItemSetVerdict.Clean: Plugin.Log.LogInfo($\"Storage Structures: item-type check clean: this game and the server know the same {clientCount} item types.\"); toldCentre = false; break; case ItemSetVerdict.Off: if (!loggedOff) { loggedOff = true; Plugin.Log.LogInfo(ItemCheck.OffLine(server: false)); } break; default: Plugin.Log.LogInfo(\"Storage Structures: the server's item set is not final yet; asking again.\"); break; } }");
            // --- END GENERATED itemset ---
            var membersJ = Members(isc); string notPinnedJ = "";
            foreach (var n in membersJ) if (!pinnedJ.Contains(n)) notPinnedJ += n + " ";
            Check(membersJ.Count >= 12 && notPinnedJ == "", $"WIRING J every member of ItemSetCheck.cs ({membersJ.Count}) has a whole-text pin{(notPinnedJ != "" ? ": NOT pinned: " + notPinnedJ : "")}");
            Check(Member(hooks, "Facts")?.Contains("ItemSet = ItemSetCheck.Status, ItemSetMissing = ItemSetCheck.MissingCount,") == true, "WIRING J: the write guard's facts carry the item check's standing (so Decide and DecideChange see it)");
            Check(Member(hooks, "MayHold")?.Contains("WriteGuard.MayHold(s, c.GetInventory()?.NrOfItems() ?? 0, ItemSetCheck.Status)") == true, "WIRING J: removal and damage treat a pending or mismatched client's building as holding");
            Check(isc.Contains("ZRoutedRpc.instance.Register<long, int, ZPackage>(Names.RpcItemSet, RPC_ItemSet);") && isc.Contains("ZRoutedRpc.instance.Register<long, int, int, int, ZPackage, int>(Names.RpcItemSetReply, RPC_ItemSetReply);"),
                "WIRING J: both routed RPCs registered under their frozen names at Game.Start");
            Check(plugin.Contains("typeof(ItemSetCheck), \"GameStart\"") && plugin.Contains("ItemSetCheck.Bind(Config);"), "WIRING J: the check is patched under Part.Guards and its setting bound");
            Check(isc.Contains("foreach (var go in db.m_items) if (go) list.Add(go.name.GetStableHashCode());"), "WIRING J: the set is ObjectDB.m_items by name.GetStableHashCode() (the identity a stored stack carries)");
            Check(isc.Contains("ItemCheck.Tick(State, digest, Time.time, false, peer != null && peer.IsReady(), Enabled?.Value ?? true)"), "WIRING J: the client sends only to a ready server peer (a routed call to a peer not ready is dropped by the game)");
            Check(isc.Contains("if (IsServer && Enabled != null && !Enabled.Value) Plugin.Log.LogInfo(ItemCheck.OffLine(server: true));") && isc.Contains("case ItemSetVerdict.Off: if (!loggedOff) { loggedOff = true; Plugin.Log.LogInfo(ItemCheck.OffLine(server: false)); } break;"),
                "WIRING J: OFF is logged at start on the server and on the client when the server answers Off");
            Check(isc.Contains("if (ItemCheck.ServerShouldWarn(d.Verdict)) Plugin.Log.LogWarning(ItemCheck.ServerWarning(peer, client.Length, server.Length, nameList, d.Missing.Count, d.Extra.Count));")
                && !isc.Contains("m_playerName") && !isc.Contains("GetHostName") && !isc.Contains("Kick") && !isc.Contains("Disconnect"),
                "WIRING J: the server warns with the peer's session number only; no player name, host name, kick or disconnect anywhere in the file");
            Check(isc.Contains("foreach (var kv in new List<KeyValuePair<long, int[]>>(peerSets)) Answer(kv.Key, ItemSet.Digest(kv.Value), kv.Value, set);"), "WIRING J: a server whose own item set changes re-answers every peer it has heard from");
            Check(isc.Contains("yield return State.Status == ItemSetStatus.Unknown ? fast : slow;"), "WIRING J: the poll recomputes the local set (1 s while unanswered, 5 s after): a set that changes later is re-checked");
        }
        Check(hooks.Contains("WriteGuard.LoadFailed(StateOf(__instance));") && hooks.Contains("WriteGuard.LoadEnded(StateOf(__instance), __result, __state,"), "WIRING A: Load success and failure reach the state");
        Check(transfer.Contains("if (!WriteGuardHooks.MayChange(c)) return;"), "WIRING A: Transfer.Batch moves nothing when refused");
        Check(wh.Contains("if (__result && Is(__instance) && WriteGuardHooks.MayHold(__instance))") && tough.Contains("bool holds = inv != null && WriteGuardHooks.MayHold(c);"), "WIRING A: an unloaded building counts as holding for removal and damage");
        Check(backups.Contains("WatchDrop(zdo, bytes);") && backups.Contains("if (!DropGuard.IsDrop(prev.Value, now)) return;") && backups.Contains("if (expected.IsExpected(id, DateTime.UtcNow)) return;"), "WIRING B: every look runs the drop check; only an expected server write is excused");
        Check(backups.Contains("DropGuard.HeldToPrune(Directory.GetFiles(dir, \"*\" + Journal.Extension), id, HeldMax?.Value ?? DropGuard.DefaultHeld)") && backups.Contains("Names.CfgBackupsDropGuard, true,"), "WIRING B: held copies pruned to the setting; the guard defaults on");
        Check(rescue.Split(new[] { "Backups.Expect(" }, StringSplitOptions.None).Length == 3, "WIRING B: restore and evacuate (only) mark their own writes expected");
        Check(backups.Contains("rec.Id, Keep.Value, StacksInFile))"), "WIRING C: the rotation passes stack counts");
        Check(backups.Contains("if (!had) { WatchAcrossRestart(zdo, now); return; }") && backups.Contains("if (pred == null || !DropGuard.IsDrop(pred.Stacks, now) || expected.IsExpected(id, DateTime.UtcNow)) return;"), "WIRING B: a building's first look after start is compared with its copies under the old id");
    }
}
