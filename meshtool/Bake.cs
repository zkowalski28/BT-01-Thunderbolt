using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using V = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;

// Turns the cleaned groups into game pieces: assigns paint, removes surfaces nobody can see, simplifies, and writes meshes and textures.
static class Bake
{
    public const int Skin = 0, Glass = 1, Lens = 2, Pal = 16;
    public enum C { Rubber, Gunmetal, Steel, Cabin, Seat, Panel, Red, Burnt, Belt, Blade, Tip, Switch, Dark, White, Optic, Primer, Wire, Copper, Tank, Slime, Pod, Green, Cloth, ClothDark, Count }
    static readonly (int r, int g, int b, float metal, float smooth)[] palette = {
        (22,22,24,0,.25f),(52,54,58,.7f,.45f),(112,115,120,.85f,.5f),(66,70,74,0,.25f),(30,31,34,0,.2f),(24,25,27,0,.35f),(150,18,14,.1f,.6f),(66,63,62,.8f,.45f),(96,88,66,.7f,.45f),(44,45,47,0,.3f),(196,160,30,0,.3f),(150,152,150,.2f,.4f),(12,12,13,0,.2f),(215,218,220,0,.4f),(205,225,238,.55f,.90f),(118,124,70,0,.35f),(190,92,28,0,.35f),(150,92,58,.8f,.5f),(38,42,44,0,.3f),(168,176,138,0,.45f),(104,109,112,.15f,.40f),(28,92,48,0,.45f),(80,96,62,0,.12f),(55,54,54,0,.12f)}; // the last two: the cloth of the game's own parachutes
    const int Cols = 32; // columns in the palette picture
    public static V Tint(int m) { if (m < Pal) return new V(1, 1, .85f); var c = palette[m - Pal]; return new V(c.r, c.g, c.b) / 150f; }
    class Piece { public string name; public V pivot; public bool moving, drawn; public Mesh src = new(); public Mesh[] lod = new Mesh[2]; public int before; public Mesh caps = new(); public Shading smooth; public int[] chart; public List<(int from, int to)> whole = new(); }
    // the cockpit keeps every vertex of the source model, as asked for; everything else is simplified
    // the sight housing's lower back corner, drawn in a few centimetres so it passes the chin when the mount turns
    static V Shave(V p) { p.Y -= .035f * Math.Clamp((3.34f - p.Z) / .08f, 0, 1) * Math.Clamp((p.Y + .40f) / .10f, 0, 1); float dx = p.X, dz = p.Z - 3.42f, r = MathF.Sqrt(dx * dx + dz * dz), t = Math.Clamp((-.70f - p.Y) / .08f, 0, 1); if (dz >= 0 || r <= .42f || t <= 0) return p; float k = 1 - t + t * .42f / r; return new V(dx * k, p.Y, 3.42f + dz * k); }
    static bool Cockpit(string gr) => gr is "canopy" or "fuselage_front" or "fuselage" or "inst_panel" or "back_panel" or "fire_ext" or "ammo01" or "ammo02" or "cyclic" or "colective" or "canopy" or "roof" || gr.StartsWith("door_") || gr.Contains("windshield") || gr.Contains("quarter_glass");
    // the cockpit's own pieces; everything else is body, and is made as light as it can be without the shape moving more than this
    static bool Inside(string n) => false;
    static float Fine(string n) => Inside(n) ? .0003f : n is "gun" or "turretdrum" or "hub" or "sight" or "fan" or "noseglass" or "doorglass_L" or "doorglass_R" || n.StartsWith("shock") || n.StartsWith("blade") ? .0008f : .001f;
    // The shading of the detailed surface, asked for at any point near it. The light mesh takes its corner normals from here, so round things still look round.
    internal sealed class Shading
    {
        readonly Mesh m; readonly Bvh tree; readonly V[] cn;
        public Shading(Mesh m, float crease) { this.m = m; tree = new Bvh(m); tree.Freeze(); cn = Corners(m, crease, out _); }
        public V At(V p, V n, V otherwise)
        {
            const float reach = .006f; V best = otherwise; float near = reach;
            foreach (var d in new[] { n, -n })
            {
                float h = tree.Hit(p - d * 1e-4f, d, near, false, out int t); if (t < 0) continue; var fn = V.Normalize(m.N(t)); if (V.Dot(fn, n) < .6f) continue; near = h;
                V a = m.P[m.T[3 * t]], b = m.P[m.T[3 * t + 1]], c = m.P[m.T[3 * t + 2]], q = p - d * 1e-4f + d * h, x = b - a, y = c - a, z = q - a; float xx = V.Dot(x, x), xy = V.Dot(x, y), yy = V.Dot(y, y), zx = V.Dot(z, x), zy = V.Dot(z, y), k = xx * yy - xy * xy; if (k < 1e-20f) continue; float v = Math.Clamp((yy * zx - xy * zy) / k, 0, 1), w = Math.Clamp((xx * zy - xy * zx) / k, 0, 1 - v);
                var s = cn[3 * t] * (1 - v - w) + cn[3 * t + 1] * v + cn[3 * t + 2] * w; if (s.LengthSquared() > .01f) best = V.Normalize(s);
            }
            return best;
        }
    }
    // corner normals: average the neighbours within the crease angle, weighted by their size and corner angle
    static V[] Corners(Mesh m, float crease, out V[] fn)
    {
        int n = m.Tris; fn = new V[n]; var size = new float[n]; for (int t = 0; t < n; t++) { var x = m.N(t); size[t] = x.Length(); fn[t] = x / MathF.Max(size[t], 1e-20f); }
        var at = new List<(int t, float ang)>[m.P.Count]; for (int i = 0; i < at.Length; i++) at[i] = new();
        for (int t = 0; t < n; t++) for (int k = 0; k < 3; k++) { var p = m.P[m.T[3 * t + k]]; var a = V.Normalize(m.P[m.T[3 * t + (k + 1) % 3]] - p); var b = V.Normalize(m.P[m.T[3 * t + (k + 2) % 3]] - p); at[m.T[3 * t + k]].Add((t, MathF.Acos(Math.Clamp(V.Dot(a, b), -1, 1)))); }
        float cosC = MathF.Cos(crease * MathF.PI / 180); var cn = new V[3 * n]; for (int t = 0; t < n; t++) for (int k = 0; k < 3; k++) { var s = V.Zero; foreach (var (o, a) in at[m.T[3 * t + k]]) if (V.Dot(fn[o], fn[t]) > cosC) s += fn[o] * (a * size[o]); cn[3 * t + k] = V.Normalize(s.LengthSquared() > 1e-30f ? s : fn[t]); }
        return cn;
    }
    static readonly List<Piece> pieces = new();
    static Dictionary<string, Mesh> g;

    static Piece P(string name, V pivot, params (string group, int mat, V n, float d)[] parts) => Make(name, pivot, false, parts);
    static Piece Move(string name, V pivot, params (string group, int mat, V n, float d)[] parts) => Make(name, pivot, true, parts);
    static Piece Make(string name, V pivot, bool moving, (string group, int mat, V n, float d)[] parts)
    {
        var p = new Piece { name = name, pivot = pivot, moving = moving };
        foreach (var (gr, mat, n, d) in parts) { int from = p.src.Tris; using var mark = new Mark(() => { if (Cockpit(gr)) p.whole.Add((from, p.src.Tris)); }); if (n == default) { p.src.Add(g[gr], mat); continue; } var c = g[gr].Clip(n, d); p.src.Add(c, mat); p.caps.Add(Parts.Cap(c, n, d, name + "/" + gr), K(C.Gunmetal)); }
        pieces.Add(p); return p;
    }
    static void New(string name, V pivot, params Mesh[] ms) { var p = new Piece { name = name, pivot = pivot, drawn = true }; foreach (var m in ms) p.src.Add(m); p.src = p.src.Weld(1e-6f, out _, out _); pieces.Add(p); }
    sealed class Mark : IDisposable { readonly Action a; public Mark(Action a) => this.a = a; public void Dispose() => a(); }
    static bool OutsideOnly(int m) => m == Skin || m == K(C.Gunmetal) || m == K(C.Burnt) || m == K(C.Dark) || m == K(C.Slime); // what the far model keeps of the hollow parts
    static (string, int, V, float) G(string group, int mat) => (group, mat, default, 0);
    static (string, int, V, float) G(string group, int mat, V n, float d) => (group, mat, n, d);
    internal static int K(C c) => Pal + (int)c;

    static readonly V[] dirs = Enumerable.Range(0, 96).Select(i => { float y = 1 - (i + .5f) / 48f, a = i * 2.39996323f, r = MathF.Sqrt(1 - y * y); return new V(r * MathF.Cos(a), y, r * MathF.Sin(a)); }).ToArray();

