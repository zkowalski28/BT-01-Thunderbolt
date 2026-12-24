using V = System.Numerics.Vector3;
using C = Bake.C;
using static Kit;

// The LC-9 Zipper: a tow rocket under a bin with 90 m of folded explosive cord. Two of them side by side under a rack.
static class Zipper
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Bl = K(C.Blade), Tip = K(C.Tip), Bn = K(C.Burnt), Cord = K(C.Primer), PodC = K(C.Pod);
    public const float X = .140f, Y = -.415f; public static V At(int i) => new((i == 0 ? -1 : 1) * X, Y, .05f);

    // Nose towards +Z, middle at the origin, 1.5 m long: blunt nose, motor tube, three nozzles turned outwards, four fins, a tow ring.
    public static Mesh Rocket()
    {
        var m = new Mesh(); var z0 = new V(0, 0, -.75f); const int n = 18; const float R = .062f;
        m.Add(Lathe(z0, V.UnitZ, n, Gm, (.06f, 0), (.06f, .040f), (.12f, .052f), (.16f, R))); m.Add(Lathe(z0, V.UnitZ, n, PodC, (.16f, R), (1.02f, R))); m.Add(Lathe(z0, V.UnitZ, n, Tip, (1.02f, R + .0006f), (1.07f, R + .0006f)));
        m.Add(Lathe(z0, V.UnitZ, n, Gm, (1.07f, R), (1.09f, .074f), (1.34f, .074f), (1.44f, .058f), (1.49f, .030f), (1.50f, 0)));
        for (int i = 0; i < 3; i++) { double a = i * Math.PI * 2 / 3 + Math.PI / 2; var o = new V((float)Math.Cos(a), (float)Math.Sin(a), 0); m.Add(Lathe(new V(0, 0, -.62f) + o * .034f, V.Normalize(o * .55f - V.UnitZ), 12, Bn, (0, .016f), (.05f, .017f), (.085f, .025f), (.085f, .020f), (.05f, .010f), (.05f, 0))); }
        for (int i = 0; i < 4; i++) { float a = 45 + 90 * i; double q = a * Math.PI / 180; var o = new V((float)Math.Cos(q), (float)Math.Sin(q), 0); m.Add(Box(o * .108f + new V(0, 0, -.44f), new V(.096f, .006f, .17f), .002f, Dk, 0, 0, a)); }
        m.Add(Pipe(.006f, 8, St, new V(-.022f, 0, -.70f), new V(-.022f, 0, -.76f), new V(0, 0, -.785f), new V(.022f, 0, -.76f), new V(.022f, 0, -.70f)));
        return m;
    }
    public static Mesh Rack()
    {
        var m = new Mesh(); m.Add(Box(new V(0, -.052f, 0), new V(.074f, .046f, .90f), .009f, PodC));
        foreach (float z in new[] { -.178f, .178f }) { m.Add(Lathe(new V(0, -.034f, z), V.UnitY, 12, St, (0, .018f), (.018f, .018f), (.022f, .011f), (.034f, .011f))); m.Add(Box(new V(0, -.085f, z), new V(.26f, .026f, .062f), .006f, Gm)); }
        foreach (float k in new[] { -1f, 1f })
        {
            float x = k * X; m.Add(Box(new V(x, -.195f, 0), new V(.212f, .200f, 1.18f), .016f, PodC)); // the bin
            foreach (float z in new[] { -.40f, 0f, .40f }) m.Add(Box(new V(x, -.195f, z), new V(.218f, .208f, .026f), .006f, Gm)); // straps
            m.Add(Box(new V(x, -.195f, .592f), new V(.176f, .164f, .014f), .004f, Gm)); foreach (float s in new[] { -1f, 1f }) foreach (float t in new[] { -1f, 1f }) m.Add(Lathe(new V(x + s * .073f, -.195f + t * .067f, .597f), V.UnitZ, 8, St, (0, .007f), (.007f, .007f), (.007f, 0)));
            // the open back with the cord lying in folds
            m.Add(Box(new V(x, -.195f, -.592f), new V(.174f, .162f, .008f), .002f, Dk));
            for (int r = 0; r < 5; r++) { float y = -.253f + r * .029f; m.Add(Pipe(.0115f, 8, Cord, new V(x - .069f, y, -.598f), new V(x + .069f, y, -.598f))); if (r < 4) { float e = r % 2 == 0 ? 1 : -1; m.Add(Pipe(.0115f, 8, Cord, new V(x + e * .069f, y, -.598f), new V(x + e * .078f, y + .0145f, -.598f), new V(x + e * .069f, y + .029f, -.598f))); } }
            m.Add(Pipe(.0115f, 8, Cord, new V(x + k * -.069f, -.253f, -.598f), new V(x + k * -.08f, -.285f, -.655f), new V(x, -.350f, -.735f), new V(x, Y, -.742f)));
            foreach (float z in new[] { -.22f, .33f }) { m.Add(Box(new V(x, -.322f, z), new V(.060f, .062f, .060f), .005f, Dk)); foreach (float s in new[] { -1f, 1f }) m.Add(Pipe(.007f, 8, St, new V(x + s * .026f, -.300f, z), new V(x + s * .062f, -.345f, z), new V(x + s * .069f, -.398f, z))); }
        }
        return m;
    }
    public static Mesh Show() { var m = Rack(); for (int i = 0; i < 2; i++) { var c = At(i); m.Add(Rocket().Map(p => p + c)); } return m; }
}
