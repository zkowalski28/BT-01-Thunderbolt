using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.Drawing.Text;
using V = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;

// What a used cockpit collects: seat belts, cable runs, a first aid box, plates and stencils. Everything is laid onto the model by looking for the surface.
static partial class Interior
{
    const int Web = 30; // belt webbing, a finish only this file uses
    public class Decal { public V o, r, u, n; public float w, h; public byte[] px; public int W, H; public bool stencil; }
    static readonly List<Decal> decals = new(); static Bvh bare; static Mesh bareMesh;

    static bool Find(V eye, V to, out V p, out V n) { var d = V.Normalize(to - eye); float t = bare.Hit(eye, d, 6, false, out int q); p = eye + d * t; n = V.UnitY; if (q < 0) return false; n = V.Normalize(bareMesh.N(q)); if (V.Dot(n, d) > 0) n = -n; return true; }
    // a flat strap that lies on whatever is below its path as seen from "eye"
    static Mesh Strap(V eye, float width, float lift, params V[] path)
    {
        var at = new List<V>(); for (int i = 0; i + 1 < path.Length; i++) { int n = Math.Max(2, (int)(V.Distance(path[i], path[i + 1]) / .012f)); for (int k = i == 0 ? 0 : 1; k <= n; k++) at.Add(V.Lerp(path[i], path[i + 1], k / (float)n)); }
        var c = new List<(V p, V n)>(); foreach (var q in at) if (Find(eye, q, out var p, out var n)) c.Add((p, n)); if (c.Count < 4) { Console.WriteLine("  strap without a surface"); return new Mesh(); }
        var P = c.Select(x => x.p).ToArray(); var N = c.Select(x => x.n).ToArray(); int m = P.Length;
        for (int pass = 0; pass < 6; pass++) { var a = (V[])P.Clone(); var b = (V[])N.Clone(); for (int i = 0; i < m; i++) { if (i > 0 && i < m - 1) { var avg = (a[i - 1] + a[i + 1]) / 2; float up = V.Dot(avg - a[i], b[i]); P[i] = a[i] + b[i] * MathF.Max(0, up) * .8f + (avg - a[i] - b[i] * up) * .5f; } N[i] = V.Normalize(b[Math.Max(0, i - 1)] + b[i] * 2 + b[Math.Min(m - 1, i + 1)]); } } // webbing bridges hollows, it does not follow them
        var loops = new List<V[]>(); var side = V.Zero; for (int i = 0; i < m; i++)
        {
            var d = V.Normalize(P[Math.Min(m - 1, i + 1)] - P[Math.Max(0, i - 1)]); var s = V.Normalize(V.Cross(N[i], d)); if (i > 0 && V.Dot(s, side) < 0) s = -s; side = s; float hi = lift; foreach (float k in new[] { -.5f, -.25f, 0, .25f, .5f }) { var q = P[i] + s * k * width + N[i] * .03f; float t = bare.Hit(q, -N[i], .06f, false, out int tri); if (tri >= 0) hi = MathF.Max(hi, .03f - t + lift); } hi = MathF.Min(hi, lift + .012f); var u = P[i] + N[i] * hi; var e = s * width / 2;
            loops.Add(new[] { u - e - N[i] * .0022f, u - e, u + e, u + e - N[i] * .0022f });
        }
        var o = Kit.Solid(loops, Web);
        // where a strap turns sharply its quads fold over; the upper side must still face up
        for (int t = 0; t < o.Tris; t++) { var mid = o.C(t); int near = 0; for (int i = 1; i < m; i++) if (V.DistanceSquared(P[i], mid) < V.DistanceSquared(P[near], mid)) near = i; var top = (loops[near][1] + loops[near][2]) / 2; if (V.Dot(mid - top, N[near]) > -.0010f && V.Dot(o.N(t), N[near]) < 0) (o.T[3 * t + 1], o.T[3 * t + 2]) = (o.T[3 * t + 2], o.T[3 * t + 1]); }
        o.Add(o.Map(q => q, true)); return o; // webbing has two sides: where it twists one looks at its back
    }
    static Mesh Plate3(V p, V n, V up, float w, float h, float t, int mat, float bevel = .0004f) { var r = V.Normalize(V.Cross(up, n)); var u = V.Cross(n, r); return Kit.Box(default, new V(w, h, t), bevel, mat).Map(q => p + r * q.X + u * q.Y + n * q.Z); }
    static void Harness(Mesh to, V seat, V fwd)
    {
        var side = V.Cross(V.UnitY, fwd); V L(float s, float y, float f) => seat + side * s + V.UnitY * y + fwd * f; var eye = L(0, .30f, .50f); var above = L(0, .55f, .26f); var buckle = L(0, -.36f, .24f);
        foreach (float k in new[] { -1f, 1f })
        {
            to.Add(Strap(eye, .044f, .0030f, L(k * .080f, .075f, -.02f), L(k * .066f, -.08f, .02f), L(k * .050f, -.24f, .04f), L(k * .020f, -.36f, .20f)));
            to.Add(Strap(above, .046f, .0034f, L(k * .150f, -.36f, .09f), L(k * .09f, -.36f, .18f), L(k * .016f, -.36f, .235f)));
            if (Find(eye, L(k * .062f, -.12f, .03f), out var a, out var an)) { to.Add(Plate3(a + an * .006f, an, V.UnitY, .054f, .030f, .005f, 18, .001f)); to.Add(Plate3(a + an * .0085f, an, V.UnitY, .046f, .007f, .004f, 28, .001f)); }
        }
        if (Find(above, buckle, out var b, out var bn)) { bn = V.Normalize(bn + V.UnitY); to.Add(Kit.Lathe(b + bn * .003f, bn, 28, 18, (0, .030f), (.008f, .030f), (.011f, .027f))); to.Add(Kit.Lathe(b + bn * .012f, bn, 28, 22, (0, .021f), (.005f, .021f), (.0065f, .018f))); to.Add(Plate3(b + bn * .0195f, bn, fwd, .036f, .007f, .004f, 28, .001f)); }
    }
    // cables side by side with a clamp every so often
    static Mesh Run(V eye, int count, float r, float gap, params V[] path)
    {
        var o = new Mesh(); var at = new List<(V p, V n)>(); for (int i = 0; i + 1 < path.Length; i++) { int n = Math.Max(1, (int)(V.Distance(path[i], path[i + 1]) / .05f)); for (int k = i == 0 ? 0 : 1; k <= n; k++) if (Find(eye, V.Lerp(path[i], path[i + 1], k / (float)n), out var p, out var q)) at.Add((p, q)); } if (at.Count < 3) { Console.WriteLine("  cable without a surface"); return o; }
        for (int c = 0; c < count; c++) { var pts = at.Select((x, i) => { var d = V.Normalize(at[Math.Min(at.Count - 1, i + 1)].p - at[Math.Max(0, i - 1)].p); var s = V.Normalize(V.Cross(x.n, d)); return x.p + x.n * (r + .001f) + s * ((c - (count - 1) / 2f) * gap); }).ToArray(); o.Add(Kit.Pipe(r, 7, c == 1 ? 17 : 16, pts)); }
        for (int i = 1; i < at.Count - 1; i += 3) { var d = V.Normalize(at[i + 1].p - at[i - 1].p); o.Add(Plate3(at[i].p + at[i].n * (r + .0012f), at[i].n, d, count * gap + .016f, .012f, 2 * r + .004f, 18, .0012f)); }
        return o;
    }
    static Decal Draw(V p, V n, V up, float w, float h, bool stencil, Color ground, Color ink, string text, float[] caps, Action<Graphics, float> more = null)
    {
        const float k = 6000; int W = (int)(w * k), H = (int)(h * k); using var b = new Bitmap(W, H, PixelFormat.Format32bppArgb); using (var g = Graphics.FromImage(b))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(stencil ? Color.FromArgb(0, ink) : ground); if (!stencil) { using var pen = new Pen(ink, 4); g.DrawRectangle(pen, 9, 9, W - 19, H - 19); } more?.Invoke(g, k / 1000);
            var lines = text.Split('\n'); float all = 0; for (int i = 0; i < lines.Length; i++) all += caps[Math.Min(i, caps.Length - 1)] * (i > 0 ? 1.6f : 1); float y = (h * 1000 - all) / 2; for (int i = 0; i < lines.Length; i++) { float cap = caps[Math.Min(i, caps.Length - 1)]; if (i > 0) y += .6f * cap; using var path = new GraphicsPath(); using var f = new FontFamily("Bahnschrift SemiBold Condensed"); path.AddString(lines[i] == "" ? " " : lines[i], f, 0, 100, PointF.Empty, StringFormat.GenericTypographic); using var hh = new GraphicsPath(); hh.AddString("H", f, 0, 100, PointF.Empty, StringFormat.GenericTypographic); var hb = hh.GetBounds(); var tb = path.GetBounds(); float s = cap * k / 1000 / hb.Height; s = MathF.Min(s, (W - 40) / MathF.Max(1, tb.Width)); using var mx = new Matrix(); mx.Translate(W / 2f, y * k / 1000); mx.Scale(s, s); mx.Translate(-tb.X - tb.Width / 2, -hb.Y); path.Transform(mx); using var br = new SolidBrush(ink); g.FillPath(br, path); y += cap; }
        }
        var r = V.Normalize(V.Cross(n, up)); var u = V.Cross(r, n); var d = new Decal { o = p, r = r, u = u, n = n, w = w, h = h, W = W, H = H, px = new byte[W * H * 4], stencil = stencil }; var l = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); System.Runtime.InteropServices.Marshal.Copy(l.Scan0, d.px, 0, d.px.Length); b.UnlockBits(l); decals.Add(d); return d;
    }
    static void Sign(Mesh to, V eye, V at, float w, float h, Color ground, Color ink, string text, params float[] caps)
    {
        if (!Find(eye, at, out var p, out var n)) { Console.WriteLine($"  no place for {text}"); return; } var up = V.Normalize(V.UnitY - n * n.Y); if (MathF.Abs(n.Y) > .9f) up = V.UnitZ; float worst = 0; var r = V.Cross(n, up); foreach (float a in new[] { -.5f, .5f }) foreach (float b in new[] { -.5f, .5f }) { float t = bare.Hit(p + r * a * w + up * b * h + n * .02f, -n, .06f, false, out int q); worst = MathF.Max(worst, q < 0 ? .04f : MathF.Abs(t - .02f)); } Console.WriteLine($"  sign {text.Split('\n')[0],-22} at {p:f2} facing {n:f2}{(worst > .002f ? $"  CORNER {worst * 1000:f0} mm OFF" : "")}"); if (worst > .002f) throw new Exception($"the sign {text.Split('\n')[0]} hangs {worst * 1000:f0} mm off its wall");
        to.Add(Plate3(p + n * .0008f, n, up, w, h, .0016f, 31)); Draw(p + n * .0016f, n, up, w, h, false, ground, ink, text, caps); foreach (float a in new[] { -1f, 1f }) foreach (float b in new[] { -1f, 1f }) to.Add(Kit.Lathe(p + n * .0014f + r * a * (w / 2 - .0055f) + up * b * (h / 2 - .0055f), n, 8, 18, (0, .0024f), (.0010f, .0018f)));
    }
    static void Stencil(V eye, V at, float w, float h, Color ink, string text, params float[] caps) { if (!Find(eye, at, out var p, out var n)) return; var up = V.Normalize(V.UnitY - n * n.Y); if (MathF.Abs(n.Y) > .9f) up = V.UnitZ; Draw(p, n, up, w, h, true, default, ink, text, caps); Console.WriteLine($"  stencil {text.Split('\n')[0],-19} at {p:f2} facing {n:f2}"); }
    static bool OnDecal(in At e, ref Coat o)
    {
        foreach (var d in decals) { var q = e.p - d.o; float z = V.Dot(q, d.n); if (MathF.Abs(z) > (d.stencil ? .004f : .0007f) || V.Dot(e.n, d.n) < .8f) continue; float x = V.Dot(q, d.r) / d.w + .5f, y = .5f - V.Dot(q, d.u) / d.h; if (x < 0 || y < 0 || x >= 1 || y >= 1) continue; int i = 4 * ((int)(y * d.H) * d.W + (int)(x * d.W)); float a = d.px[i + 3] / 255f; if (d.stencil) a *= .55f + .45f * Step(.25f, .5f, Fbm(e.p * 160, 3)); if (a <= 0) continue; float dirt = .84f + .22f * Fbm(e.p * 40, 3); o.c = V.Lerp(o.c, new V(d.px[i + 2], d.px[i + 1], d.px[i]) * dirt, a); o.metal *= 1 - a; if (!d.stencil) o.gloss = .42f; return true; }
        return false;
    }
    static Coat Webbing(in At e) { var o = new Coat { c = new V(62, 66, 54) * (.8f + .3f * Fbm(e.p * 180, 3)), gloss = .16f }; float u = MathF.Sin(e.a * 3000), v = MathF.Sin(e.b * 3000); o.c *= .92f + .10f * u * v; o.h = u * v * 1.2e-4f; o.c *= 1 - .3f * (1 - Step(.1f, .6f, e.ao)); return o; }

    static void Dress()
    {
        decals.Clear(); bareMesh = new Mesh(); foreach (var p in parts) if (p.name is "cabin_in" or "roof_in" or "noseframe_in" or "door_L_in" or "door_R_in") bareMesh.Add(p.high); bare = new Bvh(bareMesh); bare.Freeze(); var m = new Mesh(); int had = 0;
        Color yellow = Color.FromArgb(188, 150, 34), black = Color.FromArgb(20, 20, 20), red = Color.FromArgb(142, 24, 20), white = Color.FromArgb(214, 212, 202), alu = Color.FromArgb(146, 148, 146), pale = Color.FromArgb(178, 180, 174);
        Harness(m, new V(.35f, 0, 1.43f), V.UnitZ); Harness(m, new V(.42f, 0, 1.04f), -V.UnitX);
        var pilot = new V(.35f, .45f, 1.72f); var mid = new V(.05f, .30f, 1.45f);
        // rear corner: a trunk of cables down the frame between the headset and the extinguisher; two more along the right wall and behind the desk
        m.Add(Run(new V(.27f, .3f, 1.9f), 3, .0042f, .0105f, new V(.268f, .72f, .67f), new V(.268f, .30f, .67f), new V(.268f, -.04f, .67f)));
        m.Add(Run(new V(.60f, .12f, 1.45f), 2, .0050f, .0130f, new V(.70f, -.27f, 2.10f), new V(.70f, -.27f, 1.60f), new V(.70f, -.27f, .80f)));
        m.Add(Run(new V(-.28f, .05f, 2.1f), 2, .0040f, .0100f, new V(-.17f, -.24f, 2.64f), new V(-.34f, -.24f, 2.64f), new V(-.50f, -.24f, 2.62f)));
        // first aid box on the quilting beside the breakers
        { var c = new V(-.405f, .505f, .700f); m.Add(Kit.Box(c, new V(.150f, .110f, .060f), .004f, 32)); m.Add(Kit.Box(c + new V(0, .018f, .0305f), new V(.152f, .003f, .002f), .0005f, 28)); foreach (float x in new[] { -.045f, .045f }) m.Add(Kit.Box(c + new V(x, .018f, .033f), new V(.014f, .024f, .004f), .001f, 18)); Draw(c + new V(0, -.022f, .030f), V.UnitZ, V.UnitY, .130f, .062f, true, default, white, "\nFIRST AID", new[] { 30f, 9f }, (g, k) => { using var b = new SolidBrush(white); float x = 65 * k, y = 21 * k; g.FillRectangle(b, x - 4.5f * k, y - 14 * k, 9 * k, 28 * k); g.FillRectangle(b, x - 14 * k, y - 4.5f * k, 28 * k, 9 * k); }); }
        Sign(m, mid, new V(.755f, -.06f, 1.27f), .150f, .070f, yellow, black, "EMERGENCY EXIT\nPUSH DOOR OUT\nCLEAR OF ROTOR FIRST", 13, 8, 5.5f);
        Sign(m, new V(.60f, .25f, 1.10f), new V(.765f, -.02f, .93f), .120f, .060f, alu, black, "BELTS ON\nBEFORE ROTOR START\nLOOSE GEAR STOWED", 10, 6, 6);
        Sign(m, pilot, new V(.200f, .655f, .66f), .086f, .026f, red, white, "FIRE EXTINGUISHER", 8.5f);
        Sign(m, mid, new V(-.575f, .20f, 1.271f), .090f, .044f, yellow, black, "HIGH VOLTAGE\nWAIT 60 S AFTER SWITCH OFF", 9, 4.5f);
        Sign(m, new V(-.28f, .05f, 2.1f), new V(-.30f, -.33f, 2.63f), .110f, .050f, alu, black, "BATTERY BAY\n28 V  40 AH\nCHECK EVERY 50 H", 9, 6, 5);
        Sign(m, mid, new V(-.192f, -.255f, 1.90f), .130f, .050f, black, pale, "SURVEILLANCE DESK\nPOWER FROM 28 V BUS B", 9, 6);
        Stencil(new V(.1f, .2f, 1.6f), new V(.775f, .07f, 1.00f), .20f, .05f, pale, "NO STEP", 22); Stencil(pilot, new V(.631f, -.307f, 2.526f), .11f, .04f, pale, "NO STEP", 16); Stencil(mid, new V(-.192f, -.43f, 1.90f), .20f, .05f, pale, "KICK PLATE", 18);
        // the two cup holders on the console were rough many-sided pits: a turned rim over the edge, a smooth wall and a dark floor
        foreach (var (c, r) in new[] { (new V(.051f, -.3166f, 2.193f), .0345f), (new V(.051f, -.3367f, 2.118f), .0270f) }) { var up = V.Normalize(new V(0, .97f, -.26f)); m.Add(Kit.Lathe(c - up * .0004f, up, 32, 18, (-.0058f, r + .0036f), (0, r + .0042f), (.0014f, r + .0036f), (.0018f, r + .0008f), (.0014f, r - .0018f), (-.0050f, r - .0022f), (-.0050f, 0))); m.Add(Kit.Lathe(c, up, 32, 28, (-.0052f, r - .0010f), (-.0050f, r - .0010f), (-.0050f, 0))); }
        // the sockets and lamps modelled as rough five-sided holes get a turned collar and a round black opening
        foreach (var (name, ids) in new[] { ("mon1", new[] { 21, 22, 26, 27, 28 }), ("dash", new[] { 5, 7, 12 }), ("dashL", new[] { 10, 11 }), ("dashR", new[] { 2, 4 }) }) { var f = panels.First(p => p.name == name); foreach (int id in ids) { var s = f.spots[id]; float r = MathF.Max(s.Wd, s.Ht) / 2; var c = f.O + f.R * s.X + f.U * s.Y + f.N * f.Base(s.X, s.Y); m.Add(Kit.Lathe(c - f.N * .0004f, f.N, 24, 18, (0, r + .0016f), (.0026f, r + .0016f), (.0034f, r + .0009f), (.0034f, r - .0002f), (.0018f, r - .0004f))); m.Add(Kit.Lathe(c, f.N, 24, 28, (0, r), (.0020f, r), (.0020f, 0))); } }
        // the keyboard's tray: without it the keys stood on the bare desk, and its colour and lettering had to be painted there
        { var f = panels.First(p => p.name == "keys"); const float x0 = -.170f, x1 = .183f, y0 = -.0775f, y1 = .0705f; float top = -9; for (float x = x0; x <= x1; x += .005f) for (float y = y0; y <= y1; y += .005f) top = MathF.Max(top, f.Base(x, y)); top += .0014f; V[] L(float z, float s) => Kit.Rect(x1 - x0 - 2 * s, y1 - y0 - 2 * s, .006f, 4).Select(q => f.O + f.R * ((x0 + x1) / 2 + q.X) + f.U * ((y0 + y1) / 2 + q.Y) + f.N * z).ToArray(); m.Add(Kit.Solid(new[] { L(top - .008f, 0), L(top - .001f, 0), L(top, .001f) }, 28)); Console.WriteLine($"  keyboard tray at {top * 1000:f1} mm, desk {f.Base(x0, y0) * 1000:f1} {f.Base(x1, y0) * 1000:f1} {f.Base(x0, y1) * 1000:f1} {f.Base(x1, y1) * 1000:f1}, key {f.spots[20].rise * 1000:f1}"); }
        var fit = parts.First(p => p.name == "cabinfit_in"); had = fit.high.Tris; fit.high.Add(m); Console.WriteLine($"dressing: {m.Tris} triangles added to {had}, {decals.Count} signs");
    }
}
