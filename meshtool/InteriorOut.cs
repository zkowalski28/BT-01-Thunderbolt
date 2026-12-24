using System.Drawing; using System.Drawing.Imaging;
using V = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;

// Hands the cockpit to Unity: baked/interior.bin, read by CockpitBuild.cs.
static partial class Interior
{
    // pivot, corners (place, normal, tangent, picture place), then one triangle list for each sheet it uses
    static void Put(BinaryWriter w, string name, V pivot, List<(V p, V n, V t, float s, V2 uv, int sheet)> c)
    {
        var map = new Dictionary<(V, V, V2), int>(); var v = new List<(V p, V n, V t, float s, V2 uv, int sheet)>(); var subs = new SortedDictionary<int, List<int>>(); static float R(float f, float k) => MathF.Round(f * k) / k;
        foreach (var x in c) { var key = (x.p, new V(R(x.n.X, 500), R(x.n.Y, 500), R(x.n.Z, 500)), new V2(R(x.uv.X, 65536), R(x.uv.Y, 65536))); if (!map.TryGetValue(key, out int i)) { map[key] = i = v.Count; v.Add(x); } if (!subs.TryGetValue(x.sheet, out var l)) subs[x.sheet] = l = new(); l.Add(i); }
        w.Write(name); w.Write(pivot.X); w.Write(pivot.Y); w.Write(pivot.Z); w.Write(v.Count); foreach (var x in v) { var p = x.p - pivot; w.Write(p.X); w.Write(p.Y); w.Write(p.Z); w.Write(x.n.X); w.Write(x.n.Y); w.Write(x.n.Z); w.Write(x.t.X); w.Write(x.t.Y); w.Write(x.t.Z); w.Write(x.s); w.Write(x.uv.X); w.Write(1 - x.uv.Y); }
        w.Write(subs.Count); foreach (var (s, l) in subs) { w.Write(s); w.Write(l.Count); foreach (var i in l) w.Write(i); } Console.WriteLine($"  out {name,-18} {c.Count / 3,6} triangles {v.Count,6} vertices, sheets {string.Join(" ", subs.Keys)}");
    }
    public static void Export(string dir)
    {
        using var w = new BinaryWriter(File.Create(dir + "/interior.bin")); w.Write("BTINSIDE1"); var lm = new Mesh { P = low.P, T = low.T, M = low.M }; var tree = new Bvh(lm); tree.Freeze();
        for (int k = 0; k < parts.Count; k++)
        {
            var c = new List<(V, V, V, float, V2, int)>(); for (int t = 0; t < low.Tris; t++) if (low.part[t] == k) { var ch = charts[low.chart[t]]; for (int q = 0; q < 3; q++) { var n = low.cn[3 * t + q]; var T = V.Normalize(ch.R - n * V.Dot(ch.R, n)); float s = V.Dot(V.Cross(n, T), ch.U) < 0 ? -1 : 1; c.Add((low.P[low.T[3 * t + q]], n, T, s, low.uv[3 * t + q], ch.sheet)); } } Put(w, parts[k].name, parts[k].pivot, c);
            // from afar: a rough version, every triangle in the one colour found at its middle
            var name = parts[k].name; if (name is not ("cabin_in" or "roof_in" or "noseframe_in" or "door_L_in" or "door_R_in" or "cabinfit_in")) continue; var far = Simplify.Run(Simplify.Run(parts[k].high.Weld(1e-5f, out _, out _), .004f), 1, 0, p => p.Z < .74f && p.Z > .60f ? .030f : .012f).Weld(1e-5f, out _, out _); var fn = Smooth(far.P, far.T, 50); var d = new List<(V, V, V, float, V2, int)>(); V2 last = new(.5f, .5f); int ls = 1;
            for (int t = 0; t < far.Tris; t++) { var mid = far.C(t); var n = far.N(t); float l = n.Length(); if (l < 1e-9f) continue; n /= l; int hit = -1; float best = 9; foreach (float s in new[] { 1f, -1f }) { float h = tree.Hit(mid - n * s * .001f, n * s, .08f, false, out int q); if (q >= 0 && h < best && V.Dot(low.N(q), n) > 0) { best = h; hit = q; } } if (hit >= 0) { last = (low.uv[3 * hit] + low.uv[3 * hit + 1] + low.uv[3 * hit + 2]) / 3; ls = charts[low.chart[hit]].sheet; } Basis(n, out var T, out _); for (int q = 0; q < 3; q++) d.Add((far.P[far.T[3 * t + q]], fn[3 * t + q], T, 1, last, ls)); }
            Put(w, name + "_far", parts[k].pivot, d);
        }
        Legends(w, dir); w.Write("");
    }
    // The lettering once more as light: small quads a hair above the panels, black where nothing shines. The plugin turns them on at night.
    static void Legends(BinaryWriter w, string dir)
    {
        const int N = 2048; var all = panels.SelectMany(p => p.lit.Select(r => (p, r: Rectangle.Round(RectangleF.Intersect(r, new RectangleF(0, 0, p.W, p.H)))))).Where(x => x.r.Width > 2 && x.r.Height > 2).OrderByDescending(x => x.r.Height).ToList(); float k = 1; List<(int x, int y)> at;
        while (true) { at = new(); int x = 2, y = 2, row = 0; bool ok = true; foreach (var (_, r) in all) { int a = (int)MathF.Ceiling(r.Width * k), b = (int)MathF.Ceiling(r.Height * k); if (x + a + 2 > N) { x = 2; y += row + 2; row = 0; } if (y + b + 2 > N) { ok = false; break; } at.Add((x, y)); x += a + 2; row = Math.Max(row, b); } if (ok) break; k *= .96f; }
        using var sheet = new Bitmap(N, N, PixelFormat.Format32bppArgb); using (var g = Graphics.FromImage(sheet)) { g.Clear(Color.Black); g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; for (int i = 0; i < all.Count; i++) { var (p, r) = all[i]; g.DrawImage(p.glow, new Rectangle(at[i].x, at[i].y, (int)MathF.Ceiling(r.Width * k), (int)MathF.Ceiling(r.Height * k)), r, GraphicsUnit.Pixel); } } sheet.Save(dir + "/BT_Legends.png", ImageFormat.Png);
        foreach (var group in new[] { ("legends", false), ("legends_roof", true) })
        {
            var c = new List<(V, V, V, float, V2, int)>(); for (int i = 0; i < all.Count; i++)
            {
                var (p, r) = all[i]; if (p.name == "overhead" != group.Item2) continue; float K = Panel.K * 1000f, x0 = p.w0 + r.X / K, x1 = p.w0 + r.Right / K, y1 = p.h1 - r.Y / K, y0 = p.h1 - r.Bottom / K; float Z(float a, float b) { float s = -9; for (int j = -2; j < 3; j++) for (int q = -2; q < 3; q++) { int u = p.Px(a + j * .0004f, b + q * .0004f); if (p.tri[u] >= 0) s = MathF.Max(s, p.z[u]); } return s; }
                float mz = Z((x0 + x1) / 2, (y0 + y1) / 2); V Q(float a, float b) { float z = Z(a, b); if (MathF.Abs(z - mz) > .006f) z = mz; return p.O + p.R * a + p.U * b + p.N * (z + .0006f); } var q4 = new[] { Q(x0, y0), Q(x0, y1), Q(x1, y1), Q(x1, y0) }; float u0 = at[i].x / (float)N, u1 = u0 + MathF.Ceiling(r.Width * k) / N, v0 = at[i].y / (float)N, v1 = v0 + MathF.Ceiling(r.Height * k) / N; var uv = new[] { new V2(u0, v1), new V2(u0, v0), new V2(u1, v0), new V2(u1, v1) }; var o = V.Dot(V.Cross(q4[1] - q4[0], q4[2] - q4[0]), p.N) > 0 ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 }; foreach (int j in o) c.Add((q4[j], p.N, p.R, -1, uv[j], 9));
            }
            Put(w, group.Item1, group.Item2 ? new V(0, .7f, 1.4f) : new V(0, .1f, 1.8f), c);
        }
        Console.WriteLine($"legends at {k * Panel.K:f1} pixels per mm");
    }
}
