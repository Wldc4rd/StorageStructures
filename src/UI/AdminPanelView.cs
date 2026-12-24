// 0.8.0. The storage window's admin panel, built to the mock-up at
// internal design note mockup-admin/admin-panel.html (the author, 12/17: "admin-available buttons for the commands
// in the storage menus"). An "Admin" button in the window's tool row, shown ONLY when Jotunn's SynchronizationManager says the
// server put this player on its admin list (PlayerIsAdmin; the server sends that at join and whenever adminlist.txt changes). The
// button only HIDES: every action is the same routed RPC the console commands send (Rescue.AskPanelList / AskRestoreInto /
// AskEvacuateOne) and the server re-checks adminlist.txt on each (Rescue.Admin), so a forged RPC is refused there.
// The panel sits beside the window (same wood panel, 330 x 600), lists this building's backup copies newest first in the
// player's local time, with one selectable; Restore (no force) and Empty ask first in a confirm box; every answer lands in the
// panel's bottom line in plain words (Logic/AdminPanel.Plain). Not run in a client (see TESTPLAN G and README).
using System;
using System.Collections.Generic;
using StorageStructures.Logic;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.UI;

namespace StorageStructures.UI
{
    public sealed partial class WarehouseWindow
    {
        // 300 px flush against the window's right edge: the window spans screen centre +0..+660 px (Jotunn's canvas is 1 unit = 1 px),
        // so the panel's right edge is at +960 and fits a 1920 px wide screen exactly (the mock-up's 330 px + 8 px gap would be 38 px off).
        const float PW = 300f, PH = 600f, CopyRowH = 30f;
        public const int CopyRows = 5;   // the mock-up shows five; [Backups] keeps 5 per building by default (more scroll by the wheel)

        sealed class CopyRow { public GameObject Go; public Image Back; public Text When, Stacks, Tag; public int Index = -1; }

        Button adminBtn;
        GameObject adminPanel, confirmBox;
        Text panelSelected, panelStatus, confirmTitle, confirmBody;
        Button restoreBtn, emptyBtn, confirmYes, confirmNo;
        Text restoreHint;
        readonly CopyRow[] copyRows = new CopyRow[CopyRows];
        List<CopyEntry> copies = new List<CopyEntry>();
        int copyFirst, copySel = -1;
        bool panelBusy, panelOn, listPending;   // listPending: the last request out was the copy list (its refusal must not re-ask)
        Action confirmAct;
        string panelBuildingId;
        // 0.8.1: a Restore or Empty that waits for the building to be released (Logic/AdminPanel.ReleasesFirst). These outlive
        // Close(): the window is closed on purpose before the request goes out, and the answer is shown as a centre message.
        Action releasedSend;
        float releasedAt, sentAt;
        bool awaitingAnswer;

        // Jotunn tells the client whether the SERVER lists it as an admin (SynchronizationManager.PlayerIsAdmin, set from the
        // server's AdminStatus RPC; true on a local/host game). This only decides whether the button is drawn.
        static bool ServerSaysAdmin()
        {
            try { return SynchronizationManager.Instance != null && SynchronizationManager.Instance.PlayerIsAdmin; }
            catch (Exception) { return false; }
        }

