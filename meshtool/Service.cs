using V = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;
using C = Bake.C;
using static Kit;

// The SP-6 service pod: a pannier with ammunition cans and a tool drawer behind a fold-down door on each side. Parked, the doors open and friendly vehicles beside it are rearmed.
static class Service
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Bl = K(C.Blade), Tip = K(C.Tip), Body = K(C.Pod), Red = K(C.Red), Belt = K(C.Belt), Pr = K(C.Primer), Wh = K(C.White), Rb = K(C.Rubber);
    const float W = .185f, Y = -.250f, H = .150f, DoorL = .86f, DoorH = .215f; // half width, middle, half height, door
    public static readonly V Hinge = new(W + .003f, Y - DoorH / 2 - .004f, 0);
    static V[] Loop(float z, float s, float up = 0) => Rect(2 * W * s, 2 * H * s, .045f * s, 3).Select(p => new V(p.X, Y + p.Y + up, z)).ToArray();
    static Mesh Skin_() => Shell(new[] { Loop(-.74f, .42f, -.01f), Loop(-.72f, .62f, -.006f), Loop(-.66f, .84f), Loop(-.58f, .97f), Loop(-.52f, 1), Loop(.52f, 1), Loop(.58f, .97f), Loop(.67f, .82f), Loop(.74f, .56f), Loop(.765f, .30f) }.ToList(), .006f, Body, Dk);
    public static Mesh Pod()
    {
        var m = Skin_(); m.Add(Fan(Loop(.763f, .30f), V.UnitZ, Gm)); m.Add(Fan(Loop(-.738f, .42f, -.01f), -V.UnitZ, Gm));
        foreach (float k in new[] { -1f, 1f }) m = Hole(m, new V(k * W, Y, 0), new V(-k, 0, 0), Rect(DoorL, DoorH, .018f), .022f, Pr, 0, .05f);
        // inside: a floor, a wall down the middle, and on each side four cans with handles above a drawer
        m.Add(Box(new V(0, Y - .118f, 0), new V(.340f, .012f, .96f), .002f, Dk)); m.Add(Box(new V(0, Y, 0), new V(.012f, .232f, .96f), .002f, Dk)); foreach (float z in new[] { -.47f, .47f }) m.Add(Box(new V(0, Y, z), new V(.330f, .250f, .012f), .002f, Dk));
        foreach (float k in new[] { -1f, 1f })
        {
            for (int i = 0; i < 4; i++) { float z = -.315f + .21f * i; m.Add(Box(new V(k * .085f, Y + .022f, z), new V(.130f, .122f, .185f), .007f, i % 2 == 0 ? Belt : Body)); m.Add(Box(new V(k * .085f, Y + .087f, z), new V(.134f, .012f, .189f), .003f, Gm)); m.Add(Pipe(.0045f, 6, St, new V(k * .150f, Y + .040f, z - .035f), new V(k * .162f, Y + .030f, z - .032f), new V(k * .162f, Y + .030f, z + .032f), new V(k * .150f, Y + .040f, z + .035f))); m.Add(Box(new V(k * .1505f, Y - .008f, z), new V(.002f, .022f, .090f), .0005f, i % 2 == 0 ? Tip : Wh)); m.Add(Box(new V(k * .152f, Y + .082f, z), new V(.008f, .026f, .022f), .002f, St)); }
            m.Add(Box(new V(k * .085f, Y - .078f, 0), new V(.140f, .056f, .82f), .003f, Red)); foreach (float z in new[] { -.22f, .22f }) m.Add(Pipe(.0045f, 6, St, new V(k * .154f, Y - .078f, z - .05f), new V(k * .165f, Y - .078f, z - .046f), new V(k * .165f, Y - .078f, z + .046f), new V(k * .154f, Y - .078f, z + .05f)));
        }
        foreach (float z in new[] { -.50f, .50f }) m.Add(Shell(new[] { Loop(z - .010f, 1.008f), Loop(z + .010f, 1.008f) }.ToList(), .002f, Tip, Dk));
        // strongback and lugs
        m.Add(Box(new V(0, -.090f, 0), new V(.066f, .034f, .60f), .008f, Gm)); foreach (float z in new[] { -.178f, .178f }) m.Add(Lathe(new V(0, -.078f, z), V.UnitY, 14, St, (0, .019f), (.044f, .019f), (.048f, .011f), (.078f, .011f)));
        return m;
    }
    // the door of the right side, drawn where it stands when closed; folds down about Hinge
    public static Mesh Door()
    {
        var (_, m) = Cut(Skin_(), new V(W, Y, 0), new V(-1, 0, 0), Rect(DoorL - .008f, DoorH - .008f, .016f), -.05f, .05f); var face = m.Where(t => m.M[t] == Body).Weld(1e-5f, out _, out _); m.Add(Walls(face, new V(-.006f, 0, 0), Body).Map(p => p, true));
        foreach (float z in new[] { -.30f, 0, .30f }) m.Add(Box(new V(W - .010f, Y, z), new V(.008f, .180f, .020f), .001f, Pr)); foreach (float y in new[] { -.030f, .030f }) m.Add(Box(new V(W + .002f, Y + y, 0), new V(.004f, .008f, .70f), .001f, Body));
        foreach (float z in new[] { -.34f, .34f }) { m.Add(Box(new V(W + .003f, Y + .088f, z), new V(.008f, .020f, .034f), .002f, Gm)); m.Add(Lathe(Hinge + new V(0, 0, z - .03f), V.UnitZ, 8, Gm, (0, .006f), (.06f, .006f))); }
        return m;
    }
    public static Mesh Show(float open) { var m = Pod(); foreach (float k in new[] { -1f, 1f }) { var r = System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitZ, -open); m.Add(Side(Door().Map(p => Hinge + V.Transform(p - Hinge, r)), k)); } return m; }
}
