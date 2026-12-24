using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.RegularExpressions;
using V = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;
using C = Bake.C;

// The painted surface of everything that hangs on the helicopter, done the way the game does its own weapons: matt charcoal and gray, thin panel outlines, stencils, worn edges and dirt, all in one
// picture. Each piece is cut into patches seen square on from one of six sides, and the patches are packed into the sheet.
static class Finish
{
    public const int N = 4096; const int Pal = Bake.Pal, Gap = 3;
    static readonly (V r, V u, V n)[] view = { (V.UnitZ, V.UnitY, V.UnitX), (-V.UnitZ, V.UnitY, -V.UnitX), (V.UnitZ, -V.UnitX, V.UnitY), (V.UnitZ, V.UnitX, -V.UnitY), (-V.UnitX, V.UnitY, V.UnitZ), (V.UnitX, V.UnitY, -V.UnitZ) };
    class Patch { public int piece, dir, x, y; public List<int> tris = new(); public V2 lo = new(1e9f), hi = new(-1e9f); public float area; public V2 Size => hi - lo; }
    static readonly List<(string name, Mesh m)> list = new(); static readonly List<Patch> patches = new(); static Bvh[] trees; static readonly Dictionary<string, V2[]> laid = new(); static float px; static byte[] sheet, gloss, bumps;
    public static bool Wears(string n) => Regex.IsMatch(n, @"^(a\d+(m|spin|wings|puck|let)?|rocket127|hornet.*|boostpod|speakerpod|skip.*|service.*|cannon.*|marlin(body|screw|can|cradle)?|drifter(pod|can)|snare(pod|shell)|lance.*|blackout.*|dazzler.*|monarch.*|zipper.*|torch.*|tether.*|decoy.*|pod127|pod40|tubes40|winch|sentry.*|starpod|smokepod|smokeshell|mine|minepod|starshell|lampmount|lampyoke|lamp|pontoon|floatposts|ground(cart|wheel)|winchdrum|hook|collar|belly\w+)$") && n is not ("a27m" or "a29m");
    static bool Painted(int mat) => mat >= Pal && (C)(mat - Pal) is not (C.Optic or C.Slime or C.Cloth or C.ClothDark);
    public static V2[] Of(string name) => laid.GetValueOrDefault(name);
    // the weapons of 2.18.0 fill one sheet, everything older the second, and the bare metal parts of the helicopter the third
    // the C.O.W. is seen four times as large as she is made, so she has a sheet of her own
    public static int Sheet(string name) => name == "a31m" ? 3 : Regex.IsMatch(name, @"^a\d") ? 0 : Wears(name) ? 1 : 2;
    public static void All(string dir, IReadOnlyList<(string, Mesh)> gear) { laid.Clear(); for (int k = 0; k < 4; k++) { var on = gear.Where(g => Sheet(g.Item1) == k).ToArray(); if (on.Length == 0) continue; Lay(on); Write(dir, k == 0 ? "" : $"{k + 1}"); if (Seen != null) Seen[k] = sheet; } }
    static byte[][] Seen;

    // the game's own weapon colors, read off its pictures: hardly any bare metal
    static (V c, float metal, float smooth) Paint(int mat) => (C)(mat - Pal) switch
    {
        C.Pod => (new(98, 97, 97), 0, .30f), C.Gunmetal => (new(47, 47, 49), 0, .32f), C.Steel => (new(92, 90, 88), .25f, .36f), C.Dark => (new(16, 16, 17), 0, .2f), C.Blade => (new(56, 56, 57), 0, .28f), C.Tip => (new(236, 164, 24), 0, .3f), C.Rubber => (new(26, 26, 27), 0, .2f),
        C.White => (new(196, 195, 190), 0, .3f), C.Red => (new(176, 26, 20), 0, .3f), C.Copper => (new(150, 78, 34), .1f, .35f), C.Primer => (new(74, 78, 54), 0, .25f), C.Green => (new(70, 74, 48), 0, .25f), C.Seat => (new(38, 38, 40), 0, .25f), C.Panel => (new(34, 36, 40), 0, .4f), C.Burnt => (new(74, 66, 60), .5f, .35f), C.Wire => (new(172, 84, 30), 0, .3f), C.Belt => (new(112, 96, 62), .4f, .4f),
        _ => (new(70, 70, 71), 0, .3f)
    };

