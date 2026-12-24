using System;
using System.Linq;
using V = System.Numerics.Vector3;
using C = Bake.C;
using static Kit;

// Power on the ground: the socket in the helicopter's side, and the cart that feeds it while it is parked at a base.
static class GroundCart
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Tip = K(C.Tip), Rb = K(C.Rubber), Red = K(C.Red), Wh = K(C.White), Cu = K(C.Copper), Op = K(C.Optic), Hot = K(C.Burnt), Pan = K(C.Panel), PodC = K(C.Pod), Gr = K(C.Green);
    public static readonly V PortAt = new(.637f, .097f, .238f), Out = V.Normalize(new V(.995f, 0, -.094f)); // right side; the left one is its mirror picture
    // closed skins that end where they begin: the normals are set by the volume they hold
    static Mesh Closed(System.Collections.Generic.IReadOnlyList<V[]> loops, int mat, bool inside = false) { var m = Strip(loops, mat); float v = 0; for (int t = 0; t < m.Tris; t++) v += V.Dot(m.N(t), m.P[m.T[3 * t]] - loops[0][0]); return (v < 0) != inside ? m.Map(p => p, true) : m; }
    static V[][] Round(V at, V axis, int n, params (float z, float r)[] p) { axis = V.Normalize(axis); var a = V.Normalize(V.Cross(MathF.Abs(axis.Y) > .9f ? V.UnitX : V.UnitY, axis)); var b = V.Cross(axis, a); return p.Select(q => Enumerable.Range(0, n).Select(i => { float t = i * MathF.Tau / n; return at + axis * q.z + (a * MathF.Cos(t) + b * MathF.Sin(t)) * q.r; }).ToArray()).ToArray(); }
    static Mesh Hoop(V at, V a, V b, float ra, float rb, float r, int n, int k, int mat) { var c = V.Normalize(V.Cross(a, b)); return Closed(Enumerable.Range(0, n + 1).Select(i => { float t = i * MathF.Tau / n; var o = a * MathF.Cos(t) * ra + b * MathF.Sin(t) * rb; var d = V.Normalize(a * MathF.Cos(t) / ra + b * MathF.Sin(t) / rb); return Enumerable.Range(0, k).Select(j => { float s = j * MathF.Tau / k; return at + o + (d * MathF.Cos(s) + c * MathF.Sin(s)) * r; }).ToArray(); }).ToArray(), mat); }
    // fills the round hole in the body: collar, cup, six pins, and a spring lid that hangs open below
    public static Mesh Port()
    {
        var at = PortAt - Out * .045f; var m = Closed(Round(at, Out, 28, (.040f, .0275f), (.047f, .0275f), (.051f, .031f), (.051f, .043f), (.046f, .045f), (.040f, .045f), (.040f, .0275f)), St); m.Add(Strip(Round(at, Out, 28, (.001f, .0322f), (.044f, .0322f)), Dk) is var cup && V.Dot(cup.N(0), cup.P[cup.T[0]] - at) > 0 ? cup.Map(p => p, true) : cup);
        m.Add(Lathe(PortAt - Out * .042f, Out, 28, Dk, (0, .0322f), (.0005f, .0322f), (.0005f, 0))); m.Add(Lathe(PortAt - Out * .0415f, Out, 24, Pan, (0, .0245f), (.020f, .0245f), (.022f, .0225f), (.022f, 0)));
        var side = V.Normalize(V.Cross(V.UnitY, Out)); foreach (var (a, b, r) in new[] { (-.009f, .009f, .0048f), (.009f, .009f, .0048f), (-.009f, -.006f, .0048f), (.009f, -.006f, .0048f), (0f, -.0155f, .0026f), (0f, .0175f, .0026f) }) m.Add(Lathe(PortAt - Out * .020f + side * a + V.UnitY * b, Out, 10, Cu, (0, r), (.016f, r), (.018f, r * .6f), (.018f, 0)));
        for (int i = 0; i < 4; i++) { float t = (i + .5f) * MathF.PI / 2; m.Add(Lathe(PortAt + Out * .0055f + (side * MathF.Cos(t) + V.UnitY * MathF.Sin(t)) * .0375f, Out, 6, Gm, (0, .0036f), (.0025f, .0036f), (.0025f, 0))); } return m;
    }
    // The cart: origin on the ground under its middle, the outlet and the gauges on the +z end, which faces the helicopter.
    public const float L = 1.30f, W = .74f; public static readonly V Outlet = new(.20f, .50f, .690f);
    public static Mesh Body()
    {
        var m = new Mesh(); V[] R(float y, float w, float l, float r) => Rect(w, l, r, 4).Select(p => new V(p.X, y, p.Y)).ToArray();
        m.Add(Box(new V(0, .255f, 0), new V(W - .10f, .070f, L - .06f), .012f, Gm)); // frame
        m.Add(Solid(new[] { R(.29f, W - .02f, L - .04f, .05f), R(.305f, W, L, .06f), R(.74f, W, L, .06f), R(.80f, W - .05f, L - .05f, .06f), R(.83f, W - .16f, L - .16f, .06f) }, Tip)); m.Add(Solid(new[] { R(.330f, W + .006f, L + .006f, .062f), R(.375f, W + .006f, L + .006f, .062f) }, Dk));
        foreach (float k in new[] { -1f, 1f })
        {
            for (int i = 0; i < 9; i++) m.Add(Box(new V(k * (W / 2 + .004f), .455f + i * .026f, -.26f), new V(.016f, .005f, .46f), .001f, Gm, 0, 0, k * .5f)); m.Add(Box(new V(k * (W / 2), .56f, -.26f), new V(.004f, .25f, .50f), .001f, Dk)); // cooling louvres
            m.Add(Box(new V(k * (W / 2 + .001f), .56f, .26f), new V(.006f, .30f, .40f), .003f, Tip)); m.Add(Box(new V(k * (W / 2 + .008f), .56f, .10f), new V(.012f, .070f, .018f), .003f, St)); foreach (float y in new[] { .43f, .69f }) m.Add(Lathe(new V(k * (W / 2 + .004f), y, .435f), V.UnitX * k, 8, St, (0, .008f), (.005f, .008f), (.005f, 0))); // service door
            foreach (float z in new[] { -.42f, .42f })
            {
                m.Add(Box(new V(k * .20f, .185f, z), new V(.24f, .045f, .045f), .008f, Gm));
            }
            m.Add(Pipe(.011f, 10, St, new V(k * .30f, .80f, -.50f), new V(k * .30f, .885f, -.50f), new V(k * .30f, .885f, .50f), new V(k * .30f, .80f, .50f))); // rails on top
        }
        // panel with gauges, switches and lamps
        float f = L / 2; m.Add(Box(new V(-.08f, .63f, f + .004f), new V(.40f, .19f, .020f), .005f, Pan)); foreach (float x in new[] { -.21f, -.11f }) { m.Add(Lathe(new V(x, .665f, f + .012f), V.UnitZ, 20, St, (0, .040f), (.008f, .040f), (.008f, .034f), (.004f, .034f))); m.Add(Lathe(new V(x, .665f, f + .0125f), V.UnitZ, 20, Wh, (0, .034f), (.0008f, .034f), (.0008f, 0))); m.Add(Box(new V(x + .008f, .672f, f + .0145f), new V(.003f, .030f, .001f), .0003f, Red, 0, 0, -.6f)); }
        for (int i = 0; i < 3; i++) m.Add(Lathe(new V(-.02f + i * .045f, .690f, f + .013f), V.UnitZ, 12, i == 0 ? Gr : i == 1 ? Tip : Red, (0, .010f), (.006f, .009f), (.010f, .005f), (.011f, 0))); for (int i = 0; i < 4; i++) { m.Add(Lathe(new V(-.02f + i * .036f, .640f, f + .013f), V.UnitZ, 8, St, (0, .007f), (.004f, .007f), (.004f, 0))); m.Add(Pipe(.0025f, 6, St, new V(-.02f + i * .036f, .640f, f + .015f), new V(-.02f + i * .036f, .648f, f + .030f))); }
        for (int i = 0; i < 6; i++) m.Add(Box(new V(-.23f + i * .036f, .565f, f + .0145f), new V(.024f, .014f, .002f), .0005f, i == 5 ? Red : Wh));
        // outlet with a rubber boot, and the hooks the spare cable hangs on
        m.Add(Lathe(Outlet - V.UnitZ * .042f, V.UnitZ, 20, Gm, (0, .055f), (.010f, .055f), (.012f, .042f), (.030f, .040f), (.030f, .028f))); m.Add(Lathe(Outlet - V.UnitZ * .016f, V.UnitZ, 16, Rb, (0, .030f), (.030f, .024f), (.034f, 0)));
        for (int j = 0; j < 4; j++) m.Add(Hoop(new V(-.16f, .455f, f + .020f + j * .024f), V.UnitX, V.UnitY, .105f - .004f * j, .075f - .003f * j, .013f, 24, 8, Rb)); foreach (float x in new[] { -.20f, -.12f }) m.Add(Pipe(.007f, 8, St, new V(x, .515f, f), new V(x, .510f, f + .110f), new V(x, .535f, f + .118f)));
        // exhaust, lifting eye, extinguisher and tow bar at the far end
        m.Add(Lathe(new V(-.20f, .80f, -.40f), V.UnitY, 16, Hot, (0, .040f), (.030f, .040f), (.032f, .028f), (.17f, .028f), (.17f, .023f), (.10f, .023f))); m.Add(Pipe(.012f, 10, St, new V(-.05f, .82f, 0), new V(-.05f, .875f, 0), new V(.05f, .875f, 0), new V(.05f, .82f, 0)));
        m.Add(Lathe(new V(.22f, .36f, -f - .062f), V.UnitY, 18, Red, (0, .040f), (.010f, .050f), (.280f, .050f), (.310f, .032f), (.330f, .015f))); m.Add(Lathe(new V(.22f, .69f, -f - .062f), V.UnitY, 10, Gm, (0, .014f), (.030f, .014f), (.030f, 0))); m.Add(Pipe(.007f, 8, Rb, new V(.22f, .710f, -f - .062f), new V(.29f, .69f, -f - .07f), new V(.295f, .50f, -f - .07f))); foreach (float y in new[] { .44f, .58f }) m.Add(Box(new V(.22f, y, -f - .035f), new V(.110f, .018f, .070f), .003f, St));
        foreach (float k in new[] { -1f, 1f }) m.Add(Pipe(.014f, 10, Gm, new V(k * .16f, .235f, -f + .04f), new V(k * .020f, .200f, -f - .42f))); m.Add(Pipe(.016f, 10, Gm, new V(0, .200f, -f - .40f), new V(0, .185f, -f - .56f))); m.Add(Hoop(new V(0, .183f, -f - .595f), V.UnitX, V.UnitZ, .036f, .036f, .010f, 16, 8, St));
        return m;
    }
    public const float WheelX = W / 2 - .055f, WheelY = .150f, WheelZ = .42f;
    public static Mesh Wheel()
    {
                 var m = Lathe(V.Zero, V.UnitX, 24, Rb, (0, .10f), (0, .138f), (.012f, .150f), (.078f, .150f), (.090f, .138f), (.090f, .088f)); m.Add(Lathe(V.UnitX * .070f, V.UnitX, 20, Wh, (0, .090f), (.008f, .088f), (.004f, .050f), (.016f, .034f), (.024f, .030f), (.024f, 0)));
                for (int i = 0; i < 5; i++) { float a = i * MathF.Tau / 5; m.Add(Lathe(new V(.073f, MathF.Cos(a) * .060f, MathF.Sin(a) * .060f), V.UnitX, 6, St, (0, .007f), (.008f, .007f), (.008f, 0))); } 
        return m;
    }
    // the plug at the helicopter's end of the cable; origin in the socket, +z out of it
    public static Mesh Plug() { var m = Lathe(new V(0, 0, -.012f), V.UnitZ, 20, Rb, (0, 0), (0, .024f), (.018f, .024f), (.020f, .036f), (.060f, .036f), (.070f, .028f), (.115f, .017f)); m.Add(Pipe(.006f, 8, St, new V(-.030f, .020f, .020f), new V(-.052f, .045f, .040f), new V(.052f, .045f, .040f), new V(.030f, .020f, .020f))); m.Add(Lathe(new V(0, 0, .012f), V.UnitZ, 20, Tip, (0, .0368f), (.012f, .0368f))); return m; }
    public static Mesh Show() { var m = Body(); foreach (float k in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) m.Add(Wheel().Map(p => new V(p.X * k + k * WheelX, p.Y + WheelY, p.Z * k + z * WheelZ))); m.Add(Port().Map(p => (p - PortAt) * 3 + new V(1.4f, .6f, .4f))); m.Add(Plug().Map(p => p * 3 + new V(1.4f, .15f, .4f))); return m; }
}
