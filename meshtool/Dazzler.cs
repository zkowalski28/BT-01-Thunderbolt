using V = System.Numerics.Vector3;
using C = Bake.C;
using static Kit;

// The DZ-1 Dazzler: a short pod with a ball turret under its nose. A yoke turns the ball round, the ball tips up and down, and the lens throws a beam at heat-seeking missiles.
static class Dazzler
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Bl = K(C.Blade), Tip = K(C.Tip), Op = K(C.Optic), Rb = K(C.Rubber), PodC = K(C.Pod), Red = K(C.Red);
    public const float R = .098f; public static readonly V Yoke = new(0, -.262f, .20f), Ball = new(0, -.392f, .20f);
    public static Mesh Pod()
    {
        V[] S(float z, float s, float grow = 0) => Rect(.264f * s + grow, .172f * s + grow, .045f * s, 4).Select(p => new V(p.X, p.Y - .172f, z)).ToArray();
        var m = Shell(new[] { (-.47f, .62f), (-.455f, .70f), (-.34f, 1f), (.33f, 1f), (.42f, .84f), (.45f, .66f) }.Select(q => S(q.Item1, q.Item2)).ToList(), .004f, PodC, Dk); m.Add(Fan(S(-.47f, .62f), -V.UnitZ, Gm)); m.Add(Fan(S(.45f, .66f), V.UnitZ, PodC));
        foreach (float z in new[] { -.30f, -.02f }) m.Add(Shell(new[] { S(z - .009f, 1, .0005f), S(z - .007f, 1, .007f), S(z + .007f, 1, .007f), S(z + .009f, 1, .0005f) }, .002f, Bl, Dk));
        for (int i = 0; i < 9; i++) foreach (float k in new[] { -1f, 1f }) m.Add(Box(new V(k * .139f, -.172f, -.255f + i * .024f), new V(.016f, .100f, .005f), .001f, Gm)); // cooling fins on both flanks
        m.Add(Lathe(Yoke + new V(0, .012f, 0), -V.UnitY, 24, Gm, (0, .120f), (.004f, .124f), (.016f, .124f), (.020f, .112f), (.020f, 0))); // the turret ring
        m.Add(Box(new V(0, -.064f, .02f), new V(.070f, .050f, .52f), .008f, PodC)); foreach (float z in new[] { -.178f, .178f }) m.Add(Lathe(new V(0, -.040f, z), V.UnitY, 12, St, (0, .018f), (.018f, .018f), (.022f, .011f), (.040f, .011f)));
        foreach (float k in new[] { -1f, 1f }) { m.Add(Box(new V(k * .1325f, -.172f, .13f), new V(.003f, .062f, .13f), .001f, Bl)); m.Add(Box(new V(k * .1345f, -.123f, .13f), new V(.002f, .012f, .13f), .0005f, Tip)); }
        // four small warning eyes, two looking ahead and two behind
        foreach (float k in new[] { -1f, 1f }) { m.Add(Lathe(new V(k * .050f, -.160f, .448f), V.Normalize(new V(k * .5f, 0, 1)), 12, Gm, (0, .021f), (.014f, .021f), (.017f, .017f))); m.Add(Lathe(new V(k * .058f, -.160f, .463f), V.Normalize(new V(k * .5f, 0, 1)), 12, Op, (0, .016f), (.006f, .012f), (.008f, 0))); m.Add(Lathe(new V(k * .046f, -.160f, -.468f), V.Normalize(new V(k * .5f, 0, -1)), 12, Op, (0, .016f), (.010f, .013f), (.013f, 0))); }
        m.Add(Pipe(.006f, 8, Rb, new V(.03f, -.082f, -.22f), new V(.05f, -.066f, -.30f), new V(.045f, -.095f, -.37f), new V(.04f, -.118f, -.40f)));
        return m;
    }
    // drawn round its own pivot, the turret ring; two arms go down past the ball
    public static Mesh Arms()
    {
        var m = Lathe(new V(0, -.004f, 0), -V.UnitY, 24, PodC, (0, .110f), (.018f, .110f), (.030f, .098f), (.030f, 0));
        foreach (float k in new[] { -1f, 1f }) { m.Add(Box(new V(k * .110f, -.082f, 0), new V(.018f, .130f, .070f), .005f, PodC)); m.Add(Lathe(new V(k * .101f, -.130f, 0), new V(k, 0, 0), 18, PodC, (0, .046f), (.018f, .046f), (.022f, .040f))); m.Add(Lathe(new V(k * .123f, -.130f, 0), new V(k, 0, 0), 12, St, (0, .020f), (.004f, .018f), (.004f, 0))); }
        return m;
    }
    // drawn round its middle, looking along +Z: a big lens for the beam and a small one for its own camera
    public static Mesh Eye()
    {
        var m = Lathe(new V(0, 0, -R), V.UnitZ, 28, Gm, Enumerable.Range(0, 15).Select(i => { float a = i / 14f * 2.42f; return (R - R * MathF.Cos(a), R * MathF.Sin(a)); }).ToArray()); float f = R * -MathF.Cos(2.42f), r = R * MathF.Sin(2.42f);
        m.Add(Lathe(new V(0, 0, f - .010f), V.UnitZ, 28, Bl, (0, r - .002f), (.012f, r - .002f), (.017f, .056f), (.017f, 0))); m.Add(Lathe(new V(0, 0, f + .004f), V.UnitZ, 24, Op, (0, .046f), (.004f, .046f), (.009f, .030f), (.0105f, 0)));
        m.Add(Lathe(new V(0, .070f, .062f), V.UnitZ, 12, Gm, (0, .017f), (.030f, .017f), (.032f, .013f), (.028f, .012f))); m.Add(Lathe(new V(0, .070f, .090f), V.UnitZ, 12, Op, (0, .012f), (.002f, 0)));
        return m;
    }
    public static Mesh Show() { var m = Pod(); m.Add(Arms().Map(p => p + Yoke)); m.Add(Eye().Map(p => p + Ball)); return m; }
}
