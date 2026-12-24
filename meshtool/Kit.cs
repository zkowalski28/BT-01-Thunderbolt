using V = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;

// Shape tools: hollow shells, openings cut through a surface, hatches and plates that follow it, turned parts, pipes and boxes. Everything the new airframe is made of.
static class Kit
{
    public static int K(Bake.C c) => Bake.Pal + (int)c;
    // Rounded polygon: every corner becomes seg+1 points, so sections with the same number of corners always join up.
    public static V2[] Poly(IReadOnlyList<V2> c, float r, int seg = 3)
    {
        var o = new List<V2>(); int n = c.Count;
        for (int i = 0; i < n; i++)
        {
            V2 p = c[i], a = c[(i + n - 1) % n] - p, b = c[(i + 1) % n] - p; float la = a.Length(), lb = b.Length(); a /= MathF.Max(la, 1e-6f); b /= MathF.Max(lb, 1e-6f); float half = MathF.Acos(Math.Clamp(V2.Dot(a, b), -1, 1)) / 2, cut = MathF.Min(r / MathF.Tan(MathF.Max(half, .05f)), MathF.Min(la, lb) * .45f);
            V2 s = p + a * cut, e = p + b * cut; for (int k = 0; k <= seg; k++) { float t = (float)k / seg; o.Add(s * (1 - t) * (1 - t) + p * 2 * t * (1 - t) + e * t * t); }
        }
        return o.ToArray();
    }
    // Right half given from top to bottom, mirrored to a closed outline.
    public static V2[] Both(params (float x, float y)[] right) => right.Select(p => new V2(p.x, p.y)).Concat(right.Reverse().Select(p => new V2(-p.x, p.y))).ToArray();
    public static Mesh Strip(IReadOnlyList<V[]> loops, int mat, bool closed = true)
    {
        var m = new Mesh(); int n = loops[0].Length; foreach (var l in loops) m.P.AddRange(l);
        for (int s = 0; s + 1 < loops.Count; s++) for (int i = 0; i < (closed ? n : n - 1); i++) { int a = s * n + i, b = s * n + (i + 1) % n, c = a + n, d = b + n; m.T.AddRange(new[] { a, b, d, a, d, c }); m.M.Add(mat); m.M.Add(mat); }
        return m;
    }
    static V Mid(V[] l) { var s = V.Zero; foreach (var p in l) s += p; return s / l.Length; }
    static V Area(V[] l) { var s = V.Zero; for (int i = 0; i < l.Length; i++) s += V.Cross(l[i], l[(i + 1) % l.Length]); return s; }
    public static V[] Inset(V[] l, float t)
    {
        var n = V.Normalize(Area(l)); var o = new V[l.Length]; for (int i = 0; i < l.Length; i++) { var d = l[(i + 1) % l.Length] - l[(i + l.Length - 1) % l.Length]; var q = V.Cross(n, d); o[i] = l[i] + (q.LengthSquared() > 1e-12f ? V.Normalize(q) * t : V.Zero); } return o;
    }
    // Every surface built from loops faces outwards when the loops run anticlockwise seen from the end they advance towards; Out() makes sure of it.
    public static Mesh Out(Mesh m, IReadOnlyList<V[]> loops) { var axis = Mid(loops[^1]) - Mid(loops[0]); return V.Dot(Area(loops[loops.Count / 2]), axis) < 0 ? m.Map(p => p, true) : m; }
    public static Mesh Fan(V[] l, V facing, int mat) { var m = new Mesh(); m.P.AddRange(l); m.P.Add(Mid(l)); int n = l.Length; bool f = V.Dot(Area(l), facing) > 0; for (int i = 0; i < n; i++) { int j = (i + 1) % n; m.T.AddRange(f ? new[] { n, i, j } : new[] { n, j, i }); m.M.Add(mat); } return m; }
    public static Mesh Solid(IReadOnlyList<V[]> loops, int mat) { var m = Out(Strip(loops, mat), loops); var ax = Mid(loops[^1]) - Mid(loops[0]); m.Add(Fan(loops[0], -ax, mat)); m.Add(Fan(loops[^1], ax, mat)); return m; }
    // A skin with a real thickness: outside, inside and the two edges.
    public static Mesh Shell(IReadOnlyList<V[]> loops, float t, int mat, int inside)
    {
        var inner = loops.Select(l => Inset(l, t)).ToList(); if (V.Distance(inner[loops.Count / 2][0], Mid(loops[loops.Count / 2])) > V.Distance(loops[loops.Count / 2][0], Mid(loops[loops.Count / 2]))) inner = loops.Select(l => Inset(l, -t)).ToList();
        var m = Out(Strip(loops, mat), loops); m.Add(Out(Strip(inner, inside), inner).Map(p => p, true)); m.Add(Ring(loops[0], inner[0], Mid(loops[0]) - Mid(loops[^1]), mat)); m.Add(Ring(loops[^1], inner[^1], Mid(loops[^1]) - Mid(loops[0]), mat)); return m;
    }
    public static Mesh Ring(V[] a, V[] b, V facing, int mat) { var m = Strip(new[] { a, b }, mat); var s = V.Zero; for (int t = 0; t < m.Tris; t++) s += m.N(t); return V.Dot(s, facing) < 0 ? m.Map(p => p, true) : m; }

