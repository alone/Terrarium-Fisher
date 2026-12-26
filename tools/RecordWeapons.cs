// Part of the developer tool: puts every weapon in a player's hands, runs the game's own code and
// writes down where the hand, the weapon and everything it fires are, for the Wiki tab to play back.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

public static partial class ExtractData
{
    const int Floor = 400, Left = 1000, Wide = 260; // in blocks

    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool VirtualProtect(IntPtr at, uint size, uint mode, out uint old);
    static readonly List<object> kept = new List<object>();

    // Some of the game's code needs a screen, a font, lights or a saved player, and none of those are here.
    // Those methods are made to do nothing, only inside this tool while it runs.
    static void Quiet()
    {
        Mute(typeof(CombatText), "NewText", 100); Mute(typeof(Lighting), "AddLight", null); Mute(typeof(Lighting), "GetColor", null); Mute(typeof(Utils), "Width", 0); Mute(typeof(Utils), "Height", 0);
        Mute(typeof(Terraria.Main).Assembly.GetType("Terraria.Graphics.Camera"), "get_SmallerScaledAxis", 600f);
        Mute(typeof(Player), "PlaceThing", null); Mute(typeof(Player), "PayDD2CrystalsBeforeUse", null); Mute(typeof(Terraria.Main), "LoadItem", null); Mute(typeof(Terraria.Main), "GetItemDrawFrame", null);
        Mute(typeof(Terraria.GameContent.Drawing.ParticleOrchestrator), "RequestParticleSpawn", null); Mute(typeof(Terraria.GameContent.Drawing.ParticleOrchestrator), "SpawnParticlesDirect", null); Mute(typeof(Terraria.GameContent.Drawing.ParticleOrchestrator), "BroadcastOrRequestParticleSpawn", null); Mute(typeof(Terraria.GameContent.Drawing.ParticleOrchestrator), "BroadcastParticleSpawn", null);
        foreach (MethodInfo m in typeof(Terraria.GameContent.Achievements.AchievementsHelper).GetMethods(All).Where(x => x.DeclaringType != typeof(object) && x.ReturnType == typeof(void))) Mute(m, null);
        foreach (MethodInfo m in typeof(WorldGen).GetMethods(All).Where(x => x.Name.StartsWith("save") && x.ReturnType == typeof(void))) Mute(m, null);
    }
    static void Mute(Type of, string name, object answer) { foreach (MethodInfo m in of.GetMethods(All).Where(x => x.Name == name && !x.IsGenericMethod)) Mute(m, answer); }
    static void Mute(MethodInfo m, object answer)
    {
        Type back = m.ReturnType; bool box = (back == typeof(Rectangle) || back == typeof(Color)) && m.IsStatic; if (back != typeof(void) && back != typeof(int) && back != typeof(float) && back != typeof(bool) && !box) return;
        List<Type> takes = m.GetParameters().Select(q => q.ParameterType).ToList(); if (!m.IsStatic) takes.Insert(0, m.DeclaringType);
        System.Reflection.Emit.DynamicMethod to = new System.Reflection.Emit.DynamicMethod("Nothing", back, takes.ToArray(), typeof(ExtractData).Module, true); System.Reflection.Emit.ILGenerator il = to.GetILGenerator();
        if (box) { il.DeclareLocal(back); il.Emit(System.Reflection.Emit.OpCodes.Ldloca_S, (byte)0); il.Emit(System.Reflection.Emit.OpCodes.Initobj, back); il.Emit(System.Reflection.Emit.OpCodes.Ldloc_0); }
        if (back == typeof(bool)) il.Emit(System.Reflection.Emit.OpCodes.Ldc_I4_0);
        if (back == typeof(int)) il.Emit(System.Reflection.Emit.OpCodes.Ldc_I4, (int)(answer ?? 0)); if (back == typeof(float)) il.Emit(System.Reflection.Emit.OpCodes.Ldc_R4, (float)(answer ?? 0f)); il.Emit(System.Reflection.Emit.OpCodes.Ret);
        RuntimeMethodHandle h = (RuntimeMethodHandle)typeof(System.Reflection.Emit.DynamicMethod).GetMethod("GetMethodDescriptor", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(to, null); kept.Add(to);
        System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(h); System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle);
        IntPtr a = m.MethodHandle.GetFunctionPointer(), b = h.GetFunctionPointer(); uint old; VirtualProtect(a, 5, 0x40, out old);
        System.Runtime.InteropServices.Marshal.WriteByte(a, 0xE9); System.Runtime.InteropServices.Marshal.WriteInt32(a, 1, b.ToInt32() - a.ToInt32() - 5);
    }

