using System.Collections.Concurrent;
using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using V = System.Numerics.Vector3;

// A triangle soup with a welded vertex list. M holds one material index per triangle.
class Mesh
{
    public List<V> P = new();
    public List<int> T = new();
    public List<int> M = new();
    public int Tris => T.Count / 3;
    public void Add(Mesh o, int mat = -1)
    {
        int b = P.Count; P.AddRange(o.P);
        foreach (var i in o.T) T.Add(i + b);
        for (int i = 0; i < o.Tris; i++) M.Add(mat >= 0 ? mat : o.M[i]);
    }
    public V C(int t) => (P[T[3 * t]] + P[T[3 * t + 1]] + P[T[3 * t + 2]]) / 3;
    public V N(int t) => V.Cross(P[T[3 * t + 1]] - P[T[3 * t]], P[T[3 * t + 2]] - P[T[3 * t]]);
    public (V lo, V hi) Bounds()
    {
        var lo = new V(1e9f); var hi = -lo;
        foreach (var i in T) { lo = V.Min(lo, P[i]); hi = V.Max(hi, P[i]); }
        return (lo, hi);
    }
    public Mesh Where(Func<int, bool> keep)
    {
        var o = new Mesh(); var map = new Dictionary<int, int>();
        for (int t = 0; t < Tris; t++)
        {
            if (!keep(t)) continue;
            for (int k = 0; k < 3; k++)
            {
                int i = T[3 * t + k];
                if (!map.TryGetValue(i, out int j)) { map[i] = j = o.P.Count; o.P.Add(P[i]); }
                o.T.Add(j);
            }
            o.M.Add(M[t]);
        }
        return o;
    }
    // Merge vertices closer than eps, then drop zero-area and repeated triangles.
    public Mesh Weld(float eps, out int degenerate, out int repeated)
    {
        var o = new Mesh(); var grid = new Dictionary<(int, int, int), List<int>>(); var map = new int[P.Count];
        for (int i = 0; i < P.Count; i++)
        {
            var p = P[i]; var c = ((int)MathF.Floor(p.X / eps), (int)MathF.Floor(p.Y / eps), (int)MathF.Floor(p.Z / eps)); int hit = -1;
            for (int x = -1; x < 2 && hit < 0; x++) for (int y = -1; y < 2 && hit < 0; y++) for (int z = -1; z < 2 && hit < 0; z++)
                if (grid.TryGetValue((c.Item1 + x, c.Item2 + y, c.Item3 + z), out var l)) foreach (var j in l) if (V.DistanceSquared(o.P[j], p) < eps * eps) { hit = j; break; }
            if (hit < 0) { hit = o.P.Count; o.P.Add(p); if (!grid.TryGetValue(c, out var l)) grid[c] = l = new(); l.Add(hit); }
            map[i] = hit;
        }
        degenerate = repeated = 0; var seen = new HashSet<(int, int, int)>();
        for (int t = 0; t < Tris; t++)
        {
            int a = map[T[3 * t]], b = map[T[3 * t + 1]], c = map[T[3 * t + 2]];
            if (a == b || b == c || a == c || V.Cross(o.P[b] - o.P[a], o.P[c] - o.P[a]).Length() < 1e-9f) { degenerate++; continue; }
            int lo = Math.Min(a, Math.Min(b, c)), hi = Math.Max(a, Math.Max(b, c)), mid = a + b + c - lo - hi;
            if (!seen.Add((lo, mid, hi))) { repeated++; continue; }
            o.T.Add(a); o.T.Add(b); o.T.Add(c); o.M.Add(M[t]);
        }
        return o;
    }
    public int[] Components(out int count)
    {
        var up = Enumerable.Range(0, P.Count).ToArray();
        int F(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
        for (int t = 0; t < Tris; t++) { int a = F(T[3 * t]); up[F(T[3 * t + 1])] = a; up[F(T[3 * t + 2])] = a; }
        var id = new Dictionary<int, int>(); var r = new int[Tris];
        for (int t = 0; t < Tris; t++) { int a = F(T[3 * t]); if (!id.TryGetValue(a, out int k)) id[a] = k = id.Count; r[t] = k; }
        count = id.Count; return r;
    }
    // Keep the side of the plane where dot(n,p) >= d, splitting triangles that cross it.
    // Cuts leave corners lying on the middle of a neighbour's edge. Splits those edges there, so the skin is one closed sheet and stays closed when it is made lighter.
    public Mesh Stitch(float eps = 6e-5f) { var m = this; for (int i = 0; i < 3; i++) m = m.Joined(eps).Split(eps); return m; }
    public int Open() { var c = new Dictionary<(int, int), int>(); for (int t = 0; t < Tris; t++) for (int k = 0; k < 3; k++) { int a = T[3 * t + k], b = T[3 * t + (k + 1) % 3]; var e = a < b ? (a, b) : (b, a); c[e] = c.GetValueOrDefault(e) + 1; } return c.Count(x => x.Value == 1); }
    // corners on open edges that all but touch become one
    Mesh Joined(float eps)
    {
        var c = new Dictionary<(int, int), int>(); for (int t = 0; t < Tris; t++) for (int k = 0; k < 3; k++) { int a = T[3 * t + k], b = T[3 * t + (k + 1) % 3]; var e = a < b ? (a, b) : (b, a); c[e] = c.GetValueOrDefault(e) + 1; }
        var to = Enumerable.Range(0, P.Count).ToArray(); var grid = new Dictionary<(int, int, int), List<int>>(); float g = eps * 2; var done = new HashSet<int>();
        foreach (var (e, n) in c) if (n == 1) foreach (int i in new[] { e.Item1, e.Item2 }) if (done.Add(i))
        {
            var p = P[i]; int x = (int)MathF.Floor(p.X / g), y = (int)MathF.Floor(p.Y / g), z = (int)MathF.Floor(p.Z / g), at = -1; for (int u = -1; u <= 1 && at < 0; u++) for (int v = -1; v <= 1 && at < 0; v++) for (int w = -1; w <= 1 && at < 0; w++) if (grid.TryGetValue((x + u, y + v, z + w), out var l)) foreach (int j in l) if (V.Distance(P[j], p) <= eps) { at = j; break; }
            if (at >= 0) { to[i] = at; continue; } if (!grid.TryGetValue((x, y, z), out var own)) grid[(x, y, z)] = own = new(); own.Add(i);
        }
        var m = new Mesh { P = P.ToList() }; for (int t = 0; t < Tris; t++) { int a = to[T[3 * t]], b = to[T[3 * t + 1]], d = to[T[3 * t + 2]]; if (a == b || b == d || d == a) continue; m.T.Add(a); m.T.Add(b); m.T.Add(d); m.M.Add(M[t]); } return m;
    }
    Mesh Split(float eps)
    {
        var count = new Dictionary<(int, int), int>(); static (int, int) Key(int a, int b) => a < b ? (a, b) : (b, a);
        for (int t = 0; t < Tris; t++) for (int k = 0; k < 3; k++) { var e = Key(T[3 * t + k], T[3 * t + (k + 1) % 3]); count[e] = count.GetValueOrDefault(e) + 1; }
        const float cell = .03f; static (int, int, int) At(V p) => ((int)MathF.Floor(p.X / cell), (int)MathF.Floor(p.Y / cell), (int)MathF.Floor(p.Z / cell)); var grid = new Dictionary<(int, int, int), List<int>>(); var seen = new HashSet<int>();
        foreach (var (e, c) in count) if (c == 1) foreach (int i in new[] { e.Item1, e.Item2 }) if (seen.Add(i)) { var g = At(P[i]); if (!grid.TryGetValue(g, out var l)) grid[g] = l = new(); l.Add(i); }
        var on = new Dictionary<(int, int), List<(float s, int i)>>();
        foreach (var (e, c) in count)
        {
            if (c != 1) continue; V a = P[e.Item1], d = P[e.Item2] - a; float len = d.Length(); if (len < 3 * eps) continue; d /= len; var tried = new HashSet<(int, int, int)>(); List<(float, int)> hit = null;
            for (float s = 0; ; s += cell * .5f) { float w = MathF.Min(s, len); var g = At(a + d * w); for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++) { var h = (g.Item1 + x, g.Item2 + y, g.Item3 + z); if (!tried.Add(h) || !grid.TryGetValue(h, out var l)) continue; foreach (int i in l) { if (i == e.Item1 || i == e.Item2) continue; var q = P[i] - a; float u = V.Dot(q, d); if (u <= eps || u >= len - eps || (q - d * u).Length() > eps) continue; (hit ??= new()).Add((u, i)); } } if (s >= len) break; }
            if (hit != null) { hit.Sort(); on[e] = hit; }
        }
        var m = new Mesh { P = P.ToList() }; var todo = new Stack<(int a, int b, int c, int mat, int deep)>(); for (int t = 0; t < Tris; t++) todo.Push((T[3 * t], T[3 * t + 1], T[3 * t + 2], M[t], 0));
        while (todo.Count > 0)
        {
            var (a, b, c, mat, deep) = todo.Pop(); bool split = deep > 6; if (split) { m.T.Add(a); m.T.Add(b); m.T.Add(c); m.M.Add(mat); continue; } // slivers lying on one another would split each other for ever
            for (int k = 0; k < 3 && !split; k++)
            {
                if (on.TryGetValue(Key(a, b), out var hit)) { var way = hit.Select(h => h.i).Where(i => i != c).ToList(); if (a > b) way.Reverse(); if (way.Count > 0) { split = true; way.Add(b); int from = a; foreach (int i in way) { todo.Push((from, i, c, mat, deep + 1)); from = i; } break; } }
                (a, b, c) = (b, c, a);
            }
            if (!split) { m.T.Add(a); m.T.Add(b); m.T.Add(c); m.M.Add(mat); }
        }
        return m;
    }
    public Mesh Clip(V n, float d)
    {
        var o = new Mesh(); var map = new Dictionary<int, int>(); var cut = new Dictionary<(int, int), int>();
        int Keep(int i) { if (!map.TryGetValue(i, out int j)) { map[i] = j = o.P.Count; o.P.Add(P[i]); } return j; }
        int Cut(int a, int b)
        {
            var k = a < b ? (a, b) : (b, a);
            if (cut.TryGetValue(k, out int j)) return j;
            float da = V.Dot(n, P[k.Item1]) - d, db = V.Dot(n, P[k.Item2]) - d;
            cut[k] = j = o.P.Count; o.P.Add(V.Lerp(P[k.Item1], P[k.Item2], da / (da - db))); return j;
        }
        var poly = new List<int>();
        for (int t = 0; t < Tris; t++)
        {
            poly.Clear();
            for (int k = 0; k < 3; k++)
            {
                int a = T[3 * t + k], b = T[3 * t + (k + 1) % 3]; bool ia = V.Dot(n, P[a]) >= d, ib = V.Dot(n, P[b]) >= d;
                if (ia) poly.Add(Keep(a));
                if (ia != ib) poly.Add(Cut(a, b));
            }
            for (int k = 2; k < poly.Count; k++) { o.T.Add(poly[0]); o.T.Add(poly[k - 1]); o.T.Add(poly[k]); o.M.Add(M[t]); }
        }
        return o;
    }
    public Mesh Map(Func<V, V> f, bool flip = false)
    {
        var o = new Mesh { P = P.Select(f).ToList(), T = new List<int>(T), M = new List<int>(M) };
        if (flip) for (int t = 0; t < o.Tris; t++) (o.T[3 * t], o.T[3 * t + 1]) = (o.T[3 * t + 1], o.T[3 * t]);
        return o;
    }
    public double Volume() { double v = 0; for (int t = 0; t < Tris; t++) v += V.Dot(P[T[3 * t]], V.Cross(P[T[3 * t + 1]], P[T[3 * t + 2]])) / 6; return v; }
}

