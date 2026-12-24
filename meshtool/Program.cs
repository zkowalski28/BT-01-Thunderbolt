using V = System.Numerics.Vector3;
if (args[0] == "finish") { Directory.CreateDirectory(args[1]); Finish.Look(args[1]); return; }
if (args[0] == "interior") { Interior.Load(System.IO.Path.Combine(args[1], "interior_src.bin")); if (args[2] == "make") { Interior.Make(args[1], args.Length > 3 ? args[3] : null); return; } if (args[2] == "keys") { Interior.FindPanels(); Interior.Keys(); return; } if (args[2] == "seen") { Interior.Seen(); return; } if (args[2] == "measure") Interior.Measure(); if (args[2] == "quilt") Interior.Quilt(); if (args[2] == "shells") { Interior.Shells(); return; } if (args[2] == "panels") { Interior.FindPanels(); foreach (var p in Interior.panels) p.Report(args[3]); } if (args[2] == "dense") Interior.Dense(args[3], float.Parse(args[4])); return; }
if (args[0] == "paint") { Directory.CreateDirectory(args[1] + "/sounds"); Bake.Paint(args[1]); return; }
if (args[0] == "own") { Directory.CreateDirectory(args[1]); Own.Sounds(args[1]); Own.Damage(args[1], new float[2048 * 2048], 2048); return; } // only our sounds and damage pictures, to look at and listen to
if (args[0] == "noseview") { Belly.NoseView(args[1], args[2]); return; }
var sw = System.Diagnostics.Stopwatch.StartNew();
var g = Obj.Load(args[1]); Console.WriteLine($"load {sw.Elapsed.TotalSeconds:f1}s {g.Count} groups");
const float S = 0.0415f;
V U(V p) => new V(-p.X * S, p.Y * S, (p.Z + 83.2f) * S);
var clean = new Dictionary<string, Mesh>();
foreach (var (n, m) in g)
{
    var c = m.Weld(2e-3f, out int deg, out int rep).Map(U, true); if (n == "inst_panel") c = c.Map(Cabin.Trim); if (n == "fuselage") c = c.Map(Cabin.Widen); clean[n] = c;
    if (args[0] == "analyze")
    {
        var id = c.Components(out int k); var e = new Dictionary<(int, int), int>(); for (int t = 0; t < c.Tris; t++) for (int j = 0; j < 3; j++) { int a = c.T[3 * t + j], b = c.T[3 * t + (j + 1) % 3]; var q = a < b ? (a, b) : (b, a); e[q] = e.GetValueOrDefault(q) + 1; }
        Console.WriteLine($"{n,-24} v {m.P.Count}->{c.P.Count} t {m.Tris}->{c.Tris} degenerate {deg} repeated {rep} parts {k} open {e.Values.Count(x => x == 1)} nonmanifold {e.Values.Count(x => x > 2)} vol {c.Volume():f4}");
        if (n is "fuselage" or "canopy" or "front_cover" or "roof" or "front_barrel_l" or "front_barrel_r" or "machine_gun" or "turbo" or "cam_l" or "rotor_mast" or "rotor_blade_01" or "fin" or "door_l" or "machine_gun_conn" or "landing_skid_l" or "bottom_panel")
        {
            var L = Enumerable.Range(0, k).Select(i => c.Where(t => id[t] == i)).OrderByDescending(x => x.Tris).Take(14).ToList();
            foreach (var x in L) { var (lo, hi) = x.Bounds(); Console.WriteLine($"     {x.Tris,6} x {lo.X:f2}..{hi.X:f2} y {lo.Y:f2}..{hi.Y:f2} z {lo.Z:f2}..{hi.Z:f2} vol {x.Volume():f4}"); }
        }
    }
}
if (args[0] == "analyze")
{
    var all = new Mesh(); var names = clean.Keys.ToList(); foreach (var n in names) all.Add(clean[n], names.IndexOf(n)); var tree = new Bvh(all); tree.Freeze();
    V Col(int t) { int h = names[all.M[t]].GetHashCode(); return names[all.M[t]].Contains("glass") || names[all.M[t]].Contains("window") || names[all.M[t]].Contains("windshield") ? new V(.3f, .5f, .7f) : new V(.4f + (h & 63) / 128f, .4f + ((h >> 6) & 63) / 128f, .4f + ((h >> 12) & 63) / 128f); }
    var d = args[2]; Preview.Shot(d + "/a_front.png", all, tree, new V(-7, 3, 9), new V(0, 0.4f, 1), 45, Col); Preview.Shot(d + "/a_rear.png", all, tree, new V(8, 3, -8), new V(0, .5f, -1), 50, Col); Preview.Shot(d + "/a_nose.png", all, tree, new V(-3, .3f, 6.5f), new V(0, 0f, 2.5f), 45, Col);
    var open = new Mesh(); foreach (var n in names) if (!(n.Contains("door") || n.Contains("roof") || n.Contains("glass") || n.Contains("windshield") || n == "canopy" || n.Contains("blade") || n.Contains("mic"))) open.Add(clean[n], names.IndexOf(n)); var t2 = new Bvh(open); t2.Freeze();
    V Col2(int t) { int h = names[open.M[t]].GetHashCode(); return new V(.4f + (h & 63) / 128f, .4f + ((h >> 6) & 63) / 128f, .4f + ((h >> 12) & 63) / 128f); }
    Preview.Shot(d + "/a_cabin.png", open, t2, new V(-2.2f, 2.6f, 4f), new V(0, -.1f, 1.6f), 45, Col2);
}
Console.WriteLine($"done {sw.Elapsed.TotalSeconds:f1}s");
if (args[0] == "analyze")
{
    foreach (var n in new[] { "fuselage" })
    {
        var t = new Bvh(clean[n]); t.Freeze(); Console.WriteLine("floor/seat height, rows z, cols x -0.7..0.7");
        for (float z = 2.3f; z > .6f; z -= .1f) { Console.Write($"{z,5:f2} "); for (float x = -.7f; x < .75f; x += .1f) { float d = t.Hit(new V(x, .75f, z), -V.UnitY, 9, false, out _); Console.Write(d < 9 ? $"{.75f - d,6:f2}" : "     ."); } Console.WriteLine(); }
    }
    foreach (var n in new[] { "inst_panel", "cyclic", "colective", "back_panel" }) { var (lo, hi) = clean[n].Bounds(); Console.WriteLine($"{n} {lo} {hi}"); }
    var ip = new Bvh(clean["inst_panel"]); ip.Freeze(); Console.WriteLine("instrument panel seen from behind, rear face z; rows y");
    for (float y = .36f; y > -.05f; y -= .04f) { Console.Write($"{y,5:f2} "); for (float x = -.45f; x < .46f; x += .06f) { float d = ip.Hit(new V(x, y, 1.5f), V.UnitZ, 9, false, out _); Console.Write(d < 9 ? $"{1.5f + d,6:f2}" : "     ."); } Console.WriteLine(); }
    var b = clean["rotor_blade_01"]; foreach (float zc in new[] { -.6f, -1.2f, -2.5f, -4f, -5f }) { var tr = new Bvh(b); tr.Freeze(); Console.Write($"blade z {zc}: "); for (float x = -.4f; x < .15f; x += .03f) { float a = tr.Hit(new V(x, 3, zc), -V.UnitY, 9, false, out _), c2 = tr.Hit(new V(x, 1, zc), V.UnitY, 9, false, out _); Console.Write(a < 9 ? $" {x:f2}:{(1 + c2):f3}/{(3 - a):f3}" : ""); } Console.WriteLine(); }
}
if (args[0] == "bake") { Directory.CreateDirectory(args[2]); Bake.Run(clean, args[2], args.Length > 3 ? args[3] : null); }

