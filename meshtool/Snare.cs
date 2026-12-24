using V = System.Numerics.Vector3;
using C = Bake.C;
using static Kit;

// The NT-4 Snare: four net shells in a square launcher. Each barrel is an eight-sided box with a flared mouth; the shells look out of it with their orange petal noses.
static class Snare
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Bl = K(C.Blade), Tip = K(C.Tip), Rb = K(C.Rubber), PodC = K(C.Pod), Red = K(C.Red), Belt = K(C.Belt), Wh = K(C.White), Or = K(C.Wire);
    public const float Y = -.232f, Step = .172f; public static V At(int i) => new((i % 2 - .5f) * Step, Y + (i < 2 ? .5f : -.5f) * Step, .20f);
    static V[] Oct(V c, float half, float cut, float z) { float h = half, q = half - cut; return new[] { (h, -q), (h, q), (q, h), (-q, h), (-h, q), (-h, -q), (-q, -h), (q, -h) }.Select(p => new V(c.X + p.Item1, c.Y + p.Item2, z)).ToArray(); }
    public static Mesh Pod()
    {
        var m = new Mesh(); for (int i = 0; i < 4; i++)
        {
            var c = At(i); m.Add(Shell(new[] { Oct(c, .079f, .020f, -.36f), Oct(c, .079f, .020f, .375f), Oct(c, .084f, .022f, .390f), Oct(c, .084f, .022f, .415f) }, .0045f, PodC, Dk));
            m.Add(Fan(Oct(c, .076f, .019f, -.10f), V.UnitZ, Dk)); m.Add(Lathe(new V(c.X, c.Y, -.36f), -V.UnitZ, 24, Gm, (-.004f, .070f), (.012f, .070f), (.030f, .052f), (.036f, .018f), (.052f, .018f), (.054f, 0))); // breech
            m.Add(Pipe(.0045f, 6, Rb, new V(c.X, c.Y, -.410f), new V(c.X * .9f, c.Y + (i < 2 ? -.02f : .02f), -.440f), new V(c.X * .3f, Y, -.425f), new V(0, Y, -.385f)));
            float k = MathF.Sign(c.X); m.Add(Box(new V(c.X + k * .0805f, c.Y, .10f), new V(.003f, .060f, .110f), .001f, i % 2 == 0 ? Tip : Bl));
        }
        m.Add(Box(new V(0, Y, -.375f), new V(.090f, .070f, .040f), .006f, Bl)); // the box all firing leads go to
        foreach (float z in new[] { -.300f, -.02f, .270f }) { foreach (float k in new[] { -1f, 1f }) { m.Add(Box(new V(k * .170f, Y, z), new V(.012f, .345f, .030f), .003f, Gm)); m.Add(Box(new V(0, Y + k * .170f, z), new V(.345f, .012f, .030f), .003f, Gm)); foreach (float e in new[] { -.13f, 0f, .13f }) m.Add(Lathe(new V(k * .175f, Y + e, z), V.UnitX * k, 6, St, (0, .006f), (.005f, .006f), (.005f, 0))); } }
        foreach (float k in new[] { -1f, 1f }) m.Add(Pipe(.006f, 8, St, new V(k * .176f, Y + .12f, -.28f), new V(k * .194f, Y + .12f, -.26f), new V(k * .194f, Y + .12f, -.07f), new V(k * .176f, Y + .12f, -.05f))); // carrying handles
        m.Add(Box(new V(0, -.068f, 0), new V(.080f, .034f, .58f), .008f, PodC)); foreach (float z in new[] { -.178f, .178f }) { m.Add(Lathe(new V(0, -.053f, z), V.UnitY, 14, St, (0, .018f), (.026f, .018f), (.030f, .011f), (.053f, .011f))); }
        return m;
    }
    // drawn round its middle, nose along +Z
    public static Mesh Shell4()
    {
        var m = Lathe(new V(0, 0, -.18f), V.UnitZ, 24, Gm, (0, 0), (0, .050f), (.012f, .062f), (.060f, .064f)); m.Add(Lathe(new V(0, 0, -.18f), V.UnitZ, 24, PodC, (.060f, .064f), (.250f, .064f))); m.Add(Lathe(new V(0, 0, -.18f), V.UnitZ, 24, Tip, (.215f, .0648f), (.240f, .0648f)));
        m.Add(Lathe(new V(0, 0, -.18f), V.UnitZ, 24, Or, (.250f, .064f), (.300f, .060f), (.345f, .042f), (.365f, .016f), (.368f, 0))); for (int i = 0; i < 6; i++) { float q = i * MathF.PI / 3; var o = new V(MathF.Cos(q), MathF.Sin(q), 0); m.Add(Pipe(.0022f, 5, Dk, o * .064f + new V(0, 0, .070f), o * .0605f + new V(0, 0, .120f), o * .0425f + new V(0, 0, .165f), o * .016f + new V(0, 0, .186f))); } // seams between the petals
        return m;
    }
    public static Mesh Dye() => Box(V.Zero, new V(.1f, .1f, .1f), 0, Belt);
    public static Mesh Show() { var m = Pod(); for (int i = 0; i < 4; i++) { var a = At(i); m.Add(Shell4().Map(p => p + a)); } return m; }
}
