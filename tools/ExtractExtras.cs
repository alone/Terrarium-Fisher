// Developer tool, part of ExtractData: what the Angler asks for and pays, and the best modifier for each weapon.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Terraria;
using Terraria.ID;

public static partial class ExtractData
{
    // ---- the Angler: ask him for quests in different worlds, then hand in thousands and count what comes back

    static void Angler()
    {
        typeof(Terraria.Main).GetField("worldSurface", All).SetValue(null, 400.0); // without a surface he skips every fish that lives there
        MethodInfo swap = typeof(Terraria.Main).GetMethod("AnglerQuestSwap", All); FieldInfo at = typeof(Terraria.Main).GetField("anglerQuest", All); int[] fish = Terraria.Main.anglerQuestItemNetIDs;
        Func<bool, bool, bool, HashSet<int>> asks = (late, red, boss) => { Terraria.Main.hardMode = late; WorldGen.crimson = red; NPC.downedBoss1 = boss; HashSet<int> seen = new HashSet<int>(); for (int r = 0; r < 4000; r++) { swap.Invoke(null, null); seen.Add(fish[(int)at.GetValue(null)]); } return seen; };
        HashSet<int> fresh = asks(false, false, false), freshRed = asks(false, true, false), early = asks(false, false, true), earlyRed = asks(false, true, true), hard = asks(true, false, true), hardRed = asks(true, true, true); NPC.downedBoss1 = false; WorldGen.crimson = false;
        foreach (int f in fish) Line("quest", f, early.Contains(f) || earlyRed.Contains(f) ? 0 : 1, !hard.Contains(f) ? "Crimson" : !hardRed.Contains(f) ? "Corruption" : "", (early.Contains(f) || earlyRed.Contains(f)) && !fresh.Contains(f) && !freshRed.Contains(f) ? 1 : 0);

        // Some quests always pay the same thing. The others have a pool that grows.
        Dictionary<int, int> gifts = new Dictionary<int, int>(), from = new Dictionary<int, int>(), late0 = new Dictionary<int, int>(); const int Few = 500;
        foreach (bool late in new[] { false, true })
            for (int q = 1; q <= 110; q++)
                foreach (KeyValuePair<int, int[]> g in Paid(q, late, Few))
                    if (g.Key != ItemID.CopperCoin && g.Value[0] == Few) gifts[q] = g.Key; else if (!(late ? late0 : from).ContainsKey(g.Key)) (late ? late0 : from)[g.Key] = q;
        foreach (KeyValuePair<int, int> g in gifts.OrderBy(x => x.Key)) Line("gift", g.Key, g.Value);

        int[] when = { 1, 50, 150 }; const int Many = 12000; Func<double, string> n = v => v.ToString("0.####", CultureInfo.InvariantCulture);
        Dictionary<int, int[]>[] soft = when.Select(q => Paid(q, false, Many)).ToArray(), harder = when.Select(q => Paid(q, true, Many)).ToArray(); HashSet<int> extras = new HashSet<int>(Paid(gifts.Keys.Min(), true, Many).Keys);
        foreach (int id in from.Keys.Union(late0.Keys).OrderBy(x => x))
        {
            bool late = !from.ContainsKey(id); string kind = id == ItemID.CopperCoin ? "coins" : ContentSamples.ItemsByType[id].bait > 0 ? "bait" : ContentSamples.ItemsByType[id].buffType > 0 && ContentSamples.ItemsByType[id].consumable ? "potion" : extras.Contains(id) ? "decoration" : "main";
            foreach (bool h in kind == "coins" ? new[] { false, true } : new[] { late })
                Line("pay", kind, id, h ? 1 : 0, late ? late0[id] : soft[0].ContainsKey(id) ? 1 : from[id], string.Join(" ", (h ? harder : soft).Select(p => { int[] c; return p.TryGetValue(id, out c) ? n(c[0] / (double)Many) + ":" + c[1] + ":" + c[2] : "0:0:0"; })));
        }
        // Of the seven pieces the Tackle Bag and Cell Phone need, he gives the ones you lack.
        int[] pieces = { ItemID.TackleBox, ItemID.AnglerEarring, ItemID.HighTestFishingLine, ItemID.FishingBobber, ItemID.WeatherRadio, ItemID.FishermansGuide, ItemID.Sextant };
        own = pieces.Take(6).ToArray(); Line("lastpiece", string.Join(",", pieces), string.Join(" ", when.Select(q => { int[] c; return Paid(q, false, Many).TryGetValue(ItemID.Sextant, out c) ? n(c[0] / (double)Many) : "0"; }))); own = new int[0];
    }