    public static V2[] Circle(float r, int n) => Enumerable.Range(0, n).Select(i => new V2(r * MathF.Cos(i * 2 * MathF.PI / n), r * MathF.Sin(i * 2 * MathF.PI / n))).ToArray();
    public static V2[] Rect(float w, float h, float r, int seg = 2) => Poly(new[] { new V2(-w / 2, -h / 2), new V2(w / 2, -h / 2), new V2(w / 2, h / 2), new V2(-w / 2, h / 2) }, r, seg);
    static (V r, V u) Frame(V into, float turn) { var r = V.Normalize(V.Cross(MathF.Abs(into.Y) > .9f ? V.UnitZ : V.UnitY, into)); var u = V.Cross(into, r); float c = MathF.Cos(turn), s = MathF.Sin(turn); return (r * c + u * s, u * c - r * s); }
    // Splits a mesh by a convex outline pushed through it: at = a point near the surface, into = the way it is pushed, near/far = how far along that it reaches.
    // The first triangle's finish names the skin being worked on; whatever stands behind it inside the outline is cut away too.
    public static (Mesh rest, Mesh patch) Cut(Mesh m, V at, V into, V2[] outline, float near = -.06f, float far = .06f, float turn = 0)
    {
        into = V.Normalize(into); var (r, u) = Frame(into, turn); var rest = new Mesh();
        // only the triangles near the outline are cut; the rest of the skin stays in large pieces
        float x0 = outline.Min(p => p.X), x1 = outline.Max(p => p.X), y0 = outline.Min(p => p.Y), y1 = outline.Max(p => p.Y);
        bool Near(int t) { V a = m.P[m.T[3 * t]] - at, b = m.P[m.T[3 * t + 1]] - at, c = m.P[m.T[3 * t + 2]] - at; bool Out(V d, float lo, float hi) { float u0 = V.Dot(a, d), u1 = V.Dot(b, d), u2 = V.Dot(c, d); return MathF.Max(u0, MathF.Max(u1, u2)) < lo || MathF.Min(u0, MathF.Min(u1, u2)) > hi; } return !(Out(r, x0, x1) || Out(u, y0, y1) || Out(into, near, far)); }
        rest.Add(m.Where(t => !Near(t))); var q = m.Where(Near); float area = 0; for (int i = 0; i < outline.Length; i++) { var a = outline[i]; var b = outline[(i + 1) % outline.Length]; area += a.X * b.Y - b.X * a.Y; }
        var planes = new List<(V n, float d)> { (into, V.Dot(into, at) + near), (-into, -V.Dot(into, at) - far) };
        for (int i = 0; i < outline.Length; i++) { var a = outline[i]; var b = outline[(i + 1) % outline.Length]; var e = b - a; if (e.LengthSquared() < 1e-10f) continue; var nn = V2.Normalize(area > 0 ? new V2(-e.Y, e.X) : new V2(e.Y, -e.X)); var n = r * nn.X + u * nn.Y; planes.Add((n, V.Dot(n, at + r * a.X + u * a.Y))); }
        foreach (var (n, d) in planes) { if (q.Tris == 0) break; rest.Add(q.Clip(-n, -d)); q = q.Clip(n, d); }
        return (rest.Weld(1e-6f, out _, out _), q.Weld(1e-5f, out _, out _));
    }
    public static Mesh Walls(Mesh patch, V lift, int mat, float slope = 0)
    {
        var e = new HashSet<(int, int)>(); for (int t = 0; t < patch.Tris; t++) for (int k = 0; k < 3; k++) e.Add((patch.T[3 * t + k], patch.T[3 * t + (k + 1) % 3])); var m = new Mesh();
        foreach (var (a, b) in e) if (!e.Contains((b, a))) { int i = m.P.Count; m.P.AddRange(new[] { patch.P[a], patch.P[b], patch.P[b] + lift, patch.P[a] + lift }); m.T.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); m.M.Add(mat); m.M.Add(mat); }
        return m;
    }
    // A plate standing h proud of the surface, following its shape. Nothing is removed underneath.
    public static Mesh Plate(Mesh on, V at, V into, V2[] outline, float h, int mat, float turn = 0, float reach = .06f)
    {
        var (_, p) = Cut(on, at, into, outline, -reach, reach, turn); into = V.Normalize(into); p = p.Where(t => V.Dot(p.N(t), into) < 0).Weld(1e-5f, out _, out _); if (p.Tris == 0) { Console.WriteLine($"  plate at {at} found no surface"); return p; }
        var up = p.Map(q => q - into * h); var m = new Mesh(); m.Add(up, mat); m.Add(Walls(p, -into * h, mat)); return m;
    }
    // Pushes the area inside the outline in by h; the floor gets its own finish.
    public static Mesh Recess(Mesh on, V at, V into, V2[] outline, float h, int wall, int floor, float turn = 0, float reach = .06f)
    {
        var (rest, p) = Cut(on, at, into, outline, -reach, reach, turn); into = V.Normalize(into); var face = p.Where(t => p.M[t] == on.M[0] && V.Dot(p.N(t), into) < 0).Weld(1e-5f, out _, out _); if (face.Tris == 0) { Console.WriteLine($"  recess at {at} found no surface"); return on; }
        rest.Add(face.Map(q => q + into * h), floor); rest.Add(Walls(face, into * h, wall)); var back = face.Map(q => q + into * (h + .004f)); rest.Add(back.Map(q => q, true), wall); return rest; // the tray's back, seen from inside the shell
    }
    // A real hole through a skin with a rim inside it.
    public static Mesh Hole(Mesh on, V at, V into, V2[] outline, float rim, int mat, float turn = 0, float reach = .06f)
    {
        var (rest, p) = Cut(on, at, into, outline, -reach, reach, turn); if (p.Tris == 0) { Console.WriteLine($"  hole at {at} found no surface"); return on; } into = V.Normalize(into);
        var face = p.Where(t => p.M[t] == on.M[0] && V.Dot(p.N(t), into) < 0).Weld(1e-5f, out _, out _); rest.Add(Walls(face, into * rim, mat)); return rest;
    }

    // Turned part along an axis: (distance along, radius) pairs.
    public static Mesh Lathe(V at, V axis, int n, int mat, params (float z, float r)[] p)
    {
        axis = V.Normalize(axis); var (r, u) = Frame(axis, 0); var loops = p.Select(q => Enumerable.Range(0, n).Select(i => { float a = i * 2 * MathF.PI / n; return at + axis * q.z + (r * MathF.Cos(a) + u * MathF.Sin(a)) * MathF.Max(q.r, .0004f); }).ToArray()).ToList();
        var m = Solid(loops, mat); return m;
    }
    public static Mesh Pipe(float r, int n, int mat, params V[] pts)
    {
        // rounded corners: each inside point becomes a short curve
        var q = new List<V> { pts[0] }; for (int i = 1; i + 1 < pts.Length; i++) { var a = pts[i - 1] - pts[i]; var b = pts[i + 1] - pts[i]; float c = MathF.Min(r * 3.5f, MathF.Min(a.Length(), b.Length()) * .45f); V s = pts[i] + V.Normalize(a) * c, e = pts[i] + V.Normalize(b) * c; for (int k = 0; k <= 4; k++) { float t = k / 4f; q.Add(s * (1 - t) * (1 - t) + pts[i] * 2 * t * (1 - t) + e * t * t); } } q.Add(pts[^1]);
        var loops = new List<V[]>(); var u = V.Normalize(V.Cross(V.Normalize(q[1] - q[0]), MathF.Abs(V.Normalize(q[1] - q[0]).Y) > .8f ? V.UnitX : V.UnitY));
        for (int i = 0; i < q.Count; i++) { var d = V.Normalize(q[Math.Min(i + 1, q.Count - 1)] - q[Math.Max(i - 1, 0)]); u = V.Normalize(u - d * V.Dot(u, d)); var v = V.Cross(d, u); int j = i; loops.Add(Enumerable.Range(0, n).Select(k => { float a = k * 2 * MathF.PI / n; return q[j] + (u * MathF.Cos(a) + v * MathF.Sin(a)) * r; }).ToArray()); }
        return Solid(loops, mat);
    }
    // Box with bevelled edges, centred, sizes along x y z.
    public static Mesh Box(V c, V s, float bevel, int mat, float yaw = 0, float pitch = 0, float roll = 0)
    {
        V[] L(float z, float i) => Rect(s.X - 2 * i, s.Y - 2 * i, bevel, 1).Select(p => new V(p.X, p.Y, z)).ToArray(); var m = Solid(new[] { L(-s.Z / 2, bevel), L(-s.Z / 2 + bevel, 0), L(s.Z / 2 - bevel, 0), L(s.Z / 2, bevel) }, mat);
        var q = System.Numerics.Quaternion.CreateFromYawPitchRoll(yaw, pitch, roll); return m.Map(p => c + V.Transform(p, q));
    }
    // Wing-like body between two chords. Each station: leading edge, chord direction and length, thickness; section is a slim aerofoil.
    public static Mesh Foil(IReadOnlyList<(V le, V chord, float thick)> st, V span, int mat, int n = 11) => Solid(FoilLoops(st, span, n), mat);
    public static List<V[]> FoilLoops(IReadOnlyList<(V le, V chord, float thick)> st, V span, int n = 11)
    {
        return st.Select(s => { var d = V.Normalize(V.Cross(s.chord, span)); var up = new List<V>(); var dn = new List<V>(); for (int i = 0; i <= n; i++) { float t = (1 - MathF.Cos(i * MathF.PI / n)) / 2, h = s.thick * (1.48f * MathF.Sqrt(t) - .63f * t - 1.76f * t * t + 1.42f * t * t * t - .5f * t * t * t * t) + .003f * t; up.Add(s.le + s.chord * t + d * h); if (i > 0) dn.Add(s.le + s.chord * t - d * h); } dn.Reverse(); return up.Concat(dn).ToArray(); }).ToList();
    }
    public static Mesh Side(Mesh m, float k) => k > 0 ? m : m.Map(p => p with { X = -p.X }, true);
}
