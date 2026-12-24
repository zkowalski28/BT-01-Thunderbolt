using V = System.Numerics.Vector3;

// Shapes made here rather than taken from the model: the widened mast housing, the optics housing, the weapon beams, and the bulkheads that close a cut section.
static class Parts
{
    static float Smooth(float a, float b, float x) { float t = Math.Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }

    // The housing round the mast: wider, with a longer well, so that the turning rods (radius .23) stay clear of its walls.
    public static Mesh WidenHousing(Mesh m) => m.Map(p =>
    {
        float w = Smooth(.84f, .95f, p.Y) * (p.Z < .615f ? 1 : 0); if (w == 0 || p.Z < -.6f || MathF.Abs(p.X) > .3f) return p;
        float k = 1 + .45f * Smooth(-.55f, -.26f, p.Z), a = MathF.Abs(p.Z), z = a <= .22f ? a * 1.4f : a < .5f ? .308f + (a - .22f) * .6857f : a;
        return new V(p.X * (1 + (k - 1) * w), p.Y, p.Z + (MathF.CopySign(z, p.Z) - p.Z) * w);
    });

    // Joins equal-length loops into a closed skin, first and last loop capped with a fan.
    public static Mesh Loft(IReadOnlyList<V[]> loops, int mat)
    {
        var m = new Mesh(); int n = loops[0].Length; foreach (var l in loops) m.P.AddRange(l);
        void T(int a, int b, int c) { m.T.Add(a); m.T.Add(b); m.T.Add(c); m.M.Add(mat); }
        for (int s = 0; s + 1 < loops.Count; s++) for (int i = 0; i < n; i++) { int a = s * n + i, b = s * n + (i + 1) % n, c = a + n, d = b + n; T(a, b, d); T(a, d, c); }
        foreach (int s in new[] { 0, loops.Count - 1 }) { var mid = V.Zero; foreach (var p in loops[s]) mid += p / n; int c = m.P.Count; m.P.Add(mid); for (int i = 0; i < n; i++) { int a = s * n + i, b = s * n + (i + 1) % n; if (s == 0) T(c, b, a); else T(c, a, b); } }
        return m.Volume() < 0 ? m.Map(p => p, true) : m;
    }
    static V[] Super(int n, float power, Func<float, float, V> at) => Enumerable.Range(0, n).Select(i => { float a = i * 2 * MathF.PI / n, c = MathF.Cos(a), s = MathF.Sin(a); return at(MathF.CopySign(MathF.Pow(MathF.Abs(c), 2 / power), c), MathF.CopySign(MathF.Pow(MathF.Abs(s), 2 / power), s)); }).ToArray();
    // A rectangle with rounded corners in the x-y plane, 4*k points.
    static V[] Round(float cx, float cy, float w, float h, float r, float z, int k = 7) => Enumerable.Range(0, 4 * k).Select(i => { int q = i / k; float a = (q + (float)(i % k) / (k - 1)) * MathF.PI / 2, sx = q is 0 or 3 ? 1 : -1, sy = q < 2 ? 1 : -1; return new V(cx + sx * (w / 2 - r) + r * MathF.Cos(a), cy + sy * (h / 2 - r) + r * MathF.Sin(a), z); }).ToArray();

