using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

// A net shell of the NT-4 Snare. It flies like the smoke shells and opens its net about 14 m above the ground. The net is cloth: knots held together by ropes that cannot stretch. It falls over the true shape of
// what stands there, slides until it hangs still, and is then frozen; it is let loose again when something under it moves. Vehicles under it can neither drive nor turn their weapons until it tears.
// The NT-4X (event content) is made of explosive cord and goes off from one side to the other once it lies still. Every player's game flies its own copy; the brakes and the damage are the host's business.
public class SnareShell : MonoBehaviour
{
    public const float Hold = 60f; const float Fuse = 9f, High = 14f, Half = 9f; const int N = 37, Rope = 2; // points along one side; every second line of them is a rope
    static readonly HarmonyLib.AccessTools.FieldRef<Turret, bool> away = HarmonyLib.AccessTools.FieldRefAccess<Turret, bool>("stowed");
    static readonly HashSet<GroundVehicle> held = new HashSet<GroundVehicle>();
    readonly List<GroundVehicle> caught = new List<GroundVehicle>(); readonly List<Turret> still = new List<Turret>(); readonly Dictionary<GroundVehicle, float> since = new Dictionary<GroundVehicle, float>();
    Vector3 v, from, drift; float age, open = -1, down = -1, wake, look, still0, spare, fall, burnt = -1; bool over, cord, frozen, blown; Transform body; Mesh net; Vector3[] now, old, verts; Vector2 dye; Aircraft owner; readonly Dictionary<Unit, Vector3> stood = new Dictionary<Unit, Vector3>();

    static Vector3 Start(Vector3 forward, Vector3 speed) => speed + (forward + Vector3.up * .05f) * 75f; static Vector3 Slow(Vector3 v, float dt) { v += Vector3.down * 9.81f * dt; return v - v.normalized * v.sqrMagnitude * .0006f * dt; }
    // Where a net fired now would come down.
    public static Vector3 Predict(Vector3 p, Vector3 forward, Vector3 speed) => Run(p, Start(forward, speed), Fuse);
    static Vector3 Run(Vector3 p, Vector3 v, float left)
    {
        const float dt = .1f;
        for (float t = 0; t < left; t += dt) { v = Slow(v, dt); var q = p + v * dt; if (Physics.Linecast(p, q, out var hit, PhysicsLayers.StaticsMask)) return hit.point; if (WaterManager.IsUnderWater(q)) return q; p = q; }
        return Physics.Raycast(p, Vector3.down, out var low, 2000f, PhysicsLayers.StaticsMask) ? low.point : p;
    }
    public void Launch(Aircraft by, Vector3 forward, Vector3 speed, bool explosive) { owner = by; cord = explosive; v = Start(forward, speed); body = transform.Find("body"); transform.rotation = Quaternion.LookRotation(v); }

