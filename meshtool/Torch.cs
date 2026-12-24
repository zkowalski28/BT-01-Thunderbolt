using V = System.Numerics.Vector3;
using C = Bake.C;
using static Kit;

// The FB-3 Torch: a thin-skinned tank of jellied fuel without fins. Two of them side by side under a rack.
static class Torch
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Bl = K(C.Blade), Tip = K(C.Tip), Rb = K(C.Rubber), Bn = K(C.Burnt), Wh = K(C.White), PodC = K(C.Pod);
    public const float R = .130f, X = .150f, Y = -.265f;
    public static V At(int i) => new((i == 0 ? -1 : 1) * X, Y, .02f);

    // Nose towards +Z, middle at the origin, 1.44 m long: two spun ends on a seamed drum, a filler cap, an igniter at each end.
    public static Mesh Canister()
    {
        var m = new Mesh(); var z0 = new V(0, 0, -.72f); const int n = 22;
        m.Add(Lathe(z0, V.UnitZ, n, Gm, (0, 0), (0, .020f), (.022f, .024f), (.024f, .034f))); m.Add(Lathe(z0, V.UnitZ, n, PodC, (.024f, .034f), (.05f, .062f), (.12f, .098f), (.22f, .121f), (.34f, R), (.40f, R)));
        m.Add(Lathe(z0, V.UnitZ, n, Tip, (.40f, R + .0006f), (.44f, R + .0006f))); m.Add(Lathe(z0, V.UnitZ, n, PodC, (.44f, R), (1.00f, R))); m.Add(Lathe(z0, V.UnitZ, n, Bn, (1.00f, R + .0006f), (1.05f, R + .0006f)));
        m.Add(Lathe(z0, V.UnitZ, n, PodC, (1.05f, R), (1.10f, R), (1.22f, .121f), (1.32f, .098f), (1.39f, .062f), (1.416f, .034f))); m.Add(Lathe(z0, V.UnitZ, n, Gm, (1.416f, .034f), (1.418f, .024f), (1.44f, .020f), (1.44f, 0)));
        foreach (float z in new[] { .345f, .72f, 1.095f }) m.Add(Lathe(z0, V.UnitZ, n, Bl, (z - .008f, R), (z - .006f, R + .004f), (z + .006f, R + .004f), (z + .008f, R))); // welded seams
        m.Add(Lathe(new V(0, R - .004f, .19f), V.UnitY, 12, St, (0, .026f), (.010f, .026f), (.013f, .020f), (.013f, 0))); foreach (float z in new[] { -.178f, .178f }) m.Add(Box(new V(0, R + .006f, z), new V(.016f, .022f, .034f), .004f, St));
        return m;
    }
    public static Mesh Rack()
    {
        var m = new Mesh(); m.Add(Box(new V(0, -.052f, 0), new V(.074f, .046f, .82f), .009f, PodC));
        foreach (float z in new[] { -.178f, .178f })
        {
            m.Add(Lathe(new V(0, -.034f, z), V.UnitY, 12, St, (0, .018f), (.018f, .018f), (.022f, .011f), (.034f, .011f))); m.Add(Box(new V(0, -.088f, z), new V(.38f, .030f, .062f), .006f, Gm));
            foreach (float k in new[] { -1f, 1f }) { m.Add(Box(new V(k * X, -.106f, z), new V(.034f, .026f, .050f), .004f, Dk)); foreach (float s in new[] { -1f, 1f }) m.Add(Pipe(.007f, 8, St, new V(k * X + s * .036f, -.100f, z), new V(k * X + s * .070f, -.118f, z), new V(k * X + s * .073f, -.153f, z))); }
        }
        foreach (float k in new[] { -1f, 1f }) m.Add(Pipe(.0055f, 8, Rb, new V(k * .030f, -.066f, -.30f), new V(k * .08f, -.090f, -.36f), new V(k * .13f, -.115f, -.42f), new V(k * X, -.150f, -.46f))); m.Add(Box(new V(0, -.056f, .43f), new V(.050f, .034f, .060f), .006f, Gm));
        return m;
    }
    public static Mesh Show() { var m = Rack(); for (int i = 0; i < 2; i++) { var c = At(i); m.Add(Canister().Map(p => p + c)); } return m; }
}
