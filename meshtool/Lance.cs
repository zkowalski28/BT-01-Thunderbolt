using V = System.Numerics.Vector3;
using C = Bake.C;
using static Kit;

// The LN-2 Lance: a laser pod. A ball with a wide lens turns in the nose, behind it a rib cage shows the copper coils of the pump, then the battery drum, the cooler with its fins and a fan in the tail.
static class Lance
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Bl = K(C.Blade), Tip = K(C.Tip), Op = K(C.Optic), Rb = K(C.Rubber), PodC = K(C.Pod), Red = K(C.Red), Cu = K(C.Copper), Wh = K(C.White);
    public const float R = .150f, Eye = .128f; public static readonly V At = new(0, -.240f, 0), Ball = new(0, -.240f, .800f);
    public static Mesh Pod()
    {
        var m = new Mesh(); const int n = 32; var a = At; V F = V.UnitZ;
        // battery drum and cooler, one smooth skin; the front end is a collar round the ball
        m.Add(Lathe(a, F, n, PodC, (-.800f, .096f), (-.770f, .112f), (-.620f, R - .010f), (-.560f, R), (.060f, R), (.072f, R - .006f))); m.Add(Lathe(a, F, n, Dk, (-.740f, 0), (-.740f, .088f), (-.780f, .090f), (-.800f, .096f)));
        m.Add(Lathe(a, F, n, PodC, (.418f, R - .006f), (.430f, R), (.720f, R), (.800f, .146f), (.812f, .140f))); m.Add(Lathe(a, F, n, Dk, (.812f, .140f), (.700f, .134f), (.700f, 0)));
        // the cage: twelve ribs over three thick copper coils on a dark core
        m.Add(Lathe(a, F, n, Dk, (.060f, R - .008f), (.066f, .070f), (.424f, .070f), (.430f, R - .008f))); foreach (float z in new[] { .125f, .245f, .365f }) { for (int i = -2; i <= 2; i++) m.Add(Lathe(a + new V(0, 0, z + i * .0165f), F, 20, Cu, (-.008f, .100f), (0, .110f), (.008f, .100f))); m.Add(Lathe(a + new V(0, 0, z), F, 24, Wh, (.044f, .070f), (.044f, .094f), (.052f, .094f), (.052f, .070f))); }
        for (int i = 0; i < 12; i++) { float q = i * MathF.PI / 6; var o = new V(MathF.Cos(q), MathF.Sin(q), 0); m.Add(Box(a + o * (R - .007f) + new V(0, 0, .245f), new V(.014f, .012f, .372f), .002f, Gm, 0, 0, q)); }
        foreach (float z in new[] { -.53f, -.10f, .035f, .455f, .66f }) m.Add(Lathe(a + new V(0, 0, z), F, n, Bl, (-.007f, R), (-.006f, R + .003f), (.006f, R + .003f), (.007f, R)));
        m.Add(Lathe(a, F, n, Tip, (.690f, R + .0008f), (.712f, R + .0008f)));
        // cooling fins on both sides of the tail half
        for (int i = 0; i < 15; i++) foreach (float k in new[] { -1f, 1f }) m.Add(Box(a + new V(k * (R + .002f), 0, -.475f + i * .024f), new V(.036f, .150f, .006f), .0015f, Gm)); foreach (float k in new[] { -1f, 1f }) foreach (float y in new[] { -.060f, .060f }) m.Add(Pipe(.006f, 8, St, a + new V(k * (R + .012f), y, -.49f), a + new V(k * (R + .012f), y, -.125f)));
        // fan ring and its guard
        for (int i = 0; i < 7; i++) { float q = i * MathF.Tau / 7; var o = new V(MathF.Cos(q), MathF.Sin(q), 0); m.Add(Box(a + o * .052f + new V(0, 0, -.757f), new V(.068f, .030f, .003f), .001f, Bl, .5f, 0, q)); } m.Add(Lathe(a + new V(0, 0, -.775f), F, 14, Gm, (0, 0), (0, .020f), (.030f, .024f), (.036f, .024f))); foreach (float q in new[] { 0f, MathF.PI / 2 }) m.Add(Box(a + new V(0, 0, -.795f), new V(.186f, .008f, .004f), .001f, St, 0, 0, q));
        // hooks, warning plates, the thick cable forward to the coils
        m.Add(Box(new V(0, -.072f, 0), new V(.080f, .050f, .62f), .009f, PodC)); foreach (float z in new[] { -.178f, .178f }) m.Add(Lathe(new V(0, -.048f, z), V.UnitY, 12, St, (0, .018f), (.026f, .018f), (.030f, .011f), (.048f, .011f)));
        foreach (float k in new[] { -1f, 1f }) { m.Add(Pipe(.011f, 10, Rb, a + new V(k * .050f, .144f, -.060f), a + new V(k * .072f, .150f, .02f), a + new V(k * .080f, .142f, .20f), a + new V(k * .074f, .148f, .42f), a + new V(k * .058f, .140f, .50f))); m.Add(Box(a + new V(k * (R + .001f), .012f, .555f), new V(.003f, .046f, .090f), .001f, Red)); m.Add(Lathe(a + new V(k * .090f, -.119f, .575f), V.Normalize(new V(k * .090f, -.119f, 0)), 14, Gm, (0, .019f), (.004f, .019f), (.005f, .015f), (.005f, 0))); }
        return m;
    }
    // drawn round its middle, looking along +Z
    public static Mesh Head()
    {
        var m = Lathe(new V(0, 0, -Eye), V.UnitZ, 32, Gm, Enumerable.Range(0, 17).Select(i => { float a = i / 16f * 2.36f; return (Eye - Eye * MathF.Cos(a), Eye * MathF.Sin(a)); }).ToArray()); float f = Eye * -MathF.Cos(2.36f), r = Eye * MathF.Sin(2.36f);
        m.Add(Lathe(new V(0, 0, f - .012f), V.UnitZ, 32, Bl, (0, r), (.014f, r), (.022f, .078f), (.016f, .070f))); m.Add(Lathe(new V(0, 0, f + .002f), V.UnitZ, 28, Op, (0, .071f), (.003f, .071f), (.010f, .048f), (.013f, 0)));
        for (int i = 0; i < 8; i++) { float q = (i + .5f) * MathF.PI / 4; m.Add(Lathe(new V(MathF.Cos(q) * .084f, MathF.Sin(q) * .084f, f + .002f), V.UnitZ, 6, St, (0, .005f), (.005f, .005f), (.005f, 0))); }
        return m;
    }
    public static Mesh Show() { var m = Pod(); m.Add(Head().Map(p => p + Ball)); return m; }
}