    void Update()
    {
        float dt = Time.deltaTime; age += dt;
        if (open < 0)
        {
            v = Slow(v, dt); transform.rotation = Quaternion.LookRotation(v); var step = v * dt; bool hit = Physics.Linecast(transform.position, transform.position + step * 1.05f, PhysicsLayers.StaticsMask); if (!hit) transform.position += step;
            if (hit || age > Fuse || WaterManager.IsUnderWater(transform.position) || (age > .35f && v.y < 0 && Physics.Raycast(transform.position, Vector3.down, High, PhysicsLayers.StaticsMask))) Open(); return;
        }
        if (over) return; float t = age - open;
        if (!frozen)
        {
            if (down >= 0 && age > look && age < wake + 2.7f) { look = age + .65f; Heights(); } /* what rolls to a stop under it; a radar that keeps turning must not keep it awake */ spare = Mathf.Min(spare + dt, 3 * Tick); bool moved = false; var watch = System.Diagnostics.Stopwatch.StartNew(); while (spare >= Tick) { spare -= Tick; Step(t < fall); steps++; moved = true; } cost += watch.Elapsed.TotalMilliseconds; if (moved) Shape();
            if (down < 0 && (t > fall + .5f || t > .8f && touching > N * N / 4)) { down = wake = age; Heights(); Catch(true); }
            else if (down >= 0 && (age > wake + 3.2f && speed < .08f || age > wake + 7f)) Freeze();
        }
        else if (age > look) { look = age + .5f; if (cord) { if (burnt < 0 && age > still0 + .5f) burnt = age; } else { int n = caught.Count; Catch(false); if (n != caught.Count || Shifted()) { frozen = false; wake = age; } } }
        if (burnt >= 0) Burn(); else if (down >= 0 && age - down > Hold) Tear();
    }
    void Open()
    {
        open = age; var land = Run(transform.position, v, 12f); from = transform.position; body.gameObject.SetActive(false); transform.position = land; transform.rotation = Quaternion.Euler(0, Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, 0); from = transform.InverseTransformPoint(from); from.y = Mathf.Max(from.y, 2f);
        var dyed = transform.Find("rope").GetComponent<MeshFilter>(); dye = dyed.sharedMesh.uv[0]; net = new Mesh { name = "net" }; net.MarkDynamic(); dyed.sharedMesh = net; dyed.gameObject.SetActive(true); now = new Vector3[N * N]; old = new Vector3[N * N]; Ground(); Heights();
        float y = from.y, vy = 0; while (y > 0 && fall < 6f) { vy = (vy - 9.81f * Tick) * (1 - Air * Tick); y += vy * Tick; fall += Tick; } drift = new Vector3(-from.x, 0, -from.z) / fall;
        for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { var r = new Vector3(i * Gap - Half, 0, j * Gap - Half); int k = j * N + i; now[k] = from + r * .04f; old[k] = now[k] - (r * 2.6f + drift) * Tick; } Shape();
        if (TryGetComponent<AudioSource>(out var s) && s.clip != null) { s.outputAudioMixerGroup = SoundManager.i.EffectsMixer; s.Play(); } BlueThunderPlugin.Log.LogInfo($"net opens after {age:f1} s, {from.y:f0} m up");
    }

