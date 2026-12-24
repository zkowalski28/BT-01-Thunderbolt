// Our own sound for the nose gun: 750 shots a minute, made from noise and decaying tones.
static partial class Own
{
    const double Shots = 12.5; // a second
    // One shot, t seconds after it: the crack at the muzzle, the thump behind it, and the ring of the breech.
    static void Shot(double[] o, double at, double vol, int seed, bool round)
    {
        var r = new Random(seed); int a = (int)(at * Rate), m = (int)(.42 * Rate); double hi = 0, mid1 = 0, mid2 = 0, low = 0, ph = 0, bend = 1 + .05 * (r.NextDouble() - .5); double[] ring = { 1730 * bend, 2610 * bend, 3890 * bend };
        for (int i = 0; i < m; i++)
        {
            int j = a + i; if (round) j %= o.Length; else if (j >= o.Length) return; double t = i / (double)Rate, w = r.NextDouble() * 2 - 1; hi += .55 * (w - hi); mid1 += .16 * (w - mid1); mid2 += .025 * (w - mid2); low += .008 * (w - low);
            ph += Tau * (52 + 120 * Math.Exp(-t / .018)) / Rate; double rise = 1 - Math.Exp(-t / .0004), v = 1.5 * (w - hi) * Math.Exp(-t / .0045) + 2.2 * (mid1 - mid2) * Math.Exp(-t / .021) + 1.05 * Math.Sin(ph) * Math.Exp(-t / .050) + 5 * low * Math.Exp(-t / .11);
            for (int k = 0; k < 3; k++) v += .075 * Math.Sin(Tau * ring[k] * t + k) * Math.Exp(-t / (.020 - .004 * k)); // breech
            if (t > .030) { double u = t - .030; v += .12 * w * Math.Exp(-u / .004) + .06 * Math.Sin(Tau * 3150 * bend * u) * Math.Exp(-u / .012); } // the empty case leaving
            o[j] += Math.Tanh(1.6 * v) * rise * vol;
        }
    }
    // the drive; 784 turns fit the loop exactly
    static void Motor(double[] o, Func<double, double> speed, double vol) { double p = 0; for (int i = 0; i < o.Length; i++) { double s = speed(i / (double)Rate); p += Tau * (784 / 1.92) * s / Rate; o[i] += vol * s * (Math.Sin(p) + .5 * Math.Sin(2 * p + 1) + .25 * Math.Sin(5 * p)); } }
    static double[] GunLoop() { const int shots = 24; var o = new double[(int)(shots / Shots * Rate)]; var r = new Random(5); for (int k = 0; k < shots; k++) Shot(o, k / Shots + .0012 * r.NextDouble(), .9 + .2 * r.NextDouble(), 100 + k, true); Motor(o, _ => 1, .035); return o; }
    static double[] GunStart() { var o = new double[(int)(.55 * Rate)]; Shot(o, .001, 1.05, 77, false); Motor(o, t => t < .3 ? .4 + 2 * t : Math.Max(0, 1 - (t - .3) / .25), .035); return o; }
    // the last shot rolling away over the ground, and the barrels running down
    static double[] GunEnd()
    {
        var o = new double[(int)(2.4 * Rate)]; Shot(o, .001, .8, 99, false); var r = new Random(31); double a = 0, b = 0;
        for (int i = 0; i < o.Length; i++) { double t = i / (double)Rate, w = r.NextDouble() * 2 - 1, roll = .75 + .25 * Math.Sin(Tau * 3.1 * t + 1) * Math.Exp(-t); a += (.05 * Math.Exp(-t / .8) + .008) * (w - a); b += .004 * (w - b); o[i] += 2.4 * (a - b) * roll * Math.Exp(-t / .42) * (1 - Math.Exp(-t / .015)) * Math.Min(1, (2.4 - t) / .3); }
        Motor(o, t => Math.Exp(-t / .5) * Math.Min(1, (2.4 - t) / .3), .03); return o;
    }
}
