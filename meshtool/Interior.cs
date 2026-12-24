using System.Diagnostics;
using V = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;

// The inside of the cockpit: takes the inward-facing triangles out of the airframe sections, draws them again with far fewer triangles,
// and puts what was lost (and everything a painter would add) into texture sheets made for this cockpit alone.
static partial class Interior
{
    public class Part { public string name; public V pivot; public bool moving; public Mesh high = new(), low; }
    public static readonly List<Part> parts = new();
    // where a head can be: pilot, gunner, and leaning about between them
    static readonly V[] eyes = (from x in new[] { -.25f, .05f, .35f, .6f } from y in new[] { .10f, .38f, .60f } from z in new[] { .95f, 1.45f, 1.75f, 2.1f } select new V(x, y, z)).ToArray();

    // Called by Bake after it has worked out what can be seen from where. see: 0 nowhere outside, 1 only through glass or doors, 2 from outside.
    public static Mesh Take(string piece, V pivot, bool moving, Mesh m, byte[] see, Bvh solid, bool all, Func<V, bool> seat)
    {
        var mine = new bool[m.Tris]; int skipped = 0;
        Parallel.For(0, m.Tris, t =>
        {
            if (all) { mine[t] = true; return; }
            if (see[t] == 1) { mine[t] = true; return; } if (see[t] == 2) { var c = m.C(t); if (MathF.Abs(c.X) < .45f && c.Y > -.66f && c.Y < .40f && c.Z > .70f && c.Z < 2.62f || Inward(m, t, c)) mine[t] = Eye(m, t, solid); return; }
            mine[t] = Eye(m, t, solid);
        });
        var part = new Part { name = piece + "_in", pivot = pivot, moving = moving }; var drop = new bool[m.Tris];
        if (!moving) Parallel.For(0, m.Tris, t => { if (mine[t] && see[t] == 0 && !Eye(m, t, solid)) drop[t] = true; });
        for (int t = 0; t < m.Tris; t++) if (mine[t] && !drop[t]) { } else if (drop[t]) skipped++;
        part.high = m.Where(t => mine[t] && !drop[t]); if (part.high.Tris > 0) parts.Add(part); Console.WriteLine($"interior {piece}: {part.high.Tris} taken, {skipped} never seen, of {m.Tris}");
        var left = m.Where(t => !mine[t] || drop[t]); rest.Add(left); return m.Where(t => !mine[t]);
    }
    static readonly Mesh rest = new(); // what stays with the outer pieces, kept for checking that nothing a pilot sees is left behind
    // window frames and sills that face the crew, though they can be seen through the glass as well
    static bool Inward(Mesh m, int t, V c) { if (c.Z < .60f || c.Z > 2.95f || MathF.Abs(c.X) > .86f || c.Y > 1.02f || c.Y < -.72f) return false; var to = new V(c.X * .25f, Math.Clamp(c.Y, 0, .4f), Math.Clamp(c.Z, 1.1f, 2.1f)) - c; return V.Dot(V.Normalize(m.N(t)), V.Normalize(to)) > -.15f || m.M[t] == 21; }
    static readonly (float, float)[] few = { (.333f, .333f), (.8f, .1f), (.1f, .8f), (.1f, .1f) }, fine = (from i in Enumerable.Range(0, 9) from j in Enumerable.Range(0, 9 - i) select ((i + .33f) / 9, (j + .33f) / 9)).ToArray();
    // Takes away what other pieces (a side fairing, say) put into the room of the cabin. Seen from the middle of the room, nothing of theirs may stand in front of the cabin's own walls and glass.
    static bool Own(string n) => n is "cabin" or "noseframe" or "roof" or "noseglass" or "roofglass" or "cyclic" or "collective" or "cabinfit" or "pedal_L" or "pedal_R" or "headset" or "handle_L" or "handle_R" || n.StartsWith("door") || n.Contains("glass");
    public static void ClearRoom(List<(string name, Mesh m)> all)
    {
        var walls = new Mesh(); foreach (var (n, m) in all) if (Own(n)) walls.Add(m); var room = new Bvh(walls); room.Freeze();
        bool In(V p) { if (p.Z < .60f || p.Z > 2.9f || MathF.Abs(p.X) > .86f || p.Y < -.66f || p.Y > .95f) return false; int seen = 0; foreach (var e in eyes) { var d = e - p; float r = d.Length(); if (room.Hit(p, d / r, r, true, out _) >= r && ++seen == 2) return true; } return false; }
        foreach (var (name, m) in all) if (!Own(name) && !name.StartsWith("blade"))
        {
            var near = Enumerable.Range(0, m.Tris).AsParallel().Where(t => { V a = m.P[m.T[3 * t]], b = m.P[m.T[3 * t + 1]], c = m.P[m.T[3 * t + 2]]; var lo = V.Min(a, V.Min(b, c)); var hi = V.Max(a, V.Max(b, c)); if (hi.Z < .6f || lo.Z > 2.9f || hi.Y < -.66f || lo.X > .86f || hi.X < -.86f || lo.Y > .95f) return false; for (int i = 0; i <= 6; i++) for (int j = 0; j <= 6 - i; j++) if (In(a + (b - a) * (i / 6f) + (c - a) * (j / 6f))) return true; return false; }).ToHashSet(); if (near.Count == 0) continue;
            var o = new Mesh(); int cut = 0; V L = new(9), H = new(-9);
            var known = new Dictionary<V, bool>(); bool At(V p) { if (!known.TryGetValue(p, out bool v)) known[p] = v = In(p); return v; } // a side is split by its own two ends alone, so neighbours split it alike and no crack opens
            bool Split(V a, V b) { float l = (a - b).Length(); if (l < .012f) return false; bool x = At(a), y = At(b); return x != y || At((a + b) / 2) != x || x && l > .08f || l > .16f; }
            void Tri(V a, V b, V c, int mat, int depth) { float ab = Split(a, b) ? (a - b).Length() : 0, bc = Split(b, c) ? (b - c).Length() : 0, ca = Split(c, a) ? (c - a).Length() : 0; if (depth > 16 || ab + bc + ca == 0) { if (In((a + b + c) / 3)) { cut++; L = V.Min(L, a); H = V.Max(H, a); return; } int k = o.P.Count; o.P.Add(a); o.P.Add(b); o.P.Add(c); o.T.Add(k); o.T.Add(k + 1); o.T.Add(k + 2); o.M.Add(mat); return; } if (ab >= bc && ab >= ca) { var h = (a + b) / 2; Tri(a, h, c, mat, depth + 1); Tri(h, b, c, mat, depth + 1); } else if (bc >= ca) { var h = (b + c) / 2; Tri(a, b, h, mat, depth + 1); Tri(a, h, c, mat, depth + 1); } else { var h = (c + a) / 2; Tri(a, b, h, mat, depth + 1); Tri(h, b, c, mat, depth + 1); } }
            foreach (int t in near) Tri(m.P[m.T[3 * t]], m.P[m.T[3 * t + 1]], m.P[m.T[3 * t + 2]], m.M[t], 0);
            var kept = m.Where(t => !near.Contains(t)); int before = m.Tris; m.P.Clear(); m.T.Clear(); m.M.Clear(); m.Add(kept); if (o.Tris > 0) m.Add(o); { var w = m.Weld(1e-6f, out _, out _); m.P.Clear(); m.T.Clear(); m.M.Clear(); m.Add(w); } Console.WriteLine($"interior room: {name} reached in with {near.Count} triangles, {cut} cut away between {L:f2} and {H:f2}; {before} -> {m.Tris}");
        }
    }
    static bool Eye(Mesh m, int t, Bvh solid)
    {
        var n = m.N(t); float l = n.Length(); if (l < 1e-12f) return false; n /= l; V a = m.P[m.T[3 * t]], b = m.P[m.T[3 * t + 1]], c = m.P[m.T[3 * t + 2]];
        foreach (var (u, v) in l > .004f ? fine : few) { var o = a + (b - a) * u + (c - a) * v + n * 2e-4f; foreach (var e in eyes) { var d = e - o; float r = d.Length(); d /= r; if (V.Dot(d, n) > .02f && solid.Hit(o, d, r, true, out _) >= r) return true; } }
        return false;
    }
    public static void Save(string file) { using var w = new BinaryWriter(File.Create(file)); if (parts.All(p => p.name != "rest")) parts.Add(new Part { name = "rest", high = rest }); w.Write(parts.Count); foreach (var p in parts) { w.Write(p.name); w.Write(p.moving); w.Write(p.pivot.X); w.Write(p.pivot.Y); w.Write(p.pivot.Z); w.Write(p.high.P.Count); foreach (var q in p.high.P) { w.Write(q.X); w.Write(q.Y); w.Write(q.Z); } w.Write(p.high.Tris); foreach (var i in p.high.T) w.Write(i); foreach (var i in p.high.M) w.Write(i); } }
    public static void Load(string file) { using var r = new BinaryReader(File.OpenRead(file)); V R() => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); int n = r.ReadInt32(); parts.Clear(); for (int k = 0; k < n; k++) { var p = new Part { name = r.ReadString(), moving = r.ReadBoolean(), pivot = R() }; int c = r.ReadInt32(); for (int i = 0; i < c; i++) p.high.P.Add(R()); int t = r.ReadInt32(); for (int i = 0; i < 3 * t; i++) p.high.T.Add(r.ReadInt32()); for (int i = 0; i < t; i++) p.high.M.Add(r.ReadInt32()); if (p.name == "rest") rest.Add(p.high); else parts.Add(p); } }

    static float Area(Mesh m) { float s = 0; for (int t = 0; t < m.Tris; t++) s += m.N(t).Length() / 2; return s; }
    public static void Measure()
    {
        foreach (var p in parts)
        {
            Console.WriteLine($"{p.name,-12} tris {p.high.Tris,6} area {Area(p.high):f2} m2"); foreach (var g in Enumerable.Range(0, p.high.Tris).GroupBy(t => p.high.M[t])) Console.WriteLine($"      finish {g.Key} : {g.Count()} area {g.Sum(t => p.high.N(t).Length() / 2):f2}");
            var w = p.high.Weld(1e-5f, out _, out _); foreach (float e in new[] { .0002f, .0004f, .0006f, .0010f, .0020f }) Console.WriteLine($"      error {e * 1000:f1} mm -> {Simplify.Run(w, e).Tris}");
        }
    }
}
static partial class Interior
{
    // finds where triangles sit: 12 cm cells with the most of them after simplifying
    public static void Dense(string dir, float err)
    {
        var all = new Mesh(); foreach (var p in parts) all.Add(Simplify.Run(p.high.Weld(1e-5f, out _, out _), err)); Console.WriteLine($"low {all.Tris}");
        foreach (var g in Enumerable.Range(0, all.Tris).GroupBy(t => { var c = all.C(t); return ((int)MathF.Floor(c.X / .15f), (int)MathF.Floor(c.Y / .15f), (int)MathF.Floor(c.Z / .15f)); }).OrderByDescending(g => g.Count()).Take(40)) Console.WriteLine($"  {g.Count(),5} at x {g.Key.Item1 * .15f:f2} y {g.Key.Item2 * .15f:f2} z {g.Key.Item3 * .15f:f2}  finish {all.M[g.First()]}");
        var tree = new Bvh(all); tree.Freeze(); var rnd = Enumerable.Range(0, all.Tris).Select(t => { uint h = (uint)t * 2654435761; return new V(.35f + (h >> 24) / 500f, .35f + ((h >> 16) & 255) / 500f, .35f + ((h >> 8) & 255) / 500f); }).ToArray();
        foreach (var (n, e, l, f) in Views) Preview.Shot($"{dir}/{n}.png", all, tree, e, l, f, t => rnd[t] * 1.5f, 1500, 940);
    }
    public static readonly (string n, V eye, V look, float fov)[] Views = { ("1_eye", new(.35f, .45f, 1.72f), new(.3f, .1f, 3), 75), ("2_left", new(.35f, .45f, 1.62f), new(-.6f, .0f, 1.5f), 80), ("3_back", new(.35f, .45f, 1.9f), new(0, .1f, .7f), 80), ("4_up", new(.35f, .40f, 1.80f), new(.12f, 1, 1.62f), 80), ("5_right", new(.1f, .45f, 1.62f), new(.8f, -.2f, 1.5f), 80), ("6_down", new(.10f, .60f, 1.75f), new(.0f, -.6f, 2.05f), 85) };
}
static partial class Interior
{
    // light triangles that no longer lie on the original: middle and edge middles further off than allowed
    public static void CheckOff(float tol)
    {
        for (int k = 0; k < parts.Count; k++) { var tree = new Bvh(parts[k].high); tree.Freeze(); int n = 0; float worst = 0; for (int t = 0; t < low.Tris; t++) if (low.part[t] == k) { V a = low.P[low.T[3 * t]], b = low.P[low.T[3 * t + 1]], c = low.P[low.T[3 * t + 2]]; float d = 0; foreach (var p in new[] { (a + b + c) / 3, (a + b) / 2, (b + c) / 2, (a + c) / 2 }) { float e = 9; foreach (var r0 in new[] { V.UnitX, V.UnitY, V.UnitZ, V.Normalize(low.N(t)), V.Normalize(new V(1, 1, 1)), V.Normalize(new V(-1, 1, 1)), V.Normalize(new V(1, -1, 1)) }) foreach (float g in new[] { 1f, -1f }) foreach (float back in new[] { .0007f, .004f, .015f }) { float h = tree.Hit(p - r0 * g * back, r0 * g, 2 * back + .03f, false, out int q); if (q >= 0) e = MathF.Min(e, MathF.Abs(h - back)); } d = MathF.Max(d, e); } if (d > tol) { n++; if (n < 4 || d > worst + .003f) Console.WriteLine($"  off by {d * 1000:f1} mm: {a:f3} {b:f3} {c:f3}"); } worst = MathF.Max(worst, d); } Console.WriteLine($"{parts[k].name}: {n} triangles off by more than {tol * 1000} mm, worst {worst * 1000:f1}"); }
    }
    public static void Quilt()
    {
        var m = parts[0].high; var h = new SortedDictionary<int, (float a, float n)>(); V lo = new(9), hi = new(-9);
        for (int t = 0; t < m.Tris; t++) { var c = m.C(t); if (c.Z > .80f || m.M[t] != 19) continue; var n = m.N(t); float a = n.Length() / 2; n = V.Normalize(n); int k = (int)MathF.Round(c.Z * 1000); var v = h.GetValueOrDefault(k); h[k] = (v.a + a, v.n + a * n.Z); if (MathF.Abs(n.Z) < .95f) { lo = V.Min(lo, c); hi = V.Max(hi, c); } }
        foreach (var (k, v) in h) if (v.a > .003f) Console.WriteLine($"z {k} mm area {v.a:f3} nz {v.n / v.a:f2}"); Console.WriteLine($"{lo} {hi}");
    }
}