    static void Weapons(int from, int step, string only, string file)
    {
        Quiet(); Counters(); Terraria.Main.gameMenu = false; Terraria.Main.dedServ = true; Terraria.Main.netMode = 0; Terraria.Main.myPlayer = 0; Terraria.Main.showItemText = false; Terraria.Main.GameMode = 0; Terraria.Main.hardMode = true;
        Terraria.Main.maxTilesX = 4200; Terraria.Main.maxTilesY = 1200; Terraria.Main.worldSurface = 600; Terraria.Main.rockLayer = 800; Terraria.Main.dayTime = true; Terraria.Main.time = 20000;
        Terraria.Main.rightWorld = 4200 * 16; Terraria.Main.bottomWorld = 1200 * 16; Terraria.Main.leftWorld = 0; Terraria.Main.topWorld = 0;
        for (int x = Left - 200; x < Left + Wide + 200; x++) for (int y = Floor - 120; y < Floor + 80; y++) { Tile t = new Tile(); if (y >= Floor) { t.active(true); t.type = 1; } Terraria.Main.tile[x, y] = t; }
        for (int i = 0; i < Terraria.Main.npc.Length; i++) Terraria.Main.npc[i] = new NPC { whoAmI = i };
        for (int i = 0; i < Terraria.Main.projectile.Length; i++) Terraria.Main.projectile[i] = new Projectile { whoAmI = i };
        for (int i = 0; i < Terraria.Main.player.Length; i++) if (Terraria.Main.player[i] == null) Terraria.Main.player[i] = new Player();
        for (int i = 0; i < Terraria.Main.dust.Length; i++) Terraria.Main.dust[i] = new Dust { dustIndex = i };
        for (int i = 0; i < Terraria.Main.combatText.Length; i++) if (Terraria.Main.combatText[i] == null) Terraria.Main.combatText[i] = new CombatText();
        film = file == null ? null : new BinaryWriter(File.Create(file));
        int n = 0; done = 0;
        foreach (int id in Enumerable.Range(1, ItemID.Count - 1))
        {
            Item i = new Item(); i.SetDefaults(id);
            if (i.damage <= 0 || i.ammo > 0 || i.useStyle <= 0 || i.pick + i.axe + i.hammer > 0 || i.fishingPole > 0 || i.accessory || string.IsNullOrEmpty(i.Name)) continue;
            if (only != null ? !only.Split(';').Contains(i.Name) : n++ % step != from) continue;
            if (file != null) File.AppendAllText(Path.ChangeExtension(file, "log"), i.Name + "\r\n"); done++; try { Weapon(i, only != null); } catch (Exception e) { Console.WriteLine("!! " + i.Name + ": " + (e.InnerException ?? e)); }
        }
        if (film == null) return;
        Console.WriteLine("memory cleaned " + GC.CollectionCount(0) + " times"); film.Close(); film = null;
    }

    // The path of one projectile or speck of dust, noted three ticks apart.
    class Track { public int Type, Start, Look; public List<int> X = new List<int>(), Y = new List<int>(), Turn = new List<int>(), Frame = new List<int>(), See = new List<int>(), Size = new List<int>(), Reach = new List<int>(); public List<List<Vector2>> Whip; public object Of; }
    static byte B(double v) { return (byte)Math.Max(0, Math.Min(255, (int)Math.Round(v))); }
    static int done; static BinaryWriter film;

