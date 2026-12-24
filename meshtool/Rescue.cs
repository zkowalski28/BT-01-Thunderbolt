using V = System.Numerics.Vector3;
using C = Bake.C;
using static Kit;

// The rescue parachute, drawn along +Z from the point where its four risers hold the helicopter. Twenty gores in the olive and dark cloth of the game's own parachutes, open at the top, seen from both sides.
static class Rescue
{
    public static Mesh Chute()
    {
        int Cl = K(C.Cloth), Cd = K(C.ClothDark), Li = K(C.Belt), St = K(C.Steel); const int gores = 20, across = 4; var m = new Mesh(); const float knot = 2.6f;
        (float r, float z)[] shape = { (4.75f, 11.2f), (5.12f, 11.9f), (5.20f, 12.6f), (4.95f, 13.4f), (4.30f, 14.15f), (3.25f, 14.75f), (1.95f, 15.15f), (.62f, 15.35f) };
        for (int g = 0; g < gores; g++)
        {
            var rows = shape.Select((q, s) => Enumerable.Range(0, across + 1).Select(i => { float f = i / (float)across, a = (g + f) * MathF.Tau / gores, puff = MathF.Sin(f * MathF.PI), r = q.r * (.975f + .05f * puff), z = q.z + (s == 0 ? .16f * puff : .05f * puff); return new V(MathF.Cos(a) * r, MathF.Sin(a) * r, z); }).ToArray()).ToList();
            for (int s = 0; s + 1 < rows.Count; s++) { var cloth = Strip(new[] { rows[s], rows[s + 1] }, s is > 0 and < 6 && (g + s) % 2 == 0 ? Cd : Cl, false); m.Add(cloth); m.Add(cloth.Map(p => new V(p.X * .9965f, p.Y * .9965f, p.Z - .008f), true)); }
            float b = g * MathF.Tau / gores; int corner = g * 4 / gores; float c = (corner + .5f) * MathF.PI / 2; m.Add(Pipe(.011f, 4, Li, new V(MathF.Cos(c) * .16f, MathF.Sin(c) * .16f, knot), new V(MathF.Cos(b) * shape[0].r * .975f, MathF.Sin(b) * shape[0].r * .975f, shape[0].z)));
        }
        for (int i = 0; i < 4; i++) { float c = (i + .5f) * MathF.PI / 2; m.Add(Pipe(.024f, 6, Li, new V(MathF.Cos(c) * .05f, MathF.Sin(c) * .05f, 0), new V(MathF.Cos(c) * .16f, MathF.Sin(c) * .16f, knot))); m.Add(Lathe(new V(MathF.Cos(c) * .16f, MathF.Sin(c) * .16f, knot - .05f), V.UnitZ, 8, St, (0, .03f), (.02f, .045f), (.08f, .045f), (.10f, .03f))); }
        return m;
    }
}
