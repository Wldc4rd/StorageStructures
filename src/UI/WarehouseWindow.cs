// step 2b. The storage window: our own panel built from Jotunn's styled copies of the game's UI parts (GUIManager wood
// panel, buttons, input fields; Jotunn takes them from the game's own resources), shown in place of the native container grid while
// one of our buildings is open (WindowHooks.cs). Virtualised: a fixed pool of RowCount row objects is built once; scrolling only
// re-points them at other entries of the row list (StoreView.Window). The row list is rebuilt only after the inventory, the query,
// the sort, the pins or an expand changes (StoreView.Rows, O(stacks)), never per frame.
// Every move goes through Transfer.cs (vanilla Inventory calls). NOT RUN: nothing here has been seen in a game client.
using System.Collections.Generic;
using StorageStructures.Logic;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StorageStructures.UI
{
    public sealed partial class WarehouseWindow : MonoBehaviour
    {
        public const int RowCount = 14;
        // Item detail r1: 660 -> 840 wide (+180) for the five detail columns. The panel centre moves 330 -> 220, so it spans screen
        // centre -200..+640: the right edge sits exactly on a 1280 px screen's edge (0.9.0's +660 was 20 px past it) and the admin
        // panel (AdminPanelView, flush to our right edge) moves 20 px left with it. Rows 32 -> 30 px make room for the header line.
        // H 600 -> 640: 0.9.0 placed the status line at -626..-650, below the 600 px wood panel; now every element is inside it.
        const float W = 840f, H = 640f, RowH = 30f, CentreX = 220f, HeaderY = -94f, RowsY = -112f;

        static WarehouseWindow inst;
        public static bool Typing => inst && inst.isActiveAndEnabled && inst.panel && inst.panel.activeSelf
                                     && ((inst.search && inst.search.isFocused) || (inst.amount && inst.amount.isFocused));

        // Our panel is on screen. `open` is not asked on purpose: when the building's object is destroyed under an open window (Unity
        // then calls it null) Update returns early and the panel stays up; the player still sees a building window.
        public static bool Showing => inst && inst.panel && inst.panel.activeInHierarchy;

        // Our panel is on screen for this building.
        public static bool Serves(Container c) => c && Showing && inst.open == c;

        Container open;
        Inventory watched;
        GameObject panel;
        InputField search, amount;
        Text title, capacity, upgradeText, sortText, status;
        RectTransform capFill;
        Scrollbar scroll;
        readonly Row[] rows = new Row[RowCount];
        SortBy sort = SortBy.Type;
        bool sortDesc;   // item detail r1: the sort's direction (StoreView.DefaultDescending gives the first click's)
        readonly HashSet<string> expanded = new HashSet<string>();
        List<GroupInfo> groups = new List<GroupInfo>();
        List<ViewRow> view = new List<ViewRow>();
        HashSet<string> pins = new HashSet<string>();
        bool dirty = true;
        int first = -1, selected;
        string lastQuery = "";
        readonly Dictionary<string, string> nameCache = new Dictionary<string, string>();

        public static void Show(Container c)
        {
            if (GUIManager.IsHeadless() || !c) return;
            if (!inst)
            {
                if (!GUIManager.CustomGUIFront) return;
                var host = new GameObject("sstruct_window_host", typeof(RectTransform));
                host.transform.SetParent(GUIManager.CustomGUIFront.transform, false);
                inst = host.AddComponent<WarehouseWindow>();
                inst.Build();
            }
            inst.Open(c);
        }

        public static void Hide()
        {
            if (inst) inst.Close();
        }

        void Open(Container c)
        {
            if (open == c && panel.activeSelf) return;
            Close();
            open = c;
            watched = c.GetInventory();
            watched.m_onChanged += MarkDirty;
            pins = Transfer.Pins(Player.m_localPlayer);
            expanded.Clear();
            search.text = "";
            lastQuery = "";
            selected = 0;
            first = -1;
            dirty = true;
            panel.SetActive(true);
            scroll.value = 1f;
            SetStatus("");
            RefreshAdminButton();   // 0.8.0: Admin button only for a player the server lists as an admin; the panel starts closed
        }

        // Closing never leaves focus in a text box: deactivate both fields and clear the EventSystem selection, so the controller
        // and the keyboard go back to the game (brief: "focus not left stuck in the search box on close").
        void Close()
        {
            hinting = false;
            if (watched != null) watched.m_onChanged -= MarkDirty;
            watched = null;
            Reread.Closed(open);
            open = null;
            if (search) search.DeactivateInputField();
            if (amount) amount.DeactivateInputField();
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            if (blocking) { GUIManager.BlockInput(false); blocking = false; }
            HideAdminPanel();
            if (panel) panel.SetActive(false);
        }

        void MarkDirty() => dirty = true;

        void OnDestroy() { Close(); Rescue.Replied -= OnServerReply; if (inst == this) inst = null; }
    }
}
