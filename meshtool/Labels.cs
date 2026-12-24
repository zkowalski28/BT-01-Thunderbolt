using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.Drawing.Text;
using V = System.Numerics.Vector3;

// What is written and drawn on the panels. Places come from the controls found in the relief (Panels.cs), so a label can not drift away from its knob.
partial class Panel
{
    public Bitmap ink, glow; public byte[] inkB, glowB; Graphics g, gg; // glow holds what is lit from behind at night
    public enum Kind : byte { Black, Screw, Steel, Red, Yellow, Lens, Grey, Key, Hole, Plate, White, Olive } public Kind[] kind; public bool[] pointer; public readonly List<RectangleF> lit = new(); public int missed;
    public static readonly Color White = Color.FromArgb(222, 224, 214), Dim = Color.FromArgb(168, 172, 166), Amber = Color.FromArgb(236, 176, 60), Warn = Color.FromArgb(206, 44, 34), Black = Color.FromArgb(18, 18, 19);
    const string Face = "Bahnschrift SemiBold Condensed";
    public void Begin()
    {
        ink = new Bitmap(W, H, PixelFormat.Format32bppArgb); glow = new Bitmap(W, H, PixelFormat.Format32bppArgb); g = Graphics.FromImage(ink); gg = Graphics.FromImage(glow); foreach (var q in new[] { g, gg }) { q.SmoothingMode = SmoothingMode.AntiAlias; q.TextRenderingHint = TextRenderingHint.AntiAlias; }
        kind = new Kind[spots.Count]; pointer = new bool[spots.Count];
    }
    static byte[] Raw(Bitmap b) { var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); var o = new byte[d.Stride * d.Height]; System.Runtime.InteropServices.Marshal.Copy(d.Scan0, o, 0, o.Length); b.UnlockBits(d); return o; }
    public void End() { g.Dispose(); gg.Dispose(); inkB = Raw(ink); glowB = Raw(glow); }
    // colour and strength of the paint at a place
    public (V c, float a) Ink(float x, float y) => Read(inkB, x, y);
    (V, float) Read(byte[] m, float x, float y)
    {
        float fx = (x - w0) * 1000 * K - .5f, fy = (h1 - y) * 1000 * K - .5f; int x0 = (int)MathF.Floor(fx), y0 = (int)MathF.Floor(fy); var c = V.Zero; float a = 0;
        for (int k = 0; k < 4; k++) { int u = x0 + (k & 1), v = y0 + (k >> 1); if (u < 0 || v < 0 || u >= W || v >= H) continue; int i = 4 * (v * W + u); if (m[i + 3] == 0) continue; float w = ((k & 1) == 1 ? fx - x0 : 1 - fx + x0) * ((k >> 1) == 1 ? fy - y0 : 1 - fy + y0) * m[i + 3] / 255f; c += new V(m[i + 2], m[i + 1], m[i]) * w; a += w; }
        return a > 0 ? (c / a, a) : (V.Zero, 0);
    }
    // sizes in millimetres, places in points of the numbered pictures (2 to the millimetre, from the top left)
    PointF At2(float x, float y) => new(x * K / 2f, y * K / 2f);
    public static float WidthOf(string s, float size, string face = Face) { using var f = new Font(face, size, FontStyle.Regular, GraphicsUnit.Pixel); return TextPath(s, f).GetBounds().Width; }
    public float spin; // the overhead panel is read with the head tilted back, so there the writing stands the other way up
    static GraphicsPath TextPath(string s, Font f) { var p = new GraphicsPath(); p.AddString(s, f.FontFamily, (int)f.Style, f.Size, PointF.Empty, StringFormat.GenericTypographic); return p; }
    // cap: height of a capital letter in mm. align -1 left, 0 middle, 1 right. The middle of the letters sits on y.
    // As large as the bare plate around it allows, up to half as big again.
    float Grow(string s, float x, float y, float cap, int align) { int n = s.Split('\n').Length; foreach (float k in new[] { 1.5f, 1.35f, 1.2f, 1.1f }) { float w = Width(s, cap * k) + 2.4f, h = cap * k * (1 + 1.55f * (n - 1)) + 1.6f, cx = x - align * w; if (Bare(cx, y, w, h) && !Taken(cx, y, w, h)) return k; } return 1; }
    bool Taken(float x, float y, float wmm, float hmm) { var a = At2(x, y); var r = new RectangleF(a.X - wmm * K / 2, a.Y - hmm * K / 2, wmm * K, hmm * K); return lit.Any(q => q.IntersectsWith(r)); }
    public void Text(string s, float x, float y, float cap, Color? colour = null, int align = 0, bool light = true, float widest = 0, float turn = 0, string face = Face, bool grow = true)
    {
        if (grow && light && turn == 0) { float k0 = Grow(s, x, y, cap, align); cap *= k0; }
        using var f = new Font(face, 100, FontStyle.Regular, GraphicsUnit.Pixel); var lines = s.Split('\n'); float unit; using (var h = TextPath("H", f)) unit = h.GetBounds().Height; float k = cap * K / unit; var c = colour ?? White; using var br = new SolidBrush(c); var at = At2(x, y);
        if (light && grow) { float seen = Seen(x, y, Width(s, cap), cap); if (seen < .6f) Console.WriteLine($"   hidden from the seat: \"{lines[0]}\" on {name}, {seen * 100:f0} % seen"); }
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Length == 0) continue; using var p = TextPath(lines[i], f); using var hh = TextPath("H" , f); var b = p.GetBounds(); var hb = hh.GetBounds(); float w = b.Width * k, sq = widest > 0 && w > widest * K ? widest * K / w : 1; float dy = (i - (lines.Length - 1) / 2f) * cap * 1.55f * K;
            using var m = new Matrix(); m.Translate(at.X, at.Y); m.Rotate(turn + spin); m.Translate(0, dy); m.Scale(k * sq, k * MathF.Max(sq, .86f)); m.Translate(-(align < 0 ? b.X : align > 0 ? b.Right : b.X + b.Width / 2), -(hb.Y + hb.Height / 2)); p.Transform(m); g.FillPath(br, p); if (light) { gg.FillPath(br, p); var r = p.GetBounds(); r.Inflate(3, 3); lit.Add(r); }
        }
    }
    public void Line(float x0, float y0, float x1, float y1, float mm = .35f, Color? c = null, bool light = false) { using var p = new Pen(c ?? White, mm * K); g.DrawLine(p, At2(x0, y0), At2(x1, y1)); }
    public void Fill(float x0, float y0, float x1, float y1, Color c, float round = 0) { using var b = new SolidBrush(c); var a = At2(x0, y0); var z = At2(x1, y1); if (round <= 0) { g.FillRectangle(b, a.X, a.Y, z.X - a.X, z.Y - a.Y); return; } using var p = Round(a, z, round * K); g.FillPath(b, p); }
    public void Frame(float x0, float y0, float x1, float y1, float mm = .35f, Color? c = null, float round = 1.5f) { using var pen = new Pen(c ?? White, mm * K); using var p = Round(At2(x0, y0), At2(x1, y1), round * K); g.DrawPath(pen, p); }
    static GraphicsPath Round(PointF a, PointF z, float r) { var p = new GraphicsPath(); r = MathF.Max(.5f, r); p.AddArc(a.X, a.Y, 2 * r, 2 * r, 180, 90); p.AddArc(z.X - 2 * r, a.Y, 2 * r, 2 * r, 270, 90); p.AddArc(z.X - 2 * r, z.Y - 2 * r, 2 * r, 2 * r, 0, 90); p.AddArc(a.X, z.Y - 2 * r, 2 * r, 2 * r, 90, 90); p.CloseFigure(); return p; }
    public void Stripes(float x0, float y0, float x1, float y1, float mm, Color a, Color b) { var p = At2(x0, y0); var q = At2(x1, y1); var was = g.Save(); g.SetClip(new RectangleF(p.X, p.Y, q.X - p.X, q.Y - p.Y)); using var ba = new SolidBrush(a); using var bb = new SolidBrush(b); g.FillRectangle(ba, p.X, p.Y, q.X - p.X, q.Y - p.Y); float w = mm * K, h = q.Y - p.Y; for (float x = p.X - h; x < q.X; x += 2 * w) g.FillPolygon(bb, new[] { new PointF(x, q.Y), new PointF(x + w, q.Y), new PointF(x + w + h, p.Y), new PointF(x + h, p.Y) }); g.Restore(was); }
    float Sx(Spot s) => (s.X - w0) * 2000; float Sy(Spot s) => (h1 - s.Y) * 2000;
    public (float x, float y) Mid(int id) => (Sx(spots[id]), Sy(spots[id]));
    static IEnumerable<int> Ids(string s) { foreach (var p in s.Split(',')) { var q = p.Split('-'); int a = int.Parse(q[0]), b = q.Length > 1 ? int.Parse(q[1]) : a; for (int i = a; i <= b; i++) yield return i; } }
    public void Make(string ids, Kind k, bool point = false) { foreach (var i in Ids(ids)) { kind[i] = k; pointer[i] = point; } }
    // is this rectangle bare plate at one height?
    bool Bare(float x, float y, float wmm, float hmm) { int cx = (int)(x * K / 2), cy = (int)(y * K / 2), w = (int)(wmm * K / 2), h = (int)(hmm * K / 2); float z0 = float.NaN; int bad = 0, n = 0; for (int j = cy - h; j <= cy + h; j += 2) for (int i = cx - w; i <= cx + w; i += 2) { n++; if (i < 0 || j < 0 || i >= W || j >= H || !flat[j * W + i]) { bad++; continue; } float q = z[j * W + i]; if (float.IsNaN(z0)) z0 = q; else if (MathF.Abs(q - z0) > .0012f) bad++; } return bad <= n * .015f; }
    // how much of a rectangle the pilot can see from the seat: 1 all of it
    public static Bvh Sight; static readonly V Pilot = new(.35f, .45f, 1.72f);
    float Seen(float x, float y, float wmm, float hmm)
    {
        int n = 0, ok = 0; for (int j = -1; j <= 1; j++) for (int i = -3; i <= 3; i++) { n++; var p = Point(w0 + x / 2000 + i * wmm / 6400, h1 - y / 2000 + j * hmm / 2300) + N * .0008f; var d = Pilot - p; float l = d.Length(); if (Sight.Hit(p, d / l, l, true, out int q) >= l || q < 0) ok++; } return ok / (float)n;
    }
    // One text for each control. The whole row stands on the same side of its controls, as large as fits there and where the pilot can read it; only when no side does, each text looks for its own place.
    public void Label(string ids, string texts, float cap = 2.6f, string where = "below", Color? colour = null, float gap = 1.3f)
    {
        if (where == "on") { Row(ids, texts, cap, where, colour, gap, false); return; }
        var sides = Sides(where); foreach (var least in new[] { 1.15f, 1f }) foreach (var side in sides) foreach (float k in new[] { 1.6f, 1.45f, 1.3f, 1.15f, 1f }) if (k >= least && Row(ids, texts, cap * k, side, colour, gap, true)) { Row(ids, texts, cap * k, side, colour, gap, false); return; }
        Row(ids, texts, cap, where, colour, gap, false);
    }
    static string[] Sides(string where) => new[] { where, where == "below" ? "above" : "below", "right", "left", "above" }.Distinct().ToArray();
    bool Row(string ids, string texts, float cap, string where, Color? colour, float gap, bool dry)
    {
        var list = Ids(ids).ToArray(); var t = texts.Split('|'); if (t.Length != list.Length) throw new Exception($"{name}: {list.Length} controls {ids} but {t.Length} labels");
        for (int k = 0; k < list.Length; k++)
        {
            if (t[k] == "") continue; var s = spots[list[k]]; float x = Sx(s), y = Sy(s), w = s.Wd * 1000, h = s.Ht * 1000; var text = t[k].Replace('/', '\n'); int lines = text.Split('\n').Length; float tall = cap * (1 + 1.55f * (lines - 1));
            float pitch = spots.Where(o => o != s && MathF.Abs(o.Y - s.Y) < MathF.Max(.006f, s.Ht * .5f)).Select(o => MathF.Abs(o.X - s.X) * 1000).DefaultIfEmpty(60).Min(), room = pitch - 1.6f; if (kind[s.id] == Kind.Screw) continue; float want = Width(text, cap);
            if (where == "on") { if (!dry) Text(text, x, y, cap, colour, 0, true, w - 1, grow: false); continue; }
            (float score, float x, float y, float w, float seen) best = (-1, 0, 0, 0, 0); int rank = 0;
            foreach (var place in dry ? new[] { where } : Sides(where))
            {
                foreach (float more in new[] { 0, 1.2f, 2.6f, 4.2f }) foreach (float squeeze in new[] { 1, .84f, .68f })
                {
                    if (dry && squeeze < .8f) continue; float far = gap + more, ww = MathF.Min(want * squeeze, place is "below" or "above" ? room : 99), cx = x, cy = y; if (dry && ww < want * .8f) continue; if (place == "below") cy = y + (h / 2 + far + tall / 2) * 2; if (place == "above") cy = y - (h / 2 + far + tall / 2) * 2; if (place == "right") cx = x + (w / 2 + far + ww / 2) * 2; if (place == "left") cx = x - (w / 2 + far + ww / 2) * 2;
                    if (!Bare(cx, cy, ww, tall + .6f) || Taken(cx, cy, ww, tall)) continue; float seen = Seen(cx, cy, ww, tall), score = seen - .05f * rank - .015f * more - .15f * (1 - ww / want); if (score > best.score) best = (score, cx, cy, ww, seen);
                }
                rank++;
            }
            if (dry && best.seen < .86f) return false; if (dry) continue;
            if (best.score < -.9f) { missed++; Console.WriteLine($"   no room for \"{t[k]}\" at {name} {list[k]}"); continue; } if (best.seen < .7f) Console.WriteLine($"   hidden from the seat: \"{t[k]}\" at {name} {list[k]}, {best.seen * 100:f0} % seen");
            if (Environment.GetEnvironmentVariable("PLACES") is string q && q == name) Console.WriteLine($"   {name} {list[k]} \"{t[k]}\" control at {x:f0},{y:f0} size {w:f1}x{h:f1}, text at {best.x:f0},{best.y:f0} cap {cap:f1} width {best.w:f1} seen {best.seen:f2}");
            Text(text, best.x, best.y, cap, colour, 0, true, best.w, grow: false);
        }
        return true;
    }
    static float Width(string s, float cap) { using var f = new Font(Face, 100, FontStyle.Regular, GraphicsUnit.Pixel); using var h = TextPath("H", f); float k = cap / h.GetBounds().Height; return s.Split('\n').Max(q => { if (q == "") return 0; using var p = TextPath(q, f); return p.GetBounds().Width * k; }); }
    // a heading with a line to each side, over a row of controls
    public void Head(string text, float x0, float x1, float y, float cap = 3f, bool arms = true) { float mid = (x0 + x1) / 2; cap *= Grow(text, mid, y, cap, 0); float w = Width(text, cap) + 3; Text(text, mid, y, cap, grow: false); if (arms && (x1 - x0) / 2 > w + 6) { Line(x0, y, mid - w, y); Line(x0, y, x0, y + 5); Line(mid + w, y, x1, y); Line(x1, y, x1, y + 5); } }
    // marks round a knob
    public void Dial(string ids, int marks = 9, float from = -135, float to = 135, float gap = .9f, float len = 1.5f, string numbers = null) { foreach (var i in Ids(ids)) { var s = spots[i]; float r = s.Wd * 500 + gap; var n = numbers?.Split(','); for (int k = 0; k < marks; k++) { float a = (from + (to - from) * k / Math.Max(1, marks - 1)) * MathF.PI / 180, dx = MathF.Sin(a), dy = -MathF.Cos(a); bool big = k % 2 == 0 || marks < 6; Line(Sx(s) + dx * r * 2, Sy(s) + dy * r * 2, Sx(s) + dx * (r + (big ? len : len * .6f)) * 2, Sy(s) + dy * (r + (big ? len : len * .6f)) * 2, big ? .4f : .3f); if (n != null && k < n.Length) Text(n[k], Sx(s) + dx * (r + len + 1.7f) * 2, Sy(s) + dy * (r + len + 1.7f) * 2, 1.7f); } } }
    // a small riveted plate of its own colour with writing on it
    public void Placard(float x0, float y0, float x1, float y1, Color plate, Color letters, float cap, string text, float head = 0, string title = null)
    {
        Fill(x0, y0, x1, y1, plate, 1); Frame(x0 + 1.6f, y0 + 1.6f, x1 - 1.6f, y1 - 1.6f, .25f, letters, .8f); using (var b = new SolidBrush(Color.FromArgb(120, 122, 122))) foreach (var (x, y) in new[] { (x0 + 4, y0 + 4), (x1 - 4, y0 + 4), (x0 + 4, y1 - 4), (x1 - 4, y1 - 4) }) { var p = At2(x, y); float r = .8f * K; g.FillEllipse(b, p.X - r, p.Y - r, 2 * r, 2 * r); }
        float mid = (y0 + y1) / 2, wide = (x1 - x0) / 2 - 6; float Y(float y) => spin == 0 ? y : y0 + y1 - y; if (title != null) { Text(title, (x0 + x1) / 2, Y(y0 + 10 + head * 1.5f), head, letters, 0, false, wide); mid += head * 1.6f; } Text(text, (x0 + x1) / 2, Y(mid), cap, letters, 0, false, wide);
    }
}
