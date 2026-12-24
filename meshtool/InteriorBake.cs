using V = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;

// Fills the two sheets: for every point of the light mesh, looks up the full model beside it, then paints.
static partial class Interior
{
    public class Sheet { public int N; public byte[] rgb, nrm, mask; public int[] tri; public float[] hgt; }
    public static Sheet[] sheets;
    public struct At { public V p, n, low; public int tri, lt, finish, part, panel; public float px, py, rise, face, a, b, ao, edge, seam; } // place, normal of the full model, normal of the light one; place on its panel and height above the plate; place on its chart
    public struct Coat { public V c; public float metal, gloss, h; } // colour 0..255, height in metres

    static readonly V[] ball = Enumerable.Range(0, 28).Select(i => { float u = (i + .5f) / 28, a = i * 2.39996323f, r = MathF.Sqrt(u); return new V(r * MathF.Cos(a), r * MathF.Sin(a), MathF.Sqrt(1 - u)); }).ToArray(); // spread evenly under a cosine
    static void Basis(V n, out V t, out V b) { t = V.Normalize(V.Cross(MathF.Abs(n.Y) < .9f ? V.UnitY : V.UnitX, n)); b = V.Cross(n, t); }
    public static Sheet BakeSheet(int s, int N)
    {
        var o = new Sheet { N = N, rgb = new byte[N * N * 3], nrm = new byte[N * N * 3], mask = new byte[N * N * 3], tri = new int[N * N], hgt = new float[N * N] }; Array.Fill(o.tri, -1); var bu = new float[N * N]; var bv = new float[N * N]; var gap = new float[N * N]; Array.Fill(gap, 9f);
        var mine = charts.Where(c => c.sheet == s).ToArray();
        Parallel.ForEach(mine, c =>
        {
            foreach (var t in c.tris)
            {
                V2 a = low.uv[3 * t] * N, b = low.uv[3 * t + 1] * N, d = low.uv[3 * t + 2] * N; float det = (b.X - a.X) * (d.Y - a.Y) - (d.X - a.X) * (b.Y - a.Y); if (MathF.Abs(det) < 1e-9f) continue; const float m = 1.6f;
                int x0 = Math.Max(0, (int)(MathF.Min(a.X, MathF.Min(b.X, d.X)) - m)), x1 = Math.Min(N - 1, (int)(MathF.Max(a.X, MathF.Max(b.X, d.X)) + m)), y0 = Math.Max(0, (int)(MathF.Min(a.Y, MathF.Min(b.Y, d.Y)) - m)), y1 = Math.Min(N - 1, (int)(MathF.Max(a.Y, MathF.Max(b.Y, d.Y)) + m));
                float lab = (b - a).Length(), lbd = (d - b).Length(), lda = (a - d).Length(), abs = MathF.Abs(det);
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                {
                    float px = x + .5f - a.X, py = y + .5f - a.Y, u = (px * (d.Y - a.Y) - (d.X - a.X) * py) / det, v = ((b.X - a.X) * py - px * (b.Y - a.Y)) / det, w = 1 - u - v;
                    float o1 = -w * abs / MathF.Max(lbd, 1e-6f), o2 = -u * abs / MathF.Max(lda, 1e-6f), o3 = -v * abs / MathF.Max(lab, 1e-6f), far = MathF.Max(0, MathF.Max(o1, MathF.Max(o2, o3))); if (far > m) continue; int i = y * N + x; if (far >= gap[i]) continue; // a little past the edge, so nothing bleeds in from outside
                    gap[i] = far; o.tri[i] = t; bu[i] = u; bv[i] = v;
                }
            }
        });
        var at = new At[N * N]; float reach0 = .0032f;
        Parallel.For(0, N, y => { for (int x = 0; x < N; x++)
        {
            int i = y * N + x, t = o.tri[i]; if (t < 0) continue; float u = bu[i], v = bv[i], w = 1 - u - v; var c = charts[low.chart[t]]; ref At e = ref at[i];
            var p = low.P[low.T[3 * t]] * w + low.P[low.T[3 * t + 1]] * u + low.P[low.T[3 * t + 2]] * v; float cu = Math.Clamp(u, 0, 1), cv = Math.Clamp(v, 0, 1), cw = Math.Clamp(w, 0, 1); var n = V.Normalize(low.cn[3 * t] * cw + low.cn[3 * t + 1] * cu + low.cn[3 * t + 2] * cv); var fn = V.Normalize(low.N(t));
            float reach = low.P[low.T[3 * t]].Z < .74f && c.sheet == 1 ? .006f : reach0; float from = reach, best = 9; int hit = -1; for (int k = 0; k < 5; k++) { float h = highTree.Hit(p + fn * from, -fn, from + reach, false, out int q); if (q < 0) break; float off = from - h; if (V.Dot(V.Normalize(highAll.N(q)), fn) > .15f && MathF.Abs(off) < MathF.Abs(best)) { best = off; hit = q; } from = off - 2e-5f; if (from < -reach) break; }
            e.low = n; e.tri = hit; e.lt = t; e.part = low.part[t]; e.a = V.Dot(p, c.R); e.b = V.Dot(p, c.U); e.panel = -1;
            if (hit >= 0) { p += fn * best; Bary(hit, p, out float g0, out float g1, out float g2); e.n = V.Normalize(highN[3 * hit] * g0 + highN[3 * hit + 1] * g1 + highN[3 * hit + 2] * g2); e.finish = highAll.M[hit]; } else { e.n = n; e.finish = low.M[t]; }
            e.p = p; e.panel = BoxOf(p, e.n); if (e.panel >= 0) { var f = panels[e.panel]; e.face = V.Dot(e.n, f.N); var q = f.At(p); e.px = q.X; e.py = q.Y; e.rise = f.Height(p) - f.Base(q.X, q.Y); }
        } });
        // light reaching each place, and whether an edge is near: worked out on every second point and spread
        int H = N / 2; var ao = new float[H * H]; var ed = new float[H * H]; var se = new float[H * H]; Array.Fill(ao, -1);
        Parallel.For(0, H, y => { for (int x = 0; x < H; x++)
        {
            int i = -1; for (int k = 0; k < 4 && i < 0; k++) { int j = (2 * y + (k >> 1)) * N + 2 * x + (k & 1); if (o.tri[j] >= 0 && gap[j] <= .8f) i = j; } if (i < 0) for (int k = 0; k < 4 && i < 0; k++) { int j = (2 * y + (k >> 1)) * N + 2 * x + (k & 1); if (o.tri[j] >= 0) i = j; } if (i < 0) continue;
            ref At e = ref at[i]; Basis(e.n, out var tx, out var ty); float spin = ((x * 7 + y * 13) % 16) * .3927f, cs = MathF.Cos(spin), sn = MathF.Sin(spin), open = 0; var from = e.p + e.n * (s == 1 ? 2.2e-3f : 4e-4f); // two skins of the frames lie almost on each other
            foreach (var d in ball) { var r = tx * (d.X * cs - d.Y * sn) + ty * (d.X * sn + d.Y * cs) + e.n * d.Z; float h = highTree.Hit(from, r, .35f, false, out _); open += h >= .35f ? 1 : MathF.Pow(h / .35f, .7f); } ao[y * H + x] = open / ball.Length;
            float edge = 0, seam = 0; var fn = e.tri >= 0 ? V.Normalize(highAll.N(e.tri)) : e.n; for (int k = 0; k < 8; k++) { float g = k * .7854f + spin; var r = tx * MathF.Cos(g) + ty * MathF.Sin(g); float sz = k % 2 == 0 ? .0011f : .0022f; var q = e.p + fn * (sz * .30f); var dir = V.Normalize(r * sz - fn * (sz * .62f)); float h = highTree.Hit(q, dir, sz * 1.6f, true, out _); if (h >= sz * 1.6f) edge += .125f; dir = V.Normalize(r + fn * .35f); if (highTree.Hit(q, dir, sz * 1.8f, true, out _) < sz * 1.8f) seam += .125f; } ed[y * H + x] = edge; se[y * H + x] = seam;
        } });
        for (int pass = 0; pass < 3; pass++) { var was = (float[])ao.Clone(); Parallel.For(0, H, y => { for (int x = 0; x < H; x++) if (was[y * H + x] < 0) { float sum = 0; int c = 0; for (int dy = -1; dy < 2; dy++) for (int dx = -1; dx < 2; dx++) { int u = x + dx, v = y + dy; if (u >= 0 && v >= 0 && u < H && v < H && was[v * H + u] >= 0) { sum += was[v * H + u]; c++; } } if (c > 0) ao[y * H + x] = sum / c; } }); }
        { var was = (float[])ao.Clone(); int Ch(int x, int y) { for (int k = 0; k < 4; k++) { int j = o.tri[(2 * y + (k >> 1)) * N + 2 * x + (k & 1)]; if (j >= 0) return low.chart[j]; } return -1; } Parallel.For(1, H - 1, y => { for (int x = 1; x < H - 1; x++) { int c = Ch(x, y); if (c < 0) continue; float sum = 0, sw = 0; for (int dy = -1; dy < 2; dy++) for (int dx = -1; dx < 2; dx++) if (was[(y + dy) * H + x + dx] >= 0 && Ch(x + dx, y + dy) == c) { float w = dx == 0 && dy == 0 ? 2 : 1; sum += w * was[(y + dy) * H + x + dx]; sw += w; } if (sw > 0) ao[y * H + x] = sum / sw; } }); }
        float Pick(float[] f, int x, int y, int tri) { float fx = (x - .5f) / 2, fy = (y - .5f) / 2; int x0 = (int)MathF.Floor(fx), y0 = (int)MathF.Floor(fy); float sum = 0, sw = 0; for (int k = 0; k < 4; k++) { int u = x0 + (k & 1), v = y0 + (k >> 1); if (u < 0 || v < 0 || u >= H || v >= H || ao[v * H + u] < 0) continue; int j = o.tri[2 * v * N + 2 * u]; if (j < 0) j = o.tri[(2 * v + 1) * N + 2 * u + 1]; if (j >= 0 && low.chart[j] != low.chart[tri]) continue; float w = ((k & 1) == 1 ? fx - x0 : 1 - fx + x0) * ((k >> 1) == 1 ? fy - y0 : 1 - fy + y0) + .001f; sum += w * f[v * H + u]; sw += w; } return sw > 0 ? sum / sw : MathF.Max(0, f[Math.Min(y / 2, H - 1) * H + Math.Min(x / 2, H - 1)]); }
        var coat = new Coat[N * N];
        Parallel.For(0, N, y => { for (int x = 0; x < N; x++) { int i = y * N + x; if (o.tri[i] < 0) continue; at[i].ao = Pick(ao, x, y, o.tri[i]); at[i].edge = Pick(ed, x, y, o.tri[i]); at[i].seam = Pick(se, x, y, o.tri[i]); coat[i] = Paint(at[i]); } });
        Parallel.For(0, N, y => { for (int x = 0; x < N; x++)
        {
            int i = y * N + x, t = o.tri[i]; if (t < 0) continue; var c = charts[low.chart[t]]; float step = 4096f / N / c.S; ref At e = ref at[i];
            float G(int j, int k, int sgn) => o.tri[j] >= 0 && low.chart[o.tri[j]] == low.chart[t] ? (coat[j].h - coat[i].h) * sgn : 0; int xa = Math.Max(x - 1, 0), xb = Math.Min(x + 1, N - 1), ya = Math.Max(y - 1, 0), yb = Math.Min(y + 1, N - 1);
            float da = (G(y * N + xb, 0, 1) + G(y * N + xa, 0, -1)) / (2 * step), db = (G(ya * N + x, 0, 1) + G(yb * N + x, 0, -1)) / (2 * step);
            var nl = e.low; var T = V.Normalize(c.R - nl * V.Dot(c.R, nl)); var B = V.Cross(nl, T); if (V.Dot(B, c.U) < 0) B = -B; var nn = new V(V.Dot(e.n, T), V.Dot(e.n, B), MathF.Max(.12f, V.Dot(e.n, nl))); nn = V.Normalize(V.Normalize(nn) - new V(da, db, 0));
            for (int k = 0; k < 3; k++) { o.nrm[3 * i + k] = (byte)Math.Clamp(127.5f + 127.5f * nn[k] + .5f, 0, 255); o.rgb[3 * i + k] = (byte)Math.Clamp(coat[i].c[k] + .5f, 0, 255); }
            o.mask[3 * i] = (byte)Math.Clamp(coat[i].metal * 255, 0, 255); o.mask[3 * i + 1] = (byte)Math.Clamp((.16f + .84f * MathF.Pow(e.ao, .8f)) * 255, 0, 255); o.mask[3 * i + 2] = (byte)Math.Clamp(coat[i].gloss * 255, 0, 255);
        } });
        // let the colours run over the gaps between charts, so the smaller versions of the picture stay clean
        var full = o.tri.Select(t => t >= 0).ToArray(); for (int pass = 0; pass < 6; pass++) { var next = (bool[])full.Clone(); Parallel.For(0, N, y => { for (int x = 0; x < N; x++) { int i = y * N + x; if (full[i]) continue; for (int k = 0; k < 4; k++) { int u = x + (k == 0 ? 1 : k == 1 ? -1 : 0), v = y + (k == 2 ? 1 : k == 3 ? -1 : 0); if (u < 0 || v < 0 || u >= N || v >= N || !full[v * N + u]) continue; int j = v * N + u; for (int q = 0; q < 3; q++) { o.rgb[3 * i + q] = o.rgb[3 * j + q]; o.nrm[3 * i + q] = o.nrm[3 * j + q]; o.mask[3 * i + q] = o.mask[3 * j + q]; } next[i] = true; break; } } }); full = next; }
        Parallel.For(0, N * N, i => { if (!full[i]) { o.nrm[3 * i] = o.nrm[3 * i + 1] = 128; o.nrm[3 * i + 2] = 255; o.rgb[3 * i] = o.rgb[3 * i + 1] = o.rgb[3 * i + 2] = 40; o.mask[3 * i + 1] = 200; o.mask[3 * i + 2] = 60; } });
        return o;
    }
    static int BoxOf(V c, V n) { int best = -1; float d = -9; for (int i = 0; i < panels.Count; i++) { var p = panels[i]; var q = p.At(c); float h = p.Height(c); if (q.X < p.w0 || q.X > p.w1 || q.Y < p.h0 || q.Y > p.h1 || h < p.lo || h > p.hi) continue; float v = V.Dot(n, p.N); if (p.name.Length == 5 && p.name.StartsWith("dash") && MathF.Abs(c.X) < .2505f) v -= .5f; /* the sloping side boards begin a quarter of a metre out; the plate beside the big screen slopes too and was taken for one of them */ if (v > d) { d = v; best = i; } } return d > -.2f ? best : -1; }
    // which triangles of the full model hang together: a hood, a plate and a board are each one piece, whatever box they stand in
    static int[] shell; static void FindShells() { var id = new Dictionary<(int, int, int), int>(); int Of(V p) { var k = ((int)MathF.Round(p.X * 1e5f), (int)MathF.Round(p.Y * 1e5f), (int)MathF.Round(p.Z * 1e5f)); if (!id.TryGetValue(k, out int i)) id[k] = i = id.Count; return i; } var at = highAll.P.Select(Of).ToArray(); var up = Enumerable.Range(0, id.Count).ToArray(); int Root(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; } for (int t = 0; t < highAll.Tris; t++) for (int k = 1; k < 3; k++) up[Root(at[highAll.T[3 * t]])] = Root(at[highAll.T[3 * t + k]]); shell = new int[highAll.Tris]; for (int t = 0; t < highAll.Tris; t++) shell[t] = Root(at[highAll.T[3 * t]]); }
    static void Bary(int t, V p, out float a, out float b, out float c) { V p0 = highAll.P[highAll.T[3 * t]], e1 = highAll.P[highAll.T[3 * t + 1]] - p0, e2 = highAll.P[highAll.T[3 * t + 2]] - p0, d = p - p0; float d00 = V.Dot(e1, e1), d01 = V.Dot(e1, e2), d11 = V.Dot(e2, e2), d20 = V.Dot(d, e1), d21 = V.Dot(d, e2), q = d00 * d11 - d01 * d01; if (MathF.Abs(q) < 1e-20f) { a = 1; b = c = 0; return; } b = Math.Clamp((d11 * d20 - d01 * d21) / q, 0, 1); c = Math.Clamp((d00 * d21 - d01 * d20) / q, 0, 1); a = Math.Clamp(1 - b - c, 0, 1); }

