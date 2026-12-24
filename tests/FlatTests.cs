// real-r3 step 3: flat kinds stand on edge on a shelf (ShownOrient.IsFlat / FitOnEdge / FlatOnEdge) and the drawn-size cap's holes
// are closed (no capped place draws anything above 0.35 m across; a hide 0.90 m tall). Numbers from the MEASURED size log of a full
// warehouse (real-r2, 252 kinds).
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Logic;

static class FlatTests
{
    // Flat shelf kinds from the size log (prefab, x, y, z) and a few that are NOT flat.
    static readonly (string p, float x, float y, float z)[] Flat =
    {
        ("PT_AmberWard", 1.060f, 0.166f, 1.067f), ("ShieldWood", 1.070f, 0.117f, 1.071f), ("ShieldWoodTower", 0.770f, 0.131f, 1.513f),
        ("ShieldThrowingIron_DO", 0.779f, 0.072f, 0.767f), ("ArmorBerserkerChest", 0.312f, 0.054f, 0.368f),
        ("TrinketBronzeStamina", 0.359f, 0.021f, 0.394f), ("PickaxeDualMinerIron_DO", 0.615f, 0.060f, 0.581f),
    };
    static readonly (string p, float x, float y, float z)[] NotFlat =
    {
        ("PT_GemUncutEffect", 0.229f, 0.107f, 0.364f), ("Raspberry", 0.197f, 0.273f, 0.217f), ("ArmorMushroomcallerHelmet_DO", 0.394f, 0.382f, 0.433f), ("PT_HallRoom_Forge_Swamp", 0.530f, 0.321f, 0.502f),
        // Long and thin is not flat: a bar, a key and a map strip stood on their ends under the older rule (against the LARGER side).
        ("Item_GoldBar_RtD", 0.305f, 0.124f, 0.623f), ("PoV_TreasureMap_Meadows", 0.540f, 0.072f, 0.098f), ("CryptKey", 0.314f, 0.069f, 0.835f),
    };

