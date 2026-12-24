// r2, part B, game side (rule: Logic/RereadRules.cs). A change of a building was refused because the stored contents are no
// longer the ones this game loaded, while our window has the building in use: read them again through the game's own Container.Load,
// so every hook on it runs (WriteGuardHooks.GuardLoad sets Known, rows, data version). Memory is replaced by what is stored; nothing
// from memory is written: no SetInUse (it writes the record and plays the lid), no Save (Container.Load holds m_loading).
using System;
using HarmonyLib;
using StorageStructures.Logic;
using UnityEngine;

namespace StorageStructures
{
    public static class Reread
    {
        // In a class of their own: a missing game field then fails here, never inside the write guard that calls Ask.
        static class Fields
        {
            public static readonly AccessTools.FieldRef<Container, bool> InUse = AccessTools.FieldRefAccess<Container, bool>("m_inUse");
            public static readonly AccessTools.FieldRef<Container, uint> LastRevision = AccessTools.FieldRefAccess<Container, uint>("m_lastRevision");
            public static readonly System.Reflection.MethodInfo Load = AccessTools.Method(typeof(Container), "Load");
        }

        // From the guard, at a refusal: true = the window will read again and tell the player.
        public static bool Ask(Container c, WriteGuardState s, WriteVerdict v)
        {
            try
            {
                if (!RereadRules.Deferred(v, c.IsOwner(), UI.WarehouseWindow.Serves(c))) return false;
                s.RereadFor = v;
                return true;
            }
            catch (Exception) { return false; }
        }

        // Every frame of the open window. Returns the sentence told to the player, for the window's own status line; null = none.
        public static string Pump(Container c)
        {
            var s = WriteGuardHooks.StateOf(c);
            if (s == null || s.RereadFor == WriteVerdict.Ok) return null;
            try { return Run(c, s, Time.unscaledTime); }
            catch (Exception e)
            {
                s.RereadFor = WriteVerdict.Ok;
                Plugin.Log.LogWarning($"Storage Structures: reading the changed contents of {Id(c)} again failed ({e.GetType().Name}: {e.Message}); nothing was written.");
                return Tell(s, WriteVerdict.Stale, false);
            }
        }

        static string Run(Container c, WriteGuardState s, double now)
        {
            var look = RereadRules.Look(now - s.LastReread, now - s.LastCompared);   // before the costly facts
            if (look == RereadLook.Wait) return null;
            var cause = s.RereadFor;
            if (look == RereadLook.Repeat) { s.RereadFor = WriteVerdict.Ok; return Tell(s, cause, false); }
            var w = WriteGuardHooks.Facts(c);
            var v = WriteGuard.Decide(s, w);
            bool compare = RereadRules.Recovers(v), readable = compare && RereadRules.Readable(w.Stored);   // any other verdict needs no comparison
            if (compare) s.LastCompared = now;
            var act = RereadRules.Decide(new RereadFacts
            {
                Verdict = v, Owner = c.IsOwner(), WindowOpen = UI.WarehouseWindow.Serves(c), MidChange = Dev.Loading(c),
                Readable = readable, Unsaved = readable && RereadRules.HasUnsaved(s.Known, w.Stored, Memory(c)), SinceLast = now - s.LastReread,
            });
            if (act == RereadAct.Later) return null;
            s.RereadFor = WriteVerdict.Ok;
            if (act == RereadAct.None) return v == WriteVerdict.Ok ? Tell(s, cause, true) : Tell(s, v, false);   // read meanwhile, or refused for another reason now
            if (act == RereadAct.TellOnly)
            {
                if (RereadRules.ShouldNote(s, now))
                    Plugin.Log.LogInfo($"Storage Structures: the changed contents of {Id(c)} were not read again ({v}): they cannot be read here, or this game holds a change that was never stored.");
                return Tell(s, v, false);
            }
            s.LastReread = now;
            int before = w.MemoryStacks;
            Load(c);
            bool ok = RereadRules.ShownAgain(s.Loaded && WriteGuard.SameBytes(s.Known, w.Stored), s.Partial);
            Plugin.Log.LogInfo($"Storage Structures: contents of {Id(c)} read again, they had changed while its window was open ({v}): {before} stacks before, {c.GetInventory().NrOfItems()} after{(ok ? "" : "; NOT complete")}. Nothing was written.");
            return Tell(s, RereadRules.VerdictAfterLoad(v, s.Partial), ok, always: s.Partial);   // the read-only sentence is not held back by the 5 s limit: no second re-read follows it
        }

        // The game's own load. It returns at once while the container is in use or its revision was already seen, so both private
        // fields are set for the length of the call. A load that did not happen leaves the revision unseen: the next look tries again.
        static void Load(Container c)
        {
            uint unseen = unchecked(Warehouse.Zdo(c).DataRevision - 1);
            bool was = Fields.InUse(c), done = false;
            Fields.InUse(c) = false;
            Fields.LastRevision(c) = unseen;
            try { done = (bool)Fields.Load.Invoke(c, null); }
            finally
            {
                Fields.InUse(c) = was;
                if (!done) { Fields.LastRevision(c) = unseen; Dev.Loading(c) = false; }
            }
        }

        // The building's list as the game would write it. Read only.
        static byte[] Memory(Container c)
        {
            var pkg = new ZPackage();
            c.GetInventory().Save(pkg);
            return pkg.GetArray();
        }

        static string Tell(WriteGuardState s, WriteVerdict v, bool shownAgain, bool always = false)
        {
            var p = Player.m_localPlayer;
            string text = WriteGuard.MessageFor(v, shownAgain);
            if (p && (WriteGuard.ShouldTell(s, Time.time) || shownAgain || always)) p.Message(MessageHud.MessageType.Center, text);
            return text;
        }

        static string Id(Container c)
        {
            var zdo = Warehouse.Zdo(c);
            return $"{Warehouse.SizeOf(c)} {(zdo != null ? Journal.IdOf(zdo.m_uid.UserID, zdo.m_uid.ID) : "?")}";
        }

        // The window closed: a refusal it had not answered yet is over.
        public static void Closed(Container c)
        {
            var s = WriteGuardHooks.StateOf(c);
            if (s != null) s.RereadFor = WriteVerdict.Ok;
            DropUse(c);
        }

        // A building this game no longer owns: take our own in-use mark off (nothing is written).
        public static void DropUse(Container c)
        {
            if (!c) return;
            try { if (RereadRules.DropUse(c.IsOwner(), c.IsInUse())) Fields.InUse(c) = false; }
            catch (Exception e) { Plugin.Log.LogWarning($"Storage Structures: the in-use mark could not be cleared ({e.GetType().Name})."); }
        }
    }
}
