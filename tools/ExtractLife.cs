// Developer tool, part of ExtractData: what the Mobs and NPCs tabs need. Mobs come from the Bestiary and the game's own
// code; how townspeople move in is found by asking the game thousands of times, in worlds with random progress.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Bestiary;
using Terraria.ID;

public static partial class ExtractData
{
    static object Call(Type t, string name, params object[] with) { MethodInfo m = t.GetMethods(All).First(x => x.Name == name && x.GetParameters().Length == with.Length); return m.Invoke(null, with); }
    static string Nums(IEnumerable<int> all) { return string.Join(",", all); }

    static void Mobs()
    {
        Type banners = typeof(Terraria.Main).Assembly.GetType("Terraria.GameContent.BannerSystem"); HashSet<int> buffs = new HashSet<int>();
        int[] watched = { 20, 24, 30, 31, 36, 39, 44, 69, 70, 72, 137, 153, 169, 183, 186, 189, 203, 204, 323, 324, 337, 344 }; // what weapons can do to a mob
        for (int id = -65; id < NPCID.Count; id++)
        {
            if (id == 0) continue; Terraria.Main.GameMode = 0; NPC n = new NPC(); n.SetDefaults(id); if (string.IsNullOrEmpty(Lang.GetNPCNameValue(id))) continue;
            int order; if (!ContentSamples.NpcBestiarySortingId.TryGetValue(id, out order)) order = -1; int stars; if (!ContentSamples.NpcBestiaryRarityStars.TryGetValue(id, out stars)) stars = 0;
            string flavor = ""; bool rare = false, listed = false;
            try
            {
                BestiaryEntry e = Terraria.Main.BestiaryDB.FindEntryByNPCID(id); foreach (IBestiaryInfoElement el in e.Info)
                {
                    if (el is FlavorTextBestiaryInfoElement) flavor = (string)el.GetType().GetField("_key", All).GetValue(el); if (el is RareSpawnBestiaryInfoElement) rare = true;
                    if (el is NPCNetIdBestiaryInfoElement && ((NPCNetIdBestiaryInfoElement)el).NetId == id) listed = true;
                }
            }
            catch (Exception) { }
            HashSet<int> causes = new HashSet<int>(); Terraria.Main.hardMode = true; n.active = true;
            for (int mode = 0; mode < 2 && !n.friendly; mode++) for (int r = 0; r < 60; r++)
            {
                Terraria.Main.GameMode = mode; for (int b = 0; b < player.buffType.Length; b++) { player.buffType[b] = 0; player.buffTime[b] = 0; }
                try { player.StatusFromNPC(n); } catch (Exception) { break; } foreach (int b in player.buffType) if (b > 0) causes.Add(b);
            }
            Terraria.Main.GameMode = 0; Terraria.Main.hardMode = false; List<int> safe = watched.Where(b => b < n.buffImmune.Length && n.buffImmune[b]).ToList(); buffs.UnionWith(causes); buffs.UnionWith(safe);
            int banner = 0, item = 0, kills = 0; try { banner = (int)Call(banners, "NPCtoBanner", n.BannerID()); if (banner > 0) { item = (int)Call(banners, "BannerToItem", banner); kills = ItemID.Sets.KillsToBanner[item]; } } catch (Exception x) { if (id == 1) Console.WriteLine("banners: " + (x.InnerException ?? x).Message); }
            int type = n.type, into = NPCID.Sets.ShimmerTransformToNPC[type], gives = NPCID.Sets.ShimmerTransformToItem[type];
            List<string> f = new List<string>(); Action<string, bool> flag = (k, v) => { if (v) f.Add(k); };
            flag("fly", n.noGravity); flag("ghost", n.noTileCollide); flag("fire", n.lavaImmune); flag("rare", rare); flag("listed", listed); flag("critter", NPCID.Sets.CountsAsCritter[type]); flag("gold", NPCID.Sets.IsGoldCritter[type]);
            flag("shot", NPCID.Sets.ProjectileNPC[type]); flag("pet", NPCID.Sets.IsTownPet[type]); flag("slime", NPCID.Sets.IsTownSlime[type]); flag("bound", NPCID.Sets.BoundTownNPCs[type]); flag("undead", NPCID.Sets.Skeletons[type] || NPCID.Sets.Zombies[type]); flag("inside", NPCID.Sets.DontDropDungeonKeysOrSouls[type]);
            Line("mob", id, order, stars, n.aiStyle, n.width, n.height, (int)n.value, (int)Math.Round(n.knockBackResist * 100), string.Join(" ", f), Nums(safe), Nums(causes), flavor, item, kills, n.catchItem, into, gives, n.townNPC || f.Contains("bound") ? (int)Call(typeof(NPC), "TypeToDefaultHeadIndex", type) : -1, n.townNPC ? NPCID.Sets.AttackType[type] : -1, Look(id), NPCID.Search.GetName(id));
        }
        foreach (int b in buffs.OrderBy(x => x)) Line("buff", b, Lang.GetBuffName(b));
    }