    // ---- the cloth
    const float Tick = 1 / 60f, Gap = 2 * Half / (N - 1), Slack = Gap * 1.12f, Air = .9f, Off = .05f; double cost; int touching, steps; float speed = 9, judge; Vector3[] mark;
    static bool Rim(int i, int j) => i == 0 || j == 0 || i == N - 1 || j == N - 1;
    void Step(bool falling)
    {
        float calm = 1 - Mathf.Clamp(2f + 4f * (age - wake), 2f, 20f) * Tick, grip = .4f + (down >= 0 ? 2f * (age - wake) : 0); // the longer it lies, the less it slips
        for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
        {
            int n = j * N + i; var p = now[n]; var d = (p - old[n]) / Tick; old[n] = p; float air = Rim(i, j) ? Air * .6f : Air * 1.2f; var h = falling ? drift : Vector3.zero;
            d.y = (d.y - 9.81f * Tick) * (1 - air * Tick); d.x = h.x + (d.x - h.x) * (1 - 1.5f * Tick); d.z = h.z + (d.z - h.z) * (1 - 1.5f * Tick); if (down >= 0) d *= calm; now[n] = p + Vector3.ClampMagnitude(d, 40f) * Tick;
        }
        for (int turn = 0; turn < 8; turn++) for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { int n = j * N + i; if (i < N - 1) Pull(n, n + 1, Rim(i, j), Rim(i + 1, j)); if (j < N - 1) Pull(n, n + N, Rim(i, j), Rim(i, j + 1)); }
        for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { int n = j * N + i; if (i < N - 1 && j % Rope == 0) Lift(n, n + 1); if (j < N - 1 && i % Rope == 0) Lift(n, n + N); }
        touching = 0;
        for (int n = 0; n < now.Length; n++)
        {
            var p = now[n]; var o = old[n]; float h = High0(p.x, p.z) + Off, deep = h - p.y;
            if (deep > .35f && High0(o.x, o.z) + Off <= o.y + .1f) { p.x = o.x; p.z = o.z; h = High0(p.x, p.z) + Off; deep = h - p.y; } // it ran into the side of something
            if (deep > 0)
            {
                touching++; p.y = deep > .1f && down >= 0 ? p.y + Mathf.Max(.1f, deep * .5f) : h; float dx = p.x - o.x, dz = p.z - o.z, far = Mathf.Sqrt(dx * dx + dz * dz), hold = grip * Mathf.Max(deep, 9.81f * Tick * Tick); float keep = far > hold ? 1 - hold / far : 0; p.x = o.x + dx * keep; p.z = o.z + dz * keep;
                if (o.y < h) old[n].y = h; else old[n].y = Mathf.Lerp(o.y, h, .8f);
            }
            now[n] = p;
        }
        // how far the knots got in half a second; tick by tick the few on a sharp edge would always look busy
        if (age < judge) return; judge = age + .5f; float all = 0; if (mark == null) { mark = new Vector3[N * N]; all = 9999; } for (int n = 0; n < now.Length; n++) { all += Mathf.Min(1, (now[n] - mark[n]).magnitude); mark[n] = now[n]; } speed = all / now.Length / .5f;
    }
    void Pull(int a, int b, bool rimA, bool rimB) { var d = now[b] - now[a]; float q = d.sqrMagnitude; if (q <= Slack * Slack) return; float l = Mathf.Sqrt(q), wa = rimA ? .4f : 1, wb = rimB ? .4f : 1; d *= (l - Slack) / l / (wa + wb); now[a] += d * wa; now[b] -= d * wb; }
    // a rope must not cut a corner between two knots
    void Lift(int a, int b) { var m = (now[a] + now[b]) * .5f; float up = High0(m.x, m.z) + Off - m.y; if (up > 0 && up < .6f) { now[a].y += up; now[b].y += up; old[a].y += up; old[b].y += up; } /* moved, not thrown */ }
    void Freeze()
    {
        frozen = true; still0 = age; stood.Clear(); foreach (var u in Near()) stood[u] = u.transform.position; int loose = 0; float most = 0; foreach (var p in now) { float h = p.y - High0(p.x, p.z); if (h > .3f) loose++; most = Mathf.Max(most, h); }
        Shape(); BlueThunderPlugin.Log.LogInfo($"net lies still after {age - down:f1} s: {loose} of {now.Length} knots hang free, {most:f1} m at most, {work:f0} ms for the shapes under it, {cost / Mathf.Max(1, steps):f1} ms a step, still moving {speed * 100:f1} cm/s");
    }
    bool Shifted() { foreach (var s in stood) if (s.Key == null || (s.Key.transform.position - s.Value).sqrMagnitude > .04f) return true; return false; }

