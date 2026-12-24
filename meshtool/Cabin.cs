using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging;
using V = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;
using C = Bake.C;
using static Kit;

// What makes the cockpit live: the warning strip under the screens, a magnetic compass, lit push buttons and small lamps, a desk lamp, map pocket and door handles.
// The solid parts are ordinary palette meshes; everything that glows takes its picture from one sheet, BT_Lamps.png (1024 x 512).
static class Cabin
{
    static readonly int Gm = K(C.Gunmetal), Dk = K(C.Dark), Rb = K(C.Rubber), St = K(C.Steel), Wh = K(C.White), Cb = K(C.Cabin), Se = K(C.Seat), Rd = K(C.Red);
    public static readonly V Compass = new(.17f, .712f, 2.255f); public const float Turn = 161.6f; // where the compass hangs and which way its window looks: at the pilot
    public static readonly (string text, Color colour)[] Captions = { ("ENG 1", Hot), ("ENG 2", Hot), ("ROTOR\nRPM", Hot), ("TAIL\nFAN", Hot), ("FUEL\nLOW", Amber), ("MISSILE", Hot), ("FLOATS", Go), ("WHISPER", Go), ("GUN\nLOW", Amber), ("FLARE\nLOW", Amber), ("LOW\nALT", Amber), ("NAV\nLTS", Go), ("FIRE", Hot), ("TGT\nSEL", Go) };
    static Color Hot0 => Hot;
    static Color Hot => Color.FromArgb(255, 60, 40); static Color Amber => Color.FromArgb(255, 170, 30); static Color Go => Color.FromArgb(70, 235, 110);
    static readonly string[] Buttons = { "BATT", "GEN 1", "GEN 2", "PUMP 1", "PUMP 2", "HYD", "PITOT", "IFF", "TAPE" };
    // the bays under the screens, measured with `meshtool knobs`; captions fill them in two rows, in this order of places
    static float BayX(int i) => -.1448f + .05533f * i; const float BayY = .00925f; static readonly int[] place = { 0, 1, 2, 3, 4, 5, 10, 11, 7, 8, 9, 12, 6, 13 };
    static V Dir(float azimuth) { float a = azimuth * MathF.PI / 180; return new V(MathF.Sin(a), 0, MathF.Cos(a)); }

    public static Mesh Fittings()
    {
        var m = new Mesh();
        // seven warning modules, each filling one of the seven bays modelled under the screens
        for (int i = 0; i < 7; i++) { var bay = new V(BayX(i), BayY, 2.4412f); m.Add(Box(bay, new V(.0372f, .0676f, .010f), .0012f, Gm)); m.Add(Box(bay - new V(0, 0, .0052f), new V(.0350f, .0022f, .0020f), .0005f, Dk)); }
        // compass: bracket on the windscreen beam, two cups with the card between them, a white line to read it against
        var c = Compass; m.Add(Box(c + new V(0, .044f, .018f), new V(.022f, .034f, .012f), .002f, Gm)); m.Add(Lathe(c + new V(0, .013f, 0), V.UnitY, 28, Dk, (0, .0335f), (.006f, .0345f), (.012f, .031f), (.017f, .018f))); m.Add(Lathe(c - new V(0, .013f, 0), -V.UnitY, 28, Dk, (0, .0335f), (.006f, .0345f), (.013f, .029f), (.018f, .012f)));
        var d = Dir(Turn); m.Add(Pipe(.0009f, 6, Wh, c + d * .0325f + new V(0, -.013f, 0), c + d * .0325f + new V(0, .013f, 0))); foreach (float s in new[] { 95f, -95f }) { var e = Dir(Turn + s) * .032f; m.Add(Pipe(.0022f, 6, Dk, c + e - new V(0, .013f, 0), c + e + new V(0, .013f, 0))); }
        // desk lamp on a bent neck over the side console
        var foot = new V(-.40f, -.10f, 2.03f); m.Add(Lathe(foot, V.UnitY, 20, Dk, (0, .022f), (.010f, .020f), (.013f, .008f))); m.Add(Pipe(.0045f, 8, Rb, foot + new V(0, .01f, 0), foot + new V(0, .13f, 0), foot + new V(.03f, .185f, 0), foot + new V(.075f, .175f, 0))); m.Add(Lathe(foot + new V(.068f, .185f, 0), V.Normalize(new V(.45f, -1, 0)), 18, Dk, (0, .008f), (.012f, .012f), (.040f, .024f), (.041f, .021f), (.014f, .008f)));
        // map pocket on the right wall with two folded sheets
        var w = new V(.728f, -.20f, 1.80f); m.Add(Box(w, new V(.018f, .17f, .25f), .004f, Se, 0, 0, .15f)); m.Add(Box(w + new V(.006f, .075f, -.02f), new V(.004f, .13f, .19f), .001f, Wh, 0, 0, .15f)); m.Add(Box(w + new V(-.001f, .060f, .03f), new V(.004f, .12f, .15f), .001f, Cb, 0, 0, .15f)); foreach (float z in new[] { -.08f, .08f }) m.Add(Box(w + new V(-.010f, .02f, z), new V(.004f, .09f, .018f), .001f, K(C.Belt), 0, 0, .15f));
        m.Add(Extras()); m.Add(PedalMount()); return m;
    }
    public static Mesh Handle(float k) => Pipe(.008f, 10, Rb, new V(k * .700f, .49f, 2.045f), new V(k * .640f, .485f, 2.050f), new V(k * .672f, .365f, 2.095f), new V(k * .730f, .36f, 2.095f));

