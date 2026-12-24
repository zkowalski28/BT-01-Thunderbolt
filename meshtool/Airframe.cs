using V = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;
using static Kit;
using C = Bake.C;

// The airframe behind and beside the cockpit, drawn here from scratch: hull, boom, spine, engine nacelles, engines, sponsons, fin, stabilisers and what is inside them.
static partial class Airframe
{
    const int Skin = Bake.Skin; static readonly int Pr = K(C.Primer), Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Rb = K(C.Rubber), Wi = K(C.Wire), Hot = K(C.Burnt);
    static float Lerp(float a, float b, float t) => a + (b - a) * t;
    static float[] At(float[][] table, float z) // stations run nose to tail; smooth in between
    {
        if (table[0][0] < table[^1][0]) table = table.Reverse().ToArray(); int i = 0; while (i + 2 < table.Length && z < table[i + 1][0]) i++; var a = table[i]; var b = table[i + 1]; float t = Math.Clamp((z - a[0]) / (b[0] - a[0]), 0, 1); var p = table[Math.Max(i - 1, 0)]; var q = table[Math.Min(i + 2, table.Length - 1)]; var o = new float[a.Length]; float h = b[0] - a[0];
        for (int k = 0; k < o.Length; k++) { float d0 = i == 0 ? (b[k] - a[k]) / h : Slope((a[k] - p[k]) / (a[0] - p[0]), (b[k] - a[k]) / h), d1 = i + 2 >= table.Length ? (b[k] - a[k]) / h : Slope((b[k] - a[k]) / h, (q[k] - b[k]) / (q[0] - b[0])); float t2 = t * t, t3 = t2 * t; o[k] = (2 * t3 - 3 * t2 + 1) * a[k] + (t3 - 2 * t2 + t) * h * d0 + (-2 * t3 + 3 * t2) * b[k] + (t3 - t2) * h * d1; }
        o[0] = z; return o;
    }
    static float Slope(float a, float b) => a * b <= 0 ? 0 : 2 * a * b / (a + b);

    // ---- hull from behind the mast housing to the fan ring: half widths at the deck, the upper and lower side line and the keel
    static readonly float[][] hull = {
        //          z    deck x  y     upper x y    lower x y     keel x  y
        new[] { -.50f, .330f, .775f, .560f, .47f, .585f, -.05f, .335f, -.650f },
        new[] { -.95f, .285f, .782f, .500f, .51f, .525f,  .07f, .280f, -.450f },
        new[] { -1.45f, .205f, .786f, .415f, .54f, .440f, .17f, .205f, -.255f },
        new[] { -2.54f, .125f, .800f, .300f, .545f, .325f, .275f, .140f, -.030f },
        new[] { -4.20f, .090f, .905f, .212f, .665f, .230f, .475f, .095f, .255f },
        new[] { -5.32f, .062f, 1.03f, .160f, .800f, .176f, .640f, .066f, .520f } };
    static V[] HullRing(float z)
    {
        var s = At(hull, z); var ring = Poly(Both((s[1], s[2]), (s[3], s[4]), (s[5], s[6]), (s[7], s[8])), Lerp(.07f, .03f, Math.Clamp((-z - .5f) / 3, 0, 1)), 3); float into = Math.Clamp((z + .74f) / .20f, 0, 1); into = into * into * (3 - 2 * into);
        var more = new List<V2>(); for (int i = 0; i < ring.Length; i++) { more.Add(ring[i]); if (i % 32 is 3 or 7 or 11 or 19 or 23 or 27) more.Add((ring[i] + ring[i + 1]) / 2); } ring = more.ToArray(); // the long sides may bend
        return ring.Select(p => { float w = into > 0 && MathF.Abs(p.X) > .02f ? RearWidth(p.Y) : -1; return new V(w > 0 ? Lerp(p.X, MathF.CopySign(w + .003f, p.X), into) : p.X, p.Y, z); }).ToArray();
    }
    static List<float> Steps(float a, float b, float step) { int n = Math.Max(1, (int)MathF.Ceiling(MathF.Abs(b - a) / step)); return Enumerable.Range(0, n + 1).Select(i => Lerp(a, b, (float)i / n)).ToList(); }
    static float SideX(float z, float y) { var s = At(hull, z); return y > s[4] ? Lerp(s[3], s[1], (y - s[4]) / (s[2] - s[4])) : y > s[6] ? Lerp(s[5], s[3], (y - s[6]) / (s[4] - s[6])) : Lerp(s[7], s[5], (y - s[8]) / (s[6] - s[8])); }

    // One length of hull with everything in it.
    public static Mesh Hull(float a, float b)
    {
        var m = Shell(Steps(a, b, .16f).Select(HullRing).ToList(), .010f, Skin, Pr); m.Add(Inside(a, b));
        // side details that only fit one length
        if (a > -.6f) for (int k = -1; k <= 1; k += 2)
        {
            m = Recess(m, new V(k * SideX(-.99f, .24f), .24f, -.99f), new V(-k, 0, 0), Rect(.34f, .30f, .03f), .035f, Gm, Dk, 0, .12f); for (int i = 0; i < 6; i++) m.Add(Box(new V(k * (SideX(-.99f, .12f + .05f * i) - .010f), .115f + .05f * i, -.99f), new V(.045f, .006f, .335f), .002f, Gm, 0, 0, k * .6f));
            Closet(ref m, 0, k);
        }
        if (a < -1f && a > -1.5f) for (int k = -1; k <= 1; k += 2) { m = Hole(m, new V(k * SideX(EquipZ, EquipY), EquipY, EquipZ), new V(-k, 0, 0), Rect(EquipW, EquipH, .03f), .020f, Gm, 0, .13f); m.Add(Side((k > 0 ? Radios() : Hydraulics()).Map(p => p + V.UnitX * EquipOut(p.Z)), k)); Closet(ref m, 1, k); Dispenser(ref m, k, -1.98f, .14f); }
        if (a < -2f && a > -3f) for (int k = -1; k <= 1; k += 2) { Blade(m, new V(k * SideX(-3.72f, .52f), .52f, -3.72f), k); }
        if (a < -4f) for (int k = -1; k <= 1; k += 2) Hatch(m, k, -4.52f, .62f, .22f, .12f);
        if (a != LidA) m.Add(Cover(a, b)); if (b < -5.2f) m.Add(Fillet(Along(new[] { -4.98f, -5.10f, -5.20f, -5.30f, -5.45f, -5.75f }.Select(z => HullRing(MathF.Max(z, -5.32f)).Select(p => p with { Z = z }).ToArray()).ToList()), Target("shroud", () => new[] { shroud }), .24f, .10f, Skin, true)); return m;
    }
    static V Outward(float z, float y, int k) { float e = .02f; var p = new V(SideX(z, y), y, z); var dy = new V(SideX(z, y + e), y + e, z) - p; var dz = new V(SideX(z + e, y), y, z + e) - p; var n = V.Normalize(V.Cross(dy, dz)); if (n.X < 0) n = -n; return new V(n.X * k, n.Y, n.Z); }
    static void Hatch(Mesh m, int k, float z, float y, float w, float h)
    {
        var n = Outward(z, y, k); var at = new V(k * SideX(z, y), y, z); var skin = m.Where(t => m.M[t] == Skin); m.Add(Plate(skin, at, -n, Rect(w, h, .02f), .005f, Skin));
        var r = V.Normalize(V.Cross(V.UnitY, -n)); var u = V.Cross(-n, r); foreach (float s in new[] { -.36f, .36f }) m.Add(Box(at + n * .007f + r * (w * s) + u * (h * .40f - .005f), new V(.012f, .022f, .030f), .002f, Gm)); // latches
    }
    // Decoy launcher let into the skin: a tray with rows of tubes.
    static void Dispenser(ref Mesh m, int k, float z, float y)
    {
        var n = Outward(z, y, k); var at = new V(k * SideX(z, y), y, z); m = Recess(m, at, -n, Rect(.23f, .15f, .008f), .022f, Gm, Gm, 0, .08f); var r = V.Normalize(V.Cross(V.UnitY, -n)); var u = V.Cross(-n, r);
        for (int i = 0; i < 6; i++) for (int j = 0; j < 4; j++) { var c = at - n * .023f + r * (-.09f + .036f * i) + u * (-.051f + .034f * j); m.Add(Lathe(c, n, 10, St, (0, .0145f), (.012f, .0145f), (.012f, .011f), (.002f, .011f))); }
    }
    static void Blade(Mesh m, V at, int k) => m.Add(Foil(new[] { (at, new V(0, 0, -.16f), .012f), (at + new V(k * .13f, -.12f, -.07f), new V(0, 0, -.07f), .006f) }, new V(k, -.9f, 0), Skin, 6));

