using V = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;
using static Kit;
using C = Bake.C;

// Fairings: where one part runs into another, a curved strip leaves the first along its own surface and lands along the other, so the two meet flush and no hard cut shows.
static partial class Airframe
{
    // The body and tail as they come from the model, set before anything here is asked for. Doors move, so nothing may land on them.
    static Mesh body = new(), shroud = new(), doors = new(); static readonly Dictionary<string, (Bvh tree, Mesh m)> targets = new();
    static List<(float y, float x)> rearSection; // half widths of the body just behind the mast housing
    public static void Use(Dictionary<string, Mesh> g)
    {
        body = new Mesh(); body.Add(g["fuselage"], 0); body.Add(g["bottom_panel"], 0); shroud = new Mesh(); shroud.Add(g["fin"], 0); doors = new Mesh(); foreach (var d in g.Keys.Where(k => k.StartsWith("door_") || k.Contains("windshield") || k.Contains("quarter_glass"))) doors.Add(g[d], 9); targets.Clear();
        var t = new Bvh(body); t.Freeze(); rearSection = new(); for (float y = -.64f; y < .775f; y += .02f) { float d = MathF.Min(t.Hit(new V(3, y, -.53f), -V.UnitX, 9, false, out _), t.Hit(new V(3, y, -.55f), -V.UnitX, 9, false, out _)); if (d < 3) rearSection.Add((y, 3 - d)); }
    }
    static float RearWidth(float y) { var r = rearSection; if (r == null || r.Count == 0 || y < r[0].y || y > r[^1].y) return -1; int i = Math.Min((int)((y - r[0].y) / .02f), r.Count - 2); return Lerp(r[i].x, r[i + 1].x, Math.Clamp((y - r[i].y) / (r[i + 1].y - r[i].y), 0, 1)); }
    static (Bvh tree, Mesh m) Target(string name, Func<Mesh[]> parts)
    {
        lock (targets) { if (targets.TryGetValue(name, out var t)) return t; var m = new Mesh(); foreach (var p in parts()) m.Add(p, p == doors ? 9 : 0); var b = new Bvh(m); b.Freeze(); return targets[name] = (b, m); }
    }
    static Mesh HullSkin() => Skinned(Steps(-.50f, -5.30f, .12f).Select(HullRing).ToList());
    static Mesh NacSkin() => Skinned(NacLoops()); static Mesh SponSkin() => Skinned(SponZ().Select(z => SponRing(z)).ToList());
    static Mesh Skinned(List<V[]> l) => Strip(l, 0);

