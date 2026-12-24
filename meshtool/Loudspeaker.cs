using V = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;
using C = Bake.C;
using static Kit;

// The loudspeaker pod: a box with four square horns in front, and what it plays.
static class Loudspeaker
{
    static readonly int Gm = K(C.Gunmetal), St = K(C.Steel), Dk = K(C.Dark), Bl = K(C.Blade), Tip = K(C.Tip), Rb = K(C.Rubber), Olive = K(C.Pod);
    const float Y = -.225f;
    public static Mesh Pod()
    {
        var m = new Mesh(); V[] S(V2 o, float w, float h, float r, float z) => Rect(w, h, r, 3).Select(p => new V(o.X + p.X, Y + o.Y + p.Y, z)).ToArray(); var mid = V2.Zero;
        m.Add(Solid(new[] { S(mid, .300f, .250f, .03f, -.42f), S(mid, .330f, .280f, .03f, -.40f), S(mid, .330f, .280f, .03f, .06f), S(mid, .310f, .260f, .03f, .08f) }, Olive));
        foreach (float x in new[] { -.094f, .094f }) foreach (float y in new[] { -.078f, .078f })
        {
            var o = new V2(x, y); var q = o * .72f; // each horn starts as a round throat at the box and opens into a square mouth
            var loops = new[] { (.07f, .060f, .060f, .029f, 0f), (.14f, .072f, .070f, .030f, .15f), (.22f, .100f, .090f, .026f, .45f), (.30f, .142f, .120f, .018f, .8f), (.355f, .180f, .148f, .012f, 1f) }.Select(k => S(q + (o - q) * k.Item5, k.Item2, k.Item3, k.Item4, k.Item1)).ToList();
            m.Add(Shell(loops, .004f, Gm, Dk)); m.Add(Shell(new[] { S(o, .180f, .148f, .012f, .350f), S(o, .187f, .155f, .014f, .353f), S(o, .187f, .155f, .014f, .364f), S(o, .180f, .148f, .012f, .367f) }, .004f, Bl, Dk));
            m.Add(Lathe(new V(q.X, Y + q.Y, .08f), V.UnitZ, 14, St, (0, .024f), (.02f, .022f), (.05f, .010f), (.06f, .001f))); // the driver at the bottom of the horn
            for (int i = -1; i < 2; i++) m.Add(Box(new V(o.X + i * .045f, Y + o.Y, .345f), new V(.004f, .142f, .006f), .001f, St)); // guard bars
        }
        for (int i = 0; i < 7; i++) m.Add(Box(new V(0, Y + .075f - .025f * i, -.423f), new V(.21f, .008f, .012f), .002f, Bl, 0, .35f)); // cooling slats behind
        foreach (float k in new[] { -1f, 1f }) { m.Add(Box(new V(k * .167f, Y, -.17f), new V(.007f, .17f, .30f), .002f, Gm)); m.Add(Box(new V(k * .1715f, Y + .05f, -.17f), new V(.004f, .016f, .26f), .001f, Tip)); foreach (float z in new[] { -.30f, -.04f }) foreach (float y in new[] { -.07f, .07f }) m.Add(Lathe(new V(k * .169f, Y + y, z), new V(k, 0, 0), 6, St, (0, .006f), (.005f, .006f))); }
        m.Add(Box(new V(0, -.068f, 0), new V(.070f, .044f, .50f), .008f, Olive)); foreach (float z in new[] { -.178f, .178f }) { m.Add(Lathe(new V(0, -.050f, z), V.UnitY, 12, St, (0, .018f), (.026f, .018f), (.030f, .011f), (.050f, .011f))); }
        m.Add(Pipe(.008f, 8, Rb, new V(.03f, -.060f, -.24f), new V(.05f, -.070f, -.36f), new V(.06f, -.12f, -.445f), new V(.06f, Y + .06f, -.42f))); return m;
    }
}
static partial class Own
{
    // Wagner's Ride of the Valkyries (1856, free of copyright), played by our own horns: sixteen bars of nine eighths that run round without a gap.
    static double[] Ride()
    {
        const double unit = 60.0 / 88 / 6; const int bars = 16, bar = 18; int n = (int)(bars * bar * unit * Rate); var o = new double[n]; static double Hz(double k) => 440 * Math.Pow(2, (k - 69) / 12.0);
        void Horn(double at, double len, double note, double vol, double bright, params double[] detune)
        {
            int a = (int)(at * unit * Rate), m = (int)((len * unit + .10) * Rate); double f = Hz(note), lp = 0, lp2 = 0, held = len * unit * .93;
            for (int i = 0; i < m; i++)
            {
                double t = i / (double)Rate, v = 0; foreach (var d in detune) { double g = f * d * (1 + .0035 * Math.Min(1, t / .3) * Math.Sin(Tau * 5.4 * t)), p = g * t + d * 3.7; p -= Math.Floor(p); v += 2 * p - 1; } v /= detune.Length;
                double e = Math.Min(1, t / .022) * (.78 + .22 * Math.Exp(-t / .09)) * (t < held ? 1 : Math.Exp(-(t - held) / .035)), c = 1 - Math.Exp(-Tau * Math.Min(8000, bright * (.45 + .9 * e)) / Rate); lp += c * (v - lp); lp2 += c * (lp - lp2); o[(a + i) % n] += lp2 * e * vol;
            }
        }
        // each bar: three short notes, then two long ones; the fourth and eighth hold their last note
        int[][] tune = { new[] { 59, 54, 59, 62, 59 }, new[] { 62, 59, 62, 66, 62 }, new[] { 66, 62, 66, 69, 57 }, new[] { 62, 57, 62, 66, 0 }, new[] { 62, 57, 62, 66, 62 }, new[] { 66, 62, 66, 69, 66 }, new[] { 69, 66, 69, 73, 61 }, new[] { 66, 61, 66, 70, 0 } };
        int[][] chord = { new[] { 47, 50, 54 }, new[] { 47, 50, 54 }, new[] { 50, 54, 57 }, new[] { 50, 54, 57 }, new[] { 50, 54, 57 }, new[] { 50, 54, 57 }, new[] { 49, 54, 57 }, new[] { 46, 49, 54 } };
        var hiss = Filter(Noise(Rate, 77), 'h', 4000);
        for (int b = 0; b < bars; b++)
        {
            var q = tune[b % 8]; var c = chord[b % 8]; double t0 = b * bar; bool high = b >= 8; double[] at = { 0, 3, 4, 6, 12 }, len = { 3, 1, 2, q[4] == 0 ? 12 : 6, 6 };
            for (int i = 0; i < 5; i++) if (q[i] != 0) { Horn(t0 + at[i], len[i], q[i], .30, 1900, .996, 1.0, 1.004); Horn(t0 + at[i], len[i], q[i] - 12, .16, 1100, .998, 1.003); if (high) Horn(t0 + at[i], len[i], q[i] + 12, .17, 3000, .998, 1.002); }
            for (int g = 0; g < 3; g++) foreach (var (d, l) in new[] { (0, 3), (3, 1), (4, 2) }) foreach (int k in c) Horn(t0 + g * 6 + d, l * .7, k, .065, 1300, 1.0, 1.005); // the gallop underneath
            for (int s = 0; s < 18; s++) { int[] up = { 2, 1, 0, 1, 2, 1 }; Horn(t0 + s, .8, c[up[s % 6]] + 24 + (s % 6 == 0 ? 12 : 0), .045, 3800, 1.0, 1.006); } // violins
            foreach (double h in b % 4 == 3 ? new[] { 0.0, 6, 12, 14, 16 } : new[] { 0.0, 6, 12 }) { int a = (int)((t0 + h) * unit * Rate); for (int i = 0; i < Rate / 2; i++) { double t = i / (double)Rate; o[(a + i) % n] += .30 * Math.Sin(Tau * (Hz(c[0] - 12) * t + .8 * (1 - Math.Exp(-t / .03)))) * Math.Exp(-t / .16); } }
            if (b % 4 == 0) { int a = (int)(t0 * unit * Rate); for (int i = 0; i < Rate; i++) o[(a + i) % n] += .22 * hiss[i] * Math.Exp(-i / (.35 * Rate)); }
        }
        for (int i = 0; i < n; i++) o[i] = Math.Tanh(o[i] * 1.5); // driven hard, the way a loudspeaker on a helicopter would be
        return Filter(Filter(o, 'h', 260), 'l', 5200);
    }
}