    // How the Bestiary shows it: hidden or not, own colour and see-through-ness, size, which way it's drawn, its picture if it has a special one, and its walk as frame:ticks.
    static string Look(int id)
    {
        NPCID.Sets.NPCBestiaryDrawModifiers d; bool own = NPCID.Sets.NPCBestiaryDrawOffset.TryGetValue(id, out d); NPC n = new NPC { IsABestiaryIconDummy = true }; n.SetDefaults(id); n.IsABestiaryIconDummy = true; List<int> seen = new List<int>();
        int way = own && d.Direction.HasValue ? d.Direction.Value : -1; n.direction = way; n.spriteDirection = own && d.SpriteDirection.HasValue ? d.SpriteDirection.Value : way; if (own) { n.velocity.X = d.Velocity * way; n.wet = d.IsWet; } n.active = true; n.position = new Microsoft.Xna.Framework.Vector2(3000, 3000); n.frame = new Microsoft.Xna.Framework.Rectangle(0, 0, 100, 100);
        string why = "";
        for (int t = 0; t < 900; t++)
        {
            try { Terraria.GameContent.TextureAssets.Npc[n.type] = Stand(100 * Math.Max(1, Terraria.Main.npcFrameCount[n.type])); Terraria.Main.dedServ = false; n.FindFrame(); }
            catch (Exception e) { why = e.GetType().Name + e.StackTrace.Split('\n')[0]; break; }
            finally { Terraria.Main.dedServ = true; }
            seen.Add(n.frame.Y / 100);
        }
        if (own && d.Frame.HasValue) { seen.Clear(); seen.Add(d.Frame.Value); }
        List<string> runs = new List<string>();
        if (seen.Count > 700)
        {
            seen.RemoveRange(0, 300); int lap = Enumerable.Range(1, 400).FirstOrDefault(p => Enumerable.Range(0, seen.Count - p).All(i => seen[i] == seen[i + p])); if (lap == 0) lap = 400; int start = Enumerable.Range(0, lap).FirstOrDefault(i => seen[i] != seen[i + lap - 1]);
            for (int i = 0; i < lap; ) { int j = i; while (j < lap && seen[start + j] == seen[start + i]) j++; runs.Add(seen[start + i] + ":" + (j - i)); i = j; }
        }
        else if (seen.Count == 1) runs.Add(seen[0] + ":60"); if (why != "" && strange++ < 12) Console.WriteLine("look " + id + " " + why);
        return string.Join("\t", own && d.Hide ? 1 : 0, n.color.A == 0 && n.color.R == 0 && n.color.G == 0 && n.color.B == 0 ? "" : n.color.R + "," + n.color.G + "," + n.color.B + "," + n.color.A, n.alpha, (int)Math.Round(n.scale * 100), own ? (int)Math.Round(d.Velocity * 100) : 0, n.spriteDirection, own && d.CustomTexturePath != null ? d.CustomTexturePath : "", string.Join(",", runs));
    }
    static int strange;

    // A picture with nothing but a height, which is all that's needed to work out which frame is shown.
    static readonly Dictionary<int, ReLogic.Content.Asset<Microsoft.Xna.Framework.Graphics.Texture2D>> stands = new Dictionary<int, ReLogic.Content.Asset<Microsoft.Xna.Framework.Graphics.Texture2D>>();
    static ReLogic.Content.Asset<Microsoft.Xna.Framework.Graphics.Texture2D> Stand(int high)
    {
        ReLogic.Content.Asset<Microsoft.Xna.Framework.Graphics.Texture2D> a; if (stands.TryGetValue(high, out a)) return a;
        Type of = typeof(ReLogic.Content.Asset<Microsoft.Xna.Framework.Graphics.Texture2D>), pic = typeof(Microsoft.Xna.Framework.Graphics.Texture2D); object t = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(pic); GC.SuppressFinalize(t);
        foreach (FieldInfo f in pic.GetFields(All)) if (f.FieldType == typeof(int) && f.Name.ToLower().Contains("height")) f.SetValue(t, high); else if (f.FieldType == typeof(int) && f.Name.ToLower().Contains("width")) f.SetValue(t, 100);
        a = (ReLogic.Content.Asset<Microsoft.Xna.Framework.Graphics.Texture2D>)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(of); GC.SuppressFinalize(a);
        foreach (FieldInfo f in of.GetFields(All)) if (f.FieldType == pic) f.SetValue(a, t); else if (f.FieldType.IsEnum) f.SetValue(a, Enum.Parse(f.FieldType, "Loaded"));
        return stands[high] = a;
    }