    // Hanging rudder pedals over the ones carved in the wall. Pivot is the bar they swing on.
    public static readonly V PedalBar = new(.35f, -.222f, 2.555f), Hook = new(.50f, .585f, .722f);
    public static Mesh Pedal(float x)
    {
        var top = new V(x, PedalBar.Y, PedalBar.Z); var n = V.Normalize(new V(0, .45f, -.89f)); var down = V.Normalize(new V(0, -.89f, -.45f)); var c = top + down * .148f + n * .006f; var m = new Mesh();
        V At(float across, float along, float out_) => c + new V(across, 0, 0) + down * along + n * out_;
        m.Add(Pipe(.007f, 10, St, top, top + down * .05f - n * .012f, c - n * .012f)); m.Add(Lathe(top - new V(.02f, 0, 0), V.UnitX, 16, Gm, (0, .008f), (.002f, .014f), (.038f, .014f), (.040f, .008f)));
        // a plate with its edge turned up and five rubber ribs
        foreach (float a in new[] { -.056f, .056f }) m.Add(Pipe(.0045f, 8, Gm, At(a, -.07f, 0), At(a, .07f, 0))); foreach (float a in new[] { -.07f, .07f }) m.Add(Pipe(.0045f, 8, Gm, At(-.056f, a, 0), At(.056f, a, 0)));
        m.Add(Pipe(.0035f, 8, Dk, At(0, -.07f, -.003f), At(0, .07f, -.003f))); for (int i = 0; i < 5; i++) m.Add(Pipe(.0065f, 8, Rb, At(-.054f, -.048f + .024f * i, .003f), At(.054f, -.048f + .024f * i, .003f)));
        return m;
    }
    public static Mesh PedalMount()
    {
        var b = PedalBar; var m = Pipe(.006f, 10, St, b - new V(.235f, 0, 0), b + new V(.235f, 0, 0)); foreach (float x in new[] { -.235f, 0, .235f }) m.Add(Box(b + new V(x, .012f, .026f), new V(.014f, .036f, .070f), .003f, Gm)); return m;
    }
    // A spare headset on a hook behind the pilot: band, two cups, boom microphone and a coiled lead. It swings.
    public static Mesh Headset()
    {
        var h = Hook; var m = new Mesh(); var band = Enumerable.Range(0, 15).Select(i => { float a = MathF.PI * i / 14; return h + new V(MathF.Cos(a) * .078f, -.078f + MathF.Sin(a) * .073f, 0); }).ToArray();
        m.Add(Pipe(.0045f, 8, St, band)); m.Add(Pipe(.0095f, 8, Dk, band.Skip(4).Take(7).ToArray()));
        foreach (float s in new[] { -1f, 1f }) { var c = h + new V(s * .078f, -.115f, 0); m.Add(Pipe(.004f, 6, St, h + new V(s * .078f, -.078f, 0), c)); m.Add(Lathe(c - new V(s * .022f, 0, 0), new V(s, 0, 0), 22, Rb, (0, .018f), (.002f, .031f), (.012f, .034f), (.014f, .032f))); m.Add(Lathe(c - new V(s * .008f, 0, 0), new V(s, 0, 0), 22, K(C.Seat), (0, .032f), (.014f, .031f), (.024f, .024f), (.027f, .010f))); }
        var jaw = h + new V(-.090f, -.125f, 0); m.Add(Pipe(.0022f, 6, St, jaw, jaw + new V(.005f, -.045f, .012f), jaw + new V(.045f, -.080f, .020f))); m.Add(Lathe(jaw + new V(.040f, -.080f, .020f), V.UnitX, 10, Rb, (0, .004f), (.004f, .008f), (.016f, .008f), (.020f, .004f)));
        var coil = Enumerable.Range(0, 97).Select(i => { float a = i * MathF.PI / 4; return h + new V(.090f + MathF.Cos(a) * .0065f, -.148f - .0013f * i, MathF.Sin(a) * .0065f); }).ToArray(); m.Add(Pipe(.0020f, 5, Rb, coil)); return m;
    }
    // The missile clock: a round instrument on the right shoulder of the hood. Twelve red lamps round a small helicopter, the top one is straight ahead.
    public static readonly V Clock = new(.172f, .357f, 2.405f), ClockFace = V.Normalize(new V(-.10f, .16f, -1f)); const float ClockR = .0275f;
    static (V r, V u) ClockAxes() { var r = V.Normalize(V.Cross(V.UnitY, -ClockFace)); return (r, V.Cross(-ClockFace, r)); }
    public static Mesh ClockCase()
    {
        var (r, u) = ClockAxes(); var n = ClockFace; var c = Clock; var m = Lathe(c - n * .034f, n, 32, Gm, (0, .016f), (.002f, .024f), (.008f, .0335f), (.033f, .0355f), (.038f, .0355f), (.040f, .0340f), (.0385f, .0325f), (.034f, .0320f), (.033f, 0)); m.Add(Lathe(c, n, 32, Dk, (0, .0319f), (.0008f, .0319f), (.0008f, 0)));
        V P(float a, float b, float h) => c + r * a + u * b + n * (.0014f + h);
        void Bar(float a0, float b0, float a1, float b1, float w) { var p = P(a0, b0, 0); var q = P(a1, b1, 0); var d = V.Normalize(q - p); var s = V.Cross(n, d) * w / 2; int k = m.P.Count; m.P.AddRange(new[] { p - s, p + s, q + s, q - s }); var f = V.Dot(V.Cross(s, d), n) > 0 ? new[] { k, k + 1, k + 2, k, k + 2, k + 3 } : new[] { k, k + 2, k + 1, k, k + 3, k + 2 }; m.T.AddRange(f); m.M.Add(Wh); m.M.Add(Wh); }
        Bar(0, -.012f, 0, .010f, .0026f); Bar(-.009f, .003f, .009f, .003f, .0012f); Bar(-.0064f, .0094f, .0064f, -.0034f, .0010f); Bar(-.004f, -.0105f, .004f, -.0105f, .0014f); // the little helicopter
        for (int i = 0; i < 12; i++) if (i % 3 == 0) { float a = i * MathF.PI / 6, x = MathF.Sin(a), y = MathF.Cos(a); Bar(x * .0185f, y * .0185f, x * .0215f, y * .0215f, .0014f); }
        foreach (float a in new[] { .785f, 2.356f, 3.927f, 5.498f }) m.Add(Lathe(c + (r * MathF.Cos(a) + u * MathF.Sin(a)) * .0342f + n * .004f, n, 8, St, (0, .0020f), (.0016f, .0016f), (.0016f, 0)));
        m.Add(Box(new V(c.X, .322f, c.Z + .020f), new V(.026f, .026f, .020f), .003f, Gm)); m.Add(Box(new V(c.X, .3135f, c.Z + .020f), new V(.046f, .006f, .034f), .0015f, Gm)); m.Add(Pipe(.0028f, 6, Rb, c - n * .032f, c - n * .046f + new V(0, -.006f, 0), new V(c.X + .010f, .322f, c.Z + .056f), new V(c.X + .012f, .306f, c.Z + .062f)));
        return m;
    }
    static Mesh Extras()
    {
        var h = Hook; var m = Lathe(new V(h.X, h.Y + .006f, .663f), V.UnitZ, 16, Gm, (0, .016f), (.004f, .016f)); m.Add(Pipe(.0035f, 8, St, new V(h.X, h.Y - .006f, .665f), new V(h.X, h.Y - .006f, h.Z), new V(h.X, h.Y + .010f, h.Z + .014f)));
        // clipboard with a sheet and a pencil on the bare desk behind the first aid box
        var b = new V(-.525f, -.094f, 1.845f); m.Add(Box(b, new V(.180f, .004f, .120f), .001f, K(C.Burnt))); m.Add(Box(b + new V(-.008f, .003f, 0), new V(.150f, .0015f, .106f), .0004f, Wh)); m.Add(Box(b + new V(.074f, .006f, 0), new V(.018f, .008f, .055f), .002f, St)); m.Add(Pipe(.0032f, 6, Rd, b + new V(-.06f, .0072f, -.030f), b + new V(.030f, .0072f, .022f)));
        // first aid box strapped to the bare top of the left console
        var a = new V(-.545f, -.098f, 2.035f); m.Add(Box(a + new V(0, .030f, 0), new V(.165f, .058f, .115f), .006f, Rd)); m.Add(Box(a + new V(0, .0595f, 0), new V(.052f, .002f, .016f), .0005f, Wh)); m.Add(Box(a + new V(0, .0597f, 0), new V(.016f, .002f, .052f), .0005f, Wh));
        foreach (float x in new[] { -.056f, .056f }) { m.Add(Box(a + new V(x, .0302f, 0), new V(.018f, .0620f, .1190f), .0015f, K(C.Belt))); m.Add(Box(a + new V(x, .0625f, .012f), new V(.024f, .004f, .020f), .001f, St)); }
        // torch in two spring clips on the right wall, ahead of the map pocket
        var t = new V(.708f, -.225f, 1.965f); m.Add(Lathe(t, V.UnitZ, 16, Dk, (0, .011f), (.003f, .013f), (.100f, .013f), (.112f, .019f), (.138f, .020f), (.140f, .018f), (.136f, .016f))); m.Add(Lathe(t + new V(0, 0, .134f), V.UnitZ, 16, Wh, (0, .015f), (.002f, .015f)));
        for (int i = 0; i < 5; i++) m.Add(Lathe(t + new V(0, 0, .030f + .012f * i), V.UnitZ, 16, Rb, (0, .0130f), (.002f, .0142f), (.005f, .0142f), (.007f, .0130f))); m.Add(Box(t + new V(-.012f, .004f, .092f), new V(.006f, .008f, .014f), .001f, Rd));
        foreach (float z in new[] { .020f, .102f }) { m.Add(Box(t + new V(.018f, 0, z), new V(.018f, .034f, .012f), .002f, Gm)); foreach (float y in new[] { -.0155f, .0155f }) m.Add(Box(t + new V(.002f, y, z), new V(.030f, .003f, .010f), .001f, St)); }
        return m;
    }

