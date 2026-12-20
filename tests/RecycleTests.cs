// recycle r2: the storage window's Recycle action rules (src/Logic/RecycleRules.cs). Each rule has a check that fails if the
// rule is removed ("RULE:"). Nothing here touches the game or SeneaL Recycle: the inputs are what the bridge would have read from them.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Logic;

static class RecycleTests
{
    static Yield Y(string name, int amount, int max = 50) => new Yield { Name = name, Shown = name, Amount = amount, MaxStack = max };

    static RecycleAsk Ok(params Yield[] gives) => new RecycleAsk
    {
        Offered = true, HasRecipe = true, Known = true, Batches = 1, RecipeAmount = 1, Stack = 1, Stackable = false, Gives = gives.ToList(),
    };

    static StackInfo S(int stack, int q = 1, int dur = -1, RarityInfo r = null) => new StackInfo { Key = "k", Stack = stack, Quality = q, DurabilityPct = dur, Rarity = r ?? RarityInfo.None };

    // A fake store: the item in it, materials landing, a room limit per material and an optional failure to restore.
    // r3: switches that THROW (as a game method patched by another mod might): on the nth Add of a named material, on the UndoAdd of a
    // named material, on RemoveItem, on RestoreItem. A throwing call changes nothing in the store and logs "<op> ... throw".
    sealed class Store : RecycleRules.IOps
    {
        public bool ItemIn = true, RestoreFails, RemoveThrows, RestoreThrows;
        public string ThrowOnAddName, ThrowOnUndoName; public int ThrowOnAddNth = 1;
        public Dictionary<string, int> Landed = new Dictionary<string, int>();
        public Dictionary<string, int> Limit = new Dictionary<string, int>();
        public Dictionary<string, int> AddCalls = new Dictionary<string, int>();
        public List<string> Log = new List<string>();
        public bool RemoveItem()
        {
            if (RemoveThrows) { Log.Add("remove throw"); throw new InvalidOperationException("patched RemoveItem"); }
            Log.Add("remove"); if (!ItemIn) return false; ItemIn = false; return true;
        }
        public int Add(Yield y, int amount)
        {
            AddCalls.TryGetValue(y.Name, out int calls); AddCalls[y.Name] = ++calls;
            if (y.Name == ThrowOnAddName && calls == ThrowOnAddNth) { Log.Add($"add {y.Name} throw"); throw new InvalidOperationException("patched AddItem"); }
            Landed.TryGetValue(y.Name, out int have);
            int cap = Limit.TryGetValue(y.Name, out int l) ? l : int.MaxValue;
            int n = Math.Max(0, Math.Min(amount, cap - have));
            Landed[y.Name] = have + n; Log.Add($"add {y.Name} {n}"); return n;
        }
        public void UndoAdd(Yield y, int amount)
        {
            if (y.Name == ThrowOnUndoName) { Log.Add($"undo {y.Name} throw"); throw new NullReferenceException("patched RemoveItem(name)"); }
            Landed[y.Name] -= amount; Log.Add($"undo {y.Name} {amount}");
        }
        public bool RestoreItem()
        {
            if (RestoreThrows) { Log.Add("restore throw"); throw new InvalidOperationException("patched AddItem"); }
            Log.Add("restore"); if (RestoreFails) return false; ItemIn = true; return true;
        }
    }

    // Execute under test: an exception escaping Execute is a result of its own ("EXECUTE THREW <type>"), so a test fails instead of
    // crashing the run. The product never wants this text; every r3 check also asserts it is absent.
    static string Exec(IList<Yield> gives, Store s)
    {
        try { return RecycleRules.Execute(gives, s); }
        catch (Exception e) { s.Log.Add("EXECUTE THREW"); return "EXECUTE THREW " + e.GetType().Name; }
    }

