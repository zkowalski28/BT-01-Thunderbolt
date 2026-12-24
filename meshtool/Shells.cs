using V = System.Numerics.Vector3;
static partial class Interior
{
    // connected bits around the seats, for deciding what is cushion and what is frame
    public static void Shells()
    {
        var m = parts.First(p => p.name == "cabin_in").high.Weld(1e-5f, out _, out _); var up = Enumerable.Range(0, m.P.Count).ToArray(); int F(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
        for (int t = 0; t < m.Tris; t++) { up[F(m.T[3 * t])] = F(m.T[3 * t + 1]); up[F(m.T[3 * t + 1])] = F(m.T[3 * t + 2]); }
        foreach (var g in Enumerable.Range(0, m.Tris).GroupBy(t => F(m.T[3 * t]))) { if (!g.Any(t => m.M[t] == 20)) continue; V lo = new(9), hi = new(-9); foreach (int t in g) for (int k = 0; k < 3; k++) { lo = V.Min(lo, m.P[m.T[3 * t + k]]); hi = V.Max(hi, m.P[m.T[3 * t + k]]); } Console.WriteLine($"{g.Count(),6} tris  {lo:f3} .. {hi:f3}  " + string.Join(" ", g.GroupBy(t => m.M[t]).Select(q => $"{q.Key}:{q.Count()}"))); }
    }
}