    // lines: neighbouring paths over the first part, each running from its free side into the other part. ra and rb: how far the strip reaches along the first and the second.
    static Mesh Fillet(IReadOnlyList<V[]> lines, (Bvh tree, Mesh m) on, float ra, float rb, int mat, bool closed, int seg = 6)
    {
        int n = lines.Count; var ok = new bool[n]; var P = new V[n]; var Q = new V[n]; var R = new V[n]; var up = new V[n];
        for (int i = 0; i < n; i++)
        {
            var l = lines[i]; for (int s = 0; s + 1 < l.Length && !ok[i]; s++)
            {
                var d = l[s + 1] - l[s]; float len = d.Length(); if (len < 1e-5f) continue; d /= len; float h = on.tree.Hit(l[s], d, len, false, out int tri); if (h >= len || tri < 0) continue; if (on.m.M[tri] == 9) break;
                var q = l[s] + d * h; float back = ra; var p = q; int k = s; var at = q; while (back > 0) { float r = V.Distance(at, l[k]); if (r >= back) { p = at + (l[k] - at) * (back / r); back = 0; } else { back -= r; at = l[k]; if (--k < 0) { p = at; break; } } }
                var nb = V.Normalize(on.m.N(tri)); if (V.Dot(nb, d) > 0) nb = -nb;
                var side = lines[(i + 1) % n][Math.Min(s, lines[(i + 1) % n].Length - 1)] - lines[(i + n - 1) % n][Math.Min(s, lines[(i + n - 1) % n].Length - 1)]; if (!closed && i == 0) side = lines[1][Math.Min(s, lines[1].Length - 1)] - l[s]; if (!closed && i == n - 1) side = l[s] - lines[n - 2][Math.Min(s, lines[n - 2].Length - 1)];
                var na = V.Normalize(V.Cross(side, d)); up[i] = na; P[i] = p; Q[i] = q; R[i] = nb; ok[i] = true;
            }
        }
        // all the first normals point the same way round; outwards is away from the middle of the lines, or up out of the corner for an open run
        var mid = V.Zero; int c = 0; for (int i = 0; i < n; i++) if (ok[i]) { mid += Q[i]; c++; } var o = new Mesh(); if (c < 2) return o; mid /= c;
        if (closed) { float sum = 0; for (int i = 0; i < n; i++) if (ok[i]) sum += V.Dot(up[i], Q[i] - mid); if (sum < 0) for (int i = 0; i < n; i++) up[i] = -up[i]; } else { float sum = 0; for (int i = 0; i < n; i++) if (ok[i]) sum += V.Dot(up[i], openSide); if (sum < 0) for (int i = 0; i < n; i++) up[i] = -up[i]; }
        var ring = new V[n][];
        for (int i = 0; i < n; i++)
        {
            if (!ok[i]) continue; var nb = R[i]; var d = up[i] - nb * V.Dot(up[i], nb); if (d.Length() < .05f) { ok[i] = false; continue; } d = V.Normalize(d); V land = Q[i]; bool found = false;
            for (float r = rb; r > .004f && !found; r *= .6f) { var from = Q[i] + d * r + nb * .06f; float h = on.tree.Hit(from, -nb, .13f, false, out int tri); if (h < .13f && MathF.Abs(h - .06f) < .22f * r + .003f && tri >= 0 && on.m.M[tri] != 9) { land = from - nb * h; found = true; } }
            if (!found) { ok[i] = false; continue; }
            var pts = new V[seg + 1]; for (int k = 0; k <= seg; k++) { float t = (float)k / seg; pts[k] = P[i] * (1 - t) * (1 - t) + Q[i] * 2 * t * (1 - t) + land * t * t; } pts[0] -= up[i] * .0012f; pts[seg] -= nb * .0012f; ring[i] = pts;
        }
        for (int i = 0; i < (closed ? n : n - 1); i++)
        {
            int j = (i + 1) % n; if (!ok[i] || !ok[j] || V.Distance(ring[i][seg], ring[j][seg]) > .25f + V.Distance(ring[i][0], ring[j][0]) * 2) continue; int b = o.P.Count; o.P.AddRange(ring[i]); o.P.AddRange(ring[j]); var want = up[i] + R[i];
            for (int k = 0; k < seg; k++) foreach (var (x, y, z) in new[] { (b + k, b + k + 1, b + seg + 1 + k + 1), (b + k, b + seg + 1 + k + 1, b + seg + 1 + k) }) { bool f = V.Dot(V.Cross(o.P[y] - o.P[x], o.P[z] - o.P[x]), want) > 0; o.T.AddRange(f ? new[] { x, y, z } : new[] { x, z, y }); o.M.Add(mat); }
        }
        return o.Weld(1e-5f, out _, out _);
    }
    [ThreadStatic] static V openSide;
    static Mesh OpenFillet(IReadOnlyList<V[]> lines, (Bvh, Mesh) on, float ra, float rb, V facing) { openSide = facing; return Fillet(lines, on, ra, rb, Skin, false); }
    static List<V[]> Along(IReadOnlyList<V[]> rings) => Enumerable.Range(0, rings[0].Length).Select(i => rings.Select(r => r[i]).ToArray()).ToList(); // rings, free end first, to lines

    public static Mesh SkidFairing() // where the skid legs enter the belly
    {
        var on = Target("belly", () => new[] { body, HullSkin(), SponSkin(), TailBoat() }); var m = new Mesh(); foreach (var rings in Parts.LegRings()) m.Add(Fillet(Along(rings), on, .045f, .040f, Gm, true)); return m;
    }
    // The belly box ends in a steep step; this carries its lines back and up until they lie in the keel.
    public static Mesh TailBoat()
    {
        V[] R(float z) { float t = Math.Clamp((-.42f - z) / .80f, 0, 1), e = t * t * (3 - 2 * t) * .35f + t * .65f, w = Lerp(.366f, .225f, e), y = Lerp(-.772f, -.335f, e), top = Lerp(-.45f, -.20f, t); return Poly(Both((w - .01f, top), (w, y + .06f), (w - .07f, y)), .025f, 3).Select(p => new V(p.X, p.Y, z)).ToArray(); }
        return Shell(Steps(-.42f, -1.22f, .08f).Select(R).ToList(), .006f, Skin, Dk);
    }
}