static class Obj
{
    public static Dictionary<string, Mesh> Load(string path)
    {
        var all = new List<V>(); var groups = new Dictionary<string, Mesh>(); Mesh g = null; var maps = new Dictionary<Mesh, Dictionary<int, int>>(); var idx = new List<int>();
        foreach (var line in File.ReadLines(path))
        {
            if (line.Length < 2) continue;
            if (line[0] == 'v' && line[1] == ' ')
            {
                var s = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                all.Add(new V(float.Parse(s[1], CultureInfo.InvariantCulture), float.Parse(s[2], CultureInfo.InvariantCulture), float.Parse(s[3], CultureInfo.InvariantCulture)));
            }
            else if (line[0] == 'g' && line[1] == ' ')
            {
                var name = line[2..].Trim().Split(' ')[0]; name = name[(name.IndexOf(":_") is var k && k >= 0 ? k + 2 : 0)..];
                if (!groups.TryGetValue(name, out g)) { groups[name] = g = new Mesh(); maps[g] = new(); }
            }
            else if (line[0] == 'f' && line[1] == ' ')
            {
                idx.Clear();
                foreach (var w in line[2..].Split(' ', StringSplitOptions.RemoveEmptyEntries)) { int i = int.Parse(w.Split('/')[0]); idx.Add(i > 0 ? i - 1 : all.Count + i); }
                var m = maps[g];
                int At(int i) { if (!m.TryGetValue(i, out int j)) { m[i] = j = g.P.Count; g.P.Add(all[i]); } return j; }
                for (int k = 2; k < idx.Count; k++) { g.T.Add(At(idx[0])); g.T.Add(At(idx[k - 1])); g.T.Add(At(idx[k])); g.M.Add(0); }
            }
        }
        return groups.Where(x => x.Value.Tris > 0).ToDictionary(x => x.Key, x => x.Value);
    }
}