        void BuildAdmin()
        {
            var gui = GUIManager.Instance;
            // The tool row: the Admin button after "= X" (mock-up order: Search, Sort, X box, = X, Admin).
            adminBtn = Button(AdminPanel.AdminButton, new Vector2(W - 20 - 90, -60), 90, 30, ToggleAdminPanel);
            adminBtn.gameObject.SetActive(false);

            // Side panel: its own wood panel to the right of the window (window centre x = 330, so its right edge is at 660; the panel
            // starts there). Draggable like the window.
            adminPanel = gui.CreateWoodpanel(transform, Mid, Mid, new Vector2(CentreX + W / 2f + PW / 2f, 0f), PW, PH, draggable: true);   // item detail r1: follows the window centre (CentreX)
            adminPanel.name = "sstruct_admin";
            var p = adminPanel.transform;
            PText(p, AdminPanel.Title, 20, new Vector2(16, -14), 160, 28, TextAnchor.MiddleLeft, bold: true);
            PText(p, AdminPanel.Corner, 13, new Vector2(PW - 16 - 120, -14), 120, 28, TextAnchor.MiddleRight, bold: true);
            PText(p, AdminPanel.RestoreGroup, 16, new Vector2(16, -44), PW - 32, 24, TextAnchor.MiddleLeft, bold: true);
            PText(p, AdminPanel.ListHeading, 13, new Vector2(16, -68), PW - 32, 22, TextAnchor.MiddleLeft, bold: false, orange: true);
            float y = -92;
            for (int i = 0; i < CopyRows; i++) copyRows[i] = MakeCopyRow(p, i, y - i * CopyRowH);
            y -= CopyRows * CopyRowH + 6;
            PText(p, AdminPanel.PutBackHeading, 13, new Vector2(16, y), PW - 32, 22, TextAnchor.MiddleLeft, bold: false, orange: true);
            y -= 22;
            panelSelected = PText(p, AdminPanel.Ready, 13, new Vector2(16, y), PW - 32, 22, TextAnchor.MiddleLeft, bold: false);
            y -= 28;
            // Hints get two lines (30 px) so the longest ("Saves a backup copy first. ...") wraps instead of shrinking below the minimum.
            restoreBtn = PButton(p, AdminPanel.RestoreLabel, new Vector2(16, y), PW - 32, 32, AskRestore);
            restoreHint = PText(p, AdminPanel.RestoreHintEmpty, 12, new Vector2(18, y - 34), PW - 36, 30, TextAnchor.UpperLeft, bold: false, italic: true);
            y -= 76;
            PText(p, AdminPanel.NowHeading, 16, new Vector2(16, y), PW - 32, 24, TextAnchor.MiddleLeft, bold: true);
            y -= 28;
            emptyBtn = PButton(p, AdminPanel.EmptyLabel, new Vector2(16, y), PW - 32, 32, AskEmpty);
            PText(p, AdminPanel.EmptyHint, 12, new Vector2(18, y - 34), PW - 36, 30, TextAnchor.UpperLeft, bold: false, italic: true);
            y -= 72;
            var box = new GameObject("status_box", typeof(RectTransform), typeof(Image));
            box.transform.SetParent(p, false);
            PlaceIn(box.transform as RectTransform, 16, y, PW - 32, 44);
            box.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);
            panelStatus = PText(p, AdminPanel.Ready, 13, new Vector2(22, y - 2), PW - 44, 40, TextAnchor.MiddleLeft, bold: false);
            panelStatus.horizontalOverflow = HorizontalWrapMode.Wrap;
            panelStatus.resizeTextForBestFit = true; panelStatus.resizeTextMinSize = SmallRules.LabelMinFont; panelStatus.resizeTextMaxSize = 13;
            adminPanel.SetActive(false);

            // Confirm box (mock-up 2): 420 x 150 over the main window (centred on it, so it is on screen wherever the panel is), modal
            // only in the sense that the panel's buttons are disabled while it shows.
            confirmBox = gui.CreateWoodpanel(transform, Mid, Mid, new Vector2(CentreX, 120f), 420f, 176f, draggable: false);
            confirmBox.name = "sstruct_admin_confirm";
            var c = confirmBox.transform;
            confirmTitle = PText(c, "", 20, new Vector2(16, -12), 388, 28, TextAnchor.MiddleLeft, bold: true);
            confirmBody = PText(c, "", 14, new Vector2(16, -44), 388, 76, TextAnchor.UpperLeft, bold: false);
            confirmBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            confirmBody.resizeTextForBestFit = true; confirmBody.resizeTextMinSize = SmallRules.LabelMinFont; confirmBody.resizeTextMaxSize = 14;
            confirmYes = PButton(c, "", new Vector2(16, -128), 190, 32, () => { var a = confirmAct; HideConfirm(); a?.Invoke(); });
            confirmNo = PButton(c, "", new Vector2(214, -128), 190, 32, HideConfirm);
            confirmBox.SetActive(false);