    // ---- equipment bays in both sides of the rear body, behind one large door each
    const float EquipZ = -1.72f, EquipY = .385f, EquipW = .70f, EquipH = .27f; const float LidA = -2.54f, LidB = -4.2f;
    public static readonly V EquipHinge = new(SideX(EquipZ, EquipY + EquipH / 2) + .004f, EquipY + EquipH / 2, EquipZ), EquipAxis = V.Normalize(new V(SideX(EquipZ + .33f, EquipY + EquipH / 2) - SideX(EquipZ - .33f, EquipY + EquipH / 2), 0, .66f));
    public static Mesh EquipDoor()
    {
        var at = new V(SideX(EquipZ, EquipY), EquipY, EquipZ); var m = Lid(Shell(Steps(-1.23f, -2.54f, .16f).Select(HullRing).ToList(), .010f, Skin, Pr), at, -V.UnitX, EquipW, EquipH, .03f, .010f, .13f);
        foreach (float z in new[] { -.25f, 0, .25f }) { float y = EquipY - EquipH / 2 + .028f; Catch(m, new V(SideX(EquipZ + z, y), y, EquipZ + z), Outward(EquipZ + z, y, 1), EquipAxis); } foreach (float z in new[] { -.27f, .20f }) m.Add(Lathe(EquipHinge + EquipAxis * z, EquipAxis, 10, Gm, (0, .0065f), (.07f, .0065f))); return m;
    }
    // two small closets in each side: oxygen bottles behind the engine pylon (0), a battery near the boom (1), each with its own door
    const float ClosetR = .02f; static readonly (float z, float y, float w, float h, float d)[] closets = { (-1.03f, .60f, .30f, .17f, .115f), (-2.32f, .425f, .25f, .165f, .135f) };
    static (V at, V n, V r, V u) ClosetFrame(int i) { var c = closets[i]; var n = Outward(c.z, c.y, 1); var r = V.Normalize(V.Cross(V.UnitY, -n)); return (new V(SideX(c.z, c.y), c.y, c.z), n, r, V.Cross(-n, r)); }
    public static V ClosetHinge(int i) { var (at, n, r, u) = ClosetFrame(i); return at + u * (closets[i].h / 2) + n * .004f; }
    public static V ClosetAxis(int i) => ClosetFrame(i).r;
    static void Closet(ref Mesh m, int i, int k)
    {
        var (at, n, r, u) = ClosetFrame(i); var c = closets[i]; V S(V p) => new(p.X * k, p.Y, p.Z); m = Recess(m, S(at), S(-n), Rect(c.w, c.h, ClosetR), c.d, Pr, Pr, 0, c.d + .03f);
        m.Add(Side((i == 0 ? Oxygen() : Battery()).Map(p => at + n * p.X + u * p.Y + r * p.Z), k));
    }
    // drawn in the closet's own axes: x out of the opening, y up, z forwards
    static Mesh Oxygen()
    {
        var m = new Mesh(); var Gr = K(C.Green); foreach (float y in new[] { -.041f, .041f })
        {
            m.Add(Lathe(new V(-.070f, y, -.135f), V.UnitZ, 22, Gr, (0, .010f), (.006f, .024f), (.018f, .034f), (.032f, .037f), (.165f, .037f), (.182f, .033f), (.194f, .020f), (.200f, .012f))); m.Add(Lathe(new V(-.070f, y, -.062f), V.UnitZ, 22, Wh, (0, .0373f), (.001f, .0378f), (.034f, .0378f), (.035f, .0373f)));
            foreach (float z in new[] { -.098f, .008f }) { m.Add(Lathe(new V(-.070f, y, z), V.UnitZ, 22, St, (0, .0373f), (.001f, .0390f), (.011f, .0390f), (.012f, .0373f))); m.Add(Box(new V(-.030f, y, z + .006f), new V(.008f, .016f, .010f), .001f, Gm)); }
            m.Add(Lathe(new V(-.070f, y, .062f), V.UnitZ, 8, K(C.Burnt), (0, .012f), (.022f, .012f), (.024f, .009f))); m.Add(Lathe(new V(-.060f, y, .075f), V.UnitX, 14, Gr, (0, .005f), (.014f, .005f), (.015f, .013f), (.021f, .013f), (.022f, .010f))); // valve and its hand wheel
            m.Add(Pipe(.0035f, 7, K(C.Copper), new V(-.070f, y, .084f), new V(-.070f, y, .098f), new V(-.078f, y * .55f, .110f)));
        }
        m.Add(Box(new V(-.082f, 0, .118f), new V(.040f, .062f, .030f), .003f, St)); m.Add(Lathe(new V(-.063f, .012f, .118f), V.UnitX, 18, Dk, (0, .0145f), (.012f, .0145f), (.013f, .0125f))); m.Add(Lathe(new V(-.0505f, .012f, .118f), V.UnitX, 18, Wh, (0, .0120f), (.0012f, .0120f), (.0013f, 0))); m.Add(Box(new V(-.0485f, .015f, .1195f), new V(.001f, .009f, .0016f), 0, K(C.Red), .5f)); // pressure gauge
        m.Add(Lathe(new V(-.063f, -.020f, .118f), V.UnitX, 6, K(C.Tip), (0, .008f), (.010f, .008f), (.012f, .005f))); m.Add(Pipe(.004f, 7, K(C.Copper), new V(-.082f, .030f, .118f), new V(-.082f, .050f, .118f), new V(-.090f, .066f, .110f), new V(-.112f, .070f, .100f))); // filler, line to the cabin
        return m;
    }
    static Mesh Battery()
    {
        var m = new Mesh(); m.Add(Box(new V(-.085f, -.012f, -.004f), new V(.086f, .116f, .190f), .005f, K(C.Seat))); m.Add(Box(new V(-.085f, .050f, -.004f), new V(.090f, .012f, .194f), .003f, Gm)); m.Add(Box(new V(-.085f, -.076f, -.004f), new V(.098f, .008f, .214f), .002f, St));
        foreach (float z in new[] { -.070f, .062f }) { m.Add(Box(new V(-.0405f, -.012f, z), new V(.004f, .122f, .014f), .001f, St)); m.Add(Lathe(new V(-.040f, .046f, z), V.UnitX, 6, Gm, (0, .006f), (.007f, .006f))); m.Add(Lathe(new V(-.040f, -.066f, z), V.UnitX, 6, Gm, (0, .006f), (.007f, .006f))); } // hold-down straps
        m.Add(Box(new V(-.0405f, .016f, -.004f), new V(.003f, .034f, .084f), .001f, K(C.Tip))); foreach (float y in new[] { .024f, .016f, .008f }) m.Add(Box(new V(-.0385f, y, -.004f), new V(.0012f, .0028f, y == .024f ? .066f : .050f), 0, Dk)); // data plate
        m.Add(Box(new V(-.036f, -.034f, -.018f), new V(.014f, .036f, .054f), .003f, Dk)); m.Add(Lathe(new V(-.030f, -.034f, -.018f), V.UnitZ, 12, K(C.Red), (-.022f, .009f), (.022f, .009f))); foreach (float q in new[] { -1f, 1f }) m.Add(Pipe(.0065f, 8, q < 0 ? K(C.Red) : Rb, new V(-.034f, -.034f + q * .008f, .008f), new V(-.032f, -.032f + q * .008f, .040f), new V(-.044f, -.020f + q * .010f, .098f), new V(-.075f, .010f + q * .010f, .112f), new V(-.130f, .020f + q * .010f, .114f))); // quick plug with its two cables
        m.Add(Pipe(.0050f, 7, Wh, new V(-.090f, .056f, -.085f), new V(-.090f, .070f, -.092f), new V(-.090f, .070f, -.108f), new V(-.100f, -.030f, -.114f), new V(-.128f, -.060f, -.114f))); return m; // vent tube
    }
    public static Mesh ClosetDoor(int i)
    {
        var (at, n, r, u) = ClosetFrame(i); var c = closets[i]; var m = Lid(Shell((i == 0 ? Steps(-.50f, -1.23f, .16f) : Steps(-1.23f, -2.54f, .16f)).Select(HullRing).ToList(), .010f, Skin, Pr), at, -n, c.w, c.h, ClosetR, .010f, .06f);
        foreach (float s in new[] { -.34f, .34f }) { Catch(m, at + r * (c.w * s) - u * (c.h / 2 - .022f), n, r); m.Add(Lathe(ClosetHinge(i) + r * (c.w * s - .02f), r, 10, Gm, (0, .0055f), (.04f, .0055f))); } return m;
    }
    static float EquipOut(float z) => SideX(z, EquipY) - .305f; // everything stands just behind the door, which follows the body as it narrows
    static void BackWall(Mesh m, float x) // what the bay is built into: a stiffened wall, a shelf and the frames at its ends
    {
        m.Add(Box(new V(x, EquipY, EquipZ), new V(.006f, EquipH + .06f, EquipW + .02f), .001f, Pr)); foreach (float z in new[] { -.24f, 0, .24f }) m.Add(Box(new V(x + .008f, EquipY, EquipZ + z), new V(.014f, EquipH + .05f, .018f), .002f, Pr));
        m.Add(Box(new V(x + .085f, EquipY - EquipH / 2 + .002f, EquipZ), new V(.18f, .006f, EquipW - .01f), .001f, Pr)); foreach (float s in new[] { -1f, 1f }) m.Add(Box(new V(x + .075f, EquipY, EquipZ + s * (EquipW / 2 + .006f)), new V(.16f, EquipH + .04f, .006f), .001f, Pr));
    }
    static Mesh Radios() // right side: five boxes of electronics in a rack, their plugs and the loom that joins them
    {
        var m = new Mesh(); BackWall(m, .100f); float y0 = EquipY - EquipH / 2 + .008f; int n = 0; var loom = new List<V>();
        foreach (var (z, w, h, mat) in new[] { (-.265f, .125f, .175f, Dk), (-.125f, .125f, .155f, Gm), (.008f, .110f, .190f, Dk), (.135f, .115f, .150f, Gm), (.265f, .115f, .175f, Dk) })
        {
            var c = new V(.178f, y0 + h / 2, EquipZ + z); float f = c.X + .070f; m.Add(Box(c, new V(.14f, h, w), .004f, mat)); m.Add(Box(new V(f + .002f, y0 + h / 2, c.Z), new V(.005f, h - .016f, w - .014f), .002f, St)); // face plate
            for (int i = 0; i < 6; i++) m.Add(Box(new V(c.X + .005f, y0 + h + .001f, c.Z + w * (-.36f + .144f * i)), new V(.11f, .008f, .005f), .001f, mat)); // cooling fins
            m.Add(Pipe(.0035f, 6, Dk, new V(f + .004f, y0 + h * .82f, c.Z - w * .30f), new V(f + .024f, y0 + h * .82f, c.Z - w * .30f), new V(f + .024f, y0 + h * .82f, c.Z + w * .30f), new V(f + .004f, y0 + h * .82f, c.Z + w * .30f)));
            m.Add(Box(new V(f + .005f, y0 + h * .60f, c.Z), new V(.002f, .022f, w * .55f), .0005f, n % 2 == 0 ? Wh : K(C.Tip)));
            foreach (float a in new[] { -.24f, .24f }) { var q = new V(f + .004f, y0 + h * .28f, c.Z + w * a); m.Add(Lathe(q, V.UnitX, 12, Gm, (0, .012f), (.012f, .012f), (.013f, .009f), (.022f, .009f))); m.Add(Pipe(.0045f, 6, a < 0 ? Wi : Rb, q + new V(.018f, 0, 0), q + new V(.030f, -.010f, 0), q + new V(.026f, .010f - h * .28f + .010f, .012f), q + new V(.012f, -h * .28f + .012f, .030f))); }
            foreach (float a in new[] { -1f, 1f }) foreach (float e in new[] { .07f, .93f }) m.Add(Lathe(new V(f + .004f, y0 + .010f + (h - .020f) * e, c.Z + a * (w / 2 - .013f)), V.UnitX, 6, St, (0, .0035f), (.003f, .0035f))); n++;
        }
        for (float z = -.33f; z < .331f; z += .06f) loom.Add(new V(.262f, y0 + .012f, EquipZ + z)); m.Add(Pipe(.009f, 8, Rb, loom.ToArray())); foreach (float z in new[] { -.30f, -.19f, -.06f, .07f, .20f, .31f }) m.Add(Lathe(new V(.262f, y0 + .012f, EquipZ + z - .004f), V.UnitZ, 10, Wh, (0, .0105f), (.008f, .0105f)));
        return m;
    }
    static Mesh Hydraulics() // left side: fluid tank, pump, two filters, an accumulator and the pipes between them
    {
        var m = new Mesh(); BackWall(m, .070f); float y0 = EquipY - EquipH / 2 + .006f; var Cu = K(C.Copper); V P(float x, float y, float z) => new(x, y0 + y, EquipZ + z);
        m.Add(Lathe(P(.135f, .125f, .325f), -V.UnitZ, 24, Wh, (0, .020f), (.010f, .045f), (.028f, .058f), (.190f, .058f), (.208f, .045f), (.218f, .020f))); foreach (float z in new[] { .285f, .155f }) { m.Add(Lathe(P(.135f, .125f, z), -V.UnitZ, 24, St, (0, .0585f), (.001f, .0600f), (.017f, .0600f), (.018f, .0585f))); m.Add(Box(P(.135f, .038f, z - .009f), new V(.08f, .065f, .014f), .002f, Pr)); }
        m.Add(Lathe(P(.135f, .180f, .22f), V.UnitY, 14, Rd2, (0, .020f), (.016f, .020f), (.018f, .014f), (.026f, .014f))); m.Add(Box(P(.196f, .125f, .22f), new V(.006f, .070f, .012f), .001f, Dk)); m.Add(Box(P(.1995f, .118f, .22f), new V(.002f, .040f, .006f), .0005f, K(C.Tip))); // filler cap, sight glass
        m.Add(Lathe(P(.130f, .062f, .045f), -V.UnitZ, 18, Gm, (0, .030f), (.004f, .044f), (.060f, .044f), (.064f, .036f), (.120f, .036f), (.124f, .024f), (.140f, .022f))); for (int i = 0; i < 7; i++) m.Add(Lathe(P(.130f, .062f, .034f - .008f * i), -V.UnitZ, 18, Gm, (0, .044f), (.001f, .049f), (.003f, .049f), (.004f, .044f))); // pump with cooling ribs
        foreach (float z in new[] { -.150f, -.225f }) { m.Add(Box(P(.130f, .165f, z), new V(.060f, .034f, .060f), .005f, St)); m.Add(Lathe(P(.130f, .150f, z), -V.UnitY, 18, Gm, (0, .026f), (.070f, .026f), (.078f, .022f), (.082f, .010f))); m.Add(Lathe(P(.130f, .066f, z), -V.UnitY, 6, St, (0, .010f), (.010f, .010f))); m.Add(Lathe(P(.130f, .182f, z), V.UnitY, 10, Rd2, (0, .007f), (.010f, .007f), (.012f, .005f))); }
        m.Add(Lathe(P(.130f, .040f, -.305f), V.UnitY, 20, K(C.Tip), (0, .012f), (.006f, .026f), (.020f, .036f), (.130f, .036f), (.146f, .024f), (.152f, .010f))); m.Add(Lathe(P(.130f, .190f, -.305f), V.UnitY, 10, St, (0, .009f), (.018f, .009f))); m.Add(Lathe(P(.160f, .205f, -.305f), V.UnitX, 18, Dk, (0, .018f), (.010f, .018f))); m.Add(Lathe(P(.1705f, .205f, -.305f), V.UnitX, 18, Wh, (0, .015f), (.001f, .015f))); // accumulator and its gauge
        m.Add(Pipe(.007f, 8, Cu, P(.135f, .125f, .110f), P(.135f, .125f, .085f), P(.175f, .125f, .070f), P(.175f, .062f, .050f), P(.150f, .062f, .035f))); m.Add(Pipe(.006f, 8, Cu, P(.160f, .080f, -.060f), P(.175f, .165f, -.075f), P(.160f, .165f, -.120f))); m.Add(Pipe(.006f, 8, Cu, P(.158f, .165f, -.170f), P(.180f, .165f, -.188f), P(.158f, .165f, -.205f))); m.Add(Pipe(.006f, 8, Cu, P(.158f, .170f, -.245f), P(.185f, .205f, -.270f), P(.165f, .205f, -.300f)));
        m.Add(Pipe(.008f, 8, Rb, P(.135f, .070f, .27f), P(.155f, .020f, .24f), P(.155f, .016f, .02f), P(.150f, .030f, -.02f))); m.Add(Pipe(.005f, 6, Wi, P(.100f, .035f, -.09f), P(.165f, .012f, -.10f), P(.170f, .012f, -.33f))); return m;
    }
    static readonly int Rd2 = K(C.Red), Wh = K(C.White);
    // the cover over the middle of the shaft swings open along its left foot
    public static readonly V ShaftHinge = new(-.090f, (Deck(LidA) + Deck(LidB)) / 2, (LidA + LidB) / 2), ShaftAxis = V.Normalize(new V(0, Deck(LidA + -.02f) - Deck(LidB + .02f), LidA - LidB));
    public static Mesh ShaftLid() { var m = Cover(LidA - .003f, LidB + .003f); foreach (float z in new[] { -2.75f, -3.35f, -3.95f }) { float w = Lerp(.095f, .062f, (-z - 2.4f) / 2.9f); Catch(m, new V(w, Deck(z) + .012f, z), V.UnitX, V.UnitZ); m.Add(Lathe(new V(-w, Deck(z) + .004f, z - .03f), V.UnitZ, 10, Gm, (0, .006f), (.06f, .006f))); } return m; }
    // Cover over the tail drive shaft, with its row of round openings; the shaft turns in bearings inside.
    static float Deck(float z) => At(hull, z)[2];
    static Mesh Cover(float a, float b)
    {
        float z0 = MathF.Min(a, -2.42f), z1 = MathF.Max(b, -5.30f); var m = new Mesh(); if (z0 <= z1) return m;
        V[] R(float z) { float y = Deck(z), w = Lerp(.095f, .062f, (-z - 2.4f) / 2.9f), h = Lerp(.115f, .085f, (-z - 2.4f) / 2.9f); return Poly(new[] { new V2(w, y - .02f), new V2(w * .92f, y + h * .75f), new V2(w * .55f, y + h), new V2(-w * .55f, y + h), new V2(-w * .92f, y + h * .75f), new V2(-w, y - .02f) }, .012f, 2).Select(p => new V(p.X, p.Y, z)).ToArray(); }
        m = Shell(Steps(z0, z1, .2f).Select(R).ToList(), .005f, Skin, Dk);
        for (float z = -2.60f; z > -5.2f; z -= .165f) if (z < z0 - .05f && z > z1 + .05f) for (int k = -1; k <= 1; k += 2) { float w = Lerp(.095f, .062f, (-z - 2.4f) / 2.9f), h = Lerp(.115f, .085f, (-z - 2.4f) / 2.9f); m = Hole(m, new V(k * w * .95f, Deck(z) + h * .40f, z), new V(-k, 0, 0), Circle(.030f, 18), .012f, Gm, 0, .035f); }
        return m;
    }
    static float ShaftY(float z) => Deck(z) + .035f;
    static Mesh Inside(float a, float b)
    {
        var m = new Mesh(); float len = MathF.Abs(b - a);
        // ring frames with lightening holes, one just inside each end and more between them
        int n = Math.Max(2, (int)MathF.Round(len / .42f) + 1); for (int i = 0; i < n; i++) { float z = Lerp(a - .035f, b + .035f, (float)i / (n - 1)); var o = Inset2(HullRing(z), .0105f); var c = Inset2(HullRing(z), z > -1.6f ? .075f : .050f); foreach (float s in new[] { -1f, 1f }) m.Add(Ring(o, c, new V(0, 0, s), Pr).Map(p => p + new V(0, 0, s * .006f))); m.Add(Band(c, .006f, Pr)); var f = Inset2(HullRing(z), z > -1.6f ? .075f : .050f); m.Add(Band(f, .018f, Pr)); }
        // stringers along the skin
        var ring0 = Inset2(HullRing(a - .01f), .027f); int count = ring0.Length; for (int i = 2; i < count; i += 4) { int j = i; var pts = Steps(a, b, .16f).Select(z => Inset2(HullRing(z), .027f)[j]).ToArray(); m.Add(Pipe(.008f, 4, Pr, pts)); }
        // tail drive shaft on its hangers
        if (b < -1.0f) { var s = Steps(MathF.Min(a + .01f, -1.2f), b + .01f, .5f).Select(z => new V(0, ShaftY(z), z)).ToArray(); m.Add(Pipe(.022f, 14, St, s)); for (float z = MathF.Min(a, -1.3f) - .3f; z > b + .06f; z -= .62f) { var at = new V(0, ShaftY(z), z); var d = new V(0, ShaftY(z - .1f) - ShaftY(z + .1f), -.2f); m.Add(Lathe(at - V.Normalize(d) * .03f, d, 16, Gm, (0, .024f), (.004f, .040f), (.056f, .040f), (.06f, .024f))); m.Add(Box(at + new V(0, -.055f, 0), new V(.07f, .05f, .03f), .004f, Gm)); } }
        // control rods, a wiring loom and a pressure line
        V Run(float z, float fx, float fy) { var s = At(hull, z); return new V(s[5] * fx, Lerp(s[8], s[2], fy), z); }
        foreach (var (fx, fy, r, mat) in new[] { (.42f, .80f, .010f, St), (.52f, .80f, .010f, St), (-.55f, .72f, .014f, Rb), (-.62f, .66f, .009f, Wi), (-.50f, .64f, .007f, Wi), (-.58f, .60f, .008f, K(C.White)), (.66f, .42f, .008f, K(C.Copper)), (.70f, .38f, .006f, K(C.Red)) }) m.Add(Pipe(r, 7, mat, Steps(a - .004f, b + .004f, .35f).Select(z => Run(z, fx, fy)).ToArray()));
        return m;
    }
    static V[] Inset2(V[] l, float t) { var c = V.Zero; foreach (var p in l) c += p; c /= l.Length; var q = Inset(l, t); return V.Distance(q[0], c) < V.Distance(l[0], c) ? q : Inset(l, -t); }
    static Mesh Band(V[] l, float half, int mat) { var a = l.Select(p => p + new V(0, 0, half)).ToArray(); var b = l.Select(p => p - new V(0, 0, half)).ToArray(); var m = Strip(new[] { a, b }, mat); var c = V.Zero; foreach (var p in l) c += p; c /= l.Length; return Facing(m, c); }
    static Mesh Facing(Mesh m, V c) { float s = 0; for (int t = 0; t < m.Tris; t++) s += V.Dot(m.N(t), c - m.C(t)); return s < 0 ? m.Map(p => p, true) : m; } // turns a band so that it looks at c

    // ---- spine: gearbox and drive cover from the mast housing down to the boom
    static readonly float[][] spine = {
        new[] { -.40f, .150f, 1.385f, .222f, 1.25f, .240f, .72f },
        new[] { -.80f, .150f, 1.385f, .222f, 1.24f, .245f, .72f },
        new[] { -1.30f, .125f, 1.300f, .195f, 1.16f, .225f, .72f },
        new[] { -1.90f, .085f, 1.115f, .142f, 1.00f, .175f, .74f },
        new[] { -2.48f, .055f, .925f, .092f, .89f, .108f, .76f } };
    // hatch over the main gearbox, hinged along its left edge
    const float GearW = .235f, GearL = .43f; static readonly V gearAt = new(0, 1.385f, -.665f); public static readonly V GearHinge = new(-GearW / 2, 1.391f, -.665f);
    // a lid cut out of a shell: the outside keeps its shape, with an edge as thick as the skin and stiffeners behind
    static Mesh Lid(Mesh shell, V at, V into, float w, float h, float corner, float thick, float reach, float turn = 0)
    {
        var (_, m) = Cut(shell, at, into, Rect(w - .008f, h - .008f, corner), -reach, reach, turn); var face = m.Where(t => m.M[t] == Skin).Weld(1e-5f, out _, out _); var back = m.Where(t => m.M[t] == Pr); m.Add(Walls(face, into * thick, Skin).Map(p => p, true));
        var (r, u) = (V.Normalize(V.Cross(MathF.Abs(into.Y) > .9f ? V.UnitZ : V.UnitY, into)), V.Zero); u = V.Cross(into, r); int n = Math.Max(2, (int)(w / .24f) + 1), k = Math.Max(2, (int)(h / .24f) + 1);
        for (int i = 0; i < n; i++) m.Add(Plate(back, at + r * ((w - .07f) * (i / (n - 1f) - .5f)), -into, Rect(.020f, h - .05f, .004f), .010f, Pr, 0, reach)); for (int i = 0; i < k; i++) m.Add(Plate(back, at + u * ((h - .07f) * (i / (k - 1f) - .5f)), -into, Rect(w - .05f, .018f, .004f), .008f, Pr, 0, reach));
        return m;
    }
    static void Catch(Mesh m, V at, V n, V along) { var v = V.Cross(n, along); m.Add(Solid(new[] { (.001f, 0f), (.006f, 0f), (.008f, .002f) }.Select(q => Rect(.034f - 2 * q.Item2, .020f - 2 * q.Item2, .004f, 2).Select(c => at + along * c.X + v * c.Y + n * q.Item1).ToArray()).ToList(), Gm)); } // flush latch
    public static Mesh GearLid()
    {
        var m = Lid(Shell(Steps(-.40f, -2.48f, .13f).Select(SpineRing).ToList(), .008f, Skin, Pr), gearAt, -V.UnitY, GearW, GearL, .025f, .008f, .05f);
        foreach (float z in new[] { -.13f, .13f }) { Catch(m, gearAt + new V(GearW / 2 - .024f, 0, z), V.UnitY, V.UnitZ); m.Add(Lathe(GearHinge + new V(0, 0, z - .03f), V.UnitZ, 10, Gm, (0, .006f), (.06f, .006f))); } return m;
    }
    static V[] SpineRing(float z) { var s = At(spine, z); return Poly(Both((s[1], s[2]), (s[3], s[4]), (s[5], s[6])), .035f, 3).Select(p => new V(p.X, p.Y, z)).ToArray(); }
    public static Mesh Spine()
    {
        var m = Shell(Steps(-.40f, -2.48f, .13f).Select(SpineRing).ToList(), .008f, Skin, Pr); for (int k = -1; k <= 1; k += 2)
        {
            float X(float z, float y) { var s = At(spine, z); return Lerp(s[3], s[5], (s[4] - y) / (s[4] - s[6])); }
            m = Recess(m, new V(k * X(-1.02f, 1.00f), 1.00f, -1.02f), new V(-k, 0, 0), Rect(.42f, .22f, .03f), .030f, Gm, Dk, 0, .08f); for (int i = 0; i < 9; i++) m.Add(Box(new V(k * (X(-.84f - .045f * i, 1.0f) - .012f), 1.00f, -.84f - .045f * i), new V(.034f, .215f, .005f), .002f, Gm, k * .6f));
            m.Add(Plate(m.Where(t => m.M[t] == Skin), new V(k * X(-1.62f, .92f), .92f, -1.62f), new V(-k, 0, 0), Rect(.36f, .15f, .02f), .005f, Skin)); m.Add(Plate(m.Where(t => m.M[t] == Skin), new V(k * X(-.58f, .98f), .98f, -.58f), new V(-k, 0, 0), Rect(.26f, .30f, .02f), .005f, Skin));
        }
        m = Hole(m, gearAt, -V.UnitY, Rect(GearW, GearL, .025f), .020f, Gm, 0, .05f);
        // cooling air: scoop on top and an outlet behind it
        V[] S(float z, float w, float h, float y) => Poly(new[] { new V2(w, y - .06f), new V2(w * .8f, y + h), new V2(-w * .8f, y + h), new V2(-w, y - .06f) }, .015f, 2).Select(p => new V(p.X, p.Y, z)).ToArray();
        m.Add(Shell(new[] { S(-1.05f, .085f, .085f, 1.345f), S(-1.15f, .088f, .088f, 1.33f), S(-1.45f, .07f, .05f, 1.26f), S(-1.75f, .035f, .012f, 1.165f) }, .008f, Skin, Dk));
        foreach (float k in new[] { -1f, 1f }) m.Add(OpenFillet(Steps(-.52f, -2.30f, .06f).Select(z => { var q = At(spine, z); return new[] { new V(k * q[3], q[4], z), new V(k * q[5], q[6], z), new V(k * q[5], q[6] - .15f, z) }; }).ToList(), Target("deck", () => new[] { HullSkin() }), .045f, .045f, new V(k, .3f, 0)));
        // closes the front behind the mast, where one looked into the bare green inside; the gearbox comes through it
        m.Add(Ring(SpineRing(-.402f).Select(p => p with { Z = -.398f }).ToArray(), Inset2(SpineRing(-.402f), .012f).Select(p => p with { Z = -.398f }).ToArray(), V.UnitZ, Skin)); m.Add(Fan(Inset2(SpineRing(-.402f), .006f).Select(p => p with { Z = -.412f }).ToArray(), V.UnitZ, Skin)); m.Add(Fan(Inset2(SpineRing(-.402f), .006f).Select(p => p with { Z = -.416f }).ToArray(), -V.UnitZ, Pr));
        foreach (float x in new[] { -.085f, 0, .085f }) m.Add(Box(new V(x, 1.305f, -.407f), new V(.010f, .110f, .012f), .002f, Skin)); m.Add(Box(new V(0, 1.250f, -.407f), new V(.34f, .010f, .012f), .002f, Skin));
        m.Add(Lathe(new V(0, 1.02f, -2.12f), new V(0, .9f, -.35f), 20, Gm, (-.05f, .045f), (.030f, .045f), (.036f, .040f), (.036f, .030f), (0, .028f))); // drain mast and beacon foot
        return m;
    }
    // The oil cooler in the air duct in front of the mast: a pack of fins on flat tubes between two tanks, and three guard bars before it.
    public static Mesh MastCooler()
    {
        var m = new Mesh(); const float y = 1.150f, z = .480f; var Cu = K(C.Copper); m.Add(Box(new V(0, y, z - .030f), new V(.274f, .226f, .008f), 0, Dk));
        for (int i = 0; i < 27; i++) m.Add(Box(new V(-.117f + .009f * i, y, z), new V(.0022f, .190f, .036f), 0, St)); for (int i = 0; i < 7; i++) m.Add(Box(new V(0, y - .084f + .028f * i, z + .003f), new V(.244f, .0060f, .036f), .0015f, Cu));
        foreach (float k in new[] { -1f, 1f }) { m.Add(Box(new V(k * .128f, y, z), new V(.020f, .222f, .052f), .005f, Gm)); m.Add(Box(new V(0, y + k * .104f, z), new V(.262f, .016f, .050f), .004f, Gm)); foreach (float q in new[] { -.075f, 0, .075f }) m.Add(Lathe(new V(k * .128f, y + q, z + .026f), V.UnitZ, 6, St, (0, .0055f), (.004f, .0055f), (.004f, 0))); }
        foreach (float x in new[] { -.066f, 0, .066f }) m.Add(Box(new V(x, y, .560f), new V(.007f, .224f, .030f), .003f, Gm)); m.Add(Pipe(.0045f, 8, Gm, new V(-.142f, y, .556f), new V(.142f, y, .556f)));
        return m;
    }
    // Main gearbox and what drives the tail, standing on the deck under the spine.
    public static Mesh Gearbox()
    {
        var m = new Mesh(); m.Add(Lathe(new V(0, .74f, -.55f), V.UnitY, 28, Gm, (0, .17f), (.03f, .19f), (.10f, .19f), (.11f, .165f), (.26f, .165f), (.27f, .185f), (.31f, .185f), (.33f, .12f), (.46f, .085f), (.50f, .085f)));
        for (int i = 0; i < 12; i++) { float a = i * MathF.PI / 6; m.Add(Lathe(new V(.178f * MathF.Cos(a), 1.045f, -.55f + .178f * MathF.Sin(a)), V.UnitY, 6, St, (0, .008f), (.014f, .008f))); }
        m.Add(Pipe(.030f, 14, St, new V(0, .90f, -.72f), new V(0, .88f, -.95f), new V(0, ShaftY(-1.12f), -1.08f), new V(0, ShaftY(-1.24f), -1.24f))); m.Add(Lathe(new V(0, .905f, -.70f), -V.UnitZ, 20, Gm, (0, .075f), (.06f, .075f), (.07f, .05f), (.10f, .05f)));
        foreach (float k in new[] { -1f, 1f }) { m.Add(Lathe(new V(k * .15f, .92f, -.58f), new V(k, .12f, 0), 16, Gm, (0, .050f), (.03f, .050f), (.035f, .035f), (.055f, .035f))); m.Add(Pipe(.010f, 8, K(C.Copper), new V(k * .12f, 1.05f, -.68f), new V(k * .17f, 1.10f, -.85f), new V(k * .13f, .95f, -1.05f), new V(k * .10f, .84f, -1.20f))); }
        m.Add(Box(new V(0, .93f, -1.22f), new V(.24f, .20f, .10f), .010f, Gm)); for (int i = 0; i < 11; i++) m.Add(Box(new V(-.10f + .02f * i, .93f, -1.165f), new V(.004f, .17f, .014f), .001f, St)); // oil cooler
        m.Add(Pipe(.013f, 8, Rb, new V(-.09f, .84f, -1.22f), new V(-.14f, .80f, -.95f), new V(-.11f, .82f, -.72f))); m.Add(Lathe(new V(.12f, .80f, -1.45f), V.UnitZ, 14, K(C.Red), (-.11f, .02f), (-.09f, .045f), (.09f, .045f), (.11f, .02f))); // fire bottle
        return m;
    }

