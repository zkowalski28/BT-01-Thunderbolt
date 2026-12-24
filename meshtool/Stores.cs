using V = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;
using C = Bake.C;
using static Kit;

// Blue Thunder's own stores: the 127 mm rocket and its four-tube pod, and the steerable searchlight.
static class Stores
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Bl = K(C.Blade), Tip = K(C.Tip), Rd = K(C.Red), Rb = K(C.Rubber), Op = K(C.Optic), Bn = K(C.Burnt), Wh = K(C.White), Sea = K(C.Seat);
    public const float R = .0635f, Tube = .088f; // rocket radius, half the distance between tubes
    // Nose towards +Z, middle at the origin, 1.72 m long; fins folded round the tail so it fits its tube.
    public static Mesh Rocket()
    {
        var m = new Mesh(); var z0 = new V(0, 0, -.86f);
        m.Add(Lathe(z0, V.UnitZ, 28, Bn, (.0f, .034f), (.012f, .046f), (.05f, .050f), (.052f, R)));
        m.Add(Lathe(z0, V.UnitZ, 28, Sea, (.052f, R - .002f), (.056f, R), (.98f, R))); m.Add(Lathe(z0, V.UnitZ, 28, Tip, (.98f, R + .0004f), (1.02f, R + .0004f)));
        m.Add(Lathe(z0, V.UnitZ, 28, K(C.Primer), (1.02f, R), (1.40f, R), (1.42f, R - .003f)));
        m.Add(Lathe(z0, V.UnitZ, 28, Gm, (1.42f, R - .003f), (1.425f, R), (1.50f, R), (1.57f, R * .93f), (1.63f, R * .76f), (1.675f, R * .52f))); m.Add(Lathe(z0, V.UnitZ, 24, Op, (1.675f, R * .50f), (1.70f, R * .40f), (1.715f, R * .22f), (1.72f, .003f)));
        for (int i = 0; i < 4; i++)
        {
            var q = System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitZ, i * MathF.PI / 2 + MathF.PI / 4); var a = new Mesh();
            a.Add(Box(new V(R + .002f, .012f, -.735f), new V(.005f, .062f, .20f), .0015f, St, 0, 0, -.20f)); a.Add(Lathe(new V(R + .001f, -.020f, -.83f), V.UnitZ, 8, Gm, (0, .007f), (.19f, .007f))); // wrapped fin on its hinge
            a.Add(Box(new V(R + .001f, 0, .60f), new V(.005f, .016f, .075f), .0015f, St)); m.Add(a.Map(p => V.Transform(p, q))); // steering canard, folded
        }
        return m;
    }
    static V2 Hole(int i) => new((i % 2 * 2 - 1) * Tube, (i / 2 * 2 - 1) * Tube);
    public static V RocketAt(int i) => new(Hole(i).X, Hole(i).Y, .06f);
    // Four tubes in a chined fairing: open tubes in front with a frangible rim, blast grid behind, lugs and sway braces on top.
    public static Mesh Pod()
    {
        V[] S(float z, float s) => Poly(Both((.115f * s, .205f * s), (.196f * s, .125f * s), (.196f * s, -.125f * s), (.115f * s, -.205f * s)), .022f, 3).Select(p => new V(p.X, p.Y, z)).ToArray();
        var m = Shell(new[] { (-.92f, .90f), (-.86f, .97f), (-.70f, 1f), (.62f, 1f), (.80f, .97f), (.93f, .90f) }.Select(q => S(q.Item1, q.Item2)).ToList(), .004f, Gm, Dk);
        foreach (float z in new[] { -.70f, -.12f, .50f }) m.Add(Shell(new[] { S(z - .022f, 1.012f), S(z - .018f, 1.022f), S(z + .018f, 1.022f), S(z + .022f, 1.012f) }, .003f, Bl, Dk));
        // end plates with the four bores cut out
        foreach (var (z, f, s) in new[] { (.915f, 1f, .905f), (-.905f, -1f, .905f) })
        {
            var plate = Fan(S(z, s), V.UnitZ * f, Gm); for (int i = 0; i < 4; i++) { var h = Hole(i); plate = Cut(plate, new V(h.X, h.Y, z), -V.UnitZ * f, Circle(.073f, 28), -.03f, .03f).rest; } m.Add(plate);
        }
        for (int i = 0; i < 4; i++)
        {
            var h = Hole(i); var c = new V(h.X, h.Y, 0); V[] L(float r, float z) => Circle(r, 28).Select(p => c + new V(p.X, p.Y, z)).ToArray();
            m.Add(Shell(new[] { L(.0735f, -.93f), L(.0735f, .945f) }, .0035f, St, Dk)); m.Add(Shell(new[] { L(.0775f, .925f), L(.0785f, .93f), L(.0785f, .945f), L(.0765f, .95f) }, .005f, Tip, Dk));
            foreach (float a in new[] { 0f, MathF.PI / 2 }) m.Add(Box(c + new V(0, 0, -.918f), new V(.142f, .006f, .012f), .001f, Bn, 0, 0, a));
        }
        m.Add(Box(new V(0, .222f, 0), new V(.070f, .040f, .62f), .008f, Gm)); foreach (float z in new[] { -.178f, .178f }) { m.Add(Lathe(new V(0, .235f, z), V.UnitY, 14, St, (0, .020f), (.022f, .020f), (.026f, .012f), (.040f, .012f))); }
        m.Add(Lathe(new V(0, .235f, -.33f), V.UnitY, 12, Rb, (0, .022f), (.03f, .022f), (.034f, .016f))); // firing cable plug
        foreach (float k in new[] { -1f, 1f }) { m.Add(Box(new V(k * .197f, .03f, -.40f), new V(.006f, .12f, .20f), .002f, Bl)); m.Add(Box(new V(k * .1985f, .06f, .25f), new V(.004f, .018f, .42f), .001f, Tip)); for (int i = 0; i < 6; i++) m.Add(Lathe(new V(k * .1965f, -.10f, -.60f + .22f * i), new V(k, 0, 0), 6, St, (0, .005f), (.004f, .005f))); }
        return m;
    }
    // GP-40: a 40 mm grenade launcher. Drum fairing on the beam, six short tubes in front that turn as they fire.
    public static readonly V Cluster = new(0, -.205f, .20f);
    public static Mesh GrenadePod()
    {
        var m = new Mesh(); var c = new V(0, Cluster.Y, 0); const int n = 36;
        m.Add(Lathe(c, V.UnitZ, n, Gm, (-.66f, .040f), (-.64f, .060f), (-.55f, .112f), (-.47f, .142f), (-.455f, .150f), (.05f, .150f), (.065f, .144f), (.20f, .138f), (.34f, .134f), (.345f, .130f), (.340f, .123f), (.215f, .123f), (.21f, .02f)));
        foreach (float z in new[] { -.455f, -.20f, .045f }) m.Add(Lathe(c, V.UnitZ, n, Bl, (z - .012f, .149f), (z - .009f, .1555f), (z + .009f, .1555f), (z + .012f, .149f))); V[] Ring(float r, float z) => Circle(r, n).Select(p => c + new V(p.X, p.Y, z)).ToArray(); m.Add(Shell(new[] { Ring(.1352f, .300f), Ring(.1372f, .303f), Ring(.1364f, .322f), Ring(.1342f, .325f) }, .003f, Tip, Dk));
        // drum lid with its hinge and latches, a window on the belt, the drive motor and its cable
        m.Add(Box(c + new V(.143f, -.02f, -.325f), new V(.026f, .150f, .190f), .006f, Bl)); m.Add(Lathe(c + new V(.158f, .060f, -.41f), V.UnitZ, 10, St, (0, .006f), (.17f, .006f))); foreach (float z in new[] { -.38f, -.27f }) m.Add(Box(c + new V(.158f, -.085f, z), new V(.010f, .030f, .022f), .002f, St));
        m.Add(Box(c + new V(-.146f, .01f, -.08f), new V(.016f, .062f, .190f), .004f, Dk)); for (int i = 0; i < 4; i++) m.Add(Lathe(c + new V(-.146f, .01f, -.146f + .044f * i), -V.UnitX, 14, i % 2 == 0 ? Tip : Bn, (0, .017f), (.008f, .017f), (.012f, .010f)));
        m.Add(Lathe(c + new V(0, -.135f, -.02f), V.UnitZ, 18, St, (0, .030f), (.006f, .038f), (.13f, .038f), (.138f, .028f))); m.Add(Pipe(.008f, 8, Rb, c + new V(0, -.140f, -.02f), c + new V(.02f, -.165f, -.09f), c + new V(.03f, -.150f, -.18f)));
        for (int i = 0; i < 10; i++) { float a = i * MathF.PI / 5; m.Add(Lathe(c + new V(MathF.Cos(a) * .1505f, MathF.Sin(a) * .1505f, .012f), new V(MathF.Cos(a), MathF.Sin(a), 0), 6, St, (0, .004f), (.003f, .004f))); }
        // beam, lugs, sway braces
        m.Add(Box(new V(0, -.048f, -.17f), new V(.062f, .060f, .56f), .008f, Gm)); foreach (float z in new[] { -.178f, .070f }) { m.Add(Lathe(new V(0, -.030f, z), V.UnitY, 14, St, (0, .018f), (.022f, .018f), (.026f, .011f), (.038f, .011f))); }
        return m;
    }
    public static Mesh GrenadeTubes()
    {
        var m = new Mesh(); m.Add(Lathe(Cluster, V.UnitZ, 18, St, (0, .030f), (.44f, .030f), (.47f, .024f), (.485f, .010f)));
        for (int i = 0; i < 6; i++) { float a = i * MathF.PI / 3 + MathF.PI / 6; var c = Cluster + new V(MathF.Cos(a) * .078f, MathF.Sin(a) * .078f, 0); V[] L(float r, float z) => Circle(r, 22).Select(p => c + new V(p.X, p.Y, z)).ToArray(); m.Add(Shell(new[] { L(.0265f, .02f), L(.0265f, .40f), L(.0295f, .405f), L(.0295f, .445f), L(.0275f, .45f) }, .0055f, Gm, Dk)); }
        foreach (float z in new[] { .185f, .345f }) m.Add(Lathe(Cluster, V.UnitZ, 36, Bl, (z, .1135f), (z + .003f, .1165f), (z + .017f, .1165f), (z + .020f, .1135f))); return m;
    }
    // Empty cartridges, lying along Z round their own middle.
    public static Mesh Case(float r, float l, float neck) => Lathe(new V(0, 0, -l / 2), V.UnitZ, 12, K(C.Copper), (0, r * .98f), (r * .18f, r * 1.04f), (r * .22f, r * .88f), (r * .4f, r), (l * .74f, r * .97f), (l * .82f, neck), (l, neck), (l - .001f, neck * .86f), (l * .5f, neck * .5f));
    // Searchlight: fixed yoke arm with its pan ring, and the lamp that tilts in it. The lamp looks along +Z from its own pivot.
    public static readonly V LampAt = new(0, -.235f, .04f);
    public static Mesh LampMount()
    {
        var m = new Mesh(); m.Add(Box(new V(0, .012f, 0), new V(.080f, .050f, .40f), .010f, Gm)); foreach (float z in new[] { -.13f, .13f }) m.Add(Lathe(new V(0, .030f, z), V.UnitY, 12, St, (0, .018f), (.030f, .018f)));
        m.Add(Lathe(new V(0, -.012f, .04f), -V.UnitY, 30, Gm, (0, .075f), (.012f, .085f), (.032f, .085f), (.036f, .070f))); m.Add(Box(new V(0, -.02f, -.15f), new V(.07f, .055f, .11f), .010f, Bl)); m.Add(Pipe(.011f, 8, Rb, new V(.02f, -.035f, -.19f), new V(.05f, -.10f, -.20f), new V(.06f, -.12f, -.09f))); return m;
    }
    public static Mesh LampYoke()
    {
        var m = new Mesh(); m.Add(Lathe(new V(0, .187f, 0), -V.UnitY, 26, St, (0, .062f), (.02f, .062f), (.025f, .05f))); m.Add(Box(new V(0, .158f, 0), new V(.40f, .018f, .085f), .006f, Gm)); foreach (float k in new[] { -1f, 1f }) { m.Add(Box(new V(k * .191f, .065f, 0), new V(.018f, .20f, .085f), .006f, Gm)); m.Add(Lathe(new V(k * .200f, 0, 0), new V(k, 0, 0), 18, St, (0, .034f), (.012f, .034f), (.016f, .024f))); } return m;
    }
    public static Mesh Lamp()
    {
        var m = new Mesh(); V[] L(float r, float z) => Circle(r, 36).Select(p => new V(p.X, p.Y, z)).ToArray();
        m.Add(Lathe(new V(0, 0, -.20f), V.UnitZ, 36, Bl, (0, .060f), (.015f, .078f), (.055f, .085f), (.060f, .110f), (.115f, .148f), (.13f, .155f))); m.Add(Shell(new[] { L(.155f, -.07f), L(.163f, .02f), L(.163f, .10f), L(.170f, .105f), L(.170f, .13f) }, .006f, Bl, St));
        for (int i = 0; i < 5; i++) m.Add(Shell(new[] { L(.090f - .002f * i, -.182f + .010f * i), L(.098f, -.180f + .010f * i) }, .004f, Gm, Gm)); for (int i = 0; i < 16; i++) { float a = i * MathF.PI / 8; m.Add(Box(new V(.150f * MathF.Cos(a), .150f * MathF.Sin(a), -.085f), new V(.026f, .005f, .075f), .001f, Gm, 0, 0, a)); } // cooling ribs
        m.Add(Lathe(new V(0, 0, -.06f), V.UnitZ, 36, St, (0, .156f), (.001f, .030f)).Map(p => p, false)); m.Add(Lathe(new V(0, 0, -.055f), V.UnitZ, 14, Wh, (0, .022f), (.09f, .018f), (.10f, .006f))); m.Add(Lathe(new V(0, 0, .105f), V.UnitZ, 36, Op, (0, .158f), (.004f, .158f), (.012f, .10f), (.015f, .004f)));
        foreach (float a in new[] { 0f, MathF.PI / 2 }) m.Add(Box(new V(0, 0, .124f), new V(.33f, .005f, .005f), .001f, Gm, 0, 0, a)); foreach (float k in new[] { -1f, 1f }) m.Add(Lathe(new V(k * .160f, 0, 0), new V(k, 0, 0), 14, Gm, (0, .028f), (.03f, .028f))); m.Add(Box(new V(0, .165f, -.02f), new V(.05f, .035f, .13f), .006f, Gm)); return m;
    }
    // Rescue winch for the belly tray, flat enough to clear the ground. Origin on the tray, everything hangs down; the cable comes off at CableAt.
    public static readonly V DrumAt = new(0, -.085f, 0), CableAt = new(0, -.150f, .062f);
    public static Mesh Winch()
    {
        var m = new Mesh(); m.Add(Box(new V(0, -.006f, 0), new V(.36f, .012f, .44f), .004f, Gm)); foreach (float x in new[] { -.150f, .150f }) foreach (float z in new[] { -.19f, 0, .19f }) m.Add(Lathe(new V(x, -.011f, z), -V.UnitY, 6, St, (0, .010f), (.007f, .010f)));
        foreach (float k in new[] { -1f, 1f })
        {
            m.Add(Box(new V(k * .125f, -.075f, .005f), new V(.012f, .130f, .200f), .004f, Pal2(k))); m.Add(Box(new V(k * .112f, -.030f, .005f), new V(.020f, .036f, .230f), .004f, Gm)); // side plates and their feet
            m.Add(Lathe(new V(k * .131f, -.085f, 0), new V(k, 0, 0), 18, St, (0, .026f), (.008f, .026f), (.012f, .016f)));
        }
        // motor with cooling ribs on the right, gear case and brake on the left
        var rib = new List<(float, float)> { (0, .046f) }; for (int i = 0; i < 6; i++) { float z = .008f + i * .011f; rib.Add((z, .046f)); rib.Add((z + .001f, .053f)); rib.Add((z + .006f, .053f)); rib.Add((z + .007f, .046f)); } rib.Add((.082f, .044f)); rib.Add((.090f, .034f));
        m.Add(Lathe(new V(.133f, -.082f, -.030f), V.UnitX, 24, Dk, rib.ToArray())); m.Add(Box(new V(-.152f, -.078f, -.005f), new V(.042f, .110f, .130f), .012f, Gm)); m.Add(Lathe(new V(-.172f, -.085f, 0), -V.UnitX, 20, Dk, (0, .040f), (.010f, .040f), (.016f, .030f)));
        m.Add(Pipe(.007f, 8, Rb, new V(.165f, -.045f, -.055f), new V(.168f, -.022f, -.10f), new V(.120f, -.020f, -.17f), new V(.06f, -.018f, -.20f))); m.Add(Pipe(.005f, 8, Rd, new V(-.150f, -.030f, -.06f), new V(-.140f, -.020f, -.12f), new V(-.08f, -.018f, -.19f)));
        // rollers that guide the cable, and the red cable cutter beside them
        foreach (float z in new[] { -.017f, .017f }) m.Add(Lathe(CableAt + new V(-.119f, 0, z), V.UnitX, 14, St, (0, .008f), (.006f, .013f), (.232f, .013f), (.238f, .008f)));
        m.Add(Box(CableAt + new V(.080f, .004f, .042f), new V(.060f, .022f, .024f), .004f, Rd)); m.Add(Box(new V(0, -.0135f, .175f), new V(.20f, .004f, .030f), .001f, Tip)); return m;
    }
    static int Pal2(float k) => k > 0 ? Gm : St;
    public static Mesh WinchDrum()
    {
        var p = new List<(float, float)> { (0, .020f), (.001f, .070f), (.007f, .070f), (.008f, .052f) }; for (int i = 0; i < 26; i++) { float z = .009f + i * .0082f; p.Add((z, .051f)); p.Add((z + .0025f, .0555f)); p.Add((z + .0055f, .0555f)); } p.Add((.224f, .052f)); p.Add((.225f, .070f)); p.Add((.231f, .070f)); p.Add((.232f, .020f));
        var m = Lathe(new V(-.116f, 0, 0), V.UnitX, 26, St, p.ToArray()); foreach (float x in new[] { -.1165f, .1165f }) for (int i = 0; i < 5; i++) { float a = i * MathF.PI * .4f; m.Add(Lathe(new V(x - .0015f, MathF.Cos(a) * .060f, MathF.Sin(a) * .060f), V.UnitX, 8, Dk, (0, .006f), (.003f, .006f))); } return m;
    }
    // Hook at the end of the cable: swaged ball, swivel, hook with a sprung red latch. Origin where the cable ends.
    public static Mesh Hook()
    {
        var m = Lathe(V.Zero, -V.UnitY, 16, St, (0, .005f), (.012f, .007f), (.018f, .017f), (.032f, .022f), (.046f, .017f), (.052f, .010f)); m.Add(Lathe(new V(0, -.050f, 0), -V.UnitY, 12, Tip, (0, .013f), (.004f, .017f), (.024f, .017f), (.028f, .012f)));
        m.Add(Pipe(.0085f, 10, St, new V(0, -.074f, 0), new V(0, -.098f, 0), new V(.031f, -.116f, 0), new V(.036f, -.150f, 0), new V(.014f, -.180f, 0), new V(-.018f, -.176f, 0), new V(-.036f, -.148f, 0), new V(-.034f, -.134f, 0)));
        m.Add(Pipe(.0045f, 8, Rd, new V(.004f, -.098f, 0), new V(-.032f, -.137f, 0))); return m;
    }
    // Rescue collar: a padded loop round the chest, behind the back and under the arms, closed in front, on two long straps past the head.
    public static Mesh Collar()
    {
        var m = new Mesh(); var ring = new List<V>(); for (int i = 0; i <= 12; i++) { float a = (18 + i * 27) * MathF.PI / 180; ring.Add(new V(MathF.Sin(a) * .245f, -.845f + .055f * MathF.Cos(a), MathF.Cos(a) * .205f + .01f)); }
        m.Add(Pipe(.036f, 14, Tip, ring.ToArray())); foreach (var e in new[] { ring[0], ring[^1] }) { m.Add(Lathe(e + new V(0, .055f, 0), -V.UnitY, 12, St, (0, .010f), (.006f, .030f), (.040f, .038f), (.075f, .038f), (.080f, .020f))); m.Add(Pipe(.008f, 8, Rb, new V(0, -.166f, 0), new V(e.X * .8f, -.40f, .16f), e + new V(0, .05f, 0))); }
        m.Add(Box(new V(0, -.785f, .222f), new V(.15f, .030f, .012f), .003f, Rb)); return m;
    }
    // Smoke launcher: eight short open tubes in two rows, held by three frames under a strongback, wired at the breech.
    public static V SmokeAt(int i) => new((i % 4 - 1.5f) * .092f, i < 4 ? -.150f : -.244f, .15f);
    public static Mesh SmokePod()
    {
        var m = new Mesh(); int pod = K(C.Pod); V[] L(V o, float r, float z) => Circle(r, 24).Select(p => o + new V(p.X, p.Y, z)).ToArray();
        for (int i = 0; i < 8; i++)
        {
            var h = SmokeAt(i); h.Z = 0; m.Add(Shell(new[] { L(h, .0405f, -.300f), L(h, .0405f, .325f), L(h, .0440f, .330f), L(h, .0440f, .350f) }, .0030f, pod, Dk)); m.Add(Shell(new[] { L(h, .0407f, .225f), L(h, .0418f, .227f), L(h, .0418f, .247f), L(h, .0407f, .249f) }, .001f, Wh, Dk));
            m.Add(Lathe(h + new V(0, 0, -.300f), -V.UnitZ, 24, Gm, (-.004f, .0435f), (.018f, .0435f), (.030f, .034f), (.034f, .012f), (.046f, .012f), (.048f, .006f))); m.Add(Pipe(.0035f, 6, Rb, h + new V(0, 0, -.344f), h + new V(0, .010f, -.372f), new V(h.X, -.098f + (i < 4 ? .004f : -.004f), -.345f), new V(h.X * .5f, -.090f, -.270f)));
        }
        foreach (float z in new[] { -.235f, .030f, .285f }) { m.Add(Box(new V(0, -.197f, z), new V(.386f, .200f, .016f), .006f, Gm)); foreach (float x in new[] { -.183f, .183f }) foreach (float y in new[] { -.112f, -.282f }) m.Add(Lathe(new V(x, y, z + .007f), V.UnitZ, 6, St, (0, .006f), (.005f, .006f))); }
        foreach (float k in new[] { -1f, 1f }) foreach (float y in new[] { -.120f, -.274f }) m.Add(Box(new V(k * .189f, y, .025f), new V(.010f, .022f, .54f), .003f, Gm)); m.Add(Box(new V(.192f, -.197f, .16f), new V(.006f, .085f, .15f), .002f, Bl));
        m.Add(Box(new V(0, -.078f, .02f), new V(.070f, .046f, .56f), .010f, pod)); m.Add(Box(new V(0, -.080f, -.300f), new V(.110f, .044f, .085f), .008f, Gm));
        foreach (float z in new[] { -.178f, .178f }) { m.Add(Lathe(new V(0, -.057f, z), V.UnitY, 14, St, (0, .018f), (.030f, .018f), (.034f, .011f), (.057f, .011f))); }
        return m;
    }
    public static Mesh SmokeShell()
    {
        var m = Lathe(new V(0, 0, -.20f), V.UnitZ, 20, Bn, (0, .020f), (.010f, .034f), (.030f, .0355f)); m.Add(Lathe(new V(0, 0, -.20f), V.UnitZ, 20, K(C.Primer), (.030f, .0360f), (.300f, .0360f))); m.Add(Lathe(new V(0, 0, -.20f), V.UnitZ, 20, Wh, (.200f, .0364f), (.225f, .0364f))); m.Add(Lathe(new V(0, 0, -.20f), V.UnitZ, 20, St, (.300f, .0355f), (.345f, .030f), (.372f, .018f), (.380f, .004f))); return m;
    }
    // Parachute flares: a round pod of seven tubes, the small rocket that carries the flare up, and the parachute it comes down on.
    public const float StarY = -.215f; public static V StarAt(int i) => i == 0 ? new(0, StarY, .27f) : new(MathF.Cos((i - 1) * MathF.PI / 3 + .52f) * .078f, StarY + MathF.Sin((i - 1) * MathF.PI / 3 + .52f) * .078f, .27f);
    public static Mesh StarPod()
    {
        var m = new Mesh(); var c = new V(0, StarY, 0); const int n = 40; V[] L(V o, float r, float z, int k) => Circle(r, k).Select(p => o + new V(p.X, p.Y, z)).ToArray();
        m.Add(Shell(new[] { (-.50f, .112f), (-.48f, .124f), (-.44f, .130f), (.50f, .130f), (.53f, .126f), (.55f, .118f) }.Select(q => L(c, q.Item2, q.Item1, n)).ToList(), .004f, K(C.Pod), Dk));
        foreach (var (z, mat) in new[] { (-.30f, Bl), (.02f, Bl), (.36f, Tip), (.42f, Tip) }) m.Add(Shell(new[] { L(c, .1302f, z - .014f, n), L(c, .1322f, z - .012f, n), L(c, .1322f, z + .012f, n), L(c, .1302f, z + .014f, n) }, .002f, mat, Dk));
        foreach (var (z, f) in new[] { (.535f, 1f), (-.485f, -1f) }) { var plate = Fan(L(c, .119f, z, n), V.UnitZ * f, Gm); for (int i = 0; i < 7; i++) { var h = StarAt(i); plate = Cut(plate, new V(h.X, h.Y, z), -V.UnitZ * f, Circle(.0335f, 20), -.03f, .03f).rest; } m.Add(plate); }
        for (int i = 0; i < 7; i++) { var h = StarAt(i); h.Z = 0; m.Add(Shell(new[] { L(h, .0340f, -.51f, 20), L(h, .0340f, .56f, 20) }, .0025f, St, Dk)); foreach (float a in new[] { 0f, MathF.PI / 2 }) m.Add(Box(h + new V(0, 0, -.495f), new V(.064f, .005f, .010f), .001f, Bn, 0, 0, a)); }
        m.Add(Box(new V(0, -.062f, 0), new V(.056f, .056f, .50f), .008f, Gm)); foreach (float z in new[] { -.178f, .178f }) { m.Add(Lathe(new V(0, -.036f, z), V.UnitY, 14, St, (0, .018f), (.022f, .018f), (.026f, .011f), (.036f, .011f))); }
        m.Add(Pipe(.007f, 8, Rb, new V(0, -.036f, -.20f), new V(.02f, -.050f, -.30f), new V(.03f, -.075f, -.46f), new V(.02f, StarY + .05f, -.525f))); for (int i = 0; i < 12; i++) { float a = i * MathF.PI / 6; m.Add(Lathe(c + new V(MathF.Cos(a) * .1295f, MathF.Sin(a) * .1295f, -.40f), new V(MathF.Cos(a), MathF.Sin(a), 0), 6, St, (0, .0045f), (.003f, .0045f))); }
        return m;
    }
    public static Mesh StarShell()
    {
        var m = Lathe(new V(0, 0, -.29f), V.UnitZ, 18, Bn, (0, .014f), (.010f, .022f), (.030f, .024f), (.032f, .029f)); m.Add(Lathe(new V(0, 0, -.29f), V.UnitZ, 18, Wh, (.032f, .029f), (.036f, .031f), (.40f, .031f))); m.Add(Lathe(new V(0, 0, -.29f), V.UnitZ, 18, Tip, (.40f, .0313f), (.44f, .0313f)));
        m.Add(Lathe(new V(0, 0, -.29f), V.UnitZ, 18, Gm, (.44f, .031f), (.50f, .030f), (.545f, .023f), (.568f, .012f), (.572f, .004f))); for (int i = 0; i < 4; i++) { var q = System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitZ, i * MathF.PI / 2); m.Add(Box(new V(.0315f, 0, -.225f), new V(.003f, .030f, .11f), .001f, St).Map(p => V.Transform(p, q))); }
        return m;
    }
    // Origin where the lines meet, above the burning canister.
    public static Mesh StarChute()
    {
        const int n = 64; V[] L(float y, float r) => Enumerable.Range(0, n).Select(i => { float a = -i * 2 * MathF.PI / n, k = r * (1 - .045f * (1 - MathF.Abs(MathF.Sin(a * 4)))); return new V(k * MathF.Cos(a), y - .05f * r * MathF.Abs(MathF.Sin(a * 4)), k * MathF.Sin(a)); }).ToArray();
        var m = Shell(new[] { (1.55f, 1.00f), (1.72f, .97f), (1.92f, .84f), (2.08f, .62f), (2.18f, .36f), (2.21f, .12f) }.Select(q => L(q.Item1, q.Item2)).ToList(), .008f, K(C.Cloth), K(C.Cloth));
        for (int i = 0; i < 8; i++) { float a = i * MathF.PI / 4; m.Add(Pipe(.0035f, 5, Rb, V.Zero, new V(MathF.Cos(a) * .95f, 1.55f, MathF.Sin(a) * .95f))); } return m;
    }
    // MP-10: ten anti-vehicle mines lying in an open-bottomed tray, two wide and five long.
    public const float MineY = -.232f; public static V MineAt(int i) => new((i % 2 * 2 - 1) * .104f, MineY, .43f - i / 2 * .215f);
    public static Mesh Mine()
    {
        // lies flat: pressure plate on top, four short feet that dig in, a sensor stalk folded across the lid
        var m = Lathe(new V(0, -.040f, 0), V.UnitY, 28, K(C.Belt), (0, .070f), (.006f, .086f), (.016f, .094f), (.052f, .094f), (.060f, .088f), (.062f, .074f)); m.Add(Lathe(new V(0, .020f, 0), V.UnitY, 28, Gm, (0, .072f), (.008f, .072f), (.012f, .066f), (.012f, .030f), (.017f, .028f), (.019f, .010f)));
        m.Add(Lathe(new V(0, -.006f, 0), V.UnitY, 28, Tip, (0, .0942f), (.001f, .0950f), (.009f, .0950f), (.010f, .0942f)));
        for (int i = 0; i < 4; i++) { var q = System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitY, i * MathF.PI / 2 + .4f); m.Add(Box(new V(.088f, -.030f, 0), new V(.020f, .024f, .020f), .002f, Gm).Map(p => V.Transform(p, q))); }
        for (int i = 0; i < 8; i++) { float a = i * MathF.PI / 4; m.Add(Lathe(new V(MathF.Cos(a) * .080f, .020f, MathF.Sin(a) * .080f), V.UnitY, 6, St, (0, .0045f), (.003f, .0045f))); }
        m.Add(Pipe(.0035f, 6, St, new V(-.050f, .036f, .018f), new V(.050f, .036f, .018f))); m.Add(Box(new V(.052f, .036f, .018f), new V(.014f, .010f, .012f), .002f, K(C.Red))); return m;
    }
    public static Mesh MinePod()
    {
        var m = new Mesh(); V[] R(float z, float inset, float up) => new[] { new V2(-.150f, .056f), new V2(.150f, .056f), new V2(.212f, .010f), new V2(.212f, -.082f), new V2(0, -.082f), new V2(-.212f, -.082f), new V2(-.212f, .010f) }.Select(p => new V(p.X * (1 - inset), -.180f + p.Y * (1 - inset) + up, z)).ToArray();
        // body with rounded-off ends, open below: each mine drops out of a round well
        var body = Shell(new[] { R(-.64f, .30f, .012f), R(-.60f, .08f, .003f), R(-.56f, 0, 0), R(-.5375f, 0, 0), R(-.3225f, 0, 0), R(-.1075f, 0, 0), R(.1075f, 0, 0), R(.3225f, 0, 0), R(.5375f, 0, 0), R(.56f, 0, 0), R(.61f, .10f, .004f), R(.68f, .42f, .016f) }.ToList(), .004f, K(C.Pod), Dk);
        for (int i = 0; i < 10; i++) { var h = MineAt(i); bool Own(int t) { var g = (body.P[body.T[3 * t]] + body.P[body.T[3 * t + 1]] + body.P[body.T[3 * t + 2]]) / 3; return g.Y < -.25f && MathF.Abs(g.X - h.X) < .108f && MathF.Abs(g.Z - h.Z) < .1075f; } var cell = body.Where(Own); var others = body.Where(t => !Own(t)); /* else every hole slices the whole pod */ others.Add(Kit.Hole(cell, new V(h.X, -.262f, h.Z), V.UnitY, Circle(.0990f, 28), .070f, Dk, 0, .06f)); body = others; m.Add(Lathe(new V(h.X, -.2632f, h.Z), V.UnitY, 28, Gm, (.003f, .1020f), (0, .1020f), (0, .0992f))); }
        m.Add(body); m.Add(Fan(R(-.636f, .290f, .0111f), -V.UnitZ, Gm)); m.Add(Fan(R(.676f, .412f, .0153f), V.UnitZ, Gm));
        foreach (float z in new[] { -.50f, .50f }) m.Add(Shell(new[] { R(z - .012f, -.008f, 0), R(z + .012f, -.008f, 0) }.ToList(), .003f, Tip, Dk));
        m.Add(Box(new V(0, -.092f, 0), new V(.060f, .066f, .56f), .008f, Gm)); foreach (float z in new[] { -.178f, .178f }) { m.Add(Lathe(new V(0, -.060f, z), V.UnitY, 14, St, (0, .018f), (.030f, .018f), (.034f, .011f), (.058f, .011f))); }
        m.Add(Pipe(.007f, 8, Rb, new V(0, -.060f, -.24f), new V(.03f, -.075f, -.34f), new V(.06f, -.105f, -.44f), new V(.06f, -.126f, -.50f))); return m;
    }
    public static Mesh Table() { var m = Pod(); for (int i = 0; i < 4; i++) { int j = i; m.Add(Rocket().Map(p => p + RocketAt(j) + (j == 1 ? new V(0, 0, .5f) : V.Zero))); } m.Add(Rocket().Map(p => p + new V(.6f, 0, 0))); foreach (var x in new[] { LampMount(), LampYoke().Map(p => p + LampAt), Lamp().Map(p => V.Transform(p, System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitX, .3f)) + LampAt) }) m.Add(x.Map(p => p + new V(-.8f, .1f, .3f))); foreach (var x in new[] { GrenadePod(), GrenadeTubes() }) m.Add(x.Map(p => p + new V(1.5f, .1f, .2f))); return m; }
}
