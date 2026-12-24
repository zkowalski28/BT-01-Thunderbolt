using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

// What the thirty weapons of 2.18.0 do beyond the game's own guns, rockets and bombs. Each is found by its key, BlueThunder_A<number>.
// Whatever hurts, steers or spawns is done by the host alone; the lights, flames and sounds are drawn by every player's game from what the game itself sends round.
static class Odd
{
    public static bool Host => NetworkManagerNuclearOption.i.Server.Active;
    static GameObject set; static readonly RaycastHit[] hits = new RaycastHit[24]; public static readonly Collider[] near = new Collider[512];
    // one of the shapes the build script packed for the effects
    public static Transform Part(string name, Vector3 at, Transform on = null)
    {
        if (set == null) set = Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(g => g.name == "BlueThunder_Oddities" && g.transform.parent == null); var t = set != null ? set.transform.Find(name) : null; if (t == null) { BlueThunderPlugin.Log.LogWarning("no part " + name); return null; }
        var o = Object.Instantiate(t.gameObject, on != null ? on : Datum.origin); o.name = "BT_" + name; o.transform.position = at; o.transform.rotation = Quaternion.identity; o.SetActive(true); Voices.Route(o); return o.transform;
    }
    public static float Floor(Vector3 p) { float best = WaterManager.GetPositionOnWater(p).y; int n = Physics.RaycastNonAlloc(new Vector3(p.x, p.y + 400f, p.z), Vector3.down, hits, 3000f, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) best = Mathf.Max(best, hits[i].point.y); return best; }
    static readonly Dictionary<string, MissileDefinition> known = new Dictionary<string, MissileDefinition>();
    public static Missile Let(string key, Vector3 at, Quaternion turn, Vector3 v, Missile from) => Let(key, at, turn, v, null, UnitRegistry.TryGetUnit(from.ownerID, out var o) && o != null ? o : from);
    public static Missile Let(string key, Vector3 at, Quaternion turn, Vector3 v, Unit to, Unit owner)
    {
        if (!known.TryGetValue(key, out var d) || d == null) known[key] = d = Encyclopedia.i.missiles.FirstOrDefault(m => m != null && m.jsonKey == key); if (d == null) { BlueThunderPlugin.Log.LogWarning("nothing called " + key); return null; }
        return NetworkSceneSingleton<Spawner>.i.SpawnMissile(d, at, turn, v, to, owner);
    }
    // a parked vehicle is frozen by the game; this sets it loose so that it can be thrown about
    static readonly AccessTools.FieldRef<GroundVehicle, bool> rouse = AccessTools.FieldRefAccess<GroundVehicle, bool>("resetStationary"); static readonly System.Reflection.MethodInfo parked = AccessTools.PropertySetter(typeof(GroundVehicle), "NetworknetworkStationary");
    public static void Wake(Unit u) { if (!(u is GroundVehicle g) || !Host || g.rb == null || !g.rb.isKinematic || g.disabled || g.IsSlung()) return; rouse(g) = true; parked.Invoke(g, new object[] { false }); if (g.rb.isKinematic) g.rb.isKinematic = false; }
    public static bool Enemy(Unit u, FactionHQ side) => u != null && !u.disabled && u.NetworkHQ != null && u.NetworkHQ != side;
    public static void Along(Rigidbody rb, float rate) { var v = rb.linearVelocity; if (v.sqrMagnitude < 25f) return; rb.angularVelocity = Vector3.zero; rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(v), rate * Time.fixedDeltaTime)); }
    public static void Say(string s) => BlueThunderPlugin.Log.LogInfo("arsenal: " + s);
    public static void Tell(Unit u, string s) { if (u is Aircraft a && GameManager.IsLocalAircraft(a)) SceneSingleton<AircraftActionsReport>.i?.ReportText(s, 4f); }
}

// ------------------------------------------------------------------ things that fly
public abstract class Flown : MonoBehaviour
{
    protected Missile missile; protected float age; protected bool done; bool let;
    void Awake() { missile = GetComponent<Missile>(); Begin(); }
    void FixedUpdate()
    {
        if (missile == null || missile.disabled || missile.rb == null) return; bool first = age == 0; age += Time.fixedDeltaTime; if (!let && age > 6f) { let = true; if (UnitRegistry.TryGetUnit(missile.ownerID, out var from)) from.DeregisterMissile(missile); }
        Everyone(); if (Odd.Host && !done) Host(first);
    }
    protected virtual void Begin() { } protected virtual void Everyone() { } protected abstract void Host(bool first); public virtual void Burst(Vector3 at, ref bool armed) { }
    protected void End(bool armed) { if (done) return; done = true; if (armed) missile.Arm(); missile.Detonate(Vector3.up, false, armed); }
    protected Vector3 V { get => missile.rb.linearVelocity; set => missile.rb.linearVelocity = value; }
}