    // ---- engine nacelle: a hollow cowling with an intake in front and a cooled exhaust turned outwards behind
    static readonly float[][] nac = {
        //        z     x     y    half w half h
        new[] { .60f, .665f, 1.060f, .222f, .205f },
        new[] { .52f, .668f, 1.060f, .250f, .235f },
        new[] { .20f, .672f, 1.055f, .285f, .275f },
        new[] { -.40f, .672f, 1.050f, .295f, .290f },
        new[] { -.95f, .664f, 1.045f, .275f, .270f },
        new[] { -1.30f, .655f, 1.045f, .235f, .235f } };
    static V[] NacRing(float z, float inset = 0) { var s = At(nac, z); float w = s[3] - inset, h = s[4] - inset; return Poly(new[] { new V2(w * .45f, h), new V2(w * .92f, h * .55f), new V2(w, -h * .10f), new V2(w * .62f, -h * .92f), new V2(-w * .70f, -h * .92f), new V2(-w * .97f, -h * .30f), new V2(-w * .92f, h * .45f), new V2(-w * .52f, h) }, .06f, 3).Select(p => new V(s[1] + p.X, s[2] + p.Y, z)).ToArray(); }
    static List<V[]> NacLoops() { var zs = new List<float> { .60f, .59f, .57f, .52f }; zs.AddRange(Steps(.52f, -1.30f, .14f).Skip(1)); float Lip(float z) => z > .595f ? .014f : z > .585f ? .005f : 0; return zs.Select(z => NacRing(z, Lip(z))).ToList(); }
    static float NacX(float y, float z) { var l = NacRing(z); float x = 0; for (int i = 0; i < l.Length; i++) { var a = l[i]; var b = l[(i + 1) % l.Length]; if ((a.Y - y) * (b.Y - y) <= 0 && MathF.Abs(a.Y - b.Y) > 1e-6f) x = MathF.Max(x, Lerp(a.X, b.X, (y - a.Y) / (b.Y - a.Y))); } return x; } // outer side at a height
    // The hatch over the engine: hinged along its top edge, opens when the helicopter is parked.
    const float HatchZ = -.360f, HatchY = 1.055f, HatchW = .96f, HatchH = .43f; static readonly V hatch = new(.945f, HatchY, HatchZ);
    public static readonly V HatchHinge = new(NacX(HatchY + HatchH / 2, HatchZ) + .004f, HatchY + HatchH / 2, HatchZ);
    public static Mesh Cowl()
    {
        var shell = Shell(NacLoops(), .010f, Skin, Pr); var (_, m) = Cut(shell, hatch, -V.UnitX, Rect(HatchW - .010f, HatchH - .010f, .025f), -.12f, .12f); var face = m.Where(t => m.M[t] == Skin).Weld(1e-5f, out _, out _); var back = m.Where(t => m.M[t] == Pr);
        m.Add(Walls(face, -V.UnitX * .010f, Skin).Map(p => p, true)); foreach (float z in new[] { -.42f, -.14f, .14f, .42f }) m.Add(Plate(back, hatch + new V(0, 0, z), V.UnitX, Rect(.022f, HatchH - .05f, .004f), .012f, Pr, 0, .12f)); foreach (float y in new[] { -.175f, .165f }) m.Add(Plate(back, hatch + new V(0, y, 0), V.UnitX, Rect(HatchW - .06f, .020f, .004f), .010f, Pr, 0, .12f));
        foreach (float z in new[] { -.38f, -.13f, .13f, .38f }) { float y = HatchY - .185f; m.Add(Box(new V(NacX(y, HatchZ + z) + .002f, y, HatchZ + z), new V(.012f, .026f, .036f), .002f, Gm, 0, 0, -.44f)); }
        foreach (float z in new[] { -.36f, 0, .36f }) m.Add(Lathe(HatchHinge + new V(0, 0, z - .035f), V.UnitZ, 10, Gm, (0, .008f), (.07f, .008f)));
        m.Add(Pipe(.005f, 6, St, hatch + new V(-.040f, -.10f, .27f), hatch + new V(-.044f, .02f, .27f), hatch + new V(-.060f, .10f, .24f))); return m; // folded prop rod
    }
    public static Mesh Nacelle()
    {
        var m = Shell(NacLoops(), .010f, Skin, Pr);
        // frames inside, seen when the cowling comes off
        foreach (float z in new[] { .155f, -.875f, -1.22f }) { var o = NacRing(z, .011f); var i = NacRing(z, .040f); foreach (float s in new[] { -1f, 1f }) m.Add(Ring(o, i, new V(0, 0, s), Pr).Map(p => p + new V(0, 0, s * .005f))); m.Add(Band(i, .005f, Pr)); }
        // intake duct down to the compressor face, with a rim that catches grit
        V[] Duct(float z) { float t = Math.Clamp((.60f - z) / .42f, 0, 1); t = t * t * (3 - 2 * t); var a = NacRing(.60f, .026f); var c = new V(.66f, 1.045f, z); return a.Select(p => { var d = new V(p.X - .665f, p.Y - 1.06f, 0); return V.Lerp(new V(p.X, p.Y, z), c + V.Normalize(d) * .150f, t); }).ToArray(); }
        var duct = Strip(Steps(.592f, .18f, .045f).Select(Duct).ToList(), Dk); m.Add(Facing(duct, new V(.66f, 1.05f, .4f)));
        // the engine stands in a closed bay: a firewall round its front flange
        { var o = NacRing(.168f, .010f); var c = new V(.66f, 1.045f, .168f); var i = o.Select(p => c + V.Normalize(p - c) * .152f).ToArray(); m.Add(Ring(o, i, -V.UnitZ, Pr)); m.Add(Ring(o.Select(p => p - V.UnitZ * .004f).ToArray(), o.Select(p => c + V.Normalize(p - c) * (V.Distance(p, c) - .018f) - V.UnitZ * .004f).ToArray(), -V.UnitZ, Pr)); }
        foreach (float y in new[] { .96f, 1.06f, 1.16f }) m.Add(Box(new V(.663f, y, .565f), new V(.40f - MathF.Abs(y - 1.06f) * .7f, .012f, .035f), .003f, Gm)); foreach (float x in new[] { .56f, .665f, .77f }) m.Add(Box(new V(x, 1.055f, .555f), new V(.010f, .37f - MathF.Abs(x - .665f) * .8f, .025f), .003f, Gm)); // ice and stone guard
        Mesh Outer() => m.Where(t => m.M[t] == Skin && m.C(t).Z < .58f); float X(float y) => y > 1.02f ? .945f : .93f;
        m = Hole(m, hatch, -V.UnitX, Rect(HatchW, HatchH, .03f), .022f, Gm, 0, .12f); m.Add(Plate(Outer(), new V(X(1.05f), 1.06f, .30f), -V.UnitX, Rect(.22f, .30f, .03f), .006f, Skin, 0, .12f));
        foreach (float z in new[] { .23f, .37f }) m.Add(Box(new V(NacX(.93f, z) + .004f, .93f, z), new V(.012f, .024f, .034f), .002f, Gm, 0, 0, -.44f)); // latches
        m = Recess(m, new V(X(1.05f), 1.06f, -1.06f), -V.UnitX, Rect(.20f, .20f, .02f), .025f, Gm, Dk, 0, .12f); for (int i = 0; i < 5; i++) m.Add(Box(new V(.908f, .985f + .037f * i, -1.06f), new V(.036f, .005f, .195f), .002f, Gm, 0, 0, .7f));
        // scoop for the engine bay
        V[] Sc(float z, float w, float h) => Poly(new[] { new V2(w, -.03f), new V2(w * .75f, h), new V2(-w * .75f, h), new V2(-w, -.03f) }, .01f, 2).Select(p => new V(.655f + p.X, 1.325f + p.Y, z)).ToArray(); m.Add(Shell(new[] { Sc(-.05f, .060f, .048f), Sc(-.12f, .062f, .052f), Sc(-.35f, .045f, .025f), Sc(-.52f, .02f, .008f) }, .006f, Skin, Dk));
        m.Add(Suppressor()); return m;
    }
    // Exhaust box: hot gas is mixed with cold air and leaves sideways through vanes.
    static Mesh Suppressor()
    {
        V[] R(float z, float inset = 0) { float t = Math.Clamp((-1.26f - z) / .72f, 0, 1), o = .10f * t * t, w = Lerp(.215f, .150f, t) - inset, h = Lerp(.215f, .165f, t) - inset; return Poly(new[] { new V2(w * .6f, h), new V2(w, h * .5f), new V2(w, -h * .5f), new V2(w * .6f, -h), new V2(-w * .6f, -h), new V2(-w, -h * .5f), new V2(-w, h * .5f), new V2(-w * .6f, h) }, .03f, 2).Select(p => new V(.655f + o + p.X, 1.045f + .03f * t + p.Y, z)).ToArray(); }
        var m = Shell(Steps(-1.29f, -1.98f, .09f).Select(z => R(z)).ToList(), .012f, Gm, Dk); for (int i = 0; i < 4; i++) { float z = -1.46f - .115f * i; foreach (var (at, into, w) in new[] { (new V(.655f + .10f * MathF.Pow((-1.26f - z) / .72f, 2) + Lerp(.215f, .15f, (-1.26f - z) / .72f), 1.06f, z), -V.UnitX, .15f), (new V(.68f, 1.26f - .035f * i / 3, z), -V.UnitY, .15f) }) m = Hole(m, at, into, into.Y != 0 ? Rect(w, .055f, .02f) : Rect(.055f, w, .02f), .02f, Hot, 0, .05f); }
        m.Add(Ring(R(-1.98f, -.006f), R(-1.98f, .016f), -V.UnitZ, Hot).Map(p => p - new V(0, 0, .002f))); m.Add(Shell(new[] { R(-1.948f, -.009f), R(-1.985f, -.009f) }, .012f, Hot, Hot)); m.Add(Shell(new[] { NacRing(-1.272f, -.004f), NacRing(-1.299f, -.004f) }, .010f, Gm, Gm)); return m;
    }

    // One of the five vanes in the mouth of the exhaust, round its own middle. They close in whisper mode (plugin, class Whisper).
    public static V VaneAt(int i) => new(.66f + .048f * i, 1.075f, -1.95f);
    public static Mesh Vane(int i) { float h = i is 0 or 4 ? .20f : .30f; var m = Box(V.Zero, new V(.006f, h, .10f), .002f, St, .45f); m.Add(Lathe(new V(0, -h / 2 - .006f, 0), V.UnitY, 8, Hot, (0, 0), (0, .006f), (h + .012f, .006f), (h + .012f, 0))); return m.Map(p => p + VaneAt(i)); }