    // Lists loose parts that lie partly inside a skin and partly out in the open: contents that poke through.
    static void Clips()
    {
        var skin = new Mesh(); foreach (var p in pieces.Where(p => !p.moving)) skin.Add(p.src.Where(t => p.src.M[t] == Skin || p.src.M[t] == Glass)); foreach (var p in pieces.Where(p => p.name.StartsWith("door"))) skin.Add(p.src); var tree = new Bvh(skin); tree.Freeze();
        foreach (var p in pieces.Where(p => p.name != "blade"))
        {
            var m = p.src.Weld(1e-5f, out _, out _); var up = Enumerable.Range(0, m.P.Count).ToArray(); int F(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; } for (int t = 0; t < m.Tris; t++) { int a = F(m.T[3 * t]); up[F(m.T[3 * t + 1])] = a; up[F(m.T[3 * t + 2])] = a; }
            foreach (var part in Enumerable.Range(0, m.Tris).GroupBy(t => F(m.T[3 * t])).Where(q => m.M[q.First()] != Skin && m.M[q.First()] != Glass))
            {
                var mid = part.Select(t => m.C(t)).ToArray(); V lo = mid.Aggregate(V.Min), hi = mid.Aggregate(V.Max); if ((hi - lo).Length() < .10f) continue; float outA = 0, inA = 0; V at = V.Zero;
                foreach (var t in part) { var n = m.N(t); float area = n.Length() / 2; if (area < 1e-10f) continue; n /= 2 * area; foreach (var (u, v) in new[] { (.333f, .333f), (.8f, .1f), (.1f, .8f), (.1f, .1f) }) { V a = m.P[m.T[3 * t]], b = m.P[m.T[3 * t + 1]], c = m.P[m.T[3 * t + 2]], o = a + (b - a) * u + (c - a) * v + n * 1e-3f; int free = dirs.Count(d => tree.Hit(o, d, 25, true, out _) >= 25); if (free > dirs.Length * .33f) { outA += area / 4; at = o; } else if (free < dirs.Length * .06f) inA += area / 4; } }
                if (outA > 2e-4f && inA > outA * .5f && inA > 2e-3f) Console.WriteLine($"CLIP {p.name,-12} mat {m.M[part.First()] - Pal,3} out {outA * 1e4f,6:f0} cm2, in {inA * 1e4f,6:f0} cm2, at {at.X:f2},{at.Y:f2},{at.Z:f2}  box {lo.X:f2},{lo.Y:f2},{lo.Z:f2} .. {hi.X:f2},{hi.Y:f2},{hi.Z:f2}");
            }
        }
    }
    // Triangles nobody can ever see: closed off by their own section alone, so nothing goes missing when a neighbour breaks away or a cover opens.
    static Mesh Seen(Mesh m)
    {
        var own = new Bvh(m.Where(t => m.M[t] != Glass)); own.Freeze(); var keep = new bool[m.Tris];
        Parallel.For(0, m.Tris, t =>
        {
            if (m.M[t] == Glass) { keep[t] = true; return; } var n = m.N(t); float l = n.Length(); if (l < 1e-12f) return; n /= l; V a = m.P[m.T[3 * t]], b = m.P[m.T[3 * t + 1]], c = m.P[m.T[3 * t + 2]];
            foreach (var (u, v) in new[] { (.333f, .333f), (.9f, .05f), (.05f, .9f), (.05f, .05f), (.475f, .475f), (.475f, .05f), (.05f, .475f) }) { var o = a + (b - a) * u + (c - a) * v + n * 2e-4f; foreach (var d in dirs) if (V.Dot(d, n) > .03f && own.Hit(o, d, 25, true, out _) >= 25) { keep[t] = true; return; } }
        });
        return m.Where(t => keep[t]);
    }
    static void Light()
    {
        var steps = new[] { .0003f, .0006f, .001f, .0015f, .002f, .003f }; var sum = new long[steps.Length + 2]; var rows = new string[pieces.Count];
        Parallel.For(0, pieces.Count, i => { var p = pieces[i]; var s = Seen(p.src).Weld(1e-6f, out _, out _); var r = steps.Select(e => Simplify.Run(s, e).Tris).ToArray(); rows[i] = $"{p.name,-14} {p.src.Tris,7} seen {s.Tris,7} | " + string.Join(" ", r.Select(q => $"{q,6}")); lock (sum) if (p.name is not ("cabin" or "cabinfit" or "cyclic" or "collective" or "headset")) { sum[0] += p.src.Tris; sum[1] += s.Tris; for (int k = 0; k < r.Length; k++) sum[k + 2] += r[k]; } });
        foreach (var r in rows) Console.WriteLine(r); Console.WriteLine("body total     " + string.Join(" ", sum));
    }
    public static void Run(Dictionary<string, Mesh> groups, string outDir, string shots)
    {
        g = groups; V F = V.UnitZ, B = -V.UnitZ; const float bulk = .62f, rear = -.56f, finLow = 1.65f;
        // two more cuts than one clip can do: split the fuselage behind the mast housing, the boom in three and the fin in two along its span
        g["fuselage"] = Parts.WidenHousing(g["fuselage"]); g["rotor_swash_plate"] = g["rotor_swash_plate"].Map(p => p.Y < 1.1f ? p with { Y = p.Y + .035f } : p);
        void Split(string from, V n, float d, string a, string b) { g[a] = g[from].Clip(n, d); g[b] = g[from].Clip(-n, -d); }
        foreach (var x in new[] { "fuselage", "bottom_panel" }) Split(x, F, bulk, x + "_front", x + "_back");
        Airframe.Use(g); var rake = V.Normalize(new V(0, .41f, 1.2f)); float rakeD = V.Dot(rake, new V(0, 1.65f, -6f));
        foreach (var x in new[] { "ammo01", "ammo02" }) g[x].Add(g[x].Map(q => q, true)); // the belts have open ends in the cabin
        var (optShell, optFrame, optGlass) = Parts.Optics(); g["opt_shell"] = optShell; g["opt_frame"] = optFrame; g["opt_glass"] = optGlass; foreach (var part in new[] { "front_cover", "canopy" }) g[part] = g[part].Map(p => p.Y < -.74f && p.Z > 2.95f && MathF.Abs(p.X) < .24f ? new V(p.X, p.Y, MathF.Min(p.Z, 3.42f - MathF.Sqrt(.435f * .435f - p.X * p.X))) : p); /* two tabs on the chin, clear of the turning mount */ foreach (var part in new[] { "front_barrel_r", "opt_shell" }) g[part] = g[part].Map(Shave); // the nose of 0.4.0, which the owner asked to have back
        var sw = System.Diagnostics.Stopwatch.StartNew();
        // ---- airframe sections (Unity axes, metres, origin under the rotor mast)
        P("fuselage", V.Zero, G("fuselage_back", Skin, F, rear), G("bottom_panel_back", Skin, F, rear), G("motor_l", K(C.Gunmetal)), G("motor_r", K(C.Gunmetal)));
        New("gearbox", new V(0, .9f, -.55f), Airframe.Gearbox()); New("mastcooler", new V(0, 1.15f, .48f), Airframe.MastCooler()); New("spine", new V(0, 1.05f, -1.2f), Airframe.Spine()); New("gearlid", Airframe.GearHinge, Airframe.GearLid()); pieces[^1].moving = true; New("shaftlid", Airframe.ShaftHinge, Airframe.ShaftLid()); pieces[^1].moving = true; foreach (int k in new[] { -1, 1 }) { var eh = Airframe.EquipHinge; New("equipdoor_" + (k < 0 ? "L" : "R"), new V(k * eh.X, eh.Y, eh.Z), Kit.Side(Airframe.EquipDoor(), k)); pieces[^1].moving = true; } foreach (int k in new[] { -1, 1 }) for (int i = 0; i < 2; i++) { var ch = Airframe.ClosetHinge(i); New((i == 0 ? "oxydoor_" : "batdoor_") + (k < 0 ? "L" : "R"), new V(k * ch.X, ch.Y, ch.Z), Kit.Side(Airframe.ClosetDoor(i), k)); pieces[^1].moving = true; } Console.WriteLine($"closet axes {Airframe.ClosetAxis(0)} {Airframe.ClosetAxis(1)}"); Console.WriteLine($"door axes: shaft {Airframe.ShaftAxis}, equipment {Airframe.EquipAxis}");
        New("fuselage_R", new V(0, .1f, -.95f), Airframe.Hull(-.50f, -1.23f), Airframe.TailBoat()); pieces[0].src.Add(Airframe.SparCover()); pieces[0].src.Add(Kit.Side(Airframe.SparCover(), -1)); pieces[0].src.Add(Parts.ShockMounts()); pieces[0].src.Add(Kit.Side(Parts.ShockMounts(), -1));
        (g["colective"], g["colehousing"]) = Cabin.Collective(g["colective"]);
        P("cabin", new V(0, -.1f, 1.45f), G("colehousing", K(C.Rubber)), G("fuselage", Skin, F, bulk), G("bottom_panel", Skin, F, bulk), G("inst_panel", K(C.Panel)), G("back_panel", K(C.Switch)), G("fire_ext", K(C.Red)), G("ammo01", K(C.Belt)), G("ammo02", K(C.Belt))); pieces[^1].src.Add(Airframe.Pan()); pieces[^1].src.Add(Airframe.CabinKit(g["fuselage"]));
        Move("cyclic", new V(.345f, -.6f, 2.17f), G("cyclic", K(C.Rubber)));
        Move("collective", Cabin.Lever, G("colective", K(C.Rubber)));
        P("noseframe", new V(0, 0, 2.5f), G("canopy", Skin), G("front_cover", Skin));
        {
            // blanking plates where the nose lamps were bolted on: the holes for their mounts went straight through
            var skin = new Mesh(); foreach (var x in new[] { "canopy", "front_cover" }) skin.Add(g[x]);
            foreach (var x in new[] { "spotlight_l", "spotlight_r" })
            {
                var (lo, hi) = g[x].Bounds(); float k = lo.X + hi.X > 0 ? 1 : -1; var at = new V((lo.X + hi.X) / 2 - k * (hi.X - lo.X) * .30f, (lo.Y + hi.Y) / 2, lo.Z + (hi.Z - lo.Z) * .614f); var n = V.Normalize(new V(k, 0, .4f)); var u = V.Normalize(V.Cross(V.UnitY, n)); var hv = V.Cross(n, u); var tree0 = new Bvh(skin); tree0.Freeze();
                var ring = Enumerable.Range(0, 40).Select(i => { var o = at + (u * MathF.Cos(i * MathF.PI / 20) + hv * MathF.Sin(i * MathF.PI / 20)) * .080f + n * .12f; return o - n * (tree0.Hit(o, -n, 1, false, out _) - .0012f); }).ToArray(); var mid = ring.Aggregate(V.Zero, (q, r) => q + r) / 40;
                var disc = Kit.Fan(ring, n, Skin); var lip = Kit.Strip(new List<V[]> { ring.Append(ring[0]).ToArray(), ring.Append(ring[0]).Select(q => mid + (q - mid) * 1.03f - n * .002f).ToArray() }, Skin, false); if (V.Dot(lip.N(0), lip.C(0) - mid) < 0) lip = lip.Map(q => q, true);
                Console.WriteLine($"blank {x} at {mid}, flat to {ring.Max(q => MathF.Abs(V.Dot(q - mid, n))) * 1000:f1} mm"); pieces[^1].src.Add(disc); pieces[^1].src.Add(lip);
            }
        }
        { var ns = new Mesh(); ns.Add(g["canopy"]); ns.Add(g["front_cover"]); pieces[^1].src.Add(Airframe.NoseKit(ns)); }
        P("noseglass", new V(0, 0, 2.5f), G("upper_windshield", Glass), G("front_windshield", Glass), G("upper_quarter_glass_l", Glass), G("upper_quarter_glass_r", Glass), G("windshield_l", Glass), G("windshield_r", Glass), G("lower_quarter_glass_l", Glass), G("lower_quarter_glass_r", Glass));
        P("roof", new V(0, .8f, 1.3f), G("roof", Skin)); pieces[^1].src.Add(Airframe.RoofKit());
        foreach (var s in new[] { "l", "r" })
        {
            float k = s == "l" ? -1 : 1; string S = s.ToUpper();
            Move("door_" + S, new V(k * .74f, .2f, 2.37f), G("door_" + s, Skin)); Move("doorglass_" + S, new V(k * .74f, .2f, 2.37f), G($"door_{s}_window", Glass), G($"door_{s}_quarter_glass", Glass), G($"door_{s}_sunroof", Glass));
            g["skid_new_" + s] = Parts.Skid(k); P("skid_" + S, new V(k * .95f, -.8f, .7f), G("skid_new_" + s, K(C.Gunmetal))); pieces[^1].src.Add(Kit.Side(Parts.SkidKit(), k)); pieces[^1].src.Add(Kit.Side(Parts.BagPack(), k)); pieces[^1].src.Add(Kit.Side(Airframe.SkidFairing(), k)); for (int e = 0; e < 2; e++) { var (sb, sr) = Parts.Shock(e); var a = Parts.ShockTop(e); var b = Parts.ShockLow(e); New("shockbody_" + S + e, new V(k * a.X, a.Y, a.Z), Kit.Side(sb, k)); pieces[^1].moving = true; New("shockrod_" + S + e, new V(k * b.X, b.Y, b.Z), Kit.Side(sr, k)); pieces[^1].moving = true; }
            New("duct_" + S, new V(k * .67f, 1.05f, -.35f), Kit.Side(Airframe.Nacelle(), k)); var hh = Airframe.HatchHinge; New("cowl_" + S, new V(k * hh.X, hh.Y, hh.Z), Kit.Side(Airframe.Cowl(), k)); pieces[^1].moving = true; for (int i = 0; i < 2; i++) { var bh = Airframe.BayHinge(i); New($"baydoor{i + 1}_" + S, new V(k * bh.X, bh.Y, bh.Z), Kit.Side(Airframe.Bay(i), k)); pieces[^1].moving = true; } var ca = Airframe.CompressorAt; New("compressor_" + S, new V(k * ca.X, ca.Y, ca.Z), Kit.Side(Airframe.Compressor(), k)); pieces[^1].moving = true; for (int i = 0; i < 5; i++) { var va = Airframe.VaneAt(i); New($"exhaustvane_{S}{i + 1}", new V(k * va.X, va.Y, va.Z), Kit.Side(Airframe.Vane(i), k)); pieces[^1].moving = true; } var ea = Airframe.EarAt; New("ear_arm_" + S, new V(k * ea.X, ea.Y, ea.Z), Kit.Side(Airframe.EarArm(), k)); pieces[^1].moving = true; var mi = Airframe.MicAt; New("ear_mic_" + S, new V(k * mi.X, mi.Y, mi.Z), Kit.Side(S == "R" ? Airframe.Spotter() : Airframe.Mic(), k)); pieces[^1].moving = true; New("engine_" + S, new V(k * .66f, 1.045f, -.40f), Kit.Side(Airframe.Engine(), k)); New("sidepanel_" + S, new V(k * .70f, .3f, -.15f), Kit.Side(Airframe.Pylon(), k), Kit.Side(GroundCart.Port(), k)); New("sponson_" + S, new V(k * .70f, -.42f, .6f), Kit.Side(Airframe.Sponson(), k));
            var (beam, rack) = Parts.Beam(k); g["beam_" + s] = beam; g["rack_" + s] = rack; New("pod_" + S, new V(k * 1.0f, -.15f, .30f), Kit.Side(Airframe.Wing(), k)); New("strongwing_" + S, new V(k * 1.0f, -.15f, .30f), Kit.Side(Airframe.Wing(true), k));
            New("stab_" + S, new V(k * .5f, Airframe.StabY, -4.95f), Kit.Side(Airframe.Stab(), k)); New("endplate_" + S, new V(k * Airframe.PlateX, .68f, -5.05f), Kit.Side(Airframe.EndPlate(), k));
            for (int i = 0; i < 2; i++) { var flapAt = Airframe.FlapHinge(i); New($"flap{i + 1}_" + S, new V(k * flapAt.X, flapAt.Y, flapAt.Z), Kit.Side(Airframe.Flap(i), k)); pieces[^1].moving = true; }
            var rh = Airframe.RudderHinge; New("rudder_" + S, new V(k * rh.X, rh.Y, rh.Z), Kit.Side(Airframe.Rudder(), k)); pieces[^1].moving = true;
        }
        New("cabinfit", new V(0, .1f, 2.2f), Cabin.Fittings()); New("pedal_L", new V(.17f, Cabin.PedalBar.Y, Cabin.PedalBar.Z), Cabin.Pedal(.17f)); New("pedal_R", new V(.53f, Cabin.PedalBar.Y, Cabin.PedalBar.Z), Cabin.Pedal(.53f)); New("headset", Cabin.Hook, Cabin.Headset()); New("handle_L", new V(-.7f, .42f, 2.07f), Cabin.Handle(-1)); New("handle_R", new V(.7f, .42f, 2.07f), Cabin.Handle(1));
        { var (l0, h0) = g["machine_gun"].Bounds(); var at = new V((l0.X + h0.X) / 2, (l0.Y + h0.Y) / 2, 3.6f); Console.WriteLine($"gun housing {g["front_barrel_r"].Bounds()}"); (g["front_barrel_r"], g["gun_slot"]) = Parts.GunSlot(g["front_barrel_r"], at);
          g["machine_gun"] = g["machine_gun"].Clip(V.UnitZ, 3.565f); // the breech behind this sits inside the saddle and swung into the turret's back wall
          g["gun_saddle"] = Kit.Lathe(at - V.UnitX * (Parts.SlotW - .004f), V.UnitX, 32, 0, (0, .098f), (.004f, .102f), (2 * Parts.SlotW - .012f, .102f), (2 * Parts.SlotW - .008f, .098f)); }
        P("sight", new V(0, 0, 3.4f), G("PNVS", K(C.Panel)));
        // the post stands 5 cm off the turning axis and swung through the nose: its top now stays with the nose and rests on a round plate that turns with the turret
        g["post_top"] = g["machine_gun_conn"].Clip(V.UnitY, -.222f); g["machine_gun_conn"] = g["machine_gun_conn"].Clip(-V.UnitY, .222f); g["turntable"] = Kit.Lathe(new V(0, -.236f, 3.42f), V.UnitY, 36, 0, (0, .112f), (.004f, .116f), (.016f, .116f), (.020f, .112f));
        pieces.First(q => q.name == "noseframe").src.Add(g["post_top"], K(C.Gunmetal));
        Move("turretpost", new V(0, -.55f, 3.42f), G("machine_gun_conn", K(C.Gunmetal)), G("turntable", K(C.Gunmetal)));
        Move("turretdrum", new V(0, -.55f, 3.42f), G("front_barrel_r", Skin), G("gun_slot", K(C.Dark)), G("opt_shell", Skin), G("opt_frame", K(C.Gunmetal)), G("opt_glass", K(C.Optic)));
        var (gl, gh) = g["machine_gun"].Bounds(); Move("gun", new V((gl.X + gh.X) / 2, (gl.Y + gh.Y) / 2, 3.6f), G("machine_gun", K(C.Gunmetal)), G("gun_saddle", K(C.Gunmetal)));
        { var cheeks = new Mesh(); cheeks.Add(g["canopy"]); cheeks.Add(g["front_cover"]); New("lasernose", Belly.NoseAt, Belly.Nose(cheeks)); pieces[^1].moving = true; } // one or the other: it throws no baked shade on the gun
        Console.WriteLine($"gun axis {(gl.X + gh.X) / 2:f3} {(gl.Y + gh.Y) / 2:f3} muzzle z {gh.Z:f3}");
        New("tail_F", new V(0, .35f, -1.9f), Airframe.Hull(-1.23f, -2.54f)); New("tail_M", new V(0, .4f, -3.35f), Airframe.Hull(-2.54f, -4.2f), Airframe.Strakes()); New("tail_R", new V(0, .5f, -4.7f), Airframe.Hull(-4.2f, -5.30f));
        P("fan_shroud", new V(0, 1.02f, -6f), G("fin", Skin, -V.UnitY, -finLow)); pieces[^1].src.Add(Airframe.FanLip()); pieces[^1].src.Add(Airframe.Bumper(g["fin"]));
        var fin = Airframe.Fin(); var bare = Airframe.FinShape(); New("fin_front", new V(0, 2.2f, -5.95f), fin.Clip(rake, rakeD)); pieces[^1].caps.Add(Parts.Cap(bare.Clip(rake, rakeD), rake, rakeD, "fin_front"), K(C.Primer)); New("fin", new V(0, 2.2f, -6.55f), fin.Clip(-rake, -rakeD), Airframe.FinTop()); pieces[^1].caps.Add(Parts.Cap(bare.Clip(-rake, -rakeD), -rake, -rakeD, "fin"), K(C.Primer));
        P("fanhub", new V(0, 1.025f, -6.005f), G("tail_rotor_trans", K(C.Gunmetal)), G("tail_rotor_cap", K(C.Gunmetal)));
        var (fl, fh) = g["tail_rotor"].Bounds(); New("fan", (fl + fh) / 2, Airframe.FanRotor((fl + fh) / 2)); pieces[^1].moving = true;
        Console.WriteLine($"fan {fl} {fh}");
        foreach (var (n, at, m) in Airframe.Slime()) New(n, at, m);
        New("hub", new V(0, 1.99f, 0), Airframe.Head()); pieces[^1].moving = true;
        Blades();
        Interior.ClearRoom(pieces.Select(p => (p.name, p.src)).ToList()); // outer parts that reach through the cabin wall
        // ---- who can see what: rays from every triangle against the fixed, opaque airframe
        var solid = new Mesh(); foreach (var p in pieces.Where(p => !p.moving)) solid.Add(p.src.Where(t => p.src.M[t] != Glass)); var tree = new Bvh(solid); tree.Freeze();
        var shut = new Mesh(); shut.Add(solid); foreach (var p in pieces) if (p.name.Contains("glass") || p.name.StartsWith("door_")) shut.Add(p.src); var closed = new Bvh(shut); closed.Freeze();
        if (Environment.GetEnvironmentVariable("CLIPS") != null) { Clips(); return; }
        int inside = 0;
        foreach (var p in pieces.Where(p => p.name != "blade"))
        {
            var m = p.src; p.before = m.Tris; var see = new byte[m.Tris];
            Parallel.For(0, m.Tris, t =>
            {
                var n = m.N(t); float l = n.Length(); if (l < 1e-12f) return; n /= l; V a = m.P[m.T[3 * t]], b = m.P[m.T[3 * t + 1]], c = m.P[m.T[3 * t + 2]]; int open = 0, outer = 0, used = 0;
                foreach (var (u, v) in new[] { (.333f, .333f), (.8f, .1f), (.1f, .8f), (.1f, .1f) })
                {
                    var o = a + (b - a) * u + (c - a) * v + n * 2e-4f;
                    foreach (var d in dirs) if (V.Dot(d, n) > .08f) { used++; if (tree.Hit(o, d, 25, true, out _) >= 25) { open++; if (closed.Hit(o, d, 25, true, out _) >= 25) outer++; } }
                }
                see[t] = (byte)(open == 0 ? 0 : outer * 100 < used * 2 ? 1 : 2);
            });
            // the inside of the cockpit becomes pieces of its own (Interior.cs), with their own mesh and texture sheets
            bool cabin = p.name is "cabin" or "noseframe" or "roof" or "door_L" or "door_R", stick = p.name is "cyclic" or "collective" or "cabinfit" or "pedal_L" or "pedal_R" or "headset" or "handle_L" or "handle_R";
            for (int t = 0; t < m.Tris; t++) if (cabin && see[t] == 1 && m.M[t] == Skin) { m.M[t] = K(Seat(m.C(t)) ? C.Seat : C.Cabin); inside++; }
            if (cabin || stick) { p.src = Interior.Take(p.name, p.pivot, p.moving, m, see, tree, stick, Seat); p.whole.Clear(); }
        }
        Console.WriteLine($"cabin interior: {inside}; {sw.Elapsed.TotalSeconds:f1}s");
        if (Environment.GetEnvironmentVariable("LIGHT") != null) { Light(); return; }
        Interior.Save(Path.Combine(outDir, "interior_src.bin")); if (Environment.GetEnvironmentVariable("INTERIOR") == "take") return; if (Environment.GetEnvironmentVariable("INTERIOR") != "keep") Interior.Make(outDir, null);
        Parallel.ForEach(pieces, p =>
        {
            if (p.src.Tris == 0) { p.lod[0] = new Mesh(); p.lod[1] = new Mesh(); return; } float e0 = Fine(p.name); bool inside = Inside(p.name); if (!inside) p.whole.Clear(); var from = inside ? p.src : Seen(p.src).Weld(1e-5f, out _, out _).Stitch(); if (!inside) p.smooth = new Shading(from, 40);
            // which way the paint is laid on (side, top, front) is decided on the detailed skin and its borders are held, or the light mesh would show the change as a saw edge
            const int Laid = 1000; if (!inside) for (int t = 0; t < from.Tris; t++) if (from.M[t] == Skin) { var fn = from.N(t); float fl = fn.Length(); if (fl > 1e-14f) from.M[t] = Laid + Chart(fn / fl, from.C(t), Slope(p.name)); } if (!inside) Settle(from, Laid);
            p.lod[0] = Simplify.Run(from, e0).Weld(1e-5f, out _, out _); if (!inside) { p.chart = p.lod[0].M.Select(m => m >= Laid ? m - Laid : -1).ToArray(); p.lod[0].M = p.lod[0].M.Select(m => m >= Laid ? Skin : m).ToList(); } var (pl, ph) = p.src.Bounds(); var ps = ph - pl; float thin = MathF.Min(ps.X, MathF.Min(ps.Y, ps.Z)), e1 = Math.Clamp(thin * .1f, .004f, .025f); p.lod[1] = Simplify.Run(Simplify.Run(p.drawn ? p.lod[0].Where(t => OutsideOnly(p.lod[0].M[t]) || p.name.StartsWith("engine_") || p.name == "gearbox") : p.lod[0], .004f), e1).Weld(1e-5f, out _, out _); if (p.whole.Count > 0) { bool W(int t) => p.whole.Any(x => t >= x.from && t < x.to); var full = p.src.Where(W).Weld(1e-6f, out _, out _); var rest = Simplify.Run(p.src.Where(t => !W(t)), e0).Weld(1e-5f, out _, out _); Console.WriteLine($"cockpit {p.name}: {p.src.Where(W).P.Count} source vertices, {full.P.Count} kept, {full.Tris} triangles"); full.Add(rest); p.lod[0] = full; } if (p.caps.Tris > 0) { p.lod[0].Add(Simplify.Run(p.caps, .002f)); p.lod[1].Add(Simplify.Run(p.caps, .02f)); }
        });
        // ---- baked shade for palette surfaces
        var occ = new Mesh(); foreach (var p in pieces.Where(p => !p.moving)) occ.Add(p.lod[0].Where(t => p.lod[0].M[t] != Glass)); var shade = new Bvh(occ); shade.Freeze();
        var w = new BinaryWriter(File.Create(Path.Combine(outDir, "pieces.bin"))); w.Write("BTMESH2"); int emitted = 0; long tot0 = 0, tot1 = 0, totS = 0;
        // weapons, pods and other loose gear: the same light treatment as the body
        var gear = Extra().Select(Arsenal.Shod).ToArray(); var slim = new (Mesh m, Shading s)[gear.Length]; Parallel.For(0, gear.Length, i => { var m = gear[i].Item3; if (given.ContainsKey(m) || m.Tris < 200) { slim[i] = (m, null); return; } var f = Seen(m.Weld(1e-6f, out _, out _)).Weld(1e-6f, out _, out _); slim[i] = (Simplify.Run(f, .0006f).Weld(1e-5f, out _, out _), new Shading(f, 40)); });
        Finish.All(outDir, gear.Select((g, i) => (g.Item1, slim[i].m)).Where(g => Finish.Wears(g.Item1)).Concat(pieces.Where(p => p.lod[0].Tris > 0 && !Inside(p.name)).Select(p => (p.name, p.lod[0]))).ToArray());
        foreach (var p in pieces)
        {
            totS += p.before == 0 ? p.src.Tris : p.before; tot0 += p.lod[0].Tris; tot1 += p.lod[1].Tris;
            Console.WriteLine($"{p.name,-14} {p.before,6} -> {p.lod[0].Tris,6} / {p.lod[1].Tris,5}");
            Emit(w, p.name, p.pivot, p.lod[0], shade, 40, false, p.smooth, p.chart); Emit(w, p.name + "_far", p.pivot, p.lod[1], shade, 50); emitted += 2;
        }
        for (int i = 0; i < gear.Length; i++) { var (name, pv, m) = gear[i]; if (slim[i].s != null) Console.WriteLine($"gear {name,-12} {m.Tris,6} -> {slim[i].m.Tris,6}"); Emit(w, name, pv, slim[i].m, null, 40, true, slim[i].s); emitted++; }
        w.Write(""); w.Close();
        Console.WriteLine($"total {totS} -> {tot0} near, {tot1} far, {emitted} meshes; {sw.Elapsed.TotalSeconds:f1}s");
        Textures(outDir); Cabin.Sheet(Path.Combine(outDir, "BT_Lamps.png"));
        if (shots != null)
        {
            var all = new Mesh(); foreach (var p in pieces) if (p.name != "blade") all.Add(p.lod[0]); var t = new Bvh(all); t.Freeze();
            V Col(int i) { int m = all.M[i]; if (m == Skin) return new V(.16f, .22f, .36f); if (m == Glass) return new V(.2f, .3f, .35f); if (m == Lens) return new V(1, 1, .85f); var c = palette[m - Pal]; return new V(c.r, c.g, c.b) / 160f; }
            foreach (var (n, eye, look, fov) in new[] { ("b_front", new V(-5, 2, 7.5f), new V(0, .2f, 1), 45f), ("b_rear", new V(6, 2.5f, -8), new V(0, .6f, -2), 50f), ("b_nose", new V(-1.0f, .1f, 5.6f), new V(0, -.4f, 3.4f), 32f), ("b_mast", new V(-2.2f, 2.4f, 1.8f), new V(0, 1.2f, -.1f), 36f), ("b_pylon", new V(-3.6f, .5f, 2.4f), new V(-.9f, -.1f, .2f), 34f), ("b_boom", new V(-2.2f, 2f, -2.4f), new V(0, .7f, -2.4f), 45f), ("b_duct", new V(-3.2f, 1.6f, 1.6f), new V(-.8f, .9f, -.1f), 32f), ("b_seam", new V(-2f, 1.5f, .9f), new V(-.6f, .8f, .55f), 24f), ("b_cab", new V(-.45f, .6f, 2.2f), new V(.1f, -.1f, .7f), 80f), ("c_s2", new V(-1f, 1f, .9f), new V(-.6f, .7f, .62f), 14f), ("c_s3", new V(-1.6f, 1.3f, .5f), new V(-.8f, 1f, .4f), 14f), ("b_side", new V(-9, .8f, -1), new V(0, .7f, -1), 60f) }) Preview.Shot(shots + "/" + n + ".png", all, t, eye, look, fov, i => Col(i) * 1.7f);
            var ins = new Mesh(); foreach (var p in pieces) if (!p.name.Contains("glass") && p.name != "blade") ins.Add(p.lod[0]); var t2 = new Bvh(ins); t2.Freeze(); V Col2(int i) { int m = ins.M[i]; if (m == Skin) return new V(.16f, .22f, .36f); if (m == Lens) return new V(1, 1, .85f); var c = palette[m - Pal]; return new V(c.r, c.g, c.b) / 100f; }
            Preview.Shot(shots + "/b_eye.png", ins, t2, new V(.35f, .45f, 1.72f), new V(.3f, .2f, 3), 75, Col2);
        }
    }
    static bool Seat(V c) => c.X > -.12f && c.X < .56f && c.Y > -.45f && c.Y < .1f && (c.Z > 1.42f && c.Z < 2.08f || c.Z > .85f && c.Z < 1.25f);

