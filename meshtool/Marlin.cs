using V = System.Numerics.Vector3;
using C = Bake.C;
using static Kit;

// The TP-12 Marlin: a light torpedo with a parachute pack on its tail, one under a cradle.
static class Marlin
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Bl = K(C.Blade), Tip = K(C.Tip), Rb = K(C.Rubber), Cu = K(C.Copper), Sea = K(C.Seat), PodC = K(C.Pod), Wh = K(C.White), Red = K(C.Red), Belt = K(C.Belt);
    public const float R = .125f; public static readonly V At = new(0, -.262f, .03f);

    // Nose towards +Z, middle at the origin, 2.10 m long: rubber sonar nose, warhead with a yellow band, battery, tail cone with fins and a ring round the propeller's place.
    public static Mesh Body()
    {
        var m = new Mesh(); var z0 = new V(0, 0, -1.05f); const int n = 26;
        m.Add(Lathe(z0, V.UnitZ, n, Gm, (.10f, .030f), (.12f, .046f), (.30f, .098f), (.42f, .121f), (.48f, R))); m.Add(Lathe(z0, V.UnitZ, n, PodC, (.48f, R), (1.32f, R))); m.Add(Lathe(z0, V.UnitZ, n, Tip, (1.32f, R + .0006f), (1.36f, R + .0006f))); m.Add(Lathe(z0, V.UnitZ, n, PodC, (1.36f, R), (1.78f, R)));
        m.Add(Lathe(z0, V.UnitZ, n, St, (1.78f, R + .001f), (1.80f, R + .001f))); m.Add(Lathe(z0, V.UnitZ, n, Rb, (1.80f, R), (1.92f, R - .004f), (2.00f, R - .018f), (2.06f, R - .044f), (2.09f, R - .076f), (2.10f, 0)));
        foreach (float z in new[] { .62f, .94f, 1.18f }) { m.Add(Lathe(z0, V.UnitZ, n, Bl, (z - .006f, R), (z - .005f, R + .0022f), (z + .005f, R + .0022f), (z + .006f, R))); for (int i = 0; i < 10; i++) { float a = i * MathF.PI / 5; var o = new V(MathF.Cos(a), MathF.Sin(a), 0); m.Add(Lathe(z0 + o * (R - .001f) + new V(0, 0, z + .018f), o, 6, St, (0, .005f), (.0022f, .005f), (.0022f, 0))); } }
        for (int i = 0; i < 4; i++) { float a = i * MathF.PI / 2 + MathF.PI / 4; var o = new V(MathF.Cos(a), MathF.Sin(a), 0); m.Add(Box(o * .112f + new V(0, 0, -.840f), new V(.100f, .007f, .150f), .002f, Gm, 0, 0, a)); m.Add(Box(o * .118f + new V(0, 0, -.945f), new V(.078f, .005f, .045f), .0015f, Bl, 0, 0, a)); }
        V[] L(float r, float z) => Circle(r, n).Select(p => new V(p.X, p.Y, z)).ToArray(); m.Add(Shell(new[] { L(.158f, -.985f), L(.162f, -.975f), L(.162f, -.900f), L(.158f, -.890f) }, .005f, Gm, Dk));
        m.Add(Box(new V(0, R + .006f, .178f), new V(.030f, .018f, .044f), .004f, St)); m.Add(Box(new V(0, R + .006f, -.178f), new V(.030f, .018f, .044f), .004f, St)); m.Add(Box(new V(R - .002f, .02f, .10f), new V(.008f, .050f, .090f), .002f, Bl)); m.Add(Lathe(new V(-R + .003f, .02f, .12f), -V.UnitX, 14, Cu, (0, .020f), (.006f, .020f), (.008f, .014f), (.008f, 0)));
        return m;
    }
    // five curved blades round the shaft, drawn round their own middle
    public static Mesh Screw()
    {
        var m = Lathe(new V(0, 0, -.030f), V.UnitZ, 14, Cu, (0, 0), (0, .014f), (.012f, .030f), (.060f, .032f), (.060f, 0));
        for (int i = 0; i < 5; i++) { var q = System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitZ, i * MathF.Tau / 5); var b = new Mesh(); b.Add(Box(new V(.058f, 0, 0), new V(.056f, .052f, .004f), .001f, Cu, .75f)); b.Add(Box(new V(.108f, .010f, 0), new V(.058f, .060f, .003f), .001f, Cu, .50f)); m.Add(b.Map(p => V.Transform(p, q))); }
        return m;
    }
    // the parachute in its can, and the parachute open; both behind the tail, the chute's lines meet at the origin
    public static Mesh Can() { var m = Lathe(new V(0, 0, -.150f), V.UnitZ, 20, Belt, (0, 0), (0, .070f), (.010f, .080f), (.105f, .080f), (.110f, .076f), (.110f, 0)); foreach (float a in new[] { 0f, MathF.PI / 2 }) m.Add(Box(new V(0, 0, -.152f), new V(.150f, .014f, .004f), .001f, Red, 0, 0, a)); m.Add(Lathe(new V(0, 0, -.092f), V.UnitZ, 20, St, (0, .0805f), (.002f, .083f), (.012f, .083f), (.014f, .0805f))); return m; }
    public static Mesh Chute()
    {
        const int n = 16; var m = new Mesh(); V[] L(float r, float z, float flute) => Enumerable.Range(0, n * 2).Select(i => { float a = i * MathF.PI / n, k = i % 2 == 0 ? 1 : flute; return new V(MathF.Cos(a) * r * k, MathF.Sin(a) * r * k, z); }).ToArray();
        m.Add(Shell(new[] { L(.62f, -2.10f, .94f), L(.74f, -2.28f, .95f), L(.72f, -2.48f, .95f), L(.52f, -2.70f, .96f), L(.26f, -2.82f, .98f), L(.07f, -2.85f, 1f) }, .004f, K(C.Cloth), K(C.Cloth))); for (int i = 0; i < n; i += 2) { float a = i * 2 * MathF.PI / n; m.Add(Pipe(.004f, 4, Belt, new V(0, 0, -.05f), new V(MathF.Cos(a) * .62f, MathF.Sin(a) * .62f, -2.10f))); }
        return m;
    }
    public static Mesh Cradle()
    {
        var m = new Mesh(); m.Add(Box(new V(0, -.060f, 0), new V(.092f, .054f, .84f), .010f, PodC));
        foreach (float z in new[] { -.178f, .178f }) m.Add(Lathe(new V(0, -.036f, z), V.UnitY, 12, St, (0, .018f), (.020f, .018f), (.024f, .011f), (.036f, .011f)));
        foreach (float z in new[] { -.30f, .30f }) { m.Add(Box(new V(0, -.096f, z), new V(.215f, .026f, .060f), .005f, Gm)); foreach (float k in new[] { -1f, 1f }) { m.Add(Box(new V(k * .100f, -.128f, z), new V(.018f, .058f, .050f), .004f, Gm, 0, 0, -k * .45f)); m.Add(Box(new V(k * .098f, -.163f, z), new V(.012f, .016f, .060f), .002f, Rb, 0, 0, -k * .75f)); } }
        m.Add(Pipe(.006f, 8, Rb, new V(.03f, -.075f, -.38f), new V(.05f, -.085f, -.46f), new V(.055f, -.110f, -.53f), new V(.045f, -.150f, -.56f))); m.Add(Pipe(.003f, 6, St, new V(0, -.075f, -.41f), new V(0, -.10f, -.70f), new V(0, -.185f, -1.10f))); m.Add(Box(new V(0, -.062f, .43f), new V(.055f, .038f, .050f), .008f, Gm));
        return m;
    }
    public static Mesh Whole() { var m = Body(); m.Add(Screw().Map(p => p + new V(0, 0, -.950f))); m.Add(Can().Map(p => p + new V(0, 0, -.97f))); return m; }
    public static Mesh Show() { var m = Cradle(); m.Add(Whole().Map(p => p + At)); var o = new V(.9f, At.Y, 0); m.Add(Body().Map(p => p + o)); m.Add(Screw().Map(p => p + o + new V(0, 0, -.950f))); var c = new V(1.6f, 0, 1f); m.Add(Chute().Map(p => p * .5f + c)); return m; }
}