    // ---- turboshaft: compressor, gearbox underneath, combustor with its fuel ring, turbine and jet pipe
    public static Mesh Engine()
    {
        var at = new V(.66f, 1.045f, .175f); var m = new Mesh(); var B = -V.UnitZ;
        m.Add(Lathe(at, B, 32, Gm, (0, .150f), (.012f, .158f), (.03f, .158f), (.035f, .140f), (.13f, .128f), (.135f, .146f), (.155f, .146f), (.16f, .124f), (.34f, .112f), (.345f, .135f), (.365f, .135f), (.37f, .115f), (.44f, .150f), (.45f, .165f), (.47f, .165f), (.475f, .152f)));
        m.Add(Lathe(at + B * .475f, B, 32, St, (0, .150f), (.16f, .158f), (.165f, .172f), (.185f, .172f), (.19f, .150f), (.30f, .132f))); m.Add(Lathe(at + B * .775f, B, 32, Hot, (0, .132f), (.004f, .148f), (.02f, .148f), (.025f, .125f), (.20f, .118f), (.205f, .130f), (.22f, .130f), (.225f, .115f), (.52f, .120f)));
        return Engine2(m, at, B);
    }
    // Compressor face: spinner and blades, seen down the intake. Turns with the engine.
    public static readonly V CompressorAt = new(.66f, 1.045f, .187f);
    public static Mesh Compressor()
    {
        var at = new V(.66f, 1.045f, .175f); var m = new Mesh(); var B = -V.UnitZ;
        m.Add(Lathe(at - B * .055f, B, 20, St, (-.03f, 0), (-.01f, .025f), (.02f, .042f), (.055f, .05f))); for (int i = 0; i < 18; i++) { float a = i * MathF.PI / 9; m.Add(Box(new V(0, .098f, 0), new V(.030f, .10f, .004f), .001f, St, .7f).Map(p => at - B * .012f + new V(p.X * MathF.Cos(a) - p.Y * MathF.Sin(a), p.X * MathF.Sin(a) + p.Y * MathF.Cos(a), p.Z))); }
        m.Add(Box(at + new V(.030f, .012f, .062f), new V(.012f, .004f, .012f), .001f, K(C.Tip))); return m; // a paint mark on the spinner shows that it turns
    }
    static Mesh Engine2(Mesh m, V at, V B)
    {
        // fire bottle with its strap, valve and spray pipe
        var fb = at + new V(.200f, -.125f, -.62f); m.Add(Lathe(fb + new V(0, .046f, 0), -V.UnitY, 20, K(C.Red), (0, .012f), (.006f, .024f), (.020f, .040f), (.046f, .046f), (.072f, .040f), (.086f, .024f), (.092f, .006f))); m.Add(Lathe(fb + new V(0, .006f, 0), -V.UnitY, 20, St, (0, .0468f), (.001f, .0478f), (.011f, .0478f), (.012f, .0468f)));
        m.Add(Lathe(fb + new V(0, .066f, 0), -V.UnitY, 10, Gm, (0, .009f), (.022f, .009f))); m.Add(Pipe(.005f, 6, St, fb + new V(0, .060f, 0), fb + new V(-.004f, .085f, .02f), fb + new V(-.010f, .150f, .06f), fb + new V(-.012f, .210f, .10f))); m.Add(Pipe(.006f, 6, Gm, fb + new V(-.040f, 0, 0), fb + new V(-.075f, .015f, 0)));
        for (int i = 0; i < 12; i++) { float a = i * MathF.PI / 6; V D(float r, float z) => at + new V(r * MathF.Cos(a), r * MathF.Sin(a), -z); m.Add(Pipe(.006f, 6, K(C.Copper), D(.180f, .53f), D(.182f, .57f), D(.160f, .60f))); m.Add(Lathe(D(.150f, .56f), new V(MathF.Cos(a), MathF.Sin(a), 0), 6, St, (0, .010f), (.022f, .010f))); m.Add(Lathe(D(.146f, .148f), new V(0, 0, 1), 6, St, (0, .005f), (.016f, .005f))); }
        m.Add(Pipe(.0065f, 6, K(C.Copper), Enumerable.Range(0, 25).Select(i => at + new V(.180f * MathF.Cos(i * MathF.PI / 12), .180f * MathF.Sin(i * MathF.PI / 12), -.53f)).ToArray())); // fuel ring
        // compressor casing: stiffening rings, the row of small levers that turn the guide vanes and the ring that moves them all
        foreach (float z in new[] { .185f, .225f, .265f, .305f }) m.Add(Lathe(at + B * z, B, 32, Gm, (0, .118f), (.001f, .127f), (.007f, .127f), (.008f, .118f)));
        for (int i = 0; i < 28; i++) { float a = i * MathF.PI / 14; V D(float r, float z) => at + new V(r * MathF.Cos(a), r * MathF.Sin(a), -z); m.Add(Lathe(D(.128f, .072f), new V(MathF.Cos(a), MathF.Sin(a), 0), 6, St, (0, .005f), (.014f, .005f))); m.Add(Pipe(.0028f, 5, St, D(.141f, .072f), D(.143f, .100f))); } m.Add(Lathe(at + B * .096f, B, 32, St, (0, .1395f), (.001f, .1465f), (.009f, .1465f), (.010f, .1395f)));
        m.Add(Pipe(.006f, 8, St, at + new V(.150f, -.090f, -.150f), at + new V(.142f, -.045f, -.101f))); m.Add(Lathe(at + new V(.152f, -.098f, -.26f), V.UnitZ, 12, Gm, (0, .017f), (.085f, .017f), (.090f, .010f), (.110f, .007f))); // the jack that moves the ring
        // ignition box with two leads, bleed valve, data plate
        m.Add(Box(at + new V(.118f, .078f, -.395f), new V(.040f, .070f, .075f), .005f, St, 0, 0, .55f)); m.Add(Box(at + new V(.1425f, .090f, -.395f), new V(.002f, .034f, .050f), .0005f, K(C.Tip), 0, 0, .55f)); foreach (float q in new[] { .02f, -.015f }) m.Add(Pipe(.0045f, 6, Wi, at + new V(.128f + q * .4f, .060f + q, -.430f), at + new V(.165f, .045f + q, -.470f), at + new V(.172f, .035f + q, -.540f), at + new V(.156f, .030f + q, -.565f)));
        m.Add(Lathe(at + new V(.070f, .108f, -.30f), V.Normalize(new V(.55f, .83f, 0)), 16, St, (0, .026f), (.018f, .026f), (.020f, .034f), (.027f, .034f), (.029f, .020f), (.050f, .018f))); m.Add(Box(at + new V(.1295f, -.010f, -.245f), new V(.003f, .030f, .048f), .0005f, Wh));
        var lm = Enumerable.Range(0, 9).Select(i => at + new V(.112f + .012f * MathF.Sin(i * .8f), -.105f - .004f * (i % 2), -.05f - .055f * i)).ToArray(); m.Add(Pipe(.0065f, 8, Rb, lm)); foreach (int i in new[] { 1, 3, 5, 7 }) m.Add(Lathe(lm[i] + V.UnitZ * .004f, B, 10, Wh, (0, .0082f), (.007f, .0082f)));
        m.Add(Box(at + new V(.02f, -.170f, -.25f), new V(.17f, .10f, .20f), .012f, Gm)); for (int i = 0; i < 5; i++) m.Add(Box(at + new V(.02f, -.170f, -.18f - .035f * i), new V(.176f, .104f, .004f), .001f, Gm)); m.Add(Lathe(at + new V(.07f, -.18f, -.36f), B, 14, St, (0, .035f), (.10f, .035f), (.11f, .02f))); m.Add(Lathe(at + new V(-.04f, -.18f, -.36f), B, 14, K(C.Tank), (0, .030f), (.13f, .030f), (.14f, .015f)));
        m.Add(Pipe(.011f, 8, Rb, at + new V(.07f, -.18f, -.47f), at + new V(.15f, -.15f, -.56f), at + new V(.175f, .02f, -.62f), at + new V(.16f, .05f, -.72f))); m.Add(Pipe(.008f, 8, Wi, at + new V(.10f, -.14f, -.16f), at + new V(.16f, -.04f, -.20f), at + new V(.155f, .06f, -.40f), at + new V(.17f, .08f, -.52f))); m.Add(Pipe(.013f, 8, St, at + new V(-.03f, .13f, -.10f), at + new V(-.05f, .185f, -.20f), at + new V(-.04f, .19f, -.44f), at + new V(-.02f, .16f, -.52f)));
        // drive shaft to the main gearbox and mounts to the deck
        m.Add(Lathe(at + new V(-.10f, -.02f, -.30f), new V(-1, -.18f, -.85f), 14, Gm, (0, .05f), (.05f, .05f), (.055f, .026f), (.40f, .026f))); foreach (float z in new[] { -.42f, -.95f }) foreach (float x in new[] { -.10f, .08f }) m.Add(Pipe(.012f, 8, St, at + new V(x, -.10f, z), at + new V(x * 1.4f - .02f, -.315f, z - .03f)));
        return m;
    }

    // Listening gear for whisper mode: an arm folded flat under the front of the sponson and a bundle of microphone tubes that turns at its end.
    public static readonly V EarAt = new(.655f, -.664f, 2.02f), MicAt = EarAt + new V(0, -.018f, -.50f);
    public static Mesh EarArm()
    {
        var m = new Mesh(); var a = EarAt; m.Add(Lathe(a + new V(0, .074f, 0), -V.UnitY, 22, Gm, (0, .052f), (.022f, .052f), (.026f, .040f), (.086f, .040f), (.090f, .030f))); m.Add(Lathe(a + new V(0, -.016f, 0), -V.UnitY, 6, St, (0, .018f), (.010f, .018f)));
        V[] R(float z, float w, float h) => Rect(w, h, .008f).Select(p => a + new V(p.X, p.Y, z)).ToArray();
        m.Add(Solid(new[] { R(-.030f, .060f, .030f), R(-.12f, .050f, .030f), R(-.44f, .036f, .026f), R(-.52f, .040f, .026f) }, Gm)); foreach (float k in new[] { -1f, 1f }) m.Add(Box(a + new V(k * .023f, 0, -.27f), new V(.004f, .012f, .24f), .001f, Dk));
        m.Add(Pipe(.0055f, 6, Wi, a + new V(.030f, .018f, .01f), a + new V(.022f, .020f, -.10f), a + new V(.012f, .019f, -.30f), a + new V(.004f, .017f, -.47f)));
        foreach (float z in new[] { -.16f, -.36f }) m.Add(Box(a + new V(0, .001f, z), new V(.054f, .034f, .012f), .002f, St)); return m;
    }
    public static Mesh Mic()
    {
        var m = new Mesh(); var a = MicAt; m.Add(Lathe(a, -V.UnitY, 18, Gm, (0, .026f), (.014f, .026f), (.018f, .018f), (.030f, .018f))); var c = a + new V(0, -.072f, 0);
        m.Add(Lathe(c - V.UnitZ * .12f, V.UnitZ, 22, Gm, (0, .020f), (.008f, .036f), (.05f, .044f), (.16f, .044f), (.165f, .040f))); m.Add(Lathe(c + V.UnitZ * .13f, V.UnitZ, 22, Gm, (0, .0405f), (.004f, .0435f), (.018f, .0435f), (.022f, .0405f)));
        foreach (var (x, y) in Enumerable.Range(0, 6).Select(i => (.026f * MathF.Cos(i * MathF.PI / 3), .026f * MathF.Sin(i * MathF.PI / 3))).Append((0f, 0f)))
        {
            float l = x == 0 && y == 0 ? .30f : .25f + .02f * MathF.Sign(y); var o = c + new V(x, y, .04f); m.Add(Lathe(o, V.UnitZ, 12, Dk, (0, .0115f), (l, .0115f), (l + .001f, .0085f), (l - .012f, .0085f), (l - .013f, .001f)));
            for (int i = 0; i < 3; i++) m.Add(Lathe(o + V.UnitZ * (.125f + .026f * i), V.UnitZ, 12, St, (0, .0117f), (.001f, .0128f), (.006f, .0128f), (.007f, .0117f)));
        }
        m.Add(Pipe(.005f, 6, Wi, c + new V(0, .010f, -.118f), c + new V(0, .030f, -.135f), c + new V(0, .060f, -.075f), c + new V(0, .066f, -.02f))); return m;
    }

    // The other arm carries a camera instead: a ball between two cheeks with a big lens, a small wide one and a rangefinder window.
    public static Mesh Spotter()
    {
        var m = new Mesh(); var a = MicAt; m.Add(Lathe(a, -V.UnitY, 18, Gm, (0, .026f), (.014f, .026f), (.018f, .030f), (.028f, .030f), (.032f, .024f))); var c = a + new V(0, -.096f, 0);
        foreach (float k in new[] { -1f, 1f }) { m.Add(Box(c + new V(k * .068f, .026f, 0), new V(.012f, .086f, .050f), .004f, Gm)); m.Add(Lathe(c + new V(k * .060f, 0, 0), new V(k, 0, 0), 16, St, (0, .020f), (.018f, .020f), (.022f, .014f))); }
        m.Add(Box(a + new V(0, -.032f, 0), new V(.148f, .012f, .050f), .004f, Gm));
        m.Add(Lathe(c, V.UnitZ, 28, Gm, (-.058f, 0), (-.057f, .014f), (-.050f, .030f), (-.036f, .046f), (-.018f, .055f), (0, .058f), (.018f, .055f), (.034f, .047f), (.040f, .044f)));
        m.Add(Lathe(c, V.UnitZ, 28, Dk, (.038f, .046f), (.058f, .046f), (.060f, .044f), (.060f, .0005f)));
        void Eye(float x, float y, float r, float l) { var o = c + new V(x, y, .058f); m.Add(Lathe(o, V.UnitZ, 20, St, (0, r + .004f), (l, r + .004f), (l + .001f, r), (l - .004f, r - .001f))); m.Add(Lathe(o, V.UnitZ, 20, Bake.Lens, (l - .005f, r), (l - .003f, r * .6f), (l - .002f, .0005f))); }
        Eye(-.008f, .008f, .023f, .016f); Eye(.027f, -.016f, .009f, .008f); Eye(.004f, -.032f, .006f, .006f);
        m.Add(Pipe(.0045f, 6, Wi, a + new V(.024f, -.030f, -.030f), a + new V(.026f, -.050f, -.058f), c + new V(.014f, .010f, -.066f), c + new V(.004f, 0, -.056f))); return m;
    }

    // Pylon that carries the nacelle: grows out of the body side and wraps under the cowling.
    public static Mesh Pylon()
    {
        V[] R(float y) { float t = Math.Clamp((y + .26f) / 1.10f, 0, 1), e = t * t * (3 - 2 * t), o = Lerp(.590f, .860f, MathF.Pow(t, 1.25f)), f = Lerp(.12f, .46f, e), b = Lerp(-.42f, -.86f, e); return Poly(new[] { new V2(.46f, f - .02f), new V2(o - .07f, f), new V2(o, f - .20f), new V2(o, b + .24f), new V2(o - .09f, b), new V2(.40f, b + .02f) }, .03f, 3).Select(p => new V(p.X, y, p.Y)).ToArray(); }
        var m = Shell(Steps(-.26f, .82f, .12f).Select(R).ToList(), .009f, Skin, Pr); m.Add(Fan(R(-.258f), -V.UnitY, Skin)); m.Add(Fan(R(.815f), V.UnitY, Gm)); float O(float y) => Lerp(.590f, .860f, MathF.Pow((y + .26f) / 1.10f, 1.25f));
        foreach (float y in new[] { -.05f, .22f, .5f }) { var o = Inset2(R(y), .0095f); var i = Inset2(R(y), .05f); foreach (float s in new[] { -1f, 1f }) m.Add(Ring(o.Select(q => q).ToArray(), i, new V(0, s, 0), Pr).Map(p => p + new V(0, s * .004f, 0))); }
        Mesh S() => m.Where(t => m.M[t] == Skin); var into = V.Normalize(new V(-1, .28f, 0)); m.Add(Plate(S(), new V(O(.02f), .02f, -.15f), into, Rect(.24f, .16f, .02f), .005f, Skin, 0, .1f));
        m = Recess(m, new V(O(.60f), .60f, -.44f), into, Rect(.20f, .12f, .015f), .030f, Gm, Dk, 0, .1f); for (int i = 0; i < 4; i++) m.Add(Box(new V(O(.60f) - .012f, .60f, -.365f - .05f * i), new V(.030f, .115f, .005f), .002f, Gm, .6f, 0, -.25f));
        {
            var on = Target("side", () => new[] { body, doors, HullSkin(), SponSkin() }); m.Add(Fillet(Along(Steps(.45f, 1.20f, .05f).Select(R).ToList()), Target("nacelle", () => new[] { NacSkin() }), .075f, .075f, Skin, true)); m.Add(Fillet(Along(Steps(.10f, -.55f, .05f).Select(y => R(y)).ToList()), on, .05f, .05f, Skin, true));
            V[] In(float y, int from, int to) { var q = R(y); var a = q[from]; var b = q[to]; return new[] { a, b, b + (b - a) * 3 }; } // front and rear faces, from the outer corner inwards
            m.Add(OpenFillet(Steps(-.20f, .74f, .05f).Select(y => In(y, 4, 3)).ToList(), on, .09f, .09f, V.UnitZ)); m.Add(OpenFillet(Steps(-.20f, .74f, .05f).Select(y => In(y, 19, 20)).ToList(), on, .09f, .09f, -V.UnitZ));
        }
        m.Add(Pipe(.018f, 8, Rb, new V(.53f, -.1f, -.1f), new V(.58f, .3f, -.08f), new V(.64f, .80f, -.1f))); m.Add(Pipe(.010f, 8, Wi, new V(.52f, -.1f, -.22f), new V(.57f, .3f, -.27f), new V(.64f, .80f, -.28f))); return m;
    }

    // The original body has a slot right through it for the wing spar. With the wings off you could look through: a screwed cover closes it on each side. The wing's root swallows it.
    public static Mesh SparCover()
    {
        const float z0 = .030f, z1 = .550f, y0 = -.2235f, y1 = -.080f; float X(float z) => .6175f + (z - .06f) * .094f; var n = V.Normalize(new V(1, 0, -.094f)); var u = V.Normalize(new V(.094f, 0, 1));
        V[] L(float s, float lift) => Rect(z1 - z0 - 2 * s, y1 - y0 - 2 * s, .022f, 4).Select(q => new V(X((z0 + z1) / 2), (y0 + y1) / 2 + q.Y, (z0 + z1) / 2) + u * q.X + n * lift).ToArray();
        var m = Solid(new[] { L(0, -.022f), L(0, .0025f), L(.0015f, .0040f) }, Skin); foreach (float a in new[] { -.235f, -.08f, .08f, .235f }) foreach (float b in new[] { -.060f, .060f }) m.Add(Lathe(new V(X((z0 + z1) / 2), (y0 + y1) / 2 + b, (z0 + z1) / 2) + u * a + n * .0035f, n, 8, St, (0, .0055f), (.0022f, .0045f)));
        return m;
    }