// Bounding volume tree for ray tests.
class Bvh
{
    struct Node { public V lo, hi; public int left, count; }
    readonly V[] a, e1, e2; readonly int[] id; readonly List<Node> nodes = new();
    public Bvh(Mesh m)
    {
        int n = m.Tris; a = new V[n]; e1 = new V[n]; e2 = new V[n]; id = Enumerable.Range(0, n).ToArray(); var c = new V[n];
        for (int t = 0; t < n; t++) { a[t] = m.P[m.T[3 * t]]; e1[t] = m.P[m.T[3 * t + 1]] - a[t]; e2[t] = m.P[m.T[3 * t + 2]] - a[t]; c[t] = a[t] + (e1[t] + e2[t]) / 3; }
        nodes.Add(default); Build(0, 0, n, c);
    }
    void Build(int k, int s, int n, V[] c)
    {
        var lo = new V(1e9f); var hi = -lo; var cl = lo; var ch = hi;
        for (int i = s; i < s + n; i++) { int t = id[i]; foreach (var p in new[] { a[t], a[t] + e1[t], a[t] + e2[t] }) { lo = V.Min(lo, p); hi = V.Max(hi, p); } cl = V.Min(cl, c[t]); ch = V.Max(ch, c[t]); }
        var d = ch - cl; int ax = d.X > d.Y ? (d.X > d.Z ? 0 : 2) : (d.Y > d.Z ? 1 : 2);
        if (n <= 6 || d[ax] < 1e-7f) { nodes[k] = new Node { lo = lo, hi = hi, left = s, count = n }; return; }
        Array.Sort(id, s, n, Comparer<int>.Create((x, y) => c[x][ax].CompareTo(c[y][ax])));
        int l = nodes.Count; nodes.Add(default); nodes.Add(default); nodes[k] = new Node { lo = lo, hi = hi, left = l, count = 0 };
        Build(l, s, n / 2, c); Build(l + 1, s + n / 2, n - n / 2, c);
    }
    Node[] flat;
    public void Freeze() => flat = nodes.ToArray();
    // Distance to the nearest hit within max, or max when nothing is hit. any stops at the first hit.
    public float Hit(V o, V d, float max, bool any, out int tri)
    {
        tri = -1; var inv = new V(1 / d.X, 1 / d.Y, 1 / d.Z); Span<int> st = stackalloc int[64]; int sp = 0; st[sp++] = 0;
        while (sp > 0)
        {
            ref Node n = ref flat[st[--sp]]; var t0 = (n.lo - o) * inv; var t1 = (n.hi - o) * inv; var mn = V.Min(t0, t1); var mx = V.Max(t0, t1);
            float near = MathF.Max(MathF.Max(mn.X, mn.Y), MathF.Max(mn.Z, 0)), far = MathF.Min(MathF.Min(mx.X, mx.Y), MathF.Min(mx.Z, max));
            if (!(near <= far)) continue;
            if (n.count == 0) { st[sp++] = n.left; st[sp++] = n.left + 1; continue; }
            for (int i = n.left; i < n.left + n.count; i++)
            {
                int t = id[i]; var p = V.Cross(d, e2[t]); float det = V.Dot(e1[t], p); if (MathF.Abs(det) < 1e-12f) continue;
                float f = 1 / det; var s = o - a[t]; float u = f * V.Dot(s, p); if (u < 0 || u > 1) continue;
                var q = V.Cross(s, e1[t]); float v = f * V.Dot(d, q); if (v < 0 || u + v > 1) continue;
                float h = f * V.Dot(e2[t], q); if (h > 1e-5f && h < max) { max = h; tri = t; if (any) return max; }
            }
        }
        return max;
    }
}