    // Optics housing: rounded shell, a raised frame on its flat front, and two stacked windows set into the frame.
    // The gun tilts from 8 degrees up to 50 down. The model's round opening only fits it level, so the housing gets a slot as wide as the opening, with closed walls inside.
    public const float SlotW = .112f;
    public static (Mesh housing, Mesh lining) GunSlot(Mesh h, V a)
    {
        const float off = .112f, back = -.185f; V Dir(float deg) => new V(0, -MathF.Sin(deg * MathF.PI / 180), MathF.Cos(deg * MathF.PI / 180)); V dL = Dir(50), dU = Dir(-8), nL = Dir(140), nU = Dir(-98), b = Dir(21);
        var tree = new Bvh(h); tree.Freeze(); V Exit(V q, V d) { float t = tree.Hit(q + d * .8f, -d, .8f, false, out int tri); if (tri < 0) Console.WriteLine($"  gun slot: no wall from {q} along {d}"); return q + d * (.8f - t); }
        float xa = a.X - SlotW, xb = a.X + SlotW; var X = V.UnitX; var mid = h.Clip(X, xa).Clip(-X, -xb); var o = h.Clip(-X, -xa); o.Add(h.Clip(X, xb));
        float cL = V.Dot(nL, a) + off, cU = V.Dot(nU, a) + off, cB = V.Dot(b, a) + back; o.Add(mid.Clip(nL, cL)); var r = mid.Clip(-nL, -cL); o.Add(r.Clip(nU, cU)); r = r.Clip(-nU, -cU); o.Add(r.Clip(-b, -cB));
        V Corner(V n, V d) => n * off + d * ((back - V.Dot(n * off, b)) / V.Dot(d, b)); const int N = 57; var cols = new List<V[]>();
        for (int i = 0; i < N; i++) { var c = a with { X = xa + (xb - xa) * i / (N - 1) }; cols.Add(new[] { Exit(c + nL * off, dL), c + Corner(nL, dL), c + Corner(nU, dU), Exit(c + nU * off, dU) }); }
        var m = Kit.Strip(cols, 0, false); var probe = m.N(0); if (V.Dot(probe, a - m.C(0)) < 0) m = m.Map(p => p, true);
        foreach (int e in new[] { 0, N - 1 })
        {
            var c = a with { X = cols[e][0].X }; var ring = new List<V> { cols[e][2], cols[e][1], cols[e][0] }; float A(V p) => MathF.Atan2(p.Y - c.Y, p.Z - c.Z); float a0 = A(cols[e][0]), a1 = A(cols[e][3]);
            for (int i = 1; i < 14; i++) { float t = a0 + (a1 - a0) * i / 14; ring.Add(Exit(c, new V(0, MathF.Sin(t), MathF.Cos(t)))); } ring.Add(cols[e][3]);
            var f = new Mesh(); f.P.Add(c); f.P.AddRange(ring); for (int i = 1; i <= ring.Count; i++) { int j = i % ring.Count + 1; f.T.AddRange(new[] { 0, i, j }); f.M.Add(0); } if (V.Dot(f.N(4), a - c) < 0) f = f.Map(p => p, true); m.Add(f);
        }
        return (o, m);
    }
    public static (Mesh shell, Mesh frame, Mesh glass) Optics()
    {
        const float x0 = -.36f, x1 = -.05f, bevel = .055f, cy = -.555f, cz = 3.405f, ay = .315f, az = .325f; var loops = new List<V[]>(); const int steps = 7;
        void Ring(float x, float inset) => loops.Add(Super(72, 3.4f, (c, s) => new V(x, cy + s * (ay - inset), cz + c * (az - inset))));
        for (int i = 0; i <= steps; i++) { float a = i * MathF.PI / 2 / steps; Ring(x0 + bevel * (1 - MathF.Sin(a)), bevel * (1 - MathF.Cos(a))); }
        for (int i = 0; i <= steps; i++) { float a = i * MathF.PI / 2 / steps; Ring(x1 - bevel * (1 - MathF.Cos(a)), bevel * (1 - MathF.Sin(a))); }
        // the first run starts at the outer face, so order it from face to rim
        loops = loops.OrderBy(l => l[0].X).ToList(); var shell = Loft(loops, 0);
        var frame = new Mesh(); var glass = new Mesh(); float fx = (x0 + x1) / 2, back = cz + az - .035f, front = cz + az + .022f; const float w = .205f, rim = .021f;
        foreach (var (y, h) in new[] { (cy + .115f, .205f), (cy - .088f, .205f) })
        {
            // outside wall, front rim, inside wall down to the glass
            var ring = new[] { Round(fx, y, w, h, .022f, back), Round(fx, y, w, h, .022f, front - .006f), Round(fx, y, w - .012f, h - .012f, .018f, front), Round(fx, y, w - 2 * rim, h - 2 * rim, .016f, front), Round(fx, y, w - 2 * rim - .006f, h - 2 * rim - .006f, .014f, front - .018f) };
            var one = new Mesh(); int n = ring[0].Length; foreach (var l in ring) one.P.AddRange(l); for (int s = 0; s + 1 < ring.Length; s++) for (int i = 0; i < n; i++) { int a = s * n + i, b = s * n + (i + 1) % n; foreach (var t in new[] { a, b, b + n, a, b + n, a + n }) one.T.Add(t); one.M.Add(0); one.M.Add(0); }
            frame.Add(one);
            var pane = new Mesh(); pane.P.AddRange(ring[^1].Select(p => p with { Z = p.Z + .0005f })); pane.P.Add(new V(fx, y, front - .0165f)); for (int i = 0; i < n; i++) { pane.T.AddRange(new[] { n, i, (i + 1) % n }); pane.M.Add(0); } glass.Add(pane);
        }
        // the outer side of the sensor housing: a service cover with screws, so that it is not a bare block
        var face = new Mesh(); face.Add(shell, 0); face.Add(Kit.Plate(shell, new V(x0, cy, cz - .01f), V.UnitX, Kit.Rect(.40f, .36f, .06f, 4), .006f, 0)); shell = face;
        for (int i = 0; i < 10; i++) { float a = (i + .5f) * MathF.PI / 5; float c = MathF.Cos(a), s = MathF.Sin(a), q = 1 / MathF.Max(MathF.Abs(c) / .180f, MathF.Abs(s) / .160f); q = MathF.Min(q, .212f); frame.Add(Kit.Lathe(new V(x0 - .006f, cy + s * q, cz - .01f + c * q), -V.UnitX, 6, 0, (-.003f, .0075f), (.002f, .0075f), (.003f, .006f))); }
        return (shell, frame, glass);
    }