    // One straight blade along +Z from its hinge, cut into five lengths. Mirrored so the blunt edge leads a clockwise rotor.
    static void Blades()
    {
        var b = g["rotor_blade_01"]; V Mid(float z) { var s = b.Clip(V.UnitZ, z - .05f).Clip(-V.UnitZ, -z - .05f); var (lo, hi) = s.Bounds(); return (lo + hi) / 2; }
        var root = Mid(-1.3f); var end = Mid(-4.9f); float az = MathF.Atan2(end.X - root.X, -(end.Z - root.Z)); Console.WriteLine($"blade sweep {az * 57.3f:f2} deg, offset {root.X + (root.Z) * MathF.Tan(az):f3}, root y {root.Y:f3}, tip y {end.Y:f3}");
        float cs = MathF.Cos(az), sn = MathF.Sin(az); const float hinge = .30f, len = 4.95f; float y0 = 1.99f;
        // rotate so the span is -Z, turn it to +Z, then mirror X to put the leading edge in front
        var m = b.Map(p => { float x = p.X * cs + p.Z * sn, z = -p.X * sn + p.Z * cs; return new V(-x, p.Y - y0, -z); }).Map(p => new V(-p.X, p.Y, p.Z), true);
        var (l, h) = m.Bounds(); Console.WriteLine($"blade span {l.Z:f3}..{h.Z:f3} chord {l.X:f3}..{h.X:f3}"); float off = (Slice(m, 3f).lo.X + Slice(m, 3f).hi.X) / 2;
        m = m.Map(p => new V(p.X - off * Math.Clamp((p.Z - .5f) / 1, 0, 1), p.Y, p.Z - hinge)); float seg = len / 5;
        for (int i = 0; i < 5; i++)
        {
            var s = m; if (i > 0) s = s.Clip(V.UnitZ, i * seg); if (i < 4) s = s.Clip(-V.UnitZ, -(i + 1) * seg); int k = i; s = s.Map(p => new V(p.X, p.Y, p.Z - k * seg));
            var pc = new Piece { name = "blade" + (i + 1), moving = true, before = s.Tris }; pc.src.Add(s, K(C.Blade)); if (i == 4) for (int t = 0; t < pc.src.Tris; t++) if (pc.src.C(t).Z > seg - .16f) pc.src.M[t] = K(C.Tip); pieces.Add(pc);
        }
    }
    static (V lo, V hi) Slice(Mesh m, float z) => m.Clip(V.UnitZ, z - .1f).Clip(-V.UnitZ, -z - .1f).Bounds();

