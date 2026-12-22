// wow-r1 step 2. CLIENT ONLY, thin glue over CellPick (pure, tested): names the stored item kind under the crosshair in the game's
// own hover line. One component for the whole session (made by the first presenter), no collider, rigid body or networked object:
// every CellPick.Period seconds it takes the main camera's ray, one Physics.Raycast on the solid layers (walls, door leaf, terrain;
// never items or characters) for the reach limit, and asks each nearby presenter's pick table (the cell boxes it already drew, in
// the building's own space) for the nearest box on the ray. In LateUpdate it shows our own label above the crosshair when the game
// hovers our building or nothing (wow-r2; round 1 wrote into the game's hover line, which a UI mod's hover card hides); the game's
// Player.m_hovering and hover text are never touched, so Use still opens the building, and when the game hovers something else
// nothing of ours is shown. Off while the
// storage window is open, when [Display] Item names or Show contents is off, or with no local player. Nothing is allocated per
// frame; the text string is remade only when the picked box changes. A failure is one ERROR line and the component is off for the
// session; the display and storage are unaffected. Not seen running.
using System;
using System.Collections.Generic;
using StorageStructures.Logic;
using UnityEngine;

namespace StorageStructures.Display
{
    public sealed class ItemNameHover : MonoBehaviour
    {
        static ItemNameHover instance;
        static readonly List<ShelfPresenter> presenters = new List<ShelfPresenter>();
        float next;
        bool failed;
        int solidMask;
        // The current pick: which presenter, which box, built from which table revision; the text made for it.
        ShelfPresenter pickedOn;
        int pickedBox = -1, pickedRevision = -1;
        string text;
        GameObject lastHover; bool lastHoverOurs;                  // the game's hover object, looked up once per change

        public static void Register(ShelfPresenter p)
        {
            if (p && !presenters.Contains(p)) presenters.Add(p);
            if (instance || Jotunn.Managers.GUIManager.IsHeadless()) return;
            var go = new GameObject("sstruct_itemnames");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<ItemNameHover>();
        }

        public static void Unregister(ShelfPresenter p) => presenters.Remove(p);

        void Awake()
        {
            try { solidMask = LayerMask.GetMask("piece", "Default", "static_solid", "Default_small", "terrain", "piece_nonsolid", "vehicle"); }
            catch (Exception e) { Fail(e); }
        }

        void Fail(Exception e)
        {
            failed = true;
            enabled = false;
            text = null;
            if (label) label.SetActive(false);
            Plugin.Log.LogError($"Item names: the crosshair name is off for this session ({e.GetType().Name}: {e.Message}); the display and storage are unaffected.");
        }

        void Update()
        {
            if (failed || Time.time < next) return;
            next = Time.time + CellPick.Period;
            try { Pick(); }
            catch (Exception e) { Fail(e); }
        }

