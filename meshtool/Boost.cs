using V = System.Numerics.Vector3;
using C = Bake.C;
using static Kit;

// Boost bottles: two solid rocket motors in a cradle under the wing. They push the helicopter forward for a few seconds.
static class Boost
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Bl = K(C.Blade), Tip = K(C.Tip), Rb = K(C.Rubber), Bn = K(C.Burnt);
    public const float R = .082f, X = .100f, Y = -.215f, Back = -.665f; // bottle radius, half the distance between them, height, nozzle mouth
    public static Mesh Pod()
    {
        var m = new Mesh(); const int n = 24;
        foreach (float k in new[] { -1f, 1f })
        {
            var c = new V(k * X, Y, 0);
            m.Add(Lathe(c, V.UnitZ, n, K(C.Pod), (-.50f, R * .80f), (-.485f, R * .93f), (-.46f, R), (.42f, R))); m.Add(Lathe(c, V.UnitZ, n, Tip, (.30f, R + .0006f), (.35f, R + .0006f))); m.Add(Lathe(c, V.UnitZ, n, Bn, (-.40f, R + .0006f), (-.36f, R + .0006f)));
            m.Add(Lathe(c, V.UnitZ, n, Gm, (.42f, R), (.50f, R * .93f), (.57f, R * .74f), (.62f, R * .48f), (.645f, R * .20f), (.65f, .002f)));
            m.Add(Lathe(c, V.UnitZ, n, Gm, (-.535f, .030f), (-.53f, .050f), (-.50f, R * .80f))); // rear cap
            m.Add(Lathe(c, V.UnitZ, 20, Bn, (-.53f, .001f), (-.53f, .012f), (-.545f, .018f), (-.60f, .038f), (Back, .055f), (Back, .060f), (-.60f, .044f), (-.545f, .028f), (-.530f, .026f))); // bell, outside then inside
            for (int i = 0; i < 8; i++) { float a = i * MathF.PI / 4; m.Add(Lathe(c + new V(MathF.Cos(a) * .056f, MathF.Sin(a) * .056f, -.512f), -V.UnitZ, 6, St, (0, .006f), (.010f, .006f))); }
            m.Add(Pipe(.0045f, 6, Rb, c + new V(0, .040f, -.522f), c + new V(0, .075f, -.535f), c + new V(-k * .02f, R + .012f, -.47f), new V(k * .045f, -.112f, -.30f))); // igniter lead
        }
        foreach (float z in new[] { -.27f, .24f }) // two clamps, each a plate with a strap round both bottles
        {
            m.Add(Box(new V(0, -.118f, z), new V(.230f, .034f, .050f), .006f, Gm)); m.Add(Box(new V(0, Y, z), new V(.026f, .19f, .046f), .004f, Gm));
            foreach (float k in new[] { -1f, 1f }) { var c = new V(k * X, Y, z); V[] L(float r, float dz) => Circle(r, n).Select(p => c + new V(p.X, p.Y, dz)).ToArray(); m.Add(Shell(new[] { L(R + .0005f, -.020f), L(R + .006f, -.018f), L(R + .006f, .018f), L(R + .0005f, .020f) }, .002f, Bl, Dk)); m.Add(Box(c + new V(k * (R + .008f), 0, 0), new V(.014f, .030f, .022f), .003f, St)); }
        }
        m.Add(Box(new V(0, -.079f, -.01f), new V(.070f, .050f, .66f), .010f, K(C.Pod)));
        foreach (float z in new[] { -.178f, .178f }) { m.Add(Lathe(new V(0, -.056f, z), V.UnitY, 12, St, (0, .018f), (.030f, .018f), (.034f, .011f), (.056f, .011f))); }
        m.Add(Box(new V(0, -.078f, -.37f), new V(.060f, .040f, .07f), .006f, Gm)); return m;
    }
}