static partial class Interior
{
    // Looks around from the pilot's seat: everything the eye meets should be one of the cockpit's own surfaces.
    public static void Seen()
    {
        var all = new Mesh(); foreach (var p in parts) all.Add(p.high); int own = all.Tris; all.Add(rest); var tree = new Bvh(all); tree.Freeze(); var hits = new System.Collections.Concurrent.ConcurrentDictionary<int, int>(); int n = 400000, mine = 0, open = 0, back = 0;
        foreach (var e in new[] { new V(.35f, .45f, 1.72f), new V(.30f, .47f, 1.80f), new V(.22f, .40f, 1.70f) }) Parallel.For(0, n, i => { float y = 1 - (i + .5f) * 2 / n, a = i * 2.39996323f, r = MathF.Sqrt(1 - y * y); var d = new V(r * MathF.Cos(a), y, r * MathF.Sin(a)); tree.Hit(e, d, 30, false, out int t); if (t < 0) Interlocked.Increment(ref open); else if (V.Dot(all.N(t), d) > 0) { Interlocked.Increment(ref back); hits.AddOrUpdate(-t - 1, 1, (_, c) => c + 1); } else if (t < own) Interlocked.Increment(ref mine); else hits.AddOrUpdate(t, 1, (_, c) => c + 1); });
        Console.WriteLine($"looking around: own {mine}, sky {open}, back sides {back}, other pieces {hits.Where(h => h.Key >= 0).Sum(h => h.Value)} of {3 * n}");
        foreach (var g in hits.GroupBy(h => { int t = h.Key < 0 ? -h.Key - 1 : h.Key; var c = all.C(t); return (h.Key < 0, MathF.Round(c.X * 5) / 5, MathF.Round(c.Y * 5) / 5, MathF.Round(c.Z * 5) / 5); }).OrderByDescending(g => g.Sum(h => h.Value)).Take(30)) Console.WriteLine($"  {(g.Key.Item1 ? "back " : "other")} {g.Sum(h => h.Value),6} rays on {g.Count(),4} triangles near {g.Key.Item2:f1} {g.Key.Item3:f1} {g.Key.Item4:f1}  finish {all.M[g.First().Key < 0 ? -g.First().Key - 1 : g.First().Key]}");
    }
}
static partial class Interior
{
    public static void Keys()
    {
        var p2 = panels.First(p => p.name == "mon2"); V a = p2.Point(-.17f, -.17f), b = p2.Point(.15f, -.17f), c = p2.Point(-.17f, -.23f); Console.WriteLine($"{a} {b} {c}"); var lo = V.Min(a, V.Min(b, c)) - new V(.06f); var hi = V.Max(a, V.Max(b, c)) + new V(.06f); var m = parts.First(p => p.name == "cabin_in").high;
        foreach (var g in Enumerable.Range(0, m.Tris).Where(t => { var q = m.C(t); return q.X > lo.X && q.Y > lo.Y && q.Z > lo.Z && q.X < hi.X && q.Y < hi.Y && q.Z < hi.Z; }).GroupBy(t => { var n = V.Normalize(m.N(t)); return (MathF.Round(n.X, 2), MathF.Round(n.Y, 2), MathF.Round(n.Z, 2)); }).OrderByDescending(g => g.Sum(t => m.N(t).Length())).Take(12)) Console.WriteLine($"{g.Key} {g.Count()} area {g.Sum(t => m.N(t).Length()) * 5000:f1} cm2 at {g.Aggregate(V.Zero, (s, t) => s + m.C(t)) / g.Count()}");
    }
}