// 13: breaks up 250 meters before whatever it would hit
public class Splitter : Flown
{
    int gone; Vector3 v;
    protected override void Host(bool first)
    {
        if (gone == 0) { v = V; if (age < .7f || !(Physics.Raycast(transform.position, v.normalized, 250f, PhysicsLayers.StaticsMask) || v.y < 0 && transform.position.y - Odd.Floor(transform.position) < 90f || age > 14f)) return; Odd.Say($"split after {age:f1} s, {transform.position.y - Odd.Floor(transform.position):f0} m up"); }
        for (int k = 0; k < 4 && gone < 16; k++, gone++) { float a = gone * 2.4f, r = Mathf.Sqrt((gone + .5f) / 16f) * 30f; var q = Quaternion.LookRotation(v); Odd.Let("BlueThunder_A23let", transform.position + q * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * .5f, q, v * .62f + q * new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, Random.Range(-14f, 14f)), missile); }
        if (gone >= 16) End(false);
    }
}
// 23: thirty-six bomblets out of both sides
public class Spreader : Flown
{
    int gone;
    protected override void Host(bool first)
    {
        Odd.Along(missile.rb, 120f); if (age < .7f) return; int due = Mathf.Min(36, 1 + (int)((age - .7f) / .045f));
        for (; gone < due; gone++) { var side = Vector3.Cross(Vector3.up, transform.forward).normalized * (gone % 2 == 0 ? 1 : -1); Odd.Let("BlueThunder_A23let", transform.position + side * .4f, Quaternion.LookRotation(Vector3.down * 3 + side + V.normalized), V * Random.Range(.75f, 1.05f) + side * Random.Range(1f, 9f) + Vector3.up * Random.Range(-1f, 3f), missile); }
        if (gone >= 36 || transform.position.y - Odd.Floor(transform.position) < 1.5f) { Odd.Say($"box is empty, {gone} out"); End(false); }
    }
}
// 24: opens over the target and lets six hunting discs go
public class Skeeter : Flown
{
    protected override void Host(bool first)
    {
        Odd.Along(missile.rb, 120f); if (age < .7f || transform.position.y - Odd.Floor(transform.position) > 120f) return;
        for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3; var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); Odd.Let("BlueThunder_A24puck", transform.position + o * .7f, Quaternion.identity, V * .35f + o * 16f + Vector3.up * 5f, missile); }
        Odd.Say($"six discs out, {transform.position.y - Odd.Floor(transform.position):f0} m up"); End(false);
    }
}
public class Puck : Flown
{
    static readonly Dictionary<Unit, Puck> claimed = new Dictionary<Unit, Puck>(); static readonly List<Unit> around = new List<Unit>(); Unit prey; float next, dive;
    protected override void Host(bool first)
    {
        var v = V; float dt = Time.fixedDeltaTime;
        if (prey != null && prey.disabled) prey = null;
        if (prey == null)
        {
            V = new Vector3(v.x * Mathf.Exp(-.9f * dt), Mathf.Max(v.y, -9f), v.z * Mathf.Exp(-.9f * dt)); missile.rb.angularVelocity = Vector3.up * 22f; if (transform.position.y - Odd.Floor(transform.position) < 1.6f || age > 30f) { End(true); return; }
            if (age < .9f || Time.time < next) return; next = Time.time + .15f; BattlefieldGrid.GetUnitsInRangeNonAlloc(transform.GlobalPosition(), 200f, around); float best = 200f;
            foreach (var u in around) { if (!(u is GroundVehicle || u is Ship) || !Odd.Enemy(u, missile.NetworkHQ) || claimed.TryGetValue(u, out var other) && other != null && !other.done) continue; float d = Vector3.Distance(u.transform.position, transform.position); if (d < best && !Physics.Linecast(transform.position, u.transform.position + Vector3.up * 2f, PhysicsLayers.StaticsMask)) { best = d; prey = u; } }
            if (prey != null) { claimed[prey] = this; dive = 30f; Odd.Say($"disc sees {prey.unitName} at {best:f0} m"); } return;
        }
        dive = Mathf.Min(dive + 160f * dt, 170f); var to = prey.transform.position + Vector3.up * 1.2f + (prey.rb != null ? prey.rb.linearVelocity : Vector3.zero) * .1f - transform.position; V = to.normalized * dive; missile.rb.angularVelocity = Vector3.up * 30f;
        if (to.magnitude < 7f + dive * dt) { DamageEffects.ArmorPenetrate(prey.transform.position + Vector3.up * 9f, Vector3.down * 1200f, 1200f, 1900f, 0f, missile.ownerID); End(true); }
    }
}
// 20: flies out, circles and dives on what it finds
public class Loiterer : Flown
{
    static readonly List<Unit> around = new List<Unit>(); Transform wings; Vector3 middle; Unit prey; float next, speed; int turn = 1; bool wide;
    protected override void Begin() { wings = transform.Find("wings"); }
    protected override void Everyone() { if (!wide && age > .6f) { wide = true; if (wings != null) wings.gameObject.SetActive(true); } }
    protected override void Host(bool first)
    {
        float dt = Time.fixedDeltaTime; if (age < .6f) return; var p = transform.position;
        if (speed == 0) { speed = Mathf.Max(V.magnitude, 20f); var f = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized; var at = missile.targetID.IsValid && UnitRegistry.TryGetUnit(missile.targetID, out var t) && t != null ? t.transform.position : p + f * 1500f; middle = Datum.origin.InverseTransformPoint(at); }
        if (age > 240f) { Odd.Say("loiterer gives up"); End(true); return; } if (prey != null && prey.disabled) prey = null;
        if (p.y - Odd.Floor(p) < 1.5f && (prey == null || Vector3.Distance(p, prey.transform.position) > 25f)) { Odd.Say("loiterer hits the ground"); End(true); return; }
        Vector3 want; if (prey != null) { speed = Mathf.MoveTowards(speed, 105f, 25f * dt); var to = prey.transform.position + Vector3.up - p; float flat = new Vector2(to.x, to.z).magnitude; want = (to + Vector3.up * Mathf.Clamp((flat - 140f) * .5f, 0, 130f)).normalized; if (to.magnitude < 9f + speed * dt || flat < 9f && p.y - Odd.Floor(p) < 3f) { DamageEffects.ArmorPenetrate(prey.transform.position + Vector3.up * 9f, Vector3.down * 1200f, 1200f, 1500f, 0f, missile.ownerID); Odd.Say($"loiterer hits {prey.unitName} after {age:f0} s"); End(true); return; } }
        else
        {
            speed = Mathf.MoveTowards(speed, 48f, 12f * dt); var c = Datum.origin.TransformPoint(middle) - p; c.y = 0; float far = c.magnitude; var inward = c / Mathf.Max(far, 1f); var round = Vector3.Cross(Vector3.up, inward) * turn; want = Vector3.Slerp(round, inward, Mathf.Clamp01((far - 260f) / 200f)); if (far < 200f) want = Vector3.Slerp(round, -inward, .4f);
            float floor = Mathf.Max(Odd.Floor(p), Odd.Floor(p + want * speed * 3f)); want = (want + Vector3.up * Mathf.Clamp((floor + 170f - p.y) / 60f, -.5f, .8f)).normalized;
            if (Time.time > next && age > 3f) { next = Time.time + .5f; BattlefieldGrid.GetUnitsInRangeNonAlloc(transform.GlobalPosition(), 900f, around); float best = 1e9f; foreach (var u in around) { if (!(u is GroundVehicle) || !Odd.Enemy(u, missile.NetworkHQ) || Physics.Linecast(p, u.transform.position + Vector3.up * 2f, PhysicsLayers.StaticsMask)) continue; float d = Vector3.Distance(u.transform.position, p); if (d < best) { best = d; prey = u; } } if (prey != null) Odd.Say($"loiterer sees {prey.unitName} at {best:f0} m after {age:f0} s"); }
        }
        var now = V.sqrMagnitude > 1 ? V.normalized : transform.forward; V = Vector3.RotateTowards(now, want, (prey != null ? 1.6f : .7f) * dt, 0).normalized * speed; Odd.Along(missile.rb, 200f);
    }
}
// 16: its wings, and a push to flying speed, because a helicopter lets it go standing still
public class Unfold : Flown
{
    bool open; protected override void Everyone() { if (open || age < .6f) return; open = true; var w = transform.Find("wings"); if (w != null) w.gameObject.SetActive(true); }
    protected override void Host(bool first) { if (age < .4f || age > 6f || V.magnitude > 165f) return; var ahead = transform.forward; ahead.y = 0; V = Vector3.MoveTowards(V, (ahead.normalized + Vector3.up * .10f).normalized * 175f, 40f * Time.fixedDeltaTime); Odd.Along(missile.rb, 120f); }
}
// 26: opens where it lands
public class Collapsar : Flown
{
    protected override void Host(bool first) { if (first) V += transform.forward * 45f; if (age > .4f && (transform.position.y - Odd.Floor(transform.position) < 2.5f || age > 20f)) End(false); }
    public override void Burst(Vector3 at, ref bool armed) { armed = false; Hole.Open(at + Vector3.up * 9f, missile.ownerID); }
}
public class Hole : MonoBehaviour
{
    const float Life = 9f, Reach = 160f, Eat = 9f; float age, next; PersistentID by; Transform dark, ring; AudioSource voice; float loud; readonly HashSet<Unit> eaten = new HashSet<Unit>(); static readonly List<Unit> all = new List<Unit>();
    public static void Open(Vector3 at, PersistentID by) { var t = Odd.Part("hole", at); if (t == null) return; var h = t.gameObject.AddComponent<Hole>(); h.by = by; h.dark = t.Find("dark"); h.ring = t.Find("ring"); h.voice = t.GetComponent<AudioSource>(); if (h.voice != null) { h.loud = h.voice.volume; h.voice.Play(); } h.Shape(); Odd.Say("hole open"); }
    void Shape() { float k = Mathf.SmoothStep(0, 1, age / 1.2f) * Mathf.SmoothStep(0, 1, (Life - age) / .5f); dark.localScale = Vector3.one * (5f * k + .01f); ring.localScale = new Vector3(5.2f, 1, 5.2f) * (k + .01f); ring.localRotation = Quaternion.Euler(18f, 0, 9f) * Quaternion.Euler(0, age * 420f, 0); if (voice != null) voice.volume = loud * k; }
    void Update()
    {
        age += Time.deltaTime; Shape(); if (age < Life) return; if (Odd.Host) DamageEffects.BlastFrag(40f, transform.position, by, PersistentID.None); Odd.Say($"hole shut, {eaten.Count} gone in: {string.Join(", ", eaten.Where(u => u != null).Select(u => u.unitName))}"); Destroy(gameObject);
    }
    void FixedUpdate()
    {
        if (age < .6f || age > Life - .3f) return; float dt = Time.fixedDeltaTime;
        all.Clear(); all.AddRange(UnitRegistry.allUnits); foreach (var u in all)
        {
            if (u == null || u.rb == null || u.disabled && !(u is Aircraft)) continue; var to = transform.position - u.transform.position; float d = to.magnitude; if (d > Reach || !(u is GroundVehicle || u is Aircraft || u is Missile)) continue; float pull = Mathf.Lerp(38f, 6f, d / Reach); to /= Mathf.Max(d, 1f);
            if (Odd.Host && d < Eat + Mathf.Min(u.maxRadius, 6f) * .5f && !u.disabled) { eaten.Add(u); if (u is Missile m) { m.Detonate(to, false, false); continue; } foreach (var part in u.GetComponentsInChildren<IDamageable>()) part.TakeDamage(20000f, 2000f, 1f, 0, 5000f, by); if (u is Aircraft plane) foreach (var part in plane.partLookup) if (part != null) part.TakeDamage(20000f, 2000f, 1f, 0, 5000f, by); }
            if (!u.LocalSim) continue; Odd.Wake(u);
            if (u is Aircraft a) { foreach (var part in a.partLookup) if (part != null && part.rb != null && !part.rb.isKinematic && (part.rb != a.rb || part == a.partLookup[0])) part.rb.AddForce(to * (pull * .55f), ForceMode.Acceleration); }
            else if (!u.rb.isKinematic) { var v = u.rb.linearVelocity; u.rb.linearVelocity = Vector3.MoveTowards(v, (to + Vector3.up * .25f) * Mathf.Lerp(48f, 9f, d / Reach), (pull + 9.8f) * dt); u.rb.angularVelocity = Vector3.MoveTowards(u.rb.angularVelocity, new Vector3(1.5f, 2.5f, 1f), 2.5f * dt); }
        }
    }
}
// 27: she flies
public class Cow : Flown
{
    AudioSource moo; float again = .05f; Vector3 spin;
    protected override void Everyone() { if (age < again) return; again = age + Random.Range(1.8f, 3.2f); if (moo == null) moo = Odd.Part("moo", transform.position, transform)?.GetComponent<AudioSource>(); if (moo != null) { moo.pitch = Random.Range(.88f, 1.12f); moo.Play(); } }
    protected override void Host(bool first) { if (first) { V += transform.forward * 52f + Vector3.up * 5f; spin = transform.right * Random.Range(.7f, 1.5f) + transform.up * Random.Range(-.8f, .8f); } missile.rb.angularVelocity = spin; if (age > .35f && transform.position.y - Odd.Floor(transform.position) < 1.3f) { Odd.Say($"cow lands after {age:f1} s"); End(true); } }
    public override void Burst(Vector3 at, ref bool armed) { if (age > .3f) armed = true; }
}
// 31: the C.O.W. Small on the ground, eight meters long in the air. She hangs still for a moment after the drop, until the collar lets go of her weight.
public class BigCow : Flown
{
    public const float Tiny = .6f, Full = 4f, Arms = 60f, Rate = 4f, Pace = 14f; AudioSource moo; float size, again, seed, rocket = -9f, bullet = -9f; int hits; static int burst = -1; Vector3 way; Unit prey; GlobalPosition last;
    public static float Size(float up) => Mathf.Lerp(Tiny, Full, Mathf.SmoothStep(0, 1, (up - 3.5f) / 5f));
    public static AudioSource Moo(Transform on, float pitch) { var s = Odd.Part("moo", on.position, on)?.GetComponent<AudioSource>(); if (s != null) { s.pitch = pitch; s.Play(); } return s; }
    protected override void Begin() { size = Size(transform.position.y - Odd.Floor(transform.position) + 1f); transform.localScale = Vector3.one * size; seed = missile.GetInstanceID() % 100; }
    protected override void Everyone() { size = Mathf.MoveTowards(size, Mathf.Max(size, Size(transform.position.y - Odd.Floor(transform.position))), Rate * Time.fixedDeltaTime); transform.localScale = Vector3.one * size; if (age < again) return; again = age + 2.6f; if (moo == null) moo = Moo(transform, .5f); else { moo.pitch = Random.Range(.42f, .55f); moo.Play(); } }
    protected override void Host(bool first)
    {
        if (first) { way = V; UnitRegistry.TryGetUnit(missile.targetID, out prey); last = (transform.position + Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized * 1500f).ToGlobalPosition(); Odd.Say($"C.O.W. drifts off to {(prey != null ? prey.unitName : "nobody, 1500 m ahead")}"); }
        bool alive = prey != null && !prey.disabled; if (alive) last = prey.GlobalPosition(); UnitRegistry.TryGetUnit(missile.ownerID, out var from);
        var here = transform.position; var to = last.ToLocalPosition() - here; var flat = Vector3.ProjectOnPlane(to, Vector3.up); float t = age + seed, up = here.y - Odd.Floor(here); bool armed = age > Arms, over = armed && flat.magnitude < 40f;
        // she never turns more than 75 degrees away from the target, so however drunk she is she gets there
        float drunk = over ? 0 : 75f * (Mathf.Sin(t * .23f) + .6f * Mathf.Sin(t * .61f)) / 1.6f; var go = Quaternion.AngleAxis(drunk, Vector3.up) * flat.normalized * (over ? Mathf.Min(Pace, flat.magnitude) : Pace + 4f * Mathf.Sin(t * .37f)); if (alive && prey.rb != null) go += Vector3.ClampMagnitude(Vector3.ProjectOnPlane(prey.rb.linearVelocity, Vector3.up), 25f);
        float high = alive && prey is Aircraft ? to.y : Mathf.Max(Odd.Floor(here), Odd.Floor(here + go.normalized * 80f)) + 80f + 30f * Mathf.Sin(t * .31f) - here.y; go.y = over ? Mathf.Clamp(to.y, -6f, 6f) : Mathf.Clamp(high * .3f, -6f, 12f); if (over && !(prey is Aircraft)) go.y = -6f;
        if (from != null && Vector3.Distance(from.transform.position, here) < 60f) go.y = Mathf.Min(go.y, up > 12f ? -3f : 0); // not up into the helicopter she hung under
        V = way = Vector3.Lerp(way, go, 1 - Mathf.Exp(-.7f * Time.fixedDeltaTime)); /* her own speed, so that gravity never adds up */ missile.rb.angularVelocity = Vector3.zero; if (V.sqrMagnitude > 1f) missile.rb.MoveRotation(Quaternion.Slerp(missile.rb.rotation, Quaternion.LookRotation(V) * Quaternion.Euler(28f * Mathf.Sin(t * .8f), 20f * Mathf.Sin(t * .53f), 40f * Mathf.Sin(t * .47f)), Time.fixedDeltaTime));
        if (armed && (up < 4.2f || Touches(from))) { Odd.Say($"C.O.W. arrives after {age:f0} s, {flat.magnitude:f0} m off"); End(true); }
    }
    bool Touches(Unit from) { int n = Physics.OverlapSphereNonAlloc(transform.position, 4.5f, Odd.near); for (int i = 0; i < n; i++) if (Odd.near[i].TryGetComponent<IDamageable>(out var d) && d.GetUnit() is Unit u && u != missile && u != from) return true; return false; }
    public override void Burst(Vector3 at, ref bool armed) { armed = true; burst = Time.frameCount; Odd.Say($"C.O.W. goes off after {age:f0} s"); }
    // The game's largest burst is 250 kilotons. Its shock wave takes any yield, the cloud has to be told.
    public static void Grow(Shockwave wave) { if (burst != Time.frameCount) return; burst = -1; foreach (var c in wave.GetComponentsInChildren<MushroomCloud>(true)) c.yield = 1e9f; }
    // What one hit takes off her hundred points: a missile, or anything else that explodes on her, a sixth; bullets as much a second whatever gun they come from, so that it takes two minutes of them.
    public static float Cost(float pierce, float blast, float sinceMissile, float sinceBullet) => pierce >= 2000f || blast > 100f ? sinceMissile < .2f ? 0 : 17f : pierce > 20f ? Mathf.Min(sinceBullet, .25f) / 1.2f : 0;
    public void Hit(ref float pierce, ref float blast, float amount, ref float fire, ref float impact, bool own)
    {
        float cost = own ? 0 : Cost(pierce, blast * amount, age - rocket, age - bullet); if (cost >= 17f) { rocket = age; Odd.Say($"C.O.W. takes hit {++hits}"); } else if (cost > 0) bullet = age;
        var a = missile.GetArmorProperties(); pierce = cost > 0 ? a.pierceArmor + cost * Mathf.Max(a.pierceTolerance, .1f) : 0; blast = fire = impact = 0;
    }
}
// the same bomb while she is still carried: near the ground small and tucked under the belly, above that she swells and floats under the skids
public class CowCarried : MonoBehaviour
{
    public Aircraft aircraft; MountedMissile round; float size = BigCow.Tiny; bool big;
    void Awake() => round = GetComponent<MountedMissile>();
    void LateUpdate()
    {
        if (aircraft == null || round.GetAmmoLoaded() == 0) { enabled = false; return; } size = Mathf.MoveTowards(size, BigCow.Size(aircraft.radarAlt), BigCow.Rate * Time.deltaTime); float k = Mathf.InverseLerp(BigCow.Tiny, BigCow.Full, size);
        if (k > .5f != big) { big = !big; BigCow.Moo(transform, big ? .5f : 1.3f); Odd.Say(big ? "C.O.W. swells" : "C.O.W. shrinks"); }
        transform.localScale = Vector3.one * size; transform.localPosition = Vector3.Lerp(new Vector3(0, -.225f, 0), new Vector3(0, -1.55f + .12f * Mathf.Sin(Time.time * 1.1f), -.5f), k); transform.localRotation = Quaternion.Euler(2f * k * Mathf.Sin(Time.time * .7f), 0, 3f * k * Mathf.Sin(Time.time * .9f));
    }
}
// 29: hangs from a balloon and plays
public class Disco : Flown
{
    const float Party = 30f, Reach = 220f, Beat = 60f / 122f; static readonly HashSet<GroundVehicle> taken = new HashSet<GroundVehicle>(); static readonly AccessTools.FieldRef<Turret, bool> away = AccessTools.FieldRefAccess<Turret, bool>("stowed");
    readonly List<GroundVehicle> dancers = new List<GroundVehicle>(); readonly List<Turret> still = new List<Turret>(); Transform show, balloon; Transform[] rays; float open = -1, look; int beat; float height = -1, falling;
    protected override void Everyone()
    {
        if (open < 0 && age > .7f)
        {
            open = age; show = Odd.Part("disco", transform.position, transform); balloon = Odd.Part("balloon", transform.position, transform); rays = show == null ? new Transform[0] : Enumerable.Range(0, 8).Select(i => show.Find("spot" + i)).ToArray(); foreach (var r in rays) { var ray = r.Find("ray"); ray.localRotation = Quaternion.Euler(90, 0, 0); ray.localScale = new Vector3(.12f, 120f, .12f); } if (show != null) show.GetComponent<AudioSource>()?.Play(); Odd.Say("disco opens");
        }
        if (open < 0) return; float t = age - open;
        for (int i = 0; i < rays.Length; i++) rays[i].rotation = Quaternion.Euler(38f + 22f * Mathf.Sin(t * (1.1f + i * .17f) + i), t * (i % 2 == 0 ? 50f : -65f) + i * 45f, 0);
        if (t > look) { look = t + .5f; foreach (var u in UnitRegistry.allUnits) if (u is GroundVehicle g && Odd.Enemy(g, missile.NetworkHQ) && !g.IsSlung() && !taken.Contains(g) && Vector3.Distance(g.transform.position, transform.position) < Reach) { taken.Add(g); dancers.Add(g); g.SetWheelsLocked(true); foreach (var q in g.GetComponentsInChildren<Turret>()) if (!away(q)) { q.SetStowed(true); still.Add(q); } } }
        int b = (int)(t / Beat); if (b == beat) return; beat = b;
        foreach (var g in dancers) Odd.Wake(g); foreach (var g in dancers) if (g != null && !g.disabled && g.rb != null && !g.rb.isKinematic && g.LocalSim) { var v = g.rb.linearVelocity; if (Mathf.Abs(v.y) < 1.2f) g.rb.linearVelocity = new Vector3(v.x * .3f, 3.2f + (g.GetInstanceID() & 3) * .15f, v.z * .3f); g.rb.angularVelocity = g.transform.up * ((b / 2 % 2 == 0 ? 1 : -1) * 1.6f) + g.transform.forward * ((b % 2 == 0 ? 1 : -1) * .35f); }
    }
    protected override void Host(bool first)
    {
        if (open < 0) return; if (height < 0) height = Mathf.Clamp(transform.position.y - Odd.Floor(transform.position) - 15f, 30f, 60f); var v = V; float e = Odd.Floor(transform.position) + height - transform.position.y, k = 1 - Mathf.Exp(-2f * Time.fixedDeltaTime);
        V = Vector3.Lerp(v, Vector3.up * Mathf.Clamp(e * .6f, -8f, 5f), k); missile.rb.angularVelocity = Vector3.up * 1.4f; missile.rb.MoveRotation(Quaternion.Euler(0, missile.rb.rotation.eulerAngles.y, 0)); if (age - open > Party && (falling += Time.fixedDeltaTime) < 6f && transform.position.y - Odd.Floor(transform.position) > 2f) { V = v; return; } if (age - open > Party) { Odd.Say($"party over, {dancers.Count} danced: {string.Join(", ", dancers.Where(g => g != null).Select(g => g.unitName))}"); End(true); }
    }
    void Free() { foreach (var g in dancers) { taken.Remove(g); if (g != null && !g.disabled && !g.IsSlung()) g.SetWheelsLocked(false); } foreach (var t in still) if (t != null) t.SetStowed(false); dancers.Clear(); still.Clear(); }
    public override void Burst(Vector3 at, ref bool armed) { armed = true; Free(); if (show != null) Destroy(show.gameObject); if (balloon != null) Destroy(balloon.gameObject); }
    void OnDestroy() => Free();
}
// 30: the mark on the ground the beam comes down on
public class Mark : Flown
{
    const float Count = 4f, Shine = 3.2f; Transform beam; Unit prey; Vector3 hold; float next; Light lamp; float full;
    protected override void Everyone()
    {
        if (beam == null && age > Count) { beam = Odd.Part("beam", transform.position); if (beam != null) { lamp = beam.GetComponentInChildren<Light>(); full = lamp.intensity; beam.GetComponent<AudioSource>()?.Play(); } Odd.Say("beam"); }
        if (beam == null) return; float t = age - Count, k = Mathf.SmoothStep(0, 1, t / .15f) * Mathf.SmoothStep(0, 1, (Shine - t) / .6f), w = 1f + .08f * Mathf.Sin(t * 61f); beam.position = transform.position + Vector3.down * 5f; beam.Find("core").localScale = new Vector3(4.5f * k * w, 9000f, 4.5f * k * w); beam.Find("mantle").localScale = new Vector3(9f * k / w, 9000f, 9f * k / w); lamp.intensity = full * k;
    }
    protected override void Host(bool first)
    {
        if (first) { missile.rb.isKinematic = true; hold = Datum.origin.InverseTransformPoint(transform.position); if (missile.targetID.IsValid) UnitRegistry.TryGetUnit(missile.targetID, out prey); }
        if (age < Count - .5f && prey != null) hold = Datum.origin.InverseTransformPoint(prey.transform.position); var at = Datum.origin.TransformPoint(hold); at.y = Mathf.Max(at.y, Odd.Floor(at)) + .3f; transform.position = at;
        if (age > Count + .15f && age > next) { bool start = next == 0; next = age + .4f; DamageEffects.BlastFrag(start ? 700f : 120f, at + Vector3.up * 3f, missile.ownerID, PersistentID.None); int n = Physics.OverlapSphereNonAlloc(at, 11f, Odd.near, PhysicsLayers.OnlySolid, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) if (Odd.near[i].TryGetComponent<IDamageable>(out var d) && !(d.GetUnit() is Missile)) d.TakeDamage(start ? 6000f : 800f, start ? 400f : 60f, 1f, 60f, 0, missile.ownerID); }
        if (age > Count + Shine) End(true);
    }
    void OnDestroy() { if (beam != null) Destroy(beam.gameObject); }
    public override void Burst(Vector3 at, ref bool armed) { armed = true; if (beam != null) Destroy(beam.gameObject, .3f); }
}