// views of the untouched model: name:eye:look:fov[:skip,groups]
if (args[0] == "view")
{
    foreach (var spec in args.Skip(3))
    {
        var q = spec.Split(':'); V Vec(string t) { var f = t.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); return new V(f[0], f[1], f[2]); }
        var skip = q.Length > 4 ? q[4].Split(',') : new string[0]; var names = clean.Keys.Where(n => !skip.Any(n.Contains)).ToList(); var all = new Mesh(); foreach (var n in names) all.Add(clean[n], names.IndexOf(n)); var tree = new Bvh(all); tree.Freeze();
        var hue = names.Select(n => { int h = 17; foreach (char ch in n) h = h * 31 + ch; return new V(.45f + (h & 63) / 140f, .45f + ((h >> 6) & 63) / 140f, .45f + ((h >> 12) & 63) / 140f); }).ToArray();
        Preview.Shot(args[2] + "/" + q[0] + ".png", all, tree, Vec(q[1]), Vec(q[2]), float.Parse(q[3]), t => hue[all.M[t]]);
    }
}
// horizontal and vertical extents of a group by height, and fin edges
if (args[0] == "measure")
{
    foreach (var n in new[] { "rotor_mast", "rotor_inner_mast", "rotor_swash_plate", "turbo", "motor_l", "motor_r" }) { var (lo, hi) = clean[n].Bounds(); Console.WriteLine($"{n,-18} x {lo.X:f3}..{hi.X:f3} y {lo.Y:f3}..{hi.Y:f3} z {lo.Z:f3}..{hi.Z:f3}"); }
    Console.WriteLine("rotating radius about x=0,z=0 by height"); foreach (var n in new[] { "rotor_mast", "rotor_inner_mast", "rotor_swash_plate" }) for (float y = 1.0f; y < 1.8f; y += .05f) { var s = clean[n].Clip(V.UnitY, y).Clip(-V.UnitY, -y - .05f); if (s.Tris > 0) { float r = 0; foreach (var i in s.T) r = MathF.Max(r, MathF.Sqrt(s.P[i].X * s.P[i].X + s.P[i].Z * s.P[i].Z)); var (a, b) = s.Bounds(); Console.WriteLine($"  {n,-18} y {y:f2} r {r:f3} x {a.X:f2}..{b.X:f2} z {a.Z:f2}..{b.Z:f2}"); } }
    Console.WriteLine("fuselage top by z: max y at |x|<.02 then half width at heights 0.9 1.0 1.1 1.2 1.3"); var f = clean["fuselage"]; var tr = new Bvh(f); tr.Freeze();
    for (float z = .8f; z > -1.3f; z -= .07f) { Console.Write($"  z {z,5:f2} top"); foreach (float x in new[] { 0f, .1f, .2f, .3f, .4f, .5f }) { float d = tr.Hit(new V(x, 3, z), -V.UnitY, 9, false, out _); Console.Write(d < 9 ? $" {3 - d:f2}" : "  .  "); } Console.Write("  half"); foreach (float y in new[] { .7f, .8f, .9f, 1f, 1.1f, 1.2f, 1.3f }) { float d = tr.Hit(new V(3, y, z), -V.UnitX, 3, false, out _); Console.Write(d < 3 ? $" {3 - d:f2}" : "  .  "); } Console.WriteLine(); }
    var fin = new Bvh(clean["fin"]); fin.Freeze(); for (float y = 1.55f; y < 3f; y += .1f) { float a = fin.Hit(new V(0, y, 0), -V.UnitZ, 20, false, out _), b = fin.Hit(new V(0, y, -20), V.UnitZ, 20, false, out _); Console.WriteLine($"  fin y {y:f2} front {-a:f2} rear {-20 + b:f2}"); }
    foreach (var n in new[] { "horiz_stab_r", "vert_stabA", "vert_stabB", "antenna", "tail_rotor", "tail_rotor_cap", "tail_rotor_trans", "tail_boom_l", "tal_boom_r", "front_barrel_l", "front_barrel_r", "machine_gun_conn", "lat_panel_r" }) { var (lo, hi) = clean[n].Bounds(); Console.WriteLine($"{n,-18} x {lo.X:f3}..{hi.X:f3} y {lo.Y:f3}..{hi.Y:f3} z {lo.Z:f3}..{hi.Z:f3}"); }
    var hs = clean["horiz_stab_r"]; for (float x = .1f; x < 1.07f; x += .06f) { var s = hs.Clip(V.UnitX, x).Clip(-V.UnitX, -x - .06f); if (s.Tris > 0) { var (a, b) = s.Bounds(); Console.WriteLine($"  stab x {x:f2} y {a.Y:f2}..{b.Y:f2} z {a.Z:f2}..{b.Z:f2}"); } }
    Console.WriteLine("body side half width rows z cols y -.7...7"); for (float z = .6f; z > -1.3f; z -= .1f) { Console.Write($"  {z,5:f2}"); for (float y = -.7f; y < .85f; y += .1f) { float d = tr.Hit(new V(3, y, z), -V.UnitX, 3, false, out _); Console.Write(d < 3 ? $" {3 - d:f2}" : "   . "); } Console.WriteLine(); }
}
// straight-on picture of a face, shaded by depth and slope: face <obj> <outdir> name:groups:centre:dir:halfheight[:maxdepth]; 1500x1000, prints the scale
if (args[0] == "face")
{
    var ci = System.Globalization.CultureInfo.InvariantCulture; V Vec(string t) { var f = t.Split(',').Select(x => float.Parse(x, ci)).ToArray(); return new V(f[0], f[1], f[2]); }
    foreach (var spec in args.Skip(3))
    {
        var q = spec.Split(':'); var m = new Mesh(); foreach (var n in q[1].Split(',')) m.Add(clean[n], 0); var tree = new Bvh(m); tree.Freeze(); V o = Vec(q[2]), f = V.Normalize(Vec(q[3])); float half = float.Parse(q[4], ci), far = q.Length > 5 ? float.Parse(q[5], ci) : .15f; const int W = 1500, H = 1000;
        var r = V.Normalize(V.Cross(V.UnitY, f)); var u = V.Cross(f, r); var px = new byte[W * H * 4]; float k = half / (H / 2f); Console.WriteLine($"{q[0]}: {k * 1000:f3} mm per pixel, right {r}, up {u}");
        Parallel.For(0, H, y => { for (int x = 0; x < W; x++) { float d = tree.Hit(o + r * ((x - W / 2) * k) + u * ((H / 2 - y) * k), f, 5, false, out int t); int i = 4 * (y * W + x); if (t >= 0) { var n = V.Normalize(m.N(t)); float g = Math.Clamp(1 - d / far, 0, 1), s = Math.Clamp(-V.Dot(n, f), 0, 1); px[i] = (byte)(255 * g); px[i + 1] = (byte)(255 * g * .5f + 127 * s); px[i + 2] = (byte)(255 * s); } px[i + 3] = 255; } });
        Png.Write(args[2] + "/" + q[0] + ".png", W, H, px);
    }
}
// averaged surface frame around points: normal <obj> - group:point:dir:radius
if (args[0] == "normal")
{
    var ci = System.Globalization.CultureInfo.InvariantCulture; V Vec(string t) { var f = t.Split(',').Select(x => float.Parse(x, ci)).ToArray(); return new V(f[0], f[1], f[2]); }
    foreach (var spec in args.Skip(3))
    {
        var q = spec.Split(':'); var m = clean[q[0]]; var tree = new Bvh(m); tree.Freeze(); V o = Vec(q[1]), f = V.Normalize(Vec(q[2])); float R = float.Parse(q[3], ci); var r = V.Normalize(V.Cross(V.UnitY, f)); var u = V.Cross(f, r);
        V H(float a, float b) { var s = o + (r * a + u * b) * R; float d = tree.Hit(s, f, 5, false, out _); return s + f * d; }
        var nn = V.Normalize(V.Cross(H(1, 0) - H(-1, 0), H(0, 1) - H(0, -1))); var c = H(0, 0); Console.WriteLine($"{q[0]} centre {c.X:f4},{c.Y:f4},{c.Z:f4} into {nn.X:f4},{nn.Y:f4},{nn.Z:f4} corners depth {string.Join(" ", new[] { H(-1, -1), H(1, -1), H(-1, 1), H(1, 1) }.Select(p => V.Dot(p - c, nn).ToString("f4")))}");
    }
}
// undersides and bounds: under <obj> - ; height of the lowest fixed skin by x and z
if (args[0] == "under")
{
    foreach (var n in clean.Keys.Where(n => n.Contains("skid") || n.Contains("bottom") || n.StartsWith("lat_panel"))) { var (lo, hi) = clean[n].Bounds(); Console.WriteLine($"{n,-18} x {lo.X:f3}..{hi.X:f3} y {lo.Y:f3}..{hi.Y:f3} z {lo.Z:f3}..{hi.Z:f3}"); }
    var m = new Mesh(); foreach (var n in clean.Keys.Where(n => !n.Contains("skid") && !n.Contains("blade") && !n.Contains("machine") && !n.Contains("pod"))) m.Add(clean[n]); var t = new Bvh(m); t.Freeze();
    Console.Write("belly  "); for (float x = 0; x < 1.15f; x += .1f) Console.Write($"{x,6:f2}"); Console.WriteLine(); for (float z = 3f; z > -2.4f; z -= .3f) { Console.Write($"{z,6:f2} "); for (float x = 0; x < 1.15f; x += .1f) { float d = t.Hit(new V(x + .001f, -3, z), V.UnitY, 9, false, out _); Console.Write(d < 9 ? $"{d - 3,6:f2}" : "     ."); } Console.WriteLine(); }
    Console.Write("side x "); for (float y = -.8f; y < 1f; y += .15f) Console.Write($"{y,6:f2}"); Console.WriteLine(); for (float z = 1.5f; z > -1.3f; z -= .2f) { Console.Write($"{z,6:f2} "); for (float y = -.8f; y < 1f; y += .15f) { float d = t.Hit(new V(3, y, z), -V.UnitX, 9, false, out _); Console.Write(d < 9 ? $"{3 - d,6:f2}" : "     ."); } Console.WriteLine(); }
}
// profile <obj> <outdir> group,group z0 z1 step : side/top extents of slices
if (args[0] == "profile")
{
    var ci = System.Globalization.CultureInfo.InvariantCulture; var m = new Mesh(); foreach (var n in args[3].Split(',')) m.Add(clean[n]); float z0 = float.Parse(args[4], ci), z1 = float.Parse(args[5], ci), st = float.Parse(args[6], ci);
    for (float z = z0; z >= z1; z -= st) { var s = m.Clip(V.UnitZ, z - .02f).Clip(-V.UnitZ, -z - .02f); if (s.Tris == 0) continue; var (lo, hi) = s.Bounds(); Console.Write($"z {z,6:f2} y {lo.Y,6:f3}..{hi.Y,6:f3} x {hi.X:f3} | half width by y:"); for (float y = MathF.Ceiling(lo.Y * 10) / 10; y < hi.Y; y += .1f) { var q = s.Clip(V.UnitY, y - .02f).Clip(-V.UnitY, -y - .02f); if (q.Tris > 0) Console.Write($" {y:f1}:{q.Bounds().hi.X:f2}"); } Console.WriteLine(); }
}
// quick look at the new airframe alone: kit <obj> <outdir> [open] name:eye:look:fov
if (args[0] == "kit") Airframe.Look(clean, args[2], args.Skip(3).ToArray());
// what stands behind a pixel of such a view: pick <obj> - eye:look:fov:skip px,py px,py ...
if (args[0] == "pick")
{
    V Vec(string t) { var f = t.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); return new V(f[0], f[1], f.Length > 2 ? f[2] : 0); }
    var q = args[3].Split(':'); var skip = q.Length > 3 ? q[3].Split(',') : new string[0]; var names = clean.Keys.Where(n => !skip.Any(n.Contains)).ToList(); var all = new Mesh(); foreach (var n in names) all.Add(clean[n], names.IndexOf(n)); var tree = new Bvh(all); tree.Freeze();
    var eye = Vec(q[0]); var f0 = V.Normalize(Vec(q[1]) - eye); var r = V.Normalize(V.Cross(V.UnitY, f0)); var u = V.Cross(f0, r); float k = MathF.Tan(float.Parse(q[2]) * MathF.PI / 360);
    foreach (var a in args.Skip(4)) { var p = Vec(a); float sx = (p.X + .5f - 600) / 375f, sy = -(p.Y + .5f - 375) / 375f; var d = V.Normalize(f0 + (r * sx + u * sy) * k); float t = tree.Hit(eye, d, 1e5f, false, out int tri); if (tri < 0) { Console.WriteLine($"{a}: nothing"); continue; } var at = eye + d * t; var nn = V.Normalize(all.N(tri)); Console.WriteLine($"{a}: {names[all.M[tri]]} at {at.X:f3} {at.Y:f3} {at.Z:f3} normal {nn.X:f2} {nn.Y:f2} {nn.Z:f2}"); }
}

