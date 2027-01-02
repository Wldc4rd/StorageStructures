// 0.4.0 task A. Pure pieces of the four window fixes (no Unity), checked in tests/LogicTests.cs.
namespace StorageStructures.Logic
{
    public static class SmallRules
    {
        public const string VanillaCantRemove = "$msg_cantremovenow";
        public const string OurNotEmpty = "$sstruct_msg_notempty";

        // Player.RemovePiece (CLIENT assembly) shows "$msg_cantremovenow" through Player.Message when Piece.CanBeRemoved() is false.
        // We swap only that exact message, only while RemovePiece is running, and only when the piece it refused was one of ours.
        public static string RemoveMessage(string msg, bool insideRemovePiece, bool refusedOurs)
            => insideRemovePiece && refusedOurs && msg == VanillaCantRemove ? OurNotEmpty : msg;

        // Container.GetHoverText (CLIENT assembly) without " $msg_stackall_hover": hold-to-stack is not offered on our buildings.
        // `notShown` = the kinds inside that are not drawn (ShelfPresenter.NotShown, the log line's number): one line more, only above 0.
        public static string HoverText(string name, bool empty, int notShown = 0)
            => (empty ? name + " ( $piece_container_empty )" : name) + "\n[<color=yellow><b>$KEY_Use</b></color>] $piece_container_open" + NotShownLine(notShown);
        public const string KindsNotShown = "$sstruct_kinds_notshown", KindNotShown = "$sstruct_kind_notshown";
        public static string NotShownLine(int n) => n <= 0 ? "" : "\n" + n.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + (n == 1 ? KindNotShown : KindsNotShown);

        // A left click on a row with Ctrl held takes that row's whole stack (the "All" button: OnTakeAt(index, 0)). -1 = do nothing.
        public static int RowClickTake(bool leftButton, bool ctrlHeld) => leftButton && ctrlHeld ? 0 : -1;

        // Button labels: short text on the button, full text in the status line on hover. Never cut: the button text also
        // best-fits down to LabelMinFont.
        public const int LabelMinFont = 10, LabelMaxFont = 16;
        public const string DepositKindsShort = "Deposit stored kinds";
        public const string DepositKindsFull = "Deposit all of the kinds already stored here";
        public const string DepositAllShort = "Deposit all*";
        public const string DepositAllFull = "Deposit all, keeping the hotbar, equipped items and pinned kinds";

        // "Upgrade to 240 stacks: 60 Corewood, 30 Fine wood, 10 Bronze; needs Forge level 1" -> "Upgrade to 240 stacks (hover for cost)".
        // The cost part is everything after the first ": ". A text without one (an error or "no upgrade") is shown whole when it
        // fits; 0.7.0: a longer one is cut at the last sentence end that fits ("This building is at its largest size."; the rest is in
        // the hover), else at the last space, never mid-word (the author's pictures of 12/17 showed "Build a b…").
        public static string UpgradeShort(string full, int maxChars)
        {
            if (string.IsNullOrEmpty(full) || full.Length <= maxChars) return full ?? "";
            int colon = full.IndexOf(": ");
            if (colon > 0 && colon + 18 <= maxChars) return full.Substring(0, colon) + " (hover for cost)";
            int stop = full.LastIndexOf(". ", System.Math.Min(full.Length - 1, maxChars - 1));
            if (stop >= 10) return full.Substring(0, stop + 1);
            int space = full.LastIndexOf(' ', System.Math.Min(full.Length - 1, maxChars - 2));
            if (space >= 10) return full.Substring(0, space) + "…";
            return full.Substring(0, System.Math.Max(1, maxChars - 1)) + "…";
        }
    }
}
