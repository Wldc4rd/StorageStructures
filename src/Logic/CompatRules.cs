// 0.5.0 task A: the decisions of Compat/SeneaL.cs as plain C# (checked in tests/).
namespace StorageStructures.Logic
{
    public static class CompatRules
    {
        // Open one of our buildings without the game's container slot (so SeneaL UI draws no chest panel)? Only for a granted open
        // of OUR building, on a client with a local player, with SeneaL UI loaded and the setting on. Everything else: vanilla.
        public static bool Detach(bool granted, bool ours, bool hasPlayer, bool uiLoaded, bool setting)
            => granted && ours && hasPlayer && uiLoaded && setting;

        // Round 19: SeneaL UI's chest preview skips our buildings (Compat/SeneaLPreview.cs). Only ours, only while the hook is in place and
        // healthy, and not when the player asked for the preview. Everything else: SeneaL UI's own answer.
        public static bool SkipPreview(PreviewHook hook, bool ours, bool settingOn) => hook == PreviewHook.Bound && ours && !settingOn;

        // No SeneaL UI: nothing is done and nothing is said. SeneaL UI with another method than the one read: a failure (one warning).
        public static PreviewHook HookFor(bool uiLoaded, bool targetFound)
            => !uiLoaded ? PreviewHook.Absent : targetFound ? PreviewHook.Bound : PreviewHook.Failed;

