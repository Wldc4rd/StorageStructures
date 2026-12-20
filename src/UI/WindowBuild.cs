// step 2b. The window's layout, built once per game session. Positions are a first guess; nobody has looked at it yet.
using StorageStructures.Logic;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.UI;

namespace StorageStructures.UI
{
    public sealed partial class WarehouseWindow
    {
        sealed class Row
        {
            public GameObject Go;
            public Image Icon, Back;
            public Text Label, Count;
            public Text Quality, Durability, Stat, Weight, Rarity;   // item detail r1: the detail columns
            public RowHover Hover;                                    // item detail r1: the row's hover
            public Button Expand, Pin, Take1, Take5, TakeX, TakeStack, Put1;
            public Button Recycle;                                    // recycle r2: shown only while SeneaL Recycle offers recycling
            public int Index = -1;   // index into view
        }

        // Item detail r1: column x / width inside a row (row width W - 60 = 780). Name 60..220, Amount 222..280, then the five
        // detail columns, then the pin and the five buttons as before (narrower: 28 / 38 px, text best-fit as every button's is).
        // Recycle r2: Rarity 84 -> 64 px and the pin / take / +1 buttons 2-4 px narrower each make room for the 38 px Recycle button at
        // the row's right end (742..780).
        const float ColQualityX = 284, ColQualityW = 40, ColDurX = 326, ColDurW = 46, ColStatX = 374, ColStatW = 74,
                    ColWeightX = 450, ColWeightW = 42, ColRarityX = 494, ColRarityW = 64;
        Text rarityHeader;

        static readonly Vector2 Mid = new Vector2(0.5f, 0.5f), TopLeft = new Vector2(0f, 1f);