    // ---- stub wing, right side: a box spar with a hinged flap behind it, a rack at each station and a launch rail along the tip. The stations and the outline are those of Parts.
    const float Split = -.46f; // where along the chord the flap begins, -1 = trailing edge, 1 = leading edge
    static (float half, float th, float mid) WingAt(float x) { float f = Math.Clamp((x - .5f) / 1.575f, 0, 1); return (.265f - .085f * f, .066f - .022f * f, .27f + .05f * f); }
    static float WingTh(float u) => MathF.Pow(MathF.Max(1 - MathF.Pow(MathF.Abs(u), 2.5f), 0), .4f);
    // The wing with the one heavy rack in the middle is almost twice as thick in front of the flap; the flap itself stays the same.
    static bool heavy; static float Thick(float u) { float q = Math.Clamp((u - Split) / .4f, 0, 1); return WingTh(u) * (heavy ? 1 + .85f * q * q * (3 - 2 * q) : 1); }
    static V WingPt(float x, float u, float side) { var (h, t, m) = WingAt(x); return new V(x, Parts.WingY + side * t * Thick(u), m + u * h); }
    static V[] WingRing(float x, float from, float to, float thin) // along the top from one chord point to the other and back underneath
    {
        const int n = 13; V[] Half(float side) => Enumerable.Range(0, n).Select(i => { float a = (float)i / (n - 1), u = from + (to - from) * MathF.Sin(a * MathF.PI / 2); var q = WingPt(x, u, side); q.Y = Parts.WingY + (q.Y - Parts.WingY) * thin; return q; }).ToArray();
        return Half(1).Concat(Half(-1).Reverse().Skip(1)).ToArray();
    }
    // One moving piece of the flap and the point its hinge runs through. The hinge line leans .058 back to front per metre outward.
    static readonly (float a, float b)[] flapSpan = { (.745f, 1.352f), (1.360f, 1.985f) };
    public static V FlapHinge(int i) { float x = (flapSpan[i].a + flapSpan[i].b) / 2; var (h, t, c) = WingAt(x); return new V(x, Parts.WingY + t * WingTh(Split) * .93f, c + (Split - .035f) * h); } // along the top edge, so that nothing digs into the wing when it swings up
    public static Mesh Flap(int i) { var (a, b) = flapSpan[i]; return Solid(new[] { a, (a + b) / 2, b }.Select(x => WingRing(x, Split - .045f, -1, .93f)).ToList(), Skin); }
    // one store rack under the wing, hanging down to y; the middle one is wider and deeper for the big pods
    static Mesh Rack(float at, float y, float w)
    {
        var m = new Mesh(); float lo = y + .005f, d = Parts.HangY - y; V[] R(float z, float half, float top, float bot) => Poly(new[] { new V2(-half * .72f, top), new V2(-half, (top + bot) / 2), new V2(-half * .8f, bot), new V2(half * .8f, bot), new V2(half, (top + bot) / 2), new V2(half * .72f, top) }, .010f, 2).Select(p => new V(at + p.X * w, p.Y, z)).ToArray();
        m.Add(Solid(new[] { R(.03f, .012f, -.212f, -.240f - d), R(.09f, .034f, -.207f, -.275f - d), R(.14f, .042f, -.207f, lo), R(.232f, .042f, -.207f, lo), R(.240f, .042f, -.165f, lo), R(.52f, .042f, -.165f, lo), R(.57f, .038f, -.170f, -.285f - d), R(.62f, .020f, -.185f, -.250f - d), R(.635f, .008f, -.200f, -.230f - d) }, Gm));
        foreach (float k in new[] { -1f, 1f }) { m.Add(Box(new V(at + k * .041f * w, -.235f - d / 2, .37f), new V(.005f, .070f, .17f), .002f, Dk)); m.Add(Box(new V(at + k * .041f * w, -.235f - d / 2, .20f), new V(.005f, .055f, .08f), .002f, Dk)); foreach (float z in new[] { .30f, .44f }) m.Add(Lathe(new V(at + k * .043f * w, -.212f - d / 2, z), new V(k, 0, 0), 6, St, (0, .0045f), (.003f, .0045f))); m.Add(Lathe(new V(at + k * .041f * w, -.252f - d / 2, .485f), new V(k, 0, 0), 12, Bake.Pal + (int)C.Tip, (0, .011f), (.004f, .011f))); }
        m.Add(Pipe(.006f, 6, Rb, new V(at + .030f * w, -.190f, .10f), new V(at + .050f * w, -.215f, .07f), new V(at + .040f * w, -.262f - d, .11f)));
        return m;
    }
    // The heavy rack: a deep box pylon bolted up into the spar, with a shoe along its foot and four sway braces that reach down beside the load.
    static Mesh HeavyRack()
    {
        var m = new Mesh(); const float x = Parts.MidX, z = .35f, top = Parts.WingY - .02f, low = Parts.MidY; V[] O(float y, float w, float back, float front) => Poly(new[] { new V2(-w * .35f, z - back), new V2(-w, z - back + .07f), new V2(-w, z + front - .12f), new V2(-w * .30f, z + front), new V2(w * .30f, z + front), new V2(w, z + front - .12f), new V2(w, z - back + .07f), new V2(w * .35f, z - back) }, .012f, 2).Select(p => new V(x + p.X, y, p.Y)).ToArray();
        m.Add(Solid(new[] { O(top, .092f, .27f, .31f), O(top - .10f, .078f, .27f, .31f), O(low + .040f, .072f, .30f, .34f), O(low + .034f, .072f, .30f, .34f) }, Skin)); m.Add(Solid(new[] { O(low + .036f, .086f, .33f, .37f), O(low + .012f, .086f, .33f, .37f), O(low, .074f, .31f, .35f) }, Gm));
        foreach (float k in new[] { -1f, 1f })
        {
            m.Add(Box(new V(x + k * .076f, low + .090f, z + .02f), new V(.012f, .070f, .24f), .003f, Dk)); foreach (float a in new[] { -.075f, .115f }) foreach (float b in new[] { -.022f, .022f }) m.Add(Lathe(new V(x + k * .080f, low + .090f + b, z + a), new V(k, 0, 0), 6, St, (0, .007f), (.007f, .007f)));
            foreach (float a in new[] { -.20f, .22f }) { m.Add(Box(new V(x + k * .105f, low + .018f, z + a), new V(.075f, .028f, .046f), .005f, Gm, 0, 0, k * -.35f)); m.Add(Lathe(new V(x + k * .130f, low + .012f, z + a), -V.UnitY, 10, St, (0, .010f), (.034f, .010f))); m.Add(Lathe(new V(x + k * .130f, low - .022f, z + a), -V.UnitY, 12, Rb, (0, .020f), (.010f, .022f), (.012f, .018f))); }
        }
        return m;
    }
    // One wing with a light rack at two places, or the heavy one with a single rack in the middle: the owner wants never more than that on either.
    public static Mesh Wing(bool strong = false) { heavy = strong; try { return Winglet(); } finally { heavy = false; } }
    static Mesh Winglet()
    {
        const float y = Parts.WingY; var m = Solid(new[] { .50f, .72f, 1.0f, 1.35f, 1.7f, 2.0f, 2.075f }.Select(x => WingRing(x, Split, 1, 1)).ToList(), Skin);
        float U(V p) { var (h, _, mid) = WingAt(p.X); return (p.Z - mid) / h; } for (int t = 0; t < m.Tris; t++) { V a = m.P[m.T[3 * t]], b = m.P[m.T[3 * t + 1]], c = m.P[m.T[3 * t + 2]]; if (MathF.Min(U(a), MathF.Min(U(b), U(c))) > .85f && (a.X + b.X + c.X) / 3 > .74f) m.M[t] = Rb; } // guard on the leading edge
        var skin = m.Where(t => m.M[t] == Skin); var down = -V.UnitY; float Top(float x, float z) { var (h, t, c) = WingAt(x); return y + t * Thick((z - c) / h); }
        m.Add(Plate(skin, new V(.93f, y + .07f, .33f), down, Rect(.36f, .20f, .015f), .0025f, Rb, 0, .06f)); // where the crew may stand
        foreach (var (x, z, w, l) in new[] { (1.225f, .33f, .15f, .15f), (1.60f, .33f, .30f, .13f) }) { m.Add(Plate(skin, new V(x, y + .07f, z), down, Rect(w, l, .015f), .003f, Skin, 0, .06f)); foreach (float a in new[] { -1f, 1f }) foreach (float b in new[] { -1f, 0, 1f }) { var q = new V(x + a * (w / 2 - .012f), 0, z + b * (l / 2 - .012f)); q.Y = Top(q.X, q.Z) + .002f; m.Add(Lathe(q, V.UnitY, 6, St, (0, .0045f), (.003f, .0040f))); } }
        foreach (float x in heavy ? new[] { Parts.MidX - .045f, Parts.MidX + .045f } : new[] { Parts.InnerX, Parts.OuterX }) foreach (float z in new[] { .23f, .42f }) foreach (float k in new[] { -.026f, .026f }) { var q = new V(x + k, 0, z); q.Y = Top(q.X, z) - .001f; m.Add(Lathe(q, V.UnitY, 12, Gm, (0, .012f), (.003f, .012f))); m.Add(Lathe(q + V.UnitY * .003f, V.UnitY, 6, St, (0, .008f), (.006f, .008f))); } // rack bolts right through the spar
        foreach (float x in new[] { 1.115f, 1.60f }) m.Add(Plate(skin, new V(x, y - .07f, .34f), V.UnitY, Rect(.16f, .12f, .02f), .003f, Skin, 0, .06f));
        // flap: a fixed stub at the root and at the tip; the two pieces between them move (see Flap)
        foreach (var (a, b) in new[] { (.50f, .735f), (1.995f, 2.075f) }) m.Add(Solid(new[] { a, (a + b) / 2, b }.Select(x => WingRing(x, Split - .045f, -1, .93f)).ToList(), Skin));
        foreach (float x in new[] { .84f, 1.17f, 1.60f, 1.955f }) // hinge fairings underneath, with the pin showing
        {
            var (h, t, c) = WingAt(x); float z = c + Split * h, f = y - t * WingTh(Split); V[] F(float zz, float w, float d) => Poly(new[] { new V2(-w, .012f), new V2(-w, -d), new V2(w, -d), new V2(w, .012f) }, .004f, 2).Select(p => new V(x + p.X, f + p.Y, zz)).ToArray();
            m.Add(Solid(new[] { F(z + .085f, .004f, .002f), F(z + .045f, .011f, .018f), F(z - .030f, .012f, .022f), F(z - .085f, .004f, .004f) }, Gm)); m.Add(Lathe(new V(x - .017f, f - .010f, z - .008f), V.UnitX, 8, St, (0, .006f), (.034f, .006f)));
        }
        // the root swells into the body and down onto the sponson
        V[] Root(float x) { float q = Math.Clamp((.735f - x) / .175f, 0, 1), e = q * q; var (h, t, c) = WingAt(x); const int n = 13; V[] Half(float side) => Enumerable.Range(0, n).Select(i => { float u = -1 + 2 * (1 - MathF.Cos(i * MathF.PI / (n - 1))) / 2, th = (t + .001f + (side > 0 ? .070f : .050f) * e) * Thick(u); return new V(x, y + side * th, c + u * h - (u < 0 ? -u * .11f * e : 0)); }).ToArray(); return Half(1).Concat(Half(-1).Reverse().Skip(1).SkipLast(1)).ToArray(); }
        m.Add(Solid(new[] { .735f, .72f, .70f, .68f, .66f, .64f, .62f, .60f, .58f, .54f }.Select(Root).ToList(), Skin));
        // racks: a long faired body with a hook beam, side doors, cocking handle and an umbilical
        if (!heavy) foreach (var at in new[] { Parts.InnerX, Parts.OuterX }) m.Add(Rack(at, Parts.HangY, 1));
        else
        {
            m.Add(HeavyRack()); float Low(float x, float z) { var (h, t, c) = WingAt(x); return y - t * Thick((z - c) / h); }
            // two spar caps run underneath from the root to the rack, and straps go right round the wing
            foreach (float z in new[] { .25f, .42f }) { V[] S(float x, float d) => Poly(new[] { new V2(-.026f, .020f), new V2(-.026f, -d), new V2(.026f, -d), new V2(.026f, .020f) }, .004f, 1).Select(p => new V(x, Low(x, z) + p.Y, z + p.X)).ToArray(); m.Add(Solid(new[] { S(.70f, .034f), S(1.10f, .030f), S(Parts.MidX, .026f), S(1.94f, .010f) }, Gm)); }
            foreach (float x in new[] { .98f, 1.27f, 1.93f }) { m.Add(Solid(new[] { (-.030f, 1.01f), (-.024f, 1.10f), (.024f, 1.10f), (.030f, 1.01f) }.Select(q => WingRing(x + q.Item1, Split + .12f, 1, q.Item2)).ToList(), Gm)); foreach (float z in new[] { .24f, .33f, .42f }) m.Add(Lathe(new V(x, Top(x, z) + .003f, z), V.UnitY, 6, St, (0, .009f), (.009f, .008f))); }
        }
        // launch rail along the tip: a grooved beam with a cooling bottle bulge, nose cap and tail stop
        const float rx = Parts.TipX - .030f; V[] L(float z, float w, float h) => Poly(new[] { new V2(-w, -h * .7f), new V2(-w, h * .7f), new V2(-w * .5f, h), new V2(w * .6f, h), new V2(w, h * .55f), new V2(w, -h * .55f), new V2(w * .6f, -h), new V2(-w * .5f, -h) }, .004f, 1).Select(p => new V(rx + p.X, y + p.Y, z)).ToArray();
        m.Add(Solid(new[] { L(-.24f, .012f, .022f), L(-.20f, .0275f, .045f), L(.78f, .0275f, .045f), L(.85f, .020f, .034f), L(.90f, .006f, .010f) }, Gm)); foreach (float k in new[] { -1f, 1f }) m.Add(Box(new V(rx + .004f, y + k * .0455f, .30f), new V(.018f, .004f, .84f), .001f, St));
        foreach (float z in new[] { -.12f, .06f, .54f, .72f }) m.Add(Box(new V(rx, y, z), new V(.0575f, .092f, .016f), .003f, Dk)); m.Add(Lathe(new V(rx - .004f, y + .047f, .10f), V.UnitZ, 10, St, (0, .006f), (.012f, .013f), (.26f, .013f), (.275f, .006f)));
        return m;
    }

    // ---- side sponson: avionics in front, ammunition and fuel behind; its outer edge runs on from the windscreen line
    static readonly float[][] spon = {
        //       z     out x  top y  mid y  bottom y  inner x
        new[] { 2.335f, .715f, -.385f, -.412f, -.440f, .58f },
        new[] { 2.31f, .765f, -.362f, -.411f, -.465f, .56f },
        new[] { 2.26f, .810f, -.338f, -.41f, -.495f, .54f },
        new[] { 2.20f, .845f, -.305f, -.41f, -.535f, .50f },
        new[] { 1.80f, .915f, -.255f, -.39f, -.615f, .46f },
        new[] { 1.00f, .965f, -.232f, -.38f, -.645f, .44f },
        new[] { .00f, .965f, -.232f, -.38f, -.645f, .42f },
        new[] { -.55f, .860f, -.215f, -.35f, -.600f, .36f },
        new[] { -1.10f, .620f, -.130f, -.21f, -.420f, .28f },
        new[] { -1.50f, .410f, .000f, -.065f, -.215f, .20f },
        new[] { -1.78f, .235f, .085f, .040f, -.050f, .12f } };
    static List<float> SponZ() => Steps(2.335f, 2.16f, .025f).Concat(Steps(2.16f, -1.78f, .11f).Skip(1)).ToList();
    static V[] SponRing(float z, float inset = 0) { var s = At(spon, z); float o = s[1] - inset, t = s[2] - inset, b = s[4] + inset, i = s[5]; return Poly(new[] { new V2(o - .105f, t), new V2(o, s[3]), new V2(o - .17f, b), new V2(i, b + .01f), new V2(i, t) }, .035f, 3).Select(p => new V(p.X, p.Y, z)).ToArray(); }
    public static readonly V LampAt = new(.812f, -.412f, 2.215f), LampDir = V.Normalize(new V(.16f, -.03f, 1f));
    // The two doors under the sponson: computers behind the front one, ammunition behind the other. Hinged along the top edge, open while parked with the engine covers.
    const float BayH = .19f; static float BayW(int i) => i == 0 ? .44f : .46f; static readonly V BayIn = V.Normalize(new V(-1, .75f, 0));
    static V BayAt(int i) { float z = i == 0 ? 1.72f : .66f; return new V(At(spon, z)[1] - .085f, -.51f, z); }
    public static V BayHinge(int i) { var c = BayAt(i); var s = At(spon, c.Z); float t = (-.51f + BayH * .4f - s[3]) / (s[4] - s[3]); return new V(s[1] - .17f * t + .003f, -.51f + BayH * .4f, c.Z); }
    public static Mesh Bay(int i)
    {
        var at = BayAt(i); float w = BayW(i); var shell = Shell(SponZ().Select(z => SponRing(z)).ToList(), .009f, Skin, Pr); var (_, m) = Cut(shell, at, BayIn, Rect(w - .008f, BayH - .008f, .018f), -.10f, .10f); var face = m.Where(t => m.M[t] == Skin).Weld(1e-5f, out _, out _); var back = m.Where(t => m.M[t] == Pr);
        m.Add(Walls(face, BayIn * .009f, Skin).Map(p => p, true)); foreach (float z in new[] { -.36f, 0, .36f }) m.Add(Plate(back, at + new V(0, 0, z * w), -BayIn, Rect(.018f, BayH - .04f, .003f), .008f, Pr, 0, .10f));
        var down = V.Normalize(V.Cross(BayIn, V.UnitZ)); if (down.Y > 0) down = -down; var outer = m.Where(t => m.M[t] == Skin);
        foreach (float z in new[] { -.36f, .36f }) { m.Add(Plate(outer, at + down * .068f + new V(0, 0, z * w), BayIn, Rect(.034f, .022f, .004f), .006f, Gm, 0, .10f)); m.Add(Lathe(BayHinge(i) + new V(0, 0, z * w - .025f), V.UnitZ, 8, Gm, (0, .005f), (.05f, .005f))); }
        return m;
    }
    public static Mesh Sponson()
    {
        var m = Shell(SponZ().Select(z => SponRing(z)).ToList(), .009f, Skin, Pr); m.Add(Fan(SponRing(2.335f), V.UnitZ, Skin)); m.Add(Fan(SponRing(-1.78f), -V.UnitZ, Skin));
        { var on = Target("behind", () => new[] { body, doors, HullSkin() }); foreach (var (at, up) in new[] { (2, 1f), (4, -1f) }) m.Add(OpenFillet(Steps(2.04f, -1.60f, .06f).Select(z => { var q = At(spon, z); float x = at == 2 ? q[1] - .105f : q[1] - .17f; return new[] { new V(x, q[at], z), new V(x - .30f, q[at], z) }; }).ToList(), on, .05f, .05f, new V(0, up, 0))); } float X(float z) { var s = At(spon, z); return s[1] - .085f; }
        foreach (float z in new[] { 1.96f, 1.335f, .93f, .40f, -.10f, -.35f, -.80f }) { var o = SponRing(z, .010f); var i = SponRing(z, .045f); foreach (float s in new[] { -1f, 1f }) m.Add(Ring(o, i, new V(0, 0, s), Pr).Map(p => p + new V(0, 0, s * .004f))); }
        Mesh Out() => m.Where(t => m.M[t] == Skin); var low = V.Normalize(new V(-1, .75f, 0)); var high = V.Normalize(new V(-1, -.65f, 0));
        foreach (var (z, w) in new[] { (1.20f, .46f) }) { m.Add(Plate(Out(), new V(X(z), -.51f, z), low, Rect(w, .20f, .02f), .005f, Skin, 0, .10f)); foreach (float s in new[] { -.38f, .38f }) m.Add(Box(new V(X(z) + .048f, -.462f, z + w * s), new V(.012f, .022f, .034f), .002f, Gm, 0, 0, -.65f)); }
        for (int i = 0; i < 2; i++) m = Hole(m, BayAt(i), BayIn, Rect(BayW(i), BayH, .02f), .016f, Gm, 0, .10f); // avionics and ammunition bays, closed by Bay()
        m = Recess(m, new V(X(-.12f), -.49f, -.12f), low, Rect(.26f, .16f, .02f), .03f, Gm, Dk, 0, .10f); for (int i = 0; i < 6; i++) m.Add(Box(new V(X(-.02f - .04f * i) - .010f, -.50f, -.02f - .04f * i), new V(.03f, .15f, .005f), .002f, Gm, .6f, 0, -.65f)); // cooling grille
        m = Recess(m, new V(.93f, -.285f, 1.45f), high, Rect(.20f, .060f, .02f), .045f, Gm, Dk, 0, .08f); // boarding step
        // headlamp at the front of the sponson (the owner: only this pair, the ones on the nose are gone); the light itself hangs in front of the glass
        m.Add(Lathe(LampAt, LampDir, 28, Gm, (-.06f, .064f), (.078f, .064f), (.092f, .060f), (.092f, .053f), (.070f, .051f))); m.Add(Lathe(LampAt, LampDir, 28, Bake.Lens, (.070f, .051f), (.080f, .046f), (.086f, .030f), (.088f, .010f)));
        // contents: computers on shock mounts, ammunition boxes, a bag tank, all kept inside the sloping outline
        var hull = m; m = new Mesh();
        foreach (var (z, h, c) in new[] { (1.82f, .24f, C.Dark), (1.62f, .28f, C.Steel), (1.30f, .28f, C.Dark), (1.10f, .22f, C.Cabin) }) { m.Add(Box(new V(.68f, -.60f + h / 2, z), new V(.26f, h, .15f), .008f, K(c))); m.Add(Lathe(new V(.74f, -.55f, z + .075f), V.UnitZ, 10, St, (0, .018f), (.025f, .018f))); m.Add(Pipe(.010f, 6, Wi, new V(.74f, -.55f, z + .09f), new V(.78f, -.40f, z + .11f), new V(.60f, -.30f, z + .02f))); }
        m.Add(Box(new V(.68f, -.45f, .66f), new V(.30f, .32f, .42f), .010f, K(C.Belt))); for (int i = 0; i < 4; i++) m.Add(Box(new V(.68f, -.285f, .50f + .1f * i), new V(.31f, .012f, .02f), .002f, Gm)); m.Add(Box(new V(.65f, -.44f, .02f), new V(.36f, .34f, .60f), .06f, K(C.Tank))); foreach (float z in new[] { -.16f, .20f }) m.Add(Box(new V(.65f, -.44f, z), new V(.372f, .352f, .03f), .05f, Gm)); m.Add(Pipe(.014f, 8, Rb, new V(.60f, -.28f, .10f), new V(.52f, -.26f, .30f), new V(.50f, -.27f, .85f)));
        hull.Add(m.Map(p => { var q = At(spon, p.Z); float y = MathF.Max(p.Y, q[4] + .030f), x = y < q[3] ? q[1] - .17f * (q[3] - y) / (q[3] - q[4]) : q[1] - .105f * (y - q[3]) / (q[2] - q[3]); return new V(MathF.Min(p.X, x - (p.Z > 1.49f && p.Z < 1.95f || p.Z > .42f && p.Z < .90f ? .072f : .028f)), y, p.Z); }));
        // what one looks at with the doors open: faceplates with handles, plugs and data plates; a window full of 30 mm rounds
        var dn = V.Normalize(V.Cross(BayIn, V.UnitZ)); if (dn.Y > 0) dn = -dn; float roll = MathF.Atan2(dn.X, -dn.Y); V On(int i, float z, float d, float depth) => BayAt(i) + new V(0, 0, z) + dn * d + BayIn * depth;
        void Tile(int i, float z, float d, float w, float h, float depth, float thick, int mat) => hull.Add(Box(On(i, z, d, depth), new V(thick, h, w), .0015f, mat, 0, 0, roll));
        foreach (var (z, c) in new[] { (.10f, C.Dark), (-.10f, C.Steel) }) { Tile(0, z, 0, .172f, .150f, .052f, .010f, K(c)); foreach (float s in new[] { -.064f, .064f }) { hull.Add(Pipe(.004f, 6, Gm, On(0, z + s, -.040f, .046f), On(0, z + s, -.038f, .030f), On(0, z + s, .038f, .030f), On(0, z + s, .040f, .046f))); foreach (float d in new[] { -.062f, .062f }) hull.Add(Lathe(On(0, z + s * 1.18f, d, .047f), -BayIn, 6, St, (0, .005f), (.004f, .005f), (.005f, .001f))); }
            for (int j = 0; j < 3; j++) { var p = On(0, z - .032f + .032f * j, .040f, .047f); hull.Add(Lathe(p, -BayIn, 10, St, (0, .011f), (.012f, .011f), (.013f, .008f))); hull.Add(Pipe(.0055f, 6, j == 1 ? Rb : Wi, p - BayIn * .010f, p - BayIn * .016f + dn * .012f, p - BayIn * .004f + dn * .040f)); } Tile(0, z, -.045f, .060f, .022f, .046f, .003f, K(C.Belt)); Tile(0, z, -.012f, .044f, .012f, .046f, .003f, K(C.Tip)); }
        Tile(1, 0, 0, .400f, .160f, .058f, .006f, Dk); foreach (float d in new[] { -.074f, .074f }) Tile(1, 0, d, .400f, .012f, .046f, .022f, Gm); foreach (float z in new[] { -.196f, .196f }) Tile(1, z, 0, .012f, .160f, .046f, .022f, Gm);
        for (int r = 0; r < 3; r++) for (int j = 0; j < 9 - r % 2; j++) { var p = On(1, -.168f + .042f * j + r % 2 * .021f, -.042f + .042f * r, .056f); hull.Add(Lathe(p, -BayIn, 12, K(C.Belt), (0, .0165f), (.010f, .0165f), (.0125f, .0150f))); hull.Add(Lathe(p - BayIn * .0125f, -BayIn, 8, St, (0, .0055f), (.001f, .0050f))); }
        return hull;
    }

