// 0.4.0 task C. Health, existing-building health and no-spill rules as plain C# (checked in tests/ToughTests.cs).
// Game code read (CLIENT assembly, WearNTear): health lives in the ZDO as an ABSOLUTE value (ZDOVars.s_health, "health"), read with
// GetFloat(s_health, m_health): a never-damaged piece has no key and is full at whatever m_health is. Awake multiplies m_health by
// (1 + worldLevel * Game.m_worldLevelPieceHPMultiplier) AFTER the prefab value. ApplyDamage subtracts and calls the private Destroy
// at <= 0; Destroy runs m_onDestroyed -> Container.OnDestroyed -> DropAllItems (owner only).
using System;

namespace StorageStructures.Logic
{
    public enum SpillMode { KeepWhileHolding = 0, DropInCrates = 1 }

    public static class Toughness
    {
        // Proportional to footprint volume: shed 4x3x4 = 48 m3, storehouse 6x4x8 = 192 (4x), warehouse 10x6x12 = 720 (15x).
        public static readonly float[] DefaultHealth = { 2000f, 8000f, 30000f };
        public const float MinHealthSetting = 100f, MaxHealthSetting = 1000000f;

        // A protected building never goes below this: 1% of its maximum, at least 1 point.
        public static float Floor(float max) => Math.Max(1f, max * 0.01f);

        // New absolute ZDO health when the maximum changes from oldMax to newMax. null stored = no key = full (left alone).
        // The fraction stored/oldMax is kept (clamped to 0..1), so a damaged building keeps its fraction and a full one stays full;
        // the fraction is never lowered. oldMax <= 0 (unknown) keeps the stored value, capped at newMax.
        public static float? Rehealth(float? stored, float oldMax, float newMax)
        {
            if (stored == null) return null;
            float s = stored.Value;
            if (newMax <= 0f) return s;
            if (oldMax <= 0f) return Math.Min(s, newMax);
            float frac = Math.Max(0f, Math.Min(1f, s / oldMax));
            return frac * newMax;
        }

        // Damage WearNTear.ApplyDamage may take. Protected (mode KeepWhileHolding and the building holds items): health stops at Floor.
        public static float AllowedDamage(float current, float damage, float max, bool holdsItems, SpillMode mode)
        {
            if (damage <= 0f || !Protected(holdsItems, mode)) return damage;
            float room = current - Floor(max);
            return room <= 0f ? 0f : Math.Min(damage, room);
        }

        public static bool Protected(bool holdsItems, SpillMode mode) => holdsItems && mode == SpillMode.KeepWhileHolding;

        // The per-size multiplier the game applies in WearNTear.Awake.
        public static float WorldFactor(int worldLevel, float perLevel) => 1f + Math.Max(0, worldLevel) * perLevel;
    }
}