        void Build()
        {
            var gui = GUIManager.Instance;
            panel = gui.CreateWoodpanel(transform, Mid, Mid, new Vector2(CentreX, 0f), W, H, draggable: true);
            panel.name = "sstruct_window";

            title = Label("", 20, new Vector2(20, -14), 380, 28, TextAnchor.MiddleLeft);
            capacity = Label("", 14, new Vector2(W - 20 - 240, -14), 240, 28, TextAnchor.MiddleRight);
            var bar = new GameObject("cap_bar", typeof(RectTransform), typeof(Image));
            Place(bar.transform as RectTransform, new Vector2(20, -44), W - 40, 8);
            bar.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.5f);
            var fill = new GameObject("cap_fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(bar.transform, false);
            capFill = fill.transform as RectTransform;
            capFill.anchorMin = Vector2.zero; capFill.anchorMax = new Vector2(0f, 1f); capFill.offsetMin = capFill.offsetMax = Vector2.zero;
            fill.GetComponent<Image>().color = gui.ValheimOrange;

            search = gui.CreateInputField(panel.transform, TopLeft, TopLeft, Vector2.zero, InputField.ContentType.Standard, "Search…", 16, 300, 30)
                .GetComponent<InputField>();
            // 0.8.0: the tool row makes room for the Admin button at its right end (mock-up order: Search, Sort, X box, = X, Admin).
            Place(search.transform as RectTransform, new Vector2(20, -60), 220, 30);
            search.onValueChanged.AddListener(_ => { dirty = true; });
            var sortBtn = Button("", new Vector2(250, -60), 150, 30, CycleSort);
            sortText = sortBtn.GetComponentInChildren<Text>();
            Hint(sortBtn, () => "Sort: " + StoreView.Label(sort, sortDesc) + ". Click to step through the sorts, or click a column header (again to reverse).");
            amount = gui.CreateInputField(panel.transform, TopLeft, TopLeft, Vector2.zero, InputField.ContentType.IntegerNumber, "X", 16, 70, 30)
                .GetComponent<InputField>();
            Place(amount.transform as RectTransform, new Vector2(405, -60), 70, 30);
            amount.text = "10";
            Label("= X", 14, new Vector2(480, -60), 60, 30, TextAnchor.MiddleLeft);

            // Item detail r1: the column header line. Each header sorts by its column; the same header again reverses.
            Header("Name", 60, 160, SortBy.Name, TextAnchor.MiddleLeft);
            Header("Amount", 222, 58, SortBy.Amount, TextAnchor.MiddleRight);
            Header("Qual", ColQualityX, ColQualityW, SortBy.Quality, TextAnchor.MiddleLeft);
            Header("Dur", ColDurX, ColDurW, SortBy.Durability, TextAnchor.MiddleLeft);
            Header("Stat", ColStatX, ColStatW, SortBy.Stat, TextAnchor.MiddleLeft);
            Header("Wt", ColWeightX, ColWeightW, SortBy.Weight, TextAnchor.MiddleLeft);
            rarityHeader = Header("Rarity", ColRarityX, ColRarityW, SortBy.Rarity, TextAnchor.MiddleLeft);

            for (int i = 0; i < RowCount; i++) rows[i] = MakeRow(i);

            var sbGo = new GameObject("sstruct_scroll", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            Place(sbGo.transform as RectTransform, new Vector2(W - 34, RowsY), 14, RowCount * RowH);
            var area = new GameObject("handle_area", typeof(RectTransform));
            area.transform.SetParent(sbGo.transform, false);
            var art = area.transform as RectTransform; art.anchorMin = Vector2.zero; art.anchorMax = Vector2.one; art.offsetMin = art.offsetMax = Vector2.zero;
            var handle = new GameObject("handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(area.transform, false);
            var hrt = handle.transform as RectTransform; hrt.offsetMin = hrt.offsetMax = Vector2.zero;
            scroll = sbGo.GetComponent<Scrollbar>();
            scroll.handleRect = hrt;
            scroll.targetGraphic = handle.GetComponent<Image>();
            scroll.direction = Scrollbar.Direction.BottomToTop;
            gui.ApplyScrollbarStyle(scroll);
            scroll.onValueChanged.AddListener(_ => Redraw());

            float by = RowsY - RowCount * RowH - 10;
            // 0.4.0: labels cut off at 1950x1257 (the author 12/16). Short labels, full text in the status line on hover (HoverHint),
            // and every button's text best-fits between SmallRules.LabelMinFont and LabelMaxFont so nothing is cut.
            Hint(Button(SmallRules.DepositKindsShort, new Vector2(20, by), 200, 30, () => Deposit(DepositMode.AllOfStoredKinds)), () => SmallRules.DepositKindsFull);
            Hint(Button(SmallRules.DepositAllShort, new Vector2(225, by), 300, 30, () => Deposit(DepositMode.EverythingElse)), () => SmallRules.DepositAllFull);
            Button("Store held", new Vector2(530, by), 110, 30, StoreHeld);
            var up = Button("", new Vector2(20, by - 36), 505, 30, DoUpgrade);
            Hint(up, () => upgradeFull);
            Button("Close", new Vector2(530, by - 36), 110, 30, CloseFromButton);
            upgradeText = up.GetComponentInChildren<Text>();
            status = Label("", 14, new Vector2(20, by - 70), W - 40, 24, TextAnchor.MiddleLeft);
            status.resizeTextForBestFit = true;   // the full upgrade quote must fit too
            status.resizeTextMinSize = SmallRules.LabelMinFont;
            status.resizeTextMaxSize = 14;
            BuildAdmin();   // 0.8.0: the Admin button (tool row, after "= X") and the side panel (UI/AdminPanelView.cs)
            panel.SetActive(false);
        }

        // A column header: plain text that sorts by its column when clicked (the same column again reverses the direction).
        Text Header(string text, float x, float w, SortBy by, TextAnchor anchor)
        {
            var go = GUIManager.Instance.CreateText(text, panel.transform, TopLeft, TopLeft, Vector2.zero, GUIManager.Instance.AveriaSerifBold,
                12, GUIManager.Instance.ValheimOrange, true, Color.black, w, 16, false);
            Place(go.transform as RectTransform, new Vector2(20 + x, HeaderY), w, 16);
            var t = go.GetComponent<Text>();
            t.alignment = anchor;
            t.raycastTarget = true;
            var click = go.AddComponent<RowClick>();
            click.Plain = true;
            click.OnClick = _ => SortByHeader(by);
            return t;
        }

        Row MakeRow(int i)
        {
            var r = new Row();
            r.Go = new GameObject("row" + i, typeof(RectTransform), typeof(Image));
            Place(r.Go.transform as RectTransform, new Vector2(20, RowsY - i * RowH), W - 60, RowH - 2);
            r.Back = r.Go.GetComponent<Image>();
            r.Back.color = new Color(0f, 0f, 0f, 0.25f);
            r.Go.AddComponent<RowClick>().OnClick = _ => OnTake(i, 0);   // 0.4.0: Ctrl+left-click = the row's "All"
            var icon = new GameObject("icon", typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(r.Go.transform, false);
            PlaceIn(icon.transform as RectTransform, 28, 0, 28, 28);
            r.Icon = icon.GetComponent<Image>();
            r.Expand = SmallButton(r.Go.transform, "+", 0, 26);
            r.Label = TextIn(r.Go.transform, 60, 160);
            r.Label.horizontalOverflow = HorizontalWrapMode.Wrap;   // item detail r1: a long name is clipped at its column, not drawn over the next
            r.Label.verticalOverflow = VerticalWrapMode.Truncate;
            r.Count = TextIn(r.Go.transform, 222, 58);
            r.Count.alignment = TextAnchor.MiddleRight;
            r.Quality = Cell(r.Go.transform, ColQualityX, ColQualityW);
            r.Durability = Cell(r.Go.transform, ColDurX, ColDurW);
            r.Stat = Cell(r.Go.transform, ColStatX, ColStatW);
            r.Weight = Cell(r.Go.transform, ColWeightX, ColWeightW);
            r.Rarity = Cell(r.Go.transform, ColRarityX, ColRarityW);
            r.Pin = SmallButton(r.Go.transform, "☆", 560, 24);
            r.Take1 = SmallButton(r.Go.transform, "1", 586, 26);
            r.Take5 = SmallButton(r.Go.transform, "5", 614, 26);
            r.TakeX = SmallButton(r.Go.transform, "X", 642, 26);
            r.TakeStack = SmallButton(r.Go.transform, "All", 670, 34);
            r.Put1 = SmallButton(r.Go.transform, "+1", 706, 34);
            r.Recycle = SmallButton(r.Go.transform, RecycleRules.Label, 742, 38);   // recycle r2
            Hint(r.Recycle, () => RecycleRules.Hint);
            // Item detail r1: hovering the row (not one of its buttons) shows the item's full tooltip (UI/RowHover.cs).
            r.Hover = r.Go.AddComponent<RowHover>();
            r.Hover.Provide = () => HoverOf(r);
            r.Hover.Status = ShowHint;
            int idx = i;
            r.Expand.onClick.AddListener(() => OnExpand(idx));
            r.Pin.onClick.AddListener(() => OnPin(idx));
            r.Take1.onClick.AddListener(() => OnTake(idx, 1));
            r.Take5.onClick.AddListener(() => OnTake(idx, 5));
            r.TakeX.onClick.AddListener(() => OnTake(idx, -1));
            r.TakeStack.onClick.AddListener(() => OnTake(idx, 0));
            r.Put1.onClick.AddListener(() => OnPutOne(idx));
            r.Recycle.onClick.AddListener(() => OnRecycle(idx));
            return r;
        }

        Text Label(string text, int size, Vector2 at, float w, float h, TextAnchor anchor)
        {
            var go = GUIManager.Instance.CreateText(text, panel.transform, TopLeft, TopLeft, Vector2.zero, GUIManager.Instance.AveriaSerifBold,
                size, GUIManager.Instance.ValheimBeige, true, Color.black, w, h, false);
            Place(go.transform as RectTransform, at, w, h);
            var t = go.GetComponent<Text>();
            t.alignment = anchor;
            return t;
        }

        // A detail cell: 13 px, clipped to its column, best-fit down to the small font so a range ("40-100%") still fits.
        Text Cell(Transform parent, float x, float w)
        {
            var t = TextIn(parent, x, w);
            t.fontSize = 13;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = SmallRules.LabelMinFont;
            t.resizeTextMaxSize = 13;
            return t;
        }

        Text TextIn(Transform parent, float x, float w)
        {
            var go = GUIManager.Instance.CreateText("", parent, TopLeft, TopLeft, Vector2.zero, GUIManager.Instance.AveriaSerif,
                14, GUIManager.Instance.ValheimBeige, true, Color.black, w, RowH - 2, false);
            PlaceIn(go.transform as RectTransform, x, 0, w, RowH - 2);
            var t = go.GetComponent<Text>();
            t.alignment = TextAnchor.MiddleLeft;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }

        Button Button(string text, Vector2 at, float w, float h, UnityEngine.Events.UnityAction act)
        {
            var go = GUIManager.Instance.CreateButton(text, panel.transform, TopLeft, TopLeft, Vector2.zero, w, h);
            Place(go.transform as RectTransform, at, w, h);
            var b = go.GetComponent<Button>();
            b.onClick.AddListener(act);
            FitText(go);
            return b;
        }

        Button SmallButton(Transform parent, string text, float x, float w)
        {
            var go = GUIManager.Instance.CreateButton(text, parent, TopLeft, TopLeft, Vector2.zero, w, RowH - 4);
            PlaceIn(go.transform as RectTransform, x, -1, w, RowH - 4);
            FitText(go);
            return go.GetComponent<Button>();
        }

        static void FitText(GameObject button)
        {
            var t = button.GetComponentInChildren<Text>(true);
            if (!t) return;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = SmallRules.LabelMinFont;
            t.resizeTextMaxSize = SmallRules.LabelMaxFont;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
        }

        void Hint(Button b, System.Func<string> text)
        {
            var h = b.gameObject.AddComponent<HoverHint>();
            h.Text = text;
            h.Show = ShowHint;
        }

        void Place(RectTransform rt, Vector2 topLeft, float w, float h)
        {
            if (rt.parent != panel.transform) rt.SetParent(panel.transform, false);
            PlaceIn(rt, topLeft.x, topLeft.y, w, h);
        }

        static void PlaceIn(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = TopLeft;
            rt.pivot = TopLeft;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }
    }
}