if (args[0] == "litdump") // the glowing parts and their sheet, for the cockpit preview: litdump <obj> <dir>
{
    var wall = new Bvh(Cabin.Desk(clean)); wall.Freeze(); Cabin.Sheet(System.IO.Path.Combine(args[2], "lamps.png")); using var w = new System.IO.BinaryWriter(System.IO.File.Create(System.IO.Path.Combine(args[2], "lit.bin")));
    foreach (var (_, _, m, uv) in Cabin.Lit(wall)) for (int i = 0; i < m.T.Count; i++) { var p = m.P[m.T[i]]; w.Write(p.X); w.Write(p.Y); w.Write(p.Z); w.Write(uv[m.T[i]].X); w.Write(uv[m.T[i]].Y); }
    return;
}
if (args[0] == "knobs") // relief of the lit cockpit panels as pictures (1 mm a pixel x 4), with our lights drawn over them
{
    var solid = new Mesh(); foreach (var (n, m) in clean) if (!n.Contains("glass") && !n.Contains("windshield")) solid.Add(m, 0); var tree = new Bvh(solid); tree.Freeze(); var wall = new Bvh(Cabin.Desk(clean)); wall.Freeze(); var lit = Cabin.Lit(wall).ToList();
    foreach (var (what, o, n, up, w0, w1, h0, h1, d0, d1) in new[] {
        ("console", new V(0, -.1010f, 2.3752f), new V(0, .56f, -.83f), new V(0, .83f, .56f), -.11f, .11f, -.30f, .10f, -.012f, .012f),
        ("side", new V(-.30f, -.10f, 2.05f), new V(.57f, .82f, 0), V.UnitZ, -.16f, .16f, -.20f, .20f, -.03f, .03f),
        ("repeaters", new V(-.4925f, .287f, .98f), new V(.97f, .23f, .01f), V.UnitY, -.26f, .26f, -.08f, .08f, -.02f, .02f),
        ("overhead", new V(0, .70f, 1.60f), -V.UnitY, V.UnitZ, -.45f, .45f, -.65f, .65f, -.06f, .14f),
        ("backwall", new V(0, .25f, .70f), V.UnitZ, V.UnitY, -.65f, .65f, -.60f, .60f, -.05f, .05f),
        ("strip", new V(0, .044f, 2.4222f), -V.UnitZ, V.UnitY, -.25f, .25f, -.16f, .06f, -.03f, .03f) })
    {
        var N = V.Normalize(n); var R = V.Normalize(V.Cross(up, -N)); var W = V.Cross(-N, R); int k = w1 - w0 > .8f ? 2 : 4; int w = (int)((w1 - w0) * 1000 * k), h = (int)((h1 - h0) * 1000 * k); using var pic = new System.Drawing.Bitmap(w, h);
        Parallel.For(0, 1, _ => { }); var z = new float[w, h]; Parallel.For(0, h, y => { for (int x = 0; x < w; x++) { var from = o + R * (w0 + (x + .5f) / k / 1000) + W * (h1 - (y + .5f) / k / 1000) + N * .045f; float t = tree.Hit(from, -N, .3f, false, out int tri); z[x, y] = tri < 0 ? -1 : .045f - t; } });
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float a = z[x, y], b = x > 0 && y > 0 ? z[x - 1, y - 1] : a; int v = (int)Math.Clamp(110 * (a - d0) / (d1 - d0) + 60 + Math.Clamp((a - b) * 60000, -60, 60), 0, 255); pic.SetPixel(x, y, System.Drawing.Color.FromArgb(v, v, v)); }
        using (var gr = System.Drawing.Graphics.FromImage(pic)) { System.Drawing.PointF At(V p) => new((V.Dot(p - o, R) - w0) * 1000 * k, (h1 - V.Dot(p - o, W)) * 1000 * k); using var pen = new System.Drawing.Pen(System.Drawing.Color.Lime, 1.5f); foreach (var (_, _, m, _) in lit) for (int t = 0; t < m.Tris; t++) { var c = m.P[m.T[3 * t]] - o; if (MathF.Abs(V.Dot(c, N)) < .06f) gr.DrawPolygon(pen, new[] { At(m.P[m.T[3 * t]]), At(m.P[m.T[3 * t + 1]]), At(m.P[m.T[3 * t + 2]]) }); } }
        foreach (var (name, _, m, _) in lit.Take(9)) { } for (int y = h / 48; y < h; y += h / 24) Console.Write($"{z[w / 2, y]:f3} "); Console.WriteLine();
        pic.Save(System.IO.Path.Combine(args[2], "relief_" + what + ".png")); Console.WriteLine($"{what}: {w} x {h}, right {R:f2} up {W:f2}, left edge {w0}, top {h1}");
    }
}

