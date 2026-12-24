using V = System.Numerics.Vector3;

// The helicopter seen from the front, as line art for the status page of the main display. White on nothing; the display colours it.
static class FrontView
{
    public static void Write(string file, IEnumerable<Mesh> parts, int glass)
    {
        const int W = 1024, H = 512, S = 3; int w = W * S, h = H * S; float lo = 9, hi = -9, side = 0; foreach (var m in parts) { var (a, b) = m.Bounds(); if (m.Tris == 0) continue; lo = MathF.Min(lo, a.Y); hi = MathF.Max(hi, b.Y); side = MathF.Max(side, MathF.Max(-a.X, b.X)); } float midY = (lo + hi) / 2, k = .97f * MathF.Min(h / (hi - lo), w / (2 * side)); var depth = new float[w * h]; Array.Fill(depth, -99f); var nor = new V[w * h]; var id = new int[w * h]; int n = 0;
        foreach (var m in parts)
        {
            n++; for (int t = 0; t < m.Tris; t++)
            {
                V a = P(m.P[m.T[3 * t]]), b = P(m.P[m.T[3 * t + 1]]), c = P(m.P[m.T[3 * t + 2]]); var nn = m.N(t); if (nn.Length() < 1e-12f) continue; nn = V.Normalize(nn); int g = m.M[t] == glass ? 1000 : n; float det = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y); if (MathF.Abs(det) < 1e-6f) continue;
                int x0 = Math.Max(0, (int)MathF.Min(a.X, MathF.Min(b.X, c.X))), x1 = Math.Min(w - 1, (int)MathF.Max(a.X, MathF.Max(b.X, c.X)) + 1), y0 = Math.Max(0, (int)MathF.Min(a.Y, MathF.Min(b.Y, c.Y))), y1 = Math.Min(h - 1, (int)MathF.Max(a.Y, MathF.Max(b.Y, c.Y)) + 1);
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float px = x + .5f - a.X, py = y + .5f - a.Y, u = (px * (c.Y - a.Y) - (c.X - a.X) * py) / det, v = ((b.X - a.X) * py - px * (b.Y - a.Y)) / det; if (u < 0 || v < 0 || u + v > 1) continue; float z = a.Z + (b.Z - a.Z) * u + (c.Z - a.Z) * v; int i = y * w + x; if (z > depth[i]) { depth[i] = z; nor[i] = nn; id[i] = g; } }
            }
        }
        V P(V p) => new(w / 2f - p.X * k, h / 2f - (p.Y - midY) * k, p.Z); // seen from ahead, so its left is on our right
        var line = new bool[w * h]; Parallel.For(2, h - 2, y => { for (int x = 2; x < w - 2; x++) { int i = y * w + x; foreach (int j in new[] { i + 1, i + w }) { bool A = depth[i] > -90, B = depth[j] > -90; if (A != B || A && (MathF.Abs(depth[i] - depth[j]) > .10f || id[i] != id[j] && (id[i] == 1000 || id[j] == 1000))) line[i] = true; } } });
        var o = new byte[W * H * 4]; Parallel.For(0, H, y => { for (int x = 0; x < W; x++) { float ink = 0, body = 0; for (int dy = -1; dy < S + 1; dy++) for (int dx = -1; dx < S + 1; dx++) { int u = x * S + dx, v = y * S + dy; if (u < 0 || v < 0 || u >= w || v >= h) continue; if (line[v * w + u]) ink += 1; if (dx >= 0 && dy >= 0 && dx < S && dy < S && depth[v * w + u] > -90) body += (id[v * w + u] == 1000 ? .10f : .16f + .30f * MathF.Max(0, nor[v * w + u].Y * .7f + nor[v * w + u].Z * .3f)) / (S * S); } float a = MathF.Min(1, MathF.Max(body, ink / 4.5f)); int i = 4 * (y * W + x); o[i] = o[i + 1] = o[i + 2] = 255; o[i + 3] = (byte)(a * 255); } });
        Png.Write(file, W, H, o);
    }
}