    static Mesh Side(Mesh m, float side) => side > 0 ? m : m.Map(p => p with { X = -p.X }, true);
    public const float WingY = -.15f, InnerX = 1.35f, OuterX = 1.86f, TipX = 2.11f, HangY = -.30f, MidX = 1.605f, MidY = -.36f;
    // Stub wing for one side: out of the slot in the fuselage, a plate at its root, two racks underneath and a launch rail along the tip.
    public static (Mesh beam, Mesh rack) Beam(float side)
    {
        const float y = WingY; var loops = new List<V[]>();
        foreach (var x in new[] { .50f, .75f, 1.0f, 1.35f, 1.7f, 2.0f, 2.075f })
        { float f = Math.Clamp((x - .5f) / 1.575f, 0, 1), half = .265f - .085f * f, th = .066f - .022f * f; loops.Add(Super(40, 2.5f, (c, s) => new V(x, y + s * th, .27f + .05f * f + c * half))); }
        var beam = Loft(loops, 0);
        V[] Plate(float x, float g) => Round(0, 0, .66f - g, .235f - g, .07f, 0).Select(p => new V(x, y + p.Y, .26f + p.X)).ToArray(); beam.Add(Loft(new[] { Plate(.55f, 0), Plate(.685f, 0), Plate(.70f, .03f) }, 0));
        var rack = new Mesh(); foreach (var at in new[] { InnerX, OuterX }) { V[] Box(float yy, float w, float l) => Round(0, 0, w, l, .02f, 0).Select(p => new V(at + p.X, yy, .34f + p.Y)).ToArray(); rack.Add(Loft(new[] { Box(HangY + .005f, .055f, .44f), Box(HangY + .015f, .075f, .48f), Box(-.22f, .085f, .50f), Box(-.17f, .075f, .30f) }, 0)); }
        V[] Rail(float z, float w, float h) => Round(TipX - .030f, y, w, h, .012f, z); rack.Add(Loft(new[] { Rail(-.24f, .03f, .05f), Rail(-.20f, .055f, .09f), Rail(.80f, .055f, .09f), Rail(.90f, .03f, .04f) }, 0));
        return (Side(beam, side), Side(rack, side));
    }

