using V = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;
using C = Bake.C;
using static Kit;

// The WG-4 Tether: a missile on a wire, steered with the helicopter's nose. Four launch tubes in a frame, two over two.
static class Tether
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Bl = K(C.Blade), Tip = K(C.Tip), Rb = K(C.Rubber), Op = K(C.Optic), Bn = K(C.Burnt), Sea = K(C.Seat), PodC = K(C.Pod);
    public const float R = .068f, Tube = .086f, Pitch = .190f, Y = -.225f, Back = -.66f, Face = .66f;
    public static V At(int i) => new((i % 2 - .5f) * Pitch, Y + (.5f - i / 2) * Pitch, .02f);

    // Nose towards +Z, middle at the origin, 1.16 m long: a stand-off probe, a fat warhead, folded wings in the middle, wire spools and two flares behind.
    public static Mesh Missile()
    {
        var m = new Mesh(); var z0 = new V(0, 0, -.58f); const int n = 20;
        m.Add(Lathe(z0, V.UnitZ, n, Bn, (0, .030f), (.004f, .050f), (.02f, R - .004f))); m.Add(Lathe(z0, V.UnitZ, n, Gm, (.02f, R - .004f), (.03f, R), (.17f, R))); m.Add(Lathe(z0, V.UnitZ, n, Sea, (.17f, R), (.70f, R)));
        m.Add(Lathe(z0, V.UnitZ, n, Tip, (.70f, R + .0004f), (.725f, R + .0004f))); m.Add(Lathe(z0, V.UnitZ, n, Sea, (.725f, R), (.86f, R), (.93f, R * .72f), (.955f, R * .36f))); m.Add(Lathe(z0, V.UnitZ, 12, St, (.955f, .015f), (1.115f, .013f), (1.12f, .020f), (1.15f, .020f), (1.16f, .011f), (1.16f, 0)));
        for (int i = 0; i < 4; i++)
        {
            var q = System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitZ, i * MathF.PI / 2 + MathF.PI / 4); var a = new Mesh();
            a.Add(Box(new V(R + .002f, .006f, -.06f), new V(.004f, .038f, .30f), .001f, St)); a.Add(Box(new V(R + .002f, .006f, -.49f), new V(.004f, .044f, .12f), .001f, St, 0, 0, -.10f)); m.Add(a.Map(p => V.Transform(p, q)));
        }
        foreach (float k in new[] { -1f, 1f }) { m.Add(Lathe(new V(k * .034f, 0, -.588f), V.UnitZ, 10, Op, (0, 0), (0, .011f), (.012f, .013f))); m.Add(Lathe(new V(0, k * .034f, -.592f), V.UnitZ, 10, St, (0, .004f), (0, .015f), (.016f, .017f))); m.Add(Box(new V(k * (R - .001f), 0, -.36f), new V(.006f, .030f, .055f), .002f, Bn)); }
        return m;
    }
    public static Mesh Pod()
    {
        var m = new Mesh();
        for (int i = 0; i < 4; i++)
        {
            var c = At(i) with { Z = 0 }; V[] L(float r, float z) => Circle(r, 20).Select(p => c + new V(p.X, p.Y, z)).ToArray();
            m.Add(Shell(new[] { L(Tube, Back + .02f), L(Tube, Face - .06f), L(Tube + .008f, Face - .045f), L(Tube + .008f, Face) }, .006f, PodC, Dk)); m.Add(Shell(new[] { L(Tube + .009f, Face - .032f), L(Tube + .011f, Face - .028f), L(Tube + .011f, Face - .014f), L(Tube + .009f, Face - .010f) }, .003f, Tip, Dk));
            m.Add(Shell(new[] { L(Tube + .006f, Back), L(Tube + .010f, Back + .006f), L(Tube + .010f, Back + .05f), L(Tube, Back + .062f) }, .012f, Gm, Dk));
        }
        // three frames round all four tubes, tied by rails, and the sight electronics between the tubes and the wing
        V[] S(float z, float grow) => Rect(.352f + grow, .352f + grow, .075f, 4).Select(p => new V(p.X, p.Y + Y, z)).ToArray();
        foreach (float z in new[] { -.44f, -.02f, .40f }) { m.Add(Shell(new[] { S(z - .022f, .018f), S(z - .019f, .030f), S(z + .019f, .030f), S(z + .022f, .018f) }, .016f, Gm, Gm)); foreach (float x in new[] { -.191f, .191f }) m.Add(Lathe(new V(x, Y, z), V.UnitX * MathF.Sign(x), 6, St, (0, .010f), (.006f, .010f), (.006f, 0))); }
        foreach (float x in new[] { -.182f, .182f }) m.Add(Box(new V(x, Y, -.02f), new V(.012f, .030f, .84f), .003f, Bl)); m.Add(Box(new V(0, Y - .182f, -.02f), new V(.030f, .012f, .84f), .003f, Bl)); m.Add(Box(new V(0, Y, -.02f), new V(.026f, .026f, .86f), .004f, Gm));
        m.Add(Box(new V(0, -.040f, .02f), new V(.10f, .030f, .70f), .007f, PodC)); m.Add(Box(new V(0, -.042f, -.42f), new V(.17f, .034f, .15f), .007f, Gm));
        foreach (float z in new[] { -.178f, .178f }) m.Add(Lathe(new V(0, -.030f, z), V.UnitY, 12, St, (0, .018f), (.014f, .018f), (.018f, .011f), (.030f, .011f)));
        foreach (float k in new[] { -1f, 1f }) m.Add(Pipe(.006f, 8, Rb, new V(k * .06f, -.044f, -.49f), new V(k * .075f, -.055f, -.56f), new V(k * .095f, -.052f, -.615f), new V(k * .095f, -.062f, -.63f)));
        return m;
    }
    public static Mesh Show() { var m = Pod(); for (int i = 0; i < 4; i++) { var c = At(i); m.Add(Missile().Map(p => p + c)); } var o = new V(.75f, Y, 0); m.Add(Missile().Map(p => p + o)); return m; }
}