    // ---- fin above the fan ring, swept; and what stands on it
    static readonly (float y, float le, float ch, float th)[] finTable = { (1.55f, -5.36f, 1.34f, .345f), (1.72f, -5.50f, 1.22f, .275f), (2.40f, -5.99f, .97f, .165f), (3.02f, -6.43f, .76f, .100f), (3.07f, -6.52f, .62f, .050f) };
    const float FinFoot = 1.635f, FinBlend = .55f; static List<V[]> finLoops;
    public static Mesh FinShape()
    {
        if (finLoops == null)
        {
            var (tree, _) = Target("shroud", () => new[] { shroud }); const int n = 14; float Half(float y, float z) { float d = tree.Hit(new V(1, y, z), -V.UnitX, 2, false, out int tri); return d < 1 ? 1 - d : 0; }
            (float le, float te) Ends(float y) { float a = 0, b = 0; for (float z = -4.9f; z > -7.1f; z -= .002f) if (Half(y, z) > 0) { if (a == 0) a = z; b = z; } return (a, b); }
            V[] Loop(float y)
            {
                int i = 0; while (i < 3 && y > finTable[i + 1].y) i++; var (p, q) = (finTable[i], finTable[i + 1]); float f = Math.Clamp((y - p.y) / (q.y - p.y), 0, 1), le = Lerp(p.le, q.le, f), ch = Lerp(p.ch, q.ch, f), th = Lerp(p.th, q.th, f), s = Math.Clamp((y - FinFoot) / FinBlend, 0, 1); s = s * s * (3 - 2 * s);
                float yy = MathF.Min(y, 2.35f); var (a, b) = Ends(yy); le = Lerp(a + .002f, le, s); float te = Lerp(b - .002f, Lerp(p.le, q.le, f) - ch, s); var up = new List<V>(); var dn = new List<V>();
                for (int k = 0; k <= n; k++) { float t = (1 - MathF.Cos(k * MathF.PI / n)) / 2, foil = th * (1.48f * MathF.Sqrt(t) - .63f * t - 1.76f * t * t + 1.42f * t * t * t - .5f * t * t * t * t) + .003f * t, own = k == 0 ? 0 : Half(yy, Lerp(a, b, t)) + .002f, h = Lerp(own, foil, s), z = Lerp(le, te, t); up.Add(new V(h, y, z)); if (k > 0) dn.Add(new V(-h, y, z)); }
                dn.Reverse(); return up.Concat(dn).ToArray();
            }
            finLoops = Steps(FinFoot, FinFoot + FinBlend, .055f).Concat(new[] { 2.40f, 2.72f, 3.02f, 3.05f, 3.07f }).Select(Loop).ToList();
        }
        return Solid(finLoops, Skin);
    }
    public static Mesh Fin()
    {
        var m = FinShape();
        var skin = m.Where(t => m.M[t] == Skin); foreach (float k in new[] { 1f, -1f }) foreach (var (z, y, w, h) in new[] { (-6.12f, 1.98f, .30f, .20f), (-6.46f, 2.50f, .20f, .26f) })
        {
            m.Add(Plate(skin, new V(0, y, z), new V(-k, 0, 0), Rect(w, h, .02f), .0055f, Skin, 0, .20f)); foreach (float a in new[] { -1f, 1f }) foreach (float b in new[] { -1f, 1f }) m.Add(Plate(skin, new V(0, y + b * (h / 2 - .016f), z + a * (w / 2 - .016f)), new V(-k, 0, 0), Rect(.012f, .012f, .0055f), .0055f, Gm, 0, .20f));
        }
        return m;
    }
    // Under the lower fin: a steel shoe on rubber blocks, so that a nose-high landing scrapes this and not the fin.
    public static Mesh Bumper(Mesh fin)
    {
        float y = fin.P.Min(p => p.Y), back = fin.P.Where(p => p.Y < y + .02f).Min(p => p.Z), front = fin.P.Where(p => p.Y < y + .02f).Max(p => p.Z), mid = (front + back) / 2, l = front - back; Console.WriteLine($"lower fin foot y {y:f3}, z {back:f2} .. {front:f2}");
        var m = Box(new V(0, y - .030f, mid - .01f), new V(.050f, .012f, l * .92f), .004f, St); foreach (float f in new[] { -.32f, 0f, .32f }) { m.Add(Box(new V(0, y - .010f, mid + f * l), new V(.036f, .040f, .045f), .006f, Rb)); m.Add(Lathe(new V(0, y - .0355f, mid + f * l), -V.UnitY, 6, Gm, (0, .008f), (.004f, .008f))); }
        m.Add(Pipe(.0055f, 8, St, new V(0, y - .030f, front - .04f * l), new V(0, y - .024f, front + .035f), new V(0, y + .030f, front + .055f))); return m;
    }
    public static Mesh FinTop() // stands on the rear part
    {
        var m = new Mesh(); m.Add(Lathe(new V(0, 3.09f, -6.50f), -V.UnitZ, 20, Skin, (-.06f, .008f), (-.02f, .034f), (.06f, .050f), (.50f, .050f), (.56f, .042f))); m.Add(Lathe(new V(0, 3.09f, -7.06f), -V.UnitZ, 20, K(C.Optic), (0, .040f), (.02f, .036f), (.04f, .022f), (.05f, .006f)));
        foreach (float y in new[] { 2.1f, 2.4f, 2.7f, 2.95f }) { float te = Lerp(-6.72f, -7.19f, (y - 1.72f) / 1.3f); m.Add(Pipe(.003f, 5, Rb, new V(0, y, te + .02f), new V(0, y - .012f, te - .10f))); } // static wicks
        return m;
    }
    // ---- stabiliser: tapered and swept, tall canted plate at its end
    public const float PlateX = 1.20f, StabY = .645f;
    static Mesh StabFoil() => Foil(new[] { (new V(.10f, StabY, -4.50f), new V(0, 0, -.68f), .072f), (new V(.24f, StabY, -4.60f), new V(0, 0, -.60f), .062f), (new V(PlateX, StabY, -4.90f), new V(0, 0, -.40f), .034f) }, V.UnitX, Skin, 10);
    static (float le, float ch, float th) StabAt(float x) { float t = Math.Clamp((x - .24f) / (PlateX - .24f), 0, 1); return (Lerp(-4.60f, -4.90f, t), Lerp(.60f, .40f, t), Lerp(.062f, .034f, t)); }
    // The same foil with an elevator in two pieces, hinges, a rubber boot on the leading edge, an access panel and discharge wicks.
    public static Mesh Stab()
    {
        var m = StabFoil(); for (int t = 0; t < m.Tris; t++) { bool on = true; var g = V.Zero; for (int k = 0; k < 3; k++) { var p = m.P[m.T[3 * t + k]]; g += p / 3; var (le, ch, _) = StabAt(p.X); on &= p.Z > le - .11f * ch; } if (on && g.X > .24f) m.M[t] = Rb; }
        m.Add(Fillet(Along(Kit.FoilLoops(new[] { (new V(.42f, StabY, Lerp(-4.60f, -4.90f, .1875f)), new V(0, 0, -.5625f), .05675f), (new V(.24f, StabY, -4.60f), new V(0, 0, -.60f), .062f), (new V(.0f, StabY, -4.45f), new V(0, 0, -.68f), .072f) }, V.UnitX, 10)), Target("tail", () => new[] { HullSkin(), shroud }), .07f, .07f, Skin, true));
        var skin = m.Where(t => m.M[t] == Skin); float Z(float x, float f) { var (le, ch, _) = StabAt(x); return le - f * ch; }
        foreach (float up in new[] { 1f, -1f })
        {
            foreach (var (a, b) in new[] { (.36f, .735f), (.747f, 1.135f) }) { float cx = (a + b) / 2, cz = Z(cx, .82f); m.Add(Plate(skin, new V(cx, StabY, cz), new V(0, -up, 0), new[] { new V2(up * (a - cx), Z(a, .67f) - cz), new V2(up * (b - cx), Z(b, .67f) - cz), new V2(up * (b - cx), Z(b, .965f) - cz), new V2(up * (a - cx), Z(a, .965f) - cz) }, .0055f, Skin, 0, .09f)); }
            m.Add(Plate(skin, new V(.52f, StabY, Z(.52f, .38f)), new V(0, -up, 0), Rect(.20f, .13f, .015f), .0025f, Skin, 0, .09f));
        }
        foreach (float x in new[] { .45f, .74f, 1.05f }) { float z = Z(x, .67f), th = StabAt(x).th; m.Add(Box(new V(x, StabY - th * .40f, z), new V(.020f, th * .5f, .10f), .006f, Gm)); m.Add(Lathe(new V(x - .014f, StabY - th * .55f, z), V.UnitX, 8, St, (0, .005f), (.028f, .005f))); }
        m.Add(Pipe(.006f, 6, St, new V(.40f, StabY - .050f, Z(.40f, .45f)), new V(.40f, StabY - .034f, Z(.40f, .74f)))); // push rod
        foreach (float x in new[] { .62f, .86f, 1.08f }) m.Add(Pipe(.0028f, 5, Dk, new V(x, StabY, Z(x, .985f)), new V(x, StabY, Z(x, 1) - .10f)));
        return m;
    }
    // The end plate at one height, from one point along its chord (0 front, 1 back) to another.
    static readonly (float y, float x, float le, float ch, float th)[] plate = { (.20f, PlateX - .06f, -5.02f, .28f, .016f), (StabY - .12f, PlateX, -4.80f, .56f, .026f), (StabY + .12f, PlateX, -4.80f, .56f, .026f), (1.30f, PlateX - .12f, -5.16f, .27f, .014f) };
    static (float x, float le, float ch, float th) PlateAt(float y) { int i = 0; while (i < 2 && y > plate[i + 1].y) i++; var (p, q) = (plate[i], plate[i + 1]); float t = Math.Clamp((y - p.y) / (q.y - p.y), 0, 1); return (Lerp(p.x, q.x, t), Lerp(p.le, q.le, t), Lerp(p.ch, q.ch, t), Lerp(p.th, q.th, t)); }
    static V[] PlateRing(float y, float from, float to, float thin = 1)
    {
        const int n = 8; var (x, le, ch, th) = PlateAt(y); V At(int i, float side) { float t = from + (to - from) * (1 - MathF.Cos(i * MathF.PI / n)) / 2, h = th * thin * (1.48f * MathF.Sqrt(t) - .63f * t - 1.76f * t * t + 1.42f * t * t * t - .5f * t * t * t * t) + .003f * t; return new V(x + side * h, y, le - ch * t); }
        var up = Enumerable.Range(0, n + 1).Select(i => At(i, 1)); return up.Concat(Enumerable.Range(from > 0 ? 0 : 1, from > 0 ? n + 1 : n).Reverse().Select(i => At(i, -1))).ToArray();
    }
    const float RudderAt = .66f, RudderLo = .82f, RudderHi = 1.23f; public static readonly V RudderHinge = new(PlateAt(1.025f).x, 1.025f, PlateAt(1.025f).le - RudderAt * PlateAt(1.025f).ch);
    public static Mesh Rudder()
    {
        var m = Solid(new[] { RudderLo + .008f, 1.025f, RudderHi - .008f }.Select(y => PlateRing(y, RudderAt + .012f, 1, .94f)).ToList(), Skin);
        foreach (float y in new[] { .92f, 1.12f }) { var (x, le, ch, _) = PlateAt(y); m.Add(Pipe(.0028f, 5, Dk, new V(x, y, le - ch * .985f), new V(x, y, le - ch - .09f))); }
        return m;
    }
    public static Mesh EndPlate()
    {
        var m = Solid(new[] { .20f, StabY - .12f, StabY + .12f, RudderLo }.Select(y => PlateRing(y, 0, 1)).ToList(), Skin); m.Add(Solid(new[] { RudderLo, 1.025f, RudderHi }.Select(y => PlateRing(y, 0, RudderAt - .012f)).ToList(), Skin)); m.Add(Solid(new[] { RudderHi, 1.30f }.Select(y => PlateRing(y, 0, 1)).ToList(), Skin));
        m.Add(Lathe(new V(PlateX, StabY, -4.79f), -V.UnitZ, 16, Skin, (-.10f, .006f), (-.06f, .022f), (0, .034f), (.50f, .034f), (.60f, .022f), (.64f, .010f)));
        var skin = m.Where(t => m.M[t] == Skin); foreach (float k in new[] { 1f, -1f }) // access panel
        {
            m.Add(Plate(skin, new V(PlateX - .02f, .40f, -5.10f), new V(-k, 0, 0), Rect(.16f, .12f, .015f), .0025f, Skin, 0, .10f));
        }
        foreach (float y in new[] { .92f, 1.12f }) { var (x, le, ch, _) = PlateAt(y); m.Add(Box(new V(x, y, le - ch * (RudderAt - .03f)), new V(.040f, .016f, .05f), .005f, Gm)); }
        return m;
    }
    // canted strakes under the boom
    public static Mesh Strakes()
    {
        var one = Foil(new[] { (new V(.09f, .16f, -3.05f), new V(0, .10f, -.62f), .022f), (new V(.24f, -.16f, -3.32f), new V(0, .06f, -.36f), .010f) }, new V(.4f, -.9f, 0), Skin, 8); V At(float t, float f) => new V(Lerp(.09f, .24f, t), Lerp(.16f, -.16f, t) + f * Lerp(.10f, .06f, t), Lerp(-3.05f, -3.32f, t) - f * Lerp(.62f, .36f, t));
        var outward = V.Normalize(new V(.9f, .42f, 0)); foreach (float f in new[] { .12f, .32f, .52f, .72f, .90f }) foreach (float g in new[] { -1f, 1f }) one.Add(Lathe(At(.42f, f) + outward * g * .004f, outward * g, 6, St, (0, .007f), (.0125f, .007f)));
        one.Add(Fillet(Along(Kit.FoilLoops(new[] { (new V(.24f, -.16f, -3.32f), new V(0, .06f, -.36f), .010f), (new V(.09f, .16f, -3.05f), new V(0, .10f, -.62f), .022f) }, new V(.4f, -.9f, 0), 8).Select(l => l).ToList()), Target("boom", () => new[] { HullSkin() }), .035f, .035f, Skin, true)); one.Add(Pipe(.0075f, 8, Dk, At(1, .04f), At(1, .5f), At(1, .96f))); foreach (float t in new[] { .55f, .85f }) one.Add(Pipe(.0028f, 5, Dk, At(t, .98f), At(t, 1) - V.UnitZ * .09f)); // rubbing strip along the foot, wicks behind
        var m = new Mesh(); foreach (float k in new[] { -1f, 1f }) m.Add(Side(one, k)); return m;
    }
    // raised lips round the fan opening, both sides
    public static Mesh FanLip() { var m = new Mesh(); var c = new V(0, 1.025f, -6.005f); foreach (float k in new[] { -1f, 1f }) { var l = new List<V[]>(); foreach (var (r, x) in new[] { (.500f, .170f), (.488f, .186f), (.440f, .200f), (.405f, .196f), (.385f, .180f) }) { float rr = r, xx = x; l.Add(Circle(rr, 48).Select(p => c + new V(k * xx, p.Y, p.X)).ToArray()); } var s = Strip(l, Skin); int o = 0; for (int t = 0; t < s.Tris; t++) o += s.N(t).X * k > 0 ? 1 : -1; m.Add(o < 0 ? s.Map(p => p, true) : s); } var d = Strip(new[] { -.18f, -.06f, .06f, .18f }.Select(x => Circle(.385f, 48).Select(p => c + new V(x, p.Y, p.X)).ToArray()).ToList(), Dk); m.Add(Facing(d, c)); FanKit(m); return m; }
    // the fan itself: a drum with thirteen twisted blades, each in a cuff of its own; the caps on both sides stand still
    public static Mesh FanRotor(V c)
    {
        var m = new Mesh(); int Bl = K(C.Blade); const float R0 = .118f, R1 = .374f; const int N = 13;
        m.Add(Lathe(c - V.UnitX * .062f, V.UnitX, 40, Gm, (0, .060f), (0, .112f), (.006f, .120f), (.118f, .120f), (.124f, .112f), (.126f, .060f)));
        foreach (float x in new[] { -.050f, .046f }) m.Add(Lathe(c + V.UnitX * x, V.UnitX, 40, St, (0, .1195f), (.001f, .1235f), (.005f, .1235f), (.006f, .1195f)));
        for (int i = 0; i < N; i++)
        {
            float a = i * 2 * MathF.PI / N; var o = new V(0, MathF.Cos(a), MathF.Sin(a)); var side = new V(0, -MathF.Sin(a), MathF.Cos(a)); // out along the blade, and the way it turns
            m.Add(Lathe(c + o * (R0 - .006f), o, 12, St, (0, .021f), (.016f, .021f), (.019f, .017f), (.030f, .015f)));
            var l = new List<V[]>(); foreach (float t in new[] { 0f, .10f, .35f, .68f, .96f, 1f })
            {
                float q = R0 + .018f + (R1 - R0 - .018f) * t, chord = t == 0 ? .034f : t > .99f ? .060f : Lerp(.078f, .066f, t), thick = chord * (t == 0 ? .42f : Lerp(.15f, .085f, t)), ang = Lerp(42, 17, t) * MathF.PI / 180; var u = side * MathF.Cos(ang) + V.UnitX * MathF.Sin(ang); var n = V.Cross(o, u);
                l.Add(new[] { (.50f, 0f), (.44f, .34f), (.26f, .50f), (-.02f, .44f), (-.30f, .22f), (-.50f, .03f), (-.50f, -.03f), (-.28f, -.12f), (.10f, -.26f), (.38f, -.28f) }.Select(k => c + o * q + u * (k.Item1 * chord) + n * (k.Item2 * thick + .05f * chord * (1 - 4 * k.Item1 * k.Item1))).ToArray());
            }
            m.Add(Solid(l, Bl)); m.Add(Solid(new[] { .968f, .990f }.Select(t => { var k0 = l[4]; float z = (t - .96f) / .04f; return k0.Select((p, j) => { var w = Lerp3(p, l[5][j], z); var mid = c + o * V.Dot(w - c, o); return w + V.Normalize(w - mid) * .0008f; }).ToArray(); }).ToList(), K(C.Tip)));
        }
        return m;
    }
    static V Lerp3(V a, V b, float t) => a + (b - a) * t;
    static void FanKit(Mesh m) // screws round the fan ring
    {
        var (tree, skin) = Target("shroud", () => new[] { shroud }); foreach (float k in new[] { -1f, 1f })
        {
            for (int i = 0; i < 20; i++) { float a = (i + .5f) * MathF.PI / 10; var o = new V(k * 1.5f, 1.025f + .585f * MathF.Sin(a), -6.005f + .585f * MathF.Cos(a)); float h = tree.Hit(o, -V.UnitX * k, 1.49f, false, out _); if (h < 1.45f) m.Add(Lathe(o - V.UnitX * k * h, V.UnitX * k, 6, St, (-.004f, .009f), (.003f, .009f), (.004f, .007f))); }
        }
    }