    // ---- what it falls on: a map of heights, the ground first and every drawn triangle of the units on top of it
    const int M = 161; const float Cell = .15f, Wide = Cell * (M - 1) / 2; float[] soil, high; float work;
    float High0(float x, float z) { float a = Mathf.Clamp((x + Wide) / Cell, 0, M - 1.001f), b = Mathf.Clamp((z + Wide) / Cell, 0, M - 1.001f); int i = (int)a, j = (int)b; a -= i; b -= j; int n = j * M + i; return (high[n] * (1 - a) + high[n + 1] * a) * (1 - b) + (high[n + M] * (1 - a) + high[n + M + 1] * a) * b; }
    void Ground()
    {
        soil = new float[M * M]; high = new float[M * M]; const int step = 2; float sea = transform.InverseTransformPoint(WaterManager.GetPositionOnWater(transform.position)).y;
        for (int j = 0; j < M; j += step) for (int i = 0; i < M; i += step) { var p = transform.TransformPoint(new Vector3(i * Cell - Wide, 8f, j * Cell - Wide)); soil[j * M + i] = Mathf.Max(sea, Physics.Raycast(p, Vector3.down, out var hit, 40f, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore) ? transform.InverseTransformPoint(hit.point).y : -30f); }
        for (int j = 0; j < M; j += step) for (int i = 1; i < M; i += step) soil[j * M + i] = (soil[j * M + i - 1] + soil[j * M + i + 1]) / 2; for (int j = 1; j < M; j += step) for (int i = 0; i < M; i++) soil[j * M + i] = (soil[j * M - M + i] + soil[j * M + M + i]) / 2;
    }
    IEnumerable<Unit> Near() { foreach (var u in UnitRegistry.allUnits) if (u != null && u != owner && !(u is Missile) && !(u is Building)) { var p = transform.InverseTransformPoint(u.transform.position); if (Mathf.Abs(p.x) < Wide + 8f && Mathf.Abs(p.z) < Wide + 8f && Mathf.Abs(p.y) < 8f) yield return u; } }
    void Heights()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew(); System.Array.Copy(soil, high, soil.Length);
        foreach (var u in Near())
        {
            var far = new HashSet<Renderer>(); foreach (var g in u.GetComponentsInChildren<LODGroup>()) { var l = g.GetLODs(); for (int i = 1; i < l.Length; i++) far.UnionWith(l[i].renderers); foreach (var r in l[0].renderers) far.Remove(r); }
            foreach (var r in u.GetComponentsInChildren<MeshRenderer>()) if (r.enabled && !far.Contains(r) && r.bounds.size.magnitude < 40f && r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null) Print(f.sharedMesh, transform.worldToLocalMatrix * r.localToWorldMatrix);
        }
        // an antenna is one cell wide: the net slips down over it instead of making a tent
        for (int j = 1; j < M - 1; j++) for (int i = 1; i < M - 1; i++) { int n = j * M + i; float a = -99, b = -99; for (int y = -M; y <= M; y += M) for (int x = -1; x <= 1; x++) { if (x == 0 && y == 0) continue; float h = high[n + x + y]; if (h > a) { b = a; a = h; } else if (h > b) b = h; } if (high[n] > b + .3f) high[n] = b; }
        work = (float)watch.Elapsed.TotalMilliseconds;
    }
    void Print(Mesh mesh, Matrix4x4 to)
    {
        var (points, tri) = Read(mesh); if (points == null) return; var p = new Vector3[points.Length]; for (int i = 0; i < p.Length; i++) { var q = to.MultiplyPoint3x4(points[i]); p[i] = new Vector3((q.x + Wide) / Cell, q.y, (q.z + Wide) / Cell); }
        for (int t = 0; t + 2 < tri.Length; t += 3)
        {
            Vector3 a = p[tri[t]], b = p[tri[t + 1]], c = p[tri[t + 2]]; float x0 = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), x1 = Mathf.Max(a.x, Mathf.Max(b.x, c.x)), z0 = Mathf.Min(a.z, Mathf.Min(b.z, c.z)), z1 = Mathf.Max(a.z, Mathf.Max(b.z, c.z)); if (x1 < 0 || z1 < 0 || x0 > M - 1 || z0 > M - 1) continue;
            if (Mathf.Min(x1 - x0, z1 - z0) < 1.5f) { Line(a, b); Line(b, c); Line(c, a); } // too thin to be sure of covering the middle of a cell
            float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z); if (Mathf.Abs(d) < 1e-5f) continue; int j1 = Mathf.Min(M - 1, (int)z1), i1 = Mathf.Min(M - 1, (int)x1);
            for (int j = Mathf.Max(0, Mathf.CeilToInt(z0)); j <= j1; j++) for (int i = Mathf.Max(0, Mathf.CeilToInt(x0)); i <= i1; i++) { float u = ((b.z - c.z) * (i - c.x) + (c.x - b.x) * (j - c.z)) / d, w = ((c.z - a.z) * (i - c.x) + (a.x - c.x) * (j - c.z)) / d; if (u < -.001f || w < -.001f || u + w > 1.001f) continue; float h = u * a.y + w * b.y + (1 - u - w) * c.y; int n = j * M + i; if (h > high[n]) high[n] = h; }
        }
    }
    void Line(Vector3 a, Vector3 b) { int n = Mathf.Min(200, 1 + (int)(Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.z - b.z)) * 1.5f)); for (int k = 0; k <= n; k++) { var p = Vector3.Lerp(a, b, k / (float)n); int i = Mathf.RoundToInt(p.x), j = Mathf.RoundToInt(p.z); if (i >= 0 && j >= 0 && i < M && j < M && p.y > high[j * M + i]) high[j * M + i] = p.y; } }
    // The game keeps most of its shapes on the graphics card only, so they are read back from there, once each.
    static readonly Dictionary<Mesh, (Vector3[], int[])> known = new Dictionary<Mesh, (Vector3[], int[])>();
    static (Vector3[], int[]) Read(Mesh m)
    {
        if (known.TryGetValue(m, out var had)) return had; (Vector3[], int[]) got = default;
        try
        {
            if (m.isReadable) got = (m.vertices, m.triangles);
            else if (m.GetVertexAttributeFormat(VertexAttribute.Position) == VertexAttributeFormat.Float32)
            {
                var p = new Vector3[m.vertexCount]; int at = m.GetVertexAttributeOffset(VertexAttribute.Position); using (var vb = m.GetVertexBuffer(m.GetVertexAttributeStream(VertexAttribute.Position))) { var raw = new byte[vb.count * vb.stride]; vb.GetData(raw); for (int i = 0; i < p.Length; i++) { int o = i * vb.stride + at; p[i] = new Vector3(System.BitConverter.ToSingle(raw, o), System.BitConverter.ToSingle(raw, o + 4), System.BitConverter.ToSingle(raw, o + 8)); } }
                var tri = new List<int>(); using (var ib = m.GetIndexBuffer()) { var raw = new byte[ib.count * ib.stride]; ib.GetData(raw); for (int s = 0; s < m.subMeshCount; s++) { var d = m.GetSubMesh(s); if (d.topology != MeshTopology.Triangles) continue; for (int i = d.indexStart; i < d.indexStart + d.indexCount; i++) tri.Add(d.baseVertex + (ib.stride == 2 ? System.BitConverter.ToUInt16(raw, i * 2) : System.BitConverter.ToInt32(raw, i * 4))); } } got = (p, tri.ToArray());
            }
        }
        catch (System.Exception e) { BlueThunderPlugin.Log.LogWarning($"net: {m.name} cannot be read, it takes its box: {e.Message}"); }
        if (got.Item1 == null) { var b = m.bounds; got = (Enumerable.Range(0, 8).Select(i => b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1))).ToArray(), new[] { 2, 3, 7, 2, 7, 6 }); } // the lid of its box
        return known[m] = got;
    }

    // ---- the explosive one goes off row by row
    static readonly HarmonyLib.AccessTools.FieldRef<Missile, Missile.Warhead> warhead = HarmonyLib.AccessTools.FieldRefAccess<Missile, Missile.Warhead>("warhead"); static readonly HarmonyLib.AccessTools.FieldRef<Missile.Warhead, GameObject> bang = HarmonyLib.AccessTools.FieldRefAccess<Missile.Warhead, GameObject>("terrainEffect"); int gone;
    void Burn()
    {
        int to = Mathf.Min(N, 1 + (int)((age - burnt) * 40f)); bool host = NuclearOption.Networking.NetworkManagerNuclearOption.i.Server.Active; if (gone >= to) return;
        for (; gone < to; gone++) if (gone % 6 == 3) for (int i = 3; i < N; i += 6)
        {
            var p = transform.TransformPoint(now[gone * N + i]); if ((i + gone) % 12 == 6) { var e = Boom(); if (e != null) { var o = Instantiate(e, Datum.origin); o.transform.SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.up)); Destroy(o, 30f); } }
            if (host) DamageEffects.BlastFrag(12f, p + Vector3.up * .3f, owner != null ? owner.persistentID : PersistentID.None, PersistentID.None);
        }
        Shape(); if (gone < N) return; BlueThunderPlugin.Log.LogInfo("explosive net gone off"); Tear();
    }
    static GameObject Boom() { var d = Encyclopedia.i.missiles.FirstOrDefault(m => m != null && m.jsonKey == "BlueThunder_Zipper"); return d != null && d.unitPrefab != null && d.unitPrefab.TryGetComponent<Missile>(out var z) ? bang(warhead(z)) : null; }

    void Shape()
    {
        int s = 0; bool first = verts == null; verts ??= new Vector3[Sides() * 3 * 4]; if (gone > 0) System.Array.Clear(verts, 0, verts.Length); for (int j = gone; j < N; j++) for (int i = 0; i < N; i++) { if (i < N - 1 && j % Rope == 0) Cord(now[j * N + i], now[j * N + i + 1], j == 0 || j == N - 1, ref s); if (j < N - 1 && i % Rope == 0) Cord(now[j * N + i], now[j * N + N + i], i == 0 || i == N - 1, ref s); }
        net.vertices = verts; if (first) { var tri = new int[verts.Length / 4 * 6]; for (int q = 0; q < verts.Length / 4; q++) { tri[q * 6] = q * 4; tri[q * 6 + 1] = q * 4 + 1; tri[q * 6 + 2] = q * 4 + 2; tri[q * 6 + 3] = q * 4 + 2; tri[q * 6 + 4] = q * 4 + 1; tri[q * 6 + 5] = q * 4 + 3; } net.uv = Enumerable.Repeat(dye, verts.Length).ToArray(); net.triangles = tri; net.bounds = new Bounds(Vector3.up * 6f, Vector3.one * 60f); }
        net.RecalculateNormals(); net.RecalculateTangents();
    }
    static int Sides() => 2 * ((N - 1) / Rope + 1) * (N - 1);
    // one length of rope: three sides, open at the ends
    void Cord(Vector3 a, Vector3 b, bool rim, ref int s)
    {
        float r = rim ? .05f : .028f; var d = (b - a).normalized; var side = Vector3.Cross(Vector3.up, d); if (side.sqrMagnitude < .01f) side = Vector3.right; side.Normalize(); var up = Vector3.Cross(d, side);
        for (int c = 0; c < 3; c++) { float q = c * Mathf.PI * 2 / 3, w = q + Mathf.PI * 2 / 3; var o = (side * Mathf.Cos(q) + up * Mathf.Sin(q)) * r; var e = (side * Mathf.Cos(w) + up * Mathf.Sin(w)) * r; verts[s++] = a + o; verts[s++] = a + e; verts[s++] = b + o; verts[s++] = b + e; }
    }
    void Catch(bool first)
    {
        int before = caught.Count;
        foreach (var u in UnitRegistry.allUnits)
        {
            if (!(u is GroundVehicle g) || g.disabled || g.IsSlung() || held.Contains(g)) continue; var p = transform.InverseTransformPoint(g.transform.position); if (Mathf.Abs(p.x) > Half + 2f || Mathf.Abs(p.z) > Half + 2f || Mathf.Abs(p.y) > 6f) continue;
            held.Add(g); caught.Add(g); since[g] = age; g.SetWheelsLocked(true); foreach (var t in g.GetComponentsInChildren<Turret>()) if (!away(t)) { t.SetStowed(true); still.Add(t); }
        }
        if (!first && caught.Count == before) return;
        BlueThunderPlugin.Log.LogInfo($"net {(first ? "down" : "run into")} ({string.Join(" ", Near().Take(4).Select(u => { var q = transform.InverseTransformPoint(u.transform.position); return $"{u.unitName} {q.x:f0}/{q.z:f0}"; }))}), {caught.Count} caught, {still.Count} weapons stopped: {string.Join(", ", caught.Select(c => c.unitName))}"); if (owner != null && GameManager.IsLocalAircraft(owner)) SceneSingleton<AircraftActionsReport>.i?.ReportText(caught.Count == 0 ? "Net: nothing caught" : caught.Count == 1 ? "Net: 1 vehicle caught" : $"Net: {caught.Count} vehicles caught", 5f);
    }
    void FixedUpdate()
    {
        if (over) return; foreach (var g in caught)
        {
            if (g == null || g.disabled || g.rb == null || g.rb.isKinematic || !g.LocalSim) continue; var f = g.rb.linearVelocity; float keep = age - since[g] > 1.2f ? 0 : Mathf.Exp(-3.5f * Time.fixedDeltaTime); g.rb.linearVelocity = new Vector3(f.x * keep, f.y, f.z * keep); g.rb.angularVelocity *= keep;
        }
    }
    void Free() { foreach (var g in caught) { held.Remove(g); if (g != null && !g.disabled && !g.IsSlung()) g.SetWheelsLocked(false); } foreach (var t in still) if (t != null) t.SetStowed(false); caught.Clear(); still.Clear(); }
    void Tear() { over = true; BlueThunderPlugin.Log.LogInfo($"net torn, {caught.Count(c => c != null && !c.disabled)} free again"); Free(); Destroy(gameObject); }
    void OnDestroy() { Free(); if (net != null) Destroy(net); }
}
