// Lag round 4 (0.9.4 test file): the two instructions that let Logic/ChangeHold.cs answer the game's per-stack test.
// The game's placing add, Inventory.AddItem(item, amount, x, y, skip) (decomp/Inventory.cs:40-84), ends with
//     if (Player.m_localPlayerExists) Changed(true, cheatedStateChanged);
// and that flag is read nowhere else in Inventory. After the one load of the flag two instructions are inserted, so the line reads
//     if (ChangeHold.Raise(Player.m_localPlayerExists, this)) Changed(true, cheatedStateChanged);
// Raise gives the flag back unchanged for every inventory except the one whose reload of ours is running (one field compare).
// Nothing is patched on Inventory.Changed, UpdateTotalWeight, GetWeight or m_onChanged, and nothing of another mod's.
// Install runs under the Reload load part: a game whose method is not the one read here fails the part with one ERROR line and
// nothing is patched. The transpiler itself never throws: asked again later (Harmony re-applies every patch when another mod
// patches the same method) and not finding exactly one load of the flag, it changes nothing and no hold is ever set again.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using StorageStructures.Logic;

namespace StorageStructures
{
    public static class ReloadOnce
    {
        static FieldInfo flag;
        static MethodInfo raise;

        public static void Install(Harmony harmony)
        {
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            var target = typeof(Inventory).GetMethod("AddItem", all, null, new[] { typeof(ItemDrop.ItemData), typeof(int), typeof(int), typeof(int), typeof(bool) }, null)
                ?? throw new MissingMethodException("Inventory", "AddItem(item, amount, x, y, skip)");
            flag = typeof(Player).GetField("m_localPlayerExists", all) ?? throw new MissingFieldException("Player", "m_localPlayerExists");
            if (flag.FieldType != typeof(bool) || !flag.IsStatic) throw new MissingFieldException("Player", "m_localPlayerExists (static bool)");
            raise = typeof(ChangeHold).GetMethod(nameof(ChangeHold.Raise), new[] { typeof(bool), typeof(object) }) ?? throw new MissingMethodException("ChangeHold", "Raise");
            // The game's own code, before anyone's patch: the flag must be loaded exactly once in it (its bytes are read; no patch).
            if (ChangeHold.FlagLoads(target.GetMethodBody()?.GetILAsByteArray(), flag.MetadataToken) != 1)
                throw new InvalidOperationException("Inventory.AddItem does not read Player.m_localPlayerExists exactly once");
            harmony.Patch(target, transpiler: new HarmonyMethod(typeof(ReloadOnce), nameof(Rewrite)));
            if (!ChangeHold.Installed) throw new InvalidOperationException("the per-stack test was not found in Inventory.AddItem as patched");
        }

        static bool LoadsFlag(CodeInstruction c) => c != null && c.opcode == OpCodes.Ldsfld && c.operand is FieldInfo f
            && (f == flag || (f.Name == flag.Name && f.DeclaringType == flag.DeclaringType));

        // Never throws. The code as given and Installed = false when the place is not found.
        static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> given = null;
            try
            {
                given = new List<CodeInstruction>(instructions);
                int at = flag == null || raise == null ? -1 : ChangeHold.Place(given.Count, i => LoadsFlag(given[i]));
                if (at < 0) { ChangeHold.Installed = false; ChangeHold.Drop(); return given; }
                var code = new List<CodeInstruction>(given.Count + 2);
                for (int i = 0; i < given.Count; i++)
                {
                    code.Add(given[i]);
                    if (i != at) continue;
                    code.Add(new CodeInstruction(OpCodes.Ldarg_0));        // this (the Inventory)
                    code.Add(new CodeInstruction(OpCodes.Call, raise));    // bool ChangeHold.Raise(bool, object)
                }
                ChangeHold.Installed = true;
                return code;
            }
            catch (Exception)
            {
                ChangeHold.Installed = false; ChangeHold.Drop();
                return given ?? instructions;
            }
        }
    }
}