    public static void Write(string dir)
    {
        string[] n = { "Panels", "Cabin", "Racks" }; Parallel.For(0, Sheets * 3, k =>
        {
            var s = sheets[k / 3]; int N = s.N; if (k % 3 < 2) { var src = k % 3 == 0 ? s.rgb : s.nrm; var b = new byte[N * N * 4]; for (int i = 0; i < N * N; i++) { b[4 * i] = src[3 * i]; b[4 * i + 1] = src[3 * i + 1]; b[4 * i + 2] = src[3 * i + 2]; b[4 * i + 3] = 255; } Png.Write($"{dir}/BT_{n[k / 3]}{(k % 3 == 0 ? "" : "Normal")}.png", N, N, b); return; }
            int M = N / 2; var m = new byte[M * M * 4]; Parallel.For(0, M, y => { for (int x = 0; x < M; x++) for (int q = 0; q < 3; q++) { int v = 0; for (int j = 0; j < 4; j++) v += s.mask[3 * ((2 * y + (j >> 1)) * N + 2 * x + (j & 1)) + q]; m[4 * (y * M + x) + (q == 2 ? 3 : q)] = (byte)(v / 4); } }); Png.Write($"{dir}/BT_{n[k / 3]}Mask.png", M, M, m); // red metal, green open to light, alpha gloss
        });
    }
    // The finished thing as the eye will meet it, sun through the windows and a dim sky: no game needed.
    // the glowing parts over it, if `meshtool litdump` has left them beside the pictures: this shows a lamp that hangs in the air or misses its window
    static Bvh litTree; static Mesh litMesh; static List<V2> litUv; static byte[] litPx; static int litN;
    public static void Lamps(string dir) { if (!File.Exists(dir + "/lit.bin")) return; litMesh = new Mesh(); litUv = new(); using var r = new BinaryReader(File.OpenRead(dir + "/lit.bin")); while (r.BaseStream.Position < r.BaseStream.Length) { litMesh.T.Add(litMesh.P.Count); litMesh.P.Add(new V(r.ReadSingle(), r.ReadSingle(), r.ReadSingle())); litUv.Add(new V2(r.ReadSingle(), r.ReadSingle())); if (litMesh.P.Count % 3 == 0) litMesh.M.Add(0); } litTree = new Bvh(litMesh); litTree.Freeze(); using var b = new System.Drawing.Bitmap(dir + "/lamps.png"); litN = b.Width; litPx = new byte[litN * litN * 3]; for (int y = 0; y < litN; y++) for (int x = 0; x < litN; x++) { var c = b.GetPixel(x, y); int i = 3 * (y * litN + x); litPx[i] = c.R; litPx[i + 1] = c.G; litPx[i + 2] = c.B; } }
    static bool Lamp(V eye, V d, float before, out V c) { c = default; if (litTree == null) return false; float t = litTree.Hit(eye, d, before, false, out int q); if (q < 0 || t >= before) return false; var p = eye + d * t; V p0 = litMesh.P[3 * q], e1 = litMesh.P[3 * q + 1] - p0, e2 = litMesh.P[3 * q + 2] - p0, v = p - p0; float d00 = V.Dot(e1, e1), d01 = V.Dot(e1, e2), d11 = V.Dot(e2, e2), d20 = V.Dot(v, e1), d21 = V.Dot(v, e2), det = d00 * d11 - d01 * d01, b = (d11 * d20 - d01 * d21) / det, g = (d00 * d21 - d01 * d20) / det; var uv = litUv[3 * q] * (1 - b - g) + litUv[3 * q + 1] * b + litUv[3 * q + 2] * g; int i = 3 * (Math.Clamp((int)((1 - uv.Y) * litN), 0, litN - 1) * litN + (((int)(uv.X * litN)) % litN + litN) % litN); c = new V(litPx[i], litPx[i + 1], litPx[i + 2]) / 255; return true; }
    public static void Look(string file, V eye, V look, float fov, int w, int h, Bvh tree, bool night = false)
    {
        var f = V.Normalize(look - eye); var r = V.Normalize(V.Cross(V.UnitY, f)); var u = V.Cross(f, r); float k = MathF.Tan(fov * MathF.PI / 360); var px = new byte[w * h * 4]; var sun = V.Normalize(new V(.35f, .62f, .70f));
        foreach (var pk in (Environment.GetEnvironmentVariable("PICK") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)) { var xy = pk.Split(','); float sx = (int.Parse(xy[0]) - w / 2f) / (h / 2f), sy = -(int.Parse(xy[1]) - h / 2f) / (h / 2f); var d = V.Normalize(f + (r * sx + u * sy) * k); float t = tree.Hit(eye, d, 40, false, out int q); if (q >= 0) { bool own = q < low.Tris; var M = own ? null : rest; V C(int j) => own ? low.P[low.T[3 * q + j]] : rest.P[rest.T[3 * (q - low.Tris) + j]]; Console.WriteLine($"  {Path.GetFileNameWithoutExtension(file)} pick {pk} n {V.Normalize(own ? low.N(q) : rest.N(q - low.Tris)):f2}: {(own ? parts[low.part[q]].name : "rest")} height {string.Join(" ", panels.Select(z => (z, z.At(eye + d * t), z.Height(eye + d * t))).Where(z => z.Item2.X > z.z.w0 && z.Item2.X < z.z.w1 && z.Item2.Y > z.z.h0 && z.Item2.Y < z.z.h1 && MathF.Abs(z.Item3) < .2f).Select(z => $"{z.z.name}:{z.Item3 * 1000:f0}({z.z.lo * 1000:f0}..{z.z.hi * 1000:f0})"))} finish {(own ? low.M[q] : rest.M[q - low.Tris])} triangle {q} at {eye + d * t:f3}: {C(0):f4} {C(1):f4} {C(2):f4}"); } }
        Parallel.For(0, h, y => { for (int x = 0; x < w; x++)
        {
            float sx = (x + .5f - w / 2f) / (h / 2f), sy = -(y + .5f - h / 2f) / (h / 2f); var d = V.Normalize(f + (r * sx + u * sy) * k); float t = tree.Hit(eye, d, 40, false, out int tri); var c = new V(.45f, .55f, .68f);
            if (tri >= low.Tris) { var rn = V.Normalize(rest.N(tri - low.Tris)); c = V.Dot(rn, d) > 0 ? new V(1, 0, 1) : new V(.10f, .30f, .12f) * (1.2f + rn.Y); }
            else if (tri >= 0)
            {
                var p = eye + d * t; V p0 = low.P[low.T[3 * tri]], e1 = low.P[low.T[3 * tri + 1]] - p0, e2 = low.P[low.T[3 * tri + 2]] - p0, q = p - p0; float d00 = V.Dot(e1, e1), d01 = V.Dot(e1, e2), d11 = V.Dot(e2, e2), d20 = V.Dot(q, e1), d21 = V.Dot(q, e2), det = d00 * d11 - d01 * d01, b = (d11 * d20 - d01 * d21) / det, g = (d00 * d21 - d01 * d20) / det, a = 1 - b - g;
                var uv = low.uv[3 * tri] * a + low.uv[3 * tri + 1] * b + low.uv[3 * tri + 2] * g; var s = sheets[charts[low.chart[tri]].sheet]; int N = s.N; V Tex(byte[] m) { float fx = uv.X * N - .5f, fy = uv.Y * N - .5f; int x0 = (int)MathF.Floor(fx), y0 = (int)MathF.Floor(fy); var o = V.Zero; for (int j = 0; j < 4; j++) { int xx = Math.Clamp(x0 + (j & 1), 0, N - 1), yy = Math.Clamp(y0 + (j >> 1), 0, N - 1), i = 3 * (yy * N + xx); o += new V(m[i], m[i + 1], m[i + 2]) * (((j & 1) == 1 ? fx - x0 : 1 - fx + x0) * ((j >> 1) == 1 ? fy - y0 : 1 - fy + y0)); } return o / 255; }
                var col = Tex(s.rgb); var tn = Tex(s.nrm) * 2 - V.One; var mk = Tex(s.mask); col = new V(MathF.Pow(col.X, 2.2f), MathF.Pow(col.Y, 2.2f), MathF.Pow(col.Z, 2.2f)); var nl = V.Normalize(low.cn[3 * tri] * a + low.cn[3 * tri + 1] * b + low.cn[3 * tri + 2] * g); var ch = charts[low.chart[tri]]; var T = V.Normalize(ch.R - nl * V.Dot(ch.R, nl)); var B = V.Cross(nl, T); if (V.Dot(B, ch.U) < 0) B = -B; var n = V.Normalize(T * tn.X + B * tn.Y + nl * tn.Z);
                var amb = (new V(.42f, .47f, .55f) * (.75f + .35f * n.Y)) * mk.Y; float dif = MathF.Max(0, V.Dot(n, sun)); var fnl = V.Normalize(low.N(tri)); bool shade = V.Dot(fnl, sun) <= 0 || tree.Hit(p + fnl * 1.5e-3f, sun, 5, true, out _) < 5; var hv = V.Normalize(sun - d); float gl = mk.Z, pw = MathF.Pow(2, 1 + 9 * gl), sp = shade ? 0 : MathF.Pow(MathF.Max(0, V.Dot(n, hv)), pw) * (pw + 8) / 25 * dif; var spec = V.Lerp(new V(.04f), col, mk.X);
                var refl = d - n * 2 * V.Dot(d, n); float sky = MathF.Max(0, refl.Y * .5f + .5f) * mk.Y * mk.Y * gl; c = col * (1 - mk.X) * (amb + (shade ? V.Zero : new V(2.3f, 2.2f, 2.0f) * dif)) + spec * (new V(2.2f) * sp + new V(.5f, .6f, .75f) * sky); if (V.Dot(V.Normalize(low.N(tri)), d) > 0) c = new V(1, 0, 1); c = c * 1.35f; c = new V(c.X / (1 + c.X * .25f), c.Y / (1 + c.Y * .25f), c.Z / (1 + c.Z * .25f)); c = new V(MathF.Pow(c.X, 1 / 2.2f), MathF.Pow(c.Y, 1 / 2.2f), MathF.Pow(c.Z, 1 / 2.2f));
            }
            if (Lamp(eye, d, tri >= 0 ? t : 40, out var glow)) c = glow;
            int o1 = 4 * (y * w + x); for (int j = 0; j < 3; j++) px[o1 + j] = (byte)Math.Clamp(c[j] * 255, 0, 255); px[o1 + 3] = 255;
        } });
        Png.Write(file, w, h, px);
    }
}