    static void Moods()
    {

        object db = typeof(ShopHelper).GetField("_database", All).GetValue(Terraria.Main.ShopHelper); IDictionary all = (IDictionary)db.GetType().GetField("_personalityProfiles", All).GetValue(db);
        foreach (int id in all.Keys.Cast<int>().OrderBy(x => x)) foreach (object trait in (IEnumerable)all[id].GetType().GetField("ShopModifiers", All).GetValue(all[id]))
        {
            FieldInfo who = trait.GetType().GetField("NpcId", All), many = trait.GetType().GetField("_preferences", All);
            if (who != null) Line("mood", id, trait.GetType().GetField("Level", All).GetValue(trait), "npc", who.GetValue(trait));
            if (many != null) foreach (object p in (IEnumerable)many.GetValue(trait)) { object place = p.GetType().GetField("Biome", All).GetValue(p); Line("mood", id, p.GetType().GetField("Affection", All).GetValue(p), "biome", place.GetType().GetProperty("NameKey", All).GetValue(place, null)); }
        }
        // Who gets along with whom is only written in code: put two of them next to each other and see what happens to the price.
        ShopHelper shop = Terraria.Main.ShopHelper; Type kind = typeof(Terraria.Main).Assembly.GetType("Terraria.GameContent.Personalities.AllPersonalitiesModifier"), infoType = typeof(Terraria.Main).Assembly.GetType("Terraria.GameContent.Personalities.HelperInfo"); object modifier = Activator.CreateInstance(kind, true); MethodInfo relate = kind.GetMethod("ModifyShopPrice_Relationships", All); FieldInfo price = typeof(ShopHelper).GetField("_currentPriceAdjustment", All);
        int[] town = Enumerable.Range(1, NPCID.Count - 1).Where(t => { NPC n = new NPC(); n.SetDefaults(t); return n.townNPC; }).ToArray(); string wrong = null;
        foreach (int id in town) foreach (int other in town)
        {
            if (id == other) continue; NPC me = new NPC(), friend = new NPC(); me.SetDefaults(id); friend.SetDefaults(other); object info = Activator.CreateInstance(infoType); bool[] near = new bool[NPCID.Count]; near[other] = true;
            infoType.GetField("player", All).SetValue(info, player); infoType.GetField("npc", All).SetValue(info, me); infoType.GetField("NearbyNPCs", All).SetValue(info, new List<NPC> { friend }); infoType.GetField("nearbyNPCsByType", All).SetValue(info, near);
            price.SetValue(shop, 1f); typeof(ShopHelper).GetField("_currentHappiness", All).SetValue(shop, ""); foreach (FieldInfo x in typeof(ShopHelper).GetFields(All)) if (x.FieldType == typeof(NPC)) x.SetValue(shop, me); else if (x.FieldType == typeof(Player)) x.SetValue(shop, player);
            try { relate.Invoke(modifier, new object[] { info, shop }); } catch (Exception x) { if (wrong == null) wrong = (x.InnerException ?? x).ToString(); }
            float f = (float)price.GetValue(shop); if (f != 1f) Line("mood", id, f < .9 ? "Love" : f < 1 ? "Like" : f < 1.1 ? "Dislike" : "Hate", "npc", other);
        }
        if (wrong != null) Console.WriteLine("moods: " + wrong);
        foreach (string f in new[] { "loveValue", "likeValue", "dislikeValue", "hateValue", "LowestPossiblePriceMultiplier", "HighestPossiblePriceMultiplier", "MaxHappinessAchievementPriceMultiplier" }) { FieldInfo x = typeof(ShopHelper).GetField(f, All); Console.WriteLine(f + " " + (x.IsLiteral ? x.GetRawConstantValue() : x.GetValue(Terraria.Main.ShopHelper))); }
    }

