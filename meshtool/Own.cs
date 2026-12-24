using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using V = System.Numerics.Vector3;

// Blue Thunder's own sounds and damage pictures, made from nothing but arithmetic. Loops hold whole cycles, so they join without a click.
static partial class Own
{
    const int Rate = 44100; const double Tau = 2 * Math.PI;

    public static void Sounds(string dir)
    {
        Directory.CreateDirectory(dir);
        Parallel.Invoke(() => Save(dir, "BT_speaker", .20, Ride()), () => Save(dir, "BT_skip_motor", .16, Motor()), () => Save(dir, "BT_bags", .16, Gas()), () => Save(dir, "BT_chute", .18, Canopy()), () => Save(dir, "BT_pulse", .20, Pulse()), () => Save(dir, "BT_fire", .17, Tone(true, new double[] { -25, -19, -22, -25, -28 }, Fire())), () => Save(dir, "BT_gun_loop", .21, Tone(true, new double[] { -19, -20, -21.5, -27, -32 }, GunLoop())), () => Save(dir, "BT_gun_start", .13, Tone(false, new double[] { -19, -20, -21.5, -27, -32 }, GunStart())), () => Save(dir, "BT_gun_end", .06, Tone(false, new double[] { -22, -21, -21.5, -28, -34 }, GunEnd())), () => Save(dir, "BT_rotor_out", .172, Tone(true, new double[] { -25, -21, -20.5, -24, -34 }, Rotor())), () => Save(dir, "BT_rotor_in", .27, Tone(true, new double[] { -14, -14.5, -21, -28, -38 }, Cabin())), () => Save(dir, "BT_rotor_far", .19, Tone(true, new double[] { -21, -20, -23.5, -32, -53 }, Far())),
            () => Save(dir, "BT_turbine", .18, Tone(true, new double[] { -40, -23.5, -20.5, -21.5, -26 }, Turbine())), () => Save(dir, "BT_startup", .165, Tone(false, new double[] { -36, -21, -20, -27, -31 }, Startup())), () => { var (l, r) = Music(); var t = Tone(false, new double[] { -19.5, -21, -26, -30, -33 }, l, r); Save(dir, "BT_takeoff", .18, t); });
    }