            Rescue.Replied += OnServerReply;
        }

        CopyRow MakeCopyRow(Transform parent, int i, float y)
        {
            var r = new CopyRow();
            r.Go = new GameObject("copy" + i, typeof(RectTransform), typeof(Image));
            r.Go.transform.SetParent(parent, false);
            PlaceIn(r.Go.transform as RectTransform, 16, y, PW - 32, CopyRowH - 2);
            r.Back = r.Go.GetComponent<Image>();
            r.Back.color = new Color(0f, 0f, 0f, 0.2f);
            int idx = i;
            r.Go.AddComponent<RowClick>().OnClick = _ => SelectCopy(idx);
            r.Go.GetComponent<RowClick>().Plain = true;
            r.When = TextIn(r.Go.transform, 8, 120);
            r.Stacks = TextIn(r.Go.transform, 126, 90); r.Stacks.alignment = TextAnchor.MiddleRight;
            r.Tag = TextIn(r.Go.transform, 218, 48); r.Tag.alignment = TextAnchor.MiddleRight; r.Tag.fontStyle = FontStyle.Italic; r.Tag.fontSize = 12;
            return r;
        }

        Text PText(Transform parent, string text, int size, Vector2 at, float w, float h, TextAnchor anchor, bool bold, bool italic = false, bool orange = false)
        {
            var gui = GUIManager.Instance;
            var go = gui.CreateText(text, parent, TopLeft, TopLeft, Vector2.zero, bold ? gui.AveriaSerifBold : gui.AveriaSerif, size, orange ? gui.ValheimOrange : gui.ValheimBeige, true, Color.black, w, h, false);
            PlaceIn(go.transform as RectTransform, at.x, at.y, w, h);
            var t = go.GetComponent<Text>();
            t.alignment = anchor;
            if (italic) t.fontStyle = FontStyle.Italic;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;   // 0.8.0: no label cut off: wrap, and best-fit down to the minimum
            t.resizeTextForBestFit = true; t.resizeTextMinSize = SmallRules.LabelMinFont; t.resizeTextMaxSize = size;
            return t;
        }

        Button PButton(Transform parent, string text, Vector2 at, float w, float h, UnityEngine.Events.UnityAction act)
        {
            var go = GUIManager.Instance.CreateButton(text, parent, TopLeft, TopLeft, Vector2.zero, w, h);
            PlaceIn(go.transform as RectTransform, at.x, at.y, w, h);
            var b = go.GetComponent<Button>();
            b.onClick.AddListener(act);
            FitText(go);
            return b;
        }

        // ---- show / hide ----
        void RefreshAdminButton()
        {
            bool show = AdminPanel.ShowButton(ServerSaysAdmin(), panel && panel.activeSelf);
            if (adminBtn) adminBtn.gameObject.SetActive(show);
            if (!show && panelOn) HideAdminPanel();
        }

        void ToggleAdminPanel() { if (panelOn) HideAdminPanel(); else ShowAdminPanel(); }

        void ShowAdminPanel()
        {
            if (!open || !adminPanel) return;
            panelOn = true;
            adminPanel.SetActive(true);
            copies.Clear(); copySel = -1; copyFirst = 0;
            SetPanelStatus(AdminPanel.Ready);
            AskList();
        }

        void HideAdminPanel()
        {
            panelOn = false; panelBusy = false; confirmAct = null;
            if (confirmBox) confirmBox.SetActive(false);
            if (adminPanel) adminPanel.SetActive(false);
        }

        ZDOID OpenId()
        {
            var zdo = open ? Warehouse.Zdo(open) : null;
            return zdo?.m_uid ?? ZDOID.None;
        }