    public static void Run(Action<bool, string> Check)
    {
        Check(Flat.All(f => ShownOrient.IsFlat(f.x, f.y, f.z)) && NotFlat.All(f => !ShownOrient.IsFlat(f.x, f.y, f.z)),
            $"RULE flat: y under {ShownOrient.FlatRatio} of the smaller of x and z = flat (shields, wards, plates); a bar, a key, a map strip; the jewel/gem slab (0.29), berries, helmets and the hall-room rock are not");
        Check(ShownOrient.IsFlat(1f, 0.099f, 0.5f) && !ShownOrient.IsFlat(1f, 0.1f, 0.5f) && !ShownOrient.IsFlat(0.5f, 0.1f, 1f) && ShownOrient.IsFlat(0.5f, 0.099f, 1f), "RULE flat threshold: 0.198 of the smaller side is flat, 0.2 is not (either horizontal axis)");
        // On a shelf with the cap on: stands on edge, inside the capped cell, broad face to the aisle (its x along the run, its thin y across).
        var cell = SizeCap.Apply(0.54f * 0.9f, 0.45f * 0.9f, 0.45f * 0.9f, "shelf cell", true);
        int bad = 0; string first = null;
        foreach (var yaw in new[] { 0f, 90f, -90f, 180f })
            foreach (var f in Flat)
            {
                float sx = cell.x, sz = cell.z;
                if (Math.Abs(Math.IEEERemainder(yaw, 180.0)) > 45.0) { sx = cell.z; sz = cell.x; }   // a side rack's cell is turned
                var pose = ShownOrient.FitOnEdge(f.x, f.y, f.z, sx, cell.y, sz, yaw);
                bool run = Math.Abs(Math.IEEERemainder(yaw, 180.0)) < 45.0;
                float along = run ? pose.FootX : pose.FootZ, across = run ? pose.FootZ : pose.FootX;
                bool ok = pose.Pitch == 90f && pose.Roll == 0f && Math.Abs(pose.Height - f.z) < 1e-5f && pose.Scale <= ShownOrient.MaxNatural
                    && pose.FootX * pose.Scale <= sx + 1e-4f && pose.FootZ * pose.Scale <= sz + 1e-4f && pose.Height * pose.Scale <= cell.y + 1e-4f
                    && Math.Abs(along - f.x) < 1e-4f && Math.Abs(across - f.y) < 1e-4f && ShownOrient.FlatOnEdge(f.x, f.y, f.z, "shelf cell", true);
                if (!ok) { bad++; first ??= $"{f.p} yaw {yaw}: pitch {pose.Pitch} scale {pose.Scale:F3} foot {pose.FootX:F3}x{pose.FootZ:F3} h {pose.Height:F3}"; }
            }
        Check(bad == 0, $"RULE on edge: every measured flat shelf kind stands on edge (pitch 90), its broad face to the aisle, its thin side across the shelf, inside the capped cell, never above natural size ({bad} bad{(first == null ? "" : "; first " + first)})");
        Check(!ShownOrient.FlatOnEdge(1.07f, 0.117f, 1.071f, "shelf cell", false) && !ShownOrient.FlatOnEdge(1.07f, 0.117f, 1.071f, "weaponrack cell", true) && !ShownOrient.FlatOnEdge(1.07f, 0.117f, 1.071f, "producecrate cell", true),
            "RULE on edge switch: off with Size cap off (round 2's drawing), and only on shelf cells (racks, crates, trays keep their own arrangement)");
        // The shield now shows 0.28 m tall instead of lying 0.28 m across the board 3 cm high.
        var sh = ShownOrient.FitOnEdge(1.070f, 0.117f, 1.071f, cell.x, cell.y, cell.z, 0f);
        var lying = ShownOrient.Fit(1.070f, 0.117f, 1.071f, cell.x, cell.y, cell.z, 0f, ShownOrient.MaxNatural);
        Check(sh.Height * sh.Scale > 0.2f && lying.Height * lying.Scale < 0.05f, $"on edge: ShieldWood stands {sh.Height * sh.Scale:F2} m tall (it lay {lying.Height * lying.Scale:F3} m high)");

        // Cap holes closed: every capped place draws nothing over 0.35 m across (the hide rack 0.90 m up only); weapon racks, mounts,
        // rafters stay uncapped by design.
        var cases = new (string place, float x, float y, float z)[] { ("metalrack cell", 0.4f, 0.3f, 0.45f), ("larder cell", 0.4f, 0.3f, 0.45f), ("meadrack cell", 0.4f, 0.36f, 0.4f), ("hiderack cell", 0.43f, 0.45f, 0.9f), ("hiderack cell", 0.43f, 1.2f, 0.9f), ("shelf cell", 0.6f, 0.6f, 0.6f), ("basket cell", 0.6f, 0.6f, 0.6f), ("orebin cell", 0.6f, 0.6f, 0.6f) };
        int over = 0; string firstOver = null;
        foreach (var c in cases)
        {
            var a = SizeCap.Apply(c.x, c.y, c.z, c.place, true);
            float lim = c.place == "hiderack cell" ? 0.90f : 0.35f;
            if (a.x > 0.35f + 1e-5f || a.z > 0.35f + 1e-5f || a.y > lim + 1e-5f) { over++; firstOver ??= $"{c.place}: {a.x:F2} x {a.y:F2} x {a.z:F2}"; }
        }
        Check(over == 0, $"RULE cap holes: no capped place draws over 0.35 m across (a hide 0.90 m up): metal rack, larder, mead rack, hide rack ({over} over{(firstOver == null ? "" : "; first " + firstOver)})");
        var wick = SizeCap.Apply(0.43f, 0.45f, 0.9f, "hiderack cell", true);
        Check(Math.Abs(wick.y - 0.45f) < 1e-5f && Math.Abs(wick.z - 0.35f) < 1e-5f && Math.Abs(wick.x - 0.35f) < 1e-5f, $"cap hide rack: CandleWick's 0.43 x 0.45 x 0.90 box -> 0.35 x 0.45 x 0.35 (it was drawn 0.51 m wide)");
        var off = SizeCap.Apply(0.43f, 0.45f, 0.9f, "hiderack cell", false);
        Check(off.x == 0.43f && off.y == 0.45f && off.z == 0.9f, "RULE cap switch: off = the hide rack's box untouched (round 2)");
    }
}