// ------------------------------------------------------------------ things that answer to the trigger
public abstract class Trick : MonoBehaviour
{
    protected Weapon weapon; protected Aircraft owner; protected AudioSource voice; protected Transform pod; protected float pressed = -9, ready; protected bool held; protected Unit target; public Unit Aim;
    void Awake() { weapon = GetComponent<Weapon>(); voice = GetComponent<AudioSource>(); pod = transform; while (pod.parent != null && !pod.name.StartsWith("BlueThunder_A")) pod = pod.parent; Begin(); }
    // the game calls this every step for as long as the trigger is held, on every player's computer
    public void Press(Unit to) { bool again = Time.time - pressed < .35f; pressed = Time.time; owner = weapon.attachedUnit as Aircraft; target = to != null ? to : Aim != null && !Aim.disabled ? Aim : null; if (!again && owner != null) Pull(); }
    protected bool Works => owner != null && !owner.disabled && weapon.IsAttached(); protected bool Holding => Time.time - pressed < .3f; protected virtual void Begin() { } protected abstract void Pull();
}
// 10
public class Flamer : Trick
{
    const float Tank = 9f, Fill = 12f, Speed = 78f; float left = Tank, next, ends = -1, told; bool empty; Transform nozzle; readonly List<ParticleSystem> jets = new List<ParticleSystem>(); static readonly HashSet<IDamageable> hot = new HashSet<IDamageable>();
    protected override void Begin()
    {
        nozzle = pod.Find("flames"); if (nozzle == null) return; foreach (var l in nozzle.GetComponentsInChildren<Light>(true)) l.gameObject.SetActive(false); foreach (var a in nozzle.GetComponentsInChildren<AudioSource>(true)) Destroy(a);
        foreach (var p in nozzle.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (p.name == "smoke") { p.gameObject.SetActive(false); continue; } p.transform.localPosition = Vector3.zero; p.transform.localRotation = Quaternion.identity; p.transform.localScale = Vector3.one; var m = p.main; m.loop = true; m.playOnAwake = false; m.simulationSpace = ParticleSystemSimulationSpace.Custom; m.customSimulationSpace = Datum.origin; m.startSpeed = new ParticleSystem.MinMaxCurve(Speed * .85f, Speed * 1.1f); m.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.45f); m.startSize = new ParticleSystem.MinMaxCurve(1.4f, 2.6f); m.gravityModifier = .8f; m.maxParticles = 900;
            var s = p.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Cone; s.angle = 2.2f; s.radius = .04f; s.position = Vector3.zero; s.rotation = Vector3.zero; s.scale = Vector3.one; var e = p.emission; e.rateOverTime = 260; var z = p.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, .16f), new Keyframe(.5f, .7f), new Keyframe(1, 1.5f))); var v = p.velocityOverLifetime; v.enabled = false; var f = p.forceOverLifetime; f.enabled = false; var iv = p.inheritVelocity; iv.enabled = false; jets.Add(p); p.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
        nozzle.gameObject.SetActive(true);
    }
    protected override void Pull() { if (empty) Odd.Tell(owner, $"Flamethrower: pressure back in {Mathf.CeilToInt((1 - left / Tank) * Fill)} s"); }
    void Update()
    {
        bool on = Works && Holding && !empty && nozzle != null; float dt = Time.deltaTime; if (on) { left -= dt; if (left <= 0) { empty = true; Odd.Tell(owner, "Flamethrower: tank empty"); } } else { left = Mathf.Min(Tank, left + dt * Tank / Fill); if (left >= Tank) empty = false; }
        foreach (var p in jets) if (on != p.isEmitting) { if (on) p.Play(false); else p.Stop(false, ParticleSystemStopBehavior.StopEmitting); } if (voice != null) { if (on && !voice.isPlaying) voice.Play(); else if (!on && voice.isPlaying) voice.Stop(); }
        if (on != held) { held = on; Odd.Say(on ? "flames on" : $"flames off, {left:f1} s left"); } if (!on || Time.time < next) return; next = Time.time + .2f; Burn();
    }
    void Burn()
    {
        var p = nozzle.position; var v = nozzle.forward * Speed + owner.rb.linearVelocity; hot.Clear(); const float dt = .12f;
        for (float t = 0; t < 1.45f; t += dt) { v += Vector3.down * 7.8f * dt; var q = p + v * dt; bool wall = Physics.Linecast(p, q, out var hit, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore); if (wall) q = hit.point; if (t > .1f) { int n = Physics.OverlapSphereNonAlloc(q, .8f + t * 2.4f, Odd.near, PhysicsLayers.OnlySolid, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) { var d = Odd.near[i].GetComponentInParent<IDamageable>(); if (d != null && d.GetUnit() != owner && !(d.GetUnit() is Missile)) hot.Add(d); } } if (wall) break; p = q; }
        foreach (var d in hot) { var u = d.GetUnit(); if (Odd.Host) d.TakeDamage(0, 0, 1, u is Aircraft ? 8f : d.GetArmorProperties().pierceArmor > 300f ? 10f : 20f, 0, owner.persistentID); if (u is GroundVehicle) Alight.On(u, owner.persistentID, nozzle.gameObject); }
    }
}
public class Alight : MonoBehaviour
{
    float left, next; Unit unit; PersistentID by; GameObject fire;
    public static void On(Unit u, PersistentID by, GameObject flames)
    {
        var a = u.GetComponent<Alight>(); if (a == null) { if (u.disabled) return; a = u.gameObject.AddComponent<Alight>(); a.unit = u; Odd.Say(u.unitName + " burns"); var p = flames.GetComponentsInChildren<ParticleSystem>().FirstOrDefault(); if (p != null) { a.fire = Instantiate(p.gameObject, u.transform); a.fire.transform.localPosition = Vector3.up * 1.2f; a.fire.transform.rotation = Quaternion.LookRotation(Vector3.up); var q = a.fire.GetComponent<ParticleSystem>(); var m = q.main; m.startSpeed = 4f; m.startLifetime = .8f; m.gravityModifier = 0; m.startSize = 2.2f; var s = q.shape; s.angle = 14f; s.radius = 1.2f; var e = q.emission; e.rateOverTime = 22; q.Play(false); } } a.by = by; a.left = 7f;
    }
    void Update() { left -= Time.deltaTime; if (left <= 0 || unit == null) { if (fire != null) { fire.GetComponent<ParticleSystem>().Stop(); Destroy(fire, 1.5f); } Destroy(this); return; } if (!Odd.Host || unit.disabled || Time.time < next) return; next = Time.time + .5f; foreach (var d in unit.GetComponentsInChildren<IDamageable>().Take(6)) d.TakeDamage(0, 0, 1, d.GetArmorProperties().pierceArmor > 300f ? 6f : 14f, 0, by); }
}
// 25
public class Shell : Trick
{
    const float On = 12f, Rest = 25f, Size = 7.5f; public static readonly Dictionary<Aircraft, Shell> up = new Dictionary<Aircraft, Shell>(); static readonly List<Unit> around = new List<Unit>(); Transform ball; Material skin; Color tint; float till = -1, flash; int stopped; Light core; float glow;
    protected override void Begin() { ball = pod.Find("shell"); core = pod.GetComponentInChildren<Light>(true); if (core != null) glow = core.intensity; }
    public static bool Guards(Unit u) => u is Aircraft a && up.TryGetValue(a, out var s) && s != null && s.till > Time.time;
    public static void Hit(Unit u) { if (u is Aircraft a && up.TryGetValue(a, out var s) && s != null) { s.flash = 1; s.stopped++; } }
    protected override void Pull()
    {
        if (Guards(owner)) return; if (up.TryGetValue(owner, out var other) && other != null && Time.time < other.ready) { Odd.Tell(owner, $"Bubble: ready in {Mathf.CeilToInt(other.ready - Time.time)} s"); return; }
        up[owner] = this; till = Time.time + On; ready = till + Rest; stopped = 0; ball.SetParent(owner.transform, false); ball.localPosition = new Vector3(0, .4f, -1.3f); ball.localRotation = Quaternion.identity; ball.gameObject.SetActive(true); if (skin == null) { skin = ball.GetComponent<Renderer>().material; tint = skin.GetColor("_EmissionColor"); } voice?.Play(); Odd.Say("bubble up"); Odd.Tell(owner, "Bubble up");
    }
    void Update()
    {
        if (core != null) core.intensity = glow * (till > 0 ? 3f : Time.time < ready ? .2f : 1f + .3f * Mathf.Sin(Time.time * 3f)); if (till < 0) return; float left = till - Time.time;
        if (left <= 0 || !Works) { till = -1; if (ball != null) { ball.gameObject.SetActive(false); ball.SetParent(pod, false); } voice?.Stop(); Odd.Say($"bubble down, stopped {stopped}"); return; }
        flash = Mathf.MoveTowards(flash, 0, Time.deltaTime * 3f); float k = Mathf.SmoothStep(0, 1, (On - left) / .4f) * Mathf.SmoothStep(0, 1, left / .4f); ball.localScale = new Vector3(Size, Size * .72f, Size * 1.06f) * (k * (1 + .012f * Mathf.Sin(Time.time * 9f) + .05f * flash));
        skin.SetColor("_EmissionColor", tint * (1 + 4 * flash) * k); skin.SetTextureOffset("_EmissionMap", new Vector2(Time.time * .15f % 1, 0));
        if (!Odd.Host) return; BattlefieldGrid.GetUnitsInRangeNonAlloc(owner.GlobalPosition(), 400f, around); foreach (var u in around) if (u is Missile m && !m.disabled && m.ownerID != owner.persistentID && m.rb != null) { var to = owner.transform.position - m.transform.position; float reach = Size + 3f + Mathf.Max(0, Vector3.Dot(m.rb.linearVelocity - owner.rb.linearVelocity, to.normalized)) * Time.deltaTime * 2f; if (to.magnitude < reach) { Hit(owner); Odd.Say($"bubble stops {m.unitName}"); m.Detonate(-to.normalized, false, false); } }
    }
    void OnDestroy() { if (ball != null) Destroy(ball.gameObject); if (owner != null && up.TryGetValue(owner, out var s) && s == this) up.Remove(owner); }
}
// 30
public class Caller : Trick
{
    const float Rest = 120f; static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Aircraft, float[]> last = new System.Runtime.CompilerServices.ConditionalWeakTable<Aircraft, float[]>();
    protected override void Pull()
    {
        var t = last.GetValue(owner, _ => new[] { -999f }); if (Time.time - t[0] < Rest) { if (Time.time - t[0] > 1f) Odd.Tell(owner, $"Sunbeam: ready in {Mathf.CeilToInt(Rest - Time.time + t[0])} s"); return; }
        Vector3 at; var to = target; if (to == null) { var ray = owner.transform.forward; if (!Physics.Raycast(owner.transform.position + ray * 12f, ray, out var hit, 9000f, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore)) { Odd.Tell(owner, "Sunbeam: no target"); return; } at = hit.point; } else at = to.transform.position;
        t[0] = Time.time; voice?.Play(); Odd.Tell(owner, "Sunbeam: four seconds"); Odd.Say("beam called"); if (Odd.Host) Odd.Let("BlueThunder_A30mark", at + Vector3.up * .4f, Quaternion.identity, Vector3.zero, to, owner);
    }
}

