// Section units, step 1: the SECTION GRID. Each run of shelving (ShelfLayout.Runs: the inside racks, then the outside lean-tos) is
// divided on its face into columns of SectionW (1 m) along the run, one per bay of today's layout and counted from the same end, and
// rows of SectionH (1 m) from the run's base up to its top (the eave inside; the lean-to roof's wall edge outside). The strip left
// under the top that is less than a row tall is the run's TOP STRIP: named here (TopStrip) and, where it is at least StripMin tall,
// usable as a plain top board of generic shelving; shorter it stays empty. The section's depth is the run's depth. A run never crosses
// the door walkway (ShelfLayout.InEntry, checked at load), and a section is a part of a run, so no section does either. Pure, no
// Unity; tests/R11Tests.cs.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public struct GridSection
    {
        public int Index, RunIndex, Col, Row;   // Index = position in the grid's list; Col counted as the run's bays are; Row 0 = the floor row
        public float Cx, Cy, Cz, Sx, Sy, Sz;     // the section's box in footprint space (Sy = SectionH; across = the run's depth)
        public float Yaw;                        // the run's facing (as SlotPlace.Yaw)
        public bool Outside;
        public bool Floor => Row == 0;
    }

    public struct TopStrip
    {
        public int RunIndex;
        public float Y0, H;                      // the strip's bottom (the top row's top) and height; H < SectionH
        public bool Usable => H >= SectionGrid.StripMin;
    }

    public sealed class SectionGrid
    {
        public List<Rack> Runs;
        public readonly List<GridSection> Sections = new List<GridSection>();
        public readonly List<TopStrip> Strips = new List<TopStrip>();
        public readonly List<int> ColsOf = new List<int>(), RowsOf = new List<int>(), FirstOf = new List<int>();   // per run

        public const float SectionW = ShelfLayout.ColsPerBay * ShelfLayout.SlotW;   // 1 m: today's bay
        public const float SectionH = 1.0f;
        public const float StripMin = 0.45f;   // a top strip at least this tall takes a board of generic shelving

        public int Count => Sections.Count;
        public int Cols(int run) => ColsOf[run];
        public int Rows(int run) => RowsOf[run];
        public float Base(int run) => Runs[run].BaseY;
        public GridSection At(int run, int col, int row) => Sections[FirstOf[run] + col * RowsOf[run] + row];
        public bool Has(int run, int col, int row) => run >= 0 && run < Runs.Count && col >= 0 && col < ColsOf[run] && row >= 0 && row < RowsOf[run];

        // The top of a run's face: the eave inside, the lean-to roof's wall edge outside (as ShelfLayout.Levels / OutsideLevels).
        public static float TopOf(Rack r, float w, float h) => r.Outside ? Layout.Eave(w, h) - ShelfLayout.LeanRoofDrop : Layout.Eave(w, h);

        public static int RowsFor(Rack r, float w, float h) => Math.Max(0, (int)Math.Floor((TopOf(r, w, h) - r.BaseY) / SectionH + 1e-4f));

        public static SectionGrid Build(List<Rack> runs, float w, float h)
        {
            var g = new SectionGrid { Runs = runs ?? new List<Rack>() };
            for (int ri = 0; ri < g.Runs.Count; ri++)
            {
                var r = g.Runs[ri];
                int cols = r.Cols / ShelfLayout.ColsPerBay, rows = RowsFor(r, w, h);
                g.ColsOf.Add(cols); g.RowsOf.Add(rows); g.FirstOf.Add(g.Sections.Count);
                float top = TopOf(r, w, h);
                g.Strips.Add(new TopStrip { RunIndex = ri, Y0 = r.BaseY + rows * SectionH, H = Math.Max(0f, top - (r.BaseY + rows * SectionH)) });
                for (int c = 0; c < cols; c++)
                    for (int row = 0; row < rows; row++)
                    {
                        // Columns are counted from the door end (+z) on runs along z, as the bays are (ShelfLayout.Places).
                        float along = r.AlongZ ? r.Z1 - (c + 0.5f) * SectionW : r.X0 + (c + 0.5f) * SectionW;
                        float across = r.AlongZ ? (r.X0 + r.X1) / 2f : (r.Z0 + r.Z1) / 2f;
                        var s = new GridSection { Index = g.Sections.Count, RunIndex = ri, Col = c, Row = row, Cy = r.BaseY + (row + 0.5f) * SectionH, Sy = SectionH, Outside = r.Outside };
                        if (r.AlongZ) { s.Cx = across; s.Cz = along; s.Sx = r.Depth; s.Sz = SectionW; s.Yaw = r.FaceX > 0 ? 90f : -90f; }
                        else { s.Cx = along; s.Cz = across; s.Sx = SectionW; s.Sz = r.Depth; s.Yaw = r.FaceZ > 0 ? 0f : 180f; }
                        g.Sections.Add(s);
                    }
            }
            return g;
        }

        // A rectangle of whole sections: `wide` columns from `col`, `tall` rows from `row`, all inside the run.
        public bool Fits(int run, int col, int row, int wide, int tall)
            => wide > 0 && tall > 0 && Has(run, col, row) && Has(run, col + wide - 1, row + tall - 1);
    }
}