        int StacksNow() => open && open.GetInventory() != null ? open.GetInventory().NrOfItems() : 0;

        void AskList()
        {
            var id = OpenId();
            if (id == ZDOID.None) { SetPanelStatus("This building has no network id yet."); return; }
            panelBuildingId = Journal.IdOf(id.UserID, id.ID);
            panelBusy = true; listPending = true;
            SetPanelStatus(AdminPanel.Asking);
            Rescue.AskPanelList(id);
            DrawPanel();
        }

        // ---- drawing ----
        void DrawPanel()
        {
            if (!panelOn) return;
            var off = TimeZoneInfo.Local.GetUtcOffset(DateTime.UtcNow);
            var nowLocal = DateTime.UtcNow + off;
            int n = Mathf.Min(CopyRows, Mathf.Max(0, copies.Count - copyFirst));
            for (int i = 0; i < CopyRows; i++)
            {
                var r = copyRows[i];
                bool on = i < n;
                r.Go.SetActive(on);
                r.Index = on ? copyFirst + i : -1;
                if (!on) continue;
                var e = copies[r.Index];
                r.When.text = AdminPanel.WhenLabel(e.Utc + off, nowLocal);
                r.Stacks.text = e.Stacks < 0 ? "unreadable" : AdminPanel.StacksLabel(e.Stacks);
                r.Tag.text = AdminPanel.Tag(e, r.Index);   // safe-r1 D: 'held' on a held copy
                r.Back.color = r.Index == copySel ? new Color(1f, 0.63f, 0.24f, 0.4f) : new Color(0f, 0f, 0f, 0.2f);
            }
            var sel = copySel >= 0 && copySel < copies.Count ? copies[copySel] : null;
            panelSelected.text = copies.Count == 0 && !panelBusy ? AdminPanel.NoCopies : AdminPanel.SelectedLine(sel, nowLocal, off);
            var b = AdminPanel.Buttons(sel != null && sel.Stacks >= 0, StacksNow(), panelBusy || (confirmBox && confirmBox.activeSelf));
            restoreBtn.interactable = b.Restore; emptyBtn.interactable = b.Empty;
            if (restoreHint) restoreHint.text = AdminPanel.RestoreHint(StacksNow()) + (sel != null && sel.Held ? " " + AdminPanel.HeldNote : "");   // safe-r1 D
        }

        void SelectCopy(int rowSlot)
        {
            int idx = copyRows[rowSlot].Index;
            if (idx < 0 || idx >= copies.Count) return;
            copySel = idx;
            DrawPanel();
        }

        void ScrollCopies(int delta)
        {
            copyFirst = Mathf.Clamp(copyFirst + delta, 0, Mathf.Max(0, copies.Count - CopyRows));
            DrawPanel();
        }

        void SetPanelStatus(string s) { if (panelStatus) panelStatus.text = s ?? ""; }

        // ---- actions (all through the same server RPCs as the commands; the server checks adminlist.txt on each) ----
        void AskRestore()
        {
            var sel = copySel >= 0 && copySel < copies.Count ? copies[copySel] : null;
            if (sel == null || !open) return;
            var off = TimeZoneInfo.Local.GetUtcOffset(DateTime.UtcNow);
            int shown = StacksNow();   // the count the admin is warned about; it also decides whether an overwrite is asked for
            ShowConfirm(AdminPanel.ConfirmRestore(title.text, shown, sel, DateTime.UtcNow + off, off), () =>
            {
                var id = OpenId(); int copy = sel.Index;
                if (id == ZDOID.None) return;
                ReleaseThenAsk(PanelAction.Restore, () => Rescue.AskRestoreInto(id, copy, AdminPanel.RestoreOverwrites(shown)));
            });
        }

        void AskEmpty()
        {
            if (!open) return;
            ShowConfirm(AdminPanel.ConfirmEmpty(title.text, StacksNow()), () =>
            {
                var id = OpenId();
                if (id == ZDOID.None) return;
                ReleaseThenAsk(PanelAction.Empty, () => Rescue.AskEvacuateOne(id));
            });
        }