    // ---- glowing parts, each corner knows its place on the sheet
    static void Quad(Mesh m, List<V2> uv, V c, V n, V up, float w, float h, float x0, float y0, float x1, float y1)
    {
        n = V.Normalize(n); var r = V.Normalize(V.Cross(up, -n)); var u = V.Cross(-n, r); int b = m.P.Count; m.P.AddRange(new[] { c - r * w / 2 - u * h / 2, c - r * w / 2 + u * h / 2, c + r * w / 2 + u * h / 2, c + r * w / 2 - u * h / 2 });
        m.T.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 }); m.M.Add(0); m.M.Add(0); foreach (var (x, y) in new[] { (x0, y1), (x0, y0), (x1, y0), (x1, y1) }) uv.Add(new V2(x / 1024, 1 - y / 1024));
    }
    static void Dot(Mesh m, List<V2> uv, V c, V n, float size, int swatch) { float x = 32 * swatch + 16; Quad(m, uv, c + V.Normalize(n) * .0015f, n, MathF.Abs(n.Y) > .9f ? V.UnitZ : V.UnitY, size, size, x - 2, 270, x + 2, 274); }
    // the light switch plate left of the pilot had two small steps in its right edge: they read as a torn edge, so the edge is drawn straight
    public static V Trim(V p)
    {
        var n = V.Normalize(new V(.2204f, 0, -.9754f)); var r = V.Normalize(V.Cross(V.UnitY, -n)); var d = p - new V(-.32f, .108f, 2.42f); float x = (V.Dot(d, r) + .14f) * 2000, y = (.13f - d.Y) * 2000, h = V.Dot(d, n) * 1000;
        if (y < 14 || y > 125 || MathF.Abs(h) > 10) return p; float to = MathF.Abs(x - 412) < 1 ? 418 : MathF.Abs(x - 416) < 1 ? 422 : MathF.Abs(x - 420) < 1 ? 426 : x; return p + r * ((to - x) / 2000);
    }
    // Surveillance station 1: its right wall stood between the pilot's seat and the fourth small screen, the jacks and the cassettes. It stands six centimetres further out, with the two screws beside it.
    public static V Widen(V p)
    {
        if (p.X < -.75f || p.X > -.385f || p.Y < -.125f || p.Y > .36f || p.Z < 1.185f || p.Z > 1.215f) return p; bool screw = p.X > -.47f && p.X < -.42f && (MathF.Abs(p.Y - .141f) < .0055f || MathF.Abs(p.Y + .0465f) < .0055f);
        return screw ? p + new V(0, 0, .034f) : p.Z > 1.1896f ? p + new V(0, 0, .060f) : p;
    }
    // The collective came as one lump and swung with its housing. The lever is what reaches above the housing; it turns about its foot in the slot. As modelled it lies 42 degrees forward: at the bottom of its travel it now leans 28.
    public static readonly V Lever = new(-.0014f, -.4465f, 1.805f);
    public static (Mesh lever, Mesh housing) Collective(Mesh m)
    {
        bool Up(int t) => MathF.Max(m.P[m.T[3 * t]].Y, MathF.Max(m.P[m.T[3 * t + 1]].Y, m.P[m.T[3 * t + 2]].Y)) > -.3735f; const float a = 14 * MathF.PI / 180; float c = MathF.Cos(a), s = MathF.Sin(a);
        var lever = m.Where(Up).Map(p => { float y = p.Y - Lever.Y, z = p.Z - Lever.Z; return new V(p.X, Lever.Y + y * c + z * s, Lever.Z + z * c - y * s); }); var housing = m.Where(t => !Up(t)); housing.Add(Box(new V(Lever.X, -.4470f, 1.822f), new V(.0285f, .002f, .130f), .0003f, 0)); return (lever, housing);
    }
    public static Mesh Desk(Dictionary<string, Mesh> g) { var m = new Mesh(); foreach (var n in new[] { "fuselage", "canopy", "inst_panel", "roof", "back_panel" }) m.Add(g[n], 0); return m; }
    public static IEnumerable<(string, V, Mesh, List<V2>)> Lit(Bvh desk)
    {
        { var (r, u) = ClockAxes(); for (int i = 0; i < 12; i++) { var m = new Mesh(); var uv = new List<V2>(); float a = i * MathF.PI / 6; var way = r * MathF.Sin(a) + u * MathF.Cos(a); var at = Clock + way * ClockR + ClockFace * .0018f; Quad(m, uv, at, ClockFace, way, .0088f, .0062f, 78, 270, 82, 274); yield return ("clock" + (i + 1), at, m, uv); } }
        for (int i = 0; i < Captions.Length; i++) { var m = new Mesh(); var uv = new List<V2>(); var at = new V(BayX(place[i] % 7), BayY + (place[i] < 7 ? .0170f : -.0170f), 2.4354f); int tx = 146 * (i % 7), ty = 512 + 128 * (i / 7); Quad(m, uv, at, -V.UnitZ, V.UnitY, .0345f, .0300f, tx + 2, ty + 2, tx + 144, ty + 124); yield return ("caption" + (i + 1), at, m, uv); }
        {
            // the card: heading a stands at a + 180 degrees, so the heading flown faces the pilot's side
            var m = new Mesh(); var uv = new List<V2>(); const int n = 72; for (int i = 0; i <= n; i++) { float a = 360f * i / n; var p = Compass + Dir(a + 180) * .0305f; m.P.Add(p - new V(0, .0125f, 0)); m.P.Add(p + new V(0, .0125f, 0)); uv.Add(new V2(1 - (float)i / n, 1 - 159 / 1024f)); uv.Add(new V2(1 - (float)i / n, 1 - 97 / 1024f)); }
            for (int i = 0; i < n; i++) { int b = 2 * i; m.T.AddRange(new[] { b, b + 1, b + 3, b, b + 3, b + 2 }); m.M.Add(0); m.M.Add(0); } if (V.Dot(m.N(0), m.C(0) - Compass) < 0) m = m.Map(p => p, true); yield return ("compasscard", Compass, m, uv);
        }
        {
            // every light sits on the button, window or switch modelled for it: places measured with `meshtool knobs`, height found by touching the panel there
            var m = new Mesh(); var uv = new List<V2>();
            (V o, V n, V r, V u) Frame(V o, V n, V up) { n = V.Normalize(n); var r = V.Normalize(V.Cross(up, -n)); return (o, n, r, V.Cross(-n, r)); }
            V Touch((V o, V n, V r, V u) f, float a, float b, float lift) { var p = f.o + f.r * a + f.u * b; float up = MathF.Abs(f.n.Y) > .99f || f.n.Z > .99f ? .10f : .045f; /* the overhead panel lies 8 cm above its frame, and the knobs on the rear wall stand 5 cm out of theirs: a shorter reach missed them and left their lights in the air */ float t = desk.Hit(p + f.n * up, -f.n, .22f, false, out int tri); if (tri < 0) throw new Exception($"no panel under the light at {p:f3}"); return p + f.n * (up - t + lift); }
            var con = Frame(new V(0, -.1010f, 2.3752f), new V(0, .56f, -.83f), new V(0, .83f, .56f)); // the centre console: nine windows, twelve by three small buttons
            for (int i = 0; i < 9; i++) { float a = new[] { -.0568f, .0002f, .0573f }[i % 3], b = new[] { -.0330f, -.1160f, -.1914f }[i / 3]; bool low = i > 5; Quad(m, uv, Touch(con, a, b, .0006f), con.n, con.u, low ? .0405f : .0425f, .0245f, 113 * i + 1, 162, 113 * i + 112, 226); }
            for (int i = 0; i < 12; i++) for (int j = 0; j < 3; j++) if ((i * 7 + j * 5) % 4 != 0) { int w = 32 * ((i * 5 + j * 3) % 7 == 0 ? 1 : (i + j) % 9 == 0 ? 2 : 0) + 16; Quad(m, uv, Touch(con, -.0723f + .01282f * i, .0484f - .0125f * j, .0005f), con.n, con.u, .0050f, .0056f, w - 2, 270, w + 2, 274); }
            // four small tubes over the big side monitor: the picture follows the curved glass
            var rep = Frame(new V(-.4925f, .287f, .98f), new V(.97f, .23f, .01f), V.UnitY);
            for (int i = 0; i < 4; i++)
            {
                const int nx = 12, ny = 10; int from = m.P.Count; float a0 = -.1567f + .10375f * i, b0 = -.0091f - .00025f * i; V2 At(int x, int y) { float u = 2f * x / nx - 1, v = 2f * y / ny - 1; return new(.0403f * u * MathF.Sqrt(1 - .02f * v * v), .0311f * v * MathF.Sqrt(1 - .02f * u * u)) /* out to the frame */; }
                for (int y = 0; y <= ny; y++) for (int x = 0; x <= nx; x++) { var q = At(x, y); m.P.Add(Touch(rep, a0 + q.X, b0 + q.Y, .0007f)); uv.Add(new V2((200 * i + 2 + 196f * x / nx) / 1024, 1 - (478 - 156f * y / ny) / 1024)); }
                for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++) { int a = from + y * (nx + 1) + x, b = a + nx + 1; m.T.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 }); m.M.Add(0); m.M.Add(0); }
            }
            // a pin of light above each of the twelve switches on the side console
            var sid = Frame(new V(-.30f, -.10f, 2.05f), new V(.57f, .82f, 0), V.UnitZ); var at = new[] { (694, 545), (844, 545), (991, 358), (991, 607), (694, 744), (844, 744), (993, 744), (844, 952), (993, 952), (694, 1159), (844, 1159), (993, 1159) };
            for (int i = 0; i < at.Length; i++) { int w = 32 * (i % 5 == 2 ? 1 : 0) + 16; Quad(m, uv, Touch(sid, -.16f + at[i].Item1 / 4000f, .2f - (at[i].Item2 - 45) / 4000f, .0006f), sid.n, sid.u, .0046f, .0046f, w - 2, 270, w + 2, 274); }
            // 2.1.0: the overhead panel and the breaker panel on the rear wall, on their own modelled windows, lamps and switches
            var top = Frame(new V(0, .70f, 1.60f), -V.UnitY, V.UnitZ); var wall = Frame(new V(0, .25f, .70f), V.UnitZ, V.UnitY);
            void Tile(int t, V at, V n, V up, float w, float h) { int x = 64 * (t % 16), y = 768 + 40 * (t / 16); Quad(m, uv, at, n, up, w, h, x + 1, y + 1, x + 63, y + 39); }
            V Sloped((V o, V n, V r, V u) f, float a, float b, float lift, out V n, out V up) { var c = Touch(f, a, b, 0); var d = Touch(f, a, b + .004f, 0) - Touch(f, a, b - .004f, 0); up = V.Normalize(d); n = V.Normalize(V.Cross(f.r, up)); if (V.Dot(n, f.n) < 0) n = -n; up = -up; return c + n * lift; } // lettering faces a pilot with the head tilted back
            // these belong to the roof, which is a section of its own: hung on the cabin they stayed behind in the air as soon as the roof moved
            var cabin = m; var cabinUv = uv; m = new Mesh(); uv = new List<V2>();
            for (int j = 0; j < 3; j++) for (int i = 0; i < 9; i++) { var c = Sloped(top, -.1435f + .0389f * i, new[] { -.4225f, -.4645f, -.5060f }[j], .0006f, out var n, out var up); Tile(9 * j + i, c, n, up, .0225f, .0160f); }
            for (int i = 0; i < 4; i++) { var c = Sloped(top, -.2025f, new[] { -.4195f, -.4515f, -.4830f, -.5145f }[i], .0006f, out var n, out var up); int w = 32 * (i == 2 ? 1 : 0) + 16; Quad(m, uv, c, n, up, .0070f, .0070f, w - 2, 270, w + 2, 274); }
            for (int i = 0; i < 2; i++) { var c = Sloped(top, .0125f + .0705f * i, -.2405f, .0006f, out var n, out var up); Quad(m, uv, c, n, up, .0640f, .0370f, 160 * i + 2, 930, 160 * i + 158, 1022); }
            { var c = Sloped(top, -.0863f, -.2253f, .0006f, out var n, out var up); Quad(m, uv, c, n, up, .0690f, .0850f, 322, 930, 398, 1022); }
            yield return ("rooflamps", new V(0, .7f, 1.4f), m, uv); m = cabin; uv = cabinUv;
            for (int j = 0; j < 3; j++) for (int i = 0; i < 7; i++) Tile(27 + 7 * j + i, Touch(wall, -.0955f + .02526f * i, new[] { .1033f, .0810f, .0578f }[j], .0005f), wall.n, wall.u, .0205f, .0135f);
            for (int i = 0; i < 3; i++) { int w = 32 * new[] { 0, 1, 2 }[i] + 16; Quad(m, uv, Touch(wall, .1915f + .0373f * i, -.1980f, .0010f), wall.n, wall.u, .0110f, .0110f, w - 2, 270, w + 2, 274); }
            yield return ("panellamps", new V(0, 0, 2.2f), m, uv);
        }
    }

    public static void Sheet(string path)
    {
        using var b = new Bitmap(1024, 1024, PixelFormat.Format32bppArgb); using (var g = Graphics.FromImage(b))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; g.Clear(Color.Black); using var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            void Text(string s, float size, Color c, RectangleF r, float stretch = 1) { using var f = new Font("Arial", size, FontStyle.Bold, GraphicsUnit.Pixel); using var br = new SolidBrush(c); var was = g.Save(); g.TranslateTransform(r.X + r.Width / 2, r.Y + r.Height / 2); g.ScaleTransform(stretch, 1); g.DrawString(s, f, br, 0, 0, mid); g.Restore(was); }
            for (int i = 0; i < Captions.Length; i++) { var r = new RectangleF(146 * (i % 7), 512 + 128 * (i / 7), 146, 126); using var br = new SolidBrush(Captions[i].colour); g.FillRectangle(br, r); Text(Captions[i].text, Captions[i].text.Contains('\n') ? Captions[i].text.Split('\n').Max(q => q.Length) > 4 ? 35 : 42 : Captions[i].text.Length > 5 ? 28 : 40, Color.FromArgb(12, 8, 6), r); }
            for (int a = 0; a < 360; a += 10) { float x = 1024f * a / 360; using var p = new Pen(Color.White, a % 30 == 0 ? 5 : 3); foreach (float o in new[] { 0f, 1024f }) g.DrawLine(p, x + o, 160, x + o, a % 30 == 0 ? 146 : 151); }
            foreach (var (a, s) in new[] { (0, "N"), (30, "3"), (60, "6"), (90, "E"), (120, "12"), (150, "15"), (180, "S"), (210, "21"), (240, "24"), (270, "W"), (300, "30"), (330, "33") }) foreach (float o in new[] { 0f, 1024f }) Text(s, 42, Color.White, new RectangleF(1024f * (360 - a) / 360 - 60 + (o == 0 ? 0 : -1024), 98, 120, 52), 1.55f);
            for (int i = 0; i < 9; i++) { var r = new RectangleF(113 * i, 160, 113, 67); bool off = i is 6 or 8; using var br = new SolidBrush(off ? Color.FromArgb(40, 30, 12) : Color.FromArgb(34, 120, 62)); g.FillRectangle(br, r); Text(Buttons[i], 26, off ? Color.FromArgb(230, 160, 60) : Color.FromArgb(200, 255, 210), r); }
            foreach (var (i, c) in new[] { (0, Go), (1, Amber), (2, Hot0), (3, Color.White) }) { using var br = new SolidBrush(c); g.FillRectangle(br, 32 * i, 256, 32, 32); }
            var line = Color.FromArgb(60, 220, 100); using var pen = new Pen(line, 2.5f); using var fat = new SolidBrush(line);
            for (int i = 0; i < 4; i++) { using var back = new SolidBrush(Color.FromArgb(4, 18, 9)); g.FillRectangle(back, 200 * i, 320, 200, 160); } g.TranslateTransform(0, 14);
            Text("TAPE  00:41", 24, line, new RectangleF(0, 326, 200, 30)); g.DrawRectangle(pen, 20, 366, 160, 18); g.FillRectangle(fat, 22, 368, 66, 14); Text("REC", 26, Color.FromArgb(255, 90, 60), new RectangleF(0, 396, 200, 40));
            Text("UHF 243.0", 24, line, new RectangleF(200, 328, 200, 30)); Text("VHF 121.5", 24, line, new RectangleF(200, 366, 200, 30)); Text("GUARD", 24, Color.FromArgb(255, 170, 30), new RectangleF(200, 404, 200, 30));
            for (int k = 0; k < 14; k++) { float h = 12 + 60 * MathF.Abs(MathF.Sin(k * 1.7f)) * (1 - k / 22f); g.FillRectangle(fat, 412 + k * 13, 436 - h, 8, h); } Text("AUDIO", 20, line, new RectangleF(400, 326, 200, 26));
            var wave = Enumerable.Range(0, 60).Select(k => new PointF(612 + k * 3f, 390 + 34 * MathF.Sin(k * .42f) * MathF.Exp(-MathF.Pow((k - 30) / 16f, 2)))).ToArray(); g.DrawLines(pen, wave); Text("28 V   400 HZ", 20, line, new RectangleF(600, 326, 200, 26));
        }
        using (var g = Graphics.FromImage(b))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; using var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            void Write(string s, float size, Color c, RectangleF r) { using var f = new Font("Arial", size, FontStyle.Bold, GraphicsUnit.Pixel); using var br = new SolidBrush(c); g.DrawString(s, f, br, r, mid); }
            // small legends: + green, ! amber, - switched off
            var legends = ("+BUS A|+BUS B|+INV 1|+INV 2|+BATT|-EXT|+RECT|-APU|+ESS|+F PMP 1|+F PMP 2|-X FEED|+OIL 1|+OIL 2|+HYD A|+HYD B|-ICE|+PITOT|-WIPER|+VENT|-HEAT|-DEFOG|+ICS|+UHF|+VHF|+IFF|!REC|" +
                "+CAM|+FLIR|+VTR|+MIC L|+MIC R|+AMP|+FILT|+GUN|+TURR|+HMS|+FCC|+STA 1|+STA 2|+STA 3|+STA 4|+TAPE|!DATA|+LINK|-TEST|-SPARE|+LAMPS|+UTIL").Split('|');
            for (int i = 0; i < legends.Length; i++) { var r = new RectangleF(64 * (i % 16), 768 + 40 * (i / 16), 64, 40); char k = legends[i][0]; using var br = new SolidBrush(k == '+' ? Color.FromArgb(26, 92, 48) : k == '!' ? Color.FromArgb(150, 92, 14) : Color.FromArgb(9, 10, 10)); g.FillRectangle(br, r); Write(legends[i][1..], legends[i].Length > 6 ? 12.5f : legends[i].Length > 5 ? 14.5f : 17, k == '+' ? Color.FromArgb(190, 250, 200) : k == '!' ? Color.FromArgb(255, 226, 160) : Color.FromArgb(70, 74, 72), r); }
            // two meters and a tall readout in the overhead
            var line = Color.FromArgb(60, 220, 100); using var pen = new Pen(line, 2.5f); using var dim = new Pen(Color.FromArgb(40, 140, 66), 2);
            for (int i = 0; i < 2; i++) { using var back = new SolidBrush(Color.FromArgb(4, 18, 9)); g.FillRectangle(back, 160 * i, 928, 160, 96); var c = new PointF(160 * i + 80, 1012); for (int k = 0; k <= 10; k++) { float a = MathF.PI * (1.15f + .7f * k / 10); g.DrawLine(k % 5 == 0 ? pen : dim, c.X + 66 * MathF.Cos(a), c.Y + 66 * MathF.Sin(a), c.X + 54 * MathF.Cos(a), c.Y + 54 * MathF.Sin(a)); } float n = MathF.PI * (i == 0 ? 1.56f : 1.44f); g.DrawLine(pen, c.X, c.Y - 8, c.X + 58 * MathF.Cos(n), c.Y + 58 * MathF.Sin(n)); Write(i == 0 ? "VOLTS" : "AMPS", 15, line, new RectangleF(160 * i, 984, 160, 20)); }
            using (var back = new SolidBrush(Color.FromArgb(4, 18, 9))) g.FillRectangle(back, 320, 928, 80, 96); var rows = new[] { "BUS  28.1", "INV   400", "HYD   3.0", "CAB   21C" }; for (int i = 0; i < 4; i++) Write(rows[i], 13, i == 3 ? Color.FromArgb(255, 170, 30) : line, new RectangleF(318, 934 + 22 * i, 84, 20));
        }
        b.Save(path, ImageFormat.Png);
    }
}
