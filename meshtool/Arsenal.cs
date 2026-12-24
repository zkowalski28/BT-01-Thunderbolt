using V = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;
using Q = System.Numerics.Quaternion;
using C = Bake.C;
using static Kit;
using static Parts;

// The thirty weapons of 2.18.0: pods, launchers, missiles and bombs, put together from the same few shapes so that they belong to one family. Origin of a pod: where it hangs. Origin of a missile: its middle, nose towards +Z.
static class Arsenal
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Bl = K(C.Blade), Tip = K(C.Tip), Rb = K(C.Rubber), Op = K(C.Optic), Bn = K(C.Burnt), Wh = K(C.White), Pd = K(C.Pod), Red = K(C.Red), Cu = K(C.Copper), Gr = K(C.Primer), Wr = K(C.Wire), Be = K(C.Belt), Bk = K(C.Seat), Lit = K(C.Slime), Gn = K(C.Green);
    static V[] Ring(V c, float r, float z, int n = 20) => Circle(r, n).Select(p => new V(c.X + p.X, c.Y + p.Y, z)).ToArray();
    static Mesh Turn(Mesh m, float roll) { var q = Q.CreateFromAxisAngle(V.UnitZ, roll); return m.Map(p => V.Transform(p, q)); }
    static Mesh At(Mesh m, V c) => m.Map(p => p + c);
    static Mesh Tube(V c, float r, float wall, float z0, float z1, int mat, int n = 20) => Shell(new[] { Ring(c, r, z0, n), Ring(c, r, z1, n) }, wall, mat, Dk);
    // the pylon foot every store hangs from: a long fairing with slanted ends, wide above and narrow below, on a flat shoe
    static Mesh Beam(float len, float w = .072f, float z = 0, float h = .046f)
    {
        var m = new Mesh(); float lo = -.052f - h / 2 - (h - .046f) / 2, L = len / 2; V[] O(float y, float half, float wide) => new[] { new V(-wide / 2, y, z - half + wide * .9f), new V(-wide / 5, y, z - half), new V(wide / 5, y, z - half), new V(wide / 2, y, z - half + wide * .9f), new V(wide / 2, y, z + half - wide * .9f), new V(wide / 5, y, z + half), new V(-wide / 5, y, z + half), new V(-wide / 2, y, z + half - wide * .9f) };
        m.Add(Solid(new[] { O(lo, L * 1.06f, w * .86f), O(lo + .016f, L * 1.06f, w * .86f) }, Gm)); m.Add(Solid(new[] { O(lo + .014f, L * 1.02f, w), O(lo + .032f, L, w), O(-.010f, L * .74f, w * .62f) }, Bk));
        foreach (float a in new[] { -.178f, .178f }) m.Add(Lathe(new V(0, -.014f, a), V.UnitY, 8, St, (0, .013f), (.014f, .011f))); return m;
    }
    // the older pods get the same foot over their own beam and lugs
    static readonly HashSet<string> shod = new() { "hornetpod", "boostpod", "speakerpod", "skiprack", "servicepod", "cannon", "marlincradle", "drifterpod", "snarepod", "blackoutrail", "monarchrack", "zipperrack", "torchrack", "tetherpod", "decoypod", "pod40", "sentryrack", "starpod", "smokepod", "minepod" };
    public static (string, V, Mesh) Shod((string name, V at, Mesh m) p) { if (shod.Contains(p.name)) p.m.Add(Beam(.66f, .090f, 0, .062f)); Finish.Calm(p.name, p.m); return p; }
    // a housing: eight-sided sections one after another
    static Mesh Body(float y, int mat, float round, params (float z, float w, float h)[] s) => Loft(s.Select(q => Rect(q.w, q.h, MathF.Min(MathF.Max(round, .022f), MathF.Min(q.w, q.h) * .29f), 1).Select(p => new V(p.X, p.Y + y, q.z)).ToArray()).ToArray(), mat);
    // a dark one is a raised collar, a colored one just a painted stripe
    static Mesh Band(float y, float z, float w, float h, float round, int mat, float len = .02f) { bool paint = mat == Tip || mat == Red; float up = paint ? .002f : .020f, l = paint ? len : MathF.Max(len, .07f), c = paint ? .001f : .014f; return Body(y, mat, round, (z - l / 2, w + .001f, h + .001f), (z - l / 2 + c, w + up, h + up), (z + l / 2 - c, w + up, h + up), (z + l / 2, w + .001f, h + .001f)); }
    static Mesh Barrel(V at, float len, float r, int brake = 1)
    {
        var m = new Mesh(); float e = len - (brake == 0 ? 0 : r * 6); m.Add(Lathe(at, V.UnitZ, 14, Gm, (0, r * 1.5f), (len * .25f, r * 1.45f), (len * .27f, r), (e, r)));
        if (brake > 0) { m.Add(Shell(new[] { Ring(at, r * 1.05f, at.Z + e, 14), Ring(at, r * 1.7f, at.Z + e + r, 14), Ring(at, r * 1.7f, at.Z + len, 14) }, r * .7f, Gm, Dk)); for (int i = 0; i < 3; i++) foreach (float k in new[] { -1f, 1f }) m.Add(Box(at + new V(k * r * 1.66f, 0, e + r * (1.9f + 1.4f * i)), new V(r * .16f, r * 1.4f, r * .6f), r * .03f, Dk)); }
        else m.Add(Lathe(at + V.UnitZ * (len - .004f), V.UnitZ, 14, Dk, (0, r * .7f), (.0046f, r * .7f))); return m;
    }
    // barrels round an axis; origin on that axis at the breech
    public static Mesh Rotary(int n, float ring, float r, float len)
    {
        var m = new Mesh(); for (int i = 0; i < n; i++) { float a = i * MathF.Tau / n; var c = new V(MathF.Cos(a) * ring, MathF.Sin(a) * ring, 0); m.Add(Shell(new[] { Ring(c, r, 0, 10), Ring(c, r, len, 10) }, r * .4f, Gm, Dk)); }
        foreach (float f in new[] { .03f, .45f, .92f }) m.Add(Lathe(V.UnitZ * len * f, V.UnitZ, 24, f > .9f ? St : Gm, (0, ring * .5f), (0, ring + r * 1.35f), (len * .035f, ring + r * 1.35f), (len * .035f, ring * .5f))); m.Add(Lathe(V.Zero, V.UnitZ, 10, St, (0, ring * .28f), (len * .93f, ring * .28f))); return m;
    }
    // flat fins round a body: root at radius R, swept back, tips cut parallel
    static Mesh Fins(int n, float R, float z, float span, float chord, float sweep, float tip, int mat, float thick = .006f, float turn = MathF.PI / 4)
    {
        var m = new Mesh(); for (int i = 0; i < n; i++) { V[] L(float x, float lead, float c, float t) => new[] { new V(x, -t / 2, lead - c), new V(x, -t / 2, lead - .012f), new V(x, 0, lead), new V(x, t / 2, lead - .012f), new V(x, t / 2, lead - c) }; m.Add(Turn(Solid(new[] { L(R * .8f, z, chord, thick), L(R + span, z - sweep, chord * tip, thick * .6f) }, mat), turn + i * MathF.Tau / n)); } return m;
    }
    // nose: 0 ogive, 1 glass dome, 2 blunt, 3 needle, 4 cone with a probe
    static Mesh Round(float L, float R, int nose, int skin, int head, int band, int n = 18)
    {
        var m = new Mesh(); var o = new V(0, 0, -L / 2); float N = nose switch { 0 => R * 4, 1 => R * 1.3f, 2 => R * .5f, 3 => R * 7, _ => R * 3 }, e = L - N;
        m.Add(Lathe(o, V.UnitZ, n, Bn, (.02f, 0), (.004f, R * .45f), (0, R * .66f), (.02f, R * .80f))); m.Add(Lathe(o, V.UnitZ, n, skin, (.012f, R * .78f), (.025f, R), (e, R)));
        foreach (float f in new[] { .22f, .62f }) m.Add(Lathe(o + V.UnitZ * (e * f), V.UnitZ, n, Gm, (0, R), (.001f, R + .0012f), (.007f, R + .0012f), (.008f, R))); m.Add(Lathe(o + V.UnitZ * (e * .80f), V.UnitZ, n, band, (0, R), (.0005f, R + .0010f), (.024f, R + .0010f), (.0245f, R)));
        (float z, float r)[] p = nose switch { 0 => new[] { (0f, 1f), (.25f, .95f), (.5f, .80f), (.75f, .53f), (.92f, .25f), (1f, 0f) }, 1 => new[] { (0f, 1f), (.05f, 1f), (.1f, .94f), (.45f, .82f), (.75f, .56f), (.93f, .28f), (1f, 0f) }, 2 => new[] { (0f, 1f), (.6f, .92f), (1f, .6f), (1f, 0f) }, 3 => new[] { (0f, 1f), (.2f, .93f), (.6f, .52f), (.9f, .16f), (1f, 0f) }, _ => new[] { (0f, 1f), (.55f, .30f), (.56f, .10f), (.97f, .10f), (1f, 0f) } };
        m.Add(Lathe(o + V.UnitZ * e, V.UnitZ, n, head, p.Select(q => (q.z * N, q.r * R)).ToArray())); if (nose == 1) m.Add(Lathe(o + V.UnitZ * e, V.UnitZ, n, Gm, (-.03f, R), (-.028f, R + .002f), (.004f, R + .002f), (.006f, R * .9f))); return m;
    }
    static Mesh Sum(params Mesh[] a) { var m = new Mesh(); foreach (var q in a) m.Add(q); return m; }
    static Mesh Holes(V[] loop, V facing, int mat, IEnumerable<V2> at, float r) { var p = Fan(loop, facing, mat); foreach (var h in at) p = Cut(p, new V(h.X, h.Y, loop[0].Z), -facing, Circle(r, 12), -.03f, .03f).rest; return p; }

    // ---- where missiles sit in their launchers, also read by the Unity build script through arsenal.txt
    public static V2[] Nineteen(float pitch, float y) { var o = new List<V2>(); foreach (var (row, n) in new[] { (2, 3), (1, 4), (0, 5), (-1, 4), (-2, 3) }) for (int i = 0; i < n; i++) o.Add(new V2((i - (n - 1) / 2f) * pitch, y + row * pitch * .866f)); return o.ToArray(); }
    public static readonly Dictionary<string, V[]> Seats = new()
    {
        ["a11"] = Nineteen(.066f, -.235f).Select(p => new V(p.X, p.Y, .10f)).ToArray(), ["a12"] = new[] { new V(0, -.215f, .10f) }, ["a13"] = new[] { new V(-.13f, -.200f, .05f), new V(.13f, -.200f, .05f) },
        ["a14"] = new[] { new V(-.105f, -.115f, .10f), new V(.105f, -.115f, .10f), new V(-.105f, -.265f, .10f), new V(.105f, -.265f, .10f) }, ["a15"] = new[] { new V(-.14f, -.195f, .05f), new V(.14f, -.195f, .05f) }, ["a16"] = new[] { new V(0, -.255f, .05f) },
        ["a17"] = new[] { new V(-.085f, -.170f, -.05f), new V(.085f, -.170f, -.05f) }, ["a18"] = new[] { new V(-.15f, -.185f, .05f), new V(.15f, -.185f, .05f) }, ["a19"] = new[] { new V(-.12f, -.190f, .10f), new V(.12f, -.190f, .10f) }, ["a20"] = new[] { new V(-.14f, -.200f, 0), new V(.14f, -.200f, 0) },
        ["a21"] = new[] { new V(-.125f, -.150f, .06f), new V(.125f, -.150f, .06f), new V(-.125f, -.330f, .06f), new V(.125f, -.330f, .06f) }, ["a22"] = new[] { new V(0, -.300f, .0f) }, ["a23"] = new[] { new V(0, -.280f, .0f) }, ["a24"] = new[] { new V(0, -.250f, .0f) },
        ["a26"] = new[] { new V(0, -.300f, 0) }, ["a27"] = new[] { new V(0, -.46f, 0) }, ["a29"] = new[] { new V(0, -.330f, 0) }, ["a31"] = new[] { new V(0, -.225f, 0) }
    };

    // ---- the launchers
    static Mesh G1() { var m = Beam(.62f); float y = -.205f; m.Add(Body(y, Pd, .13f, (-.78f, .05f, .05f), (-.74f, .15f, .15f), (-.60f, .23f, .23f), (-.40f, .25f, .25f), (.42f, .25f, .25f), (.50f, .235f, .235f), (.56f, .17f, .17f), (.565f, .12f, .12f))); foreach (float z in new[] { -.40f, .0f, .42f }) m.Add(Band(y, z, .25f, .25f, .13f, z == 0 ? Gm : Bl)); m.Add(Box(new V(.120f, y - .03f, .20f), new V(.03f, .06f, .16f), .006f, Dk)); m.Add(Box(new V(0, -.082f, 0), new V(.06f, .03f, .5f), .006f, Gm)); foreach (float k in new[] { -1f, 1f }) m.Add(Box(new V(k * .1255f, y, -.2f), new V(.004f, .10f, .22f), .001f, Gm)); return m; }
    static Mesh G2()
    {
        var m = Beam(.70f, .09f); float y = -.200f; m.Add(Body(y, Pd, .035f, (-.62f, .16f, .10f), (-.56f, .28f, .20f), (.28f, .28f, .20f), (.40f, .23f, .13f))); foreach (float z in new[] { -.36f, .18f }) m.Add(Band(y, z, .28f, .20f, .035f, Gm)); m.Add(Body(-.325f, Bk, .02f, (-.40f, .18f, .05f), (-.36f, .22f, .07f), (.02f, .22f, .07f), (.06f, .18f, .05f)));
        foreach (float k in new[] { -1f, 1f }) { var b = new V(k * .062f, y, .38f); m.Add(Shell(new[] { Ring(b, .026f, .38f, 14), Ring(b, .026f, .74f, 14) }, .004f, Gm, Dk)); for (int i = 0; i < 6; i++) foreach (float s in new[] { -1f, 1f }) m.Add(Box(b + new V(s * .0258f, 0, .05f + i * .052f), new V(.002f, .018f, .024f), .0004f, Dk)); m.Add(Barrel(b, .66f, .012f)); m.Add(Pipe(.012f, 8, Cu, new V(k * .13f, -.31f, -.10f), new V(k * .160f, -.27f, -.02f), new V(k * .135f, -.20f, .06f))); } return m;
    }
    static Mesh G3() { var m = Beam(.80f, .09f); float y = -.250f; m.Add(Body(y, Pd, .18f, (-1.10f, .04f, .04f), (-1.04f, .16f, .16f), (-.85f, .29f, .29f), (-.60f, .345f, .345f), (.50f, .345f, .345f), (.72f, .31f, .31f), (.86f, .21f, .21f), (.87f, .165f, .165f))); foreach (float z in new[] { -.60f, -.05f, .50f }) m.Add(Band(y, z, .345f, .345f, .18f, z > .4f ? Tip : Gm)); m.Add(Box(new V(0, -.085f, 0), new V(.10f, .05f, .74f), .008f, Pd)); foreach (float k in new[] { -1f, 1f }) { m.Add(Box(new V(k * .1705f, y, .22f), new V(.008f, .12f, .26f), .002f, Gm)); for (int i = 0; i < 4; i++) m.Add(Box(new V(k * .175f, y + .036f - i * .024f, .22f), new V(.006f, .008f, .20f), .001f, Dk)); } m.Add(Box(new V(.06f, y - .166f, .30f), new V(.06f, .02f, .14f), .004f, Dk)); return m; }
    static Mesh G4()
    {
        var m = Beam(.86f, .10f); float y = -.180f; m.Add(Body(y, Gm, .018f, (-.44f, .10f, .10f), (-.42f, .13f, .15f), (.14f, .13f, .15f), (.18f, .10f, .11f))); m.Add(Barrel(new V(0, y, .16f), 1.30f, .021f)); m.Add(Pipe(.013f, 10, St, new V(.035f, y - .055f, -.30f), new V(.035f, y - .055f, .52f))); m.Add(Lathe(new V(0, y, .50f), V.UnitZ, 18, Gm, (0, .024f), (.002f, .040f), (.05f, .040f), (.052f, .024f))); m.Add(Box(new V(.02f, y - .035f, .525f), new V(.05f, .06f, .030f), .005f, Gm));
        m.Add(Lathe(new V(.075f, y - .055f, -.28f), V.UnitX, 30, Bk, (0, .10f), (.004f, .155f), (.012f, .160f), (.115f, .160f), (.123f, .155f), (.127f, .05f))); for (int i = 0; i < 6; i++) { float a = i * MathF.Tau / 6; m.Add(Box(new V(.203f, y - .055f + MathF.Sin(a) * .095f, -.28f + MathF.Cos(a) * .095f), new V(.004f, .018f, .10f), .001f, Gm, 0, a)); } m.Add(Lathe(new V(-.065f, y, -.20f), -V.UnitX, 14, St, (0, .045f), (.10f, .045f), (.11f, .036f), (.12f, .010f))); foreach (float z in new[] { -.34f, .08f }) m.Add(Box(new V(0, -.092f, z), new V(.08f, .05f, .05f), .006f, Pd)); return m;
    }
    static Mesh G5()
    {
        var m = Beam(.66f, .11f); float y = -.225f; m.Add(Body(y, Pd, .05f, (-.52f, .18f, .18f), (-.48f, .27f, .27f), (.12f, .27f, .27f), (.18f, .20f, .20f))); m.Add(Shell(new[] { Ring(new V(0, y, 0), .070f, .16f, 26), Ring(new V(0, y, 0), .066f, .42f, 26), Ring(new V(0, y, 0), .066f, .66f, 26), Ring(new V(0, y, 0), .098f, .80f, 26), Ring(new V(0, y, 0), .100f, .84f, 26) }, .012f, Gm, Dk)); foreach (float z in new[] { .24f, .46f, .60f }) m.Add(Lathe(new V(0, y, z), V.UnitZ, 26, z > .5f ? Tip : St, (0, .060f), (.001f, .078f), (.022f, .078f), (.023f, .060f)));
        for (int i = 0; i < 4; i++) foreach (float k in new[] { -1f, 1f }) m.Add(Lathe(new V(k * .137f, y + .075f - i * .05f, -.42f), V.UnitZ, 14, Be, (0, .019f), (.004f, .021f), (.19f, .021f), (.196f, .016f), (.20f, .004f))); foreach (float k in new[] { -1f, 1f }) foreach (float z in new[] { -.40f, -.26f }) m.Add(Box(new V(k * .147f, y, z), new V(.030f, .215f, .014f), .003f, Gm)); return m;
    }
    static Mesh G6() { var m = Beam(.80f, .07f, .1f); float y = -.185f; m.Add(Body(y, Pd, .08f, (-1.05f, .02f, .05f), (-.80f, .10f, .13f), (-.40f, .17f, .17f), (.10f, .18f, .18f), (.40f, .13f, .13f), (.62f, .075f, .075f))); m.Add(Barrel(new V(0, y, .55f), 1.95f, .024f)); m.Add(Lathe(new V(0, y, .62f), V.UnitZ, 18, Gm, (0, .034f), (.0f, .044f), (.50f, .036f), (.505f, .025f))); for (int i = 0; i < 9; i++) m.Add(Lathe(new V(0, y, .68f + i * .045f), V.UnitZ, 18, Dk, (0, .040f), (.001f, .0455f), (.010f, .0452f), (.011f, .040f))); m.Add(Band(y, -.05f, .178f, .178f, .08f, Gm, .03f)); m.Add(Box(new V(0, -.098f, .02f), new V(.05f, .05f, .52f), .006f, Pd)); m.Add(Lathe(new V(.062f, -.095f, .20f), V.UnitZ, 14, Gm, (0, .018f), (.01f, .024f), (.17f, .024f), (.19f, .030f), (.22f, .030f))); m.Add(Lathe(new V(.062f, -.095f, .418f), V.UnitZ, 14, Op, (0, .027f), (.006f, .018f), (.008f, 0))); return m; }
    static Mesh G7()
    {
        var m = Beam(.74f, .12f); float y = -.215f; m.Add(Body(y, Pd, .03f, (-.56f, .26f, .16f), (-.52f, .32f, .22f), (.20f, .32f, .22f), (.26f, .26f, .16f))); foreach (float k in new[] { -1f, 1f }) { var b = new V(k * .085f, y, .24f); m.Add(Lathe(b, V.UnitZ, 18, Gm, (0, .048f), (.20f, .044f), (.21f, .030f), (.70f, .027f))); m.Add(Shell(new[] { Ring(b, .030f, .92f, 18), Ring(b, .058f, 1.08f, 18), Ring(b, .060f, 1.10f, 18) }, .008f, Gm, Dk)); m.Add(Lathe(b + V.UnitZ * .50f, V.UnitZ, 18, Tip, (0, .028f), (.001f, .032f), (.03f, .032f), (.031f, .028f))); for (int i = 0; i < 5; i++) m.Add(Lathe(b + V.UnitZ * (.04f + i * .03f), V.UnitZ, 18, Dk, (0, .044f), (.001f, .0495f), (.008f, .0495f), (.009f, .044f))); }
        m.Add(Lathe(new V(0, y - .13f, -.38f), V.UnitZ, 26, Bk, (0, .07f), (.01f, .10f), (.30f, .10f), (.31f, .07f))); foreach (float z in new[] { -.30f, -.15f }) m.Add(Lathe(new V(0, y - .13f, z), V.UnitZ, 26, Gm, (0, .10f), (.001f, .104f), (.018f, .104f), (.019f, .10f))); m.Add(Box(new V(0, -.34f + .09f, .22f), new V(.05f, .04f, .08f), .006f, Op)); return m;
    }
    public const float Slant = .70f; // forty degrees down
    static Mesh G8()
    {
        var m = Beam(.66f, .10f); m.Add(Body(-.150f, Pd, .05f, (-.50f, .10f, .06f), (-.40f, .22f, .15f), (.30f, .22f, .15f), (.48f, .08f, .06f))); foreach (float z in new[] { -.28f, .24f }) m.Add(Band(-.150f, z, .22f, .15f, .05f, Gm)); m.Add(Lathe(new V(-.13f, -.250f, 0), V.UnitX, 28, Gm, (0, .06f), (.01f, .10f), (.03f, .115f), (.23f, .115f), (.25f, .10f), (.26f, .06f)));
        var g = new Mesh(); g.Add(Box(new V(0, 0, -.02f), new V(.10f, .11f, .34f), .012f, Gm)); foreach (float k in new[] { -1f, 1f }) g.Add(Barrel(new V(k * .032f, 0, .14f), .52f, .016f)); g.Add(Box(new V(0, 0, .32f), new V(.12f, .05f, .03f), .005f, St)); var q = Q.CreateFromAxisAngle(V.UnitX, Slant); m.Add(g.Map(p => V.Transform(p, q) + new V(0, -.250f, 0))); return m;
    }
    static Mesh G9()
    {
        var m = Beam(1.10f, .10f, .15f); float y = -.205f; m.Add(Body(y, Bk, .02f, (-.72f, .16f, .14f), (-.66f, .22f, .20f), (-.10f, .22f, .20f), (-.02f, .17f, .16f))); m.Add(Band(y, -.55f, .22f, .20f, .02f, Gm)); m.Add(Band(y, -.20f, .22f, .20f, .02f, Gm)); foreach (float k in new[] { -1f, 1f }) { m.Add(Box(new V(0, y + k * .036f, .62f), new V(.060f, .030f, 1.36f), .004f, Cu)); m.Add(Box(new V(0, y + k * .056f, .62f), new V(.080f, .012f, 1.36f), .003f, Gm)); for (int i = 0; i < 6; i++) m.Add(Box(new V(k * .112f, y, -.50f + i * .055f), new V(.012f, .14f, .034f), .003f, Dk)); }
        for (int i = 0; i < 9; i++) foreach (float k in new[] { -1f, 1f }) m.Add(Box(new V(k * .044f, y, .06f + i * .145f), new V(.016f, .13f, .036f), .003f, i % 2 == 0 ? Gm : Bl)); foreach (float k in new[] { -1f, 1f }) m.Add(Pipe(.010f, 8, Wr, new V(k * .06f, y + .08f, -.12f), new V(k * .07f, y + .10f, .10f), new V(k * .045f, y + .062f, .22f))); m.Add(Box(new V(0, y, 1.29f), new V(.10f, .135f, .03f), .005f, Tip)); m.Add(Box(new V(0, y, 1.3055f), new V(.05f, .038f, .002f), .0005f, Dk)); return m;
    }
    static Mesh G10()
    {
        var m = Beam(.76f, .16f); float y = -.215f; foreach (float k in new[] { -1f, 1f }) { m.Add(Lathe(new V(k * .098f, y, -.62f), V.UnitZ, 24, Gn, (0, .01f), (.012f, .055f), (.045f, .085f), (.09f, .092f), (.70f, .092f), (.745f, .085f), (.778f, .055f), (.79f, .01f))); foreach (float z in new[] { -.42f, -.05f }) m.Add(Lathe(new V(k * .098f, y, z), V.UnitZ, 24, Gm, (0, .092f), (.001f, .096f), (.024f, .096f), (.025f, .092f))); m.Add(Pipe(.011f, 8, St, new V(k * .098f, y, .16f), new V(k * .090f, y, .25f), new V(k * .03f, y, .30f), new V(k * .02f, y, .38f))); }
        m.Add(Lathe(new V(0, y, .34f), V.UnitZ, 20, Gm, (0, .03f), (.01f, .045f), (.14f, .045f), (.16f, .030f), (.52f, .026f))); m.Add(Shell(new[] { Ring(new V(0, y, 0), .034f, .82f, 20), Ring(new V(0, y, 0), .052f, .96f, 20) }, .006f, Bn, Dk)); m.Add(Pipe(.006f, 8, Cu, new V(.03f, y - .045f, .42f), new V(.045f, y - .055f, .80f), new V(.03f, y - .05f, .95f))); m.Add(Lathe(new V(.028f, y - .046f, .95f), V.UnitZ, 10, Tip, (0, .010f), (.03f, .012f), (.032f, .004f))); foreach (float z in new[] { -.40f, -.03f }) m.Add(Box(new V(0, -.105f, z), new V(.24f, .04f, .03f), .005f, Gm)); m.Add(Box(new V(0, y + .095f, .30f), new V(.09f, .06f, .10f), .008f, Bk)); return m;
    }
    static Mesh L11()
    {
        var m = Beam(.70f); var s = Seats["a11"]; float y = -.235f; V[] O(float z, float r) => Poly(Circle(r, 6), .022f, 1).Select(p => new V(p.X, p.Y + y, z)).ToArray();
        m.Add(Shell(new[] { O(-.66f, .166f), O(-.60f, .182f), O(.36f, .182f), O(.42f, .200f), O(.64f, .200f), O(.67f, .190f) }, .005f, Bk, Dk)); foreach (float z in new[] { -.46f, .05f }) m.Add(Solid(new[] { O(z - .035f, .183f), O(z - .022f, .191f), O(z + .022f, .191f), O(z + .035f, .183f) }, Gm)); m.Add(Solid(new[] { O(.462f, .2008f), O(.463f, .2018f), O(.482f, .2018f), O(.483f, .2008f) }, Tip));
        foreach (var (z, f) in new[] { (.645f, 1f), (-.61f, -1f) }) m.Add(Holes(O(z, f > 0 ? .194f : .176f), V.UnitZ * f, Gm, s.Select(p => new V2(p.X, p.Y)), .0275f)); foreach (var p in s) m.Add(Shell(new[] { Ring(p with { Z = 0 }, .0285f, -.61f, 12), Ring(p with { Z = 0 }, .0285f, .652f, 12) }, .0015f, St, Dk)); return m;
    }
    static Mesh Rail(float len, float x, float y, float z = 0) { var m = new Mesh(); m.Add(Box(new V(x, y, z), new V(.034f, .034f, len), .005f, Pd)); m.Add(Box(new V(x, y - .020f, z), new V(.050f, .008f, len), .002f, Gm)); m.Add(Box(new V(x, y, z + len / 2 + .006f), new V(.028f, .028f, .014f), .004f, Rb)); return m; }
    static Mesh Twin(float x, float len, float railY, float z = 0) { var m = Beam(.72f); foreach (float a in new[] { -.20f, .20f }) m.Add(Box(new V(0, -.074f, a), new V(2 * x + .05f, .028f, .07f), .006f, Gm)); foreach (float k in new[] { -1f, 1f }) m.Add(Rail(len, k * x, railY, z)); return m; }
    static Mesh L12() { var m = Beam(1.10f); m.Add(Rail(1.3f, 0, -.078f, .05f)); foreach (float z in new[] { -.30f, .40f }) foreach (float k in new[] { -1f, 1f }) m.Add(Pipe(.010f, 8, St, new V(k * .03f, -.07f, z), new V(k * .09f, -.085f, z), new V(k * .112f, -.15f, z))); return m; }
    static Mesh L14() { var m = Beam(.72f); m.Add(Box(new V(0, -.190f, .05f), new V(.060f, .24f, .52f), .010f, Pd)); m.Add(Box(new V(0, -.190f, .05f), new V(.066f, .20f, .10f), .006f, Gm)); foreach (float k in new[] { -1f, 1f }) foreach (float y in new[] { -.115f, -.265f }) { m.Add(Box(new V(k * .046f, y, .05f), new V(.040f, .030f, .62f), .005f, Gm)); m.Add(Box(new V(k * .067f, y, .05f), new V(.006f, .040f, .62f), .002f, St)); } m.Add(Lathe(new V(0, -.19f, .31f), V.UnitZ, 14, Gm, (0, .028f), (.05f, .024f), (.075f, .008f))); return m; }
    static Mesh L17() { var m = Beam(.70f); foreach (float k in new[] { -1f, 1f }) { m.Add(Tube(new V(k * .085f, -.170f, 0), .074f, .004f, -.86f, .72f, Pd, 24)); m.Add(Lathe(new V(k * .085f, -.170f, .70f), V.UnitZ, 24, Pd, (0, .074f), (.10f, .062f), (.17f, .034f), (.19f, .004f))); foreach (float z in new[] { -.82f, -.35f, .35f }) m.Add(Lathe(new V(k * .085f, -.170f, z), V.UnitZ, 24, z < -.8f ? Tip : Gm, (0, .073f), (.001f, .078f), (.018f, .078f), (.019f, .073f))); } m.Add(Box(new V(0, -.095f, 0), new V(.13f, .04f, .60f), .008f, Pd)); return m; }
    static Mesh L21() { var m = Beam(.72f); m.Add(Box(new V(0, -.20f, 0), new V(.070f, .27f, .66f), .012f, Pd)); foreach (float k in new[] { -1f, 1f }) foreach (float y in new[] { -.150f, -.330f }) foreach (float z in new[] { -.16f, .22f }) { m.Add(Box(new V(k * .052f, y, z), new V(.05f, .04f, .05f), .006f, Gm)); } m.Add(Box(new V(0, -.20f, .335f), new V(.05f, .22f, .02f), .004f, Gm)); return m; }
    // a bomb foot: two blocks that reach down to the back of what hangs there
    static Mesh L23(float low, float apart = .30f) { var m = Beam(.80f, .10f); foreach (float z in new[] { -apart, apart }) m.Add(Body((-.072f - low) / 2, Gm, .01f, (z - .06f, .10f, low - .078f), (z - .035f, .15f, low - .072f), (z + .035f, .15f, low - .072f), (z + .06f, .10f, low - .078f))); return m; }

    // ---- what they fire
    static Mesh M11() => Sum(Round(1.02f, .0235f, 0, Pd, Gn, Tip, 12), Fins(4, .0235f, -.42f, .003f, .085f, .005f, 1, St, .002f));
    static Mesh M12() => Sum(Round(2.70f, .118f, 0, Pd, Gm, Tip, 24), Fins(4, .118f, -.98f, .17f, .30f, .14f, .7f, Gm, .010f));
    static Mesh M13() { var m = Round(1.75f, .080f, 2, Pd, Tip, Wr, 20); m.Add(Fins(4, .080f, -.66f, .10f, .20f, .09f, .65f, Gm)); for (int i = 0; i < 4; i++) m.Add(Turn(Box(new V(.0805f, 0, .42f), new V(.004f, .010f, .56f), .001f, Dk), i * MathF.PI / 2)); return m; }
    static Mesh M14() => Sum(Round(1.30f, .036f, 1, Bk, Op, Tip, 16), Fins(4, .036f, .46f, .035f, .07f, .05f, .4f, Gm, .004f), Fins(4, .036f, -.52f, .05f, .12f, .05f, .7f, Gm, .004f));
    static Mesh M15() => Sum(Round(1.70f, .075f, 0, Bk, Gm, Tip, 20), Fins(4, .075f, .16f, .085f, .30f, .22f, .15f, Bk), Fins(4, .075f, -.68f, .075f, .13f, .05f, .7f, Gm));
    static Mesh M16()
    {
        var m = new Mesh(); m.Add(Body(0, Pd, .06f, (-.95f, .13f, .11f), (-.90f, .19f, .16f), (.55f, .22f, .19f), (.80f, .17f, .15f), (.97f, .07f, .06f), (1.0f, .02f, .02f))); m.Add(Body(-.115f, Gm, .02f, (-.45f, .07f, .02f), (-.20f, .11f, .06f), (.02f, .12f, .07f), (.021f, .10f, .05f))); m.Add(Box(new V(0, -.117f, .0235f), new V(.09f, .042f, .003f), .001f, Dk)); m.Add(Lathe(new V(0, 0, -.945f), -V.UnitZ, 16, Bn, (0, .05f), (.05f, .042f), (.05f, .034f), (.02f, .03f), (.02f, 0)));
        m.Add(Box(new V(0, .100f, .02f), new V(.075f, .012f, .86f), .003f, Gm)); foreach (float k in new[] { -1f, 1f }) m.Add(Box(new V(k * .014f, .109f, .02f), new V(.052f, .007f, .80f), .002f, Bl)); m.Add(Fins(4, .085f, -.72f, .11f, .16f, .08f, .6f, Gm)); m.Add(Lathe(new V(0, -.055f, .84f), new V(0, -.8f, .6f), 16, Op, (0, .034f), (.03f, .030f), (.045f, .014f), (.048f, 0))); m.Add(Band(0, .40f, .216f, .186f, .06f, Tip)); return m;
    }
    static Mesh M17() => Sum(Round(1.24f, .058f, 1, Pd, Op, Red, 18), Fins(4, .058f, .38f, .006f, .10f, .02f, .8f, Gm, .004f), Fins(4, .058f, -.46f, .008f, .15f, .02f, .8f, Gm, .004f)); 
    static Mesh M18() => Sum(Round(2.10f, .072f, 0, Wh, Gm, Red, 20), Fins(4, .072f, .30f, .02f, .80f, .10f, .85f, Wh, .005f), Fins(4, .072f, -.86f, .115f, .16f, .10f, .55f, Gm));
    static Mesh M19() => Sum(Round(1.80f, .076f, 3, Bk, St, Tip, 20), Fins(4, .076f, -.66f, .070f, .20f, .10f, .7f, Gm), Lathe(new V(0, 0, .16f), V.UnitZ, 20, St, (0, .076f), (.002f, .080f), (.10f, .080f), (.102f, .076f)));
    static Mesh M20()
    {
        var m = new Mesh(); m.Add(Body(0, Pd, .04f, (-.62f, .06f, .06f), (-.56f, .11f, .10f), (.42f, .12f, .11f), (.56f, .10f, .09f), (.60f, .05f, .05f))); m.Add(Lathe(new V(0, -.030f, .50f), new V(0, -.5f, .86f), 16, Op, (0, .040f), (.06f, .036f), (.08f, .018f), (.084f, 0))); foreach (var (z, y) in new[] { (.28f, .058f), (-.36f, -.050f) }) foreach (float k in new[] { -1f, 1f }) m.Add(Box(new V(k * .012f, y, z - .16f), new V(.058f, .008f, .46f), .002f, Bl)); m.Add(Lathe(new V(0, 0, -.62f), -V.UnitZ, 12, Gm, (0, .026f), (.03f, .024f), (.05f, .008f))); foreach (float k in new[] { -1f, 1f }) m.Add(Box(new V(k * .025f, 0, -.655f), new V(.035f, .012f, .012f), .002f, Bl, 0, 0, .3f)); m.Add(Band(0, .16f, .117f, .107f, .04f, Tip)); return m;
    }
    // spread wings for the flying one
    static Mesh M20W() { var m = new Mesh(); foreach (var (z, y, s) in new[] { (.24f, .062f, .62f), (-.40f, -.054f, .56f) }) m.Add(Box(new V(0, y, z), new V(2 * s, .008f, .075f), .002f, Bl)); foreach (float k in new[] { -1f, 1f }) m.Add(Box(new V(k * .55f, -.004f, -.40f), new V(.006f, .10f, .06f), .001f, Bl)); return m; }
    static Mesh M21() { var m = Round(1.05f, .072f, 0, Pd, Bk, Tip, 18); m.Add(Box(new V(0, .076f, .02f), new V(.045f, .012f, .52f), .003f, Bl)); m.Add(Fins(4, .072f, -.36f, .045f, .12f, .04f, .7f, Gm)); return m; }
    static Mesh M22() { var m = Lathe(new V(0, 0, -.80f), V.UnitZ, 28, Pd, (0, .11f), (.05f, .17f), (.12f, .185f), (1.16f, .185f), (1.36f, .165f), (1.50f, .10f), (1.53f, 0)); foreach (float z in new[] { -.55f, .28f }) m.Add(Lathe(new V(0, 0, z), V.UnitZ, 28, Gm, (0, .185f), (.001f, .190f), (.03f, .190f), (.031f, .185f))); m.Add(Lathe(new V(0, 0, .12f), V.UnitZ, 28, Red, (0, .185f), (.001f, .187f), (.05f, .187f), (.051f, .185f))); m.Add(Lathe(new V(0, 0, .73f), V.UnitZ, 14, St, (0, .030f), (.10f, .026f), (.36f, .016f), (.38f, .03f), (.40f, 0))); m.Add(Fins(4, .12f, -.52f, .12f, .27f, .06f, .9f, Gm, .008f)); return m; }
    static Mesh M23()
    {
        var m = Body(0, Pd, .06f, (-.95f, .14f, .12f), (-.80f, .32f, .24f), (.70f, .32f, .24f), (.90f, .20f, .15f), (.97f, .06f, .05f)); for (int i = 0; i < 9; i++) foreach (float k in new[] { -1f, 1f }) { m.Add(Lathe(new V(k * .164f, -.02f, -.66f + i * .155f), new V(-k, 0, 0), 14, Gm, (0, .052f), (.002f, .058f), (.02f, .058f))); m.Add(Lathe(new V(k * .1655f, -.02f, -.66f + i * .155f), new V(-k, 0, 0), 14, i % 2 == 0 ? Tip : Dk, (0, .044f), (.02f, .044f))); } foreach (float z in new[] { -.78f, .68f }) m.Add(Band(0, z, .32f, .24f, .06f, Gm)); m.Add(Fins(4, .10f, -.70f, .14f, .20f, .06f, .8f, Gm)); return m;
    }
    static Mesh M24() { var m = Lathe(new V(0, 0, -.85f), V.UnitZ, 26, Pd, (0, .08f), (.05f, .135f), (1.30f, .135f), (1.52f, .10f), (1.66f, .035f), (1.70f, 0)); for (int i = 0; i < 6; i++) m.Add(Turn(Box(new V(.1355f, 0, -.10f), new V(.006f, .012f, 1.02f), .002f, Gm), i * MathF.Tau / 6)); foreach (float z in new[] { -.60f, .38f }) m.Add(Lathe(new V(0, 0, z), V.UnitZ, 26, Tip, (0, .135f), (.001f, .1375f), (.03f, .1375f), (.031f, .135f))); m.Add(Fins(4, .11f, -.56f, .12f, .24f, .05f, .9f, Gm)); return m; }
    static Mesh Puck() { var m = Lathe(new V(0, -.05f, 0), V.UnitY, 20, Gr, (0, .05f), (.01f, .064f), (.075f, .064f), (.09f, .055f), (.10f, .02f)); m.Add(Lathe(new V(0, -.052f, 0), V.UnitY, 20, Cu, (0, .046f), (.004f, .046f))); m.Add(Lathe(new V(.045f, .045f, 0), V.UnitY, 10, Op, (0, .012f), (.02f, .012f), (.026f, .004f))); return m; }
    static Mesh Bomblet() => Sum(Lathe(new V(0, 0, -.07f), V.UnitZ, 12, Gr, (0, .012f), (.01f, .026f), (.09f, .026f), (.13f, .014f), (.14f, 0)), Fins(4, .02f, -.03f, .02f, .035f, .01f, .8f, Tip, .003f));
    // ---- the odd ones
    static Mesh S25() { var m = Beam(.60f, .12f); float y = -.245f; m.Add(Lathe(new V(0, -.075f, 0), -V.UnitY, 24, Gm, (0, .10f), (.02f, .11f), (.05f, .07f))); m.Add(Lathe(new V(0, y - .10f, 0), V.UnitY, 28, Lit, (0, .002f), (.013f, .050f), (.05f, .087f), (.10f, .10f), (.15f, .087f), (.187f, .050f), (.20f, .002f))); for (int i = 0; i < 3; i++) { float a = i * MathF.PI / 3; var pts = Enumerable.Range(0, 24).Select(j => { float b = j * MathF.Tau / 24; var p = new V(MathF.Cos(b) * .135f, MathF.Sin(b) * .135f, 0); return V.Transform(p, Q.CreateFromYawPitchRoll(a, 0, 0)) + new V(0, y, 0); }).ToArray(); for (int j = 0; j < 24; j++) m.Add(Lathe(pts[j], pts[(j + 1) % 24] - pts[j], 8, Cu, (-.002f, .009f), (.0375f, .009f))); } m.Add(Lathe(new V(0, y, 0), V.UnitY, 30, Gm, (-.016f, .130f), (-.014f, .152f), (.014f, .152f), (.016f, .130f))); for (int i = 0; i < 12; i++) { float a = i * MathF.Tau / 12; m.Add(Box(new V(MathF.Cos(a) * .154f, y, MathF.Sin(a) * .154f), new V(.012f, .016f, .012f), .002f, i % 2 == 0 ? Tip : Op, -a)); } return m; }
    static Mesh M26() { var m = Lathe(new V(0, 0, -.16f), V.UnitZ, 28, Dk, (0, .002f), (.02f, .08f), (.08f, .139f), (.16f, .16f), (.24f, .139f), (.30f, .08f), (.32f, .002f)); for (int i = 0; i < 3; i++) m.Add(Turn(Pipe(.016f, 8, Gm, new V(0, .02f, .42f), new V(0, .11f, .34f), new V(0, .195f, .12f), new V(0, .195f, -.12f), new V(0, .11f, -.36f), new V(0, .03f, -.52f)), i * MathF.Tau / 3)); m.Add(Lathe(new V(0, 0, .38f), V.UnitZ, 16, Tip, (0, .05f), (.03f, .055f), (.10f, .03f), (.13f, 0))); m.Add(Lathe(new V(0, 0, -.60f), V.UnitZ, 18, Gm, (0, .03f), (.02f, .06f), (.16f, .065f), (.20f, .03f))); m.Add(Fins(3, .05f, -.42f, .14f, .18f, .08f, .7f, Gm, .008f, MathF.PI / 6)); return m; }
    // a Holstein: white with black patches, pink nose
    public static Mesh Cow()
    {
        int W = Wh, B = Dk, Pk = K(C.Tank) , N = Cu; var m = new Mesh(); var body = Loft(new[] { (-.82f, .20f, .26f, .04f), (-.78f, .44f, .52f, .02f), (-.50f, .56f, .66f, 0f), (0f, .62f, .74f, -.03f), (.45f, .56f, .68f, 0f), (.72f, .40f, .50f, .06f), (.80f, .22f, .30f, .10f) }.Select(q => Rect(q.Item2, q.Item3, MathF.Min(q.Item2, q.Item3) * .42f, 4).Select(p => new V(p.X, p.Y + q.Item4, q.Item1)).ToArray()).ToArray(), W);
        foreach (var (at, o) in new[] { (new V(.4f, .12f, .30f), Rect(.44f, .34f, .13f)), (new V(.4f, .02f, -.42f), Rect(.34f, .42f, .13f)), (new V(-.4f, .10f, .02f), Rect(.52f, .36f, .15f)), (new V(-.4f, .08f, -.60f), Rect(.24f, .30f, .1f)) }) { var (rest, patch) = Cut(body, at, new V(-MathF.Sign(at.X), 0, 0), o, -.3f, .39f, .4f); body = rest; body.Add(patch, B); } m.Add(body);
        m.Add(Loft(new[] { (.66f, .24f, .40f, .14f), (.88f, .20f, .30f, .32f), (1.00f, .20f, .26f, .42f) }.Select(q => Rect(q.Item2, q.Item3, q.Item2 * .4f, 3).Select(p => new V(p.X, p.Y + q.Item4, q.Item1)).ToArray()).ToArray(), B)); m.Add(Loft(new[] { (.92f, .16f, .20f, .47f), (.98f, .25f, .27f, .46f), (1.12f, .24f, .25f, .43f), (1.30f, .16f, .17f, .35f), (1.32f, .15f, .16f, .345f) }.Select(q => Rect(q.Item2, q.Item3, q.Item2 * .38f, 3).Select(p => new V(p.X, p.Y + q.Item4, q.Item1)).ToArray()).ToArray(), W)); m.Add(Loft(new[] { (1.318f, .155f, .165f, .345f), (1.39f, .18f, .16f, .32f), (1.42f, .15f, .12f, .315f) }.Select(q => Rect(q.Item2, q.Item3, q.Item3 * .4f, 3).Select(p => new V(p.X, p.Y + q.Item4, q.Item1)).ToArray()).ToArray(), N));
        foreach (float k in new[] { -1f, 1f }) { m.Add(Box(new V(k * .20f, .52f, .99f), new V(.18f, .035f, .09f), .015f, B, 0, 0, k * -.25f)); m.Add(Pipe(.020f, 8, Be, new V(k * .08f, .57f, 1.0f), new V(k * .15f, .63f, 1.0f), new V(k * .16f, .71f, 1.02f))); m.Add(Lathe(new V(k * .118f, .49f, 1.13f), new V(k, .1f, .3f), 10, Dk, (0, .024f), (.012f, .018f), (.016f, 0))); m.Add(Lathe(new V(k * .045f, .33f, 1.416f), V.UnitZ, 8, Dk, (0, .018f), (.006f, .014f)));
            foreach (var (z, b) in new[] { (.50f, false), (-.62f, true) }) { m.Add(Lathe(new V(k * .19f, -.12f, z), -V.UnitY, 12, b ? B : W, (0, .12f), (.22f, .085f), (.38f, .055f), (.62f, .050f), (.70f, .062f))); m.Add(Lathe(new V(k * .19f, -.82f, z), -V.UnitY, 12, Dk, (0, .062f), (.01f, .068f), (.09f, .075f))); } }
        m.Add(Lathe(new V(0, -.33f, -.42f), -V.UnitY, 14, N, (0, .15f), (.06f, .13f), (.12f, .06f), (.125f, 0))); m.Add(Pipe(.016f, 8, W, new V(0, .22f, -.80f), new V(0, .16f, -.95f), new V(.02f, -.30f, -.98f))); m.Add(Lathe(new V(.02f, -.28f, -.98f), -V.UnitY, 10, B, (0, .016f), (.05f, .045f), (.16f, .012f))); m.Add(Lathe(new V(0, .12f, .80f), new V(0, -1, .55f), 12, Tip, (0, .02f), (.02f, .05f), (.09f, .075f), (.092f, 0))); return m.Map(p => p * .72f);
    }
    static Mesh L27() { var m = Beam(.60f, .10f); foreach (float z in new[] { -.24f, .24f }) { m.Add(Box(new V(0, -.082f, z), new V(.38f, .03f, .05f), .006f, Gm)); foreach (float k in new[] { -1f, 1f }) m.Add(Pipe(.008f, 6, Tip, new V(k * .175f, -.09f, z), new V(k * .178f, -.37f, z))); } return m; }
    // The C.O.W., after the owner's picture: the biggest bomb there is, with long wings at the sides, four lattice fins behind and the glowing collar that carries her weight. Two meters long here; the plugin makes her grow.
    static Mesh M31()
    {
        const float R = .155f; const int n = 40; var m = Lathe(new V(0, 0, -1f), V.UnitZ, n, Pd, (.20f, .100f), (.34f, .148f), (.38f, R), (1.62f, R)); m.Add(Lathe(new V(0, 0, .62f), V.UnitZ, n, Pd, (0, R), (.05f, .150f), (.30f, .062f)));
        m.Add(Lathe(new V(0, 0, .915f), V.UnitZ, 24, Gm, (0, .058f), (.004f, .066f), (.030f, .060f), (.050f, .022f), (.051f, 0))); foreach (float k in new[] { -1f, 1f }) m.Add(Lathe(new V(k * .012f, 0, .95f), V.UnitZ, 8, St, (0, .006f), (.09f, .005f), (.092f, .002f)));
        m.Add(Lathe(new V(0, 0, -.995f), V.UnitZ, n, Gm, (.03f, 0), (0, .060f), (.004f, .092f), (.20f, .104f), (.204f, .098f))); m.Add(Lathe(new V(0, 0, .600f), V.UnitZ, n, Tip, (0, R), (.0005f, R + .001f), (.018f, R + .001f), (.0185f, R)));
        foreach (float z in new[] { -.60f, .12f }) m.Add(Lathe(new V(0, 0, z), V.UnitZ, n, Gm, (0, R - .002f), (.004f, R + .007f), (.040f, R + .007f), (.044f, R - .002f))); m.Add(Lathe(new V(0, 0, .135f), V.UnitZ, n, Lit, (0, R + .006f), (.001f, R + .0085f), (.013f, R + .0085f), (.014f, R + .006f)));
        foreach (float k in new[] { -1f, 1f }) { V[] O(float x, float back, float front, float t) => new[] { new V(k * x, -t, back), new V(k * x, -t, front - .03f), new V(k * x, 0, front), new V(k * x, t, front - .03f), new V(k * x, t, back) }; m.Add(Solid(new[] { O(R - .010f, -.70f, .06f, .010f), O(R + .115f, -.70f, -.38f, .005f) }, Gm)); m.Add(Box(new V(k * (R - .002f), 0, -.30f), new V(.018f, .034f, .80f), .004f, St)); }
        foreach (float a in new[] { .55f, 1.0f, 2.14f, 2.59f, -.55f, -1.0f, -2.14f, -2.59f }) m.Add(Box(new V(MathF.Cos(a) * R, MathF.Sin(a) * R, -.02f), new V(.012f, .010f, .95f), .002f, Pd, 0, 0, a));
        for (int i = 0; i < 4; i++) { var f = Box(new V(.108f, 0, 0), new V(.030f, .026f, .050f), .004f, St); foreach (float y in new[] { -.062f, .062f }) f.Add(Box(new V(.220f, y, 0), new V(.200f, .006f, .036f), .001f, Gm)); foreach (float x in new[] { .121f, .319f }) f.Add(Box(new V(x, 0, 0), new V(.006f, .128f, .036f), .001f, Gm)); foreach (float y in new[] { -.031f, 0, .031f }) f.Add(Box(new V(.220f, y, 0), new V(.196f, .003f, .030f), 0, Bl)); for (int j = 1; j < 6; j++) f.Add(Box(new V(.121f + j * .033f, 0, 0), new V(.003f, .122f, .030f), 0, Bl)); m.Add(At(Turn(f, MathF.PI / 4 + i * MathF.PI / 2), new V(0, 0, -.90f))); }
        return m;
    }
    static Mesh S31() { var m = Beam(.60f, .12f); foreach (float z in new[] { -.17f, .17f }) { m.Add(Lathe(new V(0, -.070f, z), -V.UnitY, 24, Gm, (0, .055f), (.016f, .060f), (.034f, .050f))); m.Add(Lathe(new V(0, -.100f, z), -V.UnitY, 24, Lit, (0, .040f), (.006f, .040f), (.007f, .002f))); } return m; }
    static Mesh M29() { var m = new Mesh(); const int rows = 13; const float R = .24f; for (int r = 0; r < rows; r++) { float a0 = MathF.PI * r / rows, a1 = MathF.PI * (r + 1) / rows, mid = (a0 + a1) / 2; int n = Math.Max(5, (int)(26 * MathF.Sin(mid))); for (int i = 0; i < n; i++) { float b = (i + .5f) * MathF.Tau / n; var d = new V(MathF.Sin(mid) * MathF.Cos(b), MathF.Cos(mid), MathF.Sin(mid) * MathF.Sin(b)); float w = 2 * R * MathF.Sin(mid) * MathF.Tan(MathF.PI / n) * .93f; m.Add(Box(d * R, new V(w, R * MathF.PI / rows * .93f, .008f), .001f, (i * 7 + r * 3) % 5 == 0 ? Op : St, MathF.Atan2(d.X, d.Z), -MathF.Asin(d.Y))); } } m.Add(Lathe(new V(0, -R + .004f, 0), V.UnitY, 20, Dk, (0, .02f), (.06f, .15f), (R - .004f, R - .008f), (2 * R - .07f, .15f), (2 * R - .008f, .02f))); m.Add(Lathe(new V(0, R - .02f, 0), V.UnitY, 14, Gm, (0, .06f), (.03f, .06f), (.034f, .02f), (.06f, .02f))); return m; }
    static Mesh S30() { var m = Beam(.66f, .12f); m.Add(Body(-.150f, Wh, .03f, (-.50f, .20f, .10f), (-.46f, .26f, .15f), (.26f, .26f, .15f), (.36f, .16f, .10f))); foreach (float z in new[] { -.36f, .16f }) m.Add(Band(-.150f, z, .26f, .15f, .03f, Gm)); m.Add(Lathe(new V(0, -.22f, .12f), -V.UnitY, 16, Gm, (0, .05f), (.05f, .045f), (.07f, .02f), (.10f, .018f))); var ax = V.Normalize(new V(0, -.45f, .9f)); var c = new V(0, -.330f, .14f); m.Add(Shell(new[] { (.0f, .03f), (.012f, .09f), (.035f, .145f), (.070f, .185f) }.Select(q => { var r = V.Normalize(V.Cross(ax, V.UnitX)); var u = V.UnitX; return Circle(q.Item2, 28).Select(p => c + ax * q.Item1 + u * p.X + r * p.Y).ToArray(); }).ToList(), .005f, Wh, St)); m.Add(Lathe(c, ax, 10, St, (0, .008f), (.15f, .008f))); m.Add(Lathe(c + ax * .15f, ax, 14, Red, (0, .02f), (.02f, .026f), (.04f, .012f), (.042f, 0))); foreach (float k in new[] { -1f, 1f }) m.Add(Box(new V(k * .26f, -.15f, -.10f), new V(.24f, .008f, .44f), .002f, K(C.Panel))); return m; }

    public static IEnumerable<(string, V, Mesh)> Pieces()
    {
        (string, Mesh)[] a = { ("a1", G1()), ("a2", G2()), ("a3", G3()), ("a4", G4()), ("a5", G5()), ("a6", G6()), ("a7", G7()), ("a8", G8()), ("a9", G9()), ("a10", G10()), ("a11", L11()), ("a12", L12()), ("a13", Twin(.13f, 1.0f, -.099f)), ("a14", L14()), ("a15", Twin(.14f, 1.0f, -.099f)), ("a16", L23(.153f)), ("a17", L17()), ("a18", Twin(.15f, 1.3f, -.092f)), ("a19", Twin(.12f, 1.1f, -.093f)), ("a20", Twin(.14f, .8f, -.112f)), ("a21", L21()), ("a22", L23(.118f, .25f)), ("a23", L23(.164f)), ("a24", L23(.120f)), ("a25", S25()), ("a26", L23(.118f, .09f)), ("a27", L27()), ("a29", L23(.095f, .08f)), ("a30", S30()), ("a31", S31()),
            ("a1spin", Rotary(6, .036f, .0085f, .62f)), ("a3spin", Rotary(6, .058f, .0150f, .80f)), ("a11m", M11()), ("a12m", M12()), ("a13m", M13()), ("a14m", M14()), ("a15m", M15()), ("a16m", M16()), ("a17m", M17()), ("a18m", M18()), ("a19m", M19()), ("a20m", M20()), ("a20wings", M20W()), ("a21m", M21()), ("a22m", M22()), ("a23m", M23()), ("a24m", M24()), ("a24puck", Puck()), ("a23let", Bomblet()), ("a26m", M26()), ("a27m", Cow().Map(q => q * .74f)), ("a29m", M29()), ("a31m", M31()) };
        foreach (var (n, m) in a) yield return (n, V.Zero, m);
    }
    public static readonly V Spin1 = new(0, -.205f, .50f), Spin3 = new(0, -.250f, .78f);
    public static Mesh Fitted(string key, Dictionary<string, Mesh> p)
    {
        var m = Sum(p[key]); if (key == "a1") m.Add(At(p["a1spin"], Spin1)); if (key == "a3") m.Add(At(p["a3spin"], Spin3)); if (Seats.TryGetValue(key, out var s)) foreach (var c in s) m.Add(At(key == "a17" ? p[key + "m"].Map(q => new V(-q.X, q.Y, -q.Z)) : p[key + "m"], c)); return m;
    }
    // all thirty in rows, for a look
    public static Mesh Show() { var p = Pieces().ToDictionary(q => q.Item1, q => q.Item3); var m = new Mesh(); for (int i = 0; i < 31; i++) if (i != 27) m.Add(At(Fitted("a" + (i + 1), p), new V((i % 10) * -1.1f, 0, -(i / 10) * 3.6f))); foreach (var (k, v) in p) Console.WriteLine($"{k} {v.Tris}"); return m; }

    // One picture for the weapon panel per weapon: its side view as a line drawing, nose to the left like the game's own. Edges are where the shape ends, the material changes or the surface folds.
    static byte[] Drawing(Mesh m, bool tall = false)
    {
        const int W = 512, H = 256, S = 2; int w = W * S, h = H * S; var lo = new V(1e9f); var hi = new V(-1e9f); foreach (var p in m.P) { lo = V.Min(lo, p); hi = V.Max(hi, p); }
        float k = MathF.Min((w - 80) / (hi.Z - lo.Z), (h - 60) / (hi.Y - lo.Y)); var mid = (lo + hi) / 2; var depth = new float[w * h]; Array.Fill(depth, -1e9f); var mat = new int[w * h]; Array.Fill(mat, -1); var nor = new V[w * h];
        for (int t = 0; t < m.Tris; t++)
        {
            V2 T(V p) => new(w / 2f - (p.Z - mid.Z) * k, h / 2f - (p.Y - mid.Y) * k); V a = m.P[m.T[3 * t]], b = m.P[m.T[3 * t + 1]], c = m.P[m.T[3 * t + 2]]; V2 A = T(a), B = T(b), D = T(c); float area = (B.X - A.X) * (D.Y - A.Y) - (B.Y - A.Y) * (D.X - A.X); if (MathF.Abs(area) < 1e-6f) continue; var n = V.Normalize(V.Cross(b - a, c - a)); if (n.X < 0) n = -n;
            for (int y = Math.Max(0, (int)MathF.Min(A.Y, MathF.Min(B.Y, D.Y))); y <= Math.Min(h - 1, (int)MathF.Max(A.Y, MathF.Max(B.Y, D.Y)) + 1); y++) for (int x = Math.Max(0, (int)MathF.Min(A.X, MathF.Min(B.X, D.X))); x <= Math.Min(w - 1, (int)MathF.Max(A.X, MathF.Max(B.X, D.X)) + 1); x++)
            {
                float px = x + .5f, py = y + .5f, u = ((D.X - B.X) * (py - B.Y) - (D.Y - B.Y) * (px - B.X)) / area, v = ((A.X - D.X) * (py - D.Y) - (A.Y - D.Y) * (px - D.X)) / area, q = 1 - u - v; if (u < 0 || v < 0 || q < 0) { u = -u; v = -v; q = -q; if (u < 0 || v < 0 || q < 0) continue; }
                float s = u + v + q; float d = (a.X * u + b.X * v + c.X * q) / s; int i = y * w + x; if (d <= depth[i]) continue; depth[i] = d; mat[i] = m.M[t]; nor[i] = n;
            }
        }
        var ink = new float[w * h]; const int R = 2;
        for (int y = 1; y < h - 1; y++) for (int x = 1; x < w - 1; x++) { int i = y * w + x; bool e = false; foreach (int j in new[] { i + 1, i + w }) e |= mat[i] != mat[j] || mat[i] >= 0 && mat[j] >= 0 && (MathF.Abs(depth[i] - depth[j]) > .02f || V.Dot(nor[i], nor[j]) < .55f); if (!e) continue; for (int dy = -R; dy <= R; dy++) for (int dx = -R; dx <= R; dx++) if (dx * dx + dy * dy <= R * R + 1) { int xx = x + dx, yy = y + dy; if (xx >= 0 && yy >= 0 && xx < w && yy < h) ink[yy * w + xx] = 1; } }
        var o = new byte[W * H * 4]; for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { float s = 0; for (int dy = 0; dy < S; dy++) for (int dx = 0; dx < S; dx++) s += ink[(y * S + dy) * w + x * S + dx]; int i = (y * W + x) * 4; o[i] = o[i + 1] = o[i + 2] = 255; o[i + 3] = (byte)(255 * s / (S * S)); } return o;
    }
    // the drawings and the list of seats, for the Unity build script
    public static void Write(string dir)
    {
        foreach (var (icon, look) in Belly.Icons) Png.Write($"{dir}/{icon}.png", 512, 256, Drawing(look()));
        var p = Pieces().ToDictionary(q => q.Item1, q => q.Item3); Parallel.ForEach(Enumerable.Range(1, 31).Where(i => i != 28), i => { var key = "a" + i; Png.Write($"{dir}/BT_A{i}Icon.png", 512, 256, Drawing(i > 10 && i < 25 && i != 11 || i is 26 or 27 or 29 or 31 ? p[key + "m"] : Fitted(key, p))); });
        var inv = System.Globalization.CultureInfo.InvariantCulture; File.WriteAllLines(dir + "/arsenal.txt", Seats.SelectMany(q => q.Value.Select(c => FormattableString.Invariant($"{q.Key} {c.X} {c.Y} {c.Z}"))));
    }
}