// Quadric edge-collapse simplification. Open edges and material borders are held by extra planes.
static class Simplify
{
    struct Q
    {
        public double a, b, c, d, e, f, g, h, i, j, w;
        public void Plane(double x, double y, double z, double k, double s) { a += s * x * x; b += s * x * y; c += s * x * z; d += s * x * k; e += s * y * y; f += s * y * z; g += s * y * k; h += s * z * z; i += s * z * k; j += s * k * k; w += s; }
        public static Q operator +(Q p, Q q) => new Q { a = p.a + q.a, b = p.b + q.b, c = p.c + q.c, d = p.d + q.d, e = p.e + q.e, f = p.f + q.f, g = p.g + q.g, h = p.h + q.h, i = p.i + q.i, j = p.j + q.j, w = p.w + q.w };
        public double At(V p) { double x = p.X, y = p.Y, z = p.Z; return Math.Max(0, a * x * x + 2 * b * x * y + 2 * c * x * z + 2 * d * x + e * y * y + 2 * f * y * z + 2 * g * y + h * z * z + 2 * i * z + j); }
        public bool Best(out V p)
        {
            double A = e * h - f * f, B = c * f - b * h, C = b * f - c * e, det = a * A + b * B + c * C; p = default;
            double s = (a + e + h) / 3; if (Math.Abs(det) < 1e-4 * s * s * s) return false;
            double x = -(A * d + B * g + C * i) / det, y = -(B * d + (a * h - c * c) * g + (b * c - a * f) * i) / det, z = -(C * d + (b * c - a * f) * g + (a * e - b * b) * i) / det;
            p = new V((float)x, (float)y, (float)z); return true;
        }
    }
    public static Mesh Run(Mesh m, float maxErr, int minTris = 0, Func<V, float> errAt = null, Func<V, V, V, bool> stray = null, bool tidy = true)
    {
        int nv = m.P.Count, nt = m.Tris; var P = m.P.ToArray(); var T = m.T.ToArray(); var dead = new bool[nt]; var gone = new bool[nv]; var ver = new int[nv];
        var adj = new List<int>[nv]; for (int i = 0; i < nv; i++) adj[i] = new(); var q = new Q[nv];
        var edges = new Dictionary<(int, int), (int n, int t, int mat, bool border)>();
        for (int t = 0; t < nt; t++)
        {
            var n = m.N(t); float l = n.Length(); n /= Math.Max(l, 1e-20f); double k = -V.Dot(n, P[T[3 * t]]);
            for (int j = 0; j < 3; j++)
            {
                int a = T[3 * t + j], b = T[3 * t + (j + 1) % 3]; adj[a].Add(t); q[a].Plane(n.X, n.Y, n.Z, k, l / 6 + 1e-12);
                var key = a < b ? (a, b) : (b, a);
                edges[key] = edges.TryGetValue(key, out var x) ? (x.n + 1, x.t, x.mat, x.border || x.mat != m.M[t]) : (1, t, m.M[t], false);
            }
        }
        // The way each triangle faced at the start. Slivers take it from their neighbours; without this they could unfold across a hole, or a face could turn over in many small steps.
        var face = new V[nt]; for (int t = 0; t < nt; t++) { var n = m.N(t); float l = n.Length(); V a = P[T[3 * t]], b = P[T[3 * t + 1]], c = P[T[3 * t + 2]]; float far = MathF.Max((b - a).LengthSquared(), MathF.Max((c - b).LengthSquared(), (a - c).LengthSquared())); if (l > .02f * far && l > 1e-9f) face[t] = n / l; }
        var own = face.ToArray(); for (int t = 0; t < nt; t++) { var s = V.Zero; for (int k = 0; k < 3; k++) foreach (var u in adj[T[3 * t + k]]) if (u != t && own[u] != V.Zero && m.M[u] == m.M[t]) s += m.N(u); float l = s.Length(); if (l > 1e-9f && (own[t] == V.Zero || V.Dot(own[t], s) < 0 && m.N(t).Length() < .05f * l)) face[t] = s / l; } // also splinters left the wrong way round by a cut
        foreach (var (key, x) in edges)
        {
            if (x.n == 2 && !x.border) continue;
            var e = P[key.Item2] - P[key.Item1]; var n = V.Cross(e, V.Normalize(m.N(x.t))); float l = n.Length(); if (l < 1e-9f) continue; n /= l; double k = -V.Dot(n, P[key.Item1]);
            // open edges are cuts between sections: hold them far harder than a surface, so no gap opens between neighbours
            double hold = x.n == 1 ? 60 * l * l + 1e-6 : (tidy ? 12 : 3) * l * l; q[key.Item1].Plane(n.X, n.Y, n.Z, k, hold); q[key.Item2].Plane(n.X, n.Y, n.Z, k, hold); if (tidy || x.n == 1) { q[key.Item1].w -= hold; q[key.Item2].w -= hold; }
        }
        var heap = new PriorityQueue<(int a, int b, int va, int vb, V p), double>(); double lim = (double)maxErr * maxErr; float[] err = errAt == null ? null : m.P.Select(errAt).ToArray();
        void Push(int a, int b)
        {
            var s = q[a] + q[b]; var pa = P[a]; var pb = P[b]; float len = V.Distance(pa, pb);
            double ca = s.At(pa), cb = s.At(pb), cm = s.At((pa + pb) / 2); var p = pa; double c = ca; if (cb < c) { c = cb; p = pb; } if (cm < c) { c = cm; p = (pa + pb) / 2; }
            if (s.Best(out var o) && V.Distance(o, (pa + pb) / 2) < len) { double co = s.At(o); if (co < c) { c = co; p = o; } }
            c /= Math.Max(s.w, 1e-12); if (err != null) { double e = Math.Min(err[a], err[b]); c /= e * e; } if (c > (err != null ? 1 : lim)) return;
            heap.Enqueue((a, b, ver[a], ver[b], p), c + (err != null ? .01 : 1e-6) * len * len);
        }
        foreach (var key in edges.Keys) Push(key.Item1, key.Item2);
        int alive = nt; var ring = new HashSet<int>(); var ringB = new HashSet<int>();
        while (heap.Count > 0 && alive > minTris)
        {
            var (a, b, va, vb, p) = heap.Dequeue(); if (gone[a] || gone[b] || ver[a] != va || ver[b] != vb) continue;
            ring.Clear(); ringB.Clear(); int shared = 0; bool bad = false;
            foreach (var t in adj[a]) if (!dead[t]) { bool has = false; for (int k = 0; k < 3; k++) { int i = T[3 * t + k]; if (i == b) has = true; if (i != a) ring.Add(i); } if (has) shared++; }
            foreach (var t in adj[b]) if (!dead[t]) for (int k = 0; k < 3; k++) if (T[3 * t + k] != b) ringB.Add(T[3 * t + k]);
            int common = 0; foreach (var i in ring) if (ringB.Contains(i)) common++;
            if (common > shared) continue;
            foreach (int s in new[] { a, b })
            {
                foreach (var t in adj[s])
                {
                    if (dead[t]) continue; int i0 = T[3 * t], i1 = T[3 * t + 1], i2 = T[3 * t + 2];
                    if ((i0 == a || i1 == a || i2 == a) && (i0 == b || i1 == b || i2 == b)) continue;
                    V x = P[i0], y = P[i1], z = P[i2]; var n0 = V.Cross(y - x, z - x); if (i0 == s) x = p; if (i1 == s) y = p; if (i2 == s) z = p; var n1 = V.Cross(y - x, z - x);
                    float l0 = n0.Length(), l1 = n1.Length(); if (l1 < 1e-9f && l0 >= 1e-9f || V.Dot(n0, n1) < 0.5f * l0 * l1 || tidy && l1 > 1e-8f && V.Dot(n1, face[t]) < .2f * l1 && (l1 > l0 || V.Dot(n0, face[t]) > 0) || stray != null && stray(x, y, z)) { bad = true; break; }
                }
                if (bad) break;
            }
            if (bad) continue;
            P[a] = p; if (err != null) err[a] = Math.Min(err[a], err[b]); q[a] = q[a] + q[b]; gone[b] = true; ver[a]++;
            foreach (var t in adj[b])
            {
                if (dead[t]) continue; bool hasA = T[3 * t] == a || T[3 * t + 1] == a || T[3 * t + 2] == a;
                if (hasA) { dead[t] = true; alive--; continue; }
                for (int k = 0; k < 3; k++) if (T[3 * t + k] == b) T[3 * t + k] = a; adj[a].Add(t);
            }
            adj[a].RemoveAll(t => dead[t]); ring.Clear();
            foreach (var t in adj[a]) for (int k = 0; k < 3; k++) if (T[3 * t + k] != a) ring.Add(T[3 * t + k]);
            foreach (var i in ring) Push(a, i);
        }
        var o2 = new Mesh { P = P.ToList(), T = T.ToList(), M = m.M }; return o2.Where(t => !dead[t]);
    }
}