        // The method we stand in front of, by name AND shape: static bool Previewable(Container). Types are compared by name, so tests/ can
        // ask the same question of a DLL that is only read. Null: `why` says what is not there.
        public const string PreviewType = "SeneaLUI.Hud.HoverView", PreviewMethod = "Previewable";
        public static System.Reflection.MethodInfo PreviewTarget(System.Type hoverView, out string why)
        {
            why = null;
            if (hoverView == null) { why = "type " + PreviewType + " not found"; return null; }
            foreach (var m in hoverView.GetMethods(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
            {
                if (m.Name != PreviewMethod || m.ReturnType.FullName != "System.Boolean") continue;
                var p = m.GetParameters();
                if (p.Length == 1 && p[0].ParameterType.FullName == "Container") return m;
            }
            why = "static bool " + PreviewMethod + "(Container) not found in " + PreviewType;
            return null;
        }

        public static string PreviewWarning(string why)
            => "SeneaL UI: its chest preview could not be told to skip our storage buildings (" + why + "). It is shown as SeneaL UI does; with a large building "
               + "the game may stutter while you look at it. SeneaL UI's own setting ChestPreview = false avoids that. Nothing else is affected.";

        // a Move-modifier click (Ctrl+click) on the player's grid. The game moves the stack into the container in its slot, or
        // DROPS IT ON THE GROUND when that slot is empty (InventoryGui.OnSelectedItem). Ruling: with a building of ours open the click
        // deposits or does nothing, never the ground drop. So it is OURS (never Vanilla) while a detached building is held, while our
        // window shows, or for OpenWatch.Window seconds after an open of one of our buildings was asked for or granted. A real
        // container in the game's slot, and an inventory opened with none of the above, stay the game's business.
        public static CtrlVerdict DecideCtrlClick(CtrlFacts f)
        {
            if (!f.Move || !f.PlayerGrid) return new CtrlVerdict(CtrlAct.Vanilla);
            // A question about a stack is on the screen: nothing is stored or moved until it is answered, also with our building in the game's own slot.
            if (f.DeleteBox && (f.SlotOurs || !f.SlotHolds && (f.DetachedHeld || f.WindowShowing || f.OpenRecent))) return Keep(CtrlKeep.DeleteAsked);
            if (f.SlotHolds) return new CtrlVerdict(CtrlAct.Vanilla);
            if (!f.DetachedHeld && !f.WindowShowing && !f.OpenRecent) return new CtrlVerdict(CtrlAct.Vanilla);
            if (f.DragShown) return Keep(CtrlKeep.StackInHand);
            if (f.DragRemembered) return Keep(CtrlKeep.HandNotCleared);
            if (!f.HasItem) return Keep(CtrlKeep.EmptyCell);
            if (!f.DetachedHeld) return Keep(f.OpenPending ? CtrlKeep.StillOpening : CtrlKeep.NoBuilding);
            if (!f.Owner) return Keep(CtrlKeep.NotOwner);
            if (f.Equipped) return Keep(CtrlKeep.Equipped);
            if (f.Quest) return Keep(CtrlKeep.Quest);
            if (!f.InBag) return Keep(CtrlKeep.NotInBag);
            return new CtrlVerdict(CtrlAct.Deposit);
        }

        // r4: the game asks "is Ctrl down" in the frame that HANDLES the click. Let go before that frame, the click arrives as a
        // plain one (Select) and lifts the stack. So a plain click on a stack in the player's grid counts as a Ctrl-click when a building
        // window of ours is open or opening and Ctrl was down at most this long ago. The price: a plain click this soon after a
        // Ctrl-click stores instead of lifting. Shift (Split), another grid, an empty cell, another mod's container in the game's slot,
        // and a click another mod has already refused (the game's method will not run, so nothing lifts) stay as they are.
        // SeneaL UI's "Delete the item?" box (its TrashView, 1.2.10): a plain object under the inventory screen, switched on when the box opens and off when it
        // has faded out (its Dialog.Show and Tick). It is found by this path, without a call or a patch into SeneaL UI; another version that names it
        // otherwise = never found = as before.
        public const string DeleteBoxPath = "SeneaLUI_Dialogs/trash";
        // Our window steps aside (not drawn, no clicks, no keys, not closed) while a box of the inventory screen is up: it stands in front of them.
        public static bool StepAside(bool splitBox, bool deleteBox) => splitBox || deleteBox;

        public const double LateCtrlSeconds = 0.3;
        public static bool LateCtrl(CtrlFacts f, double ctrlAgo)
            => f.Select && !f.Move && f.PlayerGrid && f.HasItem && !f.Refused
               && (!f.SlotHolds || f.SlotOurs) && (f.DetachedHeld || f.SlotOurs || f.WindowShowing || f.OpenRecent)
               && ctrlAgo <= LateCtrlSeconds;

        // Our own code failed at a click: may the game's method run? A Ctrl-click only with a container in the game's slot (it moves the
        // stack there; with none it would drop it). A plain click only with no window of ours about: it might be a late Ctrl-click.
        public static bool GameAfterError(bool plain, bool slotFilled, bool oursUp) => plain ? !oursUp : slotFilled;

        // The log's words for such a click. `held`: the key reads as down although the click came as a plain one.
        public static string LateNote(bool held, double ctrlAgo)
            => held ? "taken as a Ctrl-click: the click came as a plain one with Ctrl down"
                    : "taken as a Ctrl-click with Ctrl already up, last down " + (ctrlAgo * 1000).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " ms ago";

        // The dev log's line for one click judged with a window of ours about: how it came, the gap, by which clock, and what became of it.
        public static string TimingLine(bool plain, bool held, double ago, double seen, double frame, string branch)
            => "Ctrl-click timing: came as a " + (plain ? "plain click" : "Ctrl-click") + "; Ctrl " + (held ? "reads down" : double.IsInfinity(ago) ? "never seen down" : "last down " + Ms(ago) + " ms ago (" + Ms(seen) + " by frame starts)")
               + "; this frame " + Ms(frame) + " ms, clock unscaledTime; limit " + Ms(LateCtrlSeconds) + " ms; " + branch + ".";
        static string Ms(double s) => (s * 1000).ToString("0", System.Globalization.CultureInfo.InvariantCulture);
        public static string Branch(CtrlVerdict v)
            => v.Act == CtrlAct.Deposit ? "taken as a Ctrl-click: to be stored" : v.Act == CtrlAct.Nothing ? "taken as a Ctrl-click: kept (" + KeepReason(v.Why) + ")" : "left to the game";
        public const string PlainBranch = "a plain click: left to the game, which lifts the stack";

        public const string AgainNote = "the same click, passed on a second time by another mod; the first time it was kept";

        static CtrlVerdict Keep(CtrlKeep why) => new CtrlVerdict(CtrlAct.Nothing, why);

        // Is a click left to the game one that can end on the ground (so it is worth a log line)? An empty cell with no drag does nothing.
        public static bool MayDrop(CtrlFacts f, CtrlVerdict v)
            => v.Act == CtrlAct.Vanilla && f.Move && f.PlayerGrid && !f.SlotHolds && (f.HasItem || f.DragShown || f.DragRemembered);

        // The log's words for a click that was kept.
        public static string KeepReason(CtrlKeep why)
        {
            switch (why)
            {
                case CtrlKeep.DeleteAsked: return "the delete box is open";
                case CtrlKeep.StackInHand: return "a stack is in hand";
                case CtrlKeep.HandNotCleared: return "the game still remembers a stack in hand, though none is shown";
                case CtrlKeep.EmptyCell: return "the clicked cell is empty";
                case CtrlKeep.StillOpening: return "the building is still opening";
                case CtrlKeep.NoBuilding: return "no building is held open, although one was a moment ago";
                case CtrlKeep.NotOwner: return "this client does not own the building yet";
                case CtrlKeep.Equipped: return "the item is equipped";
                case CtrlKeep.Quest: return "it is a quest item";
                case CtrlKeep.NotInBag: return "the item is no longer in the bag";
                default: return "";
            }
        }

        // What the player reads (centre message); null = nothing to say (an empty cell, or an item that already left the bag).
        public static string KeepMessage(CtrlKeep why)
        {
            switch (why)
            {
                case CtrlKeep.DeleteAsked: return "Not stored: answer the delete box first.";
                case CtrlKeep.StackInHand:
                case CtrlKeep.HandNotCleared: return "Not stored: a stack is in your hand.";
                case CtrlKeep.StillOpening:
                case CtrlKeep.NotOwner: return "Not stored: the building is still opening. Try again.";
                case CtrlKeep.NoBuilding: return "Not stored: no building is open.";
                case CtrlKeep.Equipped:
                case CtrlKeep.Quest: return CannotStore;
                default: return null;
            }
        }

        // r4: our window's bottom line after a Ctrl-click. Kept: the same sentence as in the centre of the screen. Stored: a
        // "Not stored" left there by an earlier Ctrl-click would now be false, so it goes. Any other line stays.
        public static string LineAfterClick(string line, string kept, bool stored)
            => kept ?? (stored && IsKeepMessage(line) ? "" : line);

        static bool IsKeepMessage(string line)
        {
            foreach (CtrlKeep k in System.Enum.GetValues(typeof(CtrlKeep)))
                if (line != null && line == KeepMessage(k)) return true;
            return false;
        }

        // The window's own line for a held stack that may not be stored (WarehouseWindow.StoreHeld, unchanged text).
        public const string CannotStore = "Cannot store it (equipped, a quest item, or the building is full).";
    }

    public enum PreviewHook { NotTried, Absent, Bound, Failed }

    public enum CtrlAct { Vanilla, Deposit, Nothing }

    public enum CtrlKeep { None, StackInHand, HandNotCleared, EmptyCell, StillOpening, NoBuilding, NotOwner, Equipped, Quest, NotInBag, DeleteAsked }

    public readonly struct CtrlVerdict
    {
        public readonly CtrlAct Act;
        public readonly CtrlKeep Why;
        public CtrlVerdict(CtrlAct act, CtrlKeep why = CtrlKeep.None) { Act = act; Why = why; }
    }

    public struct CtrlFacts
    {
        public bool Move, PlayerGrid;           // the click: Move modifier, on the player's own grid
        public bool Select, Refused;            // a plain click; another mod's prefix has already refused it
        public bool SlotOurs;                   // the container in the game's slot is one of our buildings (no SeneaL UI)
        public bool SlotHolds;                  // the game's container slot holds a container (other than the detached building itself)
        public bool DetachedHeld, WindowShowing; // SeneaL mode: we hold the building; our window is on screen
        public bool OpenRecent, OpenPending;    // OpenWatch: asked or granted within the window; asked and not answered yet
        public bool DragShown, DragRemembered;  // the game's m_dragGo (what the game itself tests) and m_dragItem
        public bool HasItem, Owner, Equipped, Quest, InBag;
        public bool DeleteBox;                  // SeneaL UI's "Delete the item?" box is up
    }

    // When an open of one of our buildings was asked for (the E press) and answered. `building` is compared by reference only.
    public sealed class OpenWatch
    {
        public const double Window = 10.0;      // seconds
        const double Never = double.NegativeInfinity;
        object asked;
        bool pending;
        double askedAt = Never, grantedAt = Never;                              // cleared when the screen is hidden
        double lastAsked = Never, lastGranted = Never, lastHidden = Never;      // never cleared: for the log only

        public void Asked(object building, double now) { asked = building; pending = true; askedAt = lastAsked = now; }

        public void Answered(object building, bool granted, double now)
        {
            if (ReferenceEquals(asked, building)) pending = false;
            if (granted) grantedAt = lastGranted = now;
        }

        // The screen really closed. A request still under way stays: its answer will open the screen again.
        public void ScreenHidden(double now)
        {
            lastHidden = now;
            grantedAt = Never;
            if (!pending) askedAt = Never;
        }

        public bool Recent(double now) => now - askedAt <= Window || now - grantedAt <= Window;
        public bool Pending(double now) => pending && now - askedAt <= Window;

        public string Describe(double now) => $"last open asked {Ago(lastAsked, now)}, last granted {Ago(lastGranted, now)}, screen last closed {Ago(lastHidden, now)}";
        static string Ago(double t, double now) => double.IsNegativeInfinity(t) ? "never" : (now - t).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s ago";
    }

    // When was Ctrl last down? Looked at once a frame while a building window of ours is open or opening, and again at the click itself.
    // A key that went down or up in this frame was down for a part of it, so it counts as down now: in a slow frame the press, the
    // click and the release all arrive together, and the key already reads as up.
    // We only see whole frames: a click handled in this frame was made at any moment since the last one, and a key first seen up in a frame was let go
    // at any moment since the look before. Counted from frame start to frame start, one long frame made 100 ms read as 250 and more, and the stack was
    // lifted. So the frame's own length (`frame`, seconds) is taken off: what is left is the time that surely passed between the two.
    public sealed class CtrlWatch
    {
        double lastDown = double.NegativeInfinity, looked = double.NegativeInfinity;
        public bool Held { get; private set; }             // as the key read at the last look
        public void See(bool held, bool wentDown, bool wentUp, double now, double frame)
        {
            bool wasHeld = Held && now - looked <= frame + 0.001;   // held at the look of the frame before: it was let go inside this one
            Held = held; looked = now;
            if (held || wentDown || wentUp || wasHeld) lastDown = now;
        }
        public double Ago(double now, double frame) => System.Math.Max(0.0, now - frame - lastDown);   // seconds that surely passed; infinite = never seen down
        public double Seen(double now) => now - lastDown;                                              // by the frames' starts alone: for the log
    }

    // One click that reaches us twice. SeneaL UI (ShiftSelect on) refuses a Ctrl-click on a stack at the press and passes the same click on
    // when the button is let go, within 0.22 s (Selection.Intercept, TickPending, 1.2.10); our prefix runs both times. So: the same stack,
    // refused by another mod the first time and not the second, a moment later. A real second click is refused at its press again, and
    // with ShiftSelect off no click is refused, so neither is taken for a repeat.
    public sealed class RepeatWatch
    {
        public const double Seconds = 0.3;
        object refusedStack;
        double at = double.NegativeInfinity;

        public bool Again(object stack, bool move, bool refused, double now)
        {
            bool again = move && !refused && stack != null && ReferenceEquals(stack, refusedStack) && now - at <= Seconds;
            refusedStack = move && refused ? stack : null;
            at = now;
            return again;
        }
    }

    // At most one log line per `seconds`.
    public sealed class LogEvery
    {
        readonly double seconds;
        double last = double.NegativeInfinity;
        public LogEvery(double seconds) { this.seconds = seconds; }
        public bool Due(double now) { if (now - last < seconds) return false; last = now; return true; }
    }
}