        // 0.8.1: close the building the vanilla way (InventoryGui.Hide -> Container.SetInUse(false) while we still own the ZDO, which
        // writes s_inUse = 0; with SeneaL UI the detached building is released by Compat/SeneaL's Hide patch), push that ZDO out
        // ahead of the queue, and send the request ReleaseDelaySeconds later from PumpReleased. Closing also drops this client's
        // "in use" hold on Container.Load, so the server's write is read back here instead of the old contents staying in memory.
        void ReleaseThenAsk(PanelAction action, Action send)
        {
            if (!AdminPanel.ReleasesFirst(action)) { send(); return; }
            var zdo = open ? Warehouse.Zdo(open) : null;
            CloseFromButton();
            string why = AdminPanel.WhyNotSent(GuiAccess.ScreenUp(InventoryGui.instance));
            if (why != null) { SetPanelStatus(why); return; }   // another mod refused the close: still in use, the server would refuse
            releasedSend = send; releasedAt = Time.unscaledTime; awaitingAnswer = false;
            if (zdo != null && ZDOMan.instance != null) ZDOMan.instance.ForceSendZDO(zdo.m_uid);
            Say(AdminPanel.ClosedToAsk);
        }

        // Called every frame, window open or not (WindowLogic.Update).
        void PumpReleased()
        {
            if (releasedSend != null && AdminPanel.SendDue(Time.unscaledTime, releasedAt))
            {
                var s = releasedSend; releasedSend = null;
                awaitingAnswer = true; sentAt = Time.unscaledTime;
                s();
            }
            if (awaitingAnswer && !AdminPanel.AnswerStillAwaited(Time.unscaledTime, sentAt)) awaitingAnswer = false;
        }

        static void Say(string s)
        {
            var p = Player.m_localPlayer;
            if (p) p.Message(MessageHud.MessageType.Center, s);
        }

        void ShowConfirm(ConfirmBox box, Action yes)
        {
            confirmAct = yes;
            confirmTitle.text = box.Title; confirmBody.text = box.Body;
            confirmYes.GetComponentInChildren<Text>().text = box.Yes;
            confirmNo.GetComponentInChildren<Text>().text = box.No;
            confirmBox.SetActive(true);
            DrawPanel();
        }

        void HideConfirm() { confirmAct = null; if (confirmBox) confirmBox.SetActive(false); DrawPanel(); }

        // Every server answer on sstruct_RPC_BackupsReply while THIS panel has a request out: a list answer fills the rows; anything
        // else is the result line. A console command's reply arriving while the panel is idle is left to the console alone.
        void OnServerReply(string text)
        {
            // 0.8.1: the answer to a released Restore / Empty: the window is closed, so it is shown as a centre message.
            if (awaitingAnswer && !AdminPanel.IsListReply(text)) { awaitingAnswer = false; Say(AdminPanel.Plain(text)); return; }
            if (!panelOn || !panelBusy) return;
            var list = AdminPanel.ParseList(text, out string id);
            if (list != null)
            {
                if (id != panelBuildingId) return;   // another building's list (a stale answer)
                copies = list; copyFirst = 0;
                copySel = copies.Count > 0 ? 0 : -1;
                panelBusy = false; listPending = false;
                SetPanelStatus(copies.Count == 0 ? AdminPanel.NoCopies : AdminPanel.Ready);
                DrawPanel();
                return;
            }
            panelBusy = false;
            SetPanelStatus(AdminPanel.Plain(text));
            if (listPending) { listPending = false; DrawPanel(); return; }   // the LIST was refused (not an admin after all): say so, never re-ask
            dirty = true;        // the building's contents may have changed (restore / evacuate): redraw the window
            AskList();           // and the copy list (a restore or evacuate writes a copy)
        }
    }
}
