using V = System.Numerics.Vector3;
using C = Bake.C;
using static Kit;

// The TD-4 towed decoy: a slim pod with a cable reel behind a mesh window, and the finned decoy that rides in its open tail until it is let out.
static class Decoy
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Bl = K(C.Blade), Tip = K(C.Tip), Olive = K(C.Pod), Red = K(C.Red), Belt = K(C.Belt);
    public const float Y = -.205f; public static readonly V Seat = new(0, Y, -.52f);
    public static Mesh Pod()
    {
        var m = new Mesh(); var c = new V(0, Y, 0);
        // the shell: rounded nose, body, and a tail tube that is open behind
        m.Add(Lathe(c + new V(0, 0, .58f), -V.UnitZ, 24, Olive, (0, .004f), (.012f, .036f), (.040f, .066f), (.090f, .094f), (.150f, .106f), (.420f, .106f)));
        m.Add(Lathe(c + new V(0, 0, .16f), -V.UnitZ, 24, Gm, (0, .106f), (.004f, .1105f), (.036f, .1105f), (.040f, .106f)));
        m.Add(Shell(new[] { (.125f, .106f), (-.180f, .106f), (-.300f, .096f), (-.520f, .090f), (-.528f, .087f) }.Select(k => Circle(k.Item2, 24).Select(q => new V(q.X, Y + q.Y, k.Item1)).ToArray()).ToList(), .008f, Olive, Dk)); // dark inside, so that the empty tube reads as one
        m.Add(Lathe(c + new V(0, 0, -.250f), -V.UnitZ, 24, Dk, (0, .088f), (.004f, .088f), (.006f, .030f), (.016f, .028f), (.017f, .004f)));
        m.Add(Shell(new[] { (-.440f, .0935f), (-.442f, .0950f), (-.472f, .0945f), (-.474f, .0930f) }.Select(k => Circle(k.Item2, 24).Select(q => new V(q.X, Y + q.Y, k.Item1)).ToArray()).ToList(), .003f, Tip, Dk));
        // the reel: a drum across the body, its ends standing out on both sides, with the cable wound on
        m.Add(Lathe(c + new V(-.126f, 0, .30f), V.UnitX, 20, St, (0, .004f), (.002f, .030f), (.008f, .062f), (.014f, .064f), (.238f, .064f), (.244f, .062f), (.250f, .030f), (.252f, .004f)));
        foreach (float k in new[] { -1f, 1f }) { for (int i = 0; i < 6; i++) { float a = i * MathF.PI / 3; m.Add(Lathe(c + new V(k * .118f, MathF.Cos(a) * .046f, .30f + MathF.Sin(a) * .046f), new V(k, 0, 0), 6, Gm, (0, .006f), (.007f, .006f), (.008f, .001f))); } m.Add(Box(c + new V(k * .105f, .0f, .02f), new V(.010f, .070f, .130f), .002f, Dk)); for (int i = -2; i < 3; i++) m.Add(Box(c + new V(k * .111f, i * .014f, .02f), new V(.004f, .005f, .124f), .001f, Bl)); }
        foreach (float z in new[] { -.05f, .10f }) foreach (float a in new[] { .6f, 2.2f, 4.1f, 5.7f }) m.Add(Lathe(c + new V(MathF.Cos(a) * .104f, MathF.Sin(a) * .104f, z), new V(MathF.Cos(a), MathF.Sin(a), 0), 6, St, (0, .007f), (.005f, .007f), (.006f, .001f)));
        // saddle and hooks to the wing
        m.Add(Box(new V(0, -.080f, .02f), new V(.062f, .060f, .50f), .008f, Olive)); foreach (float z in new[] { -.178f, .178f }) m.Add(Lathe(new V(0, -.052f, z), V.UnitY, 12, St, (0, .018f), (.026f, .018f), (.030f, .011f), (.070f, .011f)));
        return m;
    }
    public static Mesh Fish()
    {
        // drawn round its middle, nose with the cable eye ahead; slides into the tail tube
        var m = Lathe(new V(0, 0, .16f), -V.UnitZ, 18, Belt, (0, .006f), (.010f, .018f), (.040f, .038f), (.100f, .046f), (.330f, .046f), (.400f, .034f), (.420f, .030f), (.422f, .004f));
        m.Add(Lathe(new V(0, 0, .02f), -V.UnitZ, 18, Red, (0, .0462f), (.002f, .0475f), (.030f, .0475f), (.032f, .0462f))); m.Add(Lathe(new V(0, 0, .175f), -V.UnitZ, 8, St, (0, .003f), (.004f, .008f), (.016f, .008f)));
        for (int i = 0; i < 4; i++) { float a = i * MathF.PI / 2 + MathF.PI / 4; var o = new V(MathF.Cos(a), MathF.Sin(a), 0); m.Add(Box(o * .056f + new V(0, 0, -.205f), new V(.036f, .004f, .080f), .001f, Bl, 0, 0, a)); }
        return m;
    }
    public static Mesh Show() { var m = Pod(); m.Add(Fish().Map(p => p + Seat)); m.Add(Fish().Map(p => p + new V(.35f, Y, 0))); return m; }
}
