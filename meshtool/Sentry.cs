using System;
using System.Linq;
using V = System.Numerics.Vector3;
using C = Bake.C;
using static Kit;

// The SG-2 Sentry: a gun that guards the place it is dropped on. Drawn standing: y up, the ground at 0, the gun looking along +z. Under the wing it hangs lying down, foot first.
// Pieces: trunk with its foot, three legs on hinges, a turning head, the gun on its cradle, and two half covers that fall away.
static class Sentry
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Tip = K(C.Tip), Rb = K(C.Rubber), PodC = K(C.Pod), Red = K(C.Red), Wh = K(C.White), Cu = K(C.Copper), Op = K(C.Optic), Bl = K(C.Blade);
    public const float R = .105f, HeadY = .545f, GunY = .690f, HipY = .165f, HipR = .112f, High = 1.25f, LegL = .43f, Side = .150f, Hang = -.262f;
    public static readonly V Head = new(0, HeadY, 0), Gun = new(0, GunY, 0), Hip = new(0, HipY, HipR);
    public static Mesh Trunk()
    {
        var m = Lathe(new V(0, -.045f, 0), V.UnitY, 20, St, (0, 0), (.008f, .010f), (.040f, .022f), (.047f, .078f), (.054f, .088f), (.066f, .088f), (.072f, .070f)); // spike and foot plate
        m.Add(Lathe(V.Zero, V.UnitY, 28, Gm, (.024f, .070f), (.050f, .092f), (.070f, R - .004f), (.110f, R - .004f)));
        m.Add(Lathe(V.Zero, V.UnitY, 28, PodC, (.110f, R), (.480f, R), (.492f, R - .008f))); m.Add(Lathe(V.Zero, V.UnitY, 28, Tip, (.440f, R + .0008f), (.462f, R + .0008f)));
        m.Add(Lathe(V.Zero, V.UnitY, 28, Gm, (.492f, R - .008f), (.500f, .070f), (.512f, .062f), (.545f, .062f), (.545f, .020f)));
        for (int i = 0; i < 3; i++)
        {
            float a = i * MathF.Tau / 3; V T(V p) => Turn(p, a); // hinge blocks, and between the legs a panel with screws, a lamp and a carrying loop
            foreach (float k in new[] { -1f, 1f }) m.Add(Box(new V(k * .021f, HipY, HipR - .002f), new V(.010f, .046f, .034f), .004f, St).Map(T)); m.Add(Lathe(new V(-.029f, HipY, HipR), V.UnitX, 10, Gm, (0, .004f), (0, .008f), (.058f, .008f), (.058f, 0)).Map(T));
            V U(V p) => Turn(p, a + MathF.PI / 3); m.Add(Box(new V(0, .300f, R - .001f), new V(.070f, .130f, .010f), .003f, Gm).Map(U));
            foreach (float x in new[] { -.027f, .027f }) foreach (float y in new[] { .245f, .355f }) m.Add(Lathe(new V(x, y, R + .003f), V.UnitZ, 6, St, (0, .004f), (.003f, .004f), (.003f, 0)).Map(U));
            if (i == 0) m.Add(Lathe(new V(0, .325f, R + .003f), V.UnitZ, 12, Op, (0, .010f), (.004f, .008f), (.006f, 0)).Map(U)); else m.Add(Pipe(.0045f, 6, St, new V(-.022f, .275f, R + .002f), new V(-.022f, .275f, R + .018f), new V(.022f, .275f, R + .018f), new V(.022f, .275f, R + .002f)).Map(U));
        }
        return m;
    }
    public static V Turn(V p, float a) => new(p.X * MathF.Cos(a) + p.Z * MathF.Sin(a), p.Y, -p.X * MathF.Sin(a) + p.Z * MathF.Cos(a));
    // folded up along the trunk; swings outwards and down about its hinge
    public static Mesh Leg()
    {
        var o = Hip; var m = Lathe(o - V.UnitX * .014f, V.UnitX, 14, St, (0, .013f), (.028f, .013f), (.028f, 0)); m.Add(Box(o + new V(0, .105f, .004f), new V(.024f, .200f, .018f), .004f, Gm)); foreach (float y in new[] { .06f, .10f, .14f }) m.Add(Lathe(o + new V(0, y, .0125f), V.UnitZ, 10, Dk, (0, .007f), (.001f, .007f), (.001f, 0)));
        m.Add(Pipe(.0075f, 10, St, o + new V(0, .20f, .004f), o + new V(0, LegL - .02f, .004f))); m.Add(Lathe(o + new V(0, .200f, .004f), V.UnitY, 12, Gm, (0, .009f), (.004f, .013f), (.018f, .013f), (.022f, .009f)));
        m.Add(Box(o + new V(0, LegL - .012f, .010f), new V(.050f, .044f, .010f), .004f, Rb)); m.Add(Box(o + new V(0, LegL - .012f, .003f), new V(.030f, .028f, .010f), .003f, St)); return m;
    }
    public static Mesh Top()
    {
        var m = Lathe(new V(0, HeadY, 0), V.UnitY, 28, Gm, (0, .030f), (0, .084f), (.006f, .088f), (.020f, .088f), (.026f, .080f), (.026f, 0));
        foreach (float k in new[] { -1f, 1f }) { m.Add(Box(new V(k * .038f, HeadY + .092f, 0), new V(.009f, .140f, .064f), .003f, PodC)); m.Add(Lathe(new V(k * .0425f, GunY, 0), V.UnitX * k, 14, St, (0, .020f), (.004f, .020f), (.006f, .015f), (.006f, 0))); }
        m.Add(Lathe(new V(-.092f, GunY - .058f, -.004f), V.UnitX, 20, PodC, (0, 0), (0, .038f), (.003f, .043f), (.045f, .043f), (.048f, .038f), (.048f, 0))); m.Add(Lathe(new V(-.0922f, GunY - .058f, -.004f), -V.UnitX, 20, PodC, (0, .038f), (.0004f, .038f), (.0004f, 0))); m.Add(Lathe(new V(-.0925f, GunY - .058f, -.004f), -V.UnitX, 12, Tip, (0, .026f), (.001f, .026f), (.001f, .021f), (0, .021f))); // ammunition drum
        m.Add(Box(new V(-.046f, GunY - .012f, .004f), new V(.018f, .014f, .030f), .003f, Cu, 0, 0, .5f)); // belt feed
        // the eye beside the gun: one large window and a small one
        m.Add(Box(new V(.066f, GunY - .030f, .004f), new V(.042f, .076f, .088f), .008f, Gm)); m.Add(Lathe(new V(.066f, GunY - .016f, .047f), V.UnitZ, 18, Dk, (0, .018f), (.008f, .018f), (.008f, .0145f), (.003f, .0145f))); m.Add(Lathe(new V(.066f, GunY - .016f, .050f), V.UnitZ, 16, Op, (0, .0148f), (.003f, .008f), (.0038f, 0)));
        m.Add(Lathe(new V(.066f, GunY - .050f, .047f), V.UnitZ, 12, Op, (0, .009f), (.003f, .006f), (.004f, 0))); m.Add(Box(new V(.066f, GunY + .013f, .010f), new V(.046f, .004f, .100f), .001f, PodC));
        m.Add(Pipe(.0035f, 6, Rb, new V(.066f, GunY - .062f, -.040f), new V(.062f, GunY - .092f, -.052f), new V(.045f, HeadY + .030f, -.050f), new V(.040f, HeadY + .020f, -.040f))); m.Add(Pipe(.0014f, 5, Rb, new V(-.040f, HeadY + .15f, -.030f), new V(-.042f, HeadY + .36f, -.034f))); // aerial
        return m;
    }
    public static Mesh Barrel()
    {
        var o = Gun; var m = Box(o + new V(0, 0, .010f), new V(.046f, .058f, .200f), .005f, Gm); m.Add(Box(o + new V(0, .031f, .000f), new V(.036f, .008f, .150f), .002f, St)); m.Add(Box(o + new V(0, -.004f, -.098f), new V(.030f, .038f, .022f), .004f, Rb)); m.Add(Box(o + new V(.0245f, .006f, .020f), new V(.003f, .018f, .070f), .001f, Dk));
        m.Add(Pipe(.004f, 6, St, o + new V(-.018f, .012f, -.060f), o + new V(-.034f, .012f, -.060f)));
        m.Add(Lathe(o + new V(0, 0, .110f), V.UnitZ, 18, Gm, (0, .024f), (.012f, .024f), (.016f, .019f), (.200f, .019f), (.206f, .0115f))); for (int r = 0; r < 4; r++) for (int i = 0; i < 6; i++) { float a = (i + r % 2 * .5f) * MathF.Tau / 6; var d = new V(MathF.Cos(a), MathF.Sin(a), 0); m.Add(Lathe(o + new V(0, 0, .148f + r * .042f) + d * .0186f, d, 10, Dk, (0, .0065f), (.0008f, .0065f), (.0008f, 0))); }
        m.Add(Lathe(o + new V(0, 0, .300f), V.UnitZ, 14, Bl, (0, .0105f), (.170f, .0095f))); m.Add(Lathe(o + new V(0, 0, .458f), V.UnitZ, 14, St, (0, .010f), (.004f, .015f), (.040f, .017f), (.044f, .015f), (.044f, .0065f), (.030f, .0065f), (.030f, 0))); return m;
    }
    // one half of the cover, the +x side; the other is the same turned round
    public static Mesh Cover()
    {
        const int n = 16; (float y, float r)[] line = { (.474f, R + .0015f), (1.080f, R + .0015f), (1.150f, R - .008f), (1.200f, R - .030f), (1.232f, R - .066f), (1.240f, .012f) };
        V[] Row(float y, float r) => Enumerable.Range(0, n + 1).Select(i => { float a = -MathF.PI / 2 + i * MathF.PI / n; return new V(MathF.Cos(a) * r, y, MathF.Sin(a) * r); }).ToArray();
        var m = Strip(line.Select(q => Row(q.y, q.r)).ToList(), PodC, false).Map(p => p, true); m.Add(Strip(line.Select(q => Row(q.y - .003f, MathF.Max(q.r - .004f, .004f))).ToList(), Dk, false)); if (V.Dot(m.N(0), m.P[m.T[0]] - new V(0, m.P[m.T[0]].Y, 0)) < 0) m = m.Map(p => p, true);
        foreach (bool flip in new[] { false, true }) // the edges, seen from both sides
        {
            m.Add(Strip(new[] { Row(.474f, R + .0015f), Row(.474f, R - .0025f) }, Gm, false).Map(p => p, flip));
            foreach (int e in new[] { 0, n }) m.Add(Strip(new[] { line.Select(q => Row(q.y, q.r)[e]).ToArray(), line.Select(q => Row(q.y - .003f, MathF.Max(q.r - .004f, .004f))[e]).ToArray() }, Gm, false).Map(p => p, flip));
        }
        var bands = new Mesh(); foreach (var (y, h, c) in new[] { (.520f, .020f, Gm), (.780f, .030f, Tip), (1.060f, .020f, Gm) }) { var b = Strip(new[] { Row(y, R + .0026f), Row(y + h, R + .0026f) }, c, false); if (V.Dot(b.N(0), new V(b.P[b.T[0]].X, 0, b.P[b.T[0]].Z)) < 0) b = b.Map(p => p, true); bands.Add(b); }
        m.Add(bands); foreach (float y in new[] { .60f, .92f }) m.Add(Box(new V(.006f, y, R + .002f), new V(.026f, .030f, .008f), .002f, St)); m.Add(Pipe(.005f, 6, St, new V(.004f, 1.236f, 0), new V(.004f, 1.250f, 0), new V(.018f, 1.254f, 0), new V(.030f, 1.232f, 0))); return m;
    }
    // Under the wing. x to the side, y down from the rack, z forward: a beam with two cradles, straps round both canisters.
    public static Mesh Rack()
    {
        var m = Box(new V(0, -.094f, 0), new V(.070f, .056f, .78f), .010f, PodC); m.Add(Box(new V(0, -.094f, .40f), new V(.050f, .040f, .05f), .012f, Gm)); m.Add(Box(new V(0, -.094f, -.40f), new V(.050f, .040f, .05f), .012f, Gm));
        foreach (float z in new[] { -.178f, .178f }) { m.Add(Lathe(new V(0, -.068f, z), V.UnitY, 14, St, (0, .018f), (.036f, .018f), (.040f, .011f), (.066f, .011f))); }
        foreach (float z in new[] { -.27f, .13f })
        {
            m.Add(Box(new V(0, -.126f, z), new V(.250f, .018f, .052f), .005f, Gm)); foreach (float k in new[] { -1f, 1f })
            {
                m.Add(Box(new V(k * Side, -.142f, z), new V(.070f, .026f, .046f), .004f, Rb)); m.Add(Pipe(.0055f, 8, St, new V(k * .030f, -.118f, z), new V(k * .040f, -.150f, z), new V(k * .044f, -.215f, z))); m.Add(Pipe(.0055f, 8, St, new V(k * (2 * Side - .044f), -.215f, z), new V(k * (2 * Side - .040f), -.150f, z), new V(k * (2 * Side - .075f), -.126f, z), new V(k * .100f, -.126f, z)));
            }
        }
        foreach (float k in new[] { -1f, 1f }) { m.Add(Pipe(.0035f, 6, Rb, new V(k * .030f, -.104f, -.34f), new V(k * .070f, -.120f, -.44f), new V(k * .125f, -.170f, -.55f), new V(k * Side, Hang + .030f, -.612f))); foreach (float z in new[] { -.10f, .02f, .30f }) m.Add(Lathe(new V(k * .035f, -.094f, z), V.UnitX * k, 6, St, (0, .006f), (.003f, .006f), (.003f, 0))); }
        return m;
    }
    public static Mesh Folded() { var m = Trunk(); for (int i = 0; i < 3; i++) { float a = i * MathF.Tau / 3; m.Add(Leg().Map(p => Turn(p, a))); } var c = Cover(); m.Add(c); m.Add(c.Map(p => new V(-p.X, p.Y, -p.Z))); return m; }
    public static Mesh Lying(float x) => Folded().Map(p => new V(p.X + x, p.Z + Hang, High / 2 - p.Y));
    public static Mesh Standing(float pitch = 0)
    {
        var m = Trunk(); for (int i = 0; i < 3; i++) { float a = i * MathF.Tau / 3; var q = System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitX, 111f * MathF.PI / 180); m.Add(Leg().Map(p => Turn(Hip + V.Transform(p - Hip, q), a))); }
        m.Add(Top()); var g = System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitX, pitch); m.Add(Barrel().Map(p => Gun + V.Transform(p - Gun, g))); return m;
    }
    public static Mesh Show() { var m = Rack(); m.Add(Lying(Side)); m.Add(Lying(-Side)); m.Add(Standing().Map(p => p + new V(1.3f, -1f, 0))); var o = Trunk(); o.Add(Top()); o.Add(Barrel().Map(p => { var q = System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitX, -MathF.PI / 2); return Gun + V.Transform(p - Gun, q); })); var c = Cover(); o.Add(c.Map(p => new V(-p.X, p.Y, -p.Z))); m.Add(o.Map(p => p + new V(2.4f, -1f, 0))); return m; }
}
