using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.PhysicalHUD;
using UnityEngine;

// The WG-4 Tether. One of the game's own optical missiles whose seeker is replaced by a wire: it flies along the line the sight points, until it hits or the wire is gone. The sight is the pilot's own view, as it is for the gun; from outside the cockpit, and for computer pilots, it is the nose.
// The host's copy steers, along the view direction that the game already sends for its guns (Aircraft.SetTurretVector). Every copy draws the wire.
public class Tether : MonoBehaviour
{
    public const float Wire = 3750f, Steady = 2.5f; const float Wide = 75f, Life = 24f, Turn = 60f;
    public static readonly Dictionary<MissileSeeker, Tether> flying = new Dictionary<MissileSeeker, Tether>();
    Missile missile; MissileSeeker seeker; Unit owner; Vector3 reel, nose, drift, before; float age, cutAt = -1, best = 1e9f; string why; WireLine line;

    // where each helicopter's sight points: kept fresh by the pilot's own game, five times a second for the host
    class Seen { public Vector3 way; public float at = -9, sent = -9; }
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Aircraft, Seen> sights = new System.Runtime.CompilerServices.ConditionalWeakTable<Aircraft, Seen>();
    public static bool Fits(WeaponStation s) => s?.WeaponInfo != null && s.WeaponInfo.name.StartsWith("BlueThunder_Tether");
    public static void Told(Aircraft a, Vector3 way) { var s = sights.GetOrCreateValue(a); s.way = way.normalized; s.at = Time.time; }
    public static void Look(Aircraft a, WeaponStation station)
    {
        var c = SceneSingleton<CameraStateManager>.i; if (c == null || c.currentState != c.cockpitState || a.Player == null) return; Told(a, c.transform.forward); var s = sights.GetOrCreateValue(a);
        if (!a.IsServer && Time.time - s.sent > .1f) { s.sent = Time.time; a.SetTurretVector(station.Number, s.way); }
    }
    public static bool Sight(Aircraft a, float fresh, out Vector3 way) { way = Vector3.zero; if (!sights.TryGetValue(a, out var s) || Time.time - s.at > fresh) return false; way = s.way; return true; }
    // never more than sixty degrees off the nose: past that the wire would foul the helicopter
    public static Vector3 Line(Unit u) { var nose = u.transform.forward; return u is Aircraft a && sights.TryGetValue(a, out var s) && Time.time - s.at < .8f ? Vector3.RotateTowards(nose, s.way, Turn * Mathf.Deg2Rad, 0) : nose; }

    void Awake() { missile = GetComponent<Missile>(); seeker = GetComponent<MissileSeeker>(); if (seeker != null) flying[seeker] = this; }
    void OnDestroy() { if (seeker is object) flying.Remove(seeker); if (line != null) line.Let(); }
    public bool Of(Unit u) => cutAt < 0 && owner == u && missile != null && !missile.disabled; public float Out => Vector3.Distance(transform.position, owner.transform.position);
    bool Hooked() { if (owner != null) return true; if (!UnitRegistry.TryGetUnit(missile.ownerID, out owner)) return false; reel = owner.transform.InverseTransformPoint(transform.position); nose = Line(owner); line = WireLine.Make(owner, reel, this); BlueThunderPlugin.Log.LogInfo("tether wire out"); return true; }
    void Cut(string reason) { if (cutAt >= 0) return; cutAt = age; why = reason; BlueThunderPlugin.Log.LogInfo($"tether wire gone after {age:f1} s: {why}"); if (line != null) line.Let(); if (owner is Aircraft a && GameManager.IsLocalAircraft(a)) SceneSingleton<AircraftActionsReport>.i?.ReportText("Wire gone: " + why, 4f); }

