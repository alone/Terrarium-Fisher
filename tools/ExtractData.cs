// Developer tool: runs Terraria's own data setup (no window, no world, temporary save folder) and
// writes the facts the Wiki and Bosses tabs need to src/data.txt. See extract.bat.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.Localization;

public static partial class ExtractData
{
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static StreamWriter o;
    static string gameDir;

    public static int Main(string[] args)
    {
        gameDir = args[0];
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            if (name == "Terraria") return Assembly.LoadFrom(Path.Combine(gameDir, "Terraria.exe"));
            Assembly t = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Terraria");
            if (t == null) return null;
            string res = t.GetManifestResourceNames().FirstOrDefault(r => r.EndsWith("." + name + ".dll"));
            if (res == null) return null;
            Assembly have = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name);
            if (have != null) return have;
            using (Stream st = t.GetManifestResourceStream(res)) using (MemoryStream m = new MemoryStream()) { st.CopyTo(m); return Assembly.Load(m.ToArray()); }
        };
        Directory.CreateDirectory(args[2]);
        // Before anything touches Main, which reads the save folder as soon as it loads.
        Assembly.LoadFrom(Path.Combine(gameDir, "Terraria.exe")).GetType("Terraria.Program").GetField("SavePath", All).SetValue(null, args[2]);
        try { Go(args[1], args[2], args[3]); return 0; }
        catch (Exception e) { Console.WriteLine(e); return 1; }
        finally { Console.Out.Flush(); }
    }

    static void Set(Type t, string field, object v) { t.GetField(field, All).SetValue(null, v); }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Go(string output, string temp, string part)
    {
        Terraria.Main.dedServ = true;
        LanguageManager.Instance.SetLanguage(GameCulture.DefaultCulture);
        Terraria.Main main = new Terraria.Main();
        Lang.InitializeLegacyLocalization();
        try { typeof(Terraria.Main).GetMethod("Initialize", All, null, Type.EmptyTypes, null).Invoke(main, null); }
        catch (TargetInvocationException e) { Console.WriteLine("setup stopped early: " + e.InnerException); }
        Console.WriteLine("recipes " + Recipe.numRecipes + ", items " + ItemID.Count + ", npcs " + NPCID.Count);

        using (o = new StreamWriter(output, false, new UTF8Encoding(false)))
        {
            o.NewLine = "\n";
            // Separate parts, so extract.bat can run them side by side.
            if (part == "facts")
            {
                Line("version", typeof(Terraria.Main).Assembly.GetName().Version);
                Step("items", Items); Step("recipes", Recipes); Step("npcs", Npcs); Step("drops", Drops); Step("any", Anywhere);
                Step("fish", Fish); Step("shimmer", Shimmer); Step("sets", Sets); Step("tiles", Tiles); Step("shots", Shots);
            }
            else
            {
                Terraria.Main.netMode = 0; Terraria.Main.myPlayer = 0;
                Terraria.Main.player[0] = player = new Player(); player.active = true;
                if (part == "mobs") Step("mobs", Mobs); else if (part == "moods") Step("moods", Moods); else if (part.StartsWith("arrivals")) { share = part[8] - '0'; Step("arrivals", Arrivals); }
                else if (part.StartsWith("weapons")) Weapons(part[7] - '0', 4, null, output + ".bin");
                else if (part == "angler") Step("angler", Angler); else if (part == "modifiers") Step("modifiers", Modifiers); else if (part == "shops") Step("shops", Shops); else { share = part[4] - '0'; Step("bags", Bags); }
            }
        }
    }

    static int written;
    static void Line(params object[] v) { written++; o.WriteLine(string.Join("\t", v.Select(x => Convert.ToString(x, System.Globalization.CultureInfo.InvariantCulture).Replace('\t', ' ').Replace('\n', ' ').Replace("\r", "")))); }
    static void Step(string what, Action a)
    {
        written = 0;
        try { a(); } catch (Exception e) { Console.WriteLine("!! " + what + ": " + (e.InnerException ?? e)); }
        Console.WriteLine(what + ": " + written + " lines");
    }

    static void Items()
    {
        for (int id = 1; id < ItemID.Count; id++)
        {
            Item i = new Item(); i.SetDefaults(id);
            if (i.type != id || string.IsNullOrEmpty(i.Name)) continue;
            List<string> f = new List<string>();
            Action<string, int> n = (k, v) => { if (v != 0) f.Add(k + "=" + v); };
            Action<string, bool> b = (k, v) => { if (v) f.Add(k); };
            n("dmg", i.damage > 0 ? i.damage : 0); n("crit", i.damage > 0 ? i.crit : 0); n("kb", (int)Math.Round(i.knockBack * 10)); n("use", i.damage > 0 || i.pick > 0 ? i.useAnimation : 0);
            n("mana", i.mana); n("def", i.defense); n("pick", i.pick); n("axe", i.axe * 5); n("ham", i.hammer);
            n("bait", i.bait); n("pole", i.fishingPole); n("life", i.healLife); n("heal", i.healMana); n("buff", i.buffType); n("ammo", i.ammo); n("uses", i.useAmmo);
            n("tile", i.createTile + 1); n("wall", i.createWall + 1); n("tb", i.tileBoost); n("wing", i.wingSlot > 0 ? 1 : 0);
            b("melee", i.melee); b("ranged", i.ranged); b("magic", i.magic); b("summon", i.summon);
            b("whip", i.shoot > 0 && ProjectileID.Sets.IsAWhip[i.shoot]); b("sentry", i.sentry);
            b("head", i.headSlot > 0); b("body", i.bodySlot > 0); b("legs", i.legSlot > 0); b("acc", i.accessory); b("vanity", i.vanity);
            b("cons", i.consumable); b("expert", i.expert); b("quest", i.questItem); b("mount", i.mountType >= 0);
            b("bag", ItemID.Sets.BossBag[id]); b("dye", i.dye > 0);
            Line("item", id, i.Name, ItemID.Search.GetName(id), i.rare, i.value, i.maxStack, string.Join(" ", f));
        }
    }

    static void Recipes()
    {
        foreach (KeyValuePair<int, RecipeGroup> g in RecipeGroup.recipeGroups) Line("group", g.Key, g.Value.GetText(), string.Join(",", g.Value.ValidItems));
        HashSet<int> tiles = new HashSet<int>();
        for (int r = 0; r < Recipe.numRecipes; r++)
        {
            Recipe c = Terraria.Main.recipe[r];
            if (c.createItem.type <= 0) continue;
            List<string> need = new List<string>();
            if (c.needWater) need.Add("Water"); if (c.needHoney) need.Add("Honey"); if (c.needLava) need.Add("Lava");
            if (c.needSnowBiome) need.Add("Snow biome"); if (c.needGraveyardBiome) need.Add("Graveyard"); if (c.needTorchGodsFavor) need.Add("Torch God's Favor");
            if (c.needMechdusa) need.Add("Special seed only"); if (c.crimson) need.Add("Crimson world"); if (c.corruption) need.Add("Corruption world");
            if (c.requiredTile >= 0) tiles.Add(c.requiredTile);
            Line("recipe", c.createItem.type, c.createItem.stack, string.Join(",", c.requiredItem.Where(i => i != null && i.type > 0).Select(i => i.type + ":" + i.stack)),
                string.Join(",", c.acceptedGroups.Where(g => g >= 0)), c.requiredTile, string.Join(", ", need));
        }
        foreach (int t in tiles)
        {
            List<int> items = Enumerable.Range(1, ItemID.Count - 1).Where(i => ContentSamples.ItemsByType.ContainsKey(i) && ContentSamples.ItemsByType[i].createTile == t).ToList();
            Line("station", t, TileID.Search.GetName(t), items.FirstOrDefault());
        }
    }

    static void Npcs()
    {
        for (int id = -65; id < NPCID.Count; id++)
        {
            if (id == 0) continue;
            NPC n = new NPC(); n.SetDefaults(id);
            string name = Lang.GetNPCNameValue(id);
            if (string.IsNullOrEmpty(name)) continue;
            List<string> hp = new List<string>();
            for (int mode = 0; mode < 3; mode++)
            {
                Terraria.Main.GameMode = mode;
                NPC m = new NPC(); m.SetDefaults(id);
                hp.Add(m.lifeMax + "/" + m.damage + "/" + m.defense);
            }
            Terraria.Main.GameMode = 0;
            List<string> where = new List<string>();
            try
            {
                BestiaryEntry e = Terraria.Main.BestiaryDB.FindEntryByNPCID(id);
                foreach (IBestiaryInfoElement el in e.Info)
                    if (el is SpawnConditionBestiaryInfoElement || el is SpawnConditionBestiaryOverlayInfoElement)
                    {
                        MethodInfo key = el.GetType().GetMethod("GetDisplayNameKey", All);
                        if (key != null) where.Add(Language.GetTextValue((string)key.Invoke(el, null)));
                    }
            }
            catch (Exception) { }
            Line("npc", id, name, n.type, Terraria.Main.npcFrameCount[n.type], n.boss ? 1 : 0, n.townNPC ? 1 : 0, n.friendly ? 1 : 0, string.Join(" ", hp), string.Join(", ", where.Distinct()), id > 0 ? NPCID.Sets.BossHeadTextures[id] : -1);
        }
    }

    static void Drops()
    {
        for (int id = -65; id < NPCID.Count; id++)
        {
            List<IItemDropRule> rules = Terraria.Main.ItemDropsDB.GetRulesForNPCID(id, false);
            if (rules == null || rules.Count == 0) continue;
            List<DropRateInfo> list = new List<DropRateInfo>();
            foreach (IItemDropRule r in rules) r.ReportDroprates(list, new DropRateInfoChainFeed(1f));
            foreach (DropRateInfo d in list)
            {
                string[] when = d.conditions == null ? new string[0] : d.conditions.Select(c => Describe(c)).Distinct().ToArray();
                if (when.Contains(null)) continue;
                Line("drop", id, d.itemId, d.stackMin, d.stackMax, d.dropRate.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture), string.Join(", ", when.Where(w => w != "")));
            }
        }
    }

    // Drops any enemy can give in the right place, such as souls, biome keys and some yoyos.
    static void Anywhere()
    {
        List<IItemDropRule> rules = (List<IItemDropRule>)typeof(ItemDropDatabase).GetField("_globalEntries", All).GetValue(Terraria.Main.ItemDropsDB);
        List<DropRateInfo> list = new List<DropRateInfo>();
        foreach (IItemDropRule r in rules) r.ReportDroprates(list, new DropRateInfoChainFeed(1f));
        foreach (DropRateInfo d in list)
            Line("any", d.itemId, d.dropRate.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture), string.Join(", ", (d.conditions ?? new List<IItemDropRuleCondition>()).Select(c => Describe(c) ?? c.GetType().Name)));
    }

    static readonly Dictionary<string, string> words = new Dictionary<string, string>
    {
        { "NotExpert", "Normal mode" }, { "IsExpert", "Expert mode" }, { "IsMasterMode", "Master mode" }, { "LegacyHack_IsBossAndNotExpert", "Normal mode" },
        { "PumpkinMoonDropGatingChance", "Better in later waves" }, { "FrostMoonDropGatingChance", "Better in later waves" }, { "PumpkinMoonDropGateForTrophies", "Later waves" }, { "FrostMoonDropGateForTrophies", "Later waves" },
        { "WindyEnoughForKiteDrops", "Windy day" }, { "NotRemixSeedHardmode", "Hardmode" }, { "IsHardmode", "Hardmode" }, { "NotRemixSeedEasymode", "Before Hardmode" }, { "Easymode", "Before Hardmode" },
        { "DownedPlantera", "After Plantera" }, { "DownedAllMechBosses", "After all mechanical bosses" }, { "BeatAnyMechBoss", "After any mechanical boss" }, { "FirstTimeKillingPlantera", "First kill" },
        { "IsBloodMoonAndNotFromStatue", "Blood Moon" }, { "RedHatSkeletron", "Red hat Skeletron" }, { "NamedNPC", "Rare named enemy" }, { "IsCorruptionAndNotExpert", "Corruption world, Normal mode" }, { "IsCrimsonAndNotExpert", "Crimson world, Normal mode" },
        { "EmpressOfLightIsGenuinelyEnraged", "Fought entirely by day" }, { "IsChristmas", "Christmas" }, { "FromCertainWaveAndAbove", "Wave 15 or later" },
        { "MechanicalBossesDummyCondition", "Hardmode" }, { "HalloweenWeapons", "Halloween" }, { "HalloweenGoodieBagDrop", "Halloween" }, { "XmasPresentDrop", "Christmas" },
        { "JungleKeyCondition", "Hardmode Jungle" }, { "CorruptKeyCondition", "Hardmode Corruption" }, { "CrimsonKeyCondition", "Hardmode Crimson" }, { "HallowKeyCondition", "Hardmode Hallow" },
        { "FrozenKeyCondition", "Hardmode Snow biome" }, { "DesertKeyCondition", "Hardmode Desert" }, { "LivingFlames", "Hardmode Underworld" }, { "PirateMap", "Hardmode Ocean" },
        { "SoulOfLight", "Underground Hallow, Hardmode" }, { "SoulOfNight", "Underground Corruption or Crimson, Hardmode" }, { "YoyoCascade", "Underworld, after Skeletron, before Hardmode" },
        { "YoyosAmarok", "Hardmode Snow biome" }, { "YoyosYelets", "Hardmode Jungle, after any mechanical boss" }, { "YoyosHelFire", "Hardmode Underworld" },
        { "NotFromStatue", "" }, { "DontStarveIsNotUp", "" }, { "NotDropExtraGel", "" }, { "LegacyHack_IsABoss", "" }, { "NotMasterMode", "" }, { "MissingTwin", "" }, { "NotRemixSeed", "" }, { "TenthAnniversaryIsNotUp", "" },
    };

    // The words for a condition, "" when it says nothing useful, null for secret seeds and rules that never apply.
    static string Describe(IItemDropRuleCondition c) { string w; return words.TryGetValue(c.GetType().Name, out w) ? w : null; }

    static void Fish()
    {
        object db = typeof(Terraria.Main).GetField("FishDropsDB", All).GetValue(null);
        Type popType = typeof(Terraria.Main).Assembly.GetType("Terraria.GameContent.FishDropRules.GameContentFishDropPopulator");
        object pop = Activator.CreateInstance(popType, All, null, popType.GetConstructors(All).First(c => !c.IsStatic).GetParameters().Length == 0 ? new object[0] : new[] { Activator.CreateInstance(db.GetType()) }, null);
        popType.GetMethod("Populate", All).Invoke(pop, null);
        object list = null;
        Dictionary<object, string> names = new Dictionary<object, string>();
        for (Type t = popType; t != null && t != typeof(object); t = t.BaseType)
            foreach (FieldInfo f in t.GetFields(All | BindingFlags.DeclaredOnly))
            {
                object v = f.IsStatic ? f.GetValue(null) : f.GetValue(pop);
                if (v == null) continue;
                if (v.GetType() == db.GetType()) list = v; else if (!(v is Array) && !names.ContainsKey(v)) names[v] = f.Name;
            }
        foreach (Type t in popType.BaseType.GetNestedTypes(All)) foreach (FieldInfo f in t.GetFields(All)) if (f.IsStatic) { object v = f.GetValue(null); if (v != null && !names.ContainsKey(v)) names[v] = f.Name; }
        foreach (object rule in (IEnumerable)list.GetType().GetField("_rules", All).GetValue(list))
        {
            Func<string, object> g = n => rule.GetType().GetField(n, All).GetValue(rule);
            string conds = string.Join(",", ((Array)g("Conditions")).Cast<object>().Select(c => names.ContainsKey(c) ? names[c] : c.GetType().Name));
            string rarity = names.ContainsKey(g("Rarity")) ? names[g("Rarity")] : "";
            foreach (int item in (int[])g("PossibleItems")) if (item > 0) Line("fish", item, rarity, conds);
        }
        Line("questfish", string.Join(",", Terraria.Main.anglerQuestItemNetIDs));
    }

    static void Shimmer()
    {
        for (int i = 1; i < ItemID.Count; i++) if (ItemID.Sets.ShimmerTransformToItem[i] > 0) Line("shimmer", i, ItemID.Sets.ShimmerTransformToItem[i]);
    }

    static void Sets()
    {
        FieldInfo all = typeof(ArmorSetBonuses).GetFields(All).First(x => x.IsStatic && typeof(IEnumerable).IsAssignableFrom(x.FieldType) && (x.FieldType.IsArray || x.FieldType.IsGenericType && x.FieldType.GetGenericArguments()[0] == typeof(ArmorSetBonus)));
        foreach (object x in (IEnumerable)all.GetValue(null))
        {
            ArmorSetBonus b = x as ArmorSetBonus;
            if (b != null) Line("set", b.Head, b.Body, b.Legs, b.Description == null ? "" : b.Description.Key);
        }
    }

    // ---- shops: stock them under thousands of random world states and see what each item always needs

    static Player player; static readonly Random rng = new Random(1);

    static void Shops()
    {
        for (int i = 0; i < Terraria.Main.npc.Length; i++) Terraria.Main.npc[i] = new NPC();

        // every on/off switch a shop could look at
        List<KeyValuePair<string, Action<bool>>> flags = new List<KeyValuePair<string, Action<bool>>>();
        Action<string, Action<bool>> add = (n, a) => flags.Add(new KeyValuePair<string, Action<bool>>(n, a));
        foreach (string f in new[] { "hardMode", "dayTime", "bloodMoon", "eclipse", "xMas", "halloween", "raining" })
        { FieldInfo fi = typeof(Terraria.Main).GetField(f, All); if (fi != null) add(f, v => fi.SetValue(null, v)); }
        foreach (FieldInfo fi in typeof(NPC).GetFields(All).Where(x => x.IsStatic && x.FieldType == typeof(bool) && (x.Name.StartsWith("downed") || x.Name.StartsWith("saved") || x.Name.StartsWith("unlocked") || x.Name.StartsWith("combatBook"))))
        { FieldInfo k = fi; add(k.Name, v => k.SetValue(null, v)); }
        foreach (PropertyInfo pi in typeof(Player).GetProperties(All).Where(x => x.Name.StartsWith("Zone") && x.PropertyType == typeof(bool) && x.CanWrite))
        { PropertyInfo k = pi; add(k.Name, v => k.SetValue(player, v, null)); }
        add("crimson", v => WorldGen.crimson = v);
        int[] town = Enumerable.Range(1, NPCID.Count - 1).Where(t => { NPC n = new NPC(); n.SetDefaults(t); return n.townNPC; }).ToArray();

        Dictionary<int, NPC> people = town.ToDictionary(x => x, x => { NPC n = new NPC(); n.SetDefaults(x); return n; });
        NPC nobody = new NPC();
        Item musket = new Item(), empty = new Item(); musket.SetDefaults(ItemID.Musket);

        int silent = 0; string firstError = null;
        for (int type = 1; type < 40; type++)
        {
            Dictionary<int, int> seen = new Dictionary<int, int>(), price = new Dictionary<int, int>();
            Dictionary<int, int[]> withFlag = new Dictionary<int, int[]>(); Dictionary<int, int> moons = new Dictionary<int, int>();
            Dictionary<int, HashSet<int>> needsNpc = new Dictionary<int, HashSet<int>>();
            for (int round = 0; round < 500; round++)
            {
                bool[] state = flags.Select(x => rng.Next(2) == 0).ToArray();
                for (int k = 0; k < flags.Count; k++) flags[k].Value(state[k]);
                Terraria.Main.moonPhase = rng.Next(8); Terraria.Main.time = rng.Next(30000);
                player.statLifeMax = rng.Next(100, 501); player.statManaMax = rng.Next(20, 201);
                HashSet<int> present = new HashSet<int>(); int slot = 0;
                for (int k = 0; k < town.Length + 1; k++) Terraria.Main.npc[k] = nobody;
                foreach (int t in town) if (rng.Next(2) == 0) { present.Add(t); Terraria.Main.npc[slot++] = people[t]; people[t].active = true; }
                player.inventory[10] = rng.Next(3) == 0 ? musket : empty;
                player.position = new Microsoft.Xna.Framework.Vector2(rng.Next(3) * 30000 + 2000, 3000);
                Chest c = Chest.CreateShop();
                try { c.SetupShop(type); } catch (Exception e) { silent++; if (firstError == null) firstError = "shop " + type + ": " + e.Message + " " + e.StackTrace.Split('\n')[0]; continue; }
                foreach (Item i in c.item.Where(i => i != null && i.type > 0).GroupBy(i => i.type).Select(g => g.First()))
                {
                    int[] w;
                    if (!withFlag.TryGetValue(i.type, out w)) { withFlag[i.type] = w = new int[flags.Count]; seen[i.type] = 0; moons[i.type] = 0; needsNpc[i.type] = new HashSet<int>(present); }
                    seen[i.type]++; moons[i.type] |= 1 << Terraria.Main.moonPhase; needsNpc[i.type].IntersectWith(present);
                    for (int k = 0; k < flags.Count; k++) if (state[k]) w[k]++;
                    price[i.type] = i.shopSpecialCurrency >= 0 ? -(i.shopCustomPrice ?? 0) : (i.shopCustomPrice ?? i.value);
                }
            }
            foreach (int id in seen.Keys.OrderBy(x => x))
            {
                List<string> need = new List<string>();
                if (seen[id] >= 12)
                {
                    for (int k = 0; k < flags.Count; k++) if (withFlag[id][k] == seen[id]) need.Add(flags[k].Key); else if (withFlag[id][k] == 0) need.Add("!" + flags[k].Key);
                    foreach (int t in needsNpc[id]) need.Add("npc:" + t);
                    if (moons[id] != 255) need.Add("moon:" + moons[id]);
                }
                Line("shop", type, id, price[id], seen[id], string.Join(",", need));
            }
        }
        if (firstError != null) Console.WriteLine(silent + " shop runs failed, first: " + firstError);

        Dictionary<int, int> travel = new Dictionary<int, int>();
        foreach (KeyValuePair<string, Action<bool>> f in flags) f.Value(true);
        for (int r = 0; r < 6000; r++)
        {
            Chest.SetupTravelShop();
            foreach (int id in Terraria.Main.travelShop.Where(x => x > 0).Distinct()) travel[id] = (travel.ContainsKey(id) ? travel[id] : 0) + 1;
        }
        foreach (int id in travel.Keys.OrderBy(x => x)) Line("travel", id, (travel[id] / 6000.0).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture));
    }

    // ---- crates and bags: open each one many times and count what falls out

    static int share; // which piece of a part this is: bags1 to bags4 each open a quarter of the bags

    static void Bags()
    {
        List<MethodInfo> open = typeof(Player).GetMethods(All).Where(m => m.Name.StartsWith("Open") && m.GetParameters().Length <= 1).ToList();
        Terraria.Main.showItemText = false; // there is no font to draw it with
        Console.WriteLine("openers: " + string.Join(", ", open.Select(m => m.Name + "(" + string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name)) + ")")));
        int turn = 0;
        foreach (int id in Enumerable.Range(1, ItemID.Count - 1))
        {
            MethodInfo m = null;
            bool crate = ItemID.Sets.IsFishingCrate[id];
            if (!ItemID.Sets.OpenableBag[id] && !crate && !ItemID.Sets.BossBag[id]) continue;
            if (ItemID.Sets.BossBag[id]) m = open.FirstOrDefault(x => x.Name == "OpenBossBag");
            else if (crate) m = open.FirstOrDefault(x => x.Name == "OpenFishingCrate");
            else
            {
                string n = ItemID.Search.GetName(id);
                string want = n == "HerbBag" ? "OpenHerbBag" : n == "GoodieBag" ? "OpenGoodieBag" : n == "Present" ? "OpenPresent" : n == "LockBox" ? "OpenLockBox" : n == "ObsidianLockbox" ? "OpenShadowLockbox" : n == "CanOfWorms" ? "OpenCanofWorms" : n == "Oyster" ? "OpenOyster" : null;
                if (want != null) m = open.FirstOrDefault(x => string.Equals(x.Name, want, StringComparison.OrdinalIgnoreCase));
            }
            if (m == null || turn++ % 4 != share - 1) continue;
            {
                bool boss = ItemID.Sets.BossBag[id];
                Terraria.Main.hardMode = boss || ItemID.Search.GetName(id).EndsWith("Hard");
                Terraria.Main.GameMode = 1; // expert, where boss bags exist
                const int Runs = 1500;
                Dictionary<int, int>[] count = { new Dictionary<int, int>(), new Dictionary<int, int>() }; Dictionary<int, int> lo = new Dictionary<int, int>(), hi = new Dictionary<int, int>();
                bool was = WorldGen.crimson;
                for (int world = 0; world < (boss ? 2 : 1); world++) // some bosses leave different ores and seeds in Crimson worlds
                try
                {
                    WorldGen.crimson = world == 1;
                    for (int r = 0; r < Runs; r++)
                    {
                        foreach (WorldItem w in Terraria.Main.item) if (w.active) w.TurnToAir();
                        for (int k = 0; k < 58; k++) if (player.inventory[k].type != 0) player.inventory[k] = new Item(); // some loot goes straight to the player
                        m.Invoke(player, m.GetParameters().Length == 0 ? null : new object[] { id });
                        foreach (var g in Terraria.Main.item.Where(w => w.active && w.type > 0).Select(w => new { w.type, w.stack }).Concat(player.inventory.Take(58).Where(w => w.type > 0).Select(w => new { w.type, w.stack })).GroupBy(w => w.type))
                        {
                            int stack = g.Sum(w => w.stack); int k = g.Key;
                            count[world][k] = (count[world].ContainsKey(k) ? count[world][k] : 0) + 1;
                            lo[k] = lo.ContainsKey(k) ? Math.Min(lo[k], stack) : stack; hi[k] = hi.ContainsKey(k) ? Math.Max(hi[k], stack) : stack;
                        }
                    }
                }
                catch (Exception e) { Console.WriteLine("bag " + id + ": " + (e.InnerException ?? e).Message + (e.InnerException ?? e).StackTrace.Split('\n')[0]); }
                WorldGen.crimson = was;
                Func<int, int, int> of = (world, k) => count[world].ContainsKey(k) ? count[world][k] : 0;
                foreach (int k in count[0].Keys.Union(count[1].Keys).OrderByDescending(x => of(0, x) + of(1, x)))
                {
                    // "Rare" are pieces of the developers' outfits, a pool that all Hardmode bosses share.
                    int a = of(0, k), b = of(1, k); string when = boss && a + b < Runs / 50 && k != ItemID.PlatinumCoin ? "Rare" : boss && b == 0 ? "Corruption world" : boss && a == 0 ? "Crimson world" : "";
                    Line("bag", id, k, lo[k], hi[k], ((boss && a > 0 && b > 0 ? (a + b) / 2.0 : a + b) / Runs).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture), when);
                }
            }
        }
    }
}
