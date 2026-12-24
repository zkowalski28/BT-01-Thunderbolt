using V = System.Numerics.Vector3;
using V2 = System.Numerics.Vector2;

// What each surface of the cockpit is made of: colour, shine and fine relief for every point.
static partial class Interior
{
    static float Rnd(int x, int y, int z) { uint h = (uint)(x * 73856093 ^ y * 19349663 ^ z * 83492791); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; h *= 0x27d4eb2d; h ^= h >> 13; return (h & 0xffffff) / 16777215f; }
    static float Noise(V p) { int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y), z = (int)MathF.Floor(p.Z); float u = p.X - x, v = p.Y - y, w = p.Z - z; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); w = w * w * (3 - 2 * w); float L(float a, float b, float t) => a + (b - a) * t; return L(L(L(Rnd(x, y, z), Rnd(x + 1, y, z), u), L(Rnd(x, y + 1, z), Rnd(x + 1, y + 1, z), u), v), L(L(Rnd(x, y, z + 1), Rnd(x + 1, y, z + 1), u), L(Rnd(x, y + 1, z + 1), Rnd(x + 1, y + 1, z + 1), u), v), w); }
    static float Fbm(V p, int n = 4) { float s = 0, a = .5f, t = 0; for (int i = 0; i < n; i++) { s += a * Noise(p); t += a; p = p * 2.03f + new V(7.1f, 3.3f, 5.7f); a *= .5f; } return s / t; }
    static float Step(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
    static readonly V Wall = new(60, 66, 72), Frame = new(46, 51, 57), Quilted = new(43, 46, 50), Desk = new(66, 71, 75), Casing = new(50, 52, 54), Crinkle = new(33, 34, 36), Plate = new(80, 84, 86), Breakers = new(108, 112, 113), Bare = new(158, 160, 160), Primer = new(118, 124, 84), Knob = new(25, 25, 27), Cloth = new(50, 50, 48);

    // paint over metal: orange peel, worn edges, dirt in the corners
    static Coat Painted(in At e, V c, float gloss, float wear = 1, float grain = .5f)
    {
        float big = Fbm(e.p * 9), fine = Noise(e.p * 900), mid = Fbm(e.p * 60, 3); var o = new Coat { c = c * (.90f + .16f * big + .05f * (fine - .5f) * grain * 2), gloss = gloss * (.85f + .3f * mid), h = (Noise(e.p * 1400) - .5f) * 2.2e-5f * grain };
        float hold = 1 - Step(.10f, .75f, e.ao) , dirt = MathF.Min(1, hold * .55f + e.seam * .55f) * (.55f + .6f * mid); o.c *= 1 - .45f * dirt; o.gloss *= 1 - .5f * dirt;
        float worn = Step(.30f, .62f, e.edge * (.35f + 1.15f * Fbm(e.p * 130, 3)) * wear); if (worn > 0) { o.c = V.Lerp(o.c, Bare * (.62f + .3f * fine), worn * .8f); o.metal = worn * .75f; o.gloss = o.gloss + (.45f - o.gloss) * worn; o.h -= 4e-5f * worn; }
        float s = Noise(new V(e.p.X * 40 + e.p.Y * 900, e.p.Y * 60 + e.p.Z * 700, e.p.Z * 45)); if (s > .955f && mid > .52f) { float k = (s - .955f) * 12 * wear; o.c = V.Lerp(o.c, new V(140), MathF.Min(.35f, k)); } // hairline scratches
        return o;
    }
    static Coat Plastic(in At e, V c, float gloss, float grain = 1) { float n = Noise(e.p * 1100), b = Fbm(e.p * 14); var o = new Coat { c = c * (.92f + .12f * b + .06f * (n - .5f)), gloss = gloss * (.9f + .2f * b), h = (n - .5f) * 3e-5f * grain }; o.c *= 1 - .35f * MathF.Min(1, e.seam + (1 - Step(.1f, .6f, e.ao)) * .6f); o.c = V.Lerp(o.c, o.c * 1.6f + new V(10), Step(.35f, .9f, e.edge) * .45f); return o; }
    static Coat Metal(in At e, V c, float gloss) { float n = Fbm(e.p * 200, 2), b = Fbm(e.p * 30); var o = new Coat { c = c * (.82f + .25f * b), metal = .85f, gloss = gloss * (.7f + .5f * n) }; o.c *= 1 - .5f * MathF.Min(1, e.seam + (1 - Step(.05f, .5f, e.ao)) * .6f); return o; }
    // wrinkle finish of the instrument board
    static Coat Wrinkle(in At e, V c) { float a = MathF.Abs(Fbm(e.p * 420, 2) - .5f) * 2, r = 1 - MathF.Min(1, a * 5); var o = Painted(e, c, .30f, .75f, .2f); o.h += r * 5e-5f; o.c *= .90f + .22f * r; return o; }

    static Coat Paint(in At e)
    {
        if (e.panel >= 0 && !Outsider(e) && Panels(e, out var c)) return c;
        var o = e.finish == Web ? Webbing(e) : e.finish == 31 ? Metal(e, new V(120), .5f) : e.finish == 32 ? Painted(e, new V(38, 62, 44), .4f, 1.1f) : Around(e); if (e.finish != Web) OnDecal(e, ref o); return o;
    }
    // what stands in the box of a panel without belonging to it: the clipboard, and the dashboard's hood, whose walls run far out from the board
    static bool Outsider(in At e)
    {
        var f = panels[e.panel]; if (parts[e.part].name == "cabinfit_in" && (e.finish is 17 or 18 or 22 or 23 or 29 || e.finish == 28 && f.name != "keys")) return true; if (e.finish == 16) return true; if (!f.name.StartsWith("dash") || e.tri < 0) return false;
        float lo = 9, hi = -9; for (int k = 0; k < 3; k++) { float h = f.Height(highAll.P[highAll.T[3 * e.tri + k]]); lo = MathF.Min(lo, h); hi = MathF.Max(hi, h); } return hi - lo > .03f || f.Height(e.p) > .045f || e.p.Z < 2.392f && e.p.Y > .15f && MathF.Abs(e.p.X) < .30f;
    }
    static bool Panels(in At e, out Coat o)
    {
        var f = panels[e.panel]; int id = f.spotAt[f.Px(e.px, e.py)]; float bas = f.Base(e.px, e.py), X = (e.px - f.w0) * 2000, Y = (f.h1 - e.py) * 2000; o = default; bool top = e.face > .62f; string n = f.name;
        if (n is "mon1" && (X < 168 || X > 1222 || Y < 88)) return false; if (n is "mon2" && (X < 116 || X > 742 || Y < 116 || Y > 628)) return false; if (n == "backwall" && X < 386) return false; if (n == "overhead" && (X < 132 || X > 1068 || Y < 170 || Y > 2640)) return false; if (n == "side" && X < 316) return false; if (n == "side" && Y > 1262 && id < 0) return false; if (n == "keys" && (Y < 24 || X < 40 || parts[e.part].name == "cabin_in" && !(id >= 0 && e.rise > .0006f))) return false; /* only the keys and their tray; the desk itself is desk */ if (n == "console" && (X < 10 || X > 430)) return false;
        bool glass = n switch { "dash" => X > 122 && X < 264 && Y > 209 && Y < 372 || Tube(X - 734, Y - 415, 149, 200, 5.5f) || Oct(X - 431, Y - 264, 68) || Oct(X - 431, Y - 547, 71), "dashL" => Tube(X - 332.5f, Y - 260, 73, 63, 9), "dashR" => Tube(X - 239, Y - 253, 76, 60, 9), "mon1" => Tube(X - 552, Y - 652, 237, 184, 9) || Y > 131 && Y < 258 && (X - 245) % 207.4f < 164 && X > 245 && X < 1031, "mon2" => Tube(X - 428, Y - 348, 257, 191, 5), _ => false };
        if (glass && top) { o = new Coat { c = new V(9, 11, 11), gloss = .86f }; return true; }
        var kind = id >= 0 ? f.kind[id] : Panel.Kind.Grey; bool up = id >= 0 && e.rise > .0006f, down = id >= 0 && e.rise < -.0006f; var sp = id >= 0 ? f.spots[id] : null; float dx = 0, dy = 0, rr = 0; if (sp != null) { dx = (e.px - sp.X) * 1000; dy = (e.py - sp.Y) * 1000; rr = MathF.Sqrt(dx * dx + dy * dy); }
        if (id >= 0 && kind == Panel.Kind.Screw && (up || down || rr < sp.Wd * 480))
        {
            o = Metal(e, new V(116, 118, 120), .55f); float a = Rnd(id, e.panel, 3) * MathF.PI, u = dx * MathF.Cos(a) + dy * MathF.Sin(a), w = -dx * MathF.Sin(a) + dy * MathF.Cos(a), r = sp.Wd * 500; bool slot = MathF.Abs(u) < .42f && MathF.Abs(w) < r * .8f || MathF.Abs(w) < .42f && MathF.Abs(u) < r * .8f; if (top && slot) { o.c *= .25f; o.h = -4e-4f; } else if (rr > r * .82f) o.c *= .7f; return true;
        }
        if (id >= 0 && (up && kind is not (Panel.Kind.Plate or Panel.Kind.Grey or Panel.Kind.Hole) || down && kind is Panel.Kind.Hole or Panel.Kind.Lens && (up || down || rr < sp.Wd * 480)))
        {
            float a = MathF.Atan2(dx, dy); switch (kind)
            {
                case Panel.Kind.Steel: o = up && e.rise > .004f || rr > 1 ? Metal(e, new V(150, 152, 154), .62f) : Plastic(e, Knob, .4f); break;
                case Panel.Kind.Red: o = Painted(e, new V(150, 28, 20), .5f, .8f, .2f); break;
                case Panel.Kind.Yellow: o = Painted(e, new V(196, 152, 26), .45f, .8f, .2f); break;
                case Panel.Kind.Lens: o = new Coat { c = new V(34, 40, 36), gloss = .8f }; if (top && rr > sp.Wd * 400) o.c = new V(62, 64, 66); break;
                case Panel.Kind.Hole: o = top ? new Coat { c = new V(9, 9, 10), gloss = .55f } : Plastic(e, new V(22, 22, 23), .3f); break;
                case Panel.Kind.Key: { bool wide = n == "keys" && (id is 0 or > 0 and < 13 or 26 or 27 or 40 or 53 or 54 or 66 or > 66); o = Plastic(e, n == "keys" ? wide ? new V(92, 93, 90) : new V(58, 59, 60) : new V(40, 41, 43), .34f, .7f); break; }
                default:
                    o = Plastic(e, Knob, .42f, .5f); if (sp.round) { if (!top) { float k = MathF.Sin(a * (sp.Wd > .02f ? 40 : 24)); o.h += k * 1.2e-4f; o.c *= .85f + .25f * k; } float turn = (Rnd(id, 5, e.panel) - .5f) * 3.8f; if (f.pointer[id] && top) { float along = dx * MathF.Sin(turn) + dy * MathF.Cos(turn), off = dx * MathF.Cos(turn) - dy * MathF.Sin(turn); if (along > sp.Wd * 90 && MathF.Abs(off) < .48f) { o.c = new V(222, 224, 214); o.h += 3e-5f; } } } break;
            }
        }
        else
        {
            // the board itself, or a plate on it
            V col; bool plate; if (id < 0) bas += e.rise; /* the board under a point from its own height, not from the coarse grid: that gave stepped edges */ switch (n)
            {
                case "dash": plate = bas > -.0035f; o = plate ? Painted(e, Plate, .34f) : Wrinkle(e, Crinkle); break;
                case "dashL": plate = bas > -.004f; o = plate ? Painted(e, Plate, .34f) : Wrinkle(e, Crinkle); break;
                case "dashR": plate = bas > -.004f; o = plate ? Painted(e, Plate, .34f) : Wrinkle(e, Crinkle); break;
                case "console": o = id >= 36 && up ? Plastic(e, new V(38, 39, 41), .38f) : Painted(e, Y > 690 ? new V(56, 59, 61) : Breakers * .92f, .34f); if (id >= 36 && up && top && dy < -6 && MathF.Sqrt(dx * dx + (dy + 15) * (dy + 15)) < 8.4f) { o = Metal(e, new V(140, 142, 144), .55f); } break;
                case "side": plate = bas > -.0035f && bas < .004f || bas < -.0035f; o = Painted(e, bas > .004f ? Desk : Plate, .33f); break;
                case "mon1" or "mon2": o = Plastic(e, Casing * (bas < -.0125f && n == "mon1" ? .8f : 1), .33f, 1.4f); break;
                case "keys": o = Plastic(e, new V(48, 50, 52), .3f, 1.4f); break;
                case "overhead": col = Plate; o = Painted(e, bas < -.0765f ? Wall * .9f : col, .32f); break;
                default: o = Painted(e, bas < .032f ? Wall : Breakers, .33f); break;
            }
        }
        if (id >= 0 && kind == Panel.Kind.Plate && up) o = Painted(e, n == "backwall" ? new V(46, 47, 49) : new V(142, 144, 142), .38f, .7f);
        if (top) { var (ic, ia) = f.Ink(e.px, e.py); if (ia > .02f) { float rub = Step(.70f, .84f, Fbm(e.p * 150 + new V(9), 3)); ia *= 1 - .55f * rub; o.c = V.Lerp(o.c, ic * (.93f + .1f * Noise(e.p * 700)), ia); o.metal *= 1 - ia; o.h += 1.5e-5f * ia; } }
        return true;
    }
    static bool Tube(float x, float y, float a, float b, float p) => MathF.Pow(MathF.Abs(x) / a, p) + MathF.Pow(MathF.Abs(y) / b, p) < 1;
    static bool Oct(float x, float y, float r) => x * x + y * y < r * r;

    // everything that is not an instrument panel
    static Coat Around(in At e)
    {
        var p = e.p; var n = e.n; string part = parts[e.part].name; Coat o;
        switch (e.finish) { case 22: { o = Painted(e, new V(136, 22, 18), .6f, .9f, .2f); return o; } case 24: return Metal(e, new V(128, 104, 58), .55f); case 18: return Metal(e, new V(138, 141, 145), .55f); case 17: return Painted(e, new V(58, 60, 64), .42f, 1, .3f); case 29: return Plastic(e, new V(206, 204, 192), .2f, .4f); case 23: return Painted(e, new V(86, 64, 46), .3f); case 21 when part == "cabin_in": return Wrinkle(e, Crinkle); }
        if (part is "cyclic_in" or "collective_in" || e.finish is 16 or 28) { float grip = part == "cyclic_in" && p.Y > -.18f || part == "collective_in" && p.Y > -.27f ? 1 : 0; o = grip > 0 || e.finish != 16 ? Plastic(e, new V(28, 28, 30), .36f, 2) : Painted(e, new V(44, 46, 49), .42f, 1.1f, .3f); return o; }
        if (e.finish == 20 || e.finish == 19 && part == "cabin_in" && Shell(p)) return Seat(e);
        // quilted blanket on the rear wall: the diamonds are 20 mm deep, stitched along the valleys
        if (part == "cabin_in" && p.Z > .600f && p.Z < .672f && !(MathF.Abs(n.Z) > .985f && e.ao > .75f && p.Z > .668f)) { float up = Math.Clamp((p.Z - .643f) / .020f, 0, 1); float weave = MathF.Sin(p.X * 3900) * MathF.Sin(p.Y * 3900), fold = Fbm(p * 70, 3); o = new Coat { c = Quilted * (.80f + .28f * up + .07f * weave + .16f * (fold - .5f)), gloss = .22f + .12f * up, h = weave * 5e-5f + fold * 9e-4f }; o.c *= 1 - .35f * (1 - Step(.15f, .7f, e.ao)); return o; }
        if (n.Y > .8f && p.Y < -.48f) return Floor(e);
        if (part == "cabin_in" && p.X < -.12f && p.Y < .36f && p.Z > .72f && p.Z < 2.4f) { bool box = p.Y > -.08f && p.Z < 1.76f && n.Y < .95f; o = box ? Plastic(e, Casing, .33f, 1.4f) : Painted(e, n.Y > .7f ? Desk * .86f : Desk, .32f, .9f); }
        else o = Painted(e, part == "cabin_in" && p.Y < .30f ? Wall : Frame, .34f, .85f);
        Rivets(e, ref o); return o;
    }
    // the seat shells go with their cushions: one finish right round, whatever the triangles were marked as
    static bool Shell(V p) => p.Y > -.44f && p.Y < .16f && (p.X > .10f && p.X < .60f && p.Z > 1.30f && p.Z < 1.52f || p.X > -.10f && p.X < .60f && p.Z > .82f && p.Z < 1.29f);
    static Coat Seat(in At e)
    {
        var p = e.p; bool pilot = p.Z > 1.35f; float mid = pilot ? .35f : .22f, x = pilot ? p.X - mid : p.X - mid, w = .058f, k = x / w - MathF.Round(x / w), d = MathF.Abs(k) * w; bool face = MathF.Abs(x) < .16f && (e.n.Y > .5f || MathF.Abs(e.n.Z) > .5f); float weave = MathF.Sin(e.a * 4200) * MathF.Sin(e.b * 4200), pile = Fbm(p * 240, 3), fold = Fbm(p * 22, 3);
        var o = new Coat { c = (face ? Cloth * 1.12f : new V(33, 34, 36)) * (.80f + .30f * pile + .06f * weave + .18f * (fold - .5f)), gloss = face ? .12f : .30f, h = face ? pile * 2.2e-4f : Fbm(p * 500, 2) * 6e-5f }; o.h += fold * 1.2e-3f;
        if (face) { o.h -= 1.8e-3f * MathF.Exp(-d * d / 9e-6f); o.c *= 1 - .45f * MathF.Exp(-d * d / 7e-6f); }
        o.c *= 1 - .30f * (1 - Step(.15f, .75f, e.ao)); o.c = V.Lerp(o.c, new V(86, 84, 78), Step(.3f, .8f, e.edge) * .25f); return o;
    }
    static Coat Floor(in At e)
    {
        var p = e.p; const float s = .024f; float u = p.X / s, v = p.Z / s; int j = (int)MathF.Floor(v); u += (j & 1) * .5f; float du = (u - MathF.Floor(u) - .5f) * s, dv = (v - j - .5f) * s, r = MathF.Sqrt(du * du + dv * dv), stud = 1 - Step(.0078f, .0092f, r); float dust = Fbm(p * 13), grit = Noise(p * 800), foot = Fbm(p * 5 + new V(3), 2);
        var o = new Coat { c = new V(33, 34, 35) * (.86f + .22f * stud + .1f * grit), gloss = .16f + .16f * stud * foot, h = stud * 1.1e-3f + grit * 5e-5f }; float dirt = Step(.42f, .75f, dust) * (1 - .55f * stud) * .55f; o.c = V.Lerp(o.c, new V(88, 80, 66), dirt); o.c *= 1 - .4f * (1 - Step(.1f, .6f, e.ao)); return o;
    }
    // rows of rivets along both sides of long strips
    static void Rivets(in At e, ref Coat o)
    {
        int t = e.lt; var c = charts[low.chart[t]]; float w = c.a1 - c.a0, h = c.b1 - c.b0; bool wide = w > h; float len = MathF.Max(w, h), side = MathF.Min(w, h); if (len < .16f || side < .030f || c.tris.Count > 90) return; float along = wide ? e.a - c.a0 : e.b - c.b0, off = wide ? e.b - c.b0 : e.a - c.a0; off = MathF.Min(off, side - off); int n = (int)(len / .042f); float step = len / n, q = along / step; q = (q - MathF.Floor(q) - .5f) * step; float d = MathF.Sqrt(q * q + (off - .010f) * (off - .010f)); const float r = .0030f; if (d > r * 1.7f) return;
        if (d < r) { o.h += 6e-4f * MathF.Sqrt(1 - d * d / r / r); o.c *= 1.08f; } else o.c *= .74f + .26f * (d - r) / (r * .7f);
    }
}