    void FixedUpdate()
    {
        if (missile == null || !Hooked()) return; age += Time.fixedDeltaTime; if (missile.disabled) { if (line != null) line.Let(); return; } if (cutAt >= 0) return;
        var to = transform.position - owner.transform.position; if (owner.disabled) Cut("helicopter lost"); else if (to.magnitude > Wire) Cut("out of wire"); else if (age > 1f && Vector3.Angle(to, owner.transform.forward) > Wide) Cut("turned too far away");
    }
    // how far the sight is from the target, up and to the right, for the log
    string Miss(Vector3 from) { if (!missile.targetID.IsValid || !UnitRegistry.TryGetUnit(missile.targetID, out var t) || t == null) return ""; var way = Quaternion.LookRotation(Line(owner)); var l = Quaternion.Inverse(way) * (t.transform.position - from); return $", target {Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg:f1} right {Mathf.Atan2(l.y, l.z) * Mathf.Rad2Deg:f1} up"; }
    // One guidance step, host only, in place of the seeker's own.
    public void Steer()
    {
        if (!missile.IsTangible() && age > .35f) missile.SetTangible(true);
        if (age > Life || (age > 3f && missile.speed < 60f)) { BlueThunderPlugin.Log.LogInfo($"tether spent after {age:f1} s"); missile.Detonate(missile.rb.linearVelocity, false, false); return; }
        if (owner == null) return; float dt = Time.fixedDeltaTime;
        if (cutAt >= 0) { missile.SetAimpoint((transform.position + missile.rb.linearVelocity * 4f + Vector3.down * 20f).ToGlobalPosition(), Vector3.zero); return; }
        var from = owner.transform.position; var want = Line(owner);
        // the sight steadies itself on the target the missile was fired at while it points within a few degrees of it; any other way it points, the missile follows
        bool held = false; var mark = Vector3.zero; if (missile.targetID.IsValid && UnitRegistry.TryGetUnit(missile.targetID, out var target) && target != null && !target.disabled) { var line = target.transform.position + Vector3.up * Mathf.Min(target.maxRadius * .25f, 1f) - from; if (Vector3.Angle(line, want) < Steady && target.LineOfSight(from, 1000f)) { want = line.normalized; held = true; mark = from + line; } }
        nose = Vector3.Slerp(nose, want, 1 - Mathf.Exp(-dt / .12f)).normalized; var to = transform.position - from; float along = Vector3.Dot(to, nose); var off = to - nose * along;
        var slide = age > .1f ? (off - before) / dt : Vector3.zero; before = off; if (age > .5f) drift = Vector3.ClampMagnitude(drift + off * ((off.magnitude < 15f ? 1.1f : .4f) * dt), 30f); float look = Mathf.Clamp(missile.speed * .5f, 45f, 140f);
        var aim = from + nose * (along + look) - drift - slide * .35f;
        if (held) { mark += Vector3.up * .5f; float left = Vector3.Distance(mark, transform.position); if (left < 700f && Vector3.Dot(mark - transform.position, transform.forward) > 0) { var v = missile.rb.linearVelocity; float time = left / Mathf.Max(v.magnitude, 50f); aim = mark + (mark - (transform.position + v * time + Vector3.down * (4.9f * time * time))) * 2.5f; } } // the last stretch: steer out whatever would still miss
        missile.SetAimpoint(aim.ToGlobalPosition(), Vector3.zero);
        if (held) { var q = mark - transform.position; float n = q.magnitude; if (n > best && best < 200 && n < best + 8) BlueThunderPlugin.Log.LogInfo($"tether closest {best:f1} m"); best = Mathf.Min(best, n); } if (Time.frameCount % 50 == 0) BlueThunderPlugin.Log.LogInfo($"tether {age:f1} s {along:f0} m off {off.magnitude:f1} m {missile.speed:f0} m/s{(held ? " held" : "")}{Miss(from)}");
    }
}

// The wire on its own: it hangs between the launcher and the missile, and falls to the ground once it is let go.
public class WireLine : MonoBehaviour
{
    const int Points = 24; LineRenderer line; Unit owner; Vector3 reel, end; Tether to; float loose = -1; Vector3[] at = new Vector3[Points];
    public static WireLine Make(Unit owner, Vector3 reel, Tether to)
    {
        var w = new GameObject("BlueThunder_TetherWire").AddComponent<WireLine>(); w.transform.SetParent(Datum.origin, false); w.owner = owner; w.reel = reel; w.to = to; w.end = to.transform.position; var l = w.line = w.gameObject.AddComponent<LineRenderer>();
        l.sharedMaterials = to.GetComponentInChildren<LineRenderer>(true).sharedMaterials; l.useWorldSpace = true; l.positionCount = Points; l.widthMultiplier = .014f; l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return w;
    }
    public void Let() { if (loose < 0) { loose = 0; Destroy(gameObject, 3.5f); } }
    void LateUpdate()
    {
        if (loose >= 0) { loose += Time.deltaTime; for (int i = 0; i < Points; i++) { at[i] += Vector3.down * (Mathf.Min(loose * 5f, 9f) * Time.deltaTime); line.SetPosition(i, at[i]); } line.widthMultiplier = .014f * Mathf.Clamp01(3.5f - loose); return; }
        if (owner == null || to == null) { Let(); return; }
        var a = owner.transform.TransformPoint(reel) - owner.transform.forward * .7f; end = to.transform.position - to.transform.forward * .6f; float far = Vector3.Distance(a, end), sag = Mathf.Min(far * .012f, 14f);
        var eye = SceneSingleton<CameraStateManager>.i != null ? SceneSingleton<CameraStateManager>.i.transform.position : a; line.widthMultiplier = 1f; var width = new Keyframe[6];
        for (int i = 0; i < Points; i++) { float k = i / (Points - 1f); k *= k; at[i] = Vector3.Lerp(a, end, k) + Vector3.down * (sag * 4 * k * (1 - k)); line.SetPosition(i, at[i]); } // more points near the helicopter
        for (int i = 0; i < 6; i++) { float t = i / 5f; width[i] = new Keyframe(t, Mathf.Clamp(Vector3.Distance(Vector3.Lerp(a, end, t), eye) * .0009f, .010f, .16f)); } line.widthCurve = new AnimationCurve(width); // never thinner than a pixel, so it does not flicker away
    }
}