    // Spinning-blade sheets and the tactical screen: UVs are given directly in P2.
    static readonly Dictionary<Mesh, List<V2>> given = new();
    public static IEnumerable<(string, V, Mesh)> Extra()
    {
        const float hinge = .30f, seg = .99f;
        for (int i = 0; i < 5; i++)
        {
            float r0 = i == 0 ? .55f : hinge + i * seg, r1 = hinge + (i + 1) * seg; yield return ("blur" + (i + 1), V.Zero, Sector(r0, r1, 30, 14, new V(0, 0, -(hinge + i * seg)), r => (r - .3f) / 4.95f, false));
        }
        yield return ("fanblur", V.Zero, Sector(.06f, .375f, 180, 40, V.Zero, r => r / .375f, true));
        yield return ("pontoon", V.Zero, Parts.Float()); yield return ("floatbag", V.Zero, Parts.Bag()); yield return ("rescuechute", V.Zero, Rescue.Chute()); yield return ("floatposts", V.Zero, Parts.FloatPosts());
        foreach (var a in Arsenal.Pieces()) yield return a; foreach (var a in Belly.Pieces()) yield return a; yield return ("rocket127", V.Zero, Stores.Rocket()); yield return ("hornet", V.Zero, Hornet.Missile()); yield return ("hornetpod", V.Zero, Hornet.Pod()); yield return ("boostpod", V.Zero, Boost.Pod()); yield return ("speakerpod", V.Zero, Loudspeaker.Pod()); yield return ("skiprack", V.Zero, Skipper.Rack()); yield return ("skipdrum", V.Zero, Skipper.Drum()); yield return ("servicepod", V.Zero, Service.Pod()); foreach (float k in new[] { -1f, 1f }) yield return (k < 0 ? "servicedoor_L" : "servicedoor_R", new V(k * Service.Hinge.X, Service.Hinge.Y, 0), Kit.Side(Service.Door(), k)); yield return ("cannon", V.Zero, Cannon.Frame()); yield return ("cannondrum", Cannon.Drum, Cannon.Turn()); yield return ("clockcase", V.Zero, Cabin.ClockCase()); yield return ("marlin", V.Zero, Marlin.Whole()); yield return ("marlinbody", V.Zero, Marlin.Body()); yield return ("marlinscrew", V.Zero, Marlin.Screw()); yield return ("marlincan", V.Zero, Marlin.Can()); yield return ("marlinchute", V.Zero, Marlin.Chute()); yield return ("marlincradle", V.Zero, Marlin.Cradle()); yield return ("drifterpod", V.Zero, Drifter.Pod()); yield return ("driftercan", V.Zero, Drifter.Can()); yield return ("drifterballoon", V.Zero, Drifter.Balloon()); yield return ("snarepod", V.Zero, Snare.Pod()); yield return ("snareshell", V.Zero, Snare.Shell4()); yield return ("snarerope", V.Zero, Snare.Dye()); yield return ("lance", V.Zero, Lance.Pod()); yield return ("lancehead", V.Zero, Lance.Head()); yield return ("blackout", V.Zero, Blackout.Missile()); yield return ("blackoutrail", V.Zero, Blackout.Rail()); yield return ("dazzler", V.Zero, Dazzler.Pod()); yield return ("dazzlerarms", V.Zero, Dazzler.Arms()); yield return ("dazzlereye", V.Zero, Dazzler.Eye()); yield return ("monarch", V.Zero, Monarch.Rocket()); yield return ("monarchfull", V.Zero, Monarch.Full()); yield return ("monarchload", V.Zero, Monarch.Load()); yield return ("monarchmine", V.Zero, Monarch.Mine()); yield return ("monarchrack", V.Zero, Monarch.Rack()); yield return ("zipper", V.Zero, Zipper.Rocket()); yield return ("zipperrack", V.Zero, Zipper.Rack()); yield return ("torch", V.Zero, Torch.Canister()); yield return ("torchrack", V.Zero, Torch.Rack()); yield return ("tetherpod", V.Zero, Tether.Pod()); yield return ("tether", V.Zero, Tether.Missile()); yield return ("decoypod", V.Zero, Decoy.Pod()); yield return ("decoyfish", V.Zero, Decoy.Fish()); yield return ("pod127", V.Zero, Stores.Pod()); yield return ("case30", V.Zero, Stores.Case(.0175f, .113f, .0155f)); yield return ("case40", V.Zero, Stores.Case(.021f, .050f, .020f)); yield return ("pod40", V.Zero, Stores.GrenadePod()); yield return ("winch", V.Zero, Stores.Winch()); yield return ("groundcart", V.Zero, GroundCart.Body()); yield return ("groundwheel", V.Zero, GroundCart.Wheel()); yield return ("groundplug", V.Zero, GroundCart.Plug()); yield return ("sentryrack", V.Zero, Sentry.Rack()); yield return ("sentrytrunk", V.Zero, Sentry.Trunk()); yield return ("sentryleg", Sentry.Hip, Sentry.Leg()); yield return ("sentryhead", Sentry.Head, Sentry.Top()); yield return ("sentrygun", Sentry.Gun, Sentry.Barrel()); yield return ("sentrycover", V.Zero, Sentry.Cover()); yield return ("starpod", V.Zero, Stores.StarPod()); yield return ("smokepod", V.Zero, Stores.SmokePod()); yield return ("smokeshell", V.Zero, Stores.SmokeShell()); yield return ("mine", V.Zero, Stores.Mine()); yield return ("minepod", V.Zero, Stores.MinePod()); yield return ("starshell", V.Zero, Stores.StarShell()); yield return ("starchute", V.Zero, Stores.StarChute()); yield return ("winchdrum", V.Zero, Stores.WinchDrum()); yield return ("hook", V.Zero, Stores.Hook()); yield return ("collar", V.Zero, Stores.Collar()); yield return ("tubes40", Stores.Cluster, Stores.GrenadeTubes()); yield return ("lampmount", V.Zero, Stores.LampMount()); yield return ("lampyoke", V.Zero, Stores.LampYoke()); yield return ("lamp", V.Zero, Stores.Lamp());
        yield return ("lasernoseglass", Belly.NoseAt, Belly.Pane());
        yield return ("displays", new V(0, .1f, 2f), Displays()); yield return ("eyepic", new V(0, .1f, 2f), Displays(1)); yield return ("eyemarks", new V(0, .1f, 2f), Displays(2));
        var desk = new Bvh(Cabin.Desk(g)); desk.Freeze(); foreach (var (n, at, lit, uv) in Cabin.Lit(desk)) { given[lit] = uv; yield return (n, at, lit); }
        var q = new Mesh(); q.P.AddRange(new[] { new V(-.5f, -.5f, 0), new V(-.5f, .5f, 0), new V(.5f, .5f, 0), new V(.5f, -.5f, 0) }); q.T.AddRange(new[] { 0, 1, 2, 0, 2, 3 }); q.M.AddRange(new[] { 0, 0 }); given[q] = new() { new(0, 0), new(0, 1), new(1, 1), new(1, 0) }; yield return ("quad", V.Zero, q);
    }
    // The stock tactical screen is one 1024 x 512 picture holding every page. Each page gets its own patch inside a modelled box: flat in the square boxes, following the glass of the tubes.
    // four corners and an open cross, laid on the curved glass
    static Mesh Marks(Bvh on, V centre, V into)
    {
        var m = new Mesh(); var r = V.Normalize(V.Cross(V.UnitY, into)); var u = V.Cross(into, r); V At(float x, float y) { var o = centre - into * .03f + r * x + u * y; return o + into * (on.Hit(o, into, 1, false, out _) - .0060f); }
        void Bar(float x0, float y0, float x1, float y1) { const float k = .0007f; bool flat = MathF.Abs(x1 - x0) > MathF.Abs(y1 - y0); int n = 6; for (int i = 0; i < n; i++) { float a = i / (float)n, c = (i + 1) / (float)n; float xa = x0 + (x1 - x0) * a, xb = x0 + (x1 - x0) * c, ya = y0 + (y1 - y0) * a, yb = y0 + (y1 - y0) * c; int b = m.P.Count; if (flat) m.P.AddRange(new[] { At(xa, ya - k), At(xa, ya + k), At(xb, yb + k), At(xb, yb - k) }); else m.P.AddRange(new[] { At(xa - k, ya), At(xa + k, ya), At(xb + k, yb), At(xb - k, yb) }); foreach (var t in new[] { new[] { 0, 1, 2 }, new[] { 0, 2, 3 } }) { int p = b + t[0], q = b + t[1], w = b + t[2]; if (V.Dot(V.Cross(m.P[q] - m.P[p], m.P[w] - m.P[p]), into) > 0) (q, w) = (w, q); m.T.AddRange(new[] { p, q, w }); m.M.Add(0); } } }
        foreach (float sx in new[] { -1f, 1f }) foreach (float sy in new[] { -1f, 1f }) { Bar(sx * .070f, sy * .050f, sx * .052f, sy * .050f); Bar(sx * .070f, sy * .050f, sx * .070f, sy * .034f); }
        foreach (float s in new[] { -1f, 1f }) { Bar(s * .006f, 0, s * .024f, 0); Bar(0, s * .006f, 0, s * .024f); } given[m] = m.P.Select(_ => new V2(16 / 1024f, 1 - 272 / 1024f)).ToList(); return m; // the green lamp on the sheet of the lit switches
    }
    static Mesh Displays(int eye = 0) // 1: a second sheet over the glass of monitor 2 for the missile camera, 2: the sight marks on it
    {
        var m = new Mesh(); var uv = new List<V2>(); var dash = new Bvh(g["inst_panel"]); dash.Freeze(); var side = new Bvh(g["fuselage"]); side.Freeze();
        // edge: the outline of the opening, a direction in, the point on the rim out. The page is cut to it, so it reaches the frame everywhere.
        void Page(string name, Bvh on, V centre, V into, float w, float h, (float x0, float y0, float x1, float y1) px, Func<float, V2> edge, bool tube = false)
        {
            into = V.Normalize(into); var r = V.Normalize(V.Cross(V.UnitY, into)); var u = V.Cross(into, r); int n = 96, rings = tube ? 14 : 1, b = m.P.Count; float lo = 9, hi = -9; var start = centre - into * .03f; float mid = on.Hit(start, into, 1, false, out _);
            var deep = new float[n]; Array.Fill(deep, mid); // the glass only curves away: a nearer hit is the frame, and there the page carries on behind it
            void Add(V2 q, int i)
            {
                var o = start + r * (q.X * w / 2) + u * (q.Y * h / 2); float d = on.Hit(o, into, 1, false, out _); if (tube) d = deep[i] = Math.Clamp(d, deep[i], deep[i] + .004f); lo = MathF.Min(lo, d - mid); hi = MathF.Max(hi, d - mid);
                m.P.Add(o + into * ((tube ? d - .0015f : mid - .0008f) - .0020f * eye)); uv.Add(new V2((px.x0 + (q.X + 1) / 2 * (px.x1 - px.x0)) / 1024, (px.y0 + (q.Y + 1) / 2 * (px.y1 - px.y0)) / 512));
            }
            Add(V2.Zero, 0); for (int k = 1; k <= rings; k++) for (int i = 0; i < n; i++) Add(edge(i * 2 * MathF.PI / n) * k / rings, i);
            void Tri(int x, int y, int z) { m.T.AddRange(new[] { b + x, b + z, b + y }); m.M.Add(0); }
            for (int i = 0; i < n; i++) { int a = i, c = (i + 1) % n; Tri(0, 1 + a, 1 + c); for (int k = 1; k < rings; k++) { int x = 1 + (k - 1) * n, y = 1 + k * n; Tri(x + a, y + a, y + c); Tri(x + a, y + c, x + c); } }
            Console.WriteLine($"display {name,-10} {w * 1000:f0} x {h * 1000:f0} mm, page {(px.x1 - px.x0) / (px.y1 - px.y0) / (w / h):f2} of its shape, glass depth {lo * 1000:f1}..{hi * 1000:f1} mm");
        }
        static float Sg(float v) => MathF.Abs(v) < 1e-5f ? 0 : MathF.Sign(v);
        Func<float, V2> Tube(float p) => t => { float c = MathF.Cos(t), q = MathF.Sin(t); return new V2(Sg(c) * MathF.Pow(MathF.Abs(c), 2 / p), Sg(q) * MathF.Pow(MathF.Abs(q), 2 / p)); };
        Func<float, V2> Box(float w, float h, float round) => t => { int k = (int)MathF.Round(t / (2 * MathF.PI / 96)) % 96, side = k / 24; float f = (k % 24) / 23f * MathF.PI / 2 + side * MathF.PI / 2; float cx = side is 0 or 3 ? 1 : -1, cy = side < 2 ? 1 : -1; return new V2(cx * (1 - 2 * round / w) + MathF.Cos(f) * 2 * round / w, cy * (1 - 2 * round / h) + MathF.Sin(f) * 2 * round / h); };
        Func<float, V2> Octagon(float cut) => t => { float c = MathF.Cos(t), q = MathF.Sin(t), a = MathF.Abs(c), e = MathF.Abs(q); float k = MathF.Min(1 / MathF.Max(a, e), (2 - cut) / (a + e)); return new V2(c * k, q * k); };
        var cam = (5f, 132f, 503f, 509f); V left = new(-.2204f, 0, .9754f), right = new(.2205f, 0, .9754f);
        if (eye > 0) { var i2 = new V(-.8490f, -.4402f, .2922f); var q2 = V.Normalize(V.Cross(V.UnitY, i2)); var c2 = new V(-.4440f, .0320f, 1.4980f) - q2 * .0057f + V.Cross(V.Normalize(i2), q2) * .0055f; if (eye == 1) { Page("missile", side, c2, i2, .248f, .183f, (0, 0, 1024, 512), Tube(5), true); given[m] = uv; return m; } return Marks(side, c2, V.Normalize(i2)); }
        // the pages lie where ScreenPages() in the Unity script puts them
        Page("tail fan", dash, new V(-.1633f, .2347f, 2.4382f), V.UnitZ, .0688f, .0790f, (322, 0, 433, 128), Box(.0688f, .0790f, .0004f)); // was the camera; the owner: "just make that panel be something else"
        Page("attitude", dash, new V(-.0445f, .2479f, 2.4485f), V.UnitZ, .0838f, .0838f, (791, 281, 1021, 511), Octagon(.498f));
        Page("weapon", dash, new V(-.0445f, .1066f, 2.4485f), V.UnitZ, .0838f, .0838f, (791, 48, 1021, 278), Octagon(.498f));
        Page("status", dash, new V(.1068f, .1723f, 2.4381f), V.UnitZ, .1405f, .1905f, (513, 130, 785, 511), Tube(5.5f), true);
        Page("turbine L", dash, new V(-.2965f, .1081f, 2.34f) + V.Normalize(left) * .09f + new V(.9754f, 0, .2204f) * .02075f, left, .0712f, .0618f, (4, 0, 151, 128), Box(.0712f, .0618f, .0081f));
        Page("turbine R", dash, new V(.3308f, .1118f, 2.33f) + V.Normalize(right) * .09f - new V(.9754f, 0, -.2205f) * .0213f, right, .0745f, .0581f, (155, 0, 319, 128), Box(.0745f, .0581f, .0081f));
        Page("monitor 1", side, new V(-.4299f, .056f, .936f), new V(-.9857f, -.1687f, -.0005f), .232f, .193f, cam, Tube(8), true);
        var in2 = new V(-.8490f, -.4402f, .2922f); var r2 = V.Normalize(V.Cross(V.UnitY, in2)); Page("monitor 2", side, new V(-.4440f, .0320f, 1.4980f) - r2 * .0057f + V.Cross(V.Normalize(in2), r2) * .0055f, in2, .248f, .183f, cam, Tube(5), true);
        given[m] = uv; return m;
    }
    static Mesh Sector(float r0, float r1, float half, int n, V move, Func<float, float> v, bool sideways)
    {
        var m = new Mesh(); var uv = new List<V2>();
        for (int side = 0; side < 2; side++)
        {
            int b = m.P.Count;
            for (int i = 0; i <= n; i++) foreach (var r in new[] { r0, r1 }) { float a = (-half + 2 * half * i / n) * MathF.PI / 180; var p = new V(r * MathF.Sin(a), 0, r * MathF.Cos(a)); m.P.Add(sideways ? new V(p.X, p.Z, 0) : p + move); uv.Add(new((float)i / n, v(r))); }
            for (int i = 0; i < n; i++) { int a = b + 2 * i; int[] t = { a, a + 1, a + 3, a, a + 3, a + 2 }; if (side == 1) t = new[] { a, a + 3, a + 1, a, a + 2, a + 3 }; m.T.AddRange(t); m.M.Add(0); m.M.Add(0); }
        }
        given[m] = uv; return m;
    }

