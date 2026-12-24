using V = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;
using C = Bake.C;
using static Kit;

// The Hornet: a 70 mm guided missile, twelve to a pod, made to be sent at several targets in one press of the trigger.
static class Hornet
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Bl = K(C.Blade), Tip = K(C.Tip), Rb = K(C.Rubber), Op = K(C.Optic), Bn = K(C.Burnt), Wh = K(C.White), Sea = K(C.Seat);
    public const float R = .035f, Pitch = .088f, Y = -.205f, Face = .56f;
    public static V At(int i) => new((i % 4 - 1.5f) * Pitch, Y + (1 - i / 4) * Pitch, .06f); // four across, three down

    // Nose towards +Z, middle at the origin, .94 m long; wings and fins folded back against the body.
    public static Mesh Missile()
    {
        var m = new Mesh(); var z0 = new V(0, 0, -.47f); const int n = 16;
        m.Add(Lathe(z0, V.UnitZ, n, Bn, (0, .012f), (.010f, .026f), (.022f, .029f), (.024f, R - .002f)));
        m.Add(Lathe(z0, V.UnitZ, n, Sea, (.024f, R - .002f), (.028f, R), (.50f, R))); m.Add(Lathe(z0, V.UnitZ, n, Tip, (.50f, R + .0003f), (.52f, R + .0003f)));
        m.Add(Lathe(z0, V.UnitZ, n, Wh, (.52f, R), (.80f, R))); m.Add(Lathe(z0, V.UnitZ, n, Gm, (.80f, R), (.805f, R + .0012f), (.870f, R + .0012f), (.885f, R * .92f))); m.Add(Lathe(z0, V.UnitZ, n, Op, (.885f, R * .90f), (.912f, R * .72f), (.931f, R * .40f), (.940f, .002f)));
        for (int i = 0; i < 4; i++)
        {
            var q = System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitZ, i * MathF.PI / 2 + MathF.PI / 4); var a = new Mesh();
            a.Add(Box(new V(R + .0018f, .004f, .02f), new V(.0025f, .020f, .26f), .0008f, St)); a.Add(Box(new V(R + .0018f, .004f, -.375f), new V(.0025f, .026f, .10f), .0008f, St, 0, 0, -.12f)); m.Add(a.Map(p => V.Transform(p, q)));
        }
        return m;
    }
    // A ribbed box with twelve tubes, a rubber seal round every mouth, exhaust openings behind, and an electronics box on its back.
    public static Mesh Pod()
    {
        int pod = K(C.Pod); V[] S(float z, float s, float grow = 0) => Rect(.374f * s + grow, .286f * s + grow, .020f, 3).Select(p => new V(p.X, p.Y + Y, z)).ToArray();
        var m = Shell(new[] { (-.47f, .955f), (-.455f, 1f), (.515f, 1f), (.545f, .975f) }.Select(q => S(q.Item1, q.Item2)).ToList(), .004f, pod, Dk);
        foreach (var (z, mat) in new[] { (-.40f, Bl), (-.13f, Bl), (.14f, Bl), (.41f, Bl), (.475f, Tip) }) { float w = mat == Tip ? .007f : .011f; m.Add(Shell(new[] { S(z - w, 1, .0005f), S(z - w + .002f, 1, .008f), S(z + w - .002f, 1, .008f), S(z + w, 1, .0005f) }, .002f, mat, Dk)); }
        foreach (var (z, f, s, r) in new[] { (.530f, 1f, .955f, .0385f), (-.455f, -1f, .94f, .0330f) }) { var plate = Fan(S(z, s), V.UnitZ * f, Gm); for (int i = 0; i < 12; i++) { var h = At(i); plate = Cut(plate, new V(h.X, h.Y, z), -V.UnitZ * f, Circle(r, 16), -.03f, .03f).rest; } m.Add(plate); }
        for (int i = 0; i < 12; i++)
        {
            var c = At(i) with { Z = 0 }; V[] L(float r, float z) => Circle(r, 16).Select(p => c + new V(p.X, p.Y, z)).ToArray();
            m.Add(Shell(new[] { L(.0390f, -.44f), L(.0390f, Face) }, .0022f, St, Dk)); m.Add(Shell(new[] { L(.0395f, .531f), L(.0420f, .534f), L(.0420f, Face - .003f), L(.0405f, Face + .001f) }, .003f, Rb, Dk)); m.Add(Shell(new[] { L(.0335f, -.475f), L(.0335f, -.445f) }, .002f, Bn, Dk));
        }
        m.Add(Box(new V(0, -.052f, .02f), new V(.070f, .040f, .56f), .008f, pod)); m.Add(Box(new V(0, -.050f, -.325f), new V(.150f, .040f, .120f), .007f, Gm)); // spine and electronics
        foreach (float z in new[] { -.178f, .178f }) { m.Add(Lathe(new V(0, -.034f, z), V.UnitY, 12, St, (0, .018f), (.018f, .018f), (.022f, .011f), (.034f, .011f))); }
        m.Add(Pipe(.006f, 8, Rb, new V(0, -.032f, -.26f), new V(.03f, -.026f, -.31f), new V(.055f, -.030f, -.36f))); m.Add(Pipe(.006f, 8, Rb, new V(-.05f, -.048f, -.385f), new V(-.055f, -.060f, -.43f), new V(-.06f, -.085f, -.462f)));
        foreach (float k in new[] { -1f, 1f }) { m.Add(Box(new V(k * .189f, Y + .05f, .005f), new V(.005f, .070f, .19f), .0015f, Bl)); m.Add(Box(new V(k * .1885f, Y - .065f, .005f), new V(.004f, .016f, .19f), .001f, Tip)); foreach (float z in new[] { -.27f, .275f }) m.Add(Box(new V(k * .189f, Y, z), new V(.005f, .19f, .012f), .0015f, Gm)); }
        return m;
    }
}