    // ---- tools
    static double[] Noise(int n, int seed) { var r = new Random(seed); var x = new double[n]; for (int i = 0; i < n; i++) x[i] = r.NextDouble() * 2 - 1; return x; }
    // a filter run twice round the loop, so its end runs into its start
    static double[] Filter(double[] x, char kind, double f, double q = .707, bool loop = true)
    {
        double w = Tau * f / Rate, a = Math.Sin(w) / (2 * q), c = Math.Cos(w), b0, b1, b2, a0 = 1 + a;
        if (kind == 'l') { b0 = b2 = (1 - c) / 2; b1 = 1 - c; } else if (kind == 'h') { b0 = b2 = (1 + c) / 2; b1 = -(1 + c); } else { b0 = a; b1 = 0; b2 = -a; }
        var y = new double[x.Length]; double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
        for (int pass = loop ? 0 : 1; pass < 2; pass++) for (int i = 0; i < x.Length; i++) { double v = (b0 * x[i] + b1 * x1 + b2 * x2 + 2 * c * y1 - (1 - a) * y2) / a0; x2 = x1; x1 = x[i]; y2 = y1; y1 = v; y[i] = v; }
        return y;
    }
    static void Mix(double[] a, double[] b, double k) { for (int i = 0; i < a.Length; i++) a[i] += b[i] * k; }
    static double Rms(double[] x) => Math.Sqrt(x.Sum(v => v * v) / x.Length);
    static double[] Level(double[] x, double to) { double k = to / Math.Max(1e-9, Rms(x)); for (int i = 0; i < x.Length; i++) x[i] *= k; return x; }
    // sets how loud each fifth of the range is (20-80, 80-250, 250-800, 800-2500, 2500-8000 Hz), so the sounds carry on small speakers and sit at the level the game mixes for
    static double[][] Tone(bool loop, double[] db, params double[][] ch)
    {
        double[] edge = { 20, 80, 250, 800, 2500, 8000 }; var o = ch.Select(c => new double[c.Length]).ToArray();
        for (int b = 0; b < 5; b++) { var part = ch.Select(c => { var y = c; for (int k = 0; k < 2; k++) y = Filter(Filter(y, 'h', edge[b], .707, loop), 'l', edge[b + 1], .707, loop); return y; }).ToArray(); double r = Math.Sqrt(part.Average(q => Rms(q) * Rms(q))), g = Math.Pow(10, db[b] / 20) / Math.Max(1e-9, r); for (int c = 0; c < ch.Length; c++) Mix(o[c], part[c], g); }
        return o;
    }
    static void Save(string dir, string name, double loud, params double[][] ch)
    {
        double k = loud / Math.Sqrt(ch.Average(c => Rms(c) * Rms(c))); int n = ch[0].Length, m = ch.Length;
        using var w = new BinaryWriter(File.Create(Path.Combine(dir, name + ".wav"))); w.Write("RIFF"u8); w.Write(36 + n * 2 * m); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)m); w.Write(Rate); w.Write(Rate * 2 * m); w.Write((short)(2 * m)); w.Write((short)16); w.Write("data"u8); w.Write(n * 2 * m);
        double top = 0; for (int i = 0; i < n; i++) foreach (var c in ch) { double v = c[i] * k; top = Math.Max(top, Math.Abs(v)); w.Write((short)(32000 * Math.Tanh(v * 1.02) / Math.Tanh(1.02 * Math.Max(1, 1)) * .98)); }
        Console.WriteLine($"{name}: {n / (double)Rate:f1} s, {m} channel(s), level {loud:f2}, highest peak before the soft limit {top:f2}");
    }

    // ---- the rotor. Four blades that are not quite alike, 28 passes a second in the file; the game plays it at .90 of that at 378 turns a minute.
    const double Pass = 28; static readonly double[] blade = { 1.0, .93, 1.05, .96 }, early = { 0, .0006, -.0004, .0003 };
    static double[] Beats(double seconds, double pass, Func<double, int, double> shape, double from, double to)
    {
        int n = (int)(seconds * Rate); var x = new double[n]; int beats = (int)Math.Round(seconds * pass);
        for (int k = 0; k < beats; k++) { double t0 = k / pass + early[k % 4]; int a = (int)((t0 + from) * Rate), b = (int)((t0 + to) * Rate); for (int i = a; i < b; i++) x[((i % n) + n) % n] += blade[k % 4] * shape(i / (double)Rate - t0, k); }
        return x;
    }
    // the rescue parachute: the rocket's crack, lines running out, the canopy filling with a deep clap, then cloth in the wind
    static double[] Canopy()
    {
        int n = (int)(5.0 * Rate); var hi = Filter(Filter(Noise(n, 821), 'h', 900), 'l', 6000); var lo = Filter(Filter(Noise(n, 822), 'h', 45), 'l', 260); var mid = Filter(Filter(Noise(n, 823), 'h', 250), 'l', 1400); var x = new double[n];
        for (int i = 0; i < n; i++) { double t = i / (double)Rate, clap = t - 1.55, end = Math.Clamp((5.0 - t) / 1.2, 0, 1), flap = Math.Pow(.5 + .5 * Math.Sin(Tau * 6.5 * t + 1.3 * Math.Sin(Tau * 1.7 * t)), 3); x[i] = 3.2 * hi[i] * Math.Exp(-t * 26) + 1.1 * mid[i] * Math.Min(1, t / .05) * Math.Exp(-Math.Max(0, t - .5) * 4) + (clap > 0 ? 7.5 * lo[i] * Math.Exp(-clap * 9) + 1.6 * mid[i] * Math.Exp(-clap * 14) : 0) + (t > 1.6 ? .55 * mid[i] * flap * end * Math.Min(1, (t - 1.6) / .3) : 0); }
        return x;
    }
    // gas rushing into four bags: a crack, then a hiss that drops as they fill, with cloth beating in it
    static double[] Gas()
    {
        int n = (int)(2.3 * Rate); var hi = Filter(Filter(Noise(n, 811), 'h', 1800), 'l', 7000); var lo = Filter(Filter(Noise(n, 812), 'h', 140), 'l', 700); var x = new double[n];
        for (int i = 0; i < n; i++) { double t = i / (double)Rate, a = Math.Min(1, t / .02) * Math.Exp(-t * 1.1) * Math.Clamp((2.3 - t) / .4, 0, 1), flap = .5 + .5 * Math.Sin(Tau * (17 * t - 2.4 * t * t)); x[i] = a * (hi[i] * .9 + lo[i] * 1.5 * flap * Math.Exp(-t * .7)) + 1.4 * lo[i] * Math.Exp(-t * 38); }
        return x;
    }
    static double Bump(double t, double w) => -t / w * Math.Exp(.5 - t * t / (2 * w * w));
    static double[] Swish(int n, double pass, int seed, double lo, double hi, double sharp, double lag)
    {
        var x = Filter(Filter(Noise(n, seed), 'h', lo), 'l', hi); for (int i = 0; i < n; i++) { double p = (i / (double)Rate - lag) * pass; x[i] *= .12 + Math.Pow(.5 + .5 * Math.Cos(Tau * p), sharp) * blade[(((int)Math.Round(p) % 4) + 4) % 4]; } return x;
    }
    // the electric motor and belt of the Skipper rack at full speed; the plugin plays it slower while the drums wind up
    static double[] Motor()
    {
        const double s = 2; int n = (int)(s * Rate); var x = new double[n];
        foreach (var (f, a) in new[] { (410.0, 1.0), (820, .55), (1230, .30), (2050, .16), (86, .5) }) for (int i = 0; i < n; i++) { double t = i / (double)Rate; x[i] += a * (1 + .12 * Math.Sin(Tau * 7 * t)) * Math.Sin(Tau * f * t + .25 * Math.Sin(Tau * 14 * t)); }
        x = Level(x, 1); var belt = Filter(Filter(Noise(n, 41), 'h', 700), 'l', 3200); for (int i = 0; i < n; i++) belt[i] *= .35 + Math.Pow(.5 + .5 * Math.Cos(Tau * 7 * i / Rate), 3); Mix(x, Level(belt, 1), .35); return x;
    }
    // burning fuel: a low roar that breathes unevenly, a flutter over it, and crackles of many sizes
    // the Blackout's burst: a crack, a thump, a tone that falls away and the crackle of sparks after it
    static double[] Pulse()
    {
        const double s = 2.6; int n = (int)(s * Rate); var r = new Random(91); var x = new double[n]; var crack = Level(Filter(Noise(n, 92), 'h', 1400), 1); var body = Level(Filter(Noise(n, 93), 'l', 180), 1); double a = 0, c = 0;
        for (int i = 0; i < n; i++) { double t = i / (double)Rate, f = 90 + 2300 * Math.Exp(-t / .13); a += Tau * f / Rate; c += Tau * (38 + 60 * Math.Exp(-t / .06)) / Rate; x[i] = 2.2 * crack[i] * Math.Exp(-t / .018) + .9 * body[i] * Math.Exp(-t / .30) + .8 * Math.Sin(a + .8 * Math.Sin(a * .5)) * Math.Exp(-t / .22) + 1.5 * Math.Sin(c) * Math.Exp(-t / .28); }
        for (int k = 0; k < 120; k++) { double at = .12 + 2.2 * Math.Pow(r.NextDouble(), 1.6), size = (.12 + .5 * r.NextDouble()) * Math.Exp(-at / .9), len = .0012 + .004 * r.NextDouble(); int p = (int)(at * Rate); for (int i = 0; i < (int)(len * 6 * Rate) && p + i < n; i++) x[p + i] += size * Math.Exp(-i / (double)Rate / len) * (r.NextDouble() * 2 - 1); }
        for (int i = 0; i < Rate / 20; i++) x[n - 1 - i] *= i / (Rate / 20.0); return x;
    }
    static double[] Fire()
    {
        const double s = 7; int n = (int)(s * Rate); var r = new Random(77); double[] Slow(int seed, double f) => Level(Filter(Noise(n, seed), 'l', f), 1); // whole loop, so the end meets the start
        var x = Level(Filter(Filter(Noise(n, 71), 'h', 45), 'l', 320), 1); var breath = Slow(72, 1.6); var flutter = Slow(73, 11); for (int i = 0; i < n; i++) x[i] *= Math.Exp(.38 * breath[i] + .22 * flutter[i]);
        var hiss = Level(Filter(Filter(Noise(n, 74), 'h', 900), 'l', 5200), .22); for (int i = 0; i < n; i++) x[i] += hiss[i] * Math.Exp(.5 * breath[i] + .4 * flutter[i]);
        for (int k = 0; k < 190; k++) { int a = r.Next(n); double size = Math.Pow(r.NextDouble(), 3.5) * 3 + .25, f = 700 + 2600 * r.NextDouble(), len = .0016 + .007 * r.NextDouble(); for (int i = 0; i < (int)(len * 6 * Rate); i++) { double t = i / (double)Rate; x[(a + i) % n] += size * Math.Exp(-t / len) * (r.NextDouble() * 1.4 - .7 + .5 * Math.Sin(Tau * f * t)); } }
        return x;
    }
    static double[] Rotor()
    {
        const double s = 10; int n = (int)(s * Rate); var x = Level(Beats(s, Pass, (t, k) => Bump(t, .0042) + .55 * Bump(t - .006, .0021), -.03, .04), 1);
        Mix(x, Level(Filter(x, 'b', 92, 1.6), 1), .45); Mix(x, Level(Swish(n, Pass, 11, 260, 1500, 9, .002), 1), .46); Mix(x, Level(Swish(n, Pass, 12, 1400, 6500, 4, .006), 1), .20); Mix(x, Level(Filter(Filter(Noise(n, 13), 'l', 240), 'h', 40), 1), .22);
        for (int i = 0; i < n; i++) { double t = i / (double)Rate; x[i] *= 1 + .07 * Math.Sin(Tau * .3 * t) + .05 * Math.Sin(Tau * .7 * t + 1) + .04 * Math.Sin(Tau * 7 * t); }
        return x;
    }
    static double[] Cabin()
    {
        const double s = 10; int n = (int)(s * Rate); var x = Level(Filter(Beats(s, Pass, (t, k) => Bump(t, .0055), -.04, .05), 'l', 190), 1); var gear = new double[n];
        foreach (var (f, a) in new[] { (868.0, 1.0), (1736, .35), (644, .5), (2121, .22) }) for (int i = 0; i < n; i++) { double t = i / (double)Rate; gear[i] += a * (1 + .3 * Math.Sin(Tau * 7 * t)) * Math.Sin(Tau * f * t + .5 * Math.Sin(Tau * 7 * t) + .8 * Math.Sin(Tau * .4 * t)); }
        Mix(x, Level(gear, 1), .11); Mix(x, Level(Filter(Filter(Noise(n, 21), 'l', 420), 'h', 60), 1), .42); Mix(x, Level(Swish(n, Pass, 22, 300, 1400, 5, .003), 1), .20); Mix(x, Level(Filter(Filter(Noise(n, 23), 'h', 1500), 'l', 5000), 1), .07);
        for (int i = 0; i < n; i++) x[i] *= 1 + .05 * Math.Sin(Tau * .3 * i / Rate) + .03 * Math.Sin(Tau * 7 * i / Rate); return x;
    }
    static double[] Far()
    {
        const double s = 10; int n = (int)(s * Rate); var dry = Beats(s, 25, (t, k) => Bump(t, .006) + .4 * Bump(t - .009, .004), -.04, .05); var x = (double[])dry.Clone();
        foreach (var (d, a) in new[] { (.083, .42), (.171, .30), (.29, .22), (.43, .14) }) { int o = (int)(d * Rate); for (int i = 0; i < n; i++) x[i] += a * dry[((i - o) % n + n) % n]; }
        x = Level(Filter(Filter(x, 'l', 260), 'h', 28), 1); Mix(x, Level(Filter(Filter(Noise(n, 31), 'l', 170), 'h', 40), 1), .35);
        for (int i = 0; i < n; i++) { double t = i / (double)Rate; x[i] *= 1 + .16 * Math.Sin(Tau * .2 * t) + .12 * Math.Sin(Tau * .5 * t + 2) + .07 * Math.Sin(Tau * 1.1 * t + 4); } return x;
    }
    // ---- one small turboshaft: two shafts that beat against each other, blade buzz, hiss and a little roar
    static double[] Turbine()
    {
        const double s = 8; int n = (int)(s * Rate); var x = new double[n];
        foreach (var (f, a, b) in new[] { (1184.0, 1.0, .35), (1973.0, .8, .5), (2368, .30, .7), (3157, .42, .8), (3946, .20, 1.0), (5919, .10, 1.4) }) for (int i = 0; i < n; i++) { double t = i / (double)Rate; x[i] += a * Math.Sin(Tau * f * t + b * Math.Sin(Tau * .75 * t) + .4 * b * Math.Sin(Tau * 2.125 * t + f)); }
        x = Level(x, 1); Mix(x, Level(Filter(Filter(Noise(n, 41), 'h', 1800), 'l', 8000), 1), .55); Mix(x, Level(Filter(Noise(n, 42), 'b', 330, .6), 1), .60); return x;
    }
    static double[] Startup()
    {
        const double s = 12.2; int n = (int)(s * Rate); var x = new double[n]; double ph = 0, pw = 0; var hiss = Level(Filter(Filter(Noise(n, 51), 'h', 900, .7, false), 'l', 5200, .7, false), 1); var roar = Level(Filter(Noise(n, 52), 'b', 260, .7, false), 1); var tick = Filter(Noise(n, 53), 'h', 2500, .7, false);
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)Rate, up = 1 - Math.Exp(-Math.Max(0, t - .5) / 4.2), f = 70 + 830 * up, end = Math.Clamp((s - t) / 1.6, 0, 1), on = Math.Clamp((t - .12) / .3, 0, 1); ph += Tau * f / Rate; pw += Tau * (396 + 4 * Math.Sin(Tau * .5 * t)) / Rate;
            double v = .16 * on * Math.Clamp((5 - t) / 2 + 1, .35, 1) * (Math.Sin(pw) + .35 * Math.Sin(2 * pw) + .18 * Math.Sin(3 * pw)); // fuel pump
            v += .75 * Math.Clamp((t - .5) / 2, 0, 1) * (Math.Sin(ph) * .6 + .4 * Math.Sin(ph * 1.667) + .2 * Math.Sin(ph * 2.667)) * (.4 + .6 * up); // both shafts winding up
            v += hiss[i] * .34 * up * up; double lit = Math.Max(0, t - 3.6); v += roar[i] * (t < 3.6 ? 0 : .9 * Math.Exp(-lit / .5) * Math.Min(1, lit / .04) + .28 * (1 - Math.Exp(-lit / .8))); // light-off
            if (t > .9 && t < 5.2) { double p = t * 6.5 % 1 / 6.5; v += tick[i] * .8 * Math.Exp(-p / .0022); } // igniters
            foreach (var c in new[] { .02, .34 }) if (t > c) v += tick[i] * 1.3 * Math.Exp(-(t - c) / .004) + .5 * Math.Sin(Tau * 170 * (t - c)) * Math.Exp(-(t - c) / .018); // switches
            x[i] = v * end;
        }
        return x;
    }

    // ---- take-off music: our own tune, 112 beats a minute in E minor, 32 bars
    static (double[], double[]) Music()
    {
        const double beat = 60.0 / 112, bar = 4 * beat; const int bars = 32; int n = (int)((bars * bar + 3) * Rate); var L = new double[n]; var R = new double[n]; var send = new double[n];
        static double Hz(int note) => 440 * Math.Pow(2, (note - 69) / 12.0);
        // a saw without the harsh fold-over: the step is rounded over one sample
        static double Saw(double p, double d) { p -= Math.Floor(p); double v = 2 * p - 1; if (p < d) { double q = p / d; v -= q + q - q * q - 1; } else if (p > 1 - d) { double q = (p - 1) / d; v -= q * q + q + q + 1; } return v; }
        void Note(double at, double len, int note, double vol, double pan, double attack, double release, double cut, double sweep, double wet, params double[] detune)
        {
            int a = (int)(at * Rate), m = (int)((len + release) * Rate); double f = Hz(note), lp = 0, lp2 = 0;
            for (int i = 0; i < m && a + i < n; i++)
            {
                double t = i / (double)Rate, v = 0; foreach (var d in detune) { double g = f * d; v += Saw(g * t + d * 7.13, g / Rate); } v /= detune.Length;
                double c = 1 - Math.Exp(-Tau * Math.Min(9000, cut * (1 + sweep * Math.Exp(-t / .16))) / Rate); lp += c * (v - lp); lp2 += c * (lp - lp2);
                double e = Math.Min(1, t / attack) * (t < len ? 1 : Math.Max(0, 1 - (t - len) / release)); v = lp2 * e * vol; L[a + i] += v * (1 - pan); R[a + i] += v * (1 + pan); send[a + i] += v * wet;
            }
        }
        int[][] chord = { new[] { 40, 52, 55, 59 }, new[] { 36, 52, 55, 60 }, new[] { 43, 50, 55, 59 }, new[] { 38, 50, 54, 57 }, new[] { 40, 52, 55, 59 }, new[] { 36, 52, 55, 60 }, new[] { 45, 52, 57, 60 }, new[] { 47, 51, 54, 59 } };
        // tune: (beat inside eight bars, length in beats, note)
        var tune = new (double b, double l, int k)[] { (0, 1.5, 71), (1.5, .5, 74), (2, 2, 76), (4, 1.5, 74), (5.5, .5, 72), (6, 2, 67), (8, 1.5, 71), (9.5, .5, 74), (10, 1.5, 79), (11.5, .5, 78), (12, 3, 74), (15, 1, 71), (16, 1.5, 76), (17.5, .5, 78), (18, 2, 79), (20, 1.5, 76), (21.5, .5, 74), (22, 2, 72), (24, 1.5, 76), (25.5, .5, 72), (26, 2, 69), (28, 2, 71), (30, 2, 75) };
        for (int b = 0; b < bars; b++)
        {
            var c = chord[b % 8]; double t0 = b * bar; bool full = b >= 8, last = b >= bars - 1;
            for (int k = 1; k < 4; k++) Note(t0, bar * .98, c[k] + 12, .085 * (b < 4 ? .5 + b * .125 : 1), (k - 2) * .5, .25, .5, 900 + 45 * Math.Min(b, 24), 0, .5, .994, 1.0, 1.007);
            if (last) { Note(t0, bar, 28, .22, 0, .01, 2, 500, 2, .2, 1, 1.004); Note(t0, bar, 64, .12, 0, .01, 2.5, 2200, 1, .6, .996, 1, 1.004); break; }
            if (b >= 4) for (int e = 0; e < 8; e++) Note(t0 + e * beat / 2, beat * .36, c[0] - (e % 8 == 6 ? -12 : 0), .25, 0, .004, .05, 340, 4, .03, 1, 1.005);
            if (b >= 2) for (int s = 0; s < 16; s++) { int[] up = { 1, 2, 3, 2, 1, 3, 2, 3 }; Note(t0 + s * beat / 4, beat * .13, c[up[s % 8]] + 24, .05 + (s % 4 == 0 ? .02 : 0), s % 2 == 0 ? -.55 : .55, .003, .07, 1500 + 60 * b, 2, .45, 1); }
        }
        foreach (int from in new[] { 8, 16, 24 }) foreach (var (b, l, k) in tune) { double at = from * bar + b * beat; if (at >= (bars - 1) * bar) continue; Note(at, l * beat * .92, k, .135, 0, .02, .12, 2600, 1.2, .5, .997, 1.003); if (from >= 16) Note(at, l * beat * .92, k - 12, .075, .3, .02, .12, 1800, 1, .3, 1, 1.006); if (from == 24) Note(at, l * beat * .9, k + (k % 12 is 4 or 11 or 9 ? 3 : 4), .05, -.4, .03, .12, 2300, 1, .5, 1.002); }
        var hatN = Filter(Noise(Rate, 61), 'h', 7000); var snN = Filter(Filter(Noise(Rate, 62), 'h', 900), 'l', 8000);
        void Hit(double at, double vol, Func<double, int, double> f, double len, double wet) { int a = (int)(at * Rate); for (int i = 0; i < (int)(len * Rate) && a + i < n; i++) { double v = vol * f(i / (double)Rate, i); L[a + i] += v; R[a + i] += v; send[a + i] += v * wet; } }
        for (int b = 4; b < bars; b++)
        {
            double t0 = b * bar; if (b == bars - 1) { Hit(t0, .7, (t, i) => Math.Sin(Tau * (48 * t + 5 * (1 - Math.Exp(-t / .03)))) * Math.Exp(-t / .25), .9, 0); Hit(t0, .3, (t, i) => hatN[i % Rate] * Math.Exp(-t / .7), 2.6, .3); break; }
            foreach (var q in b < 8 ? new[] { 0.0, 2 } : new[] { 0, 1.5, 2, 3.5 }) Hit(t0 + q * beat, .62, (t, i) => Math.Sin(Tau * (47 * t + 4.5 * (1 - Math.Exp(-t / .028)))) * Math.Exp(-t / .14), .5, 0);
            if (b >= 8) foreach (var q in new[] { 1.0, 3 }) Hit(t0 + q * beat, .34, (t, i) => (snN[i] * Math.Exp(-t / .085) + .6 * Math.Sin(Tau * 185 * t) * Math.Exp(-t / .05)), .5, .35);
            for (int e = 0; e < 8; e++) Hit(t0 + e * beat / 2, e % 2 == 1 ? .13 : .07, (t, i) => hatN[i] * Math.Exp(-t / (e == 7 ? .09 : .025)), .3, 0);
            if (b % 8 == 7) for (int s = 0; s < 4; s++) { double f = 170 - 28 * s; Hit(t0 + (3 + s * .25) * beat, .36, (t, i) => Math.Sin(Tau * (f * t + 1.6 * (1 - Math.Exp(-t / .03)))) * Math.Exp(-t / .13), .5, .3); }
        }
        // echo on the dotted eighth, crossing sides, then a gentle squeeze
        int dl = (int)(.75 * beat * Rate); var el = new double[n]; var er = new double[n]; for (int i = 0; i < n; i++) { el[i] = send[i] + (i >= dl ? .42 * er[i - dl] : 0); er[i] = i >= dl ? .42 * el[i - dl] + .3 * send[i - dl] : 0; }
        for (int i = 0; i < n; i++) { double fade = Math.Clamp((n - i) / (1.5 * Rate), 0, 1); L[i] = Math.Tanh((L[i] + .30 * (i >= dl ? el[i - dl] : 0)) * 1.1) * fade; R[i] = Math.Tanh((R[i] + .30 * er[i]) * 1.1) * fade; }
        return (L, R);
    }

    // ---- what the skin turns into when it is hit. The game multiplies the paint by the colour and shows a spot sooner the higher its alpha; the relief replaces the normal one, so the seams stay in it.
    public static void Damage(string dir, float[] seams, int big)
    {
        const int N = 2048; var rnd = new Random(77); var dark = new float[N * N]; var bare = new float[N * N]; var soon = new float[N * N]; var h = new float[N * N]; int step = big / N;
        var grid = new float[4][]; int[] cells = { 16, 48, 160, 512 }; for (int o = 0; o < 4; o++) { grid[o] = new float[cells[o] * cells[o]]; for (int i = 0; i < grid[o].Length; i++) grid[o][i] = (float)rnd.NextDouble(); }
        float Value(int o, float x, float y) { int c = cells[o]; float fx = x / N * c, fy = y / N * c; int ix = (int)fx, iy = (int)fy; float tx = fx - ix, ty = fy - iy; tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty); float G(int a, int b) => grid[o][(b % c) * c + a % c]; return (G(ix, iy) * (1 - tx) + G(ix + 1, iy) * tx) * (1 - ty) + (G(ix, iy + 1) * (1 - tx) + G(ix + 1, iy + 1) * tx) * ty; }
        Parallel.For(0, N, y => { for (int x = 0; x < N; x++) { int i = y * N + x; float a = Value(0, x, y), b = Value(1, x, y), c = Value(2, x, y), d = Value(3, x, y); soon[i] = .50f + .16f * (a - .5f) + .14f * (b - .5f) + .08f * (c - .5f); h[i] = seams[y * step * big + x * step] * .8f + 2.2f * (b - .5f) + .7f * (c - .5f) + .12f * (d - .5f); float soot = Math.Clamp((.55f * a + .45f * b - .60f) * 5, 0, 1); dark[i] = soot * (.35f + .4f * c); } });
        void Spot(double cx, double cy, double r, Action<int, float> put) { int x0 = Math.Max(0, (int)(cx - r)), x1 = Math.Min(N - 1, (int)(cx + r)), y0 = Math.Max(0, (int)(cy - r)), y1 = Math.Min(N - 1, (int)(cy + r)); for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { double d = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r; if (d < 1) put(y * N + x, (float)d); } }
        for (int k = 0; k < 1500; k++) { double r = 12 + 34 * rnd.NextDouble(); float deep = (float)(r * (.05 + .07 * rnd.NextDouble())); Spot(rnd.NextDouble() * N, rnd.NextDouble() * N, r, (i, d) => { float q = 1 - d * d; h[i] -= deep * q * q; soon[i] += .10f * q; }); } // dents
        for (int k = 0; k < 900; k++) { double x = rnd.NextDouble() * N, y = rnd.NextDouble() * N, a = rnd.NextDouble() * Tau, len = 20 + 90 * rnd.NextDouble(), w = .8 + 1.4 * rnd.NextDouble(); for (double s = 0; s < len; s += 1) { float f = (float)(1 - s / len); Spot(x + Math.Cos(a) * s, y + Math.Sin(a) * s, w + .6, (i, d) => { bare[i] = Math.Max(bare[i], f * (1 - d) * 1.6f); soon[i] = Math.Max(soon[i], .55f + .2f * f * (1 - d)); h[i] = Math.Min(h[i], h[i] - .05f * (1 - d)); }); } } // scratches
        for (int k = 0; k < 1000; k++) // holes: torn rim, bare metal round it, soot beyond, a tail of soot down the airflow
        {
            double x = rnd.NextDouble() * N, y = rnd.NextDouble() * N, r = 2.1 + 2.6 * Math.Pow(rnd.NextDouble(), 2); if (k % 7 != 0 && k > 0) { x = Math.Clamp(lastX + (rnd.NextDouble() - .5) * 110, 0, N - 1); y = Math.Clamp(lastY + (rnd.NextDouble() - .5) * 60, 0, N - 1); } else { lastX = x; lastY = y; }
            Spot(x, y, r * 5, (i, d) => { float q = 1 - d; dark[i] = Math.Max(dark[i], .75f * q); soon[i] = Math.Max(soon[i], .55f + .35f * q); }); Spot(x, y, r * 1.9, (i, d) => { bare[i] = Math.Max(bare[i], d > .45f ? 1.3f * (1 - d) / .55f : 0); h[i] += d > .5f ? 1.5f * (1 - d) : 0; soon[i] = Math.Max(soon[i], .97f - .1f * d); }); Spot(x, y, r, (i, d) => { dark[i] = Math.Max(dark[i], d < .8f ? 2 : 1); bare[i] = 0; h[i] -= 4 * (1 - d); soon[i] = 1; });
        }
        var c1 = new byte[N * N * 4]; var c2 = new byte[N * N * 4];
        Parallel.For(0, N, y => { for (int x = 0; x < N; x++)
        {
            int i = y * N + x, j = 4 * i; float d = Math.Clamp(dark[i], 0, 1), b = Math.Clamp(bare[i], 0, 1), v = 254 * (1 - d * .97f); v = v * (1 - b) + 215 * b; c1[j] = (byte)v; c1[j + 1] = (byte)(v * (1 - .012f * d)); c1[j + 2] = (byte)(v * (1 - .03f * d)); c1[j + 3] = (byte)(255 * Math.Clamp(soon[i], .3f, 1));
            float dx = h[y * N + Math.Min(x + 1, N - 1)] - h[y * N + Math.Max(x - 1, 0)], dy = h[Math.Max(y - 1, 0) * N + x] - h[Math.Min(y + 1, N - 1) * N + x]; var q = V.Normalize(new V(-dx * .55f, -dy * .55f, 1)); c2[j] = (byte)(127.5f + 127.5f * q.X); c2[j + 1] = (byte)(127.5f + 127.5f * q.Y); c2[j + 2] = (byte)(127.5f + 127.5f * q.Z); c2[j + 3] = 255;
        } });
        Png.Write(dir + "/BT_Damage.png", N, N, c1); Png.Write(dir + "/BT_DamageNormal.png", N, N, c2);
        // the inside of a window: clear in the middle, a breath of dust towards the seal, a few wiper arcs that only show against the light
        const int G = 512; var gl = new byte[G * G * 4]; Parallel.For(0, G, y => { for (int x = 0; x < G; x++) { float u = (x + .5f) / G, w = (y + .5f) / G, e = Math.Min(Math.Min(u, 1 - u), Math.Min(w, 1 - w)), rim = MathF.Exp(-e / .035f), arc = MathF.Sqrt((u - .5f) * (u - .5f) + (w + .3f) * (w + .3f)), wipe = .5f + .5f * MathF.Sin(arc * 260); int j = 4 * (y * G + x); gl[j] = 112; gl[j + 1] = 124; gl[j + 2] = 126; gl[j + 3] = (byte)(255 * Math.Clamp(.20f * rim * (.7f + .6f * Value(2, x * 4, y * 4)) + .010f * wipe + .012f * Value(1, x * 4, y * 4), 0, 1)); } });
        Png.Write(dir + "/BT_GlassIn.png", G, G, gl);
    }
    static double lastX, lastY;
}