[HarmonyPatch]
static class ArsenalPatches
{
    static bool Is(Weapon w, out string n) { n = null; if (w == null || w.info == null || !(w is SpecialFlareEjector) || !w.info.name.StartsWith("BlueThunder_A")) return false; n = w.info.name.Split('_')[1]; return n is "A10" or "A25" or "A30"; }
    static Trick On(Weapon w, string n) => w.GetComponent<Trick>() ?? (Trick)(n switch { "A10" => w.gameObject.AddComponent<Flamer>(), "A25" => w.gameObject.AddComponent<Shell>(), _ => w.gameObject.AddComponent<Caller>() });
    [HarmonyPrefix, HarmonyPatch(typeof(SpecialFlareEjector), nameof(SpecialFlareEjector.Fire))]
    static bool Fire(SpecialFlareEjector __instance, Unit target, WeaponStation weaponStation) { if (!Is(__instance, out var n)) return true; weaponStation?.UpdateLastFired(0); /* without this the other computers never hear of the shot */ if (__instance.attachedUnit != null && !__instance.attachedUnit.disabled && __instance.IsAttached()) On(__instance, n).Press(target); return false; }
    [HarmonyPostfix, HarmonyPatch(typeof(SpecialFlareEjector), nameof(SpecialFlareEjector.SetTarget))] static void Aimed(SpecialFlareEjector __instance, Unit target) { if (Is(__instance, out var n) && __instance.attachedUnit != null) On(__instance, n).Aim = target; }
    [HarmonyPostfix, HarmonyPatch(typeof(Weapon), nameof(Weapon.GetFullAmmo))] static void Full(Weapon __instance, ref int __result) { if (Is(__instance, out _)) __result = 1; }
    [HarmonyPostfix, HarmonyPatch(typeof(Weapon), nameof(Weapon.GetAmmoTotal))] static void Total(Weapon __instance, ref int __result) { if (Is(__instance, out _)) __result = 1; }
    [HarmonyPostfix, HarmonyPatch(typeof(Weapon), nameof(Weapon.GetAmmoLoaded))] static void Loaded(Weapon __instance, ref int __result) { if (Is(__instance, out _)) __result = 1; }
    [HarmonyPostfix, HarmonyPatch(typeof(MountedMissile), nameof(MountedMissile.AttachToHardpoint))]
    static void Hung(MountedMissile __instance, Aircraft aircraft) { if (__instance.info != null && __instance.info.name == "BlueThunder_A31_info") (__instance.GetComponent<CowCarried>() ?? __instance.gameObject.AddComponent<CowCarried>()).aircraft = aircraft; }
    [HarmonyPostfix, HarmonyPatch(typeof(Shockwave), nameof(Shockwave.SetOwner))]
    static void Megaton(Shockwave __instance) => BigCow.Grow(__instance);
    // the game hangs the full mass of the missile under the aircraft; the collar carries hers
    [HarmonyPostfix, HarmonyPatch(typeof(WeaponMount), nameof(WeaponMount.Initialize))]
    static void Weightless(WeaponMount __instance) { if (__instance.jsonKey != "BlueThunder_A31_Pod" || __instance.info == null) return; __instance.info.SetMassPerRound(1f); __instance.mass = __instance.emptyMass + 1f; }
    [HarmonyPrefix, HarmonyPatch(typeof(Missile), nameof(Missile.TakeDamage))]
    static void Tough(Missile __instance, ref float pierceDamage, ref float blastDamage, float amountAffected, ref float fireDamage, ref float impactDamage, PersistentID dealerID) { if (__instance.TryGetComponent<BigCow>(out var c)) c.Hit(ref pierceDamage, ref blastDamage, amountAffected, ref fireDamage, ref impactDamage, dealerID == __instance.ownerID || dealerID.NotValid); }
    [HarmonyPostfix, HarmonyPatch(typeof(Missile), nameof(Missile.Awake))]
    static void Woken(Missile __instance)
    {
        var o = __instance.gameObject; switch (__instance.definition != null ? __instance.definition.jsonKey : null)
        { case "BlueThunder_A13": o.AddComponent<Splitter>(); break; case "BlueThunder_A16": o.AddComponent<Unfold>(); break; case "BlueThunder_A20": o.AddComponent<Loiterer>(); break; case "BlueThunder_A23": o.AddComponent<Spreader>(); break; case "BlueThunder_A24": o.AddComponent<Skeeter>(); break; case "BlueThunder_A24puck": o.AddComponent<Puck>(); break; case "BlueThunder_A26": o.AddComponent<Collapsar>(); break; case "BlueThunder_A27": o.AddComponent<Cow>(); break; case "BlueThunder_A31": o.AddComponent<BigCow>(); break; case "BlueThunder_A29": o.AddComponent<Disco>(); break; case "BlueThunder_A30mark": o.AddComponent<Mark>(); break; }
    }
    [HarmonyPrefix, HarmonyPatch(typeof(Missile), "UserCode_RpcDetonate_897349600")]
    static void Burst(Missile __instance, Unit relativeUnit, bool useUnit, Vector3 pos, ref bool armed) { if (__instance.TryGetComponent<Flown>(out var f)) f.Burst(useUnit && relativeUnit != null ? relativeUnit.transform.TransformPoint(pos) : new GlobalPosition(pos.x, pos.y, pos.z).ToLocalPosition(), ref armed); }
    // nothing but the ground hurts what is inside the bubble
    [HarmonyPrefix, HarmonyPatch(typeof(UnitPart), nameof(UnitPart.TakeDamage))]
    static void Struck(UnitPart __instance, ref float pierceDamage, ref float blastDamage, ref float fireDamage) { if (Shell.up.Count == 0 || !Shell.Guards(__instance.parentUnit) || pierceDamage + blastDamage + fireDamage <= 0) return; pierceDamage = blastDamage = fireDamage = 0; Shell.Hit(__instance.parentUnit); }
}
