using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging;
using V = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;

// Flat views of every instrument panel. Buttons, knobs, switches and windows are found in the relief itself, so lettering always lands beside the thing it names.
partial class Panel
{
    public string name; public V O, N, R, U; public float w0, w1, h0, h1; public const int K = 4; // pixels per millimetre in the relief
    public int W, H; public float[] z; public int[] tri; public bool[] flat; public List<Spot> spots = new();
    public class Spot { public int id; public float x0, y0, x1, y1, rise; public int size; public bool round; public float X => (x0 + x1) / 2; public float Y => (y0 + y1) / 2; public float Wd => x1 - x0; public float Ht => y1 - y0; } // metres on the panel, y up; rise above the plate around it, negative for a window or a hole
    public Panel(string name, V o, V n, V up, float w0, float w1, float h0, float h1) { this.name = name; O = o; N = V.Normalize(n); R = V.Normalize(V.Cross(up, -N)); U = V.Cross(-N, R); (this.w0, this.w1, this.h0, this.h1) = (w0, w1, h0, h1); W = (int)((w1 - w0) * 1000 * K); H = (int)((h1 - h0) * 1000 * K); }
    public V2 At(V p) { var d = p - O; return new(V.Dot(d, R), V.Dot(d, U)); }
    public float Height(V p) => V.Dot(p - O, N);
    public V Point(float x, float y) { int i = Math.Clamp((int)((x - w0) * 1000 * K), 0, W - 1), j = Math.Clamp((int)((h1 - y) * 1000 * K), 0, H - 1); return O + R * x + U * y + N * z[j * W + i]; }
    float[] baseZ; public short[] spotAt; public float lo, hi; // from the deepest plate to the top of the tallest knob, along the panel's normal
    public int Px(float x, float y) => Math.Clamp((int)((h1 - y) * 1000 * K), 0, H - 1) * W + Math.Clamp((int)((x - w0) * 1000 * K), 0, W - 1);
    public float Base(float x, float y) { float b = baseZ[Px(x, y)]; return float.IsNaN(b) ? 0 : b; }
    public void Scan(Mesh m, Bvh tree)
    {
        z = new float[W * H]; tri = new int[W * H]; var plane = new (short, short, short, int)[W * H]; const float reach = .06f;
        Parallel.For(0, H, y => { for (int x = 0; x < W; x++) { var o = O + R * (w0 + (x + .5f) / K / 1000) + U * (h1 - (y + .5f) / K / 1000) + N * reach; float t = tree.Hit(o, -N, .2f, false, out int q); int i = y * W + x; tri[i] = q; z[i] = q < 0 ? -.14f : reach - t; if (q >= 0) { var n = V.Normalize(m.N(q)); plane[i] = ((short)MathF.Round(n.X * 20), (short)MathF.Round(n.Y * 20), (short)MathF.Round(n.Z * 20), 0); } } });
        // connected patches without a step or a bend
        var id = new int[W * H]; Array.Fill(id, -1); var stack = new Stack<int>(); var patches = new List<(int n, int x0, int y0, int x1, int y1, float z, float slope)>();
        for (int s = 0; s < id.Length; s++)
        {
            if (id[s] >= 0) continue; int k = patches.Count, n = 0, x0 = W, y0 = H, x1 = 0, y1 = 0; float zs = 0; id[s] = k; stack.Push(s); var fn = tri[s] < 0 ? V.Zero : V.Normalize(m.N(tri[s]));
            while (stack.Count > 0) { int i = stack.Pop(); int x = i % W, y = i / W; n++; zs += z[i]; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { int u = x + dx, v = y + dy; if (u < 0 || v < 0 || u >= W || v >= H) continue; int j = v * W + u; if (id[j] >= 0 || tri[j] < 0 != tri[i] < 0) continue; if (tri[i] >= 0) { if (MathF.Abs(z[i] - z[j]) > .0004f) continue; if (V.Dot(V.Normalize(m.N(tri[j])), fn) < .985f) continue; } id[j] = k; stack.Push(j); } }
            patches.Add((n, x0, y0, x1, y1, zs / n, V.Dot(fn, N)));
        }
        // big level patches are the plates; everything else hangs together in clumps
        flat = new bool[W * H]; for (int i = 0; i < flat.Length; i++) { var p = patches[id[i]]; flat[i] = tri[i] >= 0 && p.n > 2600 * K * K && p.slope > .9f; }
        var seen = new bool[W * H]; int count = 0;
        for (int s = 0; s < seen.Length; s++)
        {
            if (seen[s] || flat[s]) continue; seen[s] = true; stack.Push(s); int n = 0, x0 = W, y0 = H, x1 = 0, y1 = 0; float rim = 0, top = -9, zs = 0; int rn = 0; bool edge = false;
            while (stack.Count > 0) { int i = stack.Pop(); int x = i % W, y = i / W; n++; top = MathF.Max(top, z[i]); zs += z[i]; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); if (x == 0 || y == 0 || x == W - 1 || y == H - 1) edge = true; foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { int u = x + dx, v = y + dy; if (u < 0 || v < 0 || u >= W || v >= H) continue; int j = v * W + u; if (flat[j]) { rim += z[j]; rn++; } else if (!seen[j]) { seen[j] = true; stack.Push(j); } } }
            if (edge || n < 6 * K * K || rn == 0) continue; float r = rim / rn, w = (x1 - x0 + 1f) / K / 1000, h = (y1 - y0 + 1f) / K / 1000; if (w > .12f || h > .12f) continue;
            spots.Add(new Spot { x0 = w0 + x0 / (1000f * K), x1 = w0 + (x1 + 1) / (1000f * K), y0 = h1 - (y1 + 1) / (1000f * K), y1 = h1 - y0 / (1000f * K), size = n / K / K, rise = top - r > .0008f ? top - r : zs / n - r, round = MathF.Abs(w - h) < .12f * w && n / (float)((x1 - x0 + 1) * (y1 - y0 + 1)) is > .72f and < .84f }); count++;
        }
        { var s = Enumerable.Range(0, z.Length).Where(i => flat[i]).Select(i => z[i]).OrderBy(q => q).ToArray(); lo = s[s.Length / 50] - .012f; hi = s[s.Length - 1 - s.Length / 50] + .045f; }
        // height of the plate under and around everything that stands on it: spread in from the level parts
        baseZ = new float[W * H]; Array.Fill(baseZ, float.NaN); var q0 = new Queue<int>(); for (int i = 0; i < z.Length; i++) if (flat[i]) { baseZ[i] = z[i]; q0.Enqueue(i); }
        while (q0.Count > 0) { int i = q0.Dequeue(), x = i % W, y = i / W; for (int k = 0; k < 4; k++) { int u = x + (k == 0 ? 1 : k == 1 ? -1 : 0), v = y + (k == 2 ? 1 : k == 3 ? -1 : 0); if (u < 0 || v < 0 || u >= W || v >= H) continue; int j = v * W + u; if (!float.IsNaN(baseZ[j])) continue; baseZ[j] = baseZ[i]; q0.Enqueue(j); } }
        // reading order: rows from the top, left to right
        var left = spots.OrderByDescending(s => s.Y).ToList(); spots = new(); while (left.Count > 0) { float y = left[0].Y, tol = MathF.Max(.004f, left[0].Ht * .4f); var row = left.Where(s => MathF.Abs(s.Y - y) < tol).OrderBy(s => s.X).ToList(); spots.AddRange(row); left.RemoveAll(row.Contains); } for (int i = 0; i < spots.Count; i++) spots[i].id = i;
        spotAt = new short[W * H]; Array.Fill(spotAt, (short)-1); foreach (var s in spots.OrderByDescending(s => s.Wd * s.Ht)) for (int y = Math.Max(0, (int)((h1 - s.y1) * 1000 * K) - 2); y < Math.Min(H, (h1 - s.y0) * 1000 * K + 2); y++) for (int x = Math.Max(0, (int)((s.x0 - w0) * 1000 * K) - 2); x < Math.Min(W, (s.x1 - w0) * 1000 * K + 2); x++) spotAt[y * W + x] = (short)s.id;
    }
    public void Save(string file)
    {
        using var w = new BinaryWriter(File.Create(file)); void Put<T>(T[] a) where T : unmanaged => w.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(a.AsSpan())); Put(z); Put(tri); Put(flat); Put(baseZ); Put(spotAt); w.Write(lo); w.Write(hi); w.Write(spots.Count); foreach (var s in spots) { w.Write(s.id); w.Write(s.x0); w.Write(s.y0); w.Write(s.x1); w.Write(s.y1); w.Write(s.rise); w.Write(s.size); w.Write(s.round); }
    }
    public void Load(string file)
    {
        using var r = new BinaryReader(new BufferedStream(File.OpenRead(file), 1 << 20)); T[] Get<T>() where T : unmanaged { var a = new T[W * H]; r.BaseStream.ReadExactly(System.Runtime.InteropServices.MemoryMarshal.AsBytes(a.AsSpan())); return a; } z = Get<float>(); tri = Get<int>(); flat = Get<bool>(); baseZ = Get<float>(); spotAt = Get<short>(); lo = r.ReadSingle(); hi = r.ReadSingle(); int n = r.ReadInt32(); for (int i = 0; i < n; i++) spots.Add(new Spot { id = r.ReadInt32(), x0 = r.ReadSingle(), y0 = r.ReadSingle(), x1 = r.ReadSingle(), y1 = r.ReadSingle(), rise = r.ReadSingle(), size = r.ReadInt32(), round = r.ReadBoolean() });
    }
    public Bitmap Relief(int k = 2)
    {
        var b = new Bitmap(W * k / K, H * k / K); int st = K / k; var s = z.Where((_, i) => tri[i] >= 0).OrderBy(q => q).ToArray(); float lo = s[s.Length / 20], hi = s[s.Length * 19 / 20] + .004f;
        for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++) { int i = y * st * W + x * st; float a = z[i], c = x > 0 && y > 0 ? z[(y * st - 1) * W + x * st - 1] : a; int v = (int)Math.Clamp(90 + 90 * (a - lo) / (hi - lo) + Math.Clamp((a - c) * 50000, -50, 50), 0, 255); b.SetPixel(x, y, tri[i] < 0 ? Color.Navy : flat[i] ? Color.FromArgb(v, v, v) : Color.FromArgb(v, v * 3 / 4, v / 2)); }
        return b;
    }
    public void Report(string dir)
    {
        using var b = Relief(2); using var g = Graphics.FromImage(b); using var f = new Font("Arial", 11, FontStyle.Bold, GraphicsUnit.Pixel); float S = 2000;
        foreach (var s in spots) { var r = new RectangleF((s.x0 - w0) * S, (h1 - s.y1) * S, s.Wd * S, s.Ht * S); g.DrawRectangle(s.rise > 0 ? Pens.Lime : Pens.Cyan, r.X, r.Y, r.Width, r.Height); g.DrawString(s.id.ToString(), f, Brushes.Yellow, r.X + 1, r.Y + 1); }
        Console.WriteLine($"{name} levels: " + string.Join("  ", Enumerable.Range(0, z.Length).Where(i => flat[i]).GroupBy(i => MathF.Round(z[i] * 2000) / 2).OrderByDescending(q => q.Count()).Take(9).Select(q => $"{q.Key}mm {q.Count() / 160000f * 10:f0}cm2")));
        b.Save($"{dir}/panel_{name}.png"); Console.WriteLine($"{name}: {spots.Count} spots, {spots.Count(s => s.round)} round, picture {b.Width}x{b.Height}");
    }
}
static partial class Interior
{
    public static List<Panel> panels;
    public static void FindPanels()
    {
        var all = new Mesh(); foreach (var p in parts) if (p.name is "cabin_in" or "roof_in" or "noseframe_in") all.Add(p.high); var tree = new Bvh(all); tree.Freeze(); Panel.Sight = tree; V left = new(-.2204f, 0, .9754f), right = new(.2205f, 0, .9754f);
        panels = new()
        {
            new("dash", new(0, .16f, 2.44f), -V.UnitZ, V.UnitY, -.26f, .26f, -.21f, .22f),
            new("dashL", new(-.32f, .108f, 2.42f), -left, V.UnitY, -.14f, .12f, -.13f, .13f),
            new("dashR", new(.33f, .108f, 2.42f), -right, V.UnitY, -.12f, .14f, -.13f, .13f),
            new("console", new(0, -.1010f, 2.3752f), new(0, .56f, -.83f), new(0, .83f, .56f), -.11f, .11f, -.32f, .10f),
            new("side", new(-.30f, -.10f, 2.05f), new(.57f, .82f, 0), V.UnitZ, -.17f, .17f, -.46f, .22f),
            new("mon1", new(-.45f, .14f, .96f), new(.9857f, .1687f, 0), V.UnitY, -.30f, .33f, -.24f, .24f),
            new("mon2", new(-.444f, .032f, 1.498f), new(.8490f, .4402f, -.2922f), V.UnitY, -.22f, .22f, -.30f, .18f),
            new("keys", new(-.3233f, -.1360f, 1.4431f), new(.51f, .84f, -.18f), new(-.85f, .44f, .30f), -.21f, .21f, -.075f, .085f),
            new("overhead", new(0, .70f, 1.60f), -V.UnitY, V.UnitZ, -.30f, .30f, -.95f, .45f),
            new("backwall", new(0, .25f, .70f), V.UnitZ, V.UnitY, -.32f, .32f, -.32f, .50f),
        };
        ulong key = 1469598103934665603; void Mix(float v) => key = (key ^ (uint)BitConverter.SingleToInt32Bits(v)) * 1099511628211; foreach (var q in all.P) { Mix(q.X); Mix(q.Y); Mix(q.Z); } foreach (var i in all.T) Mix(i); foreach (var p in panels) { Mix(p.w0); Mix(p.w1); Mix(p.h0); Mix(p.h1); Mix(p.O.X + p.N.X); }
        // looking at every panel takes a while and gives the same answer until the model changes
        var dir = Path.Combine(".cache", "panels", key.ToString("x")); Parallel.ForEach(panels, p => { var file = Path.Combine(dir, p.name); if (File.Exists(file)) { p.Load(file); return; } p.Scan(all, tree); Directory.CreateDirectory(dir); p.Save(file); });
    }
}
