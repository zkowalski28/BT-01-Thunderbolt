using System;
using System.IO;
using System.Threading.Tasks;

// Sounds of the 2.18.0 weapons, made like the rest: arithmetic only. Loops hold whole cycles.
static partial class Own
{
    public static void ArsenalSounds(string dir)
    {
        Directory.CreateDirectory(dir);
        Parallel.Invoke(() => Save(dir, "BT_flame", .17, Flame()), () => Save(dir, "BT_bubble", .13, Bubble()), () => Save(dir, "BT_boing", .17, Boing()), () => Save(dir, "BT_beep", .10, Beep()), () => Save(dir, "BT_hole", .20, Hole()), () => Save(dir, "BT_beam", .20, Beam()), () => Save(dir, "BT_moo", .18, Moo()), () => Save(dir, "BT_disco", .16, Dance()));
    }
    static double Soft(double t, double a, double end, double b) => Math.Clamp(t / a, 0, 1) * Math.Clamp((end - t) / b, 0, 1);
    static double Frac(double x) => x - Math.Floor(x);
    static double Saw(double p) => 2 * Frac(p) - 1;
    // burning fuel under pressure: a low roar with a hiss on top, both flickering
    static double[] Flame() { int n = 4 * Rate; var lo = Filter(Filter(Noise(n, 911), 'h', 50), 'l', 320); var hi = Filter(Filter(Noise(n, 912), 'h', 1500), 'l', 6500); var slow = Level(Filter(Noise(n, 913), 'l', 9), 1); var x = new double[n]; for (int i = 0; i < n; i++) x[i] = lo[i] * 4.5 * (1 + .35 * slow[i]) + hi[i] * .55 * (1 + .25 * slow[(i + n / 3) % n]); return x; }
    // a chord that beats against itself
    static double[] Bubble() { int n = 4 * Rate; double[] f = { 110, 110.5, 164.75, 220.25, 329.5, 440.75 }; var x = new double[n]; for (int i = 0; i < n; i++) { double t = i / (double)Rate; for (int k = 0; k < f.Length; k++) x[i] += Math.Sin(Tau * f[k] * t + .8 * Math.Sin(Tau * .5 * t + k)) / (1 + k * .5); x[i] *= 1 + .3 * Math.Sin(Tau * 6 * t); } return x; }
    static double[] Boing() { int n = (int)(1.5 * Rate); var hit = Filter(Noise(n, 921), 'l', 900, .707, false); var x = new double[n]; double p = 0; for (int i = 0; i < n; i++) { double t = i / (double)Rate, f = 150 + 130 * Math.Exp(-t * 2.2) * Math.Sin(Tau * 11 * t) + 60 * t; p += f / Rate; x[i] = (Math.Sin(Tau * p) + .5 * Math.Sin(Tau * 2.01 * p) + .3 * Math.Sin(Tau * 3.03 * p)) * Math.Exp(-t * 2.6) * Soft(t, .004, 1.5, .1) + 4 * hit[i] * Math.Exp(-t * 45); } return x; }
    static double[] Beep() { int n = (int)(3.9 * Rate); var x = new double[n]; double at = 0; while (at < 3.8) { double gap = .5 - .11 * at; int a = (int)(at * Rate); for (int i = 0; i < .06 * Rate && a + i < n; i++) { double t = i / (double)Rate; x[a + i] += Math.Sin(Tau * 1480 * t) * Soft(t, .004, .06, .02); } at += Math.Max(.07, gap); } return x; }
    static double[] Hole() { int n = 6 * Rate; var lo = Filter(Filter(Noise(n, 931), 'h', 28), 'l', 120); var x = new double[n]; for (int i = 0; i < n; i++) { double t = i / (double)Rate; x[i] = lo[i] * 7 * (1 + .4 * Math.Sin(Tau * 2 * t)); for (int k = 0; k < 6; k++) { double u = Frac(t / 6 + k / 6.0), oct = u * 4; double phase = 55 * 16 * 6 / (4 * Math.Log(2)) * (1 - Math.Pow(2, -oct)); x[i] += .55 * Math.Sin(Tau * phase) * Math.Sin(Math.PI * u) * Math.Sin(Math.PI * u); } } return x; }
    static double[] Beam() { int n = (int)(4.6 * Rate); var lo = Filter(Filter(Noise(n, 941), 'h', 25, .707, false), 'l', 160, .707, false); var hi = Filter(Filter(Noise(n, 942), 'h', 700, .707, false), 'l', 5000, .707, false); var x = new double[n]; for (int i = 0; i < n; i++) { double t = i / (double)Rate, on = Soft(t, .02, 3.4, .6), tail = Math.Exp(-Math.Max(0, t - 2.8) * 1.6); x[i] = lo[i] * 9 * Math.Min(1, t / .02) * tail + (hi[i] * 1.2 + .5 * Saw(87 * t) * (1 + Math.Sin(Tau * 30 * t)) * .5 + .4 * Saw(130.5 * t)) * on + 5 * hi[i] * Math.Exp(-t * 9); x[i] *= Math.Clamp((4.6 - t) / .5, 0, 1); } return x; }
    // a buzzing throat behind three moving resonances
    static double[] Moo()
    {
        const double len = 1.9; int n = (int)(len * Rate); var src = new double[n]; double p = 0; var breath = Noise(n, 951);
        for (int i = 0; i < n; i++) { double t = i / (double)Rate, u = t / len, f = 118 + 52 * Math.Sin(Math.PI * Math.Pow(u, .75)) - 22 * u + 2.5 * Math.Sin(Tau * 5.5 * t); p += f / Rate; double q = Frac(p); src[i] = (q < .6 ? Math.Sin(Math.PI * q / .6) : -.55) + .05 * breath[i]; }
        var x = new double[n]; double[] s1 = new double[4], s2 = new double[4];
        for (int i = 0; i < n; i++) { double u = i / (double)n, open = Math.Clamp((u - .12) / .25, 0, 1); double[] f = { 260 + 330 * open, 720 + 380 * open, 2300, 3100 }, g = { 1, .55 * (.25 + .75 * open), .16 * open, .08 * open }; for (int k = 0; k < 4; k++) { double r = Math.Exp(-Math.PI * (70 + 40 * k) / Rate), y = (1 - r) * src[i] * 8 + 2 * r * Math.Cos(Tau * f[k] / Rate) * s1[k] - r * r * s2[k]; s2[k] = s1[k]; s1[k] = y; x[i] += y * g[k]; } x[i] *= Soft(i / (double)Rate, .12, len, .45); } return x;
    }
    // eight bars of our own at 122 beats a minute: kick, open hat, clap, an octave bass and stabs
    static double[] Dance()
    {
        const double beat = 60.0 / 122; int n = (int)Math.Round(32 * beat * Rate); var x = new double[n]; var hat = Filter(Noise(Rate, 961), 'h', 7000); var clap = Filter(Filter(Noise(Rate, 962), 'h', 900), 'l', 3500); int[] root = { 45, 45, 41, 43, 45, 45, 41, 40 }; bool[] minor = { true, true, false, false, true, true, false, true };
        void Add(double at, double len, Func<double, double> f) { int a = (int)(at * Rate); for (int i = 0; i < len * Rate; i++) x[(a + i) % n] += f(i / (double)Rate); } double Hz(int m) => 440 * Math.Pow(2, (m - 69) / 12.0);
        for (int b = 0; b < 32; b++)
        {
            double at = b * beat; int bar = b / 4, r = root[bar]; Add(at, .3, t => 1.5 * Math.Sin(Tau * (48 * t + 6.5 * (1 - Math.Exp(-t * 32)))) * Math.Exp(-t * 11) * Math.Min(1, t * 900)); Add(at + beat / 2, .16, t => .55 * hat[(int)(t * Rate)] * Math.Exp(-t * 17)); if (b % 2 == 1) Add(at, .2, t => 1.5 * clap[(int)(t * Rate)] * Math.Exp(-t * 19));
            for (int k = 0; k < 4; k++) { double f = Hz(r + (k % 2 == 0 ? 0 : 12)); Add(at + k * beat / 4, beat / 4, t => .5 * (Saw(f * t) * .5 + Math.Sin(Tau * f * t)) * Math.Exp(-t * 9) * Soft(t, .003, beat / 4, .01)); }
            if (b % 4 is 0 or 2 or 3) foreach (int m in new[] { 24, minor[bar] ? 27 : 28, 31 }) { double f = Hz(r + m); Add(at + (b % 4 == 2 ? beat / 2 : 0), .26, t => .13 * (Saw(f * t) + Saw(f * 1.006 * t)) * Math.Exp(-t * 7) * Soft(t, .004, .26, .03)); }
        }
        int[] tune = { 69, 72, 76, 74, 72, 74, 76, 79, 77, 76, 72, 69, 71, 74, 71, 67 }; for (int k = 0; k < 32; k++) { double f = Hz(tune[k % 16]), at = k * beat + (k % 4 == 3 ? beat / 2 : 0); Add(at, beat * .9, t => .22 * (Math.Sin(Tau * f * t + 1.5 * Math.Sin(Tau * f * t)) ) * Math.Exp(-t * 4) * Soft(t, .01, beat * .9, .05)); }
        return x;
    }
}