// the gun tried in every pose it can take: gun <obj> <pieces.bin>. Edges of each side against the other; the numbers are crossings.
if (args[0] == "gun")
{
    var rd = new BinaryReader(File.OpenRead(args[2])); rd.ReadString(); var ps = new Dictionary<string, (V pv, Mesh m)>();
    while (true)
    {
        var n = rd.ReadString(); if (n == "") break; var pv = new V(rd.ReadSingle(), rd.ReadSingle(), rd.ReadSingle()); var m = new Mesh(); int c = rd.ReadInt32(); for (int i = 0; i < c; i++) { m.P.Add(new V(rd.ReadSingle(), rd.ReadSingle(), rd.ReadSingle())); for (int k = 0; k < 5; k++) rd.ReadSingle(); }
        int s = rd.ReadInt32(); for (int i = 0; i < s; i++) { int slot = rd.ReadInt32(), q = rd.ReadInt32(); for (int k = 0; k < q; k++) m.T.Add(rd.ReadInt32()); for (int k = 0; k < q / 3; k++) m.M.Add(slot); } ps[n] = (pv, m);
    }
    Console.WriteLine(string.Join(" ", ps.Keys.Where(k => !k.EndsWith("_far"))));
    Mesh At(string n) { var (pv, m) = ps[n]; return m.Map(p => p + pv); }
    var bodyNames = new[] { "fuselage", "cabin", "noseframe", "noseglass", "sight", "fuselage_R", "skid_L", "skid_R", "sponson_L", "sponson_R", "sidepanel_L", "sidepanel_R", "cabinfit", "pedal_L", "pedal_R", "handle_L", "handle_R", "door_L", "door_R", "duct_L", "duct_R", "pod_L", "pod_R" }.Where(ps.ContainsKey).ToArray();
    var body = new Mesh(); foreach (var n in bodyNames) body.Add(At(n), Array.IndexOf(bodyNames, n)); var bt = new Bvh(body); bt.Freeze();
    var gun = At("gun"); var drum = At("turretdrum"); var post = At("turretpost"); var ga = ps["gun"].pv; var ta = ps["turretdrum"].pv; Console.WriteLine($"gun {gun.Bounds()} axis {ga}; drum {drum.Bounds()} axis {ta}; post {post.Bounds()}");
    static List<(V, V)> Edges(Mesh m) { var s = new HashSet<(V, V)>(); for (int i = 0; i < m.T.Count; i++) { var a = m.P[m.T[i]]; var b = m.P[m.T[i % 3 == 2 ? i - 2 : i + 1]]; if (!s.Contains((b, a))) s.Add((a, b)); } return s.ToList(); }
    int Cross(List<(V a, V b)> e, Bvh t, Func<V, V> f, HashSet<int> who, List<V> where, Mesh hit) { int n = 0; foreach (var (a0, b0) in e) { var a = f(a0); var b = f(b0); var d = b - a; float l = d.Length(); if (l < 1e-6f) continue; d /= l; float h = t.Hit(a, d, l, false, out int tri); if (tri >= 0) { n++; if (who != null) who.Add(hit.M[tri]); where?.Add(a + d * h); } } return n; }
    var eg = Edges(gun); var ed = Edges(drum); ed.AddRange(Edges(post)); var near = body.Where(t => { var c = body.C(t); return c.Z > 1.6f && (c - ga).Length() < 1.7f; }); var eb = Edges(near); var gt = new Bvh(gun); gt.Freeze(); var dt = new Mesh(); dt.Add(drum); dt.Add(post); var dTree = new Bvh(dt); dTree.Freeze();
    var cone = new V(0, -MathF.Sin(85 * MathF.PI / 180), MathF.Cos(85 * MathF.PI / 180)); float na = 2 * MathF.Atan2(.96633124f, -.25730148f); var not = new V(0, -MathF.Sin(na), MathF.Cos(na)); Console.WriteLine($"cones {cone} {not}");
    var els = new[] { -8, -4, 0, 5, 10, 15, 20, 30, 40, 50 }; Console.WriteLine("gun against drum, by tilt: " + string.Join("  ", els.Select(el => { var Q = System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitX, el * MathF.PI / 180); return $"{el}:{Cross(eg, dTree, p => ga + V.Transform(p - ga, Q), null, null, dt)}"; })));
    if (args.Length > 3)
    {
        V Col(int m) => m switch { 0 => new V(.3f, .34f, .4f), 1 => new V(.5f, .5f, .5f), 2 => new V(.8f, .35f, .1f), _ => new V(.1f, .4f, .5f) };
        foreach (int el in new[] { 0, 20, 50 }) { var Q = System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitX, el * MathF.PI / 180); var all = new Mesh(); all.Add(At("noseframe"), 0); all.Add(At("sight"), 3); all.Add(drum, 1); all.Add(post, 3); all.Add(gun.Map(p => ga + V.Transform(p - ga, Q)), 2); var tr0 = new Bvh(all); tr0.Freeze(); Preview.Shot(args[3] + $"/gun{el:00}.png", all, tr0, new V(.9f, -.35f, 5.2f), new V(.12f, -.58f, 3.55f), 30, t => Col(all.M[t])); }
        { var all = new Mesh(); all.Add(drum, 1); all.Add(post, 3); var tr0 = new Bvh(all); tr0.Freeze(); Preview.Shot(args[3] + "/slot_a.png", all, tr0, new V(.35f, -.25f, 4.5f), new V(.2f, -.60f, 3.6f), 24, t => Col(all.M[t])); Preview.Shot(args[3] + "/slot_b.png", all, tr0, new V(.0f, -.95f, 4.4f), new V(.2f, -.58f, 3.6f), 24, t => Col(all.M[t])); }
        var rf = new Mesh(); foreach (var n in new[] { "roof", "cabin", "noseframe", "fuselage", "duct_L", "duct_R" }) rf.Add(At(n)); var rt = new Bvh(rf); rt.Freeze(); for (float z = 2.0f; z > .5f; z -= .025f) { var l = $"{z:f2} "; for (float x = -.5f; x < .51f; x += .0125f) { float d = rt.Hit(new V(x, 2, z), -V.UnitY, 5, false, out _); l += 2 - d > .8f ? "#" : 2 - d > .6f ? "o" : "."; } Console.WriteLine(l); }
        var wh = new List<V>(); foreach (float a0 in new[] { 30f, 90, 180 }) { var T = System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitY, a0 * MathF.PI / 180); wh.Clear(); Cross(ed, bt, p => ta + V.Transform(p - ta, T), null, wh, body); Console.WriteLine($"turret at {a0}: " + string.Join(" ", wh.OrderBy(p => p.Y).Where((_, i) => i % 5 == 0).Select(p => $"{p:f3}"))); }
    }
    foreach (int el in new[] { -8, 0, 20 }) { var Q = System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitX, el * MathF.PI / 180); var wh = new List<V>(); Cross(eg, dTree, p => ga + V.Transform(p - ga, Q), null, wh, dt); Console.WriteLine($"touch at tilt {el}: " + string.Join(" ", wh.Select(p => $"{p:f3}").Distinct().Take(14))); }
    Console.WriteLine("turn | turret in body | gun in body, by tilt (down positive, * = outside what the game lets it aim at) " + string.Join(" ", els)); 
    for (int tr = 0; tr <= 180; tr += tr < 60 ? 10 : 15) foreach (int sg in tr is 0 or 180 ? new[] { 1 } : new[] { 1, -1 })
    {
        var T = System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitY, sg * tr * MathF.PI / 180); V FT(V p) => ta + V.Transform(p - ta, T); var who = new HashSet<int>(); int nd = Cross(ed, bt, FT, who, null, body); var line = $"{sg * tr,4} | {nd,4} | "; var whoG = new HashSet<int>(); V lo = new(9), hi = new(-9);
        foreach (var el in els)
        {
            var Q = System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitX, el * MathF.PI / 180); V FG(V p) => FT(ga + V.Transform(p - ga, Q)); var iT = System.Numerics.Quaternion.Inverse(T); var iQ = System.Numerics.Quaternion.Inverse(Q); V Back(V p) => ga + V.Transform(ta + V.Transform(p - ta, iT) - ga, iQ); var at = new List<V>();
            int n = Cross(eg, bt, FG, whoG, at, body) + Cross(eb, gt, Back, null, null, gun); foreach (var p in at) { lo = V.Min(lo, p); hi = V.Max(hi, p); } var dir = V.Transform(V.Transform(V.UnitZ, Q), T); bool ok = V.Dot(dir, cone) >= MathF.Cos(95 * MathF.PI / 180) && V.Dot(dir, not) <= MathF.Cos(70 * MathF.PI / 180); line += $"{n,4}{(ok ? ' ' : '*')}";
        }
        Console.WriteLine(line + "  turret: " + string.Join(",", who.Select(i => bodyNames[i])) + "  gun: " + string.Join(",", whoG.Select(i => bodyNames[i])) + (lo.X < 8 ? $"  {lo:f2}..{hi:f2}" : ""));
    }
}
// holes in the roof, seen from above
if (args[0] == "roof") { var t = new Bvh(clean["roof"]); t.Freeze(); for (float z = 2.0f; z > .55f; z -= .02f) { var l = $"{z:f2} "; for (float x = -.66f; x < .67f; x += .02f) { float d = t.Hit(new V(x, 2, z), -V.UnitY, 3, false, out int tri); l += d > 2.9f ? "." : 2 - d > .8f ? "#" : "o"; } Console.WriteLine(l); } var (a, b) = clean["roof"].Bounds(); Console.WriteLine($"{a} {b}"); }

if (args[0] == "hole") { var m = clean["roof"]; var t = new Bvh(m); t.Freeze(); Console.WriteLine("height of the top in mm under .943, small letter = seen from behind"); for (float z = 1.62f; z > .98f; z -= .0125f) { var l = $"{z:f3} "; for (float x = -.30f; x < .301f; x += .0125f) { float d = t.Hit(new V(x + .0003f, 2, z), -V.UnitY, 3, false, out int tri); if (tri < 0) { l += "   ."; continue; } l += $"{(.9435f - (2 - d)) * 1000,3:f0}{(m.N(tri).Y > 0 ? ' ' : 'b')}"; } Console.WriteLine(l); }
  foreach (var n in new[] { "roof", "antenna", "mic", "PNVS" }) { var id = clean[n].Components(out int k); for (int i = 0; i < k; i++) { int q = i; var (a, b) = clean[n].Where(t => id[t] == q).Bounds(); Console.WriteLine($"{n} part {i}: {a:f3} {b:f3}"); } } }
