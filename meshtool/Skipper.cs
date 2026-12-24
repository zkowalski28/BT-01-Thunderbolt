using V = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;
using C = Bake.C;
using static Kit;

// The SK-9 Skipper: a drum bomb hung crosswise between two arms, spun backwards by a belt before it is let go. The rack carries two, one behind the other.
static class Skipper
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Bl = K(C.Blade), Tip = K(C.Tip), Rb = K(C.Rubber), Olive = K(C.Pod), Belt = K(C.Belt), Red = K(C.Red);
    public const float R = .185f, Half = .165f; public static V At(int i) => new(0, -.315f, i == 0 ? .235f : -.235f);
    public static Mesh Drum()
    {
        // staves with grooves between the hoops, flat dished ends, a fuse in the middle of each
        var m = Lathe(new V(-Half, 0, 0), V.UnitX, 24, Belt, (0, .150f), (.004f, .172f), (.016f, R), (.050f, R), (.054f, .178f), (.062f, .178f), (.066f, R), (.140f, R), (.144f, .178f), (.186f, .178f), (.190f, R), (.264f, R), (.268f, .178f), (.276f, .178f), (.280f, R), (.314f, R), (.326f, .172f), (.330f, .150f));
        m.Add(Lathe(new V(-.018f, 0, 0), V.UnitX, 24, Tip, (0, .1780f), (.001f, .1795f), (.035f, .1795f), (.036f, .1780f)));
        foreach (float k in new[] { -1f, 1f })
        {
            m.Add(Lathe(new V(k * (Half - .002f), 0, 0), new V(k, 0, 0), 24, Gm, (0, .140f), (.008f, .132f), (.010f, .066f), (.016f, .058f), (.018f, .034f), (.028f, .030f), (.030f, .004f)));
            for (int i = 0; i < 8; i++) { float a = i * MathF.PI / 4 + .2f; m.Add(Lathe(new V(k * (Half + .005f), MathF.Cos(a) * .112f, MathF.Sin(a) * .112f), new V(k, 0, 0), 6, St, (0, .008f), (.006f, .008f))); }
            m.Add(Box(new V(k * (Half + .007f), .098f, 0), new V(.006f, .030f, .012f), .001f, Red)); // one red mark, so the spin shows
        }
        for (int i = 0; i < 12; i++) { float a = i * MathF.PI / 6; foreach (float x in new[] { -.062f, .062f }) m.Add(Box(V.Zero, new V(.060f, .006f, .014f), .001f, Dk).Map(p => V.Transform(p + new V(x, R + .001f, 0), System.Numerics.Quaternion.CreateFromAxisAngle(V.UnitX, a)))); } // ribs that grip the water
        return m;
    }
    public static Mesh Rack()
    {
        var m = new Mesh(); V[] S(float w, float h, float y, float z) => Rect(w, h, .012f).Select(p => new V(p.X, y + p.Y, z)).ToArray();
        m.Add(Solid(new[] { S(.050f, .040f, -.082f, -.47f), S(.090f, .062f, -.090f, -.43f), S(.090f, .062f, -.090f, .43f), S(.050f, .040f, -.082f, .49f) }, Olive));
        foreach (float z in new[] { -.178f, .178f }) m.Add(Lathe(new V(0, -.062f, z), V.UnitY, 12, St, (0, .018f), (.030f, .018f), (.034f, .011f), (.060f, .011f)));
        for (int i = 0; i < 2; i++)
        {
            var c = At(i); m.Add(Box(new V(0, -.100f, c.Z), new V(.420f, .036f, .070f), .006f, Olive)); m.Add(Box(new V(0, -.120f, c.Z), new V(.12f, .010f, .10f), .003f, Dk));
            foreach (float k in new[] { -1f, 1f })
            {
                float x = k * .201f; m.Add(Solid(new[] { new[] { (.036f, -.092f), (-.036f, -.092f), (-.026f, c.Y + .02f), (0f, c.Y - .042f), (.026f, c.Y + .02f) }.Select(p => new V(x - .008f, p.Item2, c.Z + p.Item1)).ToArray(), new[] { (.036f, -.092f), (-.036f, -.092f), (-.026f, c.Y + .02f), (0f, c.Y - .042f), (.026f, c.Y + .02f) }.Select(p => new V(x + .008f, p.Item2, c.Z + p.Item1)).ToArray() }, Gm));
                m.Add(Lathe(new V(k * .186f, c.Y, c.Z), new V(k, 0, 0), 16, St, (0, .020f), (.006f, .030f), (.030f, .030f), (.034f, .024f), (.036f, .004f)));
                m.Add(Pipe(.006f, 6, St, new V(k * .200f, -.105f, c.Z + .034f), new V(k * .200f, -.105f, c.Z + .085f), new V(k * .120f, -.105f, c.Z + .085f)));
            }
            // the belt that spins the drum, on the outer side only, with its pulleys
            float b = .218f; m.Add(Lathe(new V(b - .004f, -.108f, c.Z), V.UnitX, 14, St, (0, .030f), (.016f, .030f))); m.Add(Lathe(new V(b - .004f, c.Y, c.Z), V.UnitX, 18, St, (0, .044f), (.016f, .044f)));
            m.Add(Strap(b + .004f, .010f, -.108f, .031f, c.Y, .045f, c.Z));
        }
        m.Add(Lathe(new V(.112f, -.108f, 0), V.UnitX, 16, Gm, (0, .034f), (.004f, .040f), (.080f, .040f), (.084f, .034f), (.104f, .012f))); m.Add(Pipe(.007f, 8, Rb, new V(.112f, -.108f, 0), new V(.070f, -.080f, 0), new V(.04f, -.058f, -.05f))); // motor between the two drums
        foreach (float z in new[] { -.36f, .36f }) m.Add(Box(new V(0, -.0905f, z), new V(.0925f, .0645f, .016f), .001f, Tip)); return m;
    }
    // a flat belt round two pulleys, one above the other
    static Mesh Strap(float x, float w, float y1, float r1, float y2, float r2, float z)
    {
        var path = new List<V2>(); float lean = MathF.Asin((r2 - r1) / (y1 - y2)); for (int i = 0; i <= 8; i++) { float a = -lean + (MathF.PI + 2 * lean) * i / 8; path.Add(new V2(MathF.Cos(a) * r1, y1 + MathF.Sin(a) * r1)); } for (int i = 0; i <= 10; i++) { float a = MathF.PI + lean + (MathF.PI - 2 * lean) * i / 10; path.Add(new V2(MathF.Cos(a) * r2, y2 + MathF.Sin(a) * r2)); }
        V[] L(float o, float s) => path.Select(p => { var c = p.Y > (y1 + y2) / 2 ? new V2(0, y1) : new V2(0, y2); var n = V2.Normalize(p - c); return new V(x + s, p.Y + n.Y * o, z + p.X + n.X * o); }).ToArray();
        var loops = new[] { L(0, -w / 2), L(.005f, -w / 2), L(.005f, w / 2), L(0, w / 2), L(0, -w / 2) }; return Strip(loops, Rb).Map(p => p, true);
    }
    public static Mesh Show() { var m = Rack(); for (int i = 0; i < 2; i++) { int j = i; m.Add(Drum().Map(p => p + At(j))); } m.Add(Drum().Map(p => p + new V(.62f, -.315f, .1f))); return m; }
}