static class Png
{
    public static void Write(string path, int w, int h, byte[] rgba)
    {
        using var f = File.Create(path); f.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        void Chunk(string n, byte[] d) { var b = new byte[d.Length + 4]; System.Text.Encoding.ASCII.GetBytes(n).CopyTo(b, 0); d.CopyTo(b, 4); f.Write(BE(d.Length)); f.Write(b); f.Write(BE((int)Crc(b))); }
        static byte[] BE(int v) => new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v };
        var hd = new byte[13]; BE(w).CopyTo(hd, 0); BE(h).CopyTo(hd, 4); hd[8] = 8; hd[9] = 6; Chunk("IHDR", hd);
        var ms = new MemoryStream(); using (var z = new ZLibStream(ms, CompressionLevel.Fastest, true)) for (int y = 0; y < h; y++) { z.WriteByte(0); z.Write(rgba, y * w * 4, w * 4); }
        Chunk("IDAT", ms.ToArray()); Chunk("IEND", Array.Empty<byte>());
    }
    static readonly uint[] tab = Enumerable.Range(0, 256).Select(n => { uint c = (uint)n; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1; return c; }).ToArray();
    static uint Crc(byte[] b) { uint c = ~0u; foreach (var x in b) c = tab[(c ^ x) & 255] ^ (c >> 8); return ~c; }
}