    public static void Run(Action<bool, string> Check)
    {
        // --- offered at all
        Check(RecycleRules.Offered(true, true, true), "recycle offered: setting on, bridge bound, mod on");
        Check(!RecycleRules.Offered(false, true, true), "RULE recycle offered: the [Recycling] setting off hides the action everywhere");
        Check(!RecycleRules.Offered(true, false, true), "RULE recycle offered: a reflection failure (bridge not bound) hides the action, never allows");
        Check(!RecycleRules.Offered(true, true, false), "RULE recycle offered: the mod's own On false (client off, server AllowRecycle off, another recycler) hides the action");

        // --- refusal order (the mod's own)
        Check(RecycleRules.Refusal(Ok(Y("Wood", 5))) == null, "recycle refusal: a known recipe with a yield is allowed");
        Check(RecycleRules.Refusal(null) != null, "recycle refusal: no ask = refused");
        var off = Ok(Y("Wood", 5)); off.Offered = false; off.OffReason = "The server limits this.";
        Check(RecycleRules.Refusal(off) == "The server limits this.", "RULE recycle refusal: server-off (not Offered) refuses with the mod's own reason even with a yield");
        var raw = Ok(Y("Wood", 5)); raw.Raw = true;
        Check(RecycleRules.Refusal(raw) != null && RecycleRules.Refusal(raw).Contains("raw material"), "RULE recycle refusal: a raw material (the mod's Raw) is refused");
        var noRecipe = Ok(Y("Wood", 5)); noRecipe.HasRecipe = false;
        Check(RecycleRules.Refusal(noRecipe) != null && RecycleRules.Refusal(noRecipe).Contains("No recipe"), "RULE recycle refusal: no recipe");
        var unknown = Ok(Y("Wood", 5)); unknown.Known = false;
        Check(RecycleRules.Refusal(unknown) != null && RecycleRules.Refusal(unknown).Contains("do not know"), "RULE recycle refusal: unknown recipe refused when the mod does not allow unknown");
        unknown.AllowUnknown = true;
        Check(RecycleRules.Refusal(unknown) == null, "recycle refusal: unknown recipe allowed when the mod (client AND server) allows it");
        var magic = Ok(Y("Wood", 5)); magic.Blocked = "Magic or enchanted: turn on \u201cMagic and enchanted items\u201d to recycle it";
        Check(RecycleRules.Refusal(magic) == magic.Blocked, "RULE recycle refusal: the mod's Blocked text (magic) is the refusal, verbatim");
        var station = Ok(Y("Wood", 5)); station.Blocked = "Needs station: Forge";
        Check(RecycleRules.Refusal(station) == "Needs station: Forge", "RULE recycle refusal: the mod's station rule (no station in range) refuses with its text, never quietly allowed");
        var level = Ok(Y("Wood", 5)); level.Blocked = "Needs Forge level 3";
        Check(RecycleRules.Refusal(level) == "Needs Forge level 3", "RULE recycle refusal: the mod's station-level rule refuses with its text");
        var nothing = Ok(); nothing.Batches = 1;
        Check(RecycleRules.Refusal(nothing) != null && RecycleRules.Refusal(nothing).Contains("nothing back"), "RULE recycle refusal: an empty yield is refused");
        var few = Ok(); few.Stackable = true; few.Batches = 0; few.RecipeAmount = 20; few.Stack = 5;
        Check(RecycleRules.Refusal(few) == "Needs at least 20 in the stack.", "recycle refusal: a stackable below one recipe batch says the batch size");
        Check(RecycleRules.Refusal(magic) != null && RecycleRules.Refusal(station) != null, "RULE recycle refusal: a yield never overrides a Blocked text");

        // --- remove amount (the mod's Take)
        var st = Ok(Y("Wood", 2)); st.Stackable = true; st.Batches = 3; st.RecipeAmount = 20; st.Stack = 65;
        Check(RecycleRules.RemoveAmount(st) == 60, "RULE recycle remove amount: a stackable loses whole batches (3 x 20 of 65), the rest stays");
        var one = Ok(Y("Wood", 2)); one.Stack = 1;
        Check(RecycleRules.RemoveAmount(one) == 1, "recycle remove amount: a non-stackable goes whole");
        var ns2 = Ok(Y("Wood", 2)); ns2.Stackable = false; ns2.RecipeAmount = 2; ns2.Batches = 1; ns2.Stack = 1;
        Check(RecycleRules.RemoveAmount(ns2) == 1, "RULE recycle remove amount: a non-stackable with a recipe amount of 2 still goes whole (1), not batches x recipe amount");

        // --- group row
        Check(RecycleRules.GroupUniform(new[] { S(1, 2, 80), S(1, 2, 80) }), "recycle group: identical stacks -> the group row offers it");
        Check(!RecycleRules.GroupUniform(new[] { S(1, 2, 80), S(1, 3, 80) }), "RULE recycle group: differing quality -> no action on the group row");
        Check(!RecycleRules.GroupUniform(new[] { S(1, 2, 80), S(1, 2, 40) }), "RULE recycle group: differing durability -> no action on the group row");
        Check(!RecycleRules.GroupUniform(new[] { S(1, 1, -1, new RarityInfo { Rank = 2, Name = "Rare" }), S(1) }), "RULE recycle group: differing rarity -> no action on the group row");
        Check(!RecycleRules.GroupUniform(new[] { S(20), S(5) }), "RULE recycle group: differing amounts -> no action on the group row");
        Check(!RecycleRules.GroupUniform(new StackInfo[0]) && !RecycleRules.GroupUniform(null), "recycle group: empty = none");

        // --- fit check (all or nothing)
        var gives = new[] { Y("Wood", 50), Y("Stone", 10) };
        Check(RecycleRules.CellsNeeded(gives, null, false) == 2, "recycle fit: 50 wood + 10 stone into an empty store = 2 cells");
        Check(RecycleRules.CellsNeeded(gives, null, true) == 1, "RULE recycle fit: the recycled item's own cell counts as freed (non-stackable leaves whole)");
        Check(RecycleRules.CellsNeeded(new[] { Y("Wood", 51) }, null, false) == 2, "RULE recycle fit: 51 of a 50-stack needs 2 cells (ceil, not floor)");
        Check(RecycleRules.CellsNeeded(new[] { Y("Wood", 50) }, null, false) == 1, "recycle fit: exactly one max stack needs 1 cell");
        Check(RecycleRules.CellsNeeded(new[] { Y("Wood", 30) }, new Dictionary<string, int> { ["Wood"] = 30 }, false) == 0, "RULE recycle fit: room on existing stacks of the material is used first (merge), 0 cells");
        Check(RecycleRules.CellsNeeded(new[] { Y("Wood", 30) }, new Dictionary<string, int> { ["Wood"] = 29 }, false) == 1, "recycle fit: one unit over the merge room needs a cell");
        Check(RecycleRules.Fits(gives, null, 2, false) && !RecycleRules.Fits(gives, null, 1, false), "RULE recycle fit: fits at exactly the cells needed, not at one fewer");
        Check(!RecycleRules.Fits(gives, null, 0, false) && RecycleRules.Fits(gives, null, 1, true), "recycle fit: zero free refuses; the freed cell makes it fit");
        Check(RecycleRules.NoRoom(gives, null, 1, false).Contains("2 free cell(s) needed, 1 free") && RecycleRules.NoRoom(gives, null, 1, false).Contains("Nothing was changed"), "recycle fit: the refusal names the counts and says nothing changed");

        // --- execute: order, all-or-nothing
        var s1 = new Store();
        Check(RecycleRules.Execute(gives, s1) == null && !s1.ItemIn && s1.Landed["Wood"] == 50 && s1.Landed["Stone"] == 10, "recycle execute: item gone, both materials landed");
        Check(s1.Log[0] == "remove" && s1.Log.Skip(1).All(l => l.StartsWith("add")), "RULE recycle execute: the item is removed BEFORE any material is added");
        var s2 = new Store { ItemIn = false };
        Check(RecycleRules.Execute(gives, s2) != null && s2.Landed.Count == 0 && s2.Log.SequenceEqual(new[] { "remove" }), "RULE recycle execute: when the item removal fails nothing is added");
        var s3 = new Store(); s3.Limit["Stone"] = 4;
        string r3 = RecycleRules.Execute(gives, s3);
        Check(r3 != null && r3.Contains("no room for Stone") && s3.ItemIn && s3.Landed["Wood"] == 0 && s3.Landed["Stone"] == 0, "RULE recycle execute: a short add undoes every landed material and puts the item back (store as it was)");
        Check(s3.Log.Contains("undo Wood 50") && s3.Log.Contains("undo Stone 4") && s3.Log.Last() == "restore", "recycle execute: the rollback undoes wood and the partial stone, then restores the item");
        var s4 = new Store(); s4.Limit["Wood"] = 0; s4.RestoreFails = true;
        string r4 = RecycleRules.Execute(gives, s4);
        Check(r4 != null && r4.StartsWith("ITEM LOST"), "recycle execute: a failed restore is said plainly, never hidden");
        var s5 = new Store();
        Check(RecycleRules.Execute(new[] { Y("Wood", 120, 50) }, s5) == null && s5.Landed["Wood"] == 120 && s5.Log.Count(l => l.StartsWith("add")) == 3, "recycle execute: a yield over one max stack is added in max-stack chunks (50, 50, 20)");
        Check(RecycleRules.Execute(new Yield[0], new Store()) != null && RecycleRules.Execute(gives, null) != null, "RULE recycle execute: an empty yield or no store changes nothing and says why");
        var s6 = new Store();
        Check(RecycleRules.Execute(new Yield[0], s6) != null && s6.ItemIn && s6.Log.Count == 0, "RULE recycle execute: an empty yield never removes the item");

        // --- execute, r3: an exception from the store (a game method patched by another mod) after the removal is a rollback, not an item loss
        var x1 = new Store { ThrowOnAddName = "Stone", ThrowOnAddNth = 1 };
        string rx1 = Exec(gives, x1);
        Check(rx1 != null && !rx1.StartsWith("EXECUTE THREW") && x1.ItemIn && x1.Landed.Values.All(v => v == 0), "RULE recycle execute t1: Add throws on the second material after the first landed -> every landed material undone, item back in");
        Check(rx1 != null && !rx1.Contains("nothing was changed") && rx1.Contains("the item is back") && rx1.Contains("Stone") && rx1.Contains("See the log") && rx1.Contains("InvalidOperationException"), "RULE recycle execute t1: after an Add THREW the text never says nothing was changed; it says the item is back, names the material (Stone), the log and the exception type");
        Check(x1.Log.IndexOf("undo Wood 50") > x1.Log.IndexOf("add Stone throw") && x1.Log.Last() == "restore", "recycle execute t1: log order is add, throw, undo, then restore last");
        var x2 = new Store { ThrowOnAddName = "Stone", RestoreFails = true };
        string rx2 = Exec(gives, x2);
        Check(rx2 != null && rx2.StartsWith("ITEM LOST") && rx2.Contains("InvalidOperationException"), "RULE recycle execute t2: Add throws and the restore returns false -> ITEM LOST, naming the exception type");
        var x2b = new Store { ThrowOnAddName = "Stone", RestoreThrows = true };
        string rx2b = Exec(gives, x2b);
        Check(rx2b != null && !rx2b.StartsWith("EXECUTE THREW") && rx2b.StartsWith("ITEM LOST") && x2b.Landed["Wood"] == 0, "RULE recycle execute t2b: Add throws and RestoreItem THROWS -> counted as a failed restore, ITEM LOST, the undo still done");
        var x3 = new Store { ThrowOnUndoName = "Wood" }; x3.Limit["Stone"] = 4;
        string rx3 = Exec(gives, x3);
        Check(rx3 != null && !rx3.StartsWith("EXECUTE THREW") && x3.Log.Contains("undo Wood throw") && x3.Log.Contains("undo Stone 4") && x3.Log.Last() == "restore" && x3.ItemIn, "RULE recycle execute t3: a short add, the first UndoAdd throws -> the second UndoAdd and RestoreItem are still called");
        Check(rx3 != null && !rx3.Contains("nothing was changed") && rx3.Contains("log") && x3.Landed["Wood"] == 50, "RULE recycle execute t3: when an undo threw the text does NOT say nothing was changed; it says materials may be left and names the log");
        var x3b = new Store { ThrowOnAddName = "Stone", ThrowOnUndoName = "Wood" };
        string rx3b = Exec(gives, x3b);
        Check(rx3b != null && !rx3b.StartsWith("EXECUTE THREW") && !rx3b.Contains("nothing was changed") && !rx3b.StartsWith("ITEM LOST") && x3b.ItemIn && x3b.Log.Last() == "restore", "recycle execute t3b: Add throws AND an undo throws -> item back, text neither 'nothing was changed' nor ITEM LOST");
        var x5 = new Store(); x5.Limit["Stone"] = 4;
        string rx5 = Exec(gives, x5);
        Check(rx5 == "The building had no room for Stone; nothing was changed." && x5.ItemIn && x5.Landed.Values.All(v => v == 0), "RULE recycle execute t5: a short add with no exception anywhere still ends exactly '; nothing was changed.'");
        var x4 = new Store { RemoveThrows = true };
        string rx4 = Exec(gives, x4);
        Check(rx4 != null && !rx4.StartsWith("EXECUTE THREW") && !x4.Log.Any(l => l.StartsWith("add")) && x4.Landed.Count == 0, "RULE recycle execute t4: RemoveItem throws -> no Add is called");
        Check(rx4 != null && !rx4.Contains("nothing was changed") && rx4.Contains("log") && rx4.Contains("InvalidOperationException"), "RULE recycle execute t4: after a RemoveItem exception the text does not claim nothing was changed; it names the log and the exception type");

        // --- confirm text
        var box = RecycleRules.Confirm("Bronze sword", 3, 4, 1, new[] { Y("Bronze", 4), Y("Wood", 1) }, null);
        Check(box.Title == "Recycle this item?" && box.Yes == "Recycle" && box.No == "Cancel", "RULE recycle confirm: a confirm box with Recycle / Cancel, every time");
        Check(box.Body.Contains("Destroys 1 Bronze sword (quality 3)") && box.Body.Contains("You get back: 4 Bronze, 1 Wood."), "RULE recycle confirm: says what is destroyed (name, quality, amount) and exactly what comes back");
        Check(!box.Body.Contains("enchantment"), "recycle confirm: no enchantment line without a rarity");
        var ench = RecycleRules.Confirm("Bronze sword", 1, 4, 1, new[] { Y("Bronze", 4) }, "Rare \u27262");
        Check(ench.Body.Contains("Its Rare \u27262 enchantment is lost."), "RULE recycle confirm: an item with a rarity says in one line that its enchantment is lost");
        Check(RecycleRules.Confirm("Wood arrow", 1, 1, 20, new[] { Y("Wood", 4) }, null).Body.StartsWith("Destroys 20 Wood arrow."), "recycle confirm: a quality-1 item that cannot level shows no quality");
        Check(RecycleRules.Done("Bronze sword", 1, new[] { Y("Bronze", 4), Y("Wood", 0) }) == "Recycled 1 Bronze sword into 4 Bronze.", "recycle done line: zero-amount materials are not listed");
    }
}
