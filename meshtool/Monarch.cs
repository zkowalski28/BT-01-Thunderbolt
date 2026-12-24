using System.Numerics;
using V = System.Numerics.Vector3;
using C = Bake.C;
using static Kit;

// The BR-16 Monarch: a rocket with an open cage of winged mines behind its nose. The mine's shape follows the photo the owner sent: one big wing, one small, a round body between them and a metal fuze on top.
static class Monarch
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Tip = K(C.Tip), Bn = K(C.Burnt), Olive = K(C.Primer), PodC = K(C.Pod);
    public const float Y = -.268f, R = .165f, Bay0 = -.06f, Bay1 = .66f; public const int Groups = 4, Each = 4;

    // Lies flat: thickness along Y, wings along X, fuze towards +Z. 32 cm from wing tip to wing tip.
    public static Mesh Mine(bool light = false)
    {
        var px = new (float x, float y)[] { (22, 112), (28, 92), (48, 83), (122, 98), (154, 92), (162, 78), (204, 78), (212, 88), (256, 60), (290, 53), (322, 62), (340, 84), (338, 112), (316, 150), (282, 187), (212, 190), (176, 190), (112, 187), (64, 154) };
        V[] Loop(float k, float y) => px.Select(p => new V((p.x - 185) * .001f * k, y, (135 - p.y) * .001f * k)).ToArray();
        var m = Solid(light ? new[] { Loop(.93f, -.012f), Loop(1, 0), Loop(.93f, .012f) } : new[] { Loop(.90f, -.013f), Loop(.985f, -.008f), Loop(1, 0), Loop(.985f, .008f), Loop(.90f, .013f) }, Olive);
        int n = light ? 8 : 16; var o = new V(-.004f, 0, 0);
        m.Add(Lathe(o, V.UnitZ, n, Olive, (-.068f, 0), (-.068f, .016f), (-.060f, .020f), (.052f, .021f), (.062f, .019f), (.062f, 0)));
        if (light) { m.Add(Lathe(o, V.UnitZ, n, St, (.060f, .022f), (.090f, .022f), (.092f, .010f), (.104f, .010f), (.104f, 0))); return m; }
        m.Add(Lathe(o, V.UnitZ, n, St, (.060f, .021f), (.070f, .021f), (.071f, .025f), (.078f, .025f), (.079f, .021f), (.082f, .021f), (.083f, .025f), (.090f, .025f), (.092f, .018f), (.092f, 0)));
        m.Add(Lathe(o, V.UnitZ, n, St, (.090f, .011f), (.103f, .011f), (.105f, .008f), (.105f, 0))); m.Add(Box(o + new V(.006f, 0, .099f), new V(.030f, .006f, .006f), .0015f, Gm));
        return m;
    }
    // four mines stood across the cage, every second one turned over; middle of the group at the origin
    public static Mesh Load()
    {
        var m = new Mesh(); for (int i = 0; i < Each; i++) { float z = (i - 1.5f) * .040f; bool over = i % 2 == 1; m.Add(Mine(true).Map(p => over ? new V(-p.X, -p.Z + .01f, -p.Y + z) : new V(p.X, p.Z - .01f, -p.Y + z)).Map(p => p * new V(.97f, .97f, 1))); }
        return m;
    }
    public static float Group(int i) => Bay0 + (Bay1 - Bay0) * (i + .5f) / Groups;
    // Nose towards +Z, 2.2 m long.
    public static Mesh Rocket()
    {
        var m = new Mesh(); const int n = 24;
        m.Add(Lathe(V.Zero, V.UnitZ, n, Bn, (-1.02f, .030f), (-1.10f, .082f), (-1.10f, .090f), (-1.00f, .060f)));
        m.Add(Lathe(V.Zero, V.UnitZ, n, Gm, (-1.02f, 0), (-1.02f, .100f), (-.98f, .118f))); m.Add(Lathe(V.Zero, V.UnitZ, n, PodC, (-.98f, .118f), (-.24f, .118f), (-.12f, R), (Bay0, R), (Bay0, 0)));
        foreach (float z in new[] { -.90f, -.34f }) m.Add(Lathe(V.Zero, V.UnitZ, n, Gm, (z, .1185f), (z + .004f, .122f), (z + .036f, .122f), (z + .040f, .1185f)));
        m.Add(Lathe(V.Zero, V.UnitZ, n, Tip, (-.110f, R + .001f), (-.075f, R + .001f)));
        // the cage: a core, five frames and eight rails
        m.Add(Lathe(V.Zero, V.UnitZ, 10, Dk, (Bay0, .020f), (Bay1, .020f))); for (int i = 1; i < Groups; i++) { float z = Bay0 + (Bay1 - Bay0) * i / Groups; var ring = new V[25]; for (int k = 0; k < 25; k++) { double a = k * Math.PI / 12; ring[k] = new V((float)Math.Cos(a) * (R - .010f), (float)Math.Sin(a) * (R - .010f), z); } m.Add(Pipe(.010f, 6, Gm, ring).Map(p => p, true)); }
        for (int i = 0; i < 8; i++) { double a = Math.PI / 8 + i * Math.PI / 4; m.Add(Pipe(.0065f, 6, Gm, new V((float)Math.Cos(a) * (R - .005f), (float)Math.Sin(a) * (R - .005f), Bay0 - .004f), new V((float)Math.Cos(a) * (R - .005f), (float)Math.Sin(a) * (R - .005f), Bay1 + .004f))); }
        m.Add(Lathe(V.Zero, V.UnitZ, n, PodC, (Bay1, 0), (Bay1, R), (.72f, R))); m.Add(Lathe(V.Zero, V.UnitZ, n, Tip, (.72f, R), (.75f, R - .0005f)));
        m.Add(Lathe(V.Zero, V.UnitZ, n, Gm, (.75f, R - .001f), (.84f, .152f), (.93f, .126f), (1.01f, .090f), (1.06f, .056f), (1.09f, .024f), (1.10f, 0)));
        for (int i = 0; i < 4; i++) { float a = 45 + 90 * i; double q = a * Math.PI / 180; var o = new V((float)Math.Cos(q), (float)Math.Sin(q), 0); m.Add(Box(o * .180f + new V(0, 0, -.82f), new V(.130f, .008f, .24f), .003f, Dk, 0, 0, a)); }
        return m;
    }
    public static Mesh Full() { var m = Rocket(); for (int i = 0; i < Groups; i++) { float z = Group(i); m.Add(Load().Map(p => p + new V(0, 0, z))); } return m; }
    public static Mesh Rack()
    {
        var m = new Mesh(); m.Add(Box(new V(0, -.052f, 0), new V(.074f, .046f, .90f), .009f, PodC));
        foreach (float z in new[] { -.178f, .178f }) m.Add(Lathe(new V(0, -.034f, z), V.UnitY, 12, St, (0, .018f), (.018f, .018f), (.022f, .011f), (.034f, .011f)));
        // two saddles, one on the motor and one behind the nose, each with sway braces
        foreach (var (z, r) in new[] { (-.34f, .122f), (.40f, R) }) { float top = Y + r; m.Add(Box(new V(0, (top - .070f) / 2 - .002f, z), new V(.060f, -.070f - top + .016f, .070f), .005f, Gm)); foreach (float s in new[] { -1f, 1f }) m.Add(Pipe(.008f, 8, St, new V(s * .030f, -.066f, z), new V(s * .075f, -.074f, z), new V(s * r * .58f, Y + r * .83f, z))); }
        return m;
    }
    public static Mesh Show() { var m = Rack(); m.Add(Full().Map(p => p + new V(0, Y, 0))); m.Add(Mine().Map(p => p + new V(.75f, -.3f, .3f))); return m; }
}