    // the owner wants the big yellow areas on the weapons gray, like the railgun's tip. One thin stripe a piece stays, as on the game's own, and so do a pin or a fuse; the ground cart and the rescue gear keep theirs.
    public static void Calm(string name, Mesh m)
    {
        if (!(Wears(name) || Regex.IsMatch(name, @"^a\d")) || Regex.IsMatch(name, "^(ground.*|winch.*|hook|collar)$")) return; const int tip = Pal + (int)C.Tip; var all = Enumerable.Range(0, m.Tris).Where(t => m.M[t] == tip).ToArray(); float Area(IEnumerable<int> q) => q.Sum(t => m.N(t).Length() / 2); if (Area(all) < .01f) return;
        var up = Enumerable.Range(0, m.Tris).ToArray(); int Top(int a) { while (up[a] != a) a = up[a] = up[up[a]]; return a; } foreach (var (_, l) in Edges(m)) for (int i = 1; i < l.Count; i++) if (m.M[l[0]] == tip && m.M[l[i]] == tip) up[Top(l[i])] = Top(l[0]);
        float Thick(IEnumerable<int> q) { V lo = new(99), hi = new(-99); foreach (int t in q) for (int c = 0; c < 3; c++) { lo = V.Min(lo, m.P[m.T[3 * t + c]]); hi = V.Max(hi, m.P[m.T[3 * t + c]]); } var d = hi - lo; return MathF.Min(d.X, MathF.Min(d.Y, d.Z)); }
        var parts = all.GroupBy(Top).Select(q => q.ToArray()).ToList(); var stays = parts.Where(q => Thick(q) is > .008f and < .026f).OrderByDescending(q => Area(q)).FirstOrDefault() ?? Array.Empty<int>(); foreach (var q in parts) if (q != stays) foreach (int t in q) m.M[t] = Pal + (int)C.Steel;
        Console.WriteLine($"yellow {name}: {Area(all) * 1e4f:f0} cm2, stays {Area(stays) * 1e4f:f0}");
    }

    static int Dir(V n) { float x = MathF.Abs(n.X) * 1.08f, y = MathF.Abs(n.Y), z = MathF.Abs(n.Z); return z > .8f ? n.Z > 0 ? 4 : 5 : x >= y ? n.X > 0 ? 0 : 1 : n.Y > 0 ? 2 : 3; }
    static V2 Flat(int dir, V p) => new(V.Dot(p, view[dir].r), V.Dot(p, view[dir].u));
    public static void Lay(IEnumerable<(string, Mesh)> gear)
    {
        list.Clear(); patches.Clear(); list.AddRange(gear);
        for (int k = 0; k < list.Count; k++)
        {
            var m = list[k].m; var dir = new int[m.Tris]; var up = Enumerable.Range(0, m.Tris).ToArray(); int Top(int a) { while (up[a] != a) a = up[a] = up[up[a]]; return a; }
            for (int t = 0; t < m.Tris; t++) { var n = m.N(t); float l = n.Length(); dir[t] = !Painted(m.M[t]) ? -1 : l < 1e-14f ? 0 : Dir(n / l); }
            foreach (var (_, pair) in Edges(m)) for (int i = 1; i < pair.Count; i++) if (dir[pair[0]] >= 0 && dir[pair[0]] == dir[pair[i]]) up[Top(pair[i])] = Top(pair[0]);
            var by = new Dictionary<int, Patch>(); for (int t = 0; t < m.Tris; t++) { if (dir[t] < 0) continue; int r = Top(t); if (!by.TryGetValue(r, out var p)) { by[r] = p = new Patch { piece = k, dir = dir[t] }; patches.Add(p); } p.tris.Add(t); p.area += m.N(t).Length() / 2; for (int c = 0; c < 3; c++) { var q = Flat(p.dir, m.P[m.T[3 * t + c]]); p.lo = V2.Min(p.lo, q); p.hi = V2.Max(p.hi, q); } }
        }
        patches.Sort((a, b) => b.Size.Y.CompareTo(a.Size.Y)); float lo = 50, hi = 3000; for (int i = 0; i < 18; i++) { float mid = (lo + hi) / 2; if (Pack(mid)) lo = mid; else hi = mid; } Pack(px = lo);
        foreach (var g in list) laid[g.name] = Enumerable.Repeat(new V2(float.NaN), g.m.Tris * 3).ToArray();
        foreach (var p in patches) { var (name, m) = list[p.piece]; var uv = laid[name]; foreach (int t in p.tris) for (int c = 0; c < 3; c++) { var q = At(p, Flat(p.dir, m.P[m.T[3 * t + c]])); uv[3 * t + c] = new V2(q.X / N, 1 - q.Y / N); } }
        Console.WriteLine($"finish: {list.Count} pieces, {patches.Count} patches, {px:f0} px a metre");
    }
    static V2 At(Patch p, V2 q) => new(p.x + Gap + (q.X - p.lo.X) * px, p.y + Gap + (p.hi.Y - q.Y) * px);
    static bool Pack(float s)
    {
        int x = 0, y = 0, row = 0; foreach (var p in patches) { int w = (int)(p.Size.X * s) + 2 * Gap + 1, h = (int)(p.Size.Y * s) + 2 * Gap + 1; if (w > N) return false; if (x + w > N) { x = 0; y += row; row = 0; } p.x = x; p.y = y; x += w; row = Math.Max(row, h); if (y + row > N) return false; } return true;
    }
    static Dictionary<((int, int, int), (int, int, int)), List<int>> Edges(Mesh m)
    {
        static (int, int, int) Key(V p) => ((int)MathF.Round(p.X * 2e4f), (int)MathF.Round(p.Y * 2e4f), (int)MathF.Round(p.Z * 2e4f)); var o = new Dictionary<((int, int, int), (int, int, int)), List<int>>();
        for (int t = 0; t < m.Tris; t++) for (int k = 0; k < 3; k++) { var a = Key(m.P[m.T[3 * t + k]]); var b = Key(m.P[m.T[3 * t + (k + 1) % 3]]); var e = a.CompareTo(b) < 0 ? (a, b) : (b, a); if (!o.TryGetValue(e, out var l)) o[e] = l = new(2); l.Add(t); } return o;
    }