    // Sweeps an oval along a path: a runs across the travel direction level with the ground, b across that.
    static Mesh Sweep(IReadOnlyList<(V at, float a, float b)> path, int n, V across) => Loft(SweepLoops(path, n, across), 0);
    static List<V[]> SweepLoops(IReadOnlyList<(V at, float a, float b)> path, int n, V across)
    {
        var loops = new List<V[]>(); for (int i = 0; i < path.Count; i++) { var d = V.Normalize(path[Math.Min(i + 1, path.Count - 1)].at - path[Math.Max(i - 1, 0)].at); var u = V.Normalize(across - d * V.Dot(across, d)); var v = V.Cross(d, u); var (c0, ra, rb) = path[i]; loops.Add(Enumerable.Range(0, n).Select(k => { float t = k * 2 * MathF.PI / n; return c0 + u * (ra * MathF.Cos(t)) + v * (rb * MathF.Sin(t)); }).ToArray()); } return loops;
    }
    public const float SkidX = 1.12f, SkidY = -1.34f, FrontZ = 1.25f, RearZ = -.65f, TubeR = .052f; const float Bow = 2.15f, Stern = -1.42f; static readonly (V top, V foot)[] legs = { (new V(.66f, -.55f, 1.15f), new V(SkidX, SkidY, FrontZ)), (new V(.58f, -.50f, -.55f), new V(SkidX, SkidY, RearZ)) };
    // The crossbar between the legs, and the four shock struts that run from its ends up to the belly: s 0 front, 1 rear.
    const float BarY = -.90f; public static V BarEnd(int s) { var (top, foot) = legs[s]; return V.Lerp(top, foot, (BarY - top.Y) / (foot.Y - top.Y)); }
    public static V ShockLow(int s) => BarEnd(s) + new V(-.035f, .028f, s == 0 ? -.055f : .055f); public static V ShockTop(int s) => new(.385f, -.690f, s == 0 ? .54f : .08f);
    static (V at, float a, float b)[] Leg(V top, V foot) { var d = foot - top; return new[] { (top, .084f, .037f), (top + d * .5f, .078f, .035f), (top + d * .93f, .067f, .034f), (foot, .062f, .033f) }; }
    public static IEnumerable<List<V[]>> LegRings() { foreach (var (top, foot) in legs) { var l = Leg(top, foot); yield return SweepLoops(l.Reverse().Append((top + (top - foot) * .4f, .084f, .037f)).ToArray(), 24, V.UnitZ); } }
    // Slim skid after the MH-6: a long thin tube turned up at the front, and two thin faired legs running down and out to it.
    public static Mesh Skid(float side)
    {
        const float r = TubeR; var tube = new List<(V, float, float)> { (new V(SkidX, SkidY, Stern), .020f, .020f), (new V(SkidX, SkidY, Stern + .018f), .043f, .043f), (new V(SkidX, SkidY, Stern + .045f), r, r), (new V(SkidX, SkidY, .5f), r, r), (new V(SkidX, SkidY, Bow), r, r) };
        for (int i = 1; i <= 10; i++) { float t = i / 10f * .66f; tube.Add((new V(SkidX, SkidY + .62f * (1 - MathF.Cos(t)), Bow + .62f * MathF.Sin(t)), r, r)); } tube.Add((tube[^1].Item1 + new V(0, .013f, .018f), .034f, .034f)); tube.Add((tube[^1].Item1 + new V(0, .004f, .006f), .012f, .012f));
        var m = Sweep(tube, 28, V.UnitX);
        foreach (var (top, foot) in legs)
        {
            m.Add(Sweep(Leg(top, foot), 28, V.UnitZ)); // thin and faired along the airflow
            var z = V.UnitZ; m.Add(Sweep(new[] { (foot - z * .175f, r + .001f, r + .001f), (foot - z * .135f, r + .013f, r + .013f), (foot + z * .135f, r + .013f, r + .013f), (foot + z * .175f, r + .001f, r + .001f) }, 28, V.UnitX)); // clamp round the tube, tapered into it
        }
        { var (a, b) = (BarEnd(0), BarEnd(1)); m.Add(Sweep(new[] { (a, .030f, .030f), (V.Lerp(a, b, .5f), .030f, .030f), (b, .030f, .030f) }, 20, V.UnitX)); foreach (var (top, foot) in legs) { var c = BarEnd(top.Z > 0 ? 0 : 1); var d = V.Normalize(foot - top); m.Add(Sweep(new[] { (c - d * .070f, .077f, .036f), (c - d * .045f, .088f, .047f), (c + d * .045f, .088f, .047f), (c + d * .070f, .077f, .036f) }, 24, V.UnitZ)); } }
        foreach (var z in new[] { .15f, .75f }) m.Add(Loft(new[] { r - .008f, r + .006f }.Select(h => Round(SkidX, z, .080f, .32f, .014f, 0).Select(p => new V(p.X, SkidY + h, p.Y)).ToArray()).ToArray(), 0)); // step treads
        return Side(m, side);
    }
    // What a working skid carries (right side): steel wear shoes held by bands, bolts through the leg clamps, lugs for the ground wheels, a tow ring, rubber boots and a hose on the legs.
    public static Mesh SkidKit()
    {
        int St = Bake.K(Bake.C.Steel), Gm = Bake.K(Bake.C.Gunmetal), Rb = Bake.K(Bake.C.Rubber); var m = new Mesh();
        const float r = TubeR; foreach (var (a, b) in new[] { (-1.32f, -.86f), (-.42f, .28f), (.34f, 1.02f), (1.48f, 2.09f) })
        {
            m.Add(Kit.Box(new V(SkidX, SkidY - r + .003f, (a + b) / 2), new V(.056f, .008f, b - a), .003f, St));
            foreach (float z in new[] { a + .04f, b - .04f }) { m.Add(Kit.Lathe(new V(SkidX, SkidY, z - .009f), V.UnitZ, 24, Gm, (0, r - .0005f), (0, r + .002f), (.022f, r + .002f), (.022f, r - .0005f))); m.Add(Kit.Lathe(new V(SkidX + r * .92f, SkidY + r * .46f, z), V.Normalize(new V(1, .5f, 0)), 6, St, (0, .0055f), (.010f, .0055f))); }
        }
        foreach (var (top, foot) in legs)
        {
            var d = foot - top; foreach (float z in new[] { -.070f, .070f }) foreach (float k in new[] { -1f, 1f }) { m.Add(Kit.Lathe(foot + new V(k * (r + .009f), .012f, z), new V(k, 0, 0), 14, Gm, (0, .012f), (.008f, .012f))); m.Add(Kit.Lathe(foot + new V(k * (r + .017f), .012f, z), new V(k, 0, 0), 6, St, (0, .0085f), (.007f, .0085f))); }
            var band = Sweep(new[] { (top + d * .79f, .0705f, .0338f), (top + d * .797f, .0755f, .0385f), (top + d * .833f, .0745f, .0380f), (top + d * .84f, .0690f, .0335f) }, 24, V.UnitZ); for (int t = 0; t < band.Tris; t++) band.M[t] = Rb; m.Add(band);
            var back = new V(0, .004f, -.083f); m.Add(Kit.Pipe(.0055f, 7, Rb, top + d * .30f + back, top + d * .60f + back + new V(0, 0, .003f), top + d * .88f + back + new V(0, 0, .008f), foot + new V(0, r + .012f, -.115f)));
            foreach (float t in new[] { .45f, .72f }) m.Add(Kit.Box(top + d * t + back + new V(0, 0, .004f), new V(.018f, .018f, .012f), .003f, Gm));
        }
        for (int i = 0; i < 2; i++) { var q = ShockLow(i); foreach (float k in new[] { -.024f, .024f }) m.Add(Kit.Box(q + new V(k, -.012f, i == 0 ? .020f : -.020f), new V(.010f, .058f, .085f), .003f, Gm)); m.Add(Kit.Lathe(q - V.UnitX * .036f, V.UnitX, 12, St, (0, .011f), (.072f, .011f))); }
        foreach (float z in new[] { -.36f, .97f }) { foreach (float k in new[] { -.012f, .012f }) m.Add(Kit.Box(new V(SkidX + k, SkidY + r + .016f, z), new V(.008f, .056f, .050f), .003f, Gm)); m.Add(Kit.Lathe(new V(SkidX - .024f, SkidY + r + .022f, z), V.UnitX, 8, St, (0, .007f), (.048f, .007f))); }
        { var c = new V(SkidX, SkidY + r + .066f, 2.30f); m.Add(Kit.Pipe(.0065f, 8, St, Enumerable.Range(0, 17).Select(i => c + new V(0, .030f * MathF.Cos(i * MathF.PI / 8), .030f * MathF.Sin(i * MathF.PI / 8))).ToArray()).Map(p => p, true)); m.Add(Kit.Box(new V(SkidX, SkidY + r + .038f, 2.30f), new V(.022f, .030f, .030f), .005f, Gm)); }
        return m;
    }
    // A shock strut in two pieces that slide into each other: the body hangs on the belly, the rod stands on the crossbar.
    public static (Mesh body, Mesh rod) Shock(int s)
    {
        int Gm = Bake.K(Bake.C.Gunmetal), St = Bake.K(Bake.C.Steel), Rb = Bake.K(Bake.C.Rubber), Rd = Bake.K(Bake.C.Tip); var a = ShockTop(s); var b = ShockLow(s); var d = V.Normalize(b - a); float l = V.Distance(a, b); var body = Kit.Lathe(a - V.UnitX * .020f, V.UnitX, 18, Gm, (0, .026f), (.040f, .026f));
        body.Add(Kit.Lathe(a, d, 24, Gm, (.018f, .020f), (.044f, .042f), (.056f, .047f), (l * .56f, .047f), (l * .56f + .008f, .052f), (l * .56f + .034f, .052f), (l * .56f + .042f, .038f), (l * .56f + .046f, .025f))); body.Add(Kit.Lathe(a, d, 24, Rd, (.085f, .0474f), (.086f, .0482f), (.112f, .0482f), (.113f, .0474f)));
        var side = V.Normalize(V.Cross(d, V.UnitX)); if (side.Y < 0) side = -side; body.Add(Kit.Lathe(a + d * .10f + side * .066f, d, 14, Gm, (0, .010f), (.010f, .023f), (l * .30f, .023f), (l * .30f + .012f, .010f))); foreach (float t in new[] { .14f, .25f }) body.Add(Kit.Box(a + d * (t + .02f) + side * .050f, new V(.016f, .030f, .016f), .003f, Gm)); // oil reservoir beside it
        var rod = Kit.Lathe(b - V.UnitX * .013f, V.UnitX, 18, Gm, (0, .024f), (.026f, .024f)); rod.Add(Kit.Lathe(b, -d, 20, Gm, (.012f, .014f), (.030f, .032f), (.050f, .032f), (.054f, .023f))); rod.Add(Kit.Lathe(b, -d, 20, St, (.050f, .0225f), (l * .70f, .0225f))); return (body, rod);
    }
    public static Mesh ShockMounts() // on the belly, both ends of both sides
    {
        int Gm = Bake.K(Bake.C.Gunmetal), St = Bake.K(Bake.C.Steel); var m = new Mesh(); for (int s = 0; s < 2; s++) { var a = ShockTop(s); foreach (float z in new[] { 0f }) { m.Add(Kit.Box(a + new V(-.030f, .012f, 0), new V(.014f, .080f, .085f), .003f, Gm)); m.Add(Kit.Box(a + new V(.028f, .012f, 0), new V(.010f, .070f, .070f), .003f, Gm)); m.Add(Kit.Box(a + new V(-.001f, .046f, 0), new V(.066f, .014f, .085f), .003f, Gm)); m.Add(Kit.Lathe(a - V.UnitX * .036f, V.UnitX, 12, St, (0, .011f), (.076f, .011f))); } } return m;
    }
    // Float after the owner's sketch: a long boat hull, flat on top, with a raked and pointed bow, dark sides and a light bottom. One for each side; its origin is the mounting point on the deck.
    public const float FloatX = 1.10f, FloatY = -1.00f, FloatZ = .60f; const float Hull = .26f;
    static (float w, float top, float chine, float keel) FloatAt(float z) // z as on the helicopter; half width and heights from the deck
    {
        (float z, float w, float t, float c, float k)[] s = { (-1.80f, .225f, 0, -.225f, -.392f), (-1.60f, Hull, 0, -.245f, -.434f), (1.90f, Hull, 0, -.245f, -.434f), (2.30f, .245f, 0, -.240f, -.430f), (2.62f, .205f, -.002f, -.215f, -.404f), (2.88f, .140f, -.008f, -.165f, -.315f), (3.06f, .070f, -.016f, -.110f, -.200f), (3.17f, .012f, -.026f, -.060f, -.085f) };
        int i = 0; while (i + 2 < s.Length && z > s[i + 1].z) i++; var (a, b) = (s[i], s[i + 1]); float f = Math.Clamp((z - a.z) / (b.z - a.z), 0, 1); float L(float x, float y) => x + (y - x) * f; return (L(a.w, b.w), L(a.t, b.t), L(a.c, b.c), L(a.k, b.k));
    }
    // Emergency float bags: rolled up under covers on the outside of the skid tubes, with a gas bottle between them, and what comes out of them.
    public static readonly (float a, float b)[] Rolls = { (-.46f, .24f), (.42f, 1.06f) }; public const float BagR = .32f, BagLong = 1.9f;
    public static Mesh BagPack()
    {
        int Cv = Bake.K(Bake.C.Belt), Rb = Bake.K(Bake.C.Rubber), St = Bake.K(Bake.C.Steel), Tp = Bake.K(Bake.C.Tip), Rd = Bake.K(Bake.C.Red), Gm = Bake.K(Bake.C.Gunmetal); var m = new Mesh(); var o = new V(SkidX + TubeR + .026f, SkidY + .034f, 0); const float r = .036f;
        foreach (var (a, b) in Rolls)
        {
            m.Add(Kit.Lathe(o + new V(0, 0, a), V.UnitZ, 16, Cv, (0, 0), (0, r * .72f), (.018f, r), (b - a - .018f, r), (b - a, r * .72f), (b - a, 0)));
            for (float z = a + .09f; z < b - .05f; z += (b - a - .18f) / 3.001f) m.Add(Kit.Lathe(o + new V(0, 0, z - .012f), V.UnitZ, 16, Rb, (0, r - .001f), (0, r + .003f), (.024f, r + .003f), (.024f, r - .001f)));
            m.Add(Kit.Box(o + new V(r + .001f, .004f, (a + b) / 2 + .055f), new V(.003f, .018f, .060f), .001f, Tp));
        }
        float c = (Rolls[0].b + Rolls[1].a) / 2; m.Add(Kit.Lathe(o + new V(0, 0, c - .062f), V.UnitZ, 14, Rd, (0, 0), (.004f, .014f), (.016f, .024f), (.096f, .024f), (.108f, .012f), (.124f, .012f), (.124f, 0))); m.Add(Kit.Box(o + new V(-.022f, 0, c - .005f), new V(.030f, .020f, .050f), .003f, Gm));
        m.Add(Kit.Pipe(.0045f, 7, St, o + new V(0, 0, c + .058f), o + new V(0, .010f, Rolls[1].a + .006f))); m.Add(Kit.Pipe(.0045f, 7, St, o + new V(0, .010f, c + .054f), o + new V(.004f, .034f, c), o + new V(0, .014f, Rolls[0].b - .004f)));
        return m;
    }
    // drawn round its own middle: five cells of rubbered cloth with straps in the seams, grab lines and a filling valve
    public static Mesh Bag()
    {
        int Ye = Bake.K(Bake.C.Tip), Rb = Bake.K(Bake.C.Rubber), Bl = Bake.K(Bake.C.Belt), St = Bake.K(Bake.C.Steel); const float h = BagLong / 2; var p = new List<(float, float)> { (0, 0), (.006f, BagR * .30f), (.045f, BagR * .62f), (.120f, BagR * .86f) }; const int cells = 5; float len = (BagLong - .40f) / cells;
        for (int i = 0; i < cells; i++) foreach (float f in new[] { 0f, .10f, .30f, .5f, .70f, .90f }) p.Add((.20f + (i + f) * len, BagR * (.945f + .055f * MathF.Pow(MathF.Sin(f * MathF.PI), .6f)))); p.Add((BagLong - .20f, BagR * .945f)); foreach (var (z, r) in new[] { (.120f, .86f), (.045f, .62f), (.006f, .30f), (0f, 0f) }) p.Add((BagLong - z, BagR * r));
        var m = Kit.Lathe(new V(0, 0, -h), V.UnitZ, 28, Ye, p.ToArray());
        for (int i = 0; i <= cells; i++) m.Add(Kit.Lathe(new V(0, 0, -h + .20f + i * len - .016f), V.UnitZ, 28, Rb, (0, BagR * .945f), (0, BagR * .945f + .006f), (.032f, BagR * .945f + .006f), (.032f, BagR * .945f)));
        for (int i = 0; i < cells; i++) { float z = -h + .20f + i * len; var q = V.Normalize(new V(.86f, .5f, 0)); m.Add(Kit.Pipe(.007f, 6, Bl, q * (BagR - .015f) + new V(0, 0, z + .02f), q * (BagR + .012f) + new V(0, -.030f, z + len * .3f), q * (BagR + .012f) + new V(0, -.030f, z + len * .7f), q * (BagR - .015f) + new V(0, 0, z + len - .02f))); }
        m.Add(Kit.Lathe(new V(0, BagR - .006f, .10f), V.UnitY, 14, Rb, (0, .040f), (.010f, .036f), (.010f, 0))); m.Add(Kit.Lathe(new V(0, BagR, .10f), V.UnitY, 10, St, (0, .014f), (.022f, .014f), (.024f, 0))); return m;
    }
    public static Mesh Float()
    {
        int Up = Bake.K(Bake.C.Cabin), Lo = Bake.K(Bake.C.Switch), Rb = Bake.K(Bake.C.Rubber), Gm = Bake.K(Bake.C.Gunmetal), St = Bake.K(Bake.C.Steel); var zs = new List<float> { -1.80f, -1.79f, -1.70f, -1.60f }; for (float z = -1.35f; z < 1.9f; z += .25f) zs.Add(z); for (float z = 1.90f; z < 3.16f; z += .06f) zs.Add(z); zs.Add(3.17f);
        // upper hull: deck with rounded edges down to the chine; lower hull: from the chine to a flat keel
        V[] Top(float z) { var (w, t, c, _) = FloatAt(z); float r = MathF.Min(.035f, w * .6f); return new[] { (-w, c), (-w * .985f, t - r), (-w * .985f + r * .3f, t - r * .3f), (-w * .985f + r, t), (0f, t), (w * .985f - r, t), (w * .985f - r * .3f, t - r * .3f), (w * .985f, t - r), (w, c) }.Select(q => new V(q.Item1, q.Item2, z - FloatZ)).ToArray(); }
        V[] Bottom(float z) { var (w, _, c, k) = FloatAt(z); float b = w * .50f; return new[] { (w, c), (w * .985f, c - .012f), (b + (w - b) * .42f, c + (k - c) * .72f), (b, k), (0f, k - .004f), (-b, k), (-b - (w - b) * .42f, c + (k - c) * .72f), (-w * .985f, c - .012f), (-w, c) }.Select(q => new V(q.Item1, q.Item2, z - FloatZ)).ToArray(); }
        Mesh Skin(Func<float, V[]> f, int mat, V to) { var m = Kit.Strip(zs.Select(f).ToList(), mat, false); var sum = V.Zero; for (int t = 0; t < m.Tris; t++) sum += m.N(t); return V.Dot(sum, to) < 0 ? m.Map(p => p, true) : m; }
        var o = Skin(Top, Up, V.UnitY); o.Add(Skin(Bottom, Lo, -V.UnitY)); foreach (float z in new[] { -1.80f, 3.17f }) { var ring = Top(z).Concat(Bottom(z).Skip(1).SkipLast(1)).ToArray(); o.Add(Kit.Fan(ring, new V(0, 0, z), Up)); }
        // rubber strake along the chine, both sides, and a bow cap
        foreach (float k in new[] { -1f, 1f }) o.Add(Kit.Pipe(.013f, 8, Rb, zs.Where(z => z < 3.12f).Append(3.16f).Select(z => { var (w, _, c, _) = FloatAt(z); return new V(k * (w + .001f), c + .004f, z - FloatZ); }).ToArray()));
        // walkway, hatches over the watertight sections, pump-out plugs, cleats
        foreach (var (a, b) in new[] { (-1.50f, -.95f), (-.30f, .28f), (.36f, .92f), (1.50f, 2.05f) }) o.Add(Kit.Box(new V(0, .0015f, (a + b) / 2 - FloatZ), new V(.22f, .005f, b - a), .002f, Rb));
        foreach (float z in new[] { -1.62f, 2.28f }) { o.Add(Kit.Lathe(new V(0, -.002f, z - FloatZ), V.UnitY, 24, Gm, (0, .075f), (.008f, .075f), (.011f, .070f))); o.Add(Kit.Box(new V(0, .013f, z - FloatZ), new V(.070f, .010f, .014f), .003f, St)); }
        foreach (float z in new[] { -1.745f, 2.62f }) { float y = FloatAt(z).top; foreach (float d in new[] { -.022f, .022f }) o.Add(Kit.Lathe(new V(0, y - .004f, z + d - FloatZ), V.UnitY, 10, St, (0, .008f), (.026f, .008f))); o.Add(Kit.Pipe(.008f, 8, St, new V(0, y + .024f, z - .06f - FloatZ), new V(0, y + .026f, z - FloatZ), new V(0, y + .024f, z + .06f - FloatZ))); }
        // rubber collars where the skid legs go through the deck
        foreach (var (top, foot) in legs) { float t = (FloatY - top.Y) / (foot.Y - top.Y); var c = V.Lerp(top, foot, t); var d = V.Normalize(foot - top); o.Add(Sweep(new[] { (-.030f, .078f, .041f), (-.026f, .086f, .050f), (-.006f, .092f, .056f), (.035f, .104f, .066f) }.Select(q => (c + d * q.Item1 - new V(FloatX, FloatY, FloatZ), q.Item2, q.Item3)).ToArray(), 24, V.UnitZ).Map(p => p), Rb); }
        return o;
    }
    // Four posts that carry the float from the crossbar between the skid legs.
    public static Mesh FloatPosts()
    {
        int Gm = Bake.K(Bake.C.Gunmetal), St = Bake.K(Bake.C.Steel); var m = new Mesh(); var o = new V(FloatX, FloatY, FloatZ); var (a, b) = (BarEnd(0), BarEnd(1));
        foreach (float z in new[] { -.32f, .07f, .50f, .93f })
        {
            var up = V.Lerp(b, a, (z - b.Z) / (a.Z - b.Z)); var dn = new V(1.015f, FloatY, z); var d = V.Normalize(dn - up); m.Add(Kit.Lathe(up - o, d, 16, Gm, (0, .016f), (V.Distance(up, dn) + .004f, .018f)));
            m.Add(Kit.Lathe(up - o - V.UnitZ * .030f, V.UnitZ, 20, Gm, (0, .029f), (.004f, .036f), (.056f, .036f), (.060f, .029f))); m.Add(Kit.Box(dn - o + new V(0, .005f, 0), new V(.085f, .012f, .085f), .004f, Gm)); foreach (float x in new[] { -.030f, .030f }) foreach (float q in new[] { -.030f, .030f }) m.Add(Kit.Lathe(dn - o + new V(x, .011f, q), V.UnitY, 6, St, (0, .007f), (.007f, .007f)));
        }
        return m;
    }