    static void Weapon(Item item, bool loud)
    {
        const int Step = 3; int samples = item.summon && !(item.shoot > 0 && ProjectileID.Sets.IsAWhip[item.shoot]) ? 100 : 60;
        foreach (Projectile p in Terraria.Main.projectile) p.active = false;
        foreach (Dust d in Terraria.Main.dust) d.active = false;
        Player me = new Player { whoAmI = 0, active = true, name = "x" }; Terraria.Main.player[0] = me;
        me.statLifeMax = me.statLife = 400; me.statManaMax = me.statMana = 200; me.position = new Vector2((Left + 100) * 16, Floor * 16 - me.height); me.direction = 1;
        for (int k = 0; k < me.inventory.Length; k++) me.inventory[k] = new Item();
        int weapon = item.type; string called = item.Name; item.DD2Summon = false; me.inventory[0] = item;
        if (item.useAmmo > 0) { Item a = new Item(); a.SetDefaults(Enumerable.Range(1, ItemID.Count - 1).First(q => ContentSamples.ItemsByType.ContainsKey(q) && ContentSamples.ItemsByType[q].ammo == item.useAmmo)); a.stack = 9999; me.inventory[54] = a; }
        NPC foe = Terraria.Main.npc[0] = new NPC(); foe.SetDefaults(NPCID.Zombie); foe.whoAmI = 0; foe.active = true; foe.lifeMax = foe.life = 99999999; foe.defense = 0; foe.knockBackResist = 0; Vector2 stand = me.Center + new Vector2(300, 0); foe.Center = stand; foe.position.Y = Floor * 16 - foe.height; Vector2 rest = foe.position;
        Dictionary<string, int> errors = new Dictionary<string, int>(); List<Track> tracks = new List<Track>(), specks = new List<Track>(); Track[] live = new Track[Terraria.Main.projectile.Length], air = new Track[Terraria.Main.dust.Length]; int[] number = new int[live.Length]; List<int> anim = new List<int>(), aim = new List<int>();
        bool whip = item.shoot > 0 && ProjectileID.Sets.IsAWhip[item.shoot]; int longest = Math.Max(1, item.useAnimation), throwUntil = 0; bool flail = false; Vector2 zero = me.Center;
        for (int t = 0; t < samples * Step; t++)
        {
            bool guided = Terraria.Main.projectile.Any(p => p.active && p.aiStyle == 9 && item.channel); Vector2 mouse = stand + new Vector2(0, -2); if (guided && t > 40) mouse += new Vector2((float)(70 * Math.Sin(t * .07)), (float)(-50 + 50 * Math.Cos(t * .07)));
            Terraria.Main.screenPosition = me.Center - new Vector2(400, 300); Terraria.Main.screenWidth = 1200; Terraria.Main.screenHeight = 600; Terraria.Main.mouseX = (int)(mouse.X - Terraria.Main.screenPosition.X); Terraria.Main.mouseY = (int)(mouse.Y - Terraria.Main.screenPosition.Y);
            Tick(t); me.statMana = 200; if (me.inventory[0].type != weapon) me.inventory[0].SetDefaults(weapon); item = me.inventory[0]; if (item.maxStack > 1) item.stack = 99;
            try
            {
                me.ResetEffects(); me.UpdateBuffs(0); me.UpdateMaxTurrets(); for (int k = 0; k < me.ownedProjectileCounts.Length; k++) me.ownedProjectileCounts[k] = 0; foreach (Projectile p in Terraria.Main.projectile) if (p.active) me.ownedProjectileCounts[p.type]++; foreach (MethodInfo m in counters) m.Invoke(me, null); me.gravDir = 1; me.velocity = Vector2.Zero; me.manaCost = 0;
                bool summoned = Terraria.Main.projectile.Any(p => p.active && (p.aiStyle == 164 || p.minion || p.sentry || Terraria.Main.projPet[p.type])), hold = item.channel || item.autoReuse || me.itemAnimation == 0;
                flail |= Terraria.Main.projectile.Any(p => p.active && p.aiStyle == 15); if (flail && t >= throwUntil + 45) { hold = false; if (!Terraria.Main.projectile.Any(p => p.active && p.aiStyle == 15) && me.itemAnimation == 0) throwUntil = t; }
                if (summoned) hold = false; me.releaseUseItem = me.itemAnimation == 0; me.controlUseItem = hold; me.channel = me.channel && hold;
                if (whip && me.itemAnimation == 0 && t % 45 == 0) { me.itemAnimation = me.itemAnimationMax = item.useAnimation; me.itemTime = 0; }
                me.ItemCheck(); me.PlayerFrame(); longest = Math.Max(longest, me.itemAnimationMax);
            }
            catch (Exception e) { Note(errors, "player", e); }
            foreach (Projectile p in Terraria.Main.projectile) if (p.active) try { p.Update(p.whoAmI); } catch (Exception e) { Note(errors, "projectile " + p.type, e); if (errors.Values.Max() > 30) p.active = false; }
            try { Dust.UpdateDust(); } catch (Exception e) { Note(errors, "dust", e); }
            foe.position = rest; foe.life = foe.lifeMax; foe.velocity = Vector2.Zero; foe.active = true; for (int k = 0; k < foe.immune.Length; k++) if (foe.immune[k] > 0) foe.immune[k]--;
            me.position = zero - new Vector2(me.width / 2, me.height / 2);
            if (t % Step != 0) continue;
            int now = t / Step; anim.Add(me.itemAnimation); aim.Add((int)Math.Round(me.itemRotation * 40));
            for (int k = 0; k < live.Length; k++)
            {
                Projectile p = Terraria.Main.projectile[k]; if (!p.active || p.aiStyle == 164) { live[k] = null; continue; } Vector2 at = p.Center - zero;
                if (!(Math.Abs(at.X) < 900 && Math.Abs(at.Y) < 600)) { live[k] = null; continue; }
                Track r = live[k]; if (r == null || r.Type != p.type || p.timeLeft > number[k] + 60) { r = live[k] = new Track { Type = p.type, Start = now }; tracks.Add(r); }
                number[k] = p.timeLeft;
                r.X.Add((int)Math.Round(at.X)); r.Y.Add((int)Math.Round(at.Y)); double turn = p.rotation / (2 * Math.PI); r.Turn.Add((int)Math.Round((turn - Math.Floor(turn)) * 256) & 255); r.Frame.Add(p.type == 933 ? (int)p.ai[1] : p.frame); r.See.Add(B(p.Opacity * 127) | (p.spriteDirection < 0 ? 128 : 0)); r.Size.Add(B(p.scale * 60));
                r.Reach.Add(p.aiStyle == 84 ? (int)p.localAI[1] : p.aiStyle == 190 || p.aiStyle == 191 ? (int)(p.localAI[0] / Math.Max(1, p.ai[1]) * 100) * (p.ai[0] < 0 ? -1 : 1) : 0);
                if (ProjectileID.Sets.IsAWhip[p.type]) { if (r.Whip == null) r.Whip = new List<List<Vector2>>(); List<Vector2> points = new List<Vector2>(); try { Whip(p, points); } catch (Exception e) { Note(errors, "whip", e.InnerException ?? e); } r.Whip.Add(points.Select(q => q - zero).ToList()); }
            }
            for (int k = 0; k < air.Length; k++)
            {
                Dust d = Terraria.Main.dust[k]; if (!d.active || d.scale < .3f || d.alpha > 220) { air[k] = null; continue; } Vector2 at = d.position - zero; if (!(Math.Abs(at.X) < 900 && Math.Abs(at.Y) < 600)) { air[k] = null; continue; } int look = d.type * 3 + Math.Max(0, d.frame.Y / 10 % 3);
                Track r = air[k]; if (r != null && (r.Look != look || Math.Abs(at.X - r.X.Last()) > 100 || Math.Abs(at.Y - r.Y.Last()) > 100)) r = null;
                if (r == null) { r = air[k] = new Track { Type = d.type, Look = look, Start = now }; specks.Add(r); }
                r.X.Add((int)Math.Round(at.X)); r.Y.Add((int)Math.Round(at.Y)); r.Size.Add(B(d.scale * 40)); r.See.Add(d.color.PackedValue == 0 ? 0 : d.color.R << 16 | d.color.G << 8 | d.color.B);
            }
        }
        specks = specks.Where(r => r.X.Count > 1 && Math.Abs(r.X[0]) < 700 && Math.Abs(r.Y[0]) < 400).ToList(); double keep = Math.Min(1, 150.0 / Math.Max(1, specks.Count)); double carry = 0; specks = specks.Where(r => { carry += keep; if (carry < 1) return false; carry--; return true; }).ToList();
        if (tracks.Count > 220) tracks = tracks.Take(220).ToList();
        Vector2 grip = Vector2.Zero; try { grip = (Vector2)typeof(Terraria.Main).GetMethod("DrawPlayerItemPos", All).Invoke(null, new object[] { 1f, item.type }); } catch (Exception e) { Note(errors, "grip", e.InnerException ?? e); }
        Console.WriteLine(called + ": style " + item.useStyle + ", " + longest + " ticks, shoots " + string.Join(",", tracks.Select(r => r.Type).Distinct()) + ", tracks " + tracks.Count + ", dust " + specks.Count + ", grip " + grip + ", " + string.Join(" / ", errors.Select(e => e.Value + "x " + e.Key)));
        if (film == null) return;
        MemoryStream reel = new MemoryStream(); BinaryWriter w = new BinaryWriter(reel); w.Write((ushort)weapon); w.Write((byte)item.useStyle); w.Write((byte)((item.noUseGraphic ? 1 : 0) | (Item.staff[item.type] ? 2 : 0))); w.Write((sbyte)grip.X); w.Write((sbyte)Math.Max(-127, Math.Min(127, grip.Y))); w.Write(B(item.scale * 60)); w.Write(B(longest)); w.Write((byte)samples);
        foreach (int a in anim) w.Write(B(a)); foreach (int a in aim) w.Write((sbyte)Math.Max(-127, Math.Min(127, a)));
        w.Write((byte)tracks.Count);
        foreach (Track r in tracks)
        {
            w.Write((ushort)r.Type); w.Write((byte)r.Start); w.Write((byte)r.X.Count); Deltas(w, r.X); Deltas(w, r.Y); foreach (int v in r.Turn) w.Write((byte)v); foreach (int v in r.Frame) w.Write((ushort)v); foreach (int v in r.See) w.Write((byte)v); foreach (int v in r.Size) w.Write((byte)v);
            bool reach = r.Reach.Any(v => v != 0); w.Write((byte)(r.Whip != null ? 2 : reach ? 1 : 0)); if (r.Whip == null && reach) foreach (int v in r.Reach) w.Write((short)v);
            if (r.Whip != null) foreach (List<Vector2> points in r.Whip) { w.Write((byte)points.Count); foreach (Vector2 q in points) { w.Write((short)q.X); w.Write((short)q.Y); } }
        }
        w.Write((ushort)specks.Count);
        foreach (Track r in specks) { w.Write((ushort)r.Look); w.Write((byte)r.Start); w.Write((byte)r.X.Count); int c = r.See[0]; w.Write((byte)(c >> 16)); w.Write((byte)(c >> 8)); w.Write((byte)c); Deltas(w, r.X); Deltas(w, r.Y); foreach (int v in r.Size) w.Write((byte)v); }
        film.Write((int)reel.Length); film.Write(reel.ToArray());
    }