    // ---- what is written on them
    static readonly Dictionary<string, string> names = new() { ["a1"] = "MG-6", ["a2"] = "HG-2", ["a3"] = "VG-20", ["a4"] = "AP-25", ["a5"] = "CS-90", ["a6"] = "LR-35", ["a7"] = "FK-40", ["a8"] = "SG-30", ["a9"] = "RG-7", ["a10"] = "FT-1", ["a11"] = "SR-57", ["a12"] = "HR-240", ["a13"] = "CR-6", ["a14"] = "SM-4", ["a15"] = "AR-2", ["a16"] = "CM-1", ["a17"] = "RM-2", ["a18"] = "RA-2", ["a19"] = "PM-2", ["a20"] = "LM-2", ["a21"] = "GB-4", ["a22"] = "TB-300", ["a23"] = "DP-36", ["a24"] = "SF-4", ["a25"] = "X-1", ["a26"] = "X-0", ["a30"] = "SB-1", ["a31"] = "AG-1",
        ["rocket127"] = "HVR-127", ["pod127"] = "HVR-127", ["hornet"] = "HORNET", ["boost"] = "BOOST", ["speaker"] = "PSY-1", ["skip"] = "SK-9", ["service"] = "SP-6", ["cannon"] = "RC-105", ["marlin"] = "TP-12", ["drifter"] = "BM-6", ["snare"] = "NT-4", ["lance"] = "LN-2", ["blackout"] = "EP-2", ["dazzler"] = "DZ-1", ["monarch"] = "BR-16", ["zipper"] = "LC-9", ["torch"] = "FB-3", ["tether"] = "WG-4", ["decoy"] = "TD-4", ["pod40"] = "GP-40", ["sentry"] = "SG-2", ["star"] = "SF-7", ["smoke"] = "SM-8", ["mine"] = "MP-10", ["winch"] = "RH-1" };
    static string Name(string piece) { var a = Regex.Match(piece, @"^a\d+").Value; return names.GetValueOrDefault(a != "" ? a : names.Keys.Where(k => piece.StartsWith(k)).DefaultIfEmpty("").First(), ""); }
    // the label from the owner's picture: a cow's hide with C. O. W. on it
    static void Hide(Graphics g, float cx, float cy, float w)
    {
        float h = w * .29f, x0 = cx - w / 2, y0 = cy - h / 2; var was = g.Save(); g.SetClip(new RectangleF(x0, y0, w, h), CombineMode.Intersect); using var white = new SolidBrush(Color.FromArgb(222, 220, 214)); using var black = new SolidBrush(Color.FromArgb(16, 16, 17)); g.FillRectangle(white, x0, y0, w, h);
        void Spot(params float[] q) => g.FillClosedCurve(black, Enumerable.Range(0, q.Length / 2).Select(i => new PointF(x0 + q[2 * i] * w, y0 + q[2 * i + 1] * h)).ToArray(), FillMode.Winding, .55f);
        Spot(-.05f, .28f, .06f, .27f, .10f, .48f, .07f, .72f, .14f, .88f, .24f, .80f, .33f, .86f, .36f, 1.1f, -.05f, 1.1f); Spot(.12f, -.1f, .16f, .14f, .26f, .20f, .33f, .10f, .36f, .28f, .30f, .46f, .35f, .66f, .46f, .80f, .56f, .72f, .62f, .60f, .72f, .72f, .82f, .92f, .86f, 1.1f, 1.05f, 1.1f, 1.05f, .66f, .92f, .60f, .85f, .40f, .78f, .20f, .68f, .22f, .62f, .06f, .55f, .16f, .47f, .10f, .43f, -.1f); Spot(.13f, .44f, .19f, .38f, .22f, .48f, .17f, .56f, .18f, .68f, .13f, .66f); Spot(.92f, -.1f, .90f, .12f, .97f, .22f, 1.05f, .1f);
        using var text = new GraphicsPath(); using var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }; using var face = new FontFamily("Bahnschrift"); int i = 0; foreach (var c in new[] { "C.", "O.", "W." }) text.AddString(c, face, (int)FontStyle.Bold, h * .56f, new PointF(x0 + w * (.30f + .21f * i++), y0 + h * .53f), mid);
        using var rim = new Pen(black, h * .10f) { LineJoin = LineJoin.Round }; g.DrawPath(rim, text); using var paper = new SolidBrush(Color.White); g.FillPath(paper, text); g.Restore(was); using var frame = new Pen(black, MathF.Max(2, h * .035f)); g.DrawRectangle(frame, x0, y0, w, h);
    }
    // Seams, access panels and stencils on every patch that is big enough to carry them; a small one stays plain, as the game's do.
    static void Mark(Graphics ink, Graphics cut, Patch p)
    {
        var (piece, m) = list[p.piece]; float L = p.Size.X, H = p.Size.Y, S = px; var at = new V2(p.x + Gap, p.y + Gap); var rnd = new Random(piece.Aggregate(17, (a, c) => a * 31 + c) + p.dir / 2 * 7); var tone = p.tris.GroupBy(t => m.M[t]).OrderByDescending(g => g.Sum(t => m.N(t).Length())).First().Key; var base_ = Paint(tone).c; bool pale = base_.X > 75;
        var clip = new RectangleF(at.X, at.Y, L * S, H * S); ink.SetClip(clip); cut.SetClip(clip); float X(float f) => at.X + f * L * S; float Y(float f) => at.Y + f * H * S;
        // hairline scratches
        using (var scr = new Pen(Color.FromArgb(34, 190, 188, 184), 1)) for (int i = (int)(p.area * 130); i > 0; i--) { float x = X((float)rnd.NextDouble()), y = Y((float)rnd.NextDouble()), a = (float)(rnd.NextDouble() * .7 - .35), l = (float)(.004 + .02 * rnd.NextDouble()) * S; ink.DrawLine(scr, x, y, x + l * MathF.Cos(a), y + l * MathF.Sin(a)); }
        bool body = (C)(tone - Pal) is C.Pod or C.Gunmetal or C.Blade or C.White or C.Seat or C.Green or C.Primer or C.Tank or C.Cabin; if (!body || p.dir > 3 || L < .20f || H < .05f || p.area < L * H * .45f) return;
        using var groove = new Pen(Color.White, MathF.Max(1.3f, .0016f * S)); using var fine = new Pen(Color.FromArgb(190, 255, 255, 255), 1.2f); using var dot = new SolidBrush(Color.FromArgb(150, 255, 255, 255)); var tint = pale ? Color.FromArgb(225, 28, 28, 29) : Color.FromArgb(205, 176, 175, 171); using var text = new SolidBrush(tint); using var line = new Pen(Color.FromArgb(150, tint), MathF.Max(1, .0011f * S));
        void Seam(float f) { cut.DrawLine(groove, X(f), Y(0), X(f), Y(1)); int n = Math.Max(2, (int)(H / .032f)); float r = .0021f * S; for (int i = 0; i < n; i++) { float y = Y((i + .5f) / n); cut.FillEllipse(dot, X(f) + .010f * S - r, y - r, 2 * r, 2 * r); } }
        GraphicsPath Box(float x, float y, float w, float h, float c) { var g = new GraphicsPath(); g.AddPolygon(new[] { new PointF(x + c, y), new PointF(x + w - c, y), new PointF(x + w, y + c), new PointF(x + w, y + h - c), new PointF(x + w - c, y + h), new PointF(x + c, y + h), new PointF(x, y + h - c), new PointF(x, y + c) }); return g; }
        var mine = new HashSet<int>(p.tris);
        // a spot along the length where w by h meters of this patch can be seen from the side, nearest to the wanted one
        float Spot(float want, float w, float h) { float best = -1, off = 9; for (float f = w / L / 2 + .02f; f < 1 - w / L / 2 - .02f; f += .02f) { if (MathF.Abs(f - want) >= off) continue; bool all = true; for (int a = 0; a < 27 && all; a++) for (int b = 0; b < 5 && all; b++) { var (r0, u0, face) = view[p.dir]; float g = p.lo.X + f * L + w * (a / 26f - .5f); var from = r0 * g + u0 * (p.hi.Y - H / 2 + h * (b / 4f - .5f)) + face * 2; all = trees[p.piece].Hit(from, -face, 5, false, out int hit) < 5 && mine.Contains(hit); } if (all) { best = f; off = MathF.Abs(f - want); } } return best; }
        Seam(.16f); if (L > .7f) Seam(.80f); if (L > 1.2f && piece != "a31m") Seam(.52f); if (p.dir > 1) return; if (piece == "a31m") { if (H > .18f) Hide(ink, At(p, Flat(p.dir, new V(0, 0, .382f))).X, Y(.5f), .41f * S); return; }
        bool back = p.dir == 1; float F(float f) => back ? 1 - f : f; // f runs from tail to nose on both sides
        float ph = MathF.Min(H * .40f, .11f) * S, pw = MathF.Min(ph * 1.5f, L * .15f * S), door = Spot(F(.72f), pw / S, ph / S); if (door >= 0) { using (var a = Box(X(door) - pw / 2, Y(.5f) - ph / 2, pw, ph, ph * .16f)) { cut.DrawPath(fine, a); } foreach (float sx in new[] { -.40f, .40f }) foreach (float sy in new[] { -.36f, .36f }) { float r = .0022f * S; cut.FillEllipse(dot, X(door) + pw * sx - r, Y(.5f) + ph * sy - r, 2 * r, 2 * r); } }
        var name = Name(piece); if (name == "" || patches.Any(o => o.piece == p.piece && o.dir == p.dir && o.area > p.area)) return; /* once on each side */ using var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        float cap = Math.Clamp(H * .20f, .014f, .036f) * S, tall = H > .075f ? cap / S * 2.4f : cap / S; float sign = Spot(F(.42f), MathF.Max(name.Length * cap / S * .86f, H > .075f ? .125f : 0), tall); if (sign < 0) return; using var big = new Font("Bahnschrift", cap * 1.35f, FontStyle.Bold, GraphicsUnit.Pixel); using var tiny = new Font("Bahnschrift", MathF.Max(7, .0095f * S), FontStyle.Regular, GraphicsUnit.Pixel); ink.DrawString(name, big, text, X(sign), Y(.47f), mid);
        if (H > .075f) ink.DrawString("INERT WHEN PIN FITTED\nSEE LOADING CHART", tiny, text, X(sign), Y(.47f) + cap * 1.05f, mid);
        // hatched caution patch near the tail, the arrow and the triangle
        float s = MathF.Min(H * .26f, .040f) * S, haz = Spot(F(.10f), s / S * 1.8f, s / S), hx = X(haz), hy = Y(.5f); if (haz >= 0 && MathF.Abs(haz - sign) * L > .10f) { var was = ink.Save(); using (var a = Box(hx - s * .9f, hy - s / 2, s * 1.8f, s, 1)) { ink.SetClip(a, CombineMode.Intersect); using var stripe = new Pen(Color.FromArgb(200, pale ? Color.FromArgb(30, 30, 30) : Color.FromArgb(190, 188, 184)), s * .13f); for (float k = -2; k < 4; k += .32f) ink.DrawLine(stripe, hx + (k - 1) * s, hy + s / 2, hx + k * s, hy - s / 2); ink.Restore(was); ink.DrawPath(line, a); } }
        float q = MathF.Min(H * .10f, .016f) * S; ink.DrawPolygon(line, new[] { new PointF(X(F(.57f)), Y(.5f) - q), new PointF(X(F(.57f)) + q, Y(.5f) + q * .8f), new PointF(X(F(.57f)) - q, Y(.5f) + q * .8f) });
        float aw = back ? -1 : 1; ink.DrawLines(line, new[] { new PointF(X(F(.88f)) - aw * q, Y(.5f) - q), new PointF(X(F(.88f)), Y(.5f)), new PointF(X(F(.88f)) - aw * q, Y(.5f) + q) });
    }

    static float Hash(int x, int y, int z) { uint h = (uint)(x * 73856093 ^ y * 19349663 ^ z * 83492791); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return (h & 0xffff) / 65535f; }
    static float Cloud(V p) { int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y), z = (int)MathF.Floor(p.Z); float a = p.X - x, b = p.Y - y, c = p.Z - z; a = a * a * (3 - 2 * a); b = b * b * (3 - 2 * b); c = c * c * (3 - 2 * c); float r = 0; for (int i = 0; i < 8; i++) r += Hash(x + (i & 1), y + (i >> 1 & 1), z + (i >> 2)) * ((i & 1) == 1 ? a : 1 - a) * ((i >> 1 & 1) == 1 ? b : 1 - b) * (i >> 2 == 1 ? c : 1 - c); return r; }
    static float Ease(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
    static float Off(V p, V a, V b) { var d = b - a; float t = Math.Clamp(V.Dot(p - a, d) / MathF.Max(d.LengthSquared(), 1e-12f), 0, 1); return V.Distance(p, a + d * t); }
    public static void Write(string dir, string no)
    {
        trees = new Bvh[list.Count]; Parallel.For(0, list.Count, k => { trees[k] = new Bvh(list[k].m); trees[k].Freeze(); });
        using var inkMap = new Bitmap(N, N, PixelFormat.Format32bppArgb); using var cutMap = new Bitmap(N, N, PixelFormat.Format32bppArgb);
        using (var ink = Graphics.FromImage(inkMap)) using (var cut = Graphics.FromImage(cutMap)) { ink.SmoothingMode = cut.SmoothingMode = SmoothingMode.AntiAlias; ink.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; cut.Clear(Color.Black); foreach (var p in patches) Mark(ink, cut, p); }
        var I = Bake.Bytes(inkMap); var K = Bake.Bytes(cutMap); sheet = new byte[N * N * 4]; gloss = new byte[N * N * 4]; bumps = new byte[N * N * 4]; var high = new float[N * N]; Parallel.For(0, N * N, i => { sheet[4 * i] = sheet[4 * i + 1] = sheet[4 * i + 2] = 60; sheet[4 * i + 3] = 255; gloss[4 * i + 3] = 70; });
        var rays = Enumerable.Range(0, 40).Select(i => { float y = 1 - (i + .5f) / 20f, a = i * 2.39996323f, r = MathF.Sqrt(1 - y * y); return new V(r * MathF.Cos(a), y, r * MathF.Sin(a)); }).ToArray();
        var near = new List<(V a, V b)>[list.Count][];
        Parallel.For(0, list.Count, k =>
        {
            var m = list[k].m; var sharp = new List<(V a, V b)>(); foreach (var (_, l) in Edges(m)) { if (l.Count != 2) continue; var n0 = V.Normalize(m.N(l[0])); var n1 = V.Normalize(m.N(l[1])); if (V.Dot(n0, n1) > .87f || V.Dot(m.C(l[1]) - m.C(l[0]), n0) > 0) continue; var c = Enumerable.Range(0, 3).Select(i => m.P[m.T[3 * l[0] + i]]).Where(q => Enumerable.Range(0, 3).Any(i => V.DistanceSquared(q, m.P[m.T[3 * l[1] + i]]) < 2e-9f)).ToArray(); if (c.Length >= 2) sharp.Add((c[0], c[1])); }
            near[k] = new List<(V, V)>[m.Tris]; for (int t = 0; t < m.Tris; t++) { V a = m.P[m.T[3 * t]], b = m.P[m.T[3 * t + 1]], c = m.P[m.T[3 * t + 2]]; var lo = V.Min(a, V.Min(b, c)) - new V(.005f); var hi = V.Max(a, V.Max(b, c)) + new V(.005f); near[k][t] = sharp.Where(e => { var l = V.Min(e.a, e.b); var h = V.Max(e.a, e.b); return l.X < hi.X && h.X > lo.X && l.Y < hi.Y && h.Y > lo.Y && l.Z < hi.Z && h.Z > lo.Z; }).ToList(); }
        });
        Parallel.ForEach(Partitioner.Create(patches, true), p =>
        {
            var m = list[p.piece].m; var tree = trees[p.piece]; int w = (int)(p.Size.X * px) + 2 * Gap + 1, h = (int)(p.Size.Y * px) + 2 * Gap + 1; var own = new int[w * h]; var fit = new float[w * h]; Array.Fill(own, -1); Array.Fill(fit, -1.6f);
            foreach (int t in p.tris)
            {
                var q = new V2[3]; for (int c = 0; c < 3; c++) q[c] = At(p, Flat(p.dir, m.P[m.T[3 * t + c]])) - new V2(p.x, p.y); float d = (q[1].X - q[0].X) * (q[2].Y - q[0].Y) - (q[1].Y - q[0].Y) * (q[2].X - q[0].X); if (MathF.Abs(d) < 1e-5f) continue; float sg = MathF.Sign(d);
                for (int y = Math.Max(0, (int)MathF.Min(q[0].Y, MathF.Min(q[1].Y, q[2].Y)) - 2); y < Math.Min(h, MathF.Max(q[0].Y, MathF.Max(q[1].Y, q[2].Y)) + 2); y++) for (int x = Math.Max(0, (int)MathF.Min(q[0].X, MathF.Min(q[1].X, q[2].X)) - 2); x < Math.Min(w, MathF.Max(q[0].X, MathF.Max(q[1].X, q[2].X)) + 2); x++)
                { float s = 9; for (int c = 0; c < 3; c++) { var a = q[c]; var b = q[(c + 1) % 3]; var e = b - a; float l = e.Length(); if (l > 1e-6f) s = MathF.Min(s, sg * (e.X * (y + .5f - a.Y) - e.Y * (x + .5f - a.X)) / l); } if (s > fit[y * w + x]) { fit[y * w + x] = s; own[y * w + x] = t; } }
            }
            var (r, u, face) = view[p.dir];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int t = own[y * w + x]; if (t < 0) continue; int i = (p.y + y) * N + p.x + x; var a = m.P[m.T[3 * t]]; var n = V.Normalize(m.N(t)); float f0 = p.lo.X + (x + .5f - Gap) / px, f1 = p.hi.Y - (y + .5f - Gap) / px; var pt = r * f0 + u * f1; pt += face * (V.Dot(a - pt, n) / V.Dot(face, n));
                float open = 0, all = 0; foreach (var d in rays) { float z = V.Dot(d, n); if (z < .08f) continue; all += z; open += z * MathF.Min(1, tree.Hit(pt + n * 6e-4f, d, .12f, false, out _) / .12f); } float ao = all > 0 ? open / all : 1;
                float edge = 1; foreach (var e in near[p.piece][t]) edge = MathF.Min(edge, Off(pt, e.a, e.b)); float big = Cloud(pt * 9), small = Cloud(pt * 70 + new V(40)), grit = Cloud(pt * 420 + new V(90)); var (c, metal, smooth) = Paint(m.M[t]);
                float cutHere = K[4 * i] / 255f, chip = Ease(.0032f, .0004f, edge) * Ease(.30f, .62f, small * .6f + big * .4f); float streak = Cloud(new V(pt.X * 26, pt.Y * 3, pt.Z * 26) + new V(7)); // rain runs down
                c *= (.87f + .20f * big) * (.95f + .10f * grit) * (.92f + .12f * streak); float al = I[4 * i + 3] / 255f * Ease(.16f, .34f, small * .7f + grit * .3f + .06f); c = V.Lerp(c, new V(I[4 * i + 2], I[4 * i + 1], I[4 * i]), al); c = V.Lerp(c, new V(134, 131, 126), chip * .62f) * (1 - .50f * cutHere) * (.34f + .66f * MathF.Pow(ao, 1.25f));
                sheet[4 * i] = (byte)Math.Clamp(c.X, 0, 255); sheet[4 * i + 1] = (byte)Math.Clamp(c.Y, 0, 255); sheet[4 * i + 2] = (byte)Math.Clamp(c.Z, 0, 255); metal = MathF.Max(metal, chip * .5f); gloss[4 * i] = gloss[4 * i + 1] = gloss[4 * i + 2] = (byte)(metal * 255); gloss[4 * i + 3] = (byte)(255 * Math.Clamp(smooth + .10f * (big - .5f) + .12f * chip - .10f * cutHere, .05f, 1)); high[i] = -cutHere + .05f * grit - .12f * chip;
            }
        });
        Parallel.For(0, N, y => { for (int x = 0; x < N; x++) { float dx = high[y * N + Math.Min(x + 1, N - 1)] - high[y * N + Math.Max(x - 1, 0)], dy = high[Math.Max(y - 1, 0) * N + x] - high[Math.Min(y + 1, N - 1) * N + x]; var v = V.Normalize(new V(-dx * .6f, -dy * .6f, 1)); int i = 4 * (y * N + x); bumps[i] = (byte)(127.5f + 127.5f * v.X); bumps[i + 1] = (byte)(127.5f + 127.5f * v.Y); bumps[i + 2] = (byte)(127.5f + 127.5f * v.Z); bumps[i + 3] = 255; } });
        Parallel.Invoke(() => Png.Write(dir + "/BT_Stores" + no + ".png", N, N, sheet), () => Png.Write(dir + "/BT_StoresMask" + no + ".png", N, N, gloss), () => Png.Write(dir + "/BT_StoresNormal" + no + ".png", N, N, bumps));
    }

    // ---- a look at them without Unity: finish <dir> <piece,piece,...> [px wide]
    public static void Look(string dir)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew(); var want = Environment.GetEnvironmentVariable("SHOW")!.Split(' '); var g = new List<(string, V, Mesh)>(); foreach (var q in Bake.Extra().Select(Arsenal.Shod)) { if (Wears(q.Item1) && want.Any(w => w.Split('+').Contains(q.Item1) || Regex.IsMatch(w, @"^a\d+$") && Regex.IsMatch(q.Item1, "^" + w + @"\D"))) g.Add(q); if (q.Item1 == "lamp") break; } /* what comes after it needs the whole helicopter */ Seen = new byte[4][]; All(dir, g.Select(q => (q.Item1, q.Item3)).ToArray()); Console.WriteLine($"{sw.Elapsed.TotalSeconds:f1}s painted");
        var by = g.ToDictionary(q => q.Item1, q => q); foreach (var spec in want)
        {
            var m = new Mesh(); var uv = new List<V2>(); var sheet = Seen[Sheet(spec)]; var keys = spec.Split('+'); void Put(string k, V at, bool turn = false) { m.Add(turn ? by[k].Item3.Map(p => new V(-p.X, p.Y, -p.Z) + at) : by[k].Item3.Map(p => p + at)); uv.AddRange(Of(k)); }
            foreach (var k in keys) { Put(k, by[k].Item2 - (k == keys[0] ? by[k].Item2 : V.Zero)); if (k == "a1") Put("a1spin", Arsenal.Spin1); if (k == "a3") Put("a3spin", Arsenal.Spin3); if (Arsenal.Seats.TryGetValue(k, out var seats) && by.ContainsKey(k + "m")) foreach (var s in seats) Put(k + "m", s, k == "a17"); }
            var tree = new Bvh(m); tree.Freeze(); var (lo, hi) = m.Bounds(); var mid = (lo + hi) / 2; float size = (hi - lo).Length(); const int W = 800, H = 440; var pic = new byte[W * H * 4]; var sun = V.Normalize(new V(.55f, .75f, .35f)); var eye = mid + V.Normalize(new V(1.05f, .22f, .75f)) * size * 1.12f; var f = V.Normalize(mid - eye); var r = V.Normalize(V.Cross(V.UnitY, f)); var u = V.Cross(f, r); float tan = MathF.Tan(34 * MathF.PI / 360);
            Parallel.For(0, H, y => { for (int x = 0; x < W; x++)
            {
                var sum = V.Zero; for (int s = 0; s < 4; s++)
                {
                    float sx = (x + .25f + .5f * (s & 1) - W / 2f) / (H / 2f), sy = -(y + .25f + .5f * (s >> 1) - H / 2f) / (H / 2f); var d = V.Normalize(f + (r * sx + u * sy) * tan); float t = tree.Hit(eye, d, 1e4f, false, out int q); if (q < 0) { sum += new V(.50f, .56f, .62f); continue; }
                    V a = m.P[m.T[3 * q]], b = m.P[m.T[3 * q + 1]], c = m.P[m.T[3 * q + 2]], pt = eye + d * t, nn = V.Cross(b - a, c - a); float ar = nn.LengthSquared(); var n = V.Normalize(nn); float wb = V.Dot(V.Cross(pt - a, c - a), nn) / ar, wc = V.Dot(V.Cross(b - a, pt - a), nn) / ar; V col; float gl = .3f; var ua = uv[3 * q];
                    if (float.IsNaN(ua.X)) col = Bake.Tint(m.M[q]) * .59f; else { var z = ua + (uv[3 * q + 1] - ua) * wb + (uv[3 * q + 2] - ua) * wc; int i = 4 * (Math.Clamp((int)((1 - z.Y) * N), 0, N - 1) * N + Math.Clamp((int)(z.X * N), 0, N - 1)); col = new V(sheet[i], sheet[i + 1], sheet[i + 2]) / 255; }
                    col *= col; bool shade = tree.Hit(pt + n * 1e-3f, sun, 50, true, out _) < 50; float li = .42f + .20f * n.Y + (shade ? 0 : 1.5f * MathF.Max(0, V.Dot(n, sun))); var hv = V.Normalize(sun - d); float sp = shade ? 0 : .10f * MathF.Pow(MathF.Max(0, V.Dot(n, hv)), 24); col = col * li + new V(sp); sum += new V(MathF.Sqrt(col.X), MathF.Sqrt(col.Y), MathF.Sqrt(col.Z));
                }
                int o = 4 * (y * W + x); pic[o] = (byte)Math.Clamp(sum.X * 63.7f, 0, 255); pic[o + 1] = (byte)Math.Clamp(sum.Y * 63.7f, 0, 255); pic[o + 2] = (byte)Math.Clamp(sum.Z * 63.7f, 0, 255); pic[o + 3] = 255;
            } });
            Png.Write($"{dir}/look_{keys[0]}.png", W, H, pic);
        }
        Console.WriteLine($"{sw.Elapsed.TotalSeconds:f1}s");
    }
}