    // Bulkhead over a cut: closes every outer loop of open edges lying on the plane, facing away from the kept side.
    public static Mesh Cap(Mesh cut, V n, float d, string who)
    {
        var m = cut.Weld(1e-5f, out _, out _); var edge = new Dictionary<(int, int), int>(); for (int t = 0; t < m.Tris; t++) for (int k = 0; k < 3; k++) { int a = m.T[3 * t + k], b = m.T[3 * t + (k + 1) % 3]; edge[(a, b)] = edge.GetValueOrDefault((a, b)) + 1; }
        bool On(int i) => MathF.Abs(V.Dot(n, m.P[i]) - d) < 3e-5f; var next = new Dictionary<int, List<int>>(); foreach (var (a, b) in edge.Keys) if (!edge.ContainsKey((b, a)) && On(a) && On(b)) { if (!next.TryGetValue(b, out var l)) next[b] = l = new(); l.Add(a); }
        var u = V.Normalize(V.Cross(MathF.Abs(n.Y) > .9f ? V.UnitX : V.UnitY, -n)); var v = V.Cross(-n, u); var o = new Mesh(); int lost = 0;
        while (next.Count > 0)
        {
            int s = next.Keys.First(), c = s; var loop = new List<int>(); while (next.TryGetValue(c, out var l)) { loop.Add(c); int to = l[^1]; l.RemoveAt(l.Count - 1); if (l.Count == 0) next.Remove(c); c = to; if (c == s) break; }
            if (c != s) { lost++; continue; }
            var q = loop.Select(i => new System.Numerics.Vector2(V.Dot(m.P[i], u), V.Dot(m.P[i], v))).ToList(); float area = 0; for (int i = 0; i < q.Count; i++) { var a = q[i]; var b = q[(i + 1) % q.Count]; area += a.X * b.Y - b.X * a.Y; }
            if (area < 2e-4f) continue; // a hole, or too small to see
            int at = o.P.Count; o.P.AddRange(loop.Select(i => m.P[i])); var ix = Enumerable.Range(0, q.Count).ToList(); float Side(int a, int b, int e) => (q[b].X - q[a].X) * (q[e].Y - q[a].Y) - (q[b].Y - q[a].Y) * (q[e].X - q[a].X);
            while (ix.Count > 2)
            {
                int best = -1; float top = float.MinValue;
                for (int i = 0; i < ix.Count; i++)
                {
                    int a = ix[(i + ix.Count - 1) % ix.Count], b = ix[i], e = ix[(i + 1) % ix.Count]; float x = Side(a, b, e); if (x < 0) continue; if (x < 1e-10f) { best = i; break; }
                    bool clear = true; foreach (int j in ix) if (j != a && j != b && j != e && Side(a, b, j) > 0 && Side(b, e, j) > 0 && Side(e, a, j) > 0) { clear = false; break; }
                    float len = (q[a] - q[e]).Length(); if (clear && -len > top) { top = -len; best = i; }
                }
                if (best < 0) { lost++; break; }
                int p0 = ix[(best + ix.Count - 1) % ix.Count], p1 = ix[best], p2 = ix[(best + 1) % ix.Count]; if (Side(p0, p1, p2) > 1e-10f) { o.T.AddRange(new[] { at + p0, at + p1, at + p2 }); o.M.Add(0); } ix.RemoveAt(best);
            }
        }
        if (lost > 2)
        {
            // too ragged to follow: these sections are plain convex slices, so use the outline of all cut points
            var pts = Enumerable.Range(0, m.P.Count).Where(On).Select(i => (p: m.P[i], x: V.Dot(m.P[i], u), y: V.Dot(m.P[i], v))).OrderBy(i => i.x).ThenBy(i => i.y).ToList(); var hull = new List<(V p, float x, float y)>();
            for (int pass = 0; pass < 2; pass++) { int from = hull.Count; foreach (var i in pass == 0 ? pts : Enumerable.Reverse(pts)) { while (hull.Count >= from + 2 && (hull[^1].x - hull[^2].x) * (i.y - hull[^2].y) - (hull[^1].y - hull[^2].y) * (i.x - hull[^2].x) <= 0) hull.RemoveAt(hull.Count - 1); hull.Add(i); } hull.RemoveAt(hull.Count - 1); }
            o = new Mesh(); o.P.AddRange(hull.Select(i => i.p)); for (int i = 2; i < hull.Count; i++) { o.T.AddRange(new[] { 0, i - 1, i }); o.M.Add(0); } Console.WriteLine($"  bulkhead {who}: outline of {hull.Count} points");
        }
        else if (lost > 0) Console.WriteLine($"  bulkhead {who}: {lost} loop(s) not closed"); return o;
    }
}