    static void Emit(BinaryWriter w, string name, V pivot, Mesh m, Bvh shade, float crease, bool flat = false, Shading smooth = null, int[] charts = null)
    {
        int n = m.Tris; var cn = Corners(m, crease, out var fn);
        // one answer for all the triangles that meet at a corner, or neighbours would show as angular patches: the average by size, which keeps large panels flat and leaves the bend to the
        // rounded edge between them; on gently curved skin the detailed surface knows better, as long as it nearly agrees
        if (smooth != null) Parallel.For(0, 3 * n, c => { var o = smooth.At(m.P[m.T[c]], cn[c], cn[c]); if (V.Dot(o, cn[c]) > .985f) cn[c] = o; });
        var ao = new float[3 * n]; if (shade == null) Array.Fill(ao, 1f); if (shade != null) Parallel.For(0, 3 * n, c =>
        {
            if (m.M[c / 3] < Pal || m.M[c / 3] == K(C.Optic)) { ao[c] = 1; return; }
            var o = m.P[m.T[c]] * .98f + m.C(c / 3) * .02f + fn[c / 3] * 3e-3f; float sum = 0, all = 0; foreach (var d in dirs) { float z = V.Dot(d, cn[c]); if (z <= .05f || V.Dot(d, fn[c / 3]) <= .02f) continue; all += z; float h = shade.Hit(o, d, .8f, false, out _); sum += z * MathF.Min(1, h / .8f); }
            ao[c] = all > 0 ? sum / all : 1;
        });
        given.TryGetValue(m, out var g2); var coat = Finish.Of(name); var pos = new List<V>(); var nor = new List<V>(); var uv = new List<V2>(); var map = new Dictionary<(int, V, V2), int>(); var sub = new SortedDictionary<int, List<int>>();
        for (int t = 0; t < n; t++)
        {
            bool painted = coat != null && !float.IsNaN(coat[3 * t].X); int slot = painted ? 4 + Finish.Sheet(name) : Math.Min(m.M[t], 3); if (!sub.TryGetValue(slot, out var ix)) sub[slot] = ix = new(); int chart = charts != null && t < charts.Length && charts[t] >= 0 ? charts[t] : Chart(fn[t], m.C(t), Slope(name));
            for (int k = 0; k < 3; k++)
            {
                int c = 3 * t + k, i = m.T[c]; var p = m.P[i]; V2 u;
                if (painted) u = coat[c]; else if (g2 != null) u = g2[i]; else if (m.M[t] == Skin) u = SkinUV(p, chart); else if (m.M[t] >= Pal) u = new V2((m.M[t] - Pal + .5f) / Cols, MathF.Round((.06f + .88f * ao[c]) * 40) / 40); else u = new V2(p.X, p.Y);
                var q = new V(MathF.Round(cn[c].X, 3), MathF.Round(cn[c].Y, 3), MathF.Round(cn[c].Z, 3)); if (!map.TryGetValue((i, q, u), out int j)) { map[(i, q, u)] = j = pos.Count; pos.Add(p - pivot); nor.Add(cn[c]); uv.Add(u); } ix.Add(j);
            }
        }
        w.Write(name); w.Write(pivot.X); w.Write(pivot.Y); w.Write(pivot.Z); w.Write(pos.Count); for (int i = 0; i < pos.Count; i++) { w.Write(pos[i].X); w.Write(pos[i].Y); w.Write(pos[i].Z); w.Write(nor[i].X); w.Write(nor[i].Y); w.Write(nor[i].Z); w.Write(uv[i].X); w.Write(uv[i].Y); }
        w.Write(sub.Count); foreach (var (s, ix) in sub) { w.Write(s); w.Write(ix.Count); foreach (var i in ix) w.Write(i); }
    }

    // ---- paint sheet: left side, right side, plan view, and a plain strip for end-on faces. 4096 square.
    const float Px = 4096f / 11.6f, Z0 = -7.05f, Y0 = -1.0f;
    // the slope along the top edge of a sponson flattens towards its tail: all of it takes the side view, or the colours change in a zigzag
    // On a rounded edge that lies between side and top, neighbours would take turns: a triangle with two neighbours of the other view joins them.
    static void Settle(Mesh m, int laid)
    {
        var by = new Dictionary<(int, int), List<int>>(); for (int t = 0; t < m.Tris; t++) if (m.M[t] >= laid) for (int k = 0; k < 3; k++) { int a = m.T[3 * t + k], b = m.T[3 * t + (k + 1) % 3]; var e = a < b ? (a, b) : (b, a); if (!by.TryGetValue(e, out var l)) by[e] = l = new(2); l.Add(t); }
        for (int pass = 0; pass < 4; pass++)
        {
            int moved = 0;
            for (int t = 0; t < m.Tris; t++)
            {
                int me = m.M[t] - laid; if (me is < 0 or > 2) continue; var n = m.N(t); float x = MathF.Abs(n.X), y = MathF.Abs(n.Y); if (x > 3 * y || y > 3 * x) continue; int other = -1, votes = 0;
                for (int k = 0; k < 3; k++) { int a = m.T[3 * t + k], b = m.T[3 * t + (k + 1) % 3]; foreach (int u in by[a < b ? (a, b) : (b, a)]) if (u != t) { int c = m.M[u] - laid; if (c == me || c == 3 || (c == 2) == (me == 2)) continue; if (c == other) votes++; else if (other < 0) { other = c; votes = 1; } } }
                if (votes >= 2) { m.M[t] = laid + other; moved++; }
            }
            if (moved == 0) break;
        }
    }
    static float Slope(string name) => name.StartsWith("sponson") ? 2.6f : 1.15f;
    static int Chart(V n, V at, float slope = 1.15f) { if (n.Y < -.45f && MathF.Abs(n.Z) <= .9f) return at.X < 0 ? 0 : 1; /* undersides take the low part of the side view, so they get the belly colour */ float x = MathF.Abs(n.X), y = MathF.Abs(n.Y), z = MathF.Abs(n.Z); if (z > .9f) return 3; return x * slope >= y ? (n.X < 0 ? 0 : 1) : 2; }
    static PointF Pix(float z, float v, int chart) => chart switch { 0 => new(4096 - (z - Z0) * Px, 1420 - (v - Y0) * Px), 1 => new((z - Z0) * Px, 2860 - (v - Y0) * Px), _ => new((z - Z0) * Px, 3390 + Math.Clamp(v, -1.45f, 1.45f) * Px) };
    static V2 SkinUV(V p, int chart) { if (chart == 3) return new V2((40 + (p.X + 1.7f) * Px) / 4096f, 1 - (3990 + Math.Clamp(p.Y, -1f, 3f) * 25) / 4096f); var q = Pix(p.Z, chart == 2 ? p.X : p.Y, chart); return new V2(q.X / 4096f, 1 - q.Y / 4096f); }