    static void Deltas(BinaryWriter w, List<int> v) { w.Write((short)v[0]); for (int i = 1; i < v.Count; i++) { int d = v[i] - v[i - 1]; if (d > -128 && d < 128) w.Write((sbyte)d); else { w.Write((sbyte)-128); w.Write((short)v[i]); } } }

    // Two summons whose creature the game keeps track of apart from the staff.
    static MethodInfo[] counters;
    static void Counters() { counters = typeof(Player).GetMethods(All).Where(m => (m.Name == "UpdateAbigailStatus" || m.Name == "UpdateStormTigerStatus") && m.GetParameters().Length == 0).ToArray(); }
    static void Whip(Projectile p, List<Vector2> points)
    {
        MethodInfo m = typeof(Projectile).GetMethods(All).First(x => x.Name == "FillWhipControlPoints"); m.Invoke(null, m.GetParameters().Select(q => q.ParameterType == typeof(Projectile) ? p : q.ParameterType == typeof(List<Vector2>) ? points : q.ParameterType == typeof(Player) ? (object)Terraria.Main.player[0] : q.HasDefaultValue ? q.DefaultValue : q.ParameterType == typeof(int) ? (object)0 : false).ToArray());
    }

    static void Tick(int t) { MethodInfo m = typeof(Terraria.Main).GetProperty("GameUpdateCount", All).GetSetMethod(true); if (m != null) m.Invoke(null, new object[] { (uint)(1000 + t) }); }
    static void Note(Dictionary<string, int> errors, string who, Exception e) { string k = who + " " + e.GetType().Name + " " + string.Join("<", (e.StackTrace ?? "").Split('\n').Take(4).Select(l => l.Trim().Split('(')[0].Replace("at Terraria.", ""))); errors[k] = (errors.ContainsKey(k) ? errors[k] : 0) + 1; }
}
