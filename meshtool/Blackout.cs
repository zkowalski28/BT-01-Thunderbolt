using V = System.Numerics.Vector3;
using C = Bake.C;
using static Kit;

// The EP-2 Blackout: a missile whose warhead is a coil. It bursts high over the target and the pulse shuts radars down. Two of them side by side under a launch beam.
static class Blackout
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Bl = K(C.Blade), Tip = K(C.Tip), Rb = K(C.Rubber), Bn = K(C.Burnt), Wh = K(C.White), Cu = K(C.Copper), PodC = K(C.Pod), Op = K(C.Optic);
    public const float R = .085f, X = .165f, Y = -.250f;
    public static V At(int i) => new((i == 0 ? -1 : 1) * X, Y, .04f);

    // Nose towards +Z, middle at the origin, 1.56 m long: a seeker window, a pale nose, a copper coil behind bars, the motor, four wings and four fins.
    public static Mesh Missile()
    {
        var m = new Mesh(); var z0 = new V(0, 0, -.78f); const int n = 22;
        m.Add(Lathe(z0, V.UnitZ, n, Bn, (.012f, 0), (.012f, .034f), (0, .050f), (.004f, .058f), (.02f, R - .006f))); m.Add(Lathe(z0, V.UnitZ, n, Gm, (.02f, R - .006f), (.03f, R), (.20f, R))); m.Add(Lathe(z0, V.UnitZ, n, PodC, (.20f, R), (.86f, R)));
        m.Add(Lathe(z0, V.UnitZ, n, Tip, (.86f, R + .0005f), (.885f, R + .0005f))); m.Add(Lathe(z0, V.UnitZ, n, Gm, (.885f, R), (.925f, R), (.930f, .062f)));
        for (int i = 0; i < 9; i++) m.Add(Lathe(z0, V.UnitZ, n, Cu, (.932f + i * .026f, .060f), (.937f + i * .026f, .072f), (.949f + i * .026f, .072f), (.954f + i * .026f, .060f), (.958f + i * .026f, .060f))); // the coil
        for (int i = 0; i < 6; i++) { float a = i * MathF.PI / 3 + .3f; m.Add(Box(new V(MathF.Cos(a) * .080f, MathF.Sin(a) * .080f, .270f), new V(.008f, .012f, .250f), .0015f, Bl, 0, 0, a)); }
        m.Add(Lathe(z0, V.UnitZ, n, Gm, (1.165f, .062f), (1.170f, R), (1.200f, R))); m.Add(Lathe(z0, V.UnitZ, n, Wh, (1.200f, R), (1.30f, .081f), (1.40f, .068f), (1.48f, .047f), (1.515f, .034f))); m.Add(Lathe(z0, V.UnitZ, 16, Gm, (1.515f, .034f), (1.517f, .037f), (1.530f, .035f))); m.Add(Lathe(z0, V.UnitZ, 16, Op, (1.530f, .035f), (1.545f, .027f), (1.555f, .015f), (1.56f, 0)));
        for (int i = 0; i < 4; i++)
        {
            var q = System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitZ, i * MathF.PI / 2 + MathF.PI / 4); var a = new Mesh();
            a.Add(Box(new V(R + .030f, 0, -.05f), new V(.066f, .005f, .22f), .001f, Bl)); a.Add(Box(new V(R + .034f, 0, -.69f), new V(.076f, .006f, .11f), .001f, Bl)); a.Add(Lathe(new V(R - .004f, 0, -.69f), V.UnitX, 8, St, (0, .014f), (.010f, .014f), (.012f, .010f))); m.Add(a.Map(p => V.Transform(p, q)));
        }
        foreach (float z in new[] { -.30f, .06f }) m.Add(Box(new V(0, R + .006f, z), new V(.022f, .018f, .040f), .003f, St)); m.Add(Box(new V(0, -R - .002f, -.18f), new V(.018f, .010f, .62f), .002f, Gm));
        return m;
    }
    public static Mesh Rail()
    {
        var m = new Mesh(); m.Add(Box(new V(0, -.054f, 0), new V(.080f, .048f, .86f), .010f, PodC));
        foreach (float z in new[] { -.178f, .178f }) { m.Add(Lathe(new V(0, -.034f, z), V.UnitY, 12, St, (0, .018f), (.018f, .018f), (.022f, .011f), (.034f, .011f))); m.Add(Box(new V(0, -.092f, z), new V(.41f, .032f, .070f), .006f, Gm)); }
        foreach (float k in new[] { -1f, 1f })
        {
            m.Add(Box(new V(k * X, -.123f, -.06f), new V(.052f, .034f, .92f), .006f, PodC)); m.Add(Box(new V(k * X, -.144f, -.06f), new V(.030f, .010f, .90f), .002f, St)); m.Add(Box(new V(k * X, -.123f, .408f), new V(.040f, .024f, .020f), .003f, Tip));
            m.Add(Pipe(.006f, 8, Rb, new V(k * .032f, -.070f, -.34f), new V(k * .08f, -.088f, -.40f), new V(k * .13f, -.104f, -.42f), new V(k * X, -.112f, -.44f)));
        }
        m.Add(Box(new V(0, -.056f, .45f), new V(.052f, .036f, .060f), .008f, Gm));
        return m;
    }
    public static Mesh Show() { var m = Rail(); for (int i = 0; i < 2; i++) { var c = At(i); m.Add(Missile().Map(p => p + c)); } var o = new V(.75f, Y, 0); m.Add(Missile().Map(p => p + o)); return m; }
}
