// 0.6.2. Where sstruct_evacuate puts its crates: OUTSIDE the building, in front of the door, as pure arithmetic (no Unity
// types) checked in tests/CrateTests.cs. 0.6.0/0.6.1 laid them at the building's own position in world axes, which is inside the
// shell: the buildings are solid (Layout.Colliders) and a player cannot get in (the author, from a game client, 2026-12-17).
// Frame: the building's footprint is x in [-W/2, W/2], z in [-D/2, D/2] with the door on the +z face (Layout.cs header); the
// building's yaw turns that frame into the world the same way Layout.Corners does (Unity Ry: x' = x cos + z sin, z' = -x sin + z cos).
// Rows of at most PerRow crates, Spacing apart, centred on the door (x = 0); the first row's centres Clear metres beyond the front
// face, every further row Spacing further AWAY from the building. Height: Lift above the building's base height, as 0.6.0 did.
// Sloped ground is NOT handled (no ground probe): a crate may sit in or above the ground on a slope, as before.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public struct CrateSpot
    {
        public float X, Y, Z;   // world-axis offset from the building's position
        public override string ToString() => $"({X:F2},{Y:F2},{Z:F2})";
    }

    public static class CratePlan
    {
        public const int PerRow = 4;          // crates per row
        public const float Spacing = 1.2f;    // centre to centre, along a row and between rows
        public const float Clear = 1.5f;      // first row's centres this far beyond the outer face of the door wall (>= 1.0 m required)
        public const float Lift = 0.3f;       // above the building's base height

        // Offsets (world axes) for `count` crates beside a building of footprint w x d (metres) turned yawDeg about the vertical.
        public static List<CrateSpot> Positions(float w, float d, float yawDeg, int count)
        {
            var L = new List<CrateSpot>(Math.Max(0, count));
            if (count <= 0) return L;
            double a = yawDeg * Math.PI / 180.0, cy = Math.Cos(a), sy = Math.Sin(a);
            for (int i = 0; i < count; i++)
            {
                int row = i / PerRow, col = i % PerRow, inRow = Math.Min(PerRow, count - row * PerRow);
                float lx = (col - (inRow - 1) / 2f) * Spacing;          // centred on the door
                float lz = d / 2f + Clear + row * Spacing;              // beyond the front (+z) face, rows going away
                L.Add(new CrateSpot { X = (float)(lx * cy + lz * sy), Y = Lift, Z = (float)(-lx * sy + lz * cy) });
            }
            return L;
        }
    }
}
