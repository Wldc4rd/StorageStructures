// step 2b. The window's behaviour: rebuild the row list after a change, draw only the visible rows, the take / deposit /
// pin / upgrade actions, and keyboard and controller handling. Not run in a client.
using System.Collections.Generic;
using StorageStructures.Logic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StorageStructures.UI
{
    public sealed partial class WarehouseWindow
    {
        static int leftTypingFrame = -1;
        bool blocking;
        // InventoryGui.Update is skipped while typing and on the frame the player leaves a box with Escape (so that Escape does not
        // also close the whole inventory screen the same frame, whichever Update runs first).
        public static bool SwallowFrame => Time.frameCount == leftTypingFrame;

        void Update()
        {
            PumpReleased();   // 0.8.1: a Restore / Empty waiting for the building to be released goes out with the window closed
            if (CloseRules.BuildingGone(!ReferenceEquals(open, null), open)) { CloseGone(); return; }
            if (!open || !panel.activeSelf) return;
            var p = Player.m_localPlayer;
            if (!p || !open.IsOwner() || !InventoryGui.instance || GuiAccess.Ours(InventoryGui.instance) != open) { Close(); return; }
            // Jotunn's input block while a text box has focus, so other game keys (map, chat, hotbar) do not fire on typed letters.
            bool typing = Typing;
            if (typing != blocking) { Jotunn.Managers.GUIManager.BlockInput(typing); blocking = typing; }
            bool aside = StepAside();
            if (!aside) HandleKeys();   // the arrow keys and Escape are the box's while one is up
            string q = search.text ?? "";
            if (q != lastQuery) { lastQuery = q; dirty = true; }
            string told = Reread.Pump(open);   // r2: contents that changed under the open window are read again here, then drawn
            if (told != null) SetStatus(told);
            if (dirty) Rebuild();
            if (Time.frameCount % 30 == 0) { RefreshAdminButton(); if (panelOn) DrawPanel(); }   // admin status may change (Jotunn re-sends it); button rules follow the contents
        }

        // Shift-click on a bag stack brings up the game's split box (SeneaL UI's own in its place, open exactly while the game's is). Both hang under the
        // inventory screen; our window is on Jotunn's front canvas (sorting order 2000) and covered them. While the box is up our window is not drawn and takes
        // no clicks; it is not closed: the building stays open, and the window is back the frame after the box is gone. SeneaL UI's "Delete the item?" box hangs there too and gets the same.
        CanvasGroup asideGroup;
        bool StepAside()
        {
            var split = InventoryGui.instance.m_splitDialog; bool up = CompatRules.StepAside(split && split.IsActive, Compat.SeneaL.DeleteBoxUp);
            if (up && Typing) { search.DeactivateInputField(); amount.DeactivateInputField(); }   // else the game's keys, Escape too, stay shut off behind the box
            if (!asideGroup) { if (!up) return false; asideGroup = panel.GetComponent<CanvasGroup>(); if (!asideGroup) asideGroup = panel.AddComponent<CanvasGroup>(); }
            if (asideGroup.blocksRaycasts == up) { asideGroup.alpha = up ? 0f : 1f; asideGroup.blocksRaycasts = !up; asideGroup.interactable = !up; }
            return up;
        }

        void HandleKeys()
        {
            if (search.isFocused || amount.isFocused)
            {
                if (ZInput.GetKeyDown(KeyCode.Escape) || ZInput.GetButtonDown("JoyButtonB") || ZInput.GetKeyDown(KeyCode.Return))
                {
                    search.DeactivateInputField();
                    amount.DeactivateInputField();
                    if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
                    leftTypingFrame = Time.frameCount;
                    ZInput.ResetButtonStatus("JoyButtonB");
                }
                return;
            }
            float wheel = ZInput.GetMouseScrollWheel();
            if (wheel != 0f)
            {
                // 0.8.0: over the admin panel the wheel scrolls its copy list; elsewhere the item rows as before.
                if (panelOn && adminPanel && RectTransformUtility.RectangleContainsScreenPoint(adminPanel.transform as RectTransform, Input.mousePosition)) ScrollCopies(wheel > 0 ? -1 : 1);
                else ScrollBy(wheel > 0 ? -3 : 3);
            }
            // (recycle r2: the same box serves the Recycle confirm, so it closes on Escape whether or not the admin panel is open)
            if (confirmBox && confirmBox.activeSelf && ZInput.GetKeyDown(KeyCode.Escape)) { HideConfirm(); leftTypingFrame = Time.frameCount; }
            bool pad = ZInput.IsGamepadActive() && InventoryGui.instance && InventoryGui.instance.ActiveGroup == 0;   // group 0 = the container
            if (ZInput.GetKeyDown(KeyCode.DownArrow) || (pad && (ZInput.GetButtonDown("JoyDPadDown") || ZInput.GetButtonDown("JoyLStickDown")))) Select(selected + 1);
            if (ZInput.GetKeyDown(KeyCode.UpArrow) || (pad && (ZInput.GetButtonDown("JoyDPadUp") || ZInput.GetButtonDown("JoyLStickUp")))) Select(selected - 1);
            if (ZInput.GetKeyDown(KeyCode.Slash) || ZInput.GetKeyDown(KeyCode.F) && (ZInput.GetKey(KeyCode.LeftControl) || ZInput.GetKey(KeyCode.RightControl)))
                search.ActivateInputField();
            if (!pad) return;
            if (ZInput.GetButtonDown("JoyButtonA")) OnTakeAt(selected, 0);
            if (ZInput.GetButtonDown("JoyButtonX")) OnTakeAt(selected, 1);
            if (ZInput.GetButtonDown("JoyDPadRight") || ZInput.GetButtonDown("JoyDPadLeft")) ExpandAt(selected);
        }

        string NameOf(ItemDrop.ItemData it)
        {
            string token = it.m_shared.m_name ?? "";
            if (!nameCache.TryGetValue(token, out var n))
                nameCache[token] = n = Localization.instance != null ? Localization.instance.Localize(token) : token;
            return n;
        }

        void Rebuild()
        {
            dirty = false;
            var inv = open.GetInventory();
            var stacks = new List<StackInfo>(inv.NrOfItems());
            foreach (var it in inv.GetAllItems())
            {
                if (it?.m_shared == null) continue;
                var s = new StackInfo
                {
                    Key = Transfer.KeyOf(it), Name = NameOf(it), Prefab = it.m_dropPrefab ? it.m_dropPrefab.name : "",
                    Type = it.m_shared.m_itemType.ToString(), TypeOrder = (int)it.m_shared.m_itemType,
                    Stack = it.m_stack, Quality = it.m_quality, Ref = it,
                };
                RowDetail.Fill(s, it);   // item detail r1: the detail columns' numbers, once per rebuild (read-only; a failure = blank cells)
                stacks.Add(s);
            }
            groups = StoreView.Group(stacks, pins);
            if (sort == SortBy.Rarity && !StoreView.AnyRarity(groups)) { sort = SortBy.Type; sortDesc = false; }   // the rarity sort is offered only while something has one
            StoreView.Sort(groups, sort, sortDesc);
            view = StoreView.Rows(groups, lastQuery, expanded);
            if (rarityHeader) rarityHeader.gameObject.SetActive(StoreView.AnyRarity(groups));
            selected = Mathf.Clamp(selected, 0, Mathf.Max(0, view.Count - 1));
            int slots = inv.GetWidth() * inv.GetHeight();
            title.text = Localization.instance != null ? Localization.instance.Localize(open.m_name) : open.m_name;
            capacity.text = $"{inv.NrOfItems():N0} / {slots:N0} stacks";
            capFill.anchorMax = new Vector2(slots > 0 ? Mathf.Clamp01(inv.NrOfItems() / (float)slots) : 0f, 1f);
            sortText.text = "Sort: " + StoreView.Label(sort, sortDesc);
            upgradeFull = Upgrades.Describe(Upgrades.QuoteFor(open));
            upgradeText.text = SmallRules.UpgradeShort(upgradeFull, UpgradeMaxChars);
            scroll.size = view.Count <= RowCount ? 1f : RowCount / (float)view.Count;
            first = -1;
            Redraw();
        }

        void Redraw()
        {
            if (!open) return;
            var (f, n) = StoreView.Window(view.Count, RowCount, 1f - scroll.value);
            first = f;
            RefreshRecycleOffered();   // recycle r2: once per redraw, never per row
            for (int i = 0; i < RowCount; i++)
            {
                var r = rows[i];
                bool on = i < n;
                r.Go.SetActive(on);
                r.Index = on ? f + i : -1;
                if (!on) continue;
                Fill(r, view[f + i], f + i == selected);
                r.Hover?.Refresh();   // item detail r1: a hovered row re-pointed by a scroll shows the entry now under the pointer
            }
        }

        void Fill(Row r, ViewRow v, bool sel)
        {
            var g = v.Group;
            var it = (ItemDrop.ItemData)(v.IsGroup ? g.Stacks[0].Ref : v.Stack.Ref);
            r.Icon.sprite = it.GetIcon();
            r.Icon.enabled = r.Icon.sprite;
            r.Back.color = sel ? new Color(1f, 0.63f, 0.24f, 0.35f) : v.IsGroup ? new Color(0f, 0f, 0f, 0.25f) : new Color(0f, 0f, 0f, 0.1f);
            r.Expand.gameObject.SetActive(v.IsGroup && g.Stacks.Count > 1);
            r.Expand.GetComponentInChildren<UnityEngine.UI.Text>().text = expanded.Contains(g.Key) ? "−" : "+";
            r.Pin.gameObject.SetActive(v.IsGroup);
            r.Pin.GetComponentInChildren<UnityEngine.UI.Text>().text = g.Pinned ? "★" : "☆";
            r.Put1.gameObject.SetActive(v.IsGroup);
            r.Recycle.gameObject.SetActive(RecycleShownFor(v));   // recycle r2: offered rows only; a mixed group's row has none
            // Item detail r1: the detail columns come from the cells computed at rebuild (StoreView.Summarise / CellsOf), never here.
            var cells = v.IsGroup ? g.Cells : v.Stack.Cells;
            if (v.IsGroup)
            {
                r.Label.text = g.Name;
                r.Count.text = g.Stacks.Count > 1 ? $"{g.Total:N0} ({g.Stacks.Count})" : $"{g.Total:N0}";
            }
            else
            {
                // A stack row under its group: indented; the crafter's name where the item has one (the columns hold the rest).
                r.Label.text = string.IsNullOrEmpty(it.m_crafterName) ? "    └" : "    └ " + it.m_crafterName;
                r.Count.text = it.m_stack.ToString("N0");
            }
            r.Quality.text = cells.Quality ?? "";
            r.Durability.text = cells.Durability ?? "";
            r.Stat.text = cells.Stat ?? "";
            r.Weight.text = cells.Weight ?? "";
            r.Rarity.text = cells.Rarity ?? "";
        }

        // Item detail r1: what a hovered row shows. The game's own tooltip text for the stack (a group: its first stack, with a line
        // saying how many stacks the group holds), built on hover only (RowDetail.Tooltip -> ItemDrop.ItemData.GetTooltip).
        (string topic, string text, object item) HoverOf(Row r)
        {
            if (r.Index < 0 || r.Index >= view.Count) return (null, null, null);
            var v = view[r.Index];
            var s = v.IsGroup ? v.Group.Stacks[0] : v.Stack;
            var it = (ItemDrop.ItemData)s.Ref;
            string rarity = v.IsGroup ? v.Group.Cells.Rarity : s.Cells.Rarity;
            return (Columns.HoverTopic(v.Group.Name, rarity), Columns.HoverText(RowDetail.Tooltip(it), v.IsGroup ? v.Group.Stacks.Count : 1), it);
        }

        void Select(int i)
        {
            if (view.Count == 0) return;
            selected = Mathf.Clamp(i, 0, view.Count - 1);
            if (selected < first) ScrollTo(selected);
            else if (selected >= first + RowCount) ScrollTo(selected - RowCount + 1);
            else Redraw();
        }

        void ScrollBy(int delta) => ScrollTo(Mathf.Max(0, first) + delta);

        void ScrollTo(int top)
        {
            int maxFirst = Mathf.Max(0, view.Count - RowCount);
            float s01 = maxFirst == 0 ? 0f : Mathf.Clamp01(top / (float)maxFirst);
            scroll.value = 1f - s01;   // fires onValueChanged -> Redraw
            Redraw();
        }

        // The Sort button steps through every sort (Rarity only while some stored item has one), each in its default direction.
        void CycleSort()
        {
            sort = Columns.NextSort(sort, StoreView.AnyRarity(groups));
            sortDesc = StoreView.DefaultDescending(sort);
            dirty = true;
        }

        // Item detail r1: a column header sorts by its column; the same header again reverses.
        void SortByHeader(SortBy by)
        {
            if (by == SortBy.Rarity && !StoreView.AnyRarity(groups)) return;
            (sort, sortDesc) = Columns.HeaderClick(sort, sortDesc, by);
            dirty = true;
        }

        void OnExpand(int rowSlot) => ExpandAt(rows[rowSlot].Index);

        void ExpandAt(int index)
        {
            if (index < 0 || index >= view.Count) return;
            string key = view[index].Group.Key;
            if (!expanded.Remove(key)) expanded.Add(key);
            dirty = true;
        }

        void OnPin(int rowSlot)
        {
            int index = rows[rowSlot].Index;
            if (index < 0 || index >= view.Count || !Player.m_localPlayer) return;
            Transfer.TogglePin(Player.m_localPlayer, view[index].Group.Key);
            pins = Transfer.Pins(Player.m_localPlayer);
            dirty = true;
        }

        void OnTake(int rowSlot, int n) => OnTakeAt(rows[rowSlot].Index, n);

        // n > 0: that many; n == -1: the X box; n == 0: a stack (a group row: one full stack's worth; a stack row: that whole stack).
        void OnTakeAt(int index, int n)
        {
            var p = Player.m_localPlayer;
            if (!p || !open || !open.IsOwner() || index < 0 || index >= view.Count) return;
            var v = view[index];
            if (n == -1 && !(int.TryParse(amount.text, out n) && n > 0)) { SetStatus("Type an amount in the X box first."); return; }
            long moved;
            if (v.IsGroup)
            {
                long want = n == 0 ? ((ItemDrop.ItemData)v.Group.Stacks[0].Ref).m_shared.m_maxStackSize : n;
                moved = Transfer.TakeGroup(open, p, v.Group, want);
            }
            else
            {
                var it = (ItemDrop.ItemData)v.Stack.Ref;
                int want = n == 0 ? it.m_stack : n;
                moved = 0;
                Transfer.Batch(open, () => moved = Transfer.TakeStack(open, p, it, want));
            }
            SetStatus(moved > 0 ? $"Took {moved:N0} {v.Group.Name}." : "No room in your inventory.");
        }

        void OnPutOne(int rowSlot)
        {
            int index = rows[rowSlot].Index;
            var p = Player.m_localPlayer;
            if (!p || !open || !open.IsOwner() || index < 0 || index >= view.Count) return;
            bool ok = false;
            Transfer.Batch(open, () => ok = Transfer.DepositOne(open, p, view[index].Group.Key));
            SetStatus(ok ? $"Stored 1 {view[index].Group.Name}." : "You carry none of these (outside equipped items), or the building is full.");
        }

        void Deposit(DepositMode mode)
        {
            var p = Player.m_localPlayer;
            if (!p || !open || !open.IsOwner()) return;
            int moved = Transfer.DepositMany(open, p, mode);
            SetStatus(moved > 0 ? $"Stored {moved} stack(s)." : "Nothing to store" + (mode == DepositMode.AllOfStoredKinds ? " of kinds already here." : " (hotbar, equipped and pinned kept)."));
        }

        // The stack the player picked up from their own grid (vanilla drag). Ctrl-click on the player grid also deposits: by the
        // vanilla InventoryGui.OnSelectedItem Move branch (m_currentContainer is our building), or with SeneaL UI by
        // Compat/SeneaL.cs CtrlClickDeposit (the slot is empty there).
        void StoreHeld()
        {
            var p = Player.m_localPlayer;
            var g = InventoryGui.instance;
            if (p && !open)
            {
                string why = CompatRules.KeepMessage(CtrlKeep.NoBuilding);
                SetStatus(why);
                p.Message(MessageHud.MessageType.Center, why);
                return;
            }
            if (!p || !g || !open.IsOwner()) return;
            var it = GuiAccess.DragItem(g);
            if (it == null || GuiAccess.DragInventory(g) != p.GetInventory()) { SetStatus("Pick up a stack from your inventory first."); return; }
            int n = Mathf.Max(1, GuiAccess.DragAmount(g));
            int stored = 0;
            string name = NameOf(it);
            Transfer.Batch(open, () => stored = Transfer.DepositStack(open, p, it, n));
            if (stored > 0) GuiAccess.ClearDrag(g);
            SetStatus(stored > 0 ? $"Stored {stored} {name}." : CompatRules.CannotStore);
        }

        void DoUpgrade()
        {
            var p = Player.m_localPlayer;
            if (!p || !open) return;
            string msg = Upgrades.TryPaid(open, p);
            SetStatus(msg);
            p.Message(MessageHud.MessageType.Center, msg);
            dirty = true;
        }

        void CloseFromButton()
        {
            if (InventoryGui.instance) InventoryGui.instance.Hide();   // vanilla Hide: SetInUse(false), clears the container
            if (CloseRules.LetGo(GuiAccess.ScreenUp(InventoryGui.instance))) Close();
        }

        // The building's object is gone under the open window: nothing is behind the panel any more. The screen is closed too, or the
        // next Ctrl-click in the bag left on screen would drop the stack; if another mod refuses that, at least the panel goes.
        void CloseGone()
        {
            Plugin.Log.LogInfo("Storage Structures: the building of the open window is no longer there (unloaded or destroyed); the window was closed.");
            Compat.SeneaL.Release();
            var g = InventoryGui.instance;
            if (GuiAccess.ScreenUp(g)) g.Hide();
            Close();
        }

        // Upgrade button (505 px) holds about 48 characters at 16 px; longer quotes show "Upgrade to N stacks (hover for cost)".
        const int UpgradeMaxChars = 48;
        string upgradeFull = "", lastStatus = "";
        bool hinting;

        void SetStatus(string s) { lastStatus = s ?? ""; if (status && !hinting) status.text = lastStatus; }

        // r4: a Ctrl-click in the bag, told in our own bottom line too (the centre message can lie behind our window).
        public static void ClickLine(string kept, bool stored)
        {
            if (Showing) inst.SetStatus(CompatRules.LineAfterClick(inst.lastStatus, kept, stored));
        }

        // HoverHint: full button text in the status line while hovered; the last status comes back on exit.
        void ShowHint(string s)
        {
            hinting = s != null;
            if (status) status.text = hinting ? s : lastStatus;
        }
    }
}
