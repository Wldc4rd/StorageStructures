// real-r2 step 2. A DRAWN-SIZE CAP per place type and the BOXED presentation for many kinds sharing one big model, as pure logic
// (no Unity; tests/RealTests2.cs). Why: the measured size log of a full warehouse (252 kinds) showed 125 of 139 shelf kinds drawn
// to the full cell (0.45 m in some axis), so a shelf read as a wall of objects, not a shelf with things on it; and 39 different
// token kinds share one rock-like model (the vanilla Stone drop's exact extents), so whole rack runs were identical lumps.
// THE CAP: per place type a fraction of the cell box and an absolute size; the copy's box becomes min(box, frac x cell, abs) per
// axis, never under MinCap; ShownOrient's never-larger rule still sits under it. The cap is draw-time only (ItemLook.Build): the
// plan, the pick table, the counts and the window never see it. Off ([Display] Size cap) = round 1's drawing exactly.
// THE BOX: among the kinds on SHELF cells of one building, those whose model signature (extents to the millimetre) is shared by
// SharedMin or more kinds AND is big (IsBig) are drawn as a small closed crate on the shelf board (lid and four low sides, five thin
// panels from Layout.Parts) with ONE copy of the model as a sample on the lid, capped at SampleCap: a person keeping 39 kinds of
// deeds with the same look keeps each in its own small box with one on top. The cell, its label and its count are unchanged.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace StorageStructures.Logic
{
    public static class SizeCap
    {
        public const float MinCap = 0.05f;        // never below this in any axis: every copy drawn today is still drawn (never worse)
        public const float SampleCap = 0.12f;     // the sample on a box's lid
        public const int SharedMin = 3;           // kinds sharing one signature before they are boxed
        public const float BigLong = 0.45f, BigSecond = 0.25f;   // "big": longest extent >= 0.45 m and second-longest >= 0.25 m (a lump, not a map or a jewel)
        public const float TokenBoxW = 0.30f, TokenBoxH = 0.20f, TokenBoxD = 0.26f, PanelT = 0.02f;   // the small crate (along, up, across)

        // The place strings the presenter names its builds by (ItemLook.Build's `place`): "<unit id> cell" for a cell, others as is.
        public struct Rule { public string Place; public float Frac, Abs, AbsY; }   // AbsY: real-r3, the absolute for the height alone (0 = Abs)
        public static readonly Rule[] Rules =
        {
            new Rule { Place = "shelf cell",        Frac = 0.62f, Abs = 0.34f },   // a 0.54 x 0.45 x 0.45 cell: 0.28-0.34 m copies leave board around them
            new Rule { Place = "pigeonhole cell",   Frac = 0.85f, Abs = 0.20f },   // a hole a quarter of a metre wide: a hand or two long, air round it
            new Rule { Place = "basket cell",       Frac = 0.65f, Abs = 0.35f },   // a heap of 0.35 m things is a heap
            new Rule { Place = "orebin cell",       Frac = 0.70f, Abs = 0.35f },
            // real-r3 step 3: holes closed (MEASURED drawn sizes over 0.35 m after round 2): bars 0.45 m and meat 0.45 m (Abs 0.45 -> 0.35),
            // a bottle 0.36 m (0.40 -> 0.35), and the hide rack had no rule (a wick drawn 0.51 m wide, scraps 0.43 m): 0.35 across, 0.90 up.
            new Rule { Place = "metalrack cell",    Frac = 0.75f, Abs = 0.35f },   // an ingot 0.35 m long is still a bar on the rack
            new Rule { Place = "larder cell",       Frac = 0.75f, Abs = 0.35f },
            new Rule { Place = "meadrack cell",     Frac = 0.90f, Abs = 0.35f },
            new Rule { Place = "hiderack cell",     Frac = 1.00f, Abs = 0.35f, AbsY = 0.90f },   // a hide hangs full height, nothing is wider than 0.35 m
            new Rule { Place = "producecrate cell", Frac = 1.00f, Abs = 0.30f },   // the heap's sub-boxes; nothing in a crate above 0.3 m
            // real-r4 step 2: gems are small; a tray holds a few of them, each well under a hand's length (was 0.30 m).
            new Rule { Place = "tray cell",         Frac = 1.00f, Abs = 0.20f },
            // real-r4 step 2: the holes a grep of every Build call found (no rule, no exemption): the round-2 bulk units used when
            // Cabinets is off (bin as the ore bin, rail as the hide rack) and the hooks (one copy, or the copies of a bunch).
            new Rule { Place = "bin cell",          Frac = 0.70f, Abs = 0.35f },
            new Rule { Place = "rail cell",         Frac = 1.00f, Abs = 0.35f, AbsY = 0.90f },
            new Rule { Place = "hook",              Frac = 1.00f, Abs = 0.35f },
            // Combined containers: a hung piece of armour no wider than a peg place's share, at most 0.55 m long; a bar as on the rack.
            new Rule { Place = "armourrack cell",   Frac = 1.00f, Abs = 0.35f, AbsY = 0.55f },
            new Rule { Place = "barpile cell",      Frac = 1.00f, Abs = 0.35f },   // each bar already has its own course box (BarStack)
            new Rule { Place = "hook bunch",        Frac = 1.00f, Abs = 0.35f },
            // Family shelves: small things heaped in a tub or laid in a tray (a hand's width at most); bottles standing in a crate.
            new Rule { Place = "tubshelf cell",     Frac = 1.00f, Abs = 0.12f },
            new Rule { Place = "trayshelf cell",    Frac = 1.00f, Abs = 0.12f },
            new Rule { Place = "bottleshelf cell",  Frac = 1.00f, Abs = 0.14f, AbsY = 0.34f },
            // Food and arrows: a hand's width on a board; a joint of meat or a fish hung no longer than 0.30 m; an arrow standing 0.34 m
            // in its quiver, no thicker than 0.07 m; pantry kinds take the tub's rule.
            new Rule { Place = "foodboard cell",    Frac = 1.00f, Abs = 0.14f },
            new Rule { Place = "foodhooks cell",    Frac = 1.00f, Abs = 0.14f, AbsY = 0.30f },
            new Rule { Place = "quivershelf cell",  Frac = 1.00f, Abs = 0.07f, AbsY = 0.34f },
            // Section units: a garment that still hangs on the dresser (no cloth material) no wider than its place's share (0.33 m).
            new Rule { Place = "dresser cell",      Frac = 1.00f, Abs = 0.33f, AbsY = 0.40f },
            // Round 12, the storehouse-store units: each copy already has its own box from StoreUnits.Copies; these are the absolute
            // ceilings: small things (glowing, parts, gems, bolts, bombs, coins) a hand's width; bones and coal a heap's 0.24 m; a helmet,
            // a trophy or a hung tool up to 0.35 m; arrows standing 0.34 m like the quiver's.
            new Rule { Place = "ember cell",        Frac = 1.00f, Abs = 0.12f },
            new Rule { Place = "apothecary cell",   Frac = 1.00f, Abs = 0.16f, AbsY = 0.28f },
            new Rule { Place = "clothrack cell",    Frac = 1.00f, Abs = 0.35f },
            new Rule { Place = "ossuary cell",      Frac = 1.00f, Abs = 0.24f },
            new Rule { Place = "bunker cell",       Frac = 1.00f, Abs = 0.24f },
            new Rule { Place = "smithdrawers cell", Frac = 1.00f, Abs = 0.10f },
            new Rule { Place = "cooper cell",       Frac = 1.00f, Abs = 0.16f },
            new Rule { Place = "brewer cell",       Frac = 1.00f, Abs = 0.14f, AbsY = 0.30f },
            new Rule { Place = "pantry cell",       Frac = 1.00f, Abs = 0.14f },
            new Rule { Place = "fletcher cell",     Frac = 1.00f, Abs = 0.07f, AbsY = 0.34f },
            new Rule { Place = "boltcrate cell",    Frac = 1.00f, Abs = 0.35f },
            new Rule { Place = "bombcrate cell",    Frac = 1.00f, Abs = 0.12f },
            new Rule { Place = "trophyboard cell",  Frac = 1.00f, Abs = 0.35f },
            new Rule { Place = "hoard cell",        Frac = 1.00f, Abs = 0.10f },
            new Rule { Place = "casket cell",       Frac = 1.00f, Abs = 0.12f },
            new Rule { Place = "armourcab cell",    Frac = 1.00f, Abs = 0.35f },
            new Rule { Place = "pallet cell",       Frac = 1.00f, Abs = 0.35f },
            // An idol on its step: three abreast, a foot high at most.
            new Rule { Place = "idolcab cell",      Frac = 1.00f, Abs = 0.16f, AbsY = StoreUnits.IdolH },
            new Rule { Place = "toolwall cell",     Frac = 1.00f, Abs = 0.35f, AbsY = 0.80f },
        };

        // real-r4 step 2: EVERY place a copy is drawn has a rule above or a line here saying why it has none (tests/R4Tests.cs scans
        // every Build call in src/ and fails on a place in neither list). No rule above lets a copy be wider than MaxAcross; only a
        // hung hide may be taller (AbsY).
        public const float MaxAcross = 0.35f, MaxHungY = 0.90f;
        public static readonly string[][] Exempt =
        {
            new[] { "weaponrack cell", "a weapon lies along its rack's rails at its own length (by design)" },
            new[] { "weaponstand cell", "a long weapon stands at its own length and a shield on edge at its own diameter in the stand's own boxes (SectionPose; by design)" },
            new[] { "wornpegs cell",     "a worn thing is drawn at the size it has on the character (WornUnits; the unit follows the item)" },
            new[] { "wornwidepeg cell",  "as the tool pegs" }, new[] { "wornwall cell", "as the tool pegs" }, new[] { "wornwidewall cell", "as the tool pegs" }, new[] { "wornshields cell", "as the tool pegs" },
            new[] { "wornbigwall cell",  "as the tool pegs" }, new[] { "wornlongrack cell", "as the tool pegs" }, new[] { "wornlongwall cell", "as the tool pegs" }, new[] { "worngreatwall cell", "as the tool pegs" }, new[] { "wornrings cell", "a ring at the size it has on a finger (WornUnits.RingScale)" }, new[] { "wornhelms cell", "as the tool pegs" }, new[] { "wornwidehelms cell", "as the tool pegs" }, new[] { "wornlongwall4 cell", "as the tool pegs" }, new[] { "wornlongwall6 cell", "as the tool pegs" }, new[] { "wornbigstand cell", "as the tool pegs" }, new[] { "worntrinkets cell", "as the tool pegs; a pendant or a trinket a hand long at most (RealSize)" },
            new[] { "timbercrib cell", "logs lie full length in the crib (by design)" },
            new[] { "crib cell",       "logs lie full length in the crib (by design; the round-2 crib)" },
            new[] { "gable mount",     "a trophy on its 0.41 m mount board (by design)" },
            new[] { "rafter segment",  "a 2 m bundle of lumber on the ties (by design)" },
            new[] { "lantern",         "our own lantern fixture, sized by LightPlan" },
            new[] { "boxed sample",    "already capped by SampleBox (SampleCap)" },
            new[] { "scrollrack cell", "the scroll rack draws rolls (furniture parts), never an item copy" },
        };
        public static bool IsExempt(string place) { foreach (var e in Exempt) if (e[0] == place) return true; return false; }

        public static bool TryRule(string place, out Rule r)
        {
            foreach (var x in Rules) if (string.Equals(x.Place, place, StringComparison.Ordinal)) { r = x; return true; }
            r = default; return false;
        }

        // The box a copy is fitted into at `place`: min(box, Frac x box, Abs) per axis, floored at MinCap; the box itself when the
        // switch is off, the place has no rule, or the box is degenerate.
        public static (float x, float y, float z) Apply(float sx, float sy, float sz, string place, bool on)
        {
            if (!on || sx <= 0f || sy <= 0f || sz <= 0f || !TryRule(place, out var r)) return (sx, sy, sz);
            var ry = r; if (r.AbsY > 0f) ry.Abs = r.AbsY;
            return (One(sx, r), One(sy, ry), One(sz, r));
        }
        static float One(float s, Rule r) => Math.Max(Math.Min(MinCap, s), Math.Min(s, Math.Min(s * r.Frac, r.Abs)));

        // The model signature: extents to the millimetre, invariant culture.
        public static string Signature(float bx, float by, float bz)
            => string.Format(CultureInfo.InvariantCulture, "{0:F3}x{1:F3}x{2:F3}", bx, by, bz);

        public static bool IsBig(float bx, float by, float bz)
        {
            float a = Math.Max(bx, Math.Max(by, bz)), c = Math.Min(bx, Math.Min(by, bz)), b = bx + by + bz - a - c;
            return a >= BigLong - 1e-6f && b >= BigSecond - 1e-6f;
        }

        // The kinds (by prefab) to draw boxed: those sharing a big signature with at least SharedMin kinds. Empty when off.
        public static HashSet<string> Boxed(IEnumerable<(string prefab, float bx, float by, float bz)> shelfKinds, bool on)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (!on || shelfKinds == null) return set;
            var bySig = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var k in shelfKinds)
            {
                if (string.IsNullOrEmpty(k.prefab) || !IsBig(k.bx, k.by, k.bz)) continue;
                string sig = Signature(k.bx, k.by, k.bz);
                if (!bySig.TryGetValue(sig, out var L)) bySig[sig] = L = new List<string>();
                if (!L.Contains(k.prefab)) L.Add(k.prefab);
            }
            foreach (var L in bySig.Values) if (L.Count >= SharedMin) foreach (var p in L) set.Add(p);
            return set;
        }

        // real-r4 step 3: SHEETS IN CRATES. The pale blue flat patches seen beside the crates in a client were (MEASURED from the live
        // stock and the size log, with the label "Scroll of Enchantment x 72" over them) one modded scroll kind held in 72 stacks: 72
        // shelf cells, each with ONE copy of a 0.84 x 0.18 x 0.84 m model drawn 0.28 m across and lying flat, because its height is
        // 0.211 of its width, just over the flat rule's 0.2. A person keeps a pile of the same papers in a box, not one sheet a
        // shelf place. Rule: a BIG kind (IsBig) that is sheet-like (height under SheetRatio of its larger side) and fills SheetCells or
        // more shelf cells of the building is boxed like the shared-model kinds (crate, card on the front). Off = Boxed as before.
        public const float SheetRatio = 0.25f;
        public const int SheetCells = 4;
        public static bool IsSheet(float bx, float by, float bz) => IsBig(bx, by, bz) && by > 0f && by < SheetRatio * Math.Max(bx, bz) - 1e-6f;
        public static HashSet<string> Boxed(IEnumerable<(string prefab, float bx, float by, float bz)> shelfCells, bool on, bool sheets)
        {
            var list = shelfCells == null ? new List<(string prefab, float bx, float by, float bz)>() : new List<(string prefab, float bx, float by, float bz)>(shelfCells);
            var set = Boxed(list, on);
            if (!on || !sheets) return set;
            var n = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var k in list)
                if (!string.IsNullOrEmpty(k.prefab) && IsSheet(k.bx, k.by, k.bz)) n[k.prefab] = (n.TryGetValue(k.prefab, out var c) ? c : 0) + 1;
            foreach (var kv in n) if (kv.Value >= SheetCells) set.Add(kv.Key);
            return set;
        }

        // A number for "which kinds are boxed", so the presenter redraws the bays whose kinds flipped (never on its own schedule).
        public static int SignatureOf(HashSet<string> boxed)
        {
            if (boxed == null || boxed.Count == 0) return 0;
            var L = new List<string>(boxed); L.Sort(StringComparer.Ordinal);
            unchecked { int h = 17; foreach (var p in L) h = h * 31 + p.GetHashCode(); return h == 0 ? 1 : h; }
        }

        // The small crate's five panels, relative to the CELL's centre (the cell box sx x sy x sz; its floor at -sy/2), the crate's
        // long side along the run: lid on top, four sides under it, standing on the board. Always inside the cell (tests).
        public static List<PartBox> BoxParts(float sx, float sy, float sz, bool runAlongX)
        {
            var L = new List<PartBox>();
            float w = Math.Min(TokenBoxW, (runAlongX ? sx : sz) * 0.9f), d = Math.Min(TokenBoxD, (runAlongX ? sz : sx) * 0.9f), h = Math.Min(TokenBoxH, sy * 0.6f);
            float y0 = -sy / 2f, t = PanelT;
            float a = runAlongX ? w : d, c = runAlongX ? d : w;   // footprint x and z extents
            L.Add(Box(0f, y0 + h - t / 2f, 0f, a, t, c));                                   // lid
            L.Add(Box(0f, y0 + (h - t) / 2f, c / 2f - t / 2f, a, h - t, t));               // +z side
            L.Add(Box(0f, y0 + (h - t) / 2f, -(c / 2f - t / 2f), a, h - t, t));            // -z side
            L.Add(Box(a / 2f - t / 2f, y0 + (h - t) / 2f, 0f, t, h - t, c - 2 * t));       // +x end
            L.Add(Box(-(a / 2f - t / 2f), y0 + (h - t) / 2f, 0f, t, h - t, c - 2 * t));    // -x end
            return L;
        }
        static PartBox Box(float cx, float cy, float cz, float sx, float sy, float sz)
            => new PartBox { Name = Layout.FallbackRoof, Fit = Fit.Panel, Cx = cx, Cy = cy, Cz = cz, Sx = sx, Sy = sy, Sz = sz };

        // The sample's box on the lid, relative to the cell's centre: SampleCap cubed (or smaller in a low cell), standing on the lid.
        public static CopyBox SampleBox(float sx, float sy, float sz)
        {
            float h = Math.Min(TokenBoxH, sy * 0.6f);
            float s = Math.Min(SampleCap, Math.Max(MinCap, Math.Min(Math.Min(sx, sz), sy - h)));
            return new CopyBox { Cx = 0f, Cy = -sy / 2f + h + s / 2f, Cz = 0f, Sx = s, Sy = s, Sz = s, Yaw = 0f };
        }
        public const string SamplePlace = "boxed sample";

        // real-r4 step 4: LID SAMPLES ONLY WHEN THEY TELL SOMETHING. Seen in a client: every crate's lid sample is the same brownish lump
        // (39 hall-room tokens share the Stone model); the picture card on the front now says the kind, so a lump repeated crate after
        // crate adds nothing. Rule: a boxed cell shows its sample only when no OTHER boxed cell of the same bay has the same model
        // signature (a sheet kind, an armour chest alone in its bay keep theirs). `bayBoxedSigs` = the signature of every boxed cell
        // of the bay, this one included. Off ([Display] Lid samples only when different) = a sample on every crate, as round 3.
        public static bool LidSample(IReadOnlyList<string> bayBoxedSigs, string sig, bool on)
        {
            if (!on || bayBoxedSigs == null) return true;
            int n = 0;
            foreach (var x in bayBoxedSigs) if (string.Equals(x, sig, StringComparison.Ordinal)) n++;
            return n <= 1;
        }

        // real-r3 step 2: SAY WHAT IS IN THE CRATE. Each boxed crate carries a small picture card on its front side, the side facing the
        // aisle (the slot's facing yaw: 0 = +z, 90 = +x, as ShelfLayout.Places sets it), showing that kind's own inventory icon: the
        // picture a player already knows from the storage grid, so 39 crates with one rock sample read as 39 different things at a
        // glance. The card stands CardGap in front of the crate's front panel, centred on it, CardSize square (smaller on a small
        // crate), always inside the cell box (so it can never cover a neighbour's label). CardYaw turns the picture to face the aisle
        // (a quad faces a viewer when its forward points away from the viewer: the slot's yaw + 180). Pure; tests/CardTests.cs.
        public const float CardSize = 0.13f, CardGap = 0.004f;
        public static CopyBox CardBox(float sx, float sy, float sz, bool runAlongX, float faceYaw)
        {
            var parts = BoxParts(sx, sy, sz, runAlongX);
            var lid = parts[0];
            float h = lid.Cy + lid.Sy / 2f - (-sy / 2f);                          // the crate's height on the board
            float a = lid.Sx, c = lid.Sz;                                        // its footprint x and z
            float size = Math.Min(CardSize, Math.Min(h * 0.8f, (runAlongX ? a : c) * 0.8f));
            double r = faceYaw * Math.PI / 180.0;
            float fx = (float)Math.Round(Math.Sin(r)), fz = (float)Math.Round(Math.Cos(r));   // the aisle direction (axis-aligned slots)
            float cx = fx * (a / 2f + CardGap), cz = fz * (c / 2f + CardGap);
            return new CopyBox { Cx = cx, Cy = -sy / 2f + h / 2f, Cz = cz, Sx = size, Sy = size, Sz = size, Yaw = CardYaw(faceYaw) };
        }
        public static float CardYaw(float faceYaw) => faceYaw + 180f;

        // IRREGULAR CRATES. A store room is not a grid: each small crate (with its sample and card) sits a little off the cell's centre
        // and a little turned, from a FIXED hash of the kind and its place (ScrollRack.Seed, FNV-1a; never an unseeded random source, never
        // string.GetHashCode), so every client draws the same and a redraw does not jump. Bounds: a turn within MaxTurn degrees; the
        // offset at most OffsetUse of the room the TURNED crate (card included) leaves in the cell's drawn box, so the crate never
        // leaves its cell, and cells never overlap, so no crate overlaps a neighbour. Off = centred and square, as 0.9.9.
        public const float MaxTurn = 7f, OffsetUse = 0.8f, CardDepth = 2f * (CardGap + 0.002f);
        public struct CratePose { public float Dx, Dz, Yaw; }
        public static CratePose Jitter(string prefab, int bay, int cell, float sx, float sy, float sz, bool runAlongX, bool on)
        {
            if (!on) return default;
            uint seed = ScrollRack.Seed(prefab, bay, cell);
            float yaw = MaxTurn * ScrollRack.Jit(seed, 1);
            var (ex, ez) = TurnedFootprint(sx, sy, sz, runAlongX, yaw);
            float rx = Math.Max(0f, (sx - ex) / 2f) * OffsetUse, rz = Math.Max(0f, (sz - ez) / 2f) * OffsetUse;
            return new CratePose { Dx = rx * ScrollRack.Jit(seed, 2), Dz = rz * ScrollRack.Jit(seed, 3), Yaw = yaw };
        }

        // The crate's horizontal extent in building axes (x, z) after a turn of `yaw` degrees, the card in front counted on both sides.
        public static (float x, float z) TurnedFootprint(float sx, float sy, float sz, bool runAlongX, float yaw)
        {
            var lid = BoxParts(sx, sy, sz, runAlongX)[0];
            float a = lid.Sx + (runAlongX ? 0f : CardDepth), c = lid.Sz + (runAlongX ? CardDepth : 0f);
            double r = Math.Abs(yaw) * Math.PI / 180.0;
            float co = (float)Math.Cos(r), si = (float)Math.Sin(r);
            return (a * co + c * si, a * si + c * co);
        }

        // TIGHT LABEL BOX. A boxed cell's pick box was the whole cell (0.50 x 0.495 x 0.60 m in the warehouse) around a crate of
        // 0.30 x 0.20 x 0.26 m (+ a 0.12 m sample): the crosshair named a crate from 0.2-0.3 m off its corner. Now: the drawn crate
        // (turned and offset as drawn, card in front, the sample's height on top) plus LabelMargin a side (none under it), relative to the cell's centre;
        // `sx..sz` = the cell box the presenter draws in (the cell x 0.9), `cellSy` = the cell's own height (its floor).
        public const float LabelMargin = 0.03f;
        public static CopyBox LabelBox(float sx, float sy, float sz, bool runAlongX, CratePose j)
        {
            var (ex, ez) = TurnedFootprint(sx, sy, sz, runAlongX, j.Yaw);
            var lid = BoxParts(sx, sy, sz, runAlongX)[0];
            float top = lid.Cy + lid.Sy / 2f + SampleBox(sx, sy, sz).Sy, bottom = -sy / 2f;
            top += LabelMargin;   // no margin under the crate: it stands on the board
            return new CopyBox { Cx = j.Dx, Cz = j.Dz, Cy = (top + bottom) / 2f, Sx = ex + 2 * LabelMargin, Sy = top - bottom, Sz = ez + 2 * LabelMargin };
        }

    }
}