    static void Arrivals()
    {
        MethodInfo ask = typeof(Terraria.Main).GetMethod("UpdateTime_SpawnTownNPCs", All); FieldInfo clock = typeof(Terraria.Main).GetField("checkForSpawns", All);
        List<KeyValuePair<string, Action<bool>>> flags = new List<KeyValuePair<string, Action<bool>>>(); Action<string, Action<bool>> add = (n, a) => flags.Add(new KeyValuePair<string, Action<bool>>(n, a));
        foreach (string f in new[] { "hardMode", "xMas" }) { FieldInfo fi = typeof(Terraria.Main).GetField(f, All); add(f, v => fi.SetValue(null, v)); }
        foreach (FieldInfo fi in typeof(NPC).GetFields(All).Where(x => x.IsStatic && x.FieldType == typeof(bool)))
        { FieldInfo k = fi; if (k.Name.StartsWith("unlocked")) k.SetValue(null, false); else if (k.Name.StartsWith("downed") || k.Name.StartsWith("saved") || k.Name.StartsWith("bought") || k.Name.StartsWith("combatBook")) add(k.Name, v => k.SetValue(null, v)); }
        Action<int, int, int> hold = (slot, type, many) => { Item i = new Item(); if (many > 0) { i.SetDefaults(type); i.stack = many; } player.inventory[slot] = i; };
        add("money", v => hold(10, ItemID.SilverCoin, v ? 60 : 0)); add("gun", v => hold(11, ItemID.Musket, v ? 1 : 0)); add("bomb", v => hold(12, ItemID.Bomb, v ? 5 : 0)); add("dye", v => hold(13, ItemID.RedDye, v ? 1 : 0)); add("strangeplant", v => hold(14, ItemID.StrangePlant1, v ? 1 : 0));
        add("crystal", v => player.statLifeMax = v ? 200 : 100); add("gold", v => hold(15, ItemID.GoldCoin, v ? 20 : 0));
        int[] town = Enumerable.Range(1, NPCID.Count - 1).Where(t => { NPC n = new NPC(); n.SetDefaults(t); return n.townNPC; }).ToArray(); Dictionary<int, NPC> people = town.ToDictionary(x => x, x => { NPC n = new NPC(); n.SetDefaults(x); n.active = true; return n; }); NPC nobody = new NPC();
        Terraria.Main.dayTime = true; Terraria.Main.eclipse = false; Terraria.Main.netMode = 0; Terraria.Main.invasionType = 0; string error = null; FieldInfo[] unlocked = typeof(NPC).GetFields(All).Where(x => x.IsStatic && x.FieldType == typeof(bool) && x.Name.StartsWith("unlocked")).ToArray(); int[] neighbours = town.Where(t => !NPCID.Sets.IsTownPet[t] && !NPCID.Sets.IsTownSlime[t] && t != 37 && t != 368 && t != 453 && t != 142).ToArray();
        // Would this person come, in a world with these things done and these people living in it? A few only turn up now and then.
        Func<int, bool[], List<int>, int, bool> comes = (who, state, here, tries) =>
        {
            for (int k = 0; k < flags.Count; k++) flags[k].Value(state[k]); int slot = 0; for (int k = 0; k < Terraria.Main.npc.Length; k++) Terraria.Main.npc[k] = nobody; foreach (int t in here) { people[t].active = true; people[t].homeless = false; Terraria.Main.npc[slot++] = people[t]; }
            for (int i = 0; i < tries; i++)
            {
                foreach (FieldInfo u in unlocked) u.SetValue(null, false); Array.Clear(Terraria.Main.townNPCCanSpawn, 0, Terraria.Main.townNPCCanSpawn.Length); clock.SetValue(null, 10000000); WorldGen.prioritizedTownNPCType = 0;
                try { ask.Invoke(null, null); } catch (Exception e) { if (error == null) error = (e.InnerException ?? e).ToString(); } if (Terraria.Main.townNPCCanSpawn[who]) return true;
            }
            return false;
        };
        for (int at = share - 1; at < town.Length; at += 3) // arrivals1 to arrivals3 each ask about a third of them
        {
            int who = town[at]; HashSet<string> rules = new HashSet<string>(); int tries = who == 208 ? 700 : 1; List<int> all = neighbours.Where(t => t != who).ToList(); if (who == 663) all.AddRange(new[] { 368, 637, 638, 656, 670 });
            for (int round = 0; round < (who == 208 ? 2 : 14); round++)
            {
                bool[] state = flags.Select(x => true).ToArray(); List<int> here = new List<int>(all); if (!comes(who, state, here, tries)) break;
                foreach (int k in Enumerable.Range(0, flags.Count).OrderBy(x => rng.Next())) { state[k] = false; if (!comes(who, state, here, tries)) state[k] = true; } // take away whatever isn't needed
                foreach (int t in all.OrderBy(x => rng.Next())) { here.Remove(t); if (!comes(who, state, here, tries)) here.Add(t); }
                rules.Add(string.Join(",", flags.Where((f, k) => state[k]).Select(f => f.Key).OrderBy(x => x).Concat(new[] { here.Count <= 2 && who != 227 && who != 207 ? string.Join(",", here.OrderBy(x => x).Select(x => "npc:" + x)) : "people:" + here.Count }).Where(x => x != "")));
            }
            Line("arrive", who, string.Join("|", rules.OrderBy(x => x)), rules.Count == 0 ? "never" : "");
        }
        if (error != null) Console.WriteLine("first error: " + error);
    }
}
