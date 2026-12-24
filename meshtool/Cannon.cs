using V = System.Numerics.Vector3;
using C = Bake.C;
using static Kit;
using static Parts;

// The RC-105: a recoilless cannon. A long barrel, a drum with six chambers that turns one step per shot, and a flared nozzle behind it that lets the blast out so nothing kicks.
static class Cannon
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Tip = K(C.Tip), Body = K(C.Pod), Bn = K(C.Burnt), Rb = K(C.Rubber), Cu = K(C.Copper), Red = K(C.Red);
    const float Y = -.190f, Off = .098f, Z0 = -.52f, Z1 = .02f; const int N = 30; public static readonly V Drum = new(0, Y - Off, 0); // barrel height, drum axis below it, drum ends
    static V[] Ring(V c, float r, float z, int n = N) => Circle(r, n).Select(p => new V(c.X + p.X, c.Y + p.Y, z)).ToArray();
    public const float Muzzle = 1.62f, Rear = -1.10f, Height = Y;
    public static Mesh Frame()
    {
        var m = new Mesh(); var b = new V(0, Y, 0);
        // barrel: thick at the root, a sleeve, a slotted brake with rifling-dark bore
        m.Add(Shell(new[] { Ring(b, .078f, Z1 + .030f), Ring(b, .082f, Z1 + .040f), Ring(b, .082f, .20f), Ring(b, .072f, .23f), Ring(b, .070f, .74f), Ring(b, .074f, .75f), Ring(b, .074f, .86f), Ring(b, .068f, .87f), Ring(b, .066f, 1.36f), Ring(b, .080f, 1.39f), Ring(b, .080f, 1.59f), Ring(b, .072f, Muzzle) }.ToList(), .013f, Gm, Dk));
        for (int i = 0; i < 4; i++) foreach (float k in new[] { -1f, 1f }) m.Add(Box(new V(k * .0785f, Y, 1.425f + .042f * i), new V(.006f, .062f, .018f), .001f, Dk));
        foreach (float z in new[] { .46f, 1.10f }) m.Add(Lathe(b + V.UnitZ * z, V.UnitZ, N, Tip, (0, .0675f), (.002f, .0735f), (.026f, .0735f), (.028f, .0675f)));
        // breech ring and the nozzle: a throat that opens to a wide burnt bell, held by four ribs
        m.Add(Shell(new[] { Ring(b, .080f, Z0 - .030f), Ring(b, .092f, Z0 - .036f), Ring(b, .092f, Z0 - .110f), Ring(b, .070f, Z0 - .150f), Ring(b, .062f, Z0 - .200f), Ring(b, .070f, Z0 - .280f), Ring(b, .094f, Z0 - .400f), Ring(b, .124f, Z0 - .520f), Ring(b, .138f, Rear), Ring(b, .134f, Rear - .004f) }.Reverse().ToList(), .010f, Bn, Dk));
        for (int i = 0; i < 4; i++) { float a = MathF.PI / 4 + i * MathF.PI / 2; var d = new V(MathF.Cos(a), MathF.Sin(a), 0); m.Add(Pipe(.009f, 8, Gm, b + d * .096f + V.UnitZ * (Z0 - .08f), b + d * .100f + V.UnitZ * (Z0 - .28f), b + d * .128f + V.UnitZ * (Z0 - .50f))); }
        // frame plates in front of and behind the drum, tied by three rods, with the motor that turns it
        foreach (float z in new[] { Z0 - .030f, Z1 }) m.Add(Loft(new[] { z, z + .030f }.Select(q => Enumerable.Range(0, N).Select(i => { float a = i * MathF.Tau / N; return new V(.128f * MathF.Cos(a), Y - .062f + .172f * MathF.Sin(a), q); }).ToArray()).ToArray(), Gm));
        foreach (var (x, y) in new[] { (-.112f, Y + .030f), (.112f, Y + .030f), (0f, Y - .222f) }) { m.Add(Lathe(new V(x, y, Z0 - .034f), V.UnitZ, 12, St, (0, .007f), (0, .013f), (Z1 - Z0 + .068f, .013f), (Z1 - Z0 + .068f, .007f))); }
        m.Add(Lathe(Drum + V.UnitZ * (Z1 + .030f), V.UnitZ, 20, Gm, (0, .050f), (.120f, .050f), (.130f, .040f), (.150f, .036f), (.156f, .010f))); m.Add(Pipe(.007f, 8, Rb, Drum + new V(.03f, .02f, Z1 + .15f), Drum + new V(.10f, .07f, Z1 + .19f), new V(.085f, Y + .06f, .14f), new V(.030f, -.085f, .06f)));
        // back beam with lugs, sway braces and a red-tipped safety pin
        m.Add(Box(new V(0, -.070f, -.10f), new V(.070f, .058f, 1.02f), .010f, Body)); foreach (float z in new[] { Z0 - .015f, Z1 + .015f, .36f }) m.Add(Box(new V(0, -.098f, z), new V(.054f, z > .1f ? .050f : .040f, .040f), .005f, Gm)); m.Add(Lathe(b + V.UnitZ * .335f, V.UnitZ, N, Gm, (0, .070f), (.002f, .086f), (.048f, .086f), (.050f, .070f)));
        foreach (float z in new[] { -.178f, .178f }) { m.Add(Lathe(new V(0, -.042f, z), V.UnitY, 14, St, (0, .019f), (.024f, .019f), (.028f, .011f), (.042f, .011f))); }
        m.Add(Lathe(new V(.035f, -.070f, -.45f), V.UnitX, 8, Red, (0, .008f), (.030f, .008f), (.034f, .004f))); return m;
    }
    // the drum: six chambers with a shell's brass base showing behind and its nose in front, flutes between them
    public static Mesh Turn()
    {
        var m = new Mesh(); var c = Drum; V[] Star(float z, float s) => Enumerable.Range(0, 72).Select(i => { float a = i * MathF.Tau / 72, f = MathF.Cos(6 * (a - MathF.PI / 2)); float r = (.142f + .012f * MathF.Max(f, -.8f)) * s; return new V(c.X + r * MathF.Cos(a), c.Y + r * MathF.Sin(a), z); }).ToArray();
        m.Add(Loft(new[] { (Z0 + .008f, .95f), (Z0 + .016f, 1f), (Z0 + .10f, 1f), (Z1 - .10f, 1f), (Z1 - .016f, 1f), (Z1 - .008f, .95f) }.Select(q => Star(q.Item1, q.Item2)).ToArray(), Gm)); 
        foreach (float z in new[] { Z0 + .10f, Z1 - .12f }) m.Add(Loft(new[] { Star(z, 1.012f), Star(z + .018f, 1.012f) }, Tip));
        for (int i = 0; i < 6; i++) { float a = MathF.PI / 2 + i * MathF.PI / 3; var p = c + new V(MathF.Cos(a), MathF.Sin(a), 0) * Off; if (i == 0) p.Y = Y; m.Add(Lathe(p + V.UnitZ * (Z0 + .010f), -V.UnitZ, 18, Cu, (0, .044f), (.006f, .044f), (.007f, .014f), (.005f, .012f))); m.Add(Lathe(p + V.UnitZ * (Z1 - .010f), V.UnitZ, 18, Dk, (0, .040f), (.005f, .038f), (.007f, .012f))); }
        return m;
    }
    public static Mesh Show() { var m = Frame(); m.Add(Turn()); return m; }
}