    // Two greys after the AH-1Z drawing: dark on top, light below, a soft wavy edge between them, dark low-contrast markings.
    static float Edge(float z)
    {
        (float z, float y)[] k = { (-9f, 9f), (-5.45f, 4f), (-5.15f, .80f), (-4.2f, .70f), (-2.5f, .62f), (-1.3f, .50f), (-.6f, .57f), (.55f, .57f), (.75f, .16f), (1.6f, .02f), (2.4f, -.14f), (3.2f, -.26f), (4.2f, -.34f) }; int i = 1; while (i < k.Length - 1 && k[i].z < z) i++; float t = Math.Clamp((z - k[i - 1].z) / (k[i].z - k[i - 1].z), 0, 1); t = t * t * (3 - 2 * t);
        return k[i - 1].y + (k[i].y - k[i - 1].y) * t + (z > -5.1f ? .030f * MathF.Sin(z * 3.1f + .6f) + .018f * MathF.Sin(z * 7.3f + 2) : 0);
    }
    // Marines Grey is the owner's drawing: dark above, light below. The others follow the game's own: one matt pattern around the whole body, faint numbers, no nation.
    record Scheme(string name, V upper, V lower, V[] blotch, bool stripes, Color ink, Color mid, string service, string number, string serial, float grain);
    static readonly Scheme[] schemes = {
        new("BT_Marines", new(62, 65, 69), new(150, 154, 157), new V[0], false, Color.FromArgb(58, 60, 64), Color.FromArgb(122, 126, 130), "MARINES", "09", "165809", .020f),
        new("BT_Livery", new(33, 47, 76), new(33, 47, 76), new[] { new V(27, 39, 64) }, false, Color.FromArgb(96, 110, 134), Color.FromArgb(70, 84, 110), "THUNDERBOLT", "01", "N01BT", .025f),
        new("BT_Night", new(40, 41, 44), new(40, 41, 44), new[] { new V(33, 34, 36) }, false, Color.FromArgb(70, 72, 76), Color.FromArgb(58, 60, 64), "THUNDERBOLT", "01", "165802", .025f),
        new("BT_Desert", new(178, 152, 122), new(178, 152, 122), new[] { new V(132, 98, 74), new V(200, 180, 152) }, true, Color.FromArgb(96, 74, 56), Color.FromArgb(112, 88, 68), "31", "31", "165831", .030f),
        new("BT_Woodland", new(116, 104, 80), new(116, 104, 80), new[] { new V(66, 78, 50), new V(40, 44, 34) }, false, Color.FromArgb(172, 168, 144), Color.FromArgb(152, 146, 122), "17", "17", "165817", .035f) };
    static float Rough(float x, float y)
    {
        static float Dot(int a, int b) { uint h = (uint)(a * 73856093 ^ b * 19349663); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return (h & 0xffff) / 65535f; }
        int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y); float u = Smooth(0, 1, x - i), v = Smooth(0, 1, y - j); return (Dot(i, j) * (1 - u) + Dot(i + 1, j) * u) * (1 - v) + (Dot(i, j + 1) * (1 - u) + Dot(i + 1, j + 1) * u) * v;
    }
    // The camouflage at a place along the hull (z) and around it (v): big shapes with ragged, sprayed-to-a-mask edges.
    static V Pattern(Scheme k, float z, float v)
    {
        var c = k.upper; for (int b = 0; b < k.blotch.Length; b++)
        {
            float o = 31.7f * (b + 1), bend = Rough(z * 2.6f + o, v * 2.6f) - .5f, ragged = (Rough(z * 9 + o, v * 9 + o) - .5f) * .10f, f;
            if (k.stripes) f = .5f + .34f * MathF.Sin((z + .35f * v + bend * .55f) * 8.2f + b * 2.4f) + (Rough(z * 1.5f + o, v * 1.9f) - .5f) * .75f + ragged;
            else f = Rough(z * 1.25f + bend * .7f + o, v * 1.6f - bend * .6f + o) * .72f + Rough(z * 3.1f - o, v * 3.4f + o) * .28f + ragged;
            c = V.Lerp(c, k.blotch[b], Smooth(-.012f, .012f, f - (k.stripes ? .60f : b == 0 ? .49f : .60f)));
        }
        return c;
    }
    static float Smooth(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
    static (float z, float y) At(int px, int py) => py < 1433 ? ((4096 - px) / Px + Z0, (1420 - py) / Px + Y0) : (px / Px + Z0, (2860 - py) / Px + Y0);
    static void Coat(Bitmap bmp, float[] noise, Scheme k)
    {
        const int N = 4096; var raw = new byte[N * N * 4];
        Parallel.For(0, N, py => { for (int px = 0; px < N; px++)
        {
            float up; var top = k.upper; // 1 = upper colour
            if (k.blotch.Length > 0) { up = 1; if (py < 3950) { float z, v; if (py >= 2869) { z = px / Px + Z0; v = (py - 3390) / Px; } else { (z, v) = At(px, py); v = py < 1433 ? -2.2f - v * .8f : 2.2f + v * .8f; } top = Pattern(k, z, v); } } /* left and right differ, and the top runs on into the sides */
            else if (py >= 3950) { float y = (py - 3990) / 25f; up = Math.Clamp((y - .30f) / .25f, 0, 1); }
            else if (py >= 2869) up = 1;
            else { var (z, y) = At(px, py); up = Math.Clamp((y - Edge(z)) / .022f + .5f, 0, 1); }
            up = up * up * (3 - 2 * up);
            var c = V.Lerp(k.lower, top, up); int i = 4 * (py * N + px); raw[i] = (byte)c.Z; raw[i + 1] = (byte)c.Y; raw[i + 2] = (byte)c.X; raw[i + 3] = 255;
        } });
        var d = bmp.LockBits(new Rectangle(0, 0, N, N), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb); System.Runtime.InteropServices.Marshal.Copy(raw, 0, d.Scan0, raw.Length); bmp.UnlockBits(d);
        using var a = Graphics.FromImage(bmp); a.SmoothingMode = SmoothingMode.AntiAlias; a.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var ink = new SolidBrush(k.ink); using var mid = new SolidBrush(k.mid); using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }; using var big = new Font("Arial", 64, FontStyle.Bold, GraphicsUnit.Pixel); using var num = new Font("Arial", 84, FontStyle.Bold, GraphicsUnit.Pixel);
        for (int c = 0; c < 2; c++)
        {
            Slanted(a, k.service, big, ink, -2.97f, .43f, c, fmt); a.DrawString(k.number, num, ink, Pix(2.62f, -.42f, c), fmt); a.DrawString(k.name == "BT_Marines" ? "N" : k.number, num, ink, Pix(-6.36f, 2.15f, c), fmt);
            // star and bars, low visibility: ink disc and bars, light star
            if (k.name != "BT_Marines") continue; var o = Pix(-.09f, .34f, c); float R = .135f * Px; a.FillRectangle(ink, o.X - 2 * R, o.Y - R * .26f, 4 * R, R * .52f); a.FillRectangle(mid, o.X - 1.86f * R, o.Y - R * .13f, 3.72f * R, R * .26f); a.FillEllipse(ink, o.X - R, o.Y - R, 2 * R, 2 * R);
            a.FillPolygon(mid, Enumerable.Range(0, 10).Select(i => { float q = i * MathF.PI / 5 - MathF.PI / 2, r = i % 2 == 0 ? R * .97f : R * .37f; return new PointF(o.X + r * MathF.Cos(q), o.Y + r * MathF.Sin(q)); }).ToArray());
        }
        Stencils(a, mid, mid, k.serial); int Far(Color q) => Math.Abs(q.R - (int)k.upper.X) + Math.Abs(q.G - (int)k.upper.Y); Tops(a, Far(k.ink) > Far(k.mid) ? ink : mid, k.upper);
    }
    // What is painted on the surfaces one looks down on: rough walkways on the roof and the engine covers, and where not to stand.
    static void Tops(Graphics a, Brush pale, V under)
    {
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }; using var tiny = new Font("Arial", 15, FontStyle.Bold, GraphicsUnit.Pixel); using var small = new Font("Arial", 11, FontStyle.Bold, GraphicsUnit.Pixel);
        var c = V.Lerp(under, new V(30, 31, 33), .55f); using var rough = new SolidBrush(Color.FromArgb((int)c.X, (int)c.Y, (int)c.Z)); using var edge = new Pen(((SolidBrush)pale).Color, 2f); var rng = new Random(12); using var grit = new SolidBrush(Color.FromArgb(60, 190, 190, 186));
        void Walk(float z0, float x0, float z1, float x1)
        {
            var p = Pix(z0, x0, 2); var q = Pix(z1, x1, 2); var r = RectangleF.FromLTRB(Math.Min(p.X, q.X), Math.Min(p.Y, q.Y), Math.Max(p.X, q.X), Math.Max(p.Y, q.Y)); a.FillRectangle(rough, r); int n = (int)(r.Width * r.Height / 30); for (int i = 0; i < n; i++) a.FillRectangle(grit, r.X + (float)rng.NextDouble() * (r.Width - 2), r.Y + (float)rng.NextDouble() * (r.Height - 2), 1.4f, 1.4f); a.DrawRectangle(edge, r.X, r.Y, r.Width, r.Height);
        }
        void Text(string t, float z, float x, Font f, float turn = 0) { var p = Pix(z, x, 2); a.TranslateTransform(p.X, p.Y); a.RotateTransform(turn); a.DrawString(t, f, pale, 0, 0, fmt); a.ResetTransform(); }
        foreach (float k in new[] { -1f, 1f })
        {
            Walk(-.70f, k * .50f, .02f, k * .70f); // engine covers
            Walk(.98f, k * .20f, 1.72f, k * .34f); Text("HOIST POINT", -2.62f, k * .16f, small); Text("NO STEP", -5.75f, k * .75f, tiny);
        }
        Text("NO STEP FORWARD OF THIS LINE", 1.80f, 0, small, 90); Text("GEARBOX OIL  CHECK DAILY", -.30f, 0, small, 90); Text("NO HAND HOLD", -4.6f, 0, small);
    }
    static void Slanted(Graphics a, string text, Font f, Brush b, float z, float y, int c, StringFormat fmt) { var t = Pix(z, y, c); a.TranslateTransform(t.X, t.Y); a.RotateTransform(c == 0 ? -4.3f : 4.3f); a.DrawString(text, f, b, 0, 0, fmt); a.ResetTransform(); }
    // The small print: what a crew chief needs to read.
    static void Stencils(Graphics a, Brush ink, Brush warn, string serial)
    {
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }; using var tiny = new Font("Arial", 15, FontStyle.Bold, GraphicsUnit.Pixel); using var small = new Font("Arial", 11, FontStyle.Bold, GraphicsUnit.Pixel); using var ser = new Font("Arial", 30, FontStyle.Bold, GraphicsUnit.Pixel); using var pen = new Pen(((SolidBrush)warn).Color, 3);
        for (int c = 0; c < 2; c++)
        {
            foreach (var (t, z, y, w) in new[] { ("DANGER  TAIL ROTOR", -5.55f, .62f, true), ("KEEP CLEAR  INTAKE", .35f, .885f, true), ("HOT EXHAUST", -1.10f, 1.22f, true), ("NO STEP", -1.02f, .92f, false), ("NO STEP", .80f, -.268f, false), ("STEP", 1.66f, -.305f, false), ("FUEL  JP-8", -.44f, -.45f, false), ("AMMO 30 MM", .66f, -.515f, false), ("AVIONICS  BAY", 1.72f, -.515f, false), (c == 0 ? "HYDRAULICS" : "AVIONICS", -1.72f, .217f, false), ("BATTERY", -2.32f, .222f /* clear of the big letters */, false), ("OXYGEN", -1.03f, .475f, false), ("GROUND HERE", -1.92f, -.03f, false), ("LIFT HERE", -3.92f, .27f, false), ("EXT PWR 28V DC", .30f, -.05f, false), ("CONTROL  RODS", 1.10f, -.205f, false), ("DO NOT PAINT", 2.80f, -.752f, true), ("COOLING", 2.51f, -.738f, false) }) { var p = Pix(z, y, c); a.DrawString(t, tiny, w ? warn : ink, p, fmt); }
            Slanted(a, serial, ser, ink, -4.62f, .56f, c, fmt); var q = Pix(-5.55f, .55f, c); foreach (float s in new[] { -1f, 1f }) a.DrawLines(pen, new[] { new PointF(q.X + s * 96, q.Y - 30), new PointF(q.X + s * 112, q.Y - 20), new PointF(q.X + s * 96, q.Y - 10) });
            a.DrawString("RESCUE", tiny, warn, Pix(1.70f, -.16f, c), fmt); var h = Pix(1.70f, -.205f, c); float dir = c == 0 ? 1 : -1; a.FillPolygon(warn, new[] { new PointF(h.X - 26, h.Y - 5), new PointF(h.X + 8, h.Y - 5), new PointF(h.X + 8, h.Y - 12), new PointF(h.X + 28, h.Y), new PointF(h.X + 8, h.Y + 12), new PointF(h.X + 8, h.Y + 5), new PointF(h.X - 26, h.Y + 5) });
        }
    }
    // A machine that is looked after: panels a hair apart in tone, a light haze right behind the exhausts, a touch of dust underneath. 1 = clean.
    static float[] Wear(float[] noise)
    {
        const int N = 4096; var w = new float[N * N]; var st = new[] { -9f, -5.05f, -4.2f, -3.4f, -2.54f, -1.9f, -1.25f, -.56f, .1f, .62f, 1.4f, 2.2f, 3.3f, 9f }; var by = new[] { -9f, -.62f, -.2f, .14f, .42f, .8f, 1.06f, 1.65f, 2.3f, 9f };
        static float Hash(int a, int b, int c) { uint h = (uint)(a * 73856093 ^ b * 19349663 ^ c * 83492791); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return (h & 0xffff) / 65535f; }
        Parallel.For(0, N, py => { for (int px = 0; px < N; px++)
        {
            float n = noise[py * N + px], k = 1; if (py >= 3950) { w[py * N + px] = 1; continue; } bool plan = py >= 2869; float z, y; if (plan) { z = px / Px + Z0; y = (py - 3390) / Px; } else (z, y) = At(px, py); int side = plan ? 2 : py < 1433 ? 0 : 1;
            int a = 0; while (z > st[a + 1]) a++; int b = 0; if (!plan) while (y > by[b + 1]) b++; else b = (int)((y + 2) * 2.5f); k *= .965f + .07f * Hash(a, b, side);
            float off = -1.98f - z; if (off > 0) { float c = plan ? MathF.Abs(MathF.Abs(y) - .60f) / .30f : MathF.Abs(y - (1.02f - .16f * off)) / (.20f + .10f * off); float soot = MathF.Exp(-c * c) * MathF.Exp(-off / .55f) * Smooth(0, .45f, off); k *= 1 - .22f * soot; }
            if (!plan) k *= 1 - .07f * Smooth(-.45f, -.85f, y);
            w[py * N + px] = k * (1 + n * .008f);
        } }); return w;
    }

    public static void Paint(string dir) => Textures(dir); // only the pictures, to look at
    static void Textures(string dir)
    {
        const int N = 4096; using var bmp = new Bitmap(N, N, PixelFormat.Format32bppArgb); using var line = new Bitmap(N, N, PixelFormat.Format32bppArgb);
        using (var a = Graphics.FromImage(bmp)) using (var b = Graphics.FromImage(line))
        {
            a.SmoothingMode = b.SmoothingMode = SmoothingMode.AntiAlias; a.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; a.Clear(Color.FromArgb(255, 30, 42, 66)); b.Clear(Color.Black);
            // seams at frame stations and along the boom, on both sides and the plan view
            using var pen = new Pen(Color.White, 2.6f); using var thin = new Pen(Color.FromArgb(150, 255, 255, 255), 2f);
            foreach (float z in new[] { 1.97f, 1.47f, .91f, .41f }) for (int c = 0; c < 2; c++) { b.DrawLine(thin, Pix(z, -.62f, c), Pix(z, -.235f, c)); Rivets(b, z - .02f, -.60f, z - .02f, -.25f, c); }
            foreach (float z in new[] { 3.0f, 3.38f, 3.7f }) for (int c = 0; c < 3; c++) { b.DrawLine(thin, Pix(z, c == 2 ? -.4f : -.30f, c), Pix(z, c == 2 ? .4f : .05f, c)); Rivets(b, z - .02f, c == 2 ? -.38f : -.28f, z - .02f, c == 2 ? .38f : .03f, c); }
            for (int c = 0; c < 2; c++) { b.DrawLine(thin, Pix(-1.22f, 1.06f, c), Pix(.42f, 1.06f, c)); Rivets(b, -1.20f, 1.085f, .40f, 1.085f, c); Rivets(b, -6.75f, 1.72f, -5.5f, 1.72f, c); }
            foreach (float z in new[] { -1.25f, -.56f, .1f, .62f, -1.9f, -2.54f, -3.4f, -4.2f, -5.05f }) for (int c = 0; c < 3; c++) { float lo = c == 2 ? -.62f : z == .62f ? -.235f : -.75f, hi = c == 2 ? .62f : 1.2f; b.DrawLine(pen, Pix(z, lo, c), Pix(z, hi, c)); Rivets(b, z - .025f, lo, z - .025f, hi, c); }
            for (int c = 0; c < 2; c++) { b.DrawLine(pen, Pix(-5.05f, .42f, c), Pix(-1.05f, .12f, c)); b.DrawLine(pen, Pix(-1.05f, .12f, c), Pix(.62f, -.2f, c)); b.DrawLines(pen, new[] { Pix(-6.9f, 1.65f, c), Pix(-5.4f, 1.65f, c) }); b.DrawLine(pen, Pix(-6.41f, 2.85f, c), Pix(-6f, 1.65f, c)); Rivets(b, -5.05f, .45f, -1.05f, .15f, c); }
        }
        var Ln = Bytes(line); var hgt = new float[N * N]; var noise = Noise(N); var wear = Wear(noise); Parallel.For(0, N * N, i => hgt[i] = -Ln[4 * i] / 255f);
        void Save(string name, float grain) { var A = Bytes(bmp); var liv = new byte[N * N * 4]; Parallel.For(0, N * N, i => { float s = Ln[4 * i] / 255f, n = noise[i]; for (int k = 0; k < 3; k++) { float v = A[4 * i + 2 - k] * (1 + n * grain) * wear[i] * (1 - .42f * s); liv[4 * i + k] = (byte)Math.Clamp(v, 0, 255); } liv[4 * i + 3] = 255; }); Png.Write(dir + "/" + name + ".png", N, N, liv); }
        foreach (var k in schemes) { Coat(bmp, noise, k); Save(k.name, k.grain); }
        var nm = new byte[N * N * 4]; Parallel.For(0, N, y => { for (int x = 0; x < N; x++) { float dx = hgt[y * N + Math.Min(x + 1, N - 1)] - hgt[y * N + Math.Max(x - 1, 0)], dy = hgt[Math.Max(y - 1, 0) * N + x] - hgt[Math.Min(y + 1, N - 1) * N + x]; var v = V.Normalize(new V(-dx * .55f, -dy * .55f, 1)); int i = 4 * (y * N + x); nm[i] = (byte)(127.5f + 127.5f * v.X); nm[i + 1] = (byte)(127.5f + 127.5f * v.Y); nm[i + 2] = (byte)(127.5f + 127.5f * v.Z); nm[i + 3] = 255; } });
        Png.Write(dir + "/BT_Normal.png", N, N, nm);
        Own.Damage(dir, hgt, N); Own.Sounds(dir + "/sounds"); Own.ArsenalSounds(dir + "/sounds");
        // palette: one column per finish, darkening downwards with the baked shade; companion map holds metal in R and gloss in A
        const int W = 16 * Cols, H = 256; var pal = new byte[W * H * 4]; var pm = new byte[W * H * 4];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { var c = palette[Math.Min(x / 16, palette.Length - 1)]; float s = .28f + .72f * MathF.Pow(1 - y / 255f, 1.1f); int i = 4 * (y * W + x); pal[i] = (byte)(c.r * s); pal[i + 1] = (byte)(c.g * s); pal[i + 2] = (byte)(c.b * s); pal[i + 3] = 255; pm[i] = pm[i + 1] = pm[i + 2] = (byte)(c.metal * 255); pm[i + 3] = (byte)(c.smooth * 255); }
        Png.Write(dir + "/BT_Palette.png", W, H, pal); Png.Write(dir + "/BT_PaletteMetal.png", W, H, pm);
        // Blue Thunder's own spinning pictures. Rotor: u runs across the swept arc (the blade itself just before the middle, a soft trail behind, nothing at the edges), v along the span, with the
        // root cuff, fine rings of dirt and wear, and the yellow tip band of the still blade. Fan: seen from the front, hub in the middle, twenty blades smeared to rings.
        const int R = 1024; var bl = new byte[R * R * 4]; var fb = new byte[R * R * 4]; var rng = new Random(20); var ring = new float[R]; for (int k = 0; k < R; k++) ring[k] = (float)rng.NextDouble(); float Ring(float f) { f = Math.Clamp(f, 0, R - 2); int a = (int)f; float t = f - a; return ring[a] * (1 - t) + ring[a + 1] * t; }
        static float Ease(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
        Parallel.For(0, R, y => { for (int x = 0; x < R; x++)
        {
            int i = 4 * (y * R + x); float u = (x + .5f) / R, v = 1 - (y + .5f) / R, edge = Ease(0, .18f, u) * Ease(0, .18f, 1 - u);
            float blade = MathF.Exp(-MathF.Pow((u - .5f) / .13f, 2)), haze = edge * .17f, wear = .84f + .32f * (.6f * Ring(v * 150) + .4f * Ring(v * 620 + 200)), root = Ease(.045f, .075f, v), thin = 1.12f - .38f * v; bool tip = v > .967f; float line = MathF.Exp(-MathF.Pow((v - .958f) / .004f, 2));
            float a = (haze + .60f * blade * edge) * wear * thin * (.45f + .55f * root); if (tip) a *= 1.35f; a *= Ease(0, .004f, 1 - v); float lum = 27 + 9 * Ring(v * 300 + 90) + 60 * line;
            bl[i] = (byte)(tip ? 176 : lum); bl[i + 1] = (byte)(tip ? 142 : lum + 1); bl[i + 2] = (byte)(tip ? 34 : lum + 3); bl[i + 3] = (byte)(255 * Math.Clamp(a, 0, 1));
            float px = 2 * u - 1, py = 2 * v - 1, r = MathF.Sqrt(px * px + py * py), an = MathF.Atan2(py, px); float fa = r > 1 ? 0 : (.46f + .20f * (Ring(r * 90 + 400) - .5f) + .05f * MathF.Cos(an * 20) * r + .20f * (1 - Ease(.20f, .42f, r))) * Ease(0, .02f, 1 - r); float fl = 30 + 16 * Ring(r * 60 + 700) + (r > .955f ? 26 : 0);
            fb[i] = (byte)fl; fb[i + 1] = (byte)(fl + 1); fb[i + 2] = (byte)(fl + 4); fb[i + 3] = (byte)(255 * Math.Clamp(fa, 0, 1));
        } });
        Png.Write(dir + "/BT_RotorBlur.png", R, R, bl); Png.Write(dir + "/BT_FanBlur.png", R, R, fb);
        Icon(dir); Arsenal.Write(dir); FrontView.Write(dir + "/BT_Front.png", pieces.Where(p => !p.name.StartsWith("blade") && !p.name.EndsWith("blur") && p.name != "fin").Select(p => p.lod[0]), Glass);
    }
    static void Rivets(Graphics b, float z0, float v0, float z1, float v1, int c) { using var br = new SolidBrush(Color.FromArgb(80, 255, 255, 255)); float L = MathF.Sqrt((z1 - z0) * (z1 - z0) + (v1 - v0) * (v1 - v0)); int n = (int)(L / .035f); for (int i = 0; i <= n; i++) { var p = Pix(z0 + (z1 - z0) * i / n, v0 + (v1 - v0) * i / n, c); b.FillEllipse(br, p.X - 1.8f, p.Y - 1.8f, 3.6f, 3.6f); } }
    public static byte[] Bytes(Bitmap b) { var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); var r = new byte[b.Width * b.Height * 4]; System.Runtime.InteropServices.Marshal.Copy(d.Scan0, r, 0, r.Length); b.UnlockBits(d); return r; }
    static float[] Noise(int n)
    {
        var o = new float[n * n]; var rng = new Random(7); foreach (var (cells, amp) in new[] { (12, .45f), (48, .3f), (300, .25f) })
        {
            var v = new float[(cells + 2) * (cells + 2)]; for (int i = 0; i < v.Length; i++) v[i] = (float)rng.NextDouble() * 2 - 1;
            Parallel.For(0, n, y => { float fy = (float)y / n * cells; int iy = (int)fy; fy -= iy; fy = fy * fy * (3 - 2 * fy); for (int x = 0; x < n; x++) { float fx = (float)x / n * cells; int ix = (int)fx; fx -= ix; fx = fx * fx * (3 - 2 * fx); int k = iy * (cells + 2) + ix; o[y * n + x] += amp * ((v[k] * (1 - fx) + v[k + 1] * fx) * (1 - fy) + (v[k + cells + 2] * (1 - fx) + v[k + cells + 3] * fx) * fy); } });
        }
        return o;
    }
    // Plan-view silhouettes: the whole aircraft for the map icon, and one per damage section for the status display.
    static void Icon(string dir)
    {
        Directory.CreateDirectory(dir + "/status"); const int N = 512; const float span = 11.9f; var body = pieces.Where(p => p.name != "fan" && !p.name.StartsWith("blade")).ToList();
        byte[] Draw(IEnumerable<Mesh> ms, bool rotor, int alpha) { using var b = new Bitmap(N, N, PixelFormat.Format32bppArgb); using (var q = Graphics.FromImage(b)) { q.SmoothingMode = SmoothingMode.None; q.Clear(Color.FromArgb(0, 255, 255, 255)); q.CompositingMode = CompositingMode.SourceCopy; using var br = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255)); PointF T(V p) => new(N / 2f + p.X * N / span, N / 2f - (p.Z + 1.15f) * N / span); foreach (var m in ms) for (int t = 0; t < m.Tris; t++) q.FillPolygon(br, new[] { T(m.P[m.T[3 * t]]), T(m.P[m.T[3 * t + 1]]), T(m.P[m.T[3 * t + 2]]) }); if (rotor) { using var pen = new Pen(Color.White, 7); for (int i = 0; i < 3; i++) { float a = (30 + 120 * i) * MathF.PI / 180; q.DrawLine(pen, T(V.Zero), T(new V(5.2f * MathF.Sin(a), 0, 5.2f * MathF.Cos(a)))); } } } var r = Bytes(b); return r; }
        using (var ic = new Bitmap(512, 256, PixelFormat.Format32bppArgb))
        {
            using (var q = Graphics.FromImage(ic))
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); using var pen = new Pen(Color.White, 2.4f) { LineJoin = LineJoin.Round }; void Line(params float[] v) { var a = new PointF[v.Length / 2]; for (int i = 0; i < a.Length; i++) a[i] = new PointF(v[2 * i], v[2 * i + 1]); q.DrawLines(pen, a); }
                Line(44, 121, 52, 117, 68, 116, 104, 106, 138, 106, 470, 106, 470, 150, 138, 150, 104, 150, 68, 140, 52, 139, 44, 135, 44, 121); Line(68, 116, 68, 140); Line(104, 106, 104, 150); Line(196, 106, 196, 150); Line(202, 106, 202, 150); Line(404, 106, 404, 150);
                Line(118, 106, 140, 84, 152, 84, 146, 106); Line(118, 150, 140, 172, 152, 172, 146, 150); Line(118, 128, 150, 128); Line(414, 106, 440, 80, 464, 80, 464, 106); Line(414, 150, 440, 176, 464, 176, 464, 150); Line(414, 128, 464, 128); Line(470, 114, 482, 110, 482, 146, 470, 142);
            }
            Png.Write(dir + "/BT_HVRIcon.png", 512, 256, Bytes(ic));
        }
        using (var ic = new Bitmap(512, 256, PixelFormat.Format32bppArgb)) // the Hornet: short, with a round glass nose and four small wings
        {
            using (var q = Graphics.FromImage(ic))
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); using var pen = new Pen(Color.White, 2.4f) { LineJoin = LineJoin.Round }; void Line(params float[] v) { var a = new PointF[v.Length / 2]; for (int i = 0; i < a.Length; i++) a[i] = new PointF(v[2 * i], v[2 * i + 1]); q.DrawLines(pen, a); }
                Line(124, 108, 404, 108, 412, 114, 412, 142, 404, 148, 124, 148); q.DrawArc(pen, 96, 108, 56, 40, 90, 180); Line(136, 108, 136, 148); Line(168, 108, 168, 148); Line(262, 108, 262, 148); Line(270, 108, 270, 148);
                Line(276, 108, 326, 80, 342, 80, 336, 108); Line(276, 148, 326, 176, 342, 176, 336, 148); Line(276, 128, 336, 128); Line(372, 108, 396, 88, 410, 88, 406, 108); Line(372, 148, 396, 168, 410, 168, 406, 148); Line(372, 128, 408, 128);
            }
            Png.Write(dir + "/BT_HornetIcon.png", 512, 256, Bytes(ic));
        }
        using (var ic = new Bitmap(512, 256, PixelFormat.Format32bppArgb)) // loudspeaker: a horn and three sound waves
        {
            using (var q = Graphics.FromImage(ic))
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); using var pen = new Pen(Color.White, 2.4f) { LineJoin = LineJoin.Round }; q.DrawPolygon(pen, new[] { new PointF(120, 96), new PointF(182, 96), new PointF(182, 160), new PointF(120, 160) }); q.DrawPolygon(pen, new[] { new PointF(182, 106), new PointF(214, 104), new PointF(262, 72), new PointF(274, 72), new PointF(274, 184), new PointF(262, 184), new PointF(214, 152), new PointF(182, 150) }); q.DrawLine(pen, 262, 72, 262, 184);
                for (int i = 0; i < 3; i++) q.DrawArc(pen, 236 - 24 * i, 92 - 24 * i, 72 + 48 * i, 72 + 48 * i, -38, 76); for (int i = 0; i < 4; i++) q.DrawLine(pen, 132 + 13 * i, 108, 132 + 13 * i, 148);
            }
            Png.Write(dir + "/BT_SpeakerIcon.png", 512, 256, Bytes(ic));
        }
        using (var ic = new Bitmap(512, 256, PixelFormat.Format32bppArgb)) // the recoilless cannon: barrel, drum, nozzle and the blast behind it
        {
            using (var q = Graphics.FromImage(ic))
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); using var pen = new Pen(Color.White, 2.4f) { LineJoin = LineJoin.Round };
                q.DrawLines(pen, new[] { new PointF(262, 108), new PointF(424, 108), new PointF(424, 102), new PointF(462, 102), new PointF(462, 134), new PointF(424, 134), new PointF(424, 128), new PointF(262, 128) }); foreach (int x in new[] { 432, 442, 452 }) q.DrawLine(pen, x, 110, x, 126);
                q.DrawRectangle(pen, 176, 100, 86, 66); foreach (int y in new[] { 122, 144 }) q.DrawLine(pen, 176, y, 262, y); q.DrawPolygon(pen, new[] { new PointF(176, 106), new PointF(150, 110), new PointF(104, 92), new PointF(104, 144), new PointF(150, 126), new PointF(176, 130) }); q.DrawRectangle(pen, 192, 84, 96, 12);
                foreach (var (y, l) in new[] { (100, 34), (118, 52), (136, 34) }) q.DrawLine(pen, 92, y, 92 - l, y + (y - 118) / 3);
            }
            Png.Write(dir + "/BT_CannonIcon.png", 512, 256, Bytes(ic));
        }
        using (var ic = new Bitmap(512, 256, PixelFormat.Format32bppArgb)) // the Blackout: a missile with a coil, and waves going out from its nose
        {
            using (var q = Graphics.FromImage(ic))
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); using var pen = new Pen(Color.White, 2.4f) { LineJoin = LineJoin.Round };
                q.DrawLines(pen, new[] { new PointF(280, 106), new PointF(70, 106), new PointF(70, 150), new PointF(280, 150) }); q.DrawBezier(pen, 280, 106, 320, 106, 352, 114, 372, 128); q.DrawBezier(pen, 372, 128, 352, 142, 320, 150, 280, 150);
                for (int x = 214; x <= 280; x += 11) q.DrawLine(pen, x, 106, x, 150);
                foreach (int s in new[] { -1, 1 }) { q.DrawLines(pen, new[] { new PointF(74, 128 + s * 22), new PointF(62, 128 + s * 46), new PointF(84, 128 + s * 46), new PointF(104, 128 + s * 22) }); q.DrawLines(pen, new[] { new PointF(146, 128 + s * 22), new PointF(158, 128 + s * 50), new PointF(178, 128 + s * 50), new PointF(196, 128 + s * 22) }); }
                foreach (int r in new[] { 34, 62, 90 }) q.DrawArc(pen, 372 - r, 128 - r, 2 * r, 2 * r, -48, 96);
            }
            Png.Write(dir + "/BT_BlackoutIcon.png", 512, 256, Bytes(ic));
        }
        using (var ic = new Bitmap(512, 256, PixelFormat.Format32bppArgb)) // the Lance: a pod, its coils and the beam
        {
            using (var q = Graphics.FromImage(ic))
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); using var pen = new Pen(Color.White, 2.4f) { LineJoin = LineJoin.Round }; using var fat = new Pen(Color.White, 5f);
                q.DrawLines(pen, new[] { new PointF(284, 104), new PointF(96, 104), new PointF(72, 114), new PointF(72, 142), new PointF(96, 152), new PointF(284, 152) }); q.DrawArc(pen, 262, 106, 44, 44, -90, 180); q.DrawLine(pen, 284, 104, 284, 152);
                for (int x = 176; x <= 256; x += 10) q.DrawLine(pen, x, 104, x, 152); for (int x = 104; x <= 140; x += 9) q.DrawLine(pen, x, 114, x, 142); q.DrawLine(pen, 150, 96, 220, 96); q.DrawLine(fat, 316, 128, 440, 128);
                foreach (var (x, y) in new[] { (456, 128), (452, 108), (452, 148), (438, 98), (438, 158) }) q.DrawLine(pen, 440 + (x - 440) * .4f, 128 + (y - 128) * .4f, x + 6, y);
            }
            Png.Write(dir + "/BT_LanceIcon.png", 512, 256, Bytes(ic));
        }
        using (var ic = new Bitmap(512, 256, PixelFormat.Format32bppArgb)) // the Marlin: a torpedo under a wavy surface
        {
            using (var q = Graphics.FromImage(ic))
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); using var pen = new Pen(Color.White, 2.4f) { LineJoin = LineJoin.Round };
                q.DrawLine(pen, 150, 118, 372, 118); q.DrawLine(pen, 150, 166, 372, 166); q.DrawArc(pen, 340, 118, 64, 48, -90, 180); q.DrawLines(pen, new[] { new PointF(150, 118), new PointF(96, 134), new PointF(96, 150), new PointF(150, 166) }); foreach (int x in new[] { 150, 230, 318, 330 }) q.DrawLine(pen, x, 118, x, 166);
                q.DrawRectangle(pen, 80, 112, 16, 60); q.DrawLine(pen, 72, 122, 72, 162); q.DrawLines(pen, new[] { new PointF(140, 121), new PointF(118, 104), new PointF(96, 104) }); q.DrawLines(pen, new[] { new PointF(140, 163), new PointF(118, 180), new PointF(96, 180) });
                for (int k = 0; k < 5; k++) q.DrawBezier(pen, 66 + 76 * k, 74, 88 + 76 * k, 54, 116 + 76 * k, 94, 142 + 76 * k, 74);
            }
            Png.Write(dir + "/BT_MarlinIcon.png", 512, 256, Bytes(ic));
        }
        using (var ic = new Bitmap(512, 256, PixelFormat.Format32bppArgb)) // the Monarch: a rocket shedding winged mines
        {
            using (var q = Graphics.FromImage(ic))
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); using var pen = new Pen(Color.White, 2.4f) { LineJoin = LineJoin.Round };
                using (var tow = new GraphicsPath()) { tow.AddLine(190, 50, 390, 50); tow.AddBezier(390, 50, 424, 52, 446, 64, 456, 76); tow.AddBezier(456, 76, 446, 88, 424, 100, 390, 102); tow.AddLine(390, 102, 190, 102); tow.CloseFigure(); q.DrawPath(pen, tow); }
                foreach (int x in new[] { 280, 308, 336, 364, 390 }) q.DrawLine(pen, x, 50, x, 102); q.DrawLines(pen, new[] { new Point(222, 50), new Point(198, 28), new Point(180, 28), new Point(190, 50) }); q.DrawLines(pen, new[] { new Point(222, 102), new Point(198, 124), new Point(180, 124), new Point(190, 102) });
                foreach (var (x, y, s, a) in new[] { (100f, 172f, .34f, -18f), (226f, 160f, .30f, 14f), (330f, 152f, .26f, -8f) }) { var was = q.Save(); q.TranslateTransform(x, y); q.RotateTransform(a); q.ScaleTransform(s, s); using var fat = new Pen(Color.White, 2.4f / s) { LineJoin = LineJoin.Round }; q.DrawPolygon(fat, new[] { new PointF(-163, -23), new PointF(-137, -52), new PointF(-63, -31), new PointF(-23, -57), new PointF(19, -57), new PointF(71, -75), new PointF(137, -73), new PointF(155, -51), new PointF(131, 15), new PointF(97, 52), new PointF(-73, 52), new PointF(-121, 19) }); q.DrawRectangle(fat, -22, -88, 40, 30); q.Restore(was); }
            }
            Png.Write(dir + "/BT_MonarchIcon.png", 512, 256, Bytes(ic));
        }
        using (var ic = new Bitmap(512, 256, PixelFormat.Format32bppArgb)) // the Zipper: a rocket pulling a cord, with bursts along it
        {
            using (var q = Graphics.FromImage(ic))
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); using var pen = new Pen(Color.White, 2.4f) { LineJoin = LineJoin.Round };
                using (var tow = new GraphicsPath()) { tow.AddLine(300, 76, 400, 76); tow.AddBezier(400, 76, 424, 78, 440, 86, 448, 94); tow.AddBezier(448, 94, 440, 102, 424, 110, 400, 112); tow.AddLine(400, 112, 300, 112); tow.CloseFigure(); q.DrawPath(pen, tow); }
                q.DrawLines(pen, new[] { new Point(322, 76), new Point(302, 58), new Point(290, 58), new Point(300, 76) }); q.DrawLines(pen, new[] { new Point(322, 112), new Point(302, 130), new Point(290, 130), new Point(300, 112) }); q.DrawLine(pen, 392, 76, 392, 112);
                q.DrawBezier(pen, 300, 94, 230, 96, 190, 190, 64, 196);
                foreach (var (x, y, r) in new[] { (84, 194, 26), (148, 180, 22), (206, 146, 18) }) for (int k = 0; k < 8; k++) { double a = k * Math.PI / 4 + .2; q.DrawLine(pen, x + (float)Math.Cos(a) * r * .5f, y + (float)Math.Sin(a) * r * .5f, x + (float)Math.Cos(a) * r, y + (float)Math.Sin(a) * r); }
            }
            Png.Write(dir + "/BT_ZipperIcon.png", 512, 256, Bytes(ic));
        }
        using (var ic = new Bitmap(512, 256, PixelFormat.Format32bppArgb)) // the Torch: a round-ended tank with bands, and three flames under it
        {
            using (var q = Graphics.FromImage(ic))
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); using var pen = new Pen(Color.White, 2.4f) { LineJoin = LineJoin.Round };
                using (var tank = new GraphicsPath()) { tank.AddBezier(170, 62, 130, 64, 104, 80, 92, 96); tank.AddBezier(92, 96, 104, 112, 130, 128, 170, 130); tank.AddLine(170, 130, 342, 130); tank.AddBezier(342, 130, 382, 128, 408, 112, 420, 96); tank.AddBezier(420, 96, 408, 80, 382, 64, 342, 62); tank.CloseFigure(); q.DrawPath(pen, tank); }
                foreach (int x in new[] { 186, 198, 256, 326 }) q.DrawLine(pen, x, 62, x, 130);
                foreach (var (x, h) in new[] { (176, 44), (256, 62), (336, 44) }) { q.DrawBezier(pen, x, 220 - h, x - 4, 220 - h * .6f, x - 22, 212, x - 14, 222); q.DrawBezier(pen, x - 14, 222, x - 6, 230, x + 8, 230, x + 15, 221); q.DrawBezier(pen, x + 15, 221, x + 22, 208, x + 8, 220 - h * .55f, x, 220 - h); }
            }
            Png.Write(dir + "/BT_TorchIcon.png", 512, 256, Bytes(ic));
        }
        using (var ic = new Bitmap(512, 256, PixelFormat.Format32bppArgb)) // the Tether: probe, fat body, folded wings, and the wire curling away behind it
        {
            using (var q = Graphics.FromImage(ic))
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); using var pen = new Pen(Color.White, 2.4f) { LineJoin = LineJoin.Round };
                q.DrawPolygon(pen, new[] { new PointF(170, 104), new PointF(372, 104), new PointF(404, 116), new PointF(412, 124), new PointF(412, 132), new PointF(404, 140), new PointF(372, 152), new PointF(170, 152) }); q.DrawLine(pen, 412, 128, 456, 128); q.DrawRectangle(pen, 456, 123, 14, 10);
                q.DrawLine(pen, 330, 104, 330, 152); q.DrawRectangle(pen, 226, 120, 76, 16); q.DrawPolygon(pen, new[] { new PointF(174, 104), new PointF(166, 80), new PointF(186, 80), new PointF(208, 104) }); q.DrawPolygon(pen, new[] { new PointF(174, 152), new PointF(166, 176), new PointF(186, 176), new PointF(208, 152) });
                q.DrawBezier(pen, 170, 128, 130, 128, 118, 164, 84, 150); q.DrawBezier(pen, 84, 150, 54, 138, 66, 108, 34, 104);
            }
            Png.Write(dir + "/BT_TetherIcon.png", 512, 256, Bytes(ic));
        }
        using (var ic = new Bitmap(512, 256, PixelFormat.Format32bppArgb)) // the towed decoy: pod, cable and the finned decoy behind it
        {
            using (var q = Graphics.FromImage(ic))
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); using var pen = new Pen(Color.White, 2.4f) { LineJoin = LineJoin.Round };
                q.DrawArc(pen, 380, 66, 80, 52, 270, 180); q.DrawLine(pen, 420, 66, 290, 66); q.DrawLine(pen, 420, 118, 290, 118); q.DrawLine(pen, 290, 66, 290, 118); q.DrawEllipse(pen, 352, 74, 36, 36); q.DrawEllipse(pen, 364, 86, 12, 12); q.DrawBezier(pen, 290, 92, 236, 96, 200, 130, 168, 164);
                q.DrawArc(pen, 146, 152, 30, 24, 270, 180); q.DrawLine(pen, 161, 152, 84, 152); q.DrawLine(pen, 161, 176, 84, 176); q.DrawLine(pen, 84, 152, 84, 176); q.DrawLines(pen, new[] { new PointF(108, 152), new PointF(88, 134), new PointF(76, 134), new PointF(84, 152) }); q.DrawLines(pen, new[] { new PointF(108, 176), new PointF(88, 194), new PointF(76, 194), new PointF(84, 176) });
            }
            Png.Write(dir + "/BT_DecoyIcon.png", 512, 256, Bytes(ic));
        }
        using (var ic = new Bitmap(512, 256, PixelFormat.Format32bppArgb)) // the skipping drum: its hops over the water, and the drum at the end of them
        {
            using (var q = Graphics.FromImage(ic))
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); using var pen = new Pen(Color.White, 2.4f) { LineJoin = LineJoin.Round };
                q.DrawArc(pen, 330, 74, 92, 92, 0, 360); q.DrawEllipse(pen, 344, 88, 64, 64); q.DrawEllipse(pen, 368, 112, 16, 16); for (int i = 0; i < 8; i++) { float a = i * MathF.PI / 4; q.DrawLine(pen, 376 + 46 * MathF.Cos(a), 120 + 46 * MathF.Sin(a), 376 + 51 * MathF.Cos(a), 120 + 51 * MathF.Sin(a)); }
                q.DrawArc(pen, 60, 92, 120, 160, 180, 180); q.DrawArc(pen, 180, 116, 88, 112, 180, 180); q.DrawArc(pen, 268, 134, 56, 76, 180, 150); q.DrawLine(pen, 48, 182, 450, 182); q.DrawArc(pen, 360, 56, 60, 60, 200, 110);
            }
            Png.Write(dir + "/BT_SkipIcon.png", 512, 256, Bytes(ic));
        }
        using (var ic = new Bitmap(512, 256, PixelFormat.Format32bppArgb)) // boost bottles: two motors side by side with their flames
        {
            using (var q = Graphics.FromImage(ic))
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); using var pen = new Pen(Color.White, 2.4f) { LineJoin = LineJoin.Round };
                foreach (float y in new[] { 78f, 140f }) { q.DrawArc(pen, 370, y, 80, 42, 270, 180); q.DrawLine(pen, 410, y, 196, y); q.DrawLine(pen, 410, y + 42, 196, y + 42); q.DrawLine(pen, 196, y, 196, y + 42); q.DrawLines(pen, new[] { new PointF(196, y + 14), new PointF(166, y + 6), new PointF(166, y + 36), new PointF(196, y + 28) }); q.DrawLine(pen, 404, y, 404, y + 42); foreach (float k in new[] { 12f, 21f, 30f }) q.DrawLine(pen, 152, y + k, k == 21f ? 78 : 108, y + k); }
                foreach (float x in new[] { 246f, 346f }) { q.DrawLine(pen, x, 68, x, 192); q.DrawLine(pen, x + 14, 68, x + 14, 192); q.DrawLine(pen, x, 68, x + 14, 68); q.DrawLine(pen, x, 192, x + 14, 192); }
            }
            Png.Write(dir + "/BT_BoostIcon.png", 512, 256, Bytes(ic));
        }
        using (var ic = new Bitmap(512, 256, PixelFormat.Format32bppArgb))
        {
            using (var q = Graphics.FromImage(ic))
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); using var pen = new Pen(Color.White, 2.4f) { LineJoin = LineJoin.Round }; void Line(params float[] v) { var a = new PointF[v.Length / 2]; for (int i = 0; i < a.Length; i++) a[i] = new PointF(v[2 * i], v[2 * i + 1]); q.DrawLines(pen, a); }
                Line(452, 118, 440, 108, 392, 78, 352, 68, 170, 68, 158, 72, 96, 76, 96, 180, 158, 184, 170, 188, 352, 188, 392, 178, 440, 148, 452, 138, 452, 118); foreach (float x in new[] { 170f, 262f, 352f }) Line(x, 68, x, 188); foreach (float y in new[] { 88f, 116f, 144f }) { q.DrawRectangle(pen, 34, y, 62, 22); Line(44, y, 44, y + 22); }
                q.DrawRectangle(pen, 180, 118, 72, 24); foreach (float x in new[] { 189f, 207f, 225f }) q.DrawEllipse(pen, x, 122, 16, 16); Line(200, 68, 200, 52, 350, 52, 350, 68); q.DrawRectangle(pen, 150, 188, 60, 16);
            }
            Png.Write(dir + "/BT_GP40Icon.png", 512, 256, Bytes(ic));
        }
        using (var ic = new Bitmap(512, 256, PixelFormat.Format32bppArgb))
        {
            using (var q = Graphics.FromImage(ic))
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); using var pen = new Pen(Color.White, 2.4f) { LineJoin = LineJoin.Round }; void Line(params float[] v) { var a = new PointF[v.Length / 2]; for (int i = 0; i < a.Length; i++) a[i] = new PointF(v[2 * i], v[2 * i + 1]); q.DrawLines(pen, a); }
                q.TranslateTransform(82, 40); q.ScaleTransform(.68f, .68f); q.DrawArc(pen, 166, 18, 180, 170, 180, 180); for (int i = 0; i < 4; i++) q.DrawArc(pen, 166 + 45 * i, 94, 45, 20, 180, 180); foreach (float x in new[] { 166f, 211f, 256f, 301f, 346f }) Line(x, 104, 256, 176); // canopy and lines
                q.DrawRectangle(pen, 246, 176, 20, 32); for (int i = 0; i < 7; i++) { float a = (15 + 25 * i) * MathF.PI / 180; Line(256 + 18 * MathF.Cos(a), 212 + 12 * MathF.Sin(a), 256 + 40 * MathF.Cos(a), 212 + 34 * MathF.Sin(a)); }
            }
            Png.Write(dir + "/BT_StarIcon.png", 512, 256, Bytes(ic));
        }
        using (var ic = new Bitmap(512, 256, PixelFormat.Format32bppArgb))
        {
            using (var q = Graphics.FromImage(ic)) // a burst shell under its cloud
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); using var pen = new Pen(Color.White, 2.4f) { LineJoin = LineJoin.Round }; q.TranslateTransform(82, 40); q.ScaleTransform(.68f, .68f);
                using var path = new System.Drawing.Drawing2D.GraphicsPath(); path.AddArc(90, 130, 90, 80, 90, 160); path.AddArc(125, 65, 110, 100, 180, 120); path.AddArc(205, 35, 120, 110, 215, 130); path.AddArc(300, 75, 100, 90, 255, 130); path.AddArc(340, 130, 85, 80, 290, 160); path.CloseFigure(); q.DrawPath(pen, path);
                foreach (var (x, y, w) in new[] { (175f, 125f, 60f), (262f, 100f, 70f), (300f, 155f, 55f) }) q.DrawArc(pen, x, y, w, w * .8f, 190, 150);
            }
            Png.Write(dir + "/BT_SmokeIcon.png", 512, 256, Bytes(ic));
        }
        using (var ic = new Bitmap(512, 256, PixelFormat.Format32bppArgb))
        {
            using (var q = Graphics.FromImage(ic))
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); using var pen = new Pen(Color.White, 2.4f) { LineJoin = LineJoin.Round }; void Line(params float[] v) { var a = new PointF[v.Length / 2]; for (int i = 0; i < a.Length; i++) a[i] = new PointF(v[2 * i], v[2 * i + 1]); q.DrawLines(pen, a); }
                q.DrawEllipse(pen, 196, 74, 120, 34); q.DrawEllipse(pen, 226, 82, 60, 16); q.DrawArc(pen, 186, 82, 140, 44, 0, 180); q.DrawArc(pen, 186, 104, 140, 44, 0, 180); Line(186, 104, 186, 126); Line(326, 104, 326, 126); q.DrawArc(pen, 186, 68, 140, 60, 170, 200); // the mine
                Line(200, 140, 194, 152, 208, 152, 212, 145); Line(312, 140, 318, 152, 304, 152, 300, 145); Line(120, 154, 392, 154); foreach (float r in new[] { 24f, 44f }) { q.DrawArc(pen, 256 - r, 62 - r, 2 * r, 2 * r, 215, 110); } // feet, ground, sensor waves
            }
            Png.Write(dir + "/BT_MineIcon.png", 512, 256, Bytes(ic));
        }
        using (var ic = new Bitmap(512, 256, PixelFormat.Format32bppArgb))
        {
            using (var q = Graphics.FromImage(ic)) // a net spread over a truck
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); q.TranslateTransform(38, -14); q.ScaleTransform(.85f, .85f); using var pen = new Pen(Color.White, 2.4f) { LineJoin = LineJoin.Round }; 
                for (int j = 0; j < 5; j++) { var a = new List<PointF>(); float k = 1 - j * .22f; for (int i = 0; i <= 24; i++) { float x = 126 + i * 260f / 24; a.Add(new PointF(x, 58 + j * 24 + 62 * k * MathF.Pow((x - 256) / 130f, 2))); } q.DrawLines(pen, a.ToArray()); }
                for (int i = 0; i < 9; i++) { float x = 126 + i * 32.5f, u = (x - 256) / 130f, top = 58 + 62 * u * u, low = 58 + 96 + 62 * .12f * u * u; q.DrawLine(pen, x, top, x, low); q.FillEllipse(Brushes.White, x - 5, low - 1, 10, 10); }
                q.DrawEllipse(pen, 190, 170, 30, 30); q.DrawEllipse(pen, 292, 170, 30, 30); q.DrawLine(pen, 110, 202, 402, 202);
            }
            Png.Write(dir + "/BT_SnareIcon.png", 512, 256, Bytes(ic));
        }
        using (var ic = new Bitmap(512, 256, PixelFormat.Format32bppArgb))
        {
            using (var q = Graphics.FromImage(ic)) // a mine under its balloon
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); using var pen = new Pen(Color.White, 2.4f) { LineJoin = LineJoin.Round };
                q.DrawArc(pen, 206, 26, 100, 100, 160, 220); q.DrawBezier(pen, 209, 93, 218, 120, 240, 134, 248, 140); q.DrawBezier(pen, 303, 93, 294, 120, 272, 134, 264, 140); q.DrawArc(pen, 236, 26, 40, 100, 0, 360); q.DrawArc(pen, 206, 60, 100, 30, 5, 170);
                q.DrawLine(pen, 248, 140, 264, 140); q.DrawLine(pen, 250, 140, 254, 162); q.DrawLine(pen, 262, 140, 258, 162); q.DrawRectangle(pen, 240, 162, 32, 38); q.DrawLine(pen, 240, 172, 272, 172); foreach (float r in new[] { 26f, 46f }) { q.DrawArc(pen, 256 - r, 181 - r, 2 * r, 2 * r, -35, 70); q.DrawArc(pen, 256 - r, 181 - r, 2 * r, 2 * r, 145, 70); }
            }
            Png.Write(dir + "/BT_DriftIcon.png", 512, 256, Bytes(ic));
        }
        using (var ic = new Bitmap(512, 256, PixelFormat.Format32bppArgb))
        {
            using (var q = Graphics.FromImage(ic)) // a gun on three legs
            {
                q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); using var pen = new Pen(Color.White, 2.4f) { LineJoin = LineJoin.Round };
                q.DrawRectangle(pen, 226, 112, 44, 84); q.DrawLine(pen, 226, 124, 270, 124); q.DrawLine(pen, 226, 180, 270, 180); q.DrawRectangle(pen, 234, 100, 28, 12); q.DrawLines(pen, new[] { new PointF(226, 168), new PointF(150, 206), new PointF(138, 206) }); q.DrawLines(pen, new[] { new PointF(270, 168), new PointF(346, 206), new PointF(358, 206) }); q.DrawLine(pen, 248, 196, 248, 212); q.DrawLine(pen, 236, 204, 260, 204);
                q.DrawRectangle(pen, 216, 66, 62, 20); q.DrawLine(pen, 238, 86, 238, 100); q.DrawLine(pen, 258, 86, 258, 100); q.DrawRectangle(pen, 278, 70, 56, 11); q.DrawLine(pen, 334, 76, 388, 76); q.DrawRectangle(pen, 388, 71, 14, 10); for (int i = 0; i < 4; i++) q.DrawEllipse(pen, 285 + i * 12, 73, 4, 4); q.DrawEllipse(pen, 222, 78, 20, 20); q.DrawLine(pen, 224, 66, 220, 34);
            }
            Png.Write(dir + "/BT_SentryIcon.png", 512, 256, Bytes(ic));
        }
        Png.Write(dir + "/BT_Icon.png", N, N, Draw(body.Select(p => p.lod[1]), true, 255)); Png.Write(dir + "/status/all.png", N, N, Draw(body.Select(p => p.lod[1]), false, 110));
        foreach (var p in body) Png.Write(dir + $"/status/{p.name}.png", N, N, Draw(new[] { p.lod[1] }, false, 255));
        using var disc = new Bitmap(N, N, PixelFormat.Format32bppArgb); using (var q = Graphics.FromImage(disc)) { q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Color.FromArgb(0, 255, 255, 255)); float r = 5.25f * N / span, cx = N / 2f, cy = N / 2f - 1.15f * N / span; using var pen = new Pen(Color.White, 5); q.DrawEllipse(pen, cx - r, cy - r, 2 * r, 2 * r); q.FillEllipse(Brushes.White, cx - 14, cy - 14, 28, 28); }
        Png.Write(dir + "/status/hub_disc.png", N, N, Bytes(disc));
    }
}