    static V Sum(Mesh m) { var s = V.Zero; for (int t = 0; t < m.Tris; t++) s += m.N(t); return s; }
    // Four-arm rotor head: titanium star, elastic bearings, pitch links down to a swash plate, vibration absorber and cap on top.
    public static Mesh Head()
    {
        const float y = 1.99f; int St2 = K(C.Steel); var m = new Mesh();
        m.Add(Lathe(new V(0, 1.02f, 0), V.UnitY, 28, St2, (0, .104f), (.30f, .104f), (.34f, .078f), (.86f, .078f), (.90f, .115f)));
        m.Add(Lathe(new V(0, 1.30f, 0), V.UnitY, 36, Gm, (0, .10f), (0, .20f), (.012f, .212f), (.045f, .212f), (.057f, .20f), (.057f, .10f))); // fixed plate
        m.Add(Lathe(new V(0, 1.365f, 0), V.UnitY, 36, St2, (0, .09f), (0, .19f), (.01f, .20f), (.04f, .20f), (.05f, .19f), (.06f, .09f))); // turning plate
        m.Add(Lathe(new V(0, 1.43f, 0), V.UnitY, 24, Dk, (0, .125f), (.03f, .10f), (.045f, .122f), (.075f, .10f), (.09f, .118f), (.12f, .09f))); // rubber boot
        for (int i = 0; i < 4; i++)
        {
            var q = System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitY, i * MathF.PI / 2); var a = new Mesh();
            // two star plates with the bearing between them
            foreach (float k in new[] { -1f, 1f })
            {
                V[] P(float d, float h) => Poly(new[] { new V2(-.135f + d, .04f), new V2(-.062f + d, .20f), new V2(-.062f + d, .46f), new V2(-.040f + d, .50f - d), new V2(.040f - d, .50f - d), new V2(.062f - d, .46f), new V2(.062f - d, .20f), new V2(.135f - d, .04f) }, .012f, 2).Select(p => new V(p.X, y + k * h, p.Y)).ToArray();
                m.Add(Solid(k > 0 ? new[] { P(0, .046f), P(0, .062f), P(.006f, .070f) } : new[] { P(.006f, .070f), P(0, .062f), P(0, .046f) }, Gm).Map(p => V.Transform(p, q)));
                foreach (float z in new[] { .27f, .43f }) a.Add(Lathe(new V(0, y + k * .066f, z), new V(0, k, 0), 8, St2, (0, .026f), (.012f, .026f), (.012f, .015f), (.026f, .015f)));
            }
            a.Add(Lathe(new V(0, y, .20f), V.UnitZ, 20, Dk, (0, .044f), (.018f, .040f), (.022f, .044f), (.040f, .040f), (.044f, .044f), (.062f, .040f))); // elastic bearing
            a.Add(Box(new V(0, y, .39f), new V(.086f, .078f, .20f), .012f, St2)); // cuff
            a.Add(Box(new V(.105f, y - .012f, .335f), new V(.12f, .030f, .050f), .006f, Gm)); // pitch horn
            a.Add(Pipe(.0125f, 10, St2, new V(.150f, y - .02f, .335f), new V(.150f, 1.40f, .215f))); foreach (var e in new[] { new V(.150f, y - .035f, .332f), new V(.150f, 1.405f, .216f) }) a.Add(Lathe(e - V.UnitY * .02f, V.UnitY, 10, Gm, (0, .012f), (.006f, .022f), (.034f, .022f), (.04f, .012f)));
            a.Add(Box(new V(.150f, 1.395f, .195f), new V(.045f, .028f, .06f), .005f, Gm));
            a.Add(Pipe(.017f, 10, Gm, new V(-.060f, y + .015f, .43f), new V(-.128f, y + .015f, .235f))); a.Add(Pipe(.010f, 8, St2, new V(-.128f, y + .015f, .235f), new V(-.150f, y + .015f, .150f), new V(-.09f, y + .015f, .09f))); // lag damper
            // fixed servos under the plate
            m.Add(a.Map(p => V.Transform(p, q)));
        }
        m.Add(Lathe(new V(0, y + .066f, 0), V.UnitY, 36, Gm, (0, .150f), (.02f, .150f), (.03f, .135f), (.075f, .120f), (.105f, .085f), (.120f, .040f), (.123f, .003f)));
        for (int i = 0; i < 12; i++) { float t = i * MathF.PI / 6; m.Add(Lathe(new V(.142f * MathF.Cos(t), y + .084f, .142f * MathF.Sin(t)), V.UnitY, 6, St2, (0, .0065f), (.008f, .0065f))); }
        return m;
    }
    // Shallow pan under the cabin floor that hides the ammunition belts.
    public static Mesh Pan()
    {
        V[] R(float z) { float t = Math.Clamp((2.62f - z) / .25f, 0, 1); float w = Lerp(.42f, .355f, t), y = Lerp(-.80f, -.885f, t); return Poly(Both((w, -.66f), (w, y + .05f), (w - .07f, y)), .02f, 2).Select(p => new V(p.X, p.Y, z)).ToArray(); }
        var m = Shell(new[] { 2.62f, 2.55f, 2.45f, 2.37f, 2.0f, 1.6f, 1.33f }.Select(R).ToList(), .006f, Skin, Dk); m.Add(Fan(R(1.331f), -V.UnitZ, Skin)); Mesh S() => m.Where(t => m.M[t] == Skin); m.Add(Plate(S(), new V(0, -.885f, 2.02f), V.UnitY, Rect(.42f, .52f, .03f), .006f, Skin)); m.Add(Plate(S(), new V(0, -.885f, 1.50f), V.UnitY, Rect(.42f, .22f, .03f), .006f, Skin));
        m.Add(Lathe(new V(0, -.885f, 1.72f), -V.UnitY, 20, Gm, (0, .05f), (.02f, .05f), (.03f, .03f))); m.Add(Foil(new[] { (new V(0, -.88f, 2.40f), new V(0, 0, -.18f), .016f), (new V(0, -1.03f, 2.30f), new V(0, 0, -.09f), .008f) }, -V.UnitY, Skin, 6)); return m;
    }
    // The nose sides were bare slabs: a hinged avionics door, a screwed doubler where the turret opening weakens the skin, a cooling grille and a warning receiver on each side.
    // Everything lies on the skin as it is, so the blunt nose keeps its shape; nothing near the turret stands more than 8 mm proud.
    public static Mesh NoseKit(Mesh skin)
    {
        var m = new Mesh(); var tree = new Bvh(skin); tree.Freeze();
        if (Environment.GetEnvironmentVariable("NOSE") != null) foreach (float y in new[] { -.34f, -.42f, -.50f, -.58f, -.66f, -.74f, -.80f }) { var l = $"nose y {y:f2}:"; for (float z = 1.95f; z < 3.4f; z += .05f) { float h = tree.Hit(new V(1.5f, y, z), -V.UnitX, 3, false, out _); float x = 1.5f - h; l += h < 2.9f && x > .1f ? $" {z:f2}={x * 1000:f0}" : " -"; } Console.WriteLine(l); }
        foreach (int k in new[] { -1, 1 })
        {
            (V at, V n) On(float z, float y) { V P(float a, float c) { var o = new V(k * 1.5f, c, a); return o - V.UnitX * k * tree.Hit(o, -V.UnitX * k, 3, false, out _); } var p = P(z, y); var n = V.Normalize(V.Cross(P(z + .03f, y) - p, P(z, y + .03f) - p)); return (p, n.X * k < 0 ? -n : n); }
            void Screw(float z, float y, float lift) { var (q, n) = On(z, y); m.Add(Lathe(q + n * lift, n, 6, St, (-.002f, .0065f), (.002f, .0065f), (.003f, .005f))); }
            void Lay(float z, float y, float w, float h, float r, float up, int mat) { var (q, n) = On(z, y); m.Add(Plate(skin, q, -n, Rect(w, h, r), up, mat, 0, .05f)); }
            Lay(2.645f, -.462f, .47f, .205f, .028f, .008f, Skin);                                                               // avionics door
            foreach (float z in new[] { 2.51f, 2.72f }) { var (q, n) = On(z, -.353f); var (q2, _) = On(z + .065f, -.353f); m.Add(Pipe(.0075f, 8, Gm, q + n * .005f, q2 + n * .005f)); } // hinges
            foreach (float z in new[] { 2.47f, 2.59f, 2.70f, 2.82f }) { var (q, n) = On(z, -.543f); m.Add(Lathe(q + n * .008f, n, 10, Gm, (-.002f, .011f), (.002f, .011f), (.003f, .009f))); } // turn latches
            Lay(2.975f, -.565f, .080f, .40f, .012f, .007f, Skin); for (int i = 0; i < 6; i++) Screw(2.975f, -.39f - .07f * i, .007f); // doubler
            Lay(2.51f, -.660f, .15f, .100f, .010f, .004f, Gm); for (int i = 0; i < 4; i++) { var (q, n) = On(2.51f, -.627f - .022f * i); m.Add(Box(q + n * .009f, new V(.018f, .004f, .130f), .0015f, Skin, k * -.39f, 0, k * -.6f)); } // grille
            { var (a, n) = On(2.66f, -.66f); var (b, _) = On(2.86f, -.66f); m.Add(Lathe((a + b) / 2, n, 24, Gm, (-.003f, .070f), (.005f, .070f), (.007f, .066f), (.007f, .044f), (.024f, .038f), (.036f, .022f), (.040f, .001f))); for (int i = 0; i < 6; i++) { var u = V.Normalize(V.Cross(V.UnitY, n)); var v = V.Cross(n, u); float w = i * MathF.PI / 3; m.Add(Lathe((a + b) / 2 + (u * MathF.Cos(w) + v * MathF.Sin(w)) * .056f, n, 6, St, (.006f, .005f), (.010f, .005f), (.011f, .004f))); } } // warning receiver, on the blanking plate of the old nose lamp
        }
        return m;
    }
    // Under the doors: a panel to the control rods, held by turn latches, on each side of the cabin.
    public static Mesh CabinKit(Mesh skin)
    {
        var m = new Mesh(); var tree = new Bvh(skin); tree.Freeze(); foreach (int k in new[] { -1, 1 })
        {
            V P(float z, float y) { var o = new V(k * 1.5f, y, z); return o - V.UnitX * k * tree.Hit(o, -V.UnitX * k, 3, false, out _); }
            var c = P(1.10f, -.09f); var n = V.Normalize(V.Cross(P(1.13f, -.09f) - c, P(1.10f, -.06f) - c)); if (n.X * k < 0) n = -n; if (Environment.GetEnvironmentVariable("NOSE") != null) Console.WriteLine($"cabin side {c} facing {n}");
            m.Add(Plate(skin, c, -n, Rect(.40f, .17f, .025f), .006f, Skin)); var u = V.Normalize(V.Cross(V.UnitY, n)); var v = V.Cross(n, u); foreach (float a in new[] { -.17f, 0, .17f }) foreach (float b in new[] { -.062f, .062f }) m.Add(Lathe(c + u * a + v * b + n * .006f, n, 10, Gm, (-.004f, .010f), (.002f, .010f), (.003f, .008f)));
        }
        return m;
    }
    // Small things on the roof: wire cutter, satellite dome, blade aerial.
    public static Mesh RoofKit()
    {
        // a small dome antenna, and behind it a wire cutter: its foot closes the open antenna socket at z 1.13
        var m = new Mesh(); m.Add(Lathe(new V(0, .891f, 1.52f), V.UnitY, 26, Skin, (0, .095f), (.02f, .092f), (.045f, .070f), (.058f, .035f), (.062f, .004f)));
        static float Top(float z) => .9435f - .0605f * (z - .975f);
        V[] Foot(float w, float l, float h) => Rect(w, l, .03f, 4).Select(q => new V(q.X, Top(1.175f + q.Y) + h, 1.175f + q.Y)).ToArray();
        m.Add(Solid(new[] { Foot(.128f, .33f, -.006f), Foot(.128f, .33f, .005f), Foot(.120f, .322f, .008f) }, Skin));
        foreach (float x in new[] { -.047f, .047f }) foreach (float z in new[] { 1.045f, 1.13f, 1.22f, 1.305f }) m.Add(Lathe(new V(x, Top(z) + .006f, z), V.UnitY, 6, St, (0, .0075f), (.006f, .0075f), (.007f, .006f)));
        Mesh Slab(int mat, float t, params (float z, float y)[] c) { var l = c.Select(q => new V(0, q.y, q.z)).ToArray(); float b = MathF.Min(.003f, t * .5f); V[] At(V[] k, float x) => k.Select(q => q with { X = x }).ToArray(); var n = Inset(l, b); return Solid(new[] { At(n, -t), At(l, b - t), At(l, t - b), At(n, t) }, mat); }
        m.Add(Slab(Skin, .010f, (1.040f, .935f), (1.175f, .930f), (1.280f, 1.245f), (1.205f, 1.250f)));                       // mast
        m.Add(Slab(Skin, .0095f, (1.229f, 1.115f), (1.362f, 1.212f), (1.366f, 1.246f), (1.210f, 1.2495f)));                  // upper jaw
        m.Add(Slab(Skin, .0095f, (1.150f, .932f), (1.318f, .925f), (1.322f, .968f), (1.214f, 1.062f)));                     // ramp that lifts a cable into the mouth
        m.Add(Slab(St, .0035f, (1.222f, 1.120f), (1.224f, 1.104f), (1.345f, 1.192f), (1.340f, 1.205f)));                    // the two cutting edges
        m.Add(Slab(St, .0035f, (1.206f, 1.062f), (1.216f, 1.075f), (1.315f, .989f), (1.305f, .978f)));
        foreach (float k in new[] { -1f, 1f }) m.Add(Pipe(.0065f, 8, Skin, new V(k * .045f, Top(1.06f) + .004f, 1.06f), new V(k * .006f, 1.11f, 1.165f)));
        return m;
    }

    // Quick look at the shapes alone.
    // Formation lights: thin plastic strips that follow the skin and glow green when the navigation lights are on. One mesh for each section that can break off.
    public static IEnumerable<(string, V, Mesh)> Slime()
    {
        int sl = K(C.Slime); Mesh On(Mesh skin, V at, V into, float w, float h, float turn = 0, float reach = .06f) { skin = skin.Where(t => skin.M[t] == Skin); return Plate(skin, at, into, Rect(w, h, .008f), .004f, sl, turn, reach); }
        Mesh Two(Func<float, Mesh> f) { var m = f(-1); m.Add(f(1)); return m; }
        var boom = Hull(-2.54f, -4.2f); var fin = Fin();
        yield return ("slime_boom", new V(0, .4f, -3.35f), Two(k => { float z = -3.08f, y = .22f; return On(boom, new V(k * SideX(z, y), y, z), -Outward(z, y, (int)k), .52f, .040f); }));
        yield return ("slime_fin", new V(0, 2.35f, -6.6f), Two(k => On(fin, new V(k * .07f, 2.35f, -6.62f), new V(-k, 0, 0), .040f, .46f, k * .55f, .08f)));
        foreach (float k in new[] { -1f, 1f }) yield return ("slime_endplate_" + (k < 0 ? "L" : "R"), new V(k * PlateX, .9f, -5.1f), Side(On(EndPlate(), new V(PlateX, .88f, -5.12f), new V(-1, 0, 0), .035f, .26f, .35f), k));
    }
    static void Views(Mesh all, string dir, string[] specs, Bvh tree = null)
    {
        if (tree == null) { tree = new Bvh(all); tree.Freeze(); Console.WriteLine($"{all.Tris} triangles"); }
        foreach (var spec in specs.Where(s => s.Contains(':'))) { var q = spec.Split(':'); V Vec(string t) { var f = t.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); return new V(f[0], f[1], f[2]); } Preview.Shot(dir + "/" + q[0] + ".png", all, tree, Vec(q[1]), Vec(q[2]), float.Parse(q[3]), t => all.M[t] == Skin ? new V(.62f, .65f, .68f) : all.M[t] == 1 ? new V(.15f, .2f, .25f) : Bake.Tint(all.M[t])); }
    }
    public static readonly V FlapAxis = V.Normalize(new V(1, -.0122f, .058f)), RudderAxis = V.Normalize(new V(-.2243f, 1, -.3206f));
    static Mesh Surfaces(float f)
    {
        var m = new Mesh(); void Add(Mesh q, V at, V ax, float deg) { var r = System.Numerics.Quaternion.CreateFromAxisAngle(ax, f * deg * MathF.PI / 180); m.Add(q.Map(p => at + V.Transform(p - at, r))); }
        for (int i = 0; i < 2; i++) Add(Flap(i), FlapHinge(i), FlapAxis, 30); Add(Rudder(), RudderHinge, RudderAxis, 20); return m;
    }
    public static void Look(Dictionary<string, Mesh> g, string dir, string[] specs)
    {
        bool hatchOpen = specs.Contains("hatch"); Use(g); var sw = System.Diagnostics.Stopwatch.StartNew(); var all = new Mesh(); if (specs[0] == "arsicons") { Arsenal.Write(dir); return; } if (specs[0] == "arsenal") { all = Arsenal.Show(); Views(all, dir, specs); return; } if (specs[0].StartsWith("arsenal:")) { all = Arsenal.Fitted(specs[0][8..], Arsenal.Pieces().ToDictionary(q => q.Item1, q => q.Item3)); Views(all, dir, specs); return; } if (specs[0] == "cart") { all = GroundCart.Show(); Console.WriteLine($"cart {GroundCart.Body().Tris}, port {GroundCart.Port().Tris}"); Views(all, dir, specs); return; } if (specs[0] == "sentry") { all = Sentry.Show(); Console.WriteLine($"rack {Sentry.Rack().Tris}, folded {Sentry.Folded().Tris}, standing {Sentry.Standing().Tris}, top {Sentry.Standing().P.Max(p => p.Y):f3}, foot {Sentry.Standing().P.Min(p => p.Y):f3}"); Views(all, dir, specs); return; } if (specs[0] == "tether") { all = Tether.Show(); Console.WriteLine($"tether pod {Tether.Pod().Tris}, missile {Tether.Missile().Tris}"); Views(all, dir, specs); return; } if (specs[0] == "monarch") { all = Monarch.Show(); Console.WriteLine($"monarch rocket {Monarch.Rocket().Tris}, four mines {Monarch.Load().Tris}, mine {Monarch.Mine().Tris}, rack {Monarch.Rack().Tris}"); Views(all, dir, specs); return; } if (specs[0] == "zipper") { all = Zipper.Show(); Console.WriteLine($"zipper rack {Zipper.Rack().Tris}, rocket {Zipper.Rocket().Tris}"); Views(all, dir, specs); return; } if (specs[0] == "torch") { all = Torch.Show(); Console.WriteLine($"torch rack {Torch.Rack().Tris}, canister {Torch.Canister().Tris}"); Views(all, dir, specs); return; } if (specs[0] == "bags") { all = Parts.Bag().Map(p => p + new V(0, .8f, 0)); all.Add(Parts.BagPack().Map(p => p - new V(1.2f, -1.34f, .3f))); Views(all, dir, specs); return; } if (specs[0] == "chute") { all = Rescue.Chute(); Views(all, dir, specs); return; } if (specs[0] == "drifter") { all = Drifter.Show(); Views(all, dir, specs); return; } if (specs[0] == "snare") { all = Snare.Show(); Views(all, dir, specs); return; } if (specs[0] == "lance") { all = Lance.Show(); Views(all, dir, specs); return; } if (specs[0] == "marlin") { all = Marlin.Show(); Console.WriteLine($"marlin {Marlin.Whole().Tris}, cradle {Marlin.Cradle().Tris}, chute {Marlin.Chute().Tris}"); Views(all, dir, specs); return; } if (specs[0] == "clock") { all = Cabin.ClockCase(); all.Add(Cabin.Desk(g).Clip(V.UnitZ, 2.2f)); Views(all, dir, specs); return; } if (specs[0] == "blackout") { all = Blackout.Show(); Console.WriteLine($"blackout rail {Blackout.Rail().Tris}, missile {Blackout.Missile().Tris}"); Views(all, dir, specs); return; } if (specs[0] == "dazzler") { all = Dazzler.Show(); Console.WriteLine($"dazzler {all.Tris}"); Views(all, dir, specs); return; } if (specs[0] == "service") { all = Service.Show(specs.Contains("open") ? 1.95f : 0); Console.WriteLine($"service pod {Service.Pod().Tris}, door {Service.Door().Tris}"); Views(all, dir, specs); return; } if (specs[0] == "light") { var full = Nacelle(); full = full.Weld(1e-5f, out _, out _).Stitch(); all = Simplify.Run(full, .001f).Weld(1e-5f, out _, out _); Console.WriteLine($"nacelle open {Nacelle().Weld(1e-5f, out _, out _).Open()} -> {full.Open()}; {full.Tris} -> {all.Tris}"); Views(all, dir, specs); return; } if (specs[0] == "cannon") { all = Cannon.Show(); Console.WriteLine($"cannon {Cannon.Frame().Tris} + {Cannon.Turn().Tris}"); Views(all, dir, specs); return; } if (specs[0] == "decoy") { all = Decoy.Show(); Console.WriteLine($"decoy pod {Decoy.Pod().Tris}, decoy {Decoy.Fish().Tris}"); Views(all, dir, specs); return; } if (specs[0] == "speaker") { all = Loudspeaker.Pod(); Console.WriteLine($"speaker pod {all.Tris}"); Views(all, dir, specs); return; } if (specs[0] == "skipper") { all = Skipper.Show(); Console.WriteLine($"skipper {Skipper.Rack().Tris} rack, {Skipper.Drum().Tris} drum"); Views(all, dir, specs); return; } if (specs[0] == "boost") { all = Boost.Pod(); Console.WriteLine($"boost pod {all.Tris}"); Views(all, dir, specs); return; } if (specs[0] == "hornet") { all = Hornet.Pod(); Console.WriteLine($"hornet pod {all.Tris}, missile {Hornet.Missile().Tris}"); for (int i = 1; i < 12; i++) { var q = Hornet.At(i); all.Add(Hornet.Missile().Map(p => p + q)); } all.Add(Hornet.Missile().Map(p => p + new V(.42f, -.2f, .1f))); Views(all, dir, specs); return; } if (specs[0] == "star") { all = Stores.StarPod(); for (int i = 1; i < 7; i++) { int j = i; all.Add(Stores.StarShell().Map(p => p + Stores.StarAt(j))); } all.Add(Stores.StarShell().Map(p => p + new V(.4f, -.2f, .2f))); all.Add(Stores.StarChute().Map(p => p + new V(1.9f, -1.3f, 0))); Views(all, dir, specs); return; } if (specs[0] == "smoke") { all = Stores.SmokePod(); Console.WriteLine($"smoke pod {all.Tris} shell {Stores.SmokeShell().Tris}"); for (int i = 0; i < 7; i++) { int j = i; all.Add(Stores.SmokeShell().Map(p => p + Stores.SmokeAt(j))); } all.Add(Stores.SmokeShell().Map(p => p + new V(.36f, -.2f, .1f))); Views(all, dir, specs); return; } if (specs[0] == "wing") { all = Wing(); Console.WriteLine($"wing {all.Tris}"); Views(all, dir, specs); return; } if (specs[0] == "mines") { all = Stores.MinePod(); Console.WriteLine($"pod {all.Tris} mine {Stores.Mine().Tris} star {Stores.StarPod().Tris}"); for (int i = 0; i < 9; i++) { int j = i; all.Add(Stores.Mine().Map(p => p + Stores.MineAt(j))); } all.Add(Stores.Mine().Map(p => p + new V(.55f, -.20f, .1f))); Views(all, dir, specs); return; } if (specs[0] == "stores") { all = Stores.Table(); Views(all, dir, specs); return; } all.Add(g["canopy"], Skin); all.Add(g["front_cover"], Skin); all.Add(g["machine_gun_conn"], Gm); all.Add(g["PNVS"], Gm); { var gun = new Mesh(); gun.Add(g["machine_gun"], Gm); gun.Add(g["front_barrel_r"], Skin); var (os, of, og) = Parts.Optics(); gun.Add(os, Skin); gun.Add(of, Gm); gun.Add(og, 1); var way = specs.FirstOrDefault(q => q.StartsWith("turn=")); var q0 = System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitY, way == null ? 0 : float.Parse(way[5..]) * MathF.PI / 180); var c0 = new V(0, -.55f, 3.42f); all.Add(gun.Map(p => c0 + V.Transform(p - c0, q0))); } var noseSkin = new Mesh(); noseSkin.Add(g["canopy"]); noseSkin.Add(g["front_cover"]); foreach (var q in new[] { Pan(), RoofKit(), NoseKit(noseSkin), CabinKit(g["fuselage"]) }) all.Add(q); { var (fl, fh) = g["tail_rotor"].Bounds(); all.Add(FanRotor((fl + fh) / 2)); } if (!hatchOpen) foreach (var q in new[] { GearLid(), ShaftLid(), EquipDoor(), Side(EquipDoor(), -1) }) all.Add(q); else { Mesh Q(Mesh m, V o, V a, float deg) { var t = System.Numerics.Quaternion.CreateFromAxisAngle(a, deg * MathF.PI / 180); return m.Map(p => o + V.Transform(p - o, t)); } all.Add(Q(GearLid(), GearHinge, V.UnitZ, 105)); all.Add(Q(ShaftLid(), ShaftHinge, ShaftAxis, 105)); var ed = Q(EquipDoor(), EquipHinge, EquipAxis, 100); all.Add(ed); all.Add(Side(ed, -1)); } if (specs.Contains("cabin")) { all.Add(Cabin.Fittings()); all.Add(g["inst_panel"], Gm); all.Add(g["back_panel"], Gm); }
        if (Environment.GetEnvironmentVariable("DUCT") != null) { var bt = new Bvh(Parts.WidenHousing(g["fuselage"])); bt.Freeze(); for (float y = 1.36f; y > .82f; y -= .03f) { var l = $"y {y:f2}:"; for (float x = 0; x < .36f; x += .03f) { float t = bt.Hit(new V(x, y, 1.6f), -V.UnitZ, 3, false, out int tri); l += tri < 0 ? "   .  " : $" {1.6f - t,5:f2}"; } Console.WriteLine(l); } return; }
        if (Environment.GetEnvironmentVariable("HOOD") != null) { var bt = new Bvh(Cabin.Desk(g)); bt.Freeze(); foreach (float z in new[] { 2.30f, 2.34f, 2.38f, 2.42f, 2.46f, 2.50f, 2.54f, 2.58f, 2.62f }) { var l = $"hood z {z:f2}:"; for (float x = -.32f; x < .33f; x += .04f) { float t = bt.Hit(new V(x, .42f, z), -V.UnitY, 3, false, out _); l += $" {.42f - t:f3}"; } Console.WriteLine(l); } return; }
        if (Environment.GetEnvironmentVariable("SILL") != null) { var dk = Cabin.Desk(g); dk.Add(g["door_r"], 0); var bt = new Bvh(dk); bt.Freeze(); foreach (float x in new[] { -.70f, -.62f, -.54f, -.46f, -.38f, -.30f }) { var l = $"console x {x:f2}:"; for (float z = 1.85f; z < 2.5f; z += .05f) l += $" {z:f2}={(.35f - bt.Hit(new V(x, .35f, z), -V.UnitY, 3, false, out _)) * 1000:f0}"; Console.WriteLine(l); } foreach (float y in new[] { -.40f, -.32f, -.24f, -.16f, -.08f, 0, .08f }) { var l = $"wall y {y:f2}:"; for (float z = 1.4f; z < 2.4f; z += .1f) l += $" {z:f1}={(.45f + bt.Hit(new V(.45f, y, z), V.UnitX, 3, false, out _)) * 1000:f0}"; Console.WriteLine(l); } } foreach (var n in new[] { "door_l", "door_r", "roof", "bottom_panel", "rotor_mast", "rotor_inner_mast", "rotor_swash_plate", "tail_rotor_trans", "tail_rotor_cap" }) all.Add(g[n], n is "canopy" or "front_cover" or "door_l" or "door_r" or "roof" or "front_barrel_r" ? Skin : Gm);
        all.Add(g["fuselage"].Clip(V.UnitZ, -.56f), Skin); all.Add(TailBoat()); foreach (float k in new[] { -1f, 1f }) { all.Add(Side(SkidFairing(), k)); all.Add(Side(Parts.SkidKit(), k)); all.Add(Side(Parts.ShockMounts(), k)); for (int e = 0; e < 2; e++) { var (sb, sr) = Parts.Shock(e); all.Add(Side(sb, k)); all.Add(Side(sr, k)); } if (specs.Contains("floats")) { V At(V p) => p + new V(Parts.FloatX, Parts.FloatY, Parts.FloatZ); all.Add(Side(Parts.Float().Map(At), k)); all.Add(Side(Parts.FloatPosts().Map(At), k)); } } all.Add(g["fin"].Clip(-V.UnitY, -1.65f), Skin); foreach (var n in new[] { "upper_windshield", "front_windshield", "windshield_l", "windshield_r", "door_l_window", "door_r_window" }) all.Add(g[n], 1); foreach (float k in new[] { -1f, 1f }) { all.Add(Side(Pylon(), k)); all.Add(Parts.Skid(k), Gm); if (!specs.Contains("nowing")) all.Add(Side(Wing(specs.Contains("strong")), k)); all.Add(Side(SparCover(), k)); all.Add(Side(Surfaces(specs.Contains("moved") ? 1 : 0), k)); }
        void Both2(Mesh m, bool on = true) { if (!on) return; all.Add(m); all.Add(Side(m, -1)); }
        bool open = specs.Contains("open"); var cuts = new[] { -.50f, -1.23f, -2.54f, -4.2f, -5.30f }; for (int i = 0; i + 1 < cuts.Length; i++) if (!(open && i == 1)) all.Add(Hull(cuts[i], cuts[i + 1])); if (!open) all.Add(Spine()); all.Add(MastCooler()); all.Add(Gearbox()); if (open) all.Add(Side(Nacelle(), -1)); else Both2(Nacelle()); Both2(EarArm()); Both2(Mic()); Both2(Engine()); Both2(Compressor()); { var turn = System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitZ, specs.Contains("hatch") ? 1.75f : 0); Both2(Cowl().Map(p => HatchHinge + V.Transform(p - HatchHinge, turn))); } if (open) all.Add(Side(Sponson(), -1)); else Both2(Sponson()); for (int i = 0; i < 2; i++) { var bh = ClosetHinge(i); var br = System.Numerics.Quaternion.CreateFromAxisAngle(ClosetAxis(i), specs.Contains("hatch") ? 1.13f : 0); Both2(ClosetDoor(i).Map(p => bh + V.Transform(p - bh, br))); } for (int i = 0; i < 2; i++) { var bh = BayHinge(i); var br = System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitZ, specs.Contains("hatch") ? 1.6f : 0); Both2(Bay(i).Map(p => bh + V.Transform(p - bh, br))); } all.Add(Fin()); all.Add(FinTop()); Both2(Stab()); Both2(EndPlate()); all.Add(Strakes()); all.Add(Bumper(g["fin"])); Both2(Parts.SkidKit()); all.Add(FanLip()); foreach (var (_, _, q) in Slime()) all.Add(q);
        var tree = new Bvh(all); tree.Freeze(); if (Environment.GetEnvironmentVariable("PANES") is string pn) { var eye = pn.Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); var o = new V(eye[0], eye[1], eye[2]); foreach (var (n, m) in g.Where(q => q.Key.Contains("glass") || q.Key.Contains("window") || q.Key.Contains("shield") || q.Key.Contains("sunroof"))) { Console.WriteLine($"pane {n} tris {m.Tris}"); for (int t = 0; t < m.Tris; t++) { V p0 = m.P[m.T[3 * t]], p1 = m.P[m.T[3 * t + 1]], p2 = m.P[m.T[3 * t + 2]]; var nn = m.N(t); float ar = nn.Length() / 2; if (ar < .004f) continue; nn = V.Normalize(nn); Console.WriteLine($"  {t} area {ar:f3} faces {(V.Dot(nn, o - p0) > 0 ? "in" : "out")} n {nn.X:f3},{nn.Y:f3},{nn.Z:f3} | {p0.X:f3},{p0.Y:f3},{p0.Z:f3} | {p1.X:f3},{p1.Y:f3},{p1.Z:f3} | {p2.X:f3},{p2.Y:f3},{p2.Z:f3}"); } } } foreach (var pr in (Environment.GetEnvironmentVariable("PROBE") is string pf && pf.StartsWith("@") ? System.IO.File.ReadAllText(pf[1..]) : Environment.GetEnvironmentVariable("PROBE") ?? "").Split(new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries)) { var q = pr.Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); var o = new V(q[0], q[1], q[2]); var d = V.Normalize(new V(q[3], q[4], q[5])); float far = tree.Hit(o, d, 5, false, out int tri); Console.WriteLine($"probe {o} -> {o + d * far} normal {(tri < 0 ? "none" : all.N(tri).ToString())}"); } foreach (var (n, q) in new (string, Mesh)[] { ("hulls", cuts.Skip(1).Zip(cuts, (b, a) => Hull(a, b)).Aggregate(new Mesh(), (x, y) => { x.Add(y); return x; })), ("nacelle", Nacelle()), ("engine", Engine()), ("sponson", Sponson()), ("spine", Spine()), ("gearbox", Gearbox()), ("pylon", Pylon()), ("fin", Fin()) }) Console.Write($"{n} {q.Tris}  "); Console.WriteLine($"{all.Tris} triangles, {sw.Elapsed.TotalSeconds:f1}s");
        if (Environment.GetEnvironmentVariable("SLOT") != null) for (float y = .04f; y > -.34f; y -= .02f) { var l = $"y {y,5:f2}:"; for (float z = -.10f; z < .66f; z += .04f) { float t = tree.Hit(new V(2.5f, y, z), -V.UnitX, 9, false, out _); l += t > 8 ? "  open" : $" {2.5f - t,5:f2}"; } Console.WriteLine(l); }
        Views(all, dir, specs, tree);
    }
}