[HarmonyPatch]
static class TetherPatches
{
    // The stock gun sight has no pipper to work out here, so it would always say "out of range"; it tells the pilot what counts instead: range, nose, and how far the missile still has to go.
    static bool Says(WeaponStation station, Aircraft aircraft, List<Unit> targets, out string text, out bool green) // green: sight on the target or a missile on its way
    {
        text = ""; green = false; if (!Tether.Fits(station)) return false;
        Tether mine = null; foreach (var t in Tether.flying.Values) if (t != null && t.Of(aircraft)) mine = t; var to = targets.Count > 0 && targets[0] != null ? targets[0].transform.position - aircraft.transform.position : Vector3.zero; float far = to.magnitude;
        if (mine != null) { green = true; text = far > 0 && mine.Out < far ? $"WIRE {far - mine.Out:f0}M TO GO" : $"WIRE {mine.Out:f0}M"; return true; }
        if (far == 0 || station.Ammo <= 0) return true; green = far <= Tether.Wire && Vector3.Angle(to, Tether.Line(aircraft)) < Tether.Steady; text = far > Tether.Wire ? "OUT OF RANGE" : green ? "SHOOT" : "SIGHT ON TARGET"; return true;
    }
    // the sight mark stands where the missile will be steered
    static void Aim(WeaponStation station, Aircraft aircraft, ref Vector3 mark) { if (!Tether.Fits(station)) return; Tether.Look(aircraft, station); mark = aircraft.transform.InverseTransformDirection(Tether.Line(aircraft)); }
    [HarmonyPrefix, HarmonyPatch(typeof(HUDBoresightState), nameof(HUDBoresightState.UpdateWeaponDisplay))]
    static void FlatAim(Aircraft aircraft, WeaponStation ___weaponStation, ref Vector3 ___gunDirectionRelative) => Aim(___weaponStation, aircraft, ref ___gunDirectionRelative);
    [HarmonyPrefix, HarmonyPatch(typeof(PhysicalHUDBoresightState), nameof(PhysicalHUDBoresightState.UpdateWeaponDisplay))]
    static void SolidAim(Aircraft aircraft, WeaponStation ___weaponStation, ref Vector3 ___gunDirectionRelative) => Aim(___weaponStation, aircraft, ref ___gunDirectionRelative);
    [HarmonyPostfix, HarmonyPatch(typeof(HUDBoresightState), nameof(HUDBoresightState.UpdateWeaponDisplay))]
    static void Flat(Aircraft aircraft, List<Unit> targetList, WeaponStation ___weaponStation, TMPro.TextMeshProUGUI ___hint) { if (Says(___weaponStation, aircraft, targetList, out var text, out _)) ___hint.text = text; }
    [HarmonyPostfix, HarmonyPatch(typeof(PhysicalHUDBoresightState), nameof(PhysicalHUDBoresightState.UpdateWeaponDisplay))]
    static void Solid(Aircraft aircraft, List<Unit> targetList, WeaponStation ___weaponStation, TMPro.TMP_Text ___fireHintText) { if (Says(___weaponStation, aircraft, targetList, out var text, out _)) ___fireHintText.text = text; }
    [HarmonyPostfix, HarmonyPatch(typeof(Missile), nameof(Missile.Awake))]
    static void Woken(Missile __instance) { if (__instance.definition != null && __instance.definition.jsonKey == "BlueThunder_Tether") __instance.gameObject.AddComponent<Tether>(); }
    [HarmonyPrefix, HarmonyPatch(typeof(OpticalSeeker), nameof(OpticalSeeker.Initialize))]
    static bool Begin(OpticalSeeker __instance) => !Tether.flying.ContainsKey(__instance);
    [HarmonyPrefix, HarmonyPatch(typeof(OpticalSeeker), nameof(OpticalSeeker.Seek))]
    static bool Seek(OpticalSeeker __instance) { if (!Tether.flying.TryGetValue(__instance, out var t)) return true; t.Steer(); return false; }
    [HarmonyPrefix, HarmonyPatch(typeof(OpticalSeeker), nameof(OpticalSeeker.GetSeekerType))]
    static bool Kind(OpticalSeeker __instance, ref string __result) { if (!Tether.flying.ContainsKey(__instance)) return true; __result = "Wire"; return false; }
}

// The host hears a player's view here, before the game passes it on. The method's full name ends in a number that changes with the game's network code.
[HarmonyPatch]
static class TetherHeard
{
    static System.Reflection.MethodBase TargetMethod() => AccessTools.GetDeclaredMethods(typeof(Aircraft)).Find(m => m.Name.StartsWith("UserCode_CmdSetTurretVector"));
    [HarmonyPostfix]
    static void Heard(Aircraft __instance, byte weaponStationIndex, Vector3Compressed direction) { if (weaponStationIndex < __instance.weaponStations.Count && Tether.Fits(__instance.weaponStations[weaponStationIndex]) && NetworkFloatHelper.Validate(direction, false, null)) Tether.Told(__instance, direction.Decompress()); }
}