// Small ray-traced preview so shapes can be checked without opening Unity.
static class Preview
{
    public static void Shot(string path, Mesh m, Bvh tree, V eye, V look, float fov, Func<int, V> colour, int w = 1200, int h = 750, float ortho = 0)
    {
        var f = V.Normalize(look - eye); var r = V.Normalize(V.Cross(MathF.Abs(f.Y) > .99f ? V.UnitZ : V.UnitY, f)); var u = V.Cross(f, r); float k = MathF.Tan(fov * MathF.PI / 360); var px = new byte[w * h * 4]; var sun = V.Normalize(new V(-.45f, .75f, .5f));
        Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                float sx = (x + .5f - w / 2f) / (h / 2f), sy = -(y + .5f - h / 2f) / (h / 2f);
                V o = ortho > 0 ? eye + (r * sx + u * sy) * ortho : eye, d = ortho > 0 ? f : V.Normalize(f + (r * sx + u * sy) * k);
                float t = tree.Hit(o, d, 1e5f, false, out int tri); V c = new V(.55f, .62f, .7f);
                if (tri >= 0)
                {
                    var n = V.Normalize(m.N(tri)); bool back = V.Dot(n, d) > 0; var b = colour(tri); var pt = o + d * t; float li = .35f + .15f * n.Y + .65f * MathF.Max(0, V.Dot(n, sun)); if (tree.Hit(pt + n * 1e-3f, sun, 1e4f, true, out _) < 1e4f) li = MathF.Min(li, .35f + .15f * n.Y);
                    c = back ? new V(.9f, .1f, .8f) : b * li;
                }
                int i = 4 * (y * w + x); px[i] = (byte)Math.Clamp(c.X * 255, 0, 255); px[i + 1] = (byte)Math.Clamp(c.Y * 255, 0, 255); px[i + 2] = (byte)Math.Clamp(c.Z * 255, 0, 255); px[i + 3] = 255;
            }
        });
        Png.Write(path, w, h, px);
    }
}
