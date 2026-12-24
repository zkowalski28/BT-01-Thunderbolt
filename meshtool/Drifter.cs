using System.Linq;
using V = System.Numerics.Vector3;
using C = Bake.C;
using static Kit;

// The BM-6 Drifter: six mines that hang in the air under a balloon. A flat pod with six wells, open below; each canister carries its balloon rolled up under a white cap.
static class Drifter
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Tip = K(C.Tip), Rb = K(C.Rubber), PodC = K(C.Pod), Red = K(C.Red), Wh = K(C.White), Or = K(C.Wire), Cu = K(C.Copper), Op = K(C.Optic);
    public const float CanY = -.262f, Step = .222f; public static V At(int i) => new((i % 2 * 2 - 1) * .108f, CanY, (1 - i / 2) * Step);
    static V[] Loop(float z, float w, float h, float y) => Rect(w, h, .035f, 4).Select(p => new V(p.X, y + p.Y, z)).ToArray();
    public static Mesh Pod()
    {
        var m = new Mesh(); const float y = -.190f; // body with a rounded nose and tail
        var body = Shell(new[] { Loop(-.44f, .26f, .11f, y + .010f), Loop(-.41f, .38f, .180f, y), Loop(-.36f, .440f, .200f, y), Loop(-.111f, .440f, .200f, y), Loop(.111f, .440f, .200f, y), Loop(.36f, .440f, .200f, y), Loop(.42f, .38f, .180f, y), Loop(.47f, .25f, .10f, y + .012f) }.ToList(), .004f, PodC, Dk);
        for (int i = 0; i < 6; i++) { var h = At(i); body = Hole(body, new V(h.X, y - .100f, h.Z), V.UnitY, Circle(.0930f, 28), .012f, Gm, 0, .03f); m.Add(Lathe(new V(h.X, y - .1015f, h.Z), V.UnitY, 28, Gm, (.150f, .0932f), (0, .0932f), (0, .0985f), (.002f, .0985f))); }
        m.Add(body); m.Add(Fan(Loop(-.437f, .258f, .108f, y + .010f), -V.UnitZ, Gm)); m.Add(Fan(Loop(.467f, .248f, .098f, y + .012f), V.UnitZ, Gm));
        foreach (float z in new[] { -.385f, .372f }) m.Add(Shell(new[] { Loop(z - .010f, .444f, .204f, y), Loop(z + .010f, .444f, .204f, y) }.ToList(), .006f, Tip, Dk));
        foreach (float k in new[] { -1f, 1f }) for (int i = 0; i < 3; i++) { float z = (1 - i) * Step; m.Add(Box(new V(k * .2205f, y + .01f, z), new V(.004f, .085f, .100f), .0015f, Gm)); foreach (float a in new[] { -.040f, .040f }) foreach (float b in new[] { -.032f, .032f }) m.Add(Lathe(new V(k * .2225f, y + .01f + b, z + a), V.UnitX * k, 6, St, (0, .0045f), (.003f, .0045f), (.003f, 0))); }
        // helium bottle for topping up, along the back
        m.Add(Lathe(new V(.095f, -.072f, -.20f), V.UnitZ, 18, Wh, (0, .008f), (.010f, .024f), (.026f, .030f), (.260f, .030f), (.278f, .022f), (.288f, .010f))); m.Add(Pipe(.004f, 7, Cu, new V(.095f, -.072f, .086f), new V(.095f, -.072f, .110f), new V(.110f, -.080f, .150f), new V(.110f, -.096f, .165f)));
        m.Add(Box(new V(0, -.080f, 0), new V(.066f, .036f, .56f), .008f, Gm)); foreach (float z in new[] { -.178f, .178f }) { m.Add(Lathe(new V(0, -.063f, z), V.UnitY, 14, St, (0, .018f), (.033f, .018f), (.037f, .011f), (.063f, .011f))); }
        m.Add(Pipe(.007f, 8, Rb, new V(0, -.063f, -.26f), new V(-.03f, -.074f, -.33f), new V(-.06f, -.096f, -.38f))); return m;
    }
    // drawn upright round its middle; the balloon's lines meet at the ring on top
    public static Mesh Can()
    {
        var o = new V(0, -.125f, 0); var m = Lathe(o, V.UnitY, 28, Gm, (0, .030f), (.004f, .052f), (.018f, .076f), (.040f, .080f)); m.Add(Lathe(o, V.UnitY, 28, PodC, (.040f, .084f), (.200f, .084f))); m.Add(Lathe(o, V.UnitY, 28, Red, (.052f, .0846f), (.074f, .0846f)));
        m.Add(Lathe(o, V.UnitY, 28, Wh, (.200f, .084f), (.214f, .080f), (.230f, .056f), (.236f, .020f), (.236f, 0))); m.Add(Lathe(o, -V.UnitY, 18, Op, (-.001f, .030f), (.006f, .026f), (.011f, .014f), (.012f, 0)));
        for (int i = 0; i < 6; i++) { float a = i * System.MathF.PI / 3; var d = new V(System.MathF.Cos(a), 0, System.MathF.Sin(a)); m.Add(Lathe(o + d * .0835f + V.UnitY * .125f, d, 14, Gm, (0, .016f), (.004f, .016f), (.005f, .012f))); m.Add(Lathe(o + d * .0875f + V.UnitY * .125f, d, 12, Op, (0, .012f), (.002f, .007f), (.0024f, 0))); m.Add(Lathe(o + d * .058f + V.UnitY * .013f, -V.UnitY, 6, St, (0, .005f), (.004f, .005f), (.004f, 0))); }
        m.Add(Lathe(o + V.UnitY * .236f, V.UnitY, 12, St, (0, .012f), (.006f, .012f), (.008f, .006f), (.016f, .006f), (.018f, 0))); return m;
    }
    // Origin at the ring on the canister; two and a half metres across.
    public static Mesh Balloon()
    {
        const int n = 48; const float r = 1.22f, y = 2.75f; V P(float t, float k) { float a = t * 2 * System.MathF.PI, rib = 1 - .022f * (1 - System.MathF.Abs(System.MathF.Sin(a * 6))); return new V(System.MathF.Cos(a) * k * rib, 0, -System.MathF.Sin(a) * k * rib); }
        var loops = new System.Collections.Generic.List<V[]>(); for (int i = 1; i < 18; i++) { float e = i * System.MathF.PI / 18, k = r * System.MathF.Sin(e), h = -r * System.MathF.Cos(e); if (h < 0) h *= 1.18f; loops.Add(Enumerable.Range(0, n).Select(j => P((float)j / n, k) + V.UnitY * (y + h)).ToArray()); }
        var m = Solid(loops, PodC); int mid = 9; m.Add(Strip(new[] { loops[mid - 1], loops[mid] }.Select(l => l.Select(p => new V(p.X * 1.004f, p.Y, p.Z * 1.004f)).ToArray()).ToList(), Red)); m = Out(m, loops);
        for (int i = 0; i < 6; i++) { float a = (i + .5f) / 6; m.Add(Pipe(.006f, 5, Rb, V.Zero, P(a, .52f) + V.UnitY * (y - 1.31f))); }
        m.Add(Lathe(new V(0, y - 1.60f, 0), V.UnitY, 14, Rb, (0, .045f), (.02f, .055f), (.18f, .060f))); return m; // filling neck
    }
    public static Mesh Show() { var m = Pod(); for (int i = 0; i < 6; i++) { var a = At(i); m.Add(Can().Map(p => p + a)); } m.Add(Can().Map(p => p + new V(.6f, -.2f, 0))); m.Add(Balloon().Map(p => p * .25f + new V(1.6f, -.6f, -.4f))); return m; }
}
