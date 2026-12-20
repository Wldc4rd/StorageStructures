// 0.4.0 task C: checks of src/Logic/Toughness.cs.
using System;
using StorageStructures.Logic;

static class ToughTests
{
    public static void Run(Action<bool, string> Check)
    {
        var h = Toughness.DefaultHealth;
        float[] vol = { 4 * 3 * 4, 6 * 4 * 8, 10 * 6 * 12 };
        Check(h[0] == 2000f && h[1] == 8000f && h[2] == 30000f, "defaults: shed 2,000, storehouse 8,000, warehouse 30,000");
        Check(h[1] / h[0] >= vol[1] / vol[0] && h[2] / h[0] >= vol[2] / vol[0], "RULE health at least proportional to footprint volume vs the shed (4x, 15x)");

        Check(Toughness.Rehealth(null, 400f, 2000f) == null, "RULE rehealth: never-damaged building (no ZDO key) left alone = full at the new maximum");
        Check(Toughness.Rehealth(200f, 400f, 2000f) == 1000f, "RULE rehealth: half health stays half (200/400 -> 1000/2000)");
        Check(Toughness.Rehealth(400f, 400f, 2000f) == 2000f, "rehealth: full stays full");
        Check(Toughness.Rehealth(1500f, 2000f, 1000f) == 750f, "rehealth: lowering the setting keeps the fraction (never below its current fraction)");
        Check(Toughness.Rehealth(900f, 400f, 2000f) == 2000f, "rehealth: a stored value above the old maximum is capped at full, not more");
        Check(Toughness.Rehealth(300f, -1f, 2000f) == 300f && Toughness.Rehealth(3000f, -1f, 2000f) == 2000f, "rehealth: unknown old maximum keeps the value, capped");
        float? r = Toughness.Rehealth(100f, 400f, 2000f);
        Check(r != null && r.Value / 2000f >= 100f / 400f - 1e-6f, "RULE rehealth: fraction never lowered");

        Check(Toughness.AllowedDamage(2000f, 5000f, 2000f, true, SpillMode.KeepWhileHolding) == 1980f, "RULE no-spill: holding items, damage stops at 1% (20 of 2,000)");
        Check(Toughness.AllowedDamage(20f, 50f, 2000f, true, SpillMode.KeepWhileHolding) == 0f, "RULE no-spill: at the floor, no further damage");
        Check(Toughness.AllowedDamage(2000f, 5000f, 2000f, false, SpillMode.KeepWhileHolding) == 5000f, "RULE no-spill: an EMPTY building takes full damage (can be destroyed)");
        Check(Toughness.AllowedDamage(2000f, 5000f, 2000f, true, SpillMode.DropInCrates) == 5000f, "RULE no-spill: DropInCrates mode lets it be destroyed");
        Check(Toughness.AllowedDamage(1000f, 100f, 2000f, true, SpillMode.KeepWhileHolding) == 100f, "no-spill: ordinary damage above the floor is unchanged");
        Check(Toughness.Floor(30000f) == 300f && Toughness.Floor(50f) == 1f, "floor: 1% of maximum, at least 1");
        Check(Toughness.WorldFactor(2, 1f) == 3f && Toughness.WorldFactor(0, 1f) == 1f, "world factor as WearNTear.Awake: 1 + level x multiplier");
    }
}