    // How often each thing came, with the least and most of it. Coins are counted together, in copper.
    static int[] own = new int[0];
    static Dictionary<int, int[]> Paid(int quest, bool late, int runs)
    {
        MethodInfo pay = typeof(Player).GetMethods(All).First(m => m.Name == "GetAnglerReward" && m.GetParameters().Length == 2); NPC angler = new NPC(); angler.SetDefaults(NPCID.Angler);
        Dictionary<int, int[]> all = new Dictionary<int, int[]>(); Terraria.Main.hardMode = late; Terraria.Main.showItemText = false; // there is no font to draw it with
        for (int r = 0; r < runs; r++)
        {
            foreach (WorldItem w in Terraria.Main.item) if (w.active) w.TurnToAir();
            for (int k = 0; k < 58; k++) if (player.inventory[k].type != 0) player.inventory[k] = new Item();
            for (int k = 0; k < own.Length; k++) player.inventory[20 + k].SetDefaults(own[k]);
            player.anglerQuestsFinished = quest; pay.Invoke(player, new object[] { angler, Terraria.Main.anglerQuestItemNetIDs[r % Terraria.Main.anglerQuestItemNetIDs.Length] });
            foreach (var g in Terraria.Main.item.Where(w => w.active && w.type > 0).Select(w => new { w.type, w.stack }).Concat(player.inventory.Take(58).Where(w => w.type > 0).Select(w => new { w.type, w.stack }))
                .Select(w => w.type >= ItemID.CopperCoin && w.type <= ItemID.PlatinumCoin ? new { type = (int)ItemID.CopperCoin, stack = w.stack * (int)Math.Pow(100, w.type - ItemID.CopperCoin) } : w).GroupBy(w => w.type))
            {
                int[] c; int n = g.Sum(w => w.stack); if (!all.TryGetValue(g.Key, out c)) all[g.Key] = c = new[] { 0, n, n };
                c[0]++; c[1] = Math.Min(c[1], n); c[2] = Math.Max(c[2], n);
            }
        }
        return all;
    }

    // ---- modifiers: try on everything a weapon can get, and keep the one the game itself rates highest,
    // unless rounding makes another one clearly hit harder: Rapid does more for a Chain Gun than Godly

    static void Modifiers()
    {
        MethodInfo can = typeof(Item).GetMethod("GetRollablePrefixes", All), stats = typeof(Item).GetMethod("TryGetPrefixStatMultipliersForItem", All); Type[] kinds = stats.GetParameters().Select(p => p.ParameterType).ToArray(); Dictionary<int, string> used = new Dictionary<int, string>();
        for (int id = 1; id < ItemID.Count; id++)
        {
            Item i = new Item(); i.SetDefaults(id); if (i.type != id || i.damage <= 0 || i.accessory || string.IsNullOrEmpty(i.Name)) continue; int[] all = can.Invoke(i, null) as int[]; if (all == null || all.Length == 0) continue;
            var fits = all.Select(p => { object[] a = new object[kinds.Length]; a[0] = p; for (int k = 1; k < a.Length; k++) a[k] = kinds[k].GetElementType() == typeof(int) ? (object)0 : 1f; bool ok = (bool)stats.Invoke(i, a); // false when rounding would leave a number unchanged
                Item x = new Item(); x.SetDefaults(id); if (ok) x.Prefix(p); return new { p, a, ok, worth = (float)a[10], hurt = x.damage * (1 + (i.summon ? 0 : x.crit + 4) / 100.0) / Math.Max(1, x.useAnimation) * (1 + Math.Min(10, (int)a[9]) / 2.0 / x.damage) }; }).Where(x => x.ok).OrderByDescending(x => Math.Round(x.worth, 3)).ThenByDescending(x => x.hurt).ToList();
            if (fits.Count == 0) continue; double most = fits.Max(x => x.hurt); if (most > fits[0].hurt * 1.07) { var strong = fits.First(x => x.hurt == most); Console.WriteLine("  " + i.Name + ": " + Name(strong.p) + " over " + Name(fits[0].p)); fits.Remove(strong); fits.Insert(0, strong); }
            foreach (var f in fits.Take(2)) if (!used.ContainsKey(f.p)) used[f.p] = string.Join("\t", Enumerable.Range(1, 6).Select(k => (int)Math.Round(((float)f.a[k] - 1) * 100)).Concat(Enumerable.Range(7, 3).Select(k => (int)f.a[k])));
            Line("best", id, fits[0].p, fits.Count > 1 ? fits[1].p : 0);
        }
        foreach (KeyValuePair<int, string> u in used.OrderBy(x => x.Key)) Line(new object[] { "modifier", u.Key, Lang.prefix[u.Key].Value, Name(u.Key) }.Concat(u.Value.Split('\t')).ToArray());
    }

    static string Name(int p) { return typeof(PrefixID).GetFields(All).Where(z => z.IsLiteral && Convert.ToInt32(z.GetRawConstantValue()) == p).Select(z => z.Name).FirstOrDefault() ?? p.ToString(); }
}
