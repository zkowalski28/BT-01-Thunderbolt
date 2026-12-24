using V = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;

// The light cockpit mesh, cut into flat charts and laid out on three sheets: 0 the panels in front and beside the pilot, 1 walls, seats and frames, 2 the panels overhead and behind.
static partial class Interior
{
    public const int Sheets = 3, Cells = 1024, Cell = 4; // the layout is done on 4-pixel cells of a 4096 sheet
    public class Low { public List<V> P = new(); public List<int> T = new(), M = new(), part = new(), chart = new(); public V[] cn; public V2[] uv; public int Tris => T.Count / 3; public V N(int t) => V.Cross(P[T[3 * t + 1]] - P[T[3 * t]], P[T[3 * t + 2]] - P[T[3 * t]]); }
    public class Chart { public int id, part, sheet, panel = -1; public List<int> tris = new(); public V R, U, N; public float a0, b0, a1, b1, weight = 1; public int x, y; public float S; public ulong[][] mask; public int cw, ch; }
    public static Low low; public static List<Chart> charts; static Mesh highAll; static Bvh highTree; static V[] highN; static int[] highPart;

    // how far the light mesh may stray from the full one: least where a hand or an eye comes close, most in the quilting
    static float ErrAt(V p, string part)
    {
        if (part is not ("cabin_in" or "roof_in" or "noseframe_in" or "door_L_in" or "door_R_in")) return part == "headset_in" ? .0008f : .00025f; if (p.Z < .74f && p.Z > .60f && !(p.X > -.135f && p.X < .31f && p.Y > -.05f)) return .0013f;
        foreach (var f in panels) { var q = f.At(p); float h = f.Height(p); if (q.X > f.w0 && q.X < f.w1 && q.Y > f.h0 && q.Y < f.h1 && h > f.lo && h < f.hi) return f.name switch { "dash" or "dashL" or "dashR" => .00012f, "console" or "side" => .00018f, "overhead" => .00022f, "backwall" => .00028f, _ => .00030f }; }
        return p.Y < -.50f ? .0009f : .0005f;
    }
    public static void Lower()
    {
        low = new(); highAll = new(); var hp = new List<int>();
        for (int i = 0; i < parts.Count; i++) { highAll.Add(parts[i].high); for (int t = 0; t < parts[i].high.Tris; t++) hp.Add(i); } highPart = hp.ToArray();
        var made = new Mesh[parts.Count];
        Parallel.For(0, parts.Count, i =>
        {
            var w = parts[i].high.Weld(1e-5f, out _, out _); var tree = new Bvh(w); tree.Freeze(); made[i] = Simplify.Run(w, 1, 0, p => ErrAt(p, parts[i].name), (a, b, c) => Strays(tree, a, b, c), false).Weld(1e-6f, out _, out _); Console.WriteLine($"  {parts[i].name,-14} {w.Tris,6} -> {made[i].Tris,5}");
        });
        for (int i = 0; i < parts.Count; i++) { parts[i].low = made[i]; int b = low.P.Count; low.P.AddRange(made[i].P); foreach (var k in made[i].T) low.T.Add(k + b); low.M.AddRange(made[i].M); for (int t = 0; t < made[i].Tris; t++) low.part.Add(i); }
        highTree = new Bvh(highAll); highTree.Freeze(); highN = Smooth(highAll.P, highAll.T, 40); low.cn = Smooth(low.P, low.T, 38); Console.WriteLine($"cockpit: {highAll.Tris} triangles drawn again with {low.Tris}");
    }
    // one normal for every corner: neighbours within the crease angle, weighted by corner angle and joined by place
    static V[] Smooth(List<V> P, List<int> T, float crease)
    {
        int n = T.Count / 3; var fn = new V[n]; for (int t = 0; t < n; t++) { var x = V.Cross(P[T[3 * t + 1]] - P[T[3 * t]], P[T[3 * t + 2]] - P[T[3 * t]]); fn[t] = x / MathF.Max(x.Length(), 1e-20f); }
        var at = new Dictionary<(int, int, int), List<(int t, float a)>>(); (int, int, int) Key(V p) => ((int)MathF.Round(p.X * 20000), (int)MathF.Round(p.Y * 20000), (int)MathF.Round(p.Z * 20000)); var ang = new float[3 * n];
        for (int t = 0; t < n; t++) for (int k = 0; k < 3; k++) { var p = P[T[3 * t + k]]; var a = V.Normalize(P[T[3 * t + (k + 1) % 3]] - p); var b = V.Normalize(P[T[3 * t + (k + 2) % 3]] - p); float g = MathF.Acos(Math.Clamp(V.Dot(a, b), -1, 1)); var key = Key(p); if (!at.TryGetValue(key, out var l)) at[key] = l = new(); l.Add((t, float.IsNaN(g) ? 0 : g)); }
        var o = new V[3 * n]; float cs = MathF.Cos(crease * MathF.PI / 180); Parallel.For(0, n, t => { for (int k = 0; k < 3; k++) { var s = V.Zero; foreach (var (u, a) in at[Key(P[T[3 * t + k]])]) if (V.Dot(fn[u], fn[t]) > cs) s += fn[u] * a; float l = s.Length(); o[3 * t + k] = l > 1e-9f ? s / l : fn[t]; } }); return o;
    }
    // a triangle spanning a hole or bridging two things: its middle, or the middle of a side, has none of the original within reach
    static bool Strays(Bvh tree, V a, V b, V c)
    {
        if (MathF.Max((a - b).LengthSquared(), MathF.Max((b - c).LengthSquared(), (a - c).LengthSquared())) < .005f * .005f) return false; var n = V.Cross(b - a, c - a); if (n.LengthSquared() < 1e-16f) return false; n = V.Normalize(n);
        foreach (var p in new[] { (a + b + c) / 3, (a + b) / 2, (b + c) / 2, (a + c) / 2 }) { bool near = false; foreach (var r in new[] { n, V.UnitX, V.UnitY, V.UnitZ, V.Normalize(new V(1, 1, 1)), V.Normalize(new V(-1, 1, 1)), V.Normalize(new V(1, -1, 1)) }) { float h = tree.Hit(p - r * .0025f, r, .005f, false, out int q); if (q >= 0) { near = true; break; } } if (!near) return true; }
        return false;
    }
    static int PanelOf(V c, V n) { for (int i = 0; i < panels.Count; i++) { var p = panels[i]; if (V.Dot(n, p.N) < .72f) continue; var q = p.At(c); float h = p.Height(c); if (q.X > p.w0 && q.X < p.w1 && q.Y > p.h0 && q.Y < p.h1 && h > p.lo && h < p.hi) return i; } return -1; }
    // the sheet for a place: lettered panels get the fine ones
    static int SheetOf(V c) { foreach (var d in decals) { var q = c - d.o; if (!d.stencil && MathF.Abs(V.Dot(q, d.n)) < .0008f && MathF.Abs(V.Dot(q, d.r)) < d.w / 2 && MathF.Abs(V.Dot(q, d.u)) < d.h / 2) return 0; } foreach (var p in panels) { var q = p.At(c); float h = p.Height(c), X = (q.X - p.w0) * 2000, Y = (p.h1 - q.Y) * 2000; if (q.X < p.w0 || q.X > p.w1 || q.Y < p.h0 || q.Y > p.h1 || h < p.lo || h > p.hi) continue; switch (p.name) { case "backwall": if (X > 380 && h > .012f) return 2; break; case "overhead": if (X > 132 && X < 1070 && Y < 2640) return 2; break; case "mon1": if (X > 160 && X < 1110 && Y > 80) return 0; break; case "mon2": if (X > 110 && X < 750 && Y > 110 && Y < 632) return 0; break; case "side": if (X > 312 && X < 620 && Y < 1270) return 0; break; case "keys": if (Y > 20 && X > 36 && X < 800) return 0; break; case "console": if (Y > 30 && Y < 800) return 0; break; default: return 0; } } return 1; }
    public static void MakeCharts()
    {
        int n = low.Tris; var fn = new V[n]; var area = new float[n]; for (int t = 0; t < n; t++) { var x = low.N(t); float l = x.Length(); area[t] = l / 2; fn[t] = x / MathF.Max(l, 1e-20f); }
        var edges = new Dictionary<((int, int, int), (int, int, int)), List<int>>(); (int, int, int) Key(V p) => ((int)MathF.Round(p.X * 50000), (int)MathF.Round(p.Y * 50000), (int)MathF.Round(p.Z * 50000));
        for (int t = 0; t < n; t++) for (int k = 0; k < 3; k++) { var a = Key(low.P[low.T[3 * t + k]]); var b = Key(low.P[low.T[3 * t + (k + 1) % 3]]); var e = a.CompareTo(b) < 0 ? (a, b) : (b, a); if (!edges.TryGetValue(e, out var l)) edges[e] = l = new(); l.Add(t); }
        var near = new List<int>[n]; for (int t = 0; t < n; t++) near[t] = new(); foreach (var l in edges.Values) for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count; j++) if (low.part[l[i]] == low.part[l[j]]) { near[l[i]].Add(l[j]); near[l[j]].Add(l[i]); }
        var id = new int[n]; Array.Fill(id, -1); charts = new(); float dih = MathF.Cos(42 * MathF.PI / 180), cone = MathF.Cos(55 * MathF.PI / 180);
        foreach (int s in Enumerable.Range(0, n).OrderByDescending(t => area[t]))
        {
            if (id[s] >= 0) continue; var c = new Chart { id = charts.Count, part = low.part[s] }; charts.Add(c); var axis = fn[s]; var q = new PriorityQueue<int, float>(); q.Enqueue(s, 0); int home = PanelOf(low.P[low.T[3 * s]], fn[s]); if (home >= 0 && V.Dot(panels[home].N, fn[s]) > .97f) axis = panels[home].N;
            while (q.Count > 0) { int t = q.Dequeue(); if (id[t] >= 0) continue; id[t] = c.id; c.tris.Add(t); foreach (var u in near[t]) if (id[u] < 0 && V.Dot(fn[u], fn[t]) > dih && V.Dot(fn[u], axis) > cone) q.Enqueue(u, 1 - V.Dot(fn[u], axis)); }
            var m = V.Zero; float tot = 0; var mid = V.Zero; foreach (var t in c.tris) { m += fn[t] * area[t]; mid += (low.P[low.T[3 * t]] + low.P[low.T[3 * t + 1]] + low.P[low.T[3 * t + 2]]) / 3 * area[t]; tot += area[t]; } mid /= MathF.Max(tot, 1e-20f); m = m.Length() > 1e-12f ? V.Normalize(m) : axis;
            c.panel = PanelOf(mid, m); c.sheet = parts[c.part].name is "cyclic_in" or "collective_in" ? 0 : SheetOf(mid); if (c.sheet != 1 && parts[c.part].name is "cabin_in" or "roof_in" or "noseframe_in") { var lo = new V(9); var hi = new V(-9); foreach (var t in c.tris) for (int k = 0; k < 3; k++) { var p = low.P[low.T[3 * t + k]]; lo = V.Min(lo, p); hi = V.Max(hi, p); } if ((c.panel < 0 || V.Dot(m, panels[c.panel].N) < .7f) && (hi - lo).Length() > .07f) c.sheet = 1; } V up;
            if (c.panel >= 0 && V.Dot(m, panels[c.panel].N) > .97f) { m = panels[c.panel].N; up = panels[c.panel].U; }
            else
            {
                // lie as narrow as possible on the sheet
                up = MathF.Abs(m.Y) < .8f ? V.UnitY : V.UnitZ; var r0 = V.Normalize(V.Cross(up, -m)); var u0 = V.Cross(-m, r0); var pts = c.tris.SelectMany(t => new[] { low.P[low.T[3 * t]], low.P[low.T[3 * t + 1]], low.P[low.T[3 * t + 2]] }).Distinct().Select(p => new V2(V.Dot(p, r0), V.Dot(p, u0))).ToArray(); float best = 1e9f, turn = 0;
                for (int a = 0; a < 90; a += 3) { float cs = MathF.Cos(a * MathF.PI / 180), sn = MathF.Sin(a * MathF.PI / 180), x0 = 9, x1 = -9, y0 = 9, y1 = -9; foreach (var p in pts) { float x = p.X * cs + p.Y * sn, y = -p.X * sn + p.Y * cs; x0 = MathF.Min(x0, x); x1 = MathF.Max(x1, x); y0 = MathF.Min(y0, y); y1 = MathF.Max(y1, y); } float ar = (x1 - x0) * (y1 - y0); if (ar < best * .995f) { best = ar; turn = a * MathF.PI / 180; } }
                up = -r0 * MathF.Sin(turn) + u0 * MathF.Cos(turn);
            }
            c.N = m; c.R = V.Normalize(V.Cross(up, -m)); c.U = V.Cross(-m, c.R); c.a0 = c.b0 = 99; c.a1 = c.b1 = -99; foreach (var t in c.tris) for (int k = 0; k < 3; k++) { var p = low.P[low.T[3 * t + k]]; float a = V.Dot(p, c.R), b = V.Dot(p, c.U); c.a0 = MathF.Min(c.a0, a); c.a1 = MathF.Max(c.a1, a); c.b0 = MathF.Min(c.b0, b); c.b1 = MathF.Max(c.b1, b); }
            c.weight = Weight(c, mid, m);
        }
        low.chart = id.ToList(); Console.WriteLine($"charts: {charts.Count}, " + string.Join(", ", Enumerable.Range(0, Sheets).Select(s => $"sheet {s}: {charts.Count(c => c.sheet == s)} with {charts.Where(c => c.sheet == s).Sum(c => c.tris.Sum(t => area[t])):f2} m2")));
    }
    static float Weight(Chart c, V mid, V n)
    {
        if (c.panel >= 0 && V.Dot(n, panels[c.panel].N) > .8f) { var f = panels[c.panel]; if (f.name == "keys") return 1; if (f.name == "mon1" && (f.h1 - f.At(mid).Y) * 2000 < 300) return 1.5f; } // small lettering the crew leans in to read
        if (c.sheet != 1) return parts[c.part].name != "cabin_in" && parts[c.part].name != "roof_in" ? .55f : c.panel >= 0 && V.Dot(n, panels[c.panel].N) > .8f ? 1 : .45f; float k = 1; float d = (mid - new V(.35f, .45f, 1.72f)).Length(); if (d < .55f) k = 1.25f; if (mid.Y < -.55f) k = .8f; if (n.Y < -.6f && mid.Y < .3f) k = .5f; return k;
    }
    static bool Pack(int sheet, float px)
    {
        var grid = new ulong[Cells][]; for (int y = 0; y < Cells; y++) grid[y] = new ulong[Cells / 64 + 1]; var list = charts.Where(c => c.sheet == sheet).ToList();
        Parallel.ForEach(list, c =>
        {
            c.S = px * c.weight; const float pad = 2.6f; c.cw = (int)MathF.Ceiling(((c.a1 - c.a0) * c.S + 2 * pad) / Cell); c.ch = (int)MathF.Ceiling(((c.b1 - c.b0) * c.S + 2 * pad) / Cell); c.mask = new ulong[c.ch][]; for (int y = 0; y < c.ch; y++) c.mask[y] = new ulong[c.cw / 64 + 1];
            foreach (var t in c.tris)
            {
                Span<V2> q = stackalloc V2[3]; for (int k = 0; k < 3; k++) { var p = low.P[low.T[3 * t + k]]; q[k] = new((V.Dot(p, c.R) - c.a0) * c.S + pad, (c.b1 - V.Dot(p, c.U)) * c.S + pad); }
                int x0 = Math.Max(0, (int)((MathF.Min(q[0].X, MathF.Min(q[1].X, q[2].X)) - pad) / Cell)), x1 = Math.Min(c.cw - 1, (int)((MathF.Max(q[0].X, MathF.Max(q[1].X, q[2].X)) + pad) / Cell)), y0 = Math.Max(0, (int)((MathF.Min(q[0].Y, MathF.Min(q[1].Y, q[2].Y)) - pad) / Cell)), y1 = Math.Min(c.ch - 1, (int)((MathF.Max(q[0].Y, MathF.Max(q[1].Y, q[2].Y)) + pad) / Cell));
                float area = (q[1].X - q[0].X) * (q[2].Y - q[0].Y) - (q[2].X - q[0].X) * (q[1].Y - q[0].Y), sg = area < 0 ? -1 : 1;
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { bool hit = true; for (int k = 0; k < 3 && hit; k++) { var a = q[k]; var e = q[(k + 1) % 3] - a; float l = e.Length(); if (l < 1e-6f) continue; var m = new V2(-e.Y, e.X) * (sg / l); float reach = Cell / 2f * (MathF.Abs(m.X) + MathF.Abs(m.Y)) + pad * .8f; if (V2.Dot(new V2((x + .5f) * Cell, (y + .5f) * Cell) - a, m) < -reach) hit = false; } if (hit) c.mask[y][x >> 6] |= 1ul << (x & 63); }
            }
        });
        var start = new Dictionary<int, int>();
        foreach (var c in list.OrderByDescending(c => Math.Max(c.cw, c.ch)).ThenByDescending(c => c.cw * c.ch))
        {
            if (c.cw > Cells || c.ch > Cells) return false; int cls = Math.Max(c.cw, c.ch) <= 24 ? c.ch * 100 + c.cw : -1; int y = cls >= 0 ? start.GetValueOrDefault(cls) : 0; bool done = false; int first = y;
            again: for (; y + c.ch <= Cells && !done; y++) for (int x = 0; x + c.cw <= Cells; x++)
            {
                int w = x >> 6, s = x & 63; bool free = true; int skip = 0;
                for (int r = 0; r < c.ch && free; r++) { var g = grid[y + r]; var m = c.mask[r]; for (int i = 0; i < m.Length; i++) { ulong v = m[i]; if (v == 0) continue; ulong h = (v << s) & g[w + i]; if (h != 0) { free = false; break; } if (s > 0 && w + i + 1 < g.Length && ((v >> (64 - s)) & g[w + i + 1]) != 0) { free = false; break; } } }
                if (!free) { x += skip; continue; }
                for (int r = 0; r < c.ch; r++) { var g = grid[y + r]; var m = c.mask[r]; for (int i = 0; i < m.Length; i++) { g[w + i] |= m[i] << s; if (s > 0 && w + i + 1 < g.Length) g[w + i + 1] |= m[i] >> (64 - s); } } c.x = x; c.y = y; done = true; break;
            }
            if (!done && first > 0) { first = y = 0; goto again; } if (!done) { Console.WriteLine($"    sheet {sheet} at {px / 1000:f2}: no place for {c.cw}x{c.ch} cells, {parts[c.part].name} {c.tris.Count} triangles at {low.P[low.T[3 * c.tris[0]]]:f2}"); return false; } if (cls >= 0) start[cls] = c.y;
        }
        return true;
    }
    public static void Layout()
    {
        for (int s = 0; s < Sheets; s++)
        {
            float a = charts.Where(c => c.sheet == s).Sum(c => c.weight * c.weight * c.tris.Sum(t => low.N(t).Length() / 2)), px = MathF.Sqrt(.86f * 4096 * 4096 / a); int tries = 0; while (!Pack(s, px)) { px *= .97f; tries++; if (px < 100) throw new Exception("does not fit"); }
            Console.WriteLine($"sheet {s}: {px / 1000:f2} pixels per mm after {tries} tries, {a * px * px / 4096 / 4096:p0} used");
        }
        low.uv = new V2[3 * low.Tris]; foreach (var c in charts) foreach (var t in c.tris) for (int k = 0; k < 3; k++) { var p = low.P[low.T[3 * t + k]]; low.uv[3 * t + k] = new((c.x * Cell + 2.6f + (V.Dot(p, c.R) - c.a0) * c.S) / 4096, (c.y * Cell + 2.6f + (c.b1 - V.Dot(p, c.U)) * c.S) / 4096); } // measured from the top of the sheet
    }
}