        void Pick()
        {
            var player = Player.m_localPlayer;
            var cam = Utils.GetMainCamera();
            bool windowOpen = InventoryGui.IsVisible();
            if (!cam || !CellPick.Active(DisplayConfig.ItemNames.Value, DisplayConfig.Show.Value, windowOpen, player, true)) { pickedOn = null; pickedBox = -1; text = null; return; }
            Vector3 o = cam.transform.position, dir = cam.transform.forward;
            // real-r1: the pick starts where the camera ray passes the player (its distance to the player's eye), so a cell the
            // third-person camera sits in or behind never wins (the label stuck to one kind in a full warehouse).
            // real-r3 step 1: and never a box the eye is inside, or one the ray enters behind the player (CellPick.Nearest, 13 args).
            Vector3 eye = player.GetEyePoint();
            float minDist = Mathf.Max(0f, Vector3.Dot(eye - o, dir));
            bool solid = Physics.Raycast(o, dir, out RaycastHit hit, CellPick.MaxDistance, solidMask);
            float limit = CellPick.Limit(solid, solid ? hit.distance : 0f);
            ShelfPresenter bestP = null; int bestI = -1; float bestD = float.MaxValue;
            for (int k = presenters.Count - 1; k >= 0; k--)
            {
                var p = presenters[k];
                if (!p) { presenters.RemoveAt(k); continue; }
                var table = p.Picks;
                if (table == null || table.Boxes.Count == 0 || !p.isActiveAndEnabled || !p.Drawn) continue;
                // Within reach at all: the camera no farther than the limit plus the building's half diagonal.
                if ((p.transform.position - o).sqrMagnitude > (limit + p.Reach) * (limit + p.Reach)) continue;
                var lo = p.transform.InverseTransformPoint(o);
                var ld = p.transform.InverseTransformDirection(dir);
                var le = p.transform.InverseTransformPoint(eye);
                int i = CellPick.Nearest(table.Boxes, lo.x, lo.y, lo.z, ld.x, ld.y, ld.z, limit, minDist, le.x, le.y, le.z, out float d);
                // real-r5 step D: a bay post in front of the picked box hides it (the label names nothing behind a post).
                if (i >= 0 && CellPick.Blocked(table.Blocks, lo.x, lo.y, lo.z, ld.x, ld.y, ld.z, limit, minDist, le.x, le.y, le.z, d)) i = -1;
                if (i >= 0 && d < bestD) { bestD = d; bestI = i; bestP = p; }
            }
            if (bestP == null) { pickedOn = null; pickedBox = -1; text = null; return; }
            var box = bestP.Picks.Boxes[bestI];
            bool same = bestP == pickedOn && bestI == pickedBox && bestP.Picks.Revision == pickedRevision;
            if (!same || text == null)
            {
                pickedOn = bestP; pickedBox = bestI; pickedRevision = bestP.Picks.Revision;
                string name = null;
                try { name = Localization.instance != null && !string.IsNullOrEmpty(box.Token) ? Localization.instance.Localize(box.Token) : null; } catch { name = null; }
                text = CellPick.Label(bestI, false, text, CellPick.Text(name, box.Token, box.Prefab, box.Key, box.Total));
            }
            // The same box as last time: the string is kept (nothing made per pick).
        }

        // wow-r2: our own small label just above the crosshair (a Text on Jotunn's front canvas, no raycast target), because a UI
        // mod may draw its own hover card and hide the game's hover line, where round 1 wrote the name and nobody could see it.
        // Shown only while a box is picked and the game hovers our building or nothing (CellPick.Show); the game's text is not touched.
        GameObject label; UnityEngine.UI.Text labelText; string labelShown;

        void LateUpdate()
        {
            if (failed) return;
            try
            {
                var player = Player.m_localPlayer;
                bool show = false;
                if (!string.IsNullOrEmpty(text) && player && !CellPick.Covered(InventoryGui.IsVisible(), Menu.IsVisible(), Console.IsVisible(), Minimap.IsOpen(), Hud.IsUserHidden()))
                {
                    var hover = player.GetHoverObject();
                    if (!ReferenceEquals(hover, lastHover)) { lastHover = hover; lastHoverOurs = hover && Warehouse.Is(hover.GetComponentInParent<Container>()); }
                    show = CellPick.Show(text, hover, lastHoverOurs);
                }
                if (!show) { if (label && label.activeSelf) label.SetActive(false); return; }
                if (!label)
                {
                    var gui = Jotunn.Managers.GUIManager.Instance;
                    if (gui == null || !Jotunn.Managers.GUIManager.CustomGUIFront) return;
                    var mid = new Vector2(0.5f, 0.5f);
                    label = gui.CreateText("", Jotunn.Managers.GUIManager.CustomGUIFront.transform, mid, mid, new Vector2(0f, CellPick.LabelUp), gui.AveriaSerifBold, 18, gui.ValheimOrange, true, Color.black, 600f, 28f, false);
                    label.name = "sstruct_itemname";
                    labelText = label.GetComponent<UnityEngine.UI.Text>();
                    if (labelText) { labelText.alignment = TextAnchor.MiddleCenter; labelText.raycastTarget = false; }
                    labelShown = null;
                }
                if (!label.activeSelf) label.SetActive(true);
                if (labelText && !ReferenceEquals(text, labelShown)) { labelText.text = text; labelShown = text; }
            }
            catch (Exception e) { Fail(e); }
        }
    }
}
