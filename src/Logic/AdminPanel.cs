// 0.8.0. The storage window's admin panel, pure (no Unity; tests/AdminPanelTests.cs): what the list request and its
// answer look like on the wire (the existing sstruct_RPC_Backups / sstruct_RPC_BackupsReply pair carries them: a filter that
// starts with "panel:" asks for one building's copies in a fixed line format), the order and labels of the copy list, the time
// label in the player's local time, which buttons are enabled, the two confirm boxes and the plain-words translation of every
// server reply the panel can receive. Mock-up (binding for layout, wording and order):
// internal design note mockup-admin/admin-panel.html. The admin decision itself is the SERVER's (Rescue.Admin,
// adminlist.txt, on every RPC); AdminPanel.ShowButton only hides the button on a client Jotunn told is no admin.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace StorageStructures.Logic
{
    public sealed class CopyEntry
    {
        public int Index;        // 0 = newest, the `copy` argument of sstruct_restore / sstruct_spill
        public DateTime Utc;
        public int Stacks;
        public string ShaPrefix = "";
        public bool Held;        // safe-r1 D: a held copy (kept after a sudden drop; rotation never deletes it)
    }

    public sealed class PanelButtons { public bool Restore, Empty; }

    public sealed class ConfirmBox { public string Title, Body, Yes, No; }

    // 0.8.1: what the panel can ask the server for.
    public enum PanelAction { List, Restore, Empty }

    public static class AdminPanel
    {
        public const string Title = "Admin";
        public const string Corner = "admins only";
        public const string AdminButton = "⚒ Admin";
        // 0.8.2 (the author 12/18, mock-up admin-panel-v2.html): two sections. "Backup and restore" in two numbered steps (pick a
        // copy, put it back) and "Empty this building". The Drop button left the panel; sstruct_spill stays a console command.
        public const string RestoreGroup = "Backup and restore";
        public const string ListHeading = "1  Pick a saved copy of this building";
        public const string PutBackHeading = "2  Put it back";
        public const string NowHeading = "Empty this building";
        public const string RestoreLabel = "Restore this copy into the building";
        public const string RestoreHintEmpty = "The building is empty, so nothing is replaced.";
        // The server keeps this promise: Rescue.RPC_Restore saves the current contents (Backups.CopyNow) BEFORE it writes, and
        // refuses the restore when that copy cannot be written (RestoreRules.OverwriteMayProceed).
        public static string RestoreHint(int stacksNow) => stacksNow <= 0 ? RestoreHintEmpty
            : $"Replaces what the building holds now ({StacksLabel(stacksNow)}). Those are saved as a new copy first.";
        public const string EmptyLabel = "Empty into crates outside";
        public const string EmptyHint = "Saves a backup copy first. The building can then be taken down.";
        public const string Ready = "Ready.";
        public const string Newest = "newest";
        public const string NoCopies = "No backup copies of this building yet.";
        public const string Asking = "Asking the server…";

        // ---- the client-side gate: hide the button, nothing more ----
        // The server re-checks adminlist.txt on every RPC (Rescue.Admin); a forged RPC from a non-admin is refused there
        // (RestoreRules.Decide / DecideSpill / EvacuateRules.Decide all start with the Admin fact).
        public static bool ShowButton(bool serverSaysAdmin, bool windowOpen) => serverSaysAdmin && windowOpen;

        // ---- 0.8.1: release the building before asking for a write ----
        // The server refuses Restore and Empty while the building's ZDO says it is in use (Rescue.RPC_Restore TargetInUse,
        // RPC_Evacuate InUse), and the admin pressing the button HAS it in use: the open window keeps Container.SetInUse(true)
        // as the ZDO's owner (UI/WindowHooks.cs). At 0.8.0 both buttons were therefore always refused. The server rule stays as
        // it is (a building open on ANY screen is not written: the open client would keep its old contents in memory, vanilla
        // Container.Load skips while m_inUse, and could save them back over the server's write). Instead the panel closes the
        // building first, the vanilla way, waits ReleaseDelaySeconds for the in-use flag to reach the server, then asks.
        // List writes nothing into the building and is asked with the window open, as before.
        public static bool ReleasesFirst(PanelAction a) => a == PanelAction.Restore || a == PanelAction.Empty;

        // ZDO changes go out in batches every 0.05 s (ZDOMan.SendZDOToPeers2, game code) and a routed RPC goes at once, so the
        // RPC is held back. If the flag still has not arrived the server refuses, nothing is written, and the admin presses again.
        public const float ReleaseDelaySeconds = 1f;
        // How long an answer is still taken as the answer to a released request (a later console reply is the console's alone).
        public const float AnswerWaitSeconds = 15f;

        public static bool SendDue(float now, float releasedAt) => now - releasedAt >= ReleaseDelaySeconds;
        public static bool AnswerStillAwaited(float now, float sentAt) => now - sentAt <= AnswerWaitSeconds;

        // r3: another mod refused the close, so the building is still in use and the server would refuse: nothing is sent, and
        // the panel (still on screen) says why. Null = the screen closed: send.
        public const string NotSent = "Not sent: the inventory screen is still open, so the building is still in use. Close it first.";
        public static string WhyNotSent(bool screenStillUp) => CloseRules.LetGo(screenStillUp) ? null : NotSent;

        public const string ClosedToAsk = "Building closed. Asking the server…";

        // ---- the list request and its answer, on the existing sstruct_backups RPC pair ----
        public const string RequestPrefix = "panel:";
        public const string ReplyMarker = "sstruct_panel";

        public static string ListRequest(string buildingId) => RequestPrefix + buildingId;

        public static bool IsListRequest(string filter, out string buildingId)
        {
            buildingId = null;
            if (filter == null || !filter.StartsWith(RequestPrefix, StringComparison.Ordinal)) return false;
            buildingId = filter.Substring(RequestPrefix.Length);
            return buildingId.Length > 0;
        }

        // Server side: "sstruct_panel <id>" then one line per copy "<index>\t<utcTicks>\t<stacks>\t<sha12>", newest first.
        public static string EncodeList(string buildingId, IEnumerable<CopyEntry> entries)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(ReplyMarker).Append(' ').Append(buildingId);
            foreach (var e in Order(entries))
                sb.Append('\n').Append(e.Index.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(e.Utc.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture))
                  .Append('\t').Append(e.Stacks.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(e.ShaPrefix ?? "")
                  .Append(e.Held ? "\theld" : "");
            return sb.ToString();
        }

        public static bool IsListReply(string text) => text != null && text.StartsWith(ReplyMarker + " ", StringComparison.Ordinal);

        // Client side: null when the text is not a list reply; unreadable lines are skipped; the result is newest first.
        public static List<CopyEntry> ParseList(string text, out string buildingId)
        {
            buildingId = null;
            if (!IsListReply(text)) return null;
            var lines = text.Split('\n');
            buildingId = lines[0].Substring(ReplyMarker.Length + 1).Trim();
            var list = new List<CopyEntry>();
            for (int i = 1; i < lines.Length; i++)
            {
                var p = lines[i].Split('\t');
                if (p.Length < 3) continue;
                if (!int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx)) continue;
                if (!long.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks) || ticks < 0 || ticks > DateTime.MaxValue.Ticks) continue;
                if (!int.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int stacks)) continue;
                list.Add(new CopyEntry { Index = idx, Utc = new DateTime(ticks, DateTimeKind.Utc), Stacks = stacks, ShaPrefix = p.Length > 3 ? p[3] : "", Held = p.Length > 4 && p[4] == Held });
            }
            return Order(list);
        }

        // Newest first; the index the commands use is the position in this order (0 = newest).
        public static List<CopyEntry> Order(IEnumerable<CopyEntry> entries)
        {
            var list = new List<CopyEntry>(entries);
            list.Sort((a, b) => b.Utc.CompareTo(a.Utc));
            return list;
        }

        // ---- labels ----
        // "Today 11:18", "Yesterday 20:05", else "Dec 15 09:41"; both arguments in the SAME (local) clock, hours without a leading zero.
        public static string WhenLabel(DateTime local, DateTime nowLocal)
        {
            string t = local.ToString("H:mm", CultureInfo.InvariantCulture);
            if (local.Date == nowLocal.Date) return "Today " + t;
            if (local.Date == nowLocal.Date.AddDays(-1)) return "Yesterday " + t;
            return local.ToString("MMM d", CultureInfo.InvariantCulture) + " " + t;
        }

        public static string StacksLabel(int stacks) => stacks == 1 ? "1 stack" : stacks.ToString("N0", CultureInfo.InvariantCulture) + " stacks";
        public static string Tag(int index) => index == 0 ? Newest : "";
        // safe-r1 D: a held copy is tagged "held" (and "newest, held" when it is also the newest).
        public const string Held = "held";
        public const string HeldNote = "A held copy was kept because the building lost most of its stacks at once; it is never deleted by rotation.";
        public static string Tag(CopyEntry e, int index) => e != null && e.Held ? (index == 0 ? Newest + ", " + Held : Held) : Tag(index);
        public static string SelectedLine(CopyEntry e, DateTime nowLocal, TimeSpan utcOffset)
            => e == null ? "No copy selected." : $"Selected: {WhenLabel(e.Utc + utcOffset, nowLocal)}, {StacksLabel(e.Stacks)}";

        // ---- which buttons may be pressed ----
        // Restore needs a selected copy. 0.8.2: it no longer needs the building empty; a building that holds items is restored
        // over after the overwrite warning (ConfirmRestore) and RestoreOverwrites decides what the panel asks the server for.
        // Empty needs something to move. Nothing while a request is out.
        public static PanelButtons Buttons(bool hasSelection, int stacksNow, bool busy)
            => new PanelButtons { Restore = !busy && hasSelection, Empty = !busy && stacksNow > 0 };

        // The `force` argument of the restore RPC as the panel sends it: only when the admin was shown the overwrite warning,
        // i.e. the building held items when the box was drawn. An empty building is asked without it, so if items arrive between
        // the box and the send the server refuses (TargetNotEmpty) instead of overwriting something the admin was never warned of.
        // The panel restores a building's OWN copies only (the id sent is the open building's), so the other force-only rule
        // (SourceStillHolds: a copy of ANOTHER building that still holds items) can never be the one waived here.
        public static bool RestoreOverwrites(int stacksWhenAsked) => stacksWhenAsked > 0;

        // ---- confirm boxes (wording from the mock-up) ----
        public static ConfirmBox ConfirmEmpty(string buildingName, int stacks) => new ConfirmBox
        {
            Title = "Empty this building?",
            Body = $"All {StacksLabel(stacks)} in {buildingName} move into crates in front of its door. A backup copy is saved first.",
            Yes = "Empty into crates", No = "Cancel",
        };

        // 0.8.2: two wordings. A building that holds items gets the overwrite warning with both counts; an empty one is asked plainly.
        public static ConfirmBox ConfirmRestore(string buildingName, int stacksNow, CopyEntry e, DateTime nowLocal, TimeSpan utcOffset)
        {
            string when = WhenLabel(e.Utc + utcOffset, nowLocal);
            if (RestoreOverwrites(stacksNow)) return new ConfirmBox
            {
                Title = "Replace this building's contents?",
                Body = $"The {StacksLabel(stacksNow)} now in {buildingName} will be REPLACED by the {StacksLabel(e.Stacks)} saved {when}. "
                     + "What is in the building now is saved as a new backup copy first.",
                Yes = "Replace contents", No = "Cancel",
            };
            return new ConfirmBox
            {
                Title = "Restore this copy?",
                Body = $"The {StacksLabel(e.Stacks)} saved {when} go into {buildingName}, which is empty.",
                Yes = "Restore", No = "Cancel",
            };
        }

        // ---- the server's reply, in plain words for the panel's bottom line (no ids, no "see log") ----
        static readonly Regex RestoreOk = new Regex(@"^sstruct_restore: restored[^:]*: (\d+) stacks", RegexOptions.CultureInvariant);
        static readonly Regex SpillOk = new Regex(@"^sstruct_spill: (\d+) stacks .* placed in (\d+) crate", RegexOptions.CultureInvariant);
        static readonly Regex SpillRefused = new Regex(@"^sstruct_spill: refused: (.*)$", RegexOptions.CultureInvariant);
        static readonly Regex EvacOk = new Regex(@"(\d+) stacks -> (\d+) crate\(s\) outside, in front of its door \(([^)]*)\)", RegexOptions.CultureInvariant);
        static readonly Regex Rows = new Regex(@"The copy needs \d+ rows; this building's size shows at most \d+\. Restore into a bigger size\.", RegexOptions.CultureInvariant);

        public static string Plain(string reply)
        {
            if (string.IsNullOrEmpty(reply)) return "No answer from the server.";
            string first = reply.Split('\n')[0];
            if (reply.Contains("Only a server admin")) return "Only a server admin may do this.";
            // restore
            var m = RestoreOk.Match(first);
            if (m.Success) return $"Restored {StacksLabel(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture))} into this building."
                + (first.Contains(RestoreRules.SavedFirstMark) ? " What it held before is saved as a new copy." : "");
            if (first.Contains(RestoreRules.PreCopyFailedMark)) return "What the building holds could not be saved first, so nothing was changed (the server log names the error).";
            if (first.Contains("No backup copy")) return "That copy is no longer in the server's backup folder.";
            if (first.Contains("cannot be read")) return "That copy cannot be read; nothing was changed.";
            if (first.Contains("SHA-256")) return "That copy is damaged; nothing was changed.";
            if (first.Contains("Close the building first")) return "Close the building on the other player's screen first.";
            if (first.Contains("Restore only into an EMPTY building")) return "This building still holds items; restore only into an empty building.";
            if (first.Contains("would duplicate items")) return "The building this copy came from still holds its items; restoring here would duplicate them.";
            if (first.Contains("newer mod version")) return "This building was saved by a newer mod version; it was not touched.";
            var r = Rows.Match(first);
            if (r.Success) return r.Value;
            if (first.Contains("not a Storage Structures building") || first.Contains("Look at one of our buildings")) return "This is not one of our buildings.";
            // spill
            m = SpillOk.Match(first);
            if (m.Success) return $"Dropped {StacksLabel(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture))} into {Crates(m.Groups[2].Value)} at your feet. The copy stays in the list.";
            m = SpillRefused.Match(first);
            if (m.Success) return "Could not drop the crates: " + m.Groups[1].Value;
            // evacuate (one building: the first line is the building's own line)
            m = EvacOk.Match(first);
            if (m.Success)
            {
                string moved = $"moved {StacksLabel(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture))} into {Crates(m.Groups[2].Value)} in front of the door.";
                return (m.Groups[3].Value.StartsWith("an identical", StringComparison.Ordinal) ? "A copy already existed; " : "Saved a copy, ") + moved;
            }
            if (first.Contains("already empty")) return "This building is already empty.";
            if (first.Contains("in use, skipped")) return "Close the building on the other player's screen first.";
            if (first.Contains("no backup copy could be written")) return "No backup copy could be written, so nothing was moved (the server log names the error).";
            if (first.Contains("untouched")) return "The crates could not be made; nothing was moved.";
            if (first.Contains("not one of our buildings")) return "This is not one of our buildings.";
            // anything else: the first line without a command prefix
            int colon = first.IndexOf(": ", StringComparison.Ordinal);
            return first.StartsWith("sstruct_", StringComparison.Ordinal) && colon > 0 ? first.Substring(colon + 2) : first;
        }

        static string Crates(string n) => n == "1" ? "1 crate" : n + " crates";
    }
}
