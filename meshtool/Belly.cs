using V = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;
using C = Bake.C;
using static Kit;

// What goes on the nose and under the belly since 2.20.0: the smooth nose with the laser window, and one small turret that takes three guns or a laser.
static class Belly
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Bl = K(C.Blade), Tip = K(C.Tip), Op = K(C.Optic), Pd = K(C.Pod), Bk = K(C.Seat), Cu = K(C.Copper), Be = K(C.Belt);
    const int Skin = Bake.Skin;
    // ---- the laser nose, drawn where it stands; its anchor is that of the gun turret it replaces
    public static readonly V NoseAt = new(0, -.55f, 3.42f);
    static float Front(float y) => y > -.55f ? 3.632f + (y + .176f) * .36f : 3.497f + (y + .55f) * 1.0f - MathF.Max(0, -.72f - y) * 2.0f; // the glass leans back, the chin runs under
    static readonly V WinAt = new(0, -.345f, Front(-.345f)); static readonly V WinIn = V.Normalize(new V(0, .36f, -1)); // middle of the window, and the way into it
    static V2[] Window(float grow) => Poly(new[] { new V2(-.150f - grow, -.115f - grow), new V2(.150f + grow, -.115f - grow), new V2(.118f + grow, .115f + grow), new V2(-.118f - grow, .115f + grow) }, .016f, 2);
    static V On(V2 p, float deep) { var r = V.Normalize(V.Cross(V.UnitY, WinIn)); var u = V.Cross(WinIn, r); return WinAt + r * p.X + u * p.Y + WinIn * deep; }
    public static Mesh Nose(Mesh cheeks)
    {
        var tree = new Bvh(cheeks); tree.Freeze(); float Side(float y, float z) => 2 - tree.Hit(new V(2, y, z), -V.UnitX, 2, false, out _);
        // the cheeks taper in a straight line, so each slice carries theirs on, 3 mm inside it where the two overlap
        float k = new[] { -.30f, -.45f, -.60f }.Average(y => (Side(y, 2.93f) - Side(y, 2.75f)) / .18f); if (Environment.GetEnvironmentVariable("NOSE") != null) Console.WriteLine($"laser nose taper {k:f3}, sides " + string.Join(" ", Enumerable.Range(0, 12).Select(i => $"{Side(-.20f - i * .05f, 2.93f):f4}"))); var loops = new List<V[]>(); foreach (float y in new[] { -.176f, -.24f, -.32f, -.40f, -.48f, -.55f, -.62f, -.69f, -.74f, -.785f, -.818f })
        {
            float b = Side(Math.Clamp(y, -.69f, -.24f), 2.93f), f = Front(y), low = Math.Clamp((-.70f - y) / .12f, 0, 1); float W(float z) => b + k * (z - 2.93f) - .003f - (y > -.2f ? .012f : 0) - low * low * .035f; float r = .030f + .055f * Math.Clamp((-.176f - y) / .4f, 0, 1);
            var half = new[] { new V2(W(2.93f), 2.93f), new V2(W((2.93f + f) / 2), (2.93f + f) / 2), new V2(W(f - r), f - r), new V2(W(f) - r * .18f, f - r * .42f), new V2(W(f) - r * .62f, f - r * .08f), new V2(W(f) - r * 1.15f, f) };
            loops.Add(half.Concat(half.Reverse().Select(q => new V2(-q.X, q.Y))).Select(q => new V(q.X, y, q.Y)).ToArray());
        }
        var m = Solid(loops, Skin); m = Cut(m, WinAt, WinIn, Window(0), -.03f, .03f).rest;
        // the room behind the glass, stepping in towards the optics
        m.Add(Inside(Window(0), Window(-.012f), 0, .030f)); m.Add(Inside(Window(-.012f), Window(-.030f), .030f, .036f)); m.Add(Inside(Window(-.030f), Window(-.030f), .036f, .085f)); m.Add(Fan(Window(-.030f).Select(p => On(p, .085f)).ToArray(), -WinIn, Dk));
        // the rim round the window, 4 mm proud, with its screws
        m.Add(Ring(Window(.020f).Select(p => On(p, -.004f)).ToArray(), Window(.001f).Select(p => On(p, -.004f)).ToArray(), -WinIn, Gm)); m.Add(Out2(Window(.020f), -.004f, .004f)); m.Add(Inside(Window(.001f), Window(.001f), -.004f, .004f, Gm));
        foreach (var p in new[] { new V2(-.139f, .125f), new V2(-.05f, .125f), new V2(.05f, .125f), new V2(.139f, .125f), new V2(-.158f, -.125f), new V2(-.055f, -.125f), new V2(.055f, -.125f), new V2(.158f, -.125f) }.Select(q => new V2(q.X * .92f, q.Y))) m.Add(Lathe(On(p, -.004f), -WinIn, 6, St, (0, .0055f), (.0015f, .0055f), (.002f, .004f)));
        // the optics: one big emitter, a camera and a rangefinder beside it
        void Eye(float x, float y, float r, float deep) { var c = On(new V2(x, y), deep); m.Add(Lathe(c, -WinIn, 28, Gm, (0, r * 1.22f), (deep * .42f, r * 1.22f), (deep * .46f, r * 1.12f), (deep * .46f, r), (deep * .30f, r * .97f))); m.Add(Lathe(c + -WinIn * deep * .30f, -WinIn, 28, Op, (0, r * .97f), (r * .10f, r * .75f), (r * .20f, r * .4f), (r * .23f, 0))); }
        Eye(-.040f, -.012f, .052f, .084f); Eye(.062f, .030f, .026f, .084f); Eye(.066f, -.044f, .022f, .084f);
        // seams: a service hatch on the chin and a flush blanking disc where the turret ring was
        var chin = new V(0, -.640f, Front(-.640f)); var into = V.Normalize(new V(0, 1, -1)); m.Add(Plate(m.Where(t => m.M[t] == Skin), chin, into, Rect(.26f, .13f, .02f), .004f, Skin)); foreach (float x in new[] { -.105f, .105f }) foreach (float v in new[] { -.043f, .043f }) m.Add(Lathe(chin + new V(x, 0, 0) + V.Normalize(new V(0, 1, 1)) * v - into * .004f, -into, 8, Gm, (0, .008f), (.002f, .008f), (.003f, .006f)));
        return m;
    }
    static Mesh Inside(V2[] a, V2[] b, float d0, float d1, int mat = -1) { var l = new[] { a.Select(p => On(p, d0)).ToArray(), b.Select(p => On(p, d1)).ToArray() }; return Kit.Out(Strip(l, mat < 0 ? Bk : mat), l).Map(p => p, true); }
    static Mesh Out2(V2[] a, float d0, float d1) { var l = new[] { a.Select(p => On(p, d0)).ToArray(), a.Select(p => On(p, d1)).ToArray() }; return Kit.Out(Strip(l, Gm), l); }
    public static Mesh Pane() => Kit.Solid(new[] { Window(-.001f).Select(p => On(p, .004f)).ToArray(), Window(-.001f).Select(p => On(p, .001f)).ToArray() }, Gm);

    // ---- the belly turret. Origin of the ring: the tray under the cabin. Yoke and heads are drawn round their own axes.
    public const float YokeY = -.066f, AxisY = -.176f; // the axis, below the yoke
    public static Mesh BellyRing()
    {
        var m = Solid(new[] { (0f, .46f, .62f), (-.014f, .46f, .62f), (-.040f, .38f, .54f) }.Select(q => Rect(q.Item2, q.Item3, .10f, 4).Select(p => new V(p.X, q.Item1, p.Y)).ToArray()).ToList(), Pd); m.Add(Lathe(new V(0, -.038f, 0), -V.UnitY, 32, Gm, (0, .168f), (.020f, .168f), (.024f, .160f), (.028f, .160f), (.028f, 0)));
        for (int i = 0; i < 8; i++) { float a = i * MathF.Tau / 8 + .39f; m.Add(Lathe(new V(MathF.Cos(a) * .19f, -.026f, MathF.Sin(a) * .23f), -V.UnitY, 8, St, (0, .009f), (.012f, .009f), (.014f, .007f))); } return m;
    }
    public static Mesh Yoke()
    {
        var m = Lathe(V.Zero, -V.UnitY, 32, Pd, (0, .150f), (.022f, .150f), (.034f, .136f), (.034f, 0)); foreach (float k in new[] { -1f, 1f })
        {
            var arm = new[] { new V2(-.090f, -.020f), new V2(.080f, -.020f), new V2(.052f, -.150f), new V2(.030f, -.212f), new V2(-.036f, -.212f), new V2(-.060f, -.150f) }; V[] A(float x, float s) => arm.Select(p => new V(k * x, -.11f + (p.Y + .11f) * s, p.X * s)).ToArray();
            m.Add(Solid(new[] { A(.100f, .94f), A(.104f, 1), A(.128f, 1), A(.132f, .94f) }, Pd)); m.Add(Lathe(new V(k * .130f, AxisY, 0), new V(k, 0, 0), 18, Gm, (0, .034f), (.010f, .034f), (.014f, .028f), (.014f, 0))); m.Add(Box(new V(k * .1335f, -.085f, .0f), new V(.004f, .050f, .070f), .001f, Bk));
        }
        m.Add(Box(new V(0, -.082f, -.120f), new V(.190f, .110f, .090f), .010f, Bk)); m.Add(Box(new V(0, -.082f, -.1665f), new V(.120f, .070f, .006f), .002f, Gm)); return m; // the drive and its cover, behind the gun
    }
    static Mesh Cheeks(float w, float len, float h) { var m = Box(new V(0, 0, 0), new V(w, h, len), .010f, Gm); foreach (float k in new[] { -1f, 1f }) { m.Add(Lathe(new V(k * w / 2, 0, 0), new V(k, 0, 0), 16, St, (0, .030f), (MathF.Max(.100f - w / 2, .004f), .030f))); m.Add(Box(new V(k * w / 2, h * .12f, -len * .28f), new V(.006f, h * .5f, len * .26f), .001f, Bk)); } return m; }
    static Mesh Feed(float w) { var m = new Mesh(); for (int i = 0; i < 7; i++) { float t = i / 6f, a = t * 1.5f; m.Add(Box(new V(w + .012f * MathF.Sin(t * 3.1f), .010f + .070f * MathF.Sin(a), -.080f - .045f * t), new V(.034f, .010f, .046f), .002f, i % 2 == 0 ? Cu : Be, 0, -.8f * t)); } return m; }
    public static Mesh Head127() { var m = Cheeks(.120f, .30f, .110f); m.Add(Feed(.036f)); m.Add(Lathe(new V(0, 0, .148f), V.UnitZ, 24, Bk, (0, .050f), (.030f, .050f), (.040f, .044f), (.040f, 0))); m.Add(Box(new V(0, -.062f, .02f), new V(.060f, .020f, .20f), .004f, Bk)); return m; }
    public static Mesh Head20() { var m = Cheeks(.140f, .40f, .124f); m.Add(Feed(.040f)); m.Add(Lathe(new V(0, 0, .196f), V.UnitZ, 24, Bk, (0, .062f), (.050f, .062f), (.064f, .052f), (.064f, 0))); foreach (float k in new[] { -1f, 1f }) m.Add(Lathe(new V(k * .040f, -.052f, .06f), V.UnitZ, 12, St, (0, .014f), (.17f, .014f), (.18f, .010f), (.18f, 0))); return m; }
    public static Mesh Head40()
    {
        var m = Cheeks(.130f, .26f, .120f); m.Add(Lathe(new V(-.026f, -.004f, -.020f), -V.UnitX, 28, Bk, (0, .002f), (.001f, .092f), (.050f, .092f), (.056f, .084f), (.056f, 0)));
        m.Add(Lathe(new V(0, 0, .126f), V.UnitZ, 22, Gm, (0, .044f), (.05f, .044f), (.06f, .035f), (.24f, .033f))); m.Add(Shell(new[] { Circle(.033f, 22).Select(p => new V(p.X, p.Y, .36f)).ToArray(), Circle(.040f, 22).Select(p => new V(p.X, p.Y, .375f)).ToArray(), Circle(.040f, 22).Select(p => new V(p.X, p.Y, .47f)).ToArray() }, .016f, Gm, Dk));
        for (int i = 0; i < 6; i++) { float a = i * MathF.Tau / 6; m.Add(Box(new V(MathF.Cos(a) * .0402f, MathF.Sin(a) * .0402f, .425f), new V(.012f, .012f, .044f), .002f, Dk)); } return m;
    }
    // the missile laser: a ball with one wide lens and a ring of small ones that look for missiles
    public static Mesh BallHead()
    {
        const float R = .100f; var m = Lathe(new V(0, 0, -R), V.UnitZ, 32, Pd, Enumerable.Range(0, 17).Select(i => { float a = i / 16f * 2.36f; return (R - R * MathF.Cos(a), R * MathF.Sin(a)); }).ToArray()); float f = -R * MathF.Cos(2.36f), r = R * MathF.Sin(2.36f);
        m.Add(Lathe(new V(0, 0, f - .008f), V.UnitZ, 32, Gm, (0, r - .001f), (.016f, r - .001f), (.022f, r - .008f), (.022f, .044f), (.010f, .042f))); m.Add(Lathe(new V(0, 0, f + .002f), V.UnitZ, 28, Op, (0, .042f), (.006f, .034f), (.010f, .018f), (.011f, 0)));
        for (int i = 0; i < 6; i++) { float a = i * MathF.Tau / 6 + MathF.PI / 6; m.Add(Lathe(new V(MathF.Cos(a) * .053f, MathF.Sin(a) * .053f, f + .013f), V.UnitZ, 10, Op, (0, .0065f), (.003f, .005f), (.004f, 0))); }
        for (int i = 0; i < 5; i++) m.Add(Lathe(new V(0, 0, -.030f - .012f * i), V.UnitZ, 28, Bk, (0, .070f), (0, MathF.Sqrt(MathF.Max(R * R - (.030f + .012f * i) * (.030f + .012f * i), 0)) + .006f), (.005f, MathF.Sqrt(MathF.Max(R * R - (.030f + .012f * i) * (.030f + .012f * i), 0)) + .006f), (.005f, .070f))); // cooling rings
        foreach (float k in new[] { -1f, 1f }) m.Add(Lathe(new V(k * .092f, 0, 0), new V(k, 0, 0), 16, St, (0, .030f), (.010f, .030f))); return m;
    }
    static Mesh Big() { var m = BellyRing(); m.Add(Yoke40().Map(p => p + new V(0, YokeY, 0))); m.Add(Gun40().Map(p => p + new V(0, YokeY + AxisY * Grow, 0))); return m; }
    public static Mesh Fitted(Mesh head, Mesh spin, float z) { var m = BellyRing(); m.Add(Yoke().Map(p => p + new V(0, YokeY, 0))); m.Add(head.Map(p => p + new V(0, YokeY + AxisY, 0))); if (spin != null) m.Add(spin.Map(p => p + new V(0, YokeY + AxisY, z))); return m; }
    // the 40 mm is a bigger gun on the same ring: its yoke and head are drawn this much larger, and the Unity build places them with the same number (BellyBuild.cs)
    public const float Grow = 1.4f; static readonly V Axis40 = new(0, -.828f + YokeY + AxisY * Grow, .42f);
    static Mesh Yoke40() => Yoke().Map(p => p * Grow); static Mesh Gun40() => Head40().Map(p => p * Grow);
    public static readonly (string icon, Func<Mesh> look)[] Icons = { ("BT_Belly127Icon", () => Fitted(Head127(), Arsenal.Rotary(6, .026f, .0085f, .62f), .17f)), ("BT_Belly20Icon", () => Fitted(Head20(), Arsenal.Rotary(3, .026f, .015f, .82f), .22f)), ("BT_Belly40Icon", () => Big()) };
    public static IEnumerable<(string, V, Mesh)> Pieces()
    {
        yield return ("bellyring", V.Zero, BellyRing()); yield return ("bellyyoke", V.Zero, Yoke()); yield return ("belly127", V.Zero, Head127()); yield return ("belly127spin", V.Zero, Arsenal.Rotary(6, .026f, .0085f, .62f)); yield return ("belly20", V.Zero, Head20()); yield return ("belly20spin", V.Zero, Arsenal.Rotary(3, .026f, .015f, .82f)); yield return ("belly40", V.Zero, Gun40()); yield return ("belly40yoke", V.Zero, Yoke40()); yield return ("bellyball", V.Zero, BallHead());
    }
    public static Dictionary<string, (V at, Mesh m)> Baked(string file)
    {
        var rd = new BinaryReader(File.OpenRead(file)); rd.ReadString(); var ps = new Dictionary<string, (V, Mesh)>();
        while (true)
        {
            var n = rd.ReadString(); if (n == "") return ps; var pv = new V(rd.ReadSingle(), rd.ReadSingle(), rd.ReadSingle()); var m = new Mesh(); int c = rd.ReadInt32(); for (int i = 0; i < c; i++) { m.P.Add(new V(rd.ReadSingle(), rd.ReadSingle(), rd.ReadSingle())); for (int k = 0; k < 5; k++) rd.ReadSingle(); }
            int s = rd.ReadInt32(); for (int i = 0; i < s; i++) { int slot = rd.ReadInt32(), q = rd.ReadInt32(); for (int k = 0; k < q; k++) m.T.Add(rd.ReadInt32()); for (int k = 0; k < q / 3; k++) m.M.Add(slot); } ps[n] = (pv, m);
        }
    }
    public static void NoseView(string file, string dir)
    {
        var ps = Baked(file); Mesh At(string n) => ps[n].m.Map(p => p + ps[n].at); foreach (var n in new[] { "noseframe", "turretdrum", "turretpost", "gun", "sight", "noseglass", "fuselage_F", "fuselage" }) if (ps.ContainsKey(n)) Console.WriteLine($"{n} {At(n).Bounds()} pivot {ps[n].at}");
        var body = new Mesh(); foreach (var n in new[] { "noseframe", "sight", "cabin", "fuselage", "noseglass" }) body.Add(At(n), n == "noseglass" ? 1 : 0); var all = new Mesh(); all.Add(body); var t = new Bvh(all); t.Freeze(); V Col(int m) => m == 1 ? new V(.3f, .5f, .7f) : new V(.6f, .6f, .6f);
        Preview.Shot(dir + "/bare_a.png", all, t, new V(-1.6f, .1f, 5.4f), new V(0, -.45f, 3.1f), 30, i => Col(all.M[i])); Preview.Shot(dir + "/bare_b.png", all, t, new V(-3.5f, -.5f, 3.2f), new V(0, -.45f, 3.2f), 30, i => Col(all.M[i]));
        Console.WriteLine("half width of the frame by height (rows) and z (columns)"); for (float y = -.10f; y > -.95f; y -= .05f) { var l = $"{y,5:f2}:"; for (float z = 2.6f; z < 3.75f; z += .05f) { float d = t.Hit(new V(-2, y, z), V.UnitX, 2, false, out _); l += d < 2 ? $" {2 - d:f2}" : "   . "; } Console.WriteLine(l); }
        Console.WriteLine("front z by height and x"); for (float y = -.10f; y > -.95f; y -= .05f) { var l = $"{y,5:f2}:"; for (float x = 0; x < .6f; x += .05f) { float d = t.Hit(new V(-x, y, 6), -V.UnitZ, 5, false, out _); l += d < 5 ? $" {6 - d:f2}" : "   . "; } Console.WriteLine(l); }
        var solid = new Mesh(); foreach (var n in new[] { "noseframe", "sight" }) solid.Add(At(n), 0); foreach (var n in new[] { "cabin", "fuselage" }) solid.Add(At(n), 0); solid.Add(At("noseglass"), 1); var skin = new Mesh(); skin.Add(At("noseframe")); var no = Nose(skin); Console.WriteLine($"laser nose {no.Tris} open {no.Weld(1e-5f, out _, out _).Open()} {no.Bounds()}"); solid.Add(no); 
        // room for the 40 mm all the way round: how far its muzzle end can reach before it meets a leg, a skid, the hull or a pontoon
        {
            var near = new Mesh(); int kinds = 0; var names = ps.Keys.Where(n => !n.EndsWith("_far") && !n.StartsWith("belly") && !n.StartsWith("laser") && (n.StartsWith("skid") || n.StartsWith("shock") || n.StartsWith("pontoon") || n is "fuselage" or "cabin" or "noseframe")).ToArray(); foreach (var n in names) near.Add(At(n), kinds++); var room = new Bvh(near); room.Freeze(); Console.WriteLine("laser room against " + string.Join(" ", names));
            foreach (float pitch in new[] { 3f, -5, -15, -30, -50, -65 }) { var l = $"laser room {pitch,4}:"; for (int yaw = 0; yaw <= 180; yaw += 10) { float a = yaw * MathF.PI / 180, e = pitch * MathF.PI / 180, best = 9; int hit = -1; var d = new V(MathF.Sin(a) * MathF.Cos(e), MathF.Sin(e), MathF.Cos(a) * MathF.Cos(e)); var side = V.Normalize(V.Cross(V.UnitY, d)); var up = V.Cross(d, side); for (int i = 0; i < 12; i++) { float w = i * MathF.Tau / 12; float far = room.Hit(Axis40 + (side * MathF.Cos(w) + up * MathF.Sin(w)) * .056f * Grow, d, 3, false, out int q); if (q >= 0 && far < best) { best = far; hit = near.M[q]; } } l += best > 2 ? "    -   " : $" {best:f2}{names[hit][..Math.Min(3, names[hit].Length)],-3}"; } Console.WriteLine(l); }
        }
        void Turret(Mesh head, Mesh spin, V at, V o) { solid.Add(BellyRing().Map(p => p + o)); solid.Add(Yoke().Map(p => p + o + new V(0, YokeY, 0))); solid.Add(head.Map(p => p + o + new V(0, YokeY + AxisY, 0))); if (spin != null) solid.Add(spin.Map(p => p + o + at + new V(0, YokeY + AxisY, 0))); }
        Turret(Head127(), Arsenal.Rotary(6, .026f, .0085f, .62f), new V(0, 0, .17f), new V(0, 0, 8)); Turret(Head20(), Arsenal.Rotary(3, .026f, .015f, .82f), new V(0, 0, .22f), new V(-1, 0, 8)); solid.Add(Big().Map(p => p + new V(-2, 0, 8))); Turret(BallHead(), null, default, new V(-3, 0, 8));
        var st = new Bvh(solid); st.Freeze(); V Hue(int k) => k switch { 0 => new V(.55f, .57f, .6f), 1 => new V(.3f, .5f, .7f), _ => k < 16 ? new V(.6f, .6f, .6f) : Bake.Tint(k) * .9f + new V(.05f, .05f, .05f) };
        foreach (var (n, eye, look, fov) in new[] { ("n1", new V(-1.6f, .1f, 5.4f), new V(0, -.40f, 3.1f), 30f), ("n2", new V(-3.6f, -.45f, 3.2f), new V(0, -.45f, 3.0f), 28f), ("n3", new V(0, -.30f, 5.6f), new V(0, -.40f, 3f), 26f), ("n4", new V(1.3f, -1.4f, 4.6f), new V(0, -.5f, 3.2f), 34f), ("b1", new V(-.75f, -.45f, 9.5f), new V(-.55f, -.17f, 8.1f), 50f), ("b2", new V(-2.6f, -.38f, 9.0f), new V(-2.5f, -.17f, 8f), 72f) }) Preview.Shot($"{dir}/{n}.png", solid, st, eye, look, fov, i => Hue(solid.M[i]));
    }
}
