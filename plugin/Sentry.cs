using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

// The SG-2 Sentry: a gun that guards the place it is dropped on. Like the mines it is one of the game's own bombs with its fuses asleep, so everyone sees it fall and stand.
// The host brings it down under its parachute and stands it up. Every player's game then unfolds, aims and fires its own copy with the game's own bullets; only the host's bullets hurt.
public class Sentry : MonoBehaviour
{
    public const float Reach = 900f, Life = 600f, Sink = 9f, Half = .62f; const int Rounds = 240, Burst = 10; const float Rate = .075f /* s between shots */, Rest = .9f, Turn = 150f, Tip = 110f, Open = .45f, Unfold = 2.6f, Thick = 3f;
    static readonly AccessTools.FieldRef<BulletSim, List<BulletSim.Bullet>> flying = AccessTools.FieldRefAccess<BulletSim, List<BulletSim.Bullet>>("bullets");
    static readonly List<Unit> near = new List<Unit>(100);
    Missile missile; Gun works; WeaponInfo shot; BulletSim sim; Unit shooter, prey; Transform up, head, gun, mouth, chute; readonly Transform[] legs = new Transform[3], covers = new Transform[2]; readonly float[] spread = { 111f, 111f, 111f }; AudioSource start, loop, end; ParticleSystem[] flash; Light lamp;
    float age, stood = -1, still, look, fired, rest, yaw, pitch = -90; int rounds = Rounds, burst, told; bool let, sound; Vector3 last;
    static bool Host => NetworkManagerNuclearOption.i.Server.Active;

    void Awake()
    {
        missile = GetComponent<Missile>(); up = transform.Find("up"); head = up.Find("head"); gun = head.Find("gun"); mouth = gun.Find("muzzle"); chute = transform.Find("chute"); chute.gameObject.SetActive(false); lamp = head.Find("lamp").GetComponent<Light>(); lamp.range = .5f; lamp.intensity = .12f; works = transform.Find("works").GetComponent<Gun>(); shot = works.info;
        for (int i = 0; i < 3; i++) legs[i] = up.Find("side" + i + "/leg"); for (int i = 0; i < 2; i++) covers[i] = up.Find("cover" + i); start = mouth.Find("sound_start").GetComponent<AudioSource>(); loop = mouth.Find("sound_loop").GetComponent<AudioSource>(); end = mouth.Find("sound_end").GetComponent<AudioSource>(); flash = mouth.GetComponentsInChildren<ParticleSystem>(true); last = transform.position;
    }
    void FixedUpdate()
    {
        if (missile == null || missile.disabled || missile.rb == null) { Quiet(); return; } float dt = Time.fixedDeltaTime; age += dt;
        if (!let && age > 6f) { let = true; if (UnitRegistry.TryGetUnit(missile.ownerID, out var from)) from.DeregisterMissile(missile); }
        if (stood < 0) { Fall(dt); return; } if (guest) Hold();
        float t = age - stood; if (t < Unfold) return; if (Host && t > Life) { Gone("done"); return; } if (rounds <= 0) { Quiet(); if (Host && Time.time - fired > 20f) Gone("empty"); return; }
        if (Time.time > look) { look = Time.time + .35f; Watch(); } Aim(dt);
    }
    void Fall(float dt)
    {
        var rb = missile.rb; if (age > Open && !chute.gameObject.activeSelf) chute.gameObject.SetActive(true);
        if (Host)
        {
            if (WaterManager.IsUnderWater(transform.position)) { Gone("sank"); return; }
            if (age > Open) { var v = rb.linearVelocity; rb.linearVelocity -= Vector3.ClampMagnitude(v * v.magnitude * (9.81f / (Sink * Sink)) * dt * Mathf.Clamp01((age - Open) * 1.5f), v.magnitude * .2f); rb.angularVelocity = Vector3.zero; if (v.sqrMagnitude > 4f) rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(v, rb.rotation * Vector3.up), 120f * dt)); }
            bool low = Physics.Raycast(transform.position, Vector3.down, out var ground, Half + .25f + Mathf.Max(0, -rb.linearVelocity.y) * dt * 2, PhysicsLayers.StaticsMask); if (!low && age < 60f) { if (rb.linearVelocity.sqrMagnitude > .3f || age < 2f) return; if (!Physics.Raycast(transform.position + Vector3.up, Vector3.down, out ground, 6f, PhysicsLayers.StaticsMask)) return; }
            Pose(ground.collider != null, ground.point, ground.normal, out var at, out var turn); rb.linearVelocity = rb.angularVelocity = Vector3.zero; rb.isKinematic = true; transform.SetPositionAndRotation(at, turn); Stand(); return;
        }
        still = (transform.position - last).sqrMagnitude < 1e-4f && age > 1.5f ? still + dt : 0; last = transform.position; if (still < .4f) return; // on the other computers: it no longer moves
        // the way it stands is not sent to them, so they work it out from the same ground
        bool found = Physics.Raycast(transform.position + Vector3.up, Vector3.down, out var floor, 4f, PhysicsLayers.StaticsMask); Pose(found, floor.point, floor.normal, out var where, out var how); own = up.localRotation; upAt = up.localPosition; standAt = where.ToGlobalPosition(); standTurn = how; guest = true; Hold(); Stand();
    }
    void Pose(bool found, Vector3 point, Vector3 normal, out Vector3 at, out Quaternion turn)
    {
        var lean = Vector3.RotateTowards(Vector3.up, found ? normal : Vector3.up, 5f * Mathf.Deg2Rad, 0); var go = missile.startingVelocity; var face = Vector3.ProjectOnPlane(go.x * go.x + go.z * go.z > 9f ? go : Vector3.forward, lean);
        at = (found ? point : transform.position - lean * Half) + lean * Half; turn = Quaternion.LookRotation(-lean, face.normalized);
    }
    Quaternion own, standTurn; Vector3 upAt; GlobalPosition standAt; bool guest;
    void Hold() { up.SetPositionAndRotation(standAt.ToLocalPosition() + standTurn * upAt, standTurn * own); }
    void LateUpdate() { if (guest) Hold(); }
    void Stand()
    {
        stood = age; chute.SetParent(Datum.origin, true); Destroy(chute.gameObject, 5f); foreach (var c in covers) { c.SetParent(Datum.origin, true); Destroy(c.gameObject, 9f); } yaw = 0;
        // each leg reaches for the ground on its own side, so it stands upright on a slope
        for (int i = 0; i < 3; i++) { var hinge = legs[i].parent; float out_ = .51f; for (int n = 0; n < 3; n++) { var over = hinge.TransformPoint(0, .8f, out_); if (!Physics.Raycast(over, -up.up, out var floor, 1.6f, PhysicsLayers.StaticsMask)) break; float drop = Mathf.Clamp((.165f - (.8f - floor.distance)) / .43f, -.55f, .93f); spread[i] = 90f + Mathf.Asin(drop) * Mathf.Rad2Deg - 1.5f; out_ = .112f + .43f * Mathf.Sqrt(1 - drop * drop); } }
        BlueThunderPlugin.Log.LogInfo($"sentry stands after {age:f1} s, {Vector3.Angle(up.up, Vector3.up):f0} degrees off upright"); if (UnitRegistry.TryGetUnit(missile.ownerID, out var from) && from is Aircraft a && GameManager.IsLocalAircraft(a)) SceneSingleton<AircraftActionsReport>.i?.ReportText("Sentry in place", 4f);
    }
    // the nearest enemy it can see and hurt
    void Watch()
    {
        if (prey != null && Good(prey) && Sees(prey)) return; Unit best = null; float least = Reach; BattlefieldGrid.GetUnitsInRangeNonAlloc(transform.GlobalPosition(), Reach, near);
        foreach (var u in near) { if (!Good(u)) continue; float far = Vector3.Distance(u.transform.position, transform.position); if (far < least && Sees(u)) { least = far; best = u; } }
        if (best != null && best != prey) { BlueThunderPlugin.Log.LogInfo($"sentry sees {best.unitName} at {least:f0} m"); if (Host && missile.NetworkHQ != null) missile.NetworkHQ.RpcUpdateTrackingInfo(best.persistentID); } prey = best;
    }
    bool Good(Unit u) => u != null && !u.disabled && u.NetworkHQ != null && u.NetworkHQ != missile.NetworkHQ && (u is GroundVehicle || u is Aircraft) && u.definition.armorTier <= Thick && (u.transform.position - transform.position).sqrMagnitude < Reach * Reach;
    static Vector3 Middle(Unit u) => u is GroundVehicle ? u.transform.position + u.transform.up * Mathf.Clamp(u.definition.height * .35f, .5f, 1.4f) : u.transform.position;
    bool Sees(Unit u) { var a = gun.position; var b = Middle(u); return !Physics.Linecast(a, b, out var hit, PhysicsLayers.StaticsMask) && !SmokeShell.Between(a, b); }
    void Aim(float dt)
    {
        float wantYaw = Mathf.Sin(age * .35f) * 70f, wantPitch = 0, off = 999; if (prey != null && !prey.disabled)
        {
            // lead and drop, from the flight of the bullet itself
            var d = Middle(prey) - gun.position; var v = prey.rb != null ? prey.rb.linearVelocity : Vector3.zero; float s = d.magnitude, fly = s / shot.muzzleVelocity; for (int i = 0; i < 3; i++) { s = (d + v * fly).magnitude; fly = (Mathf.Exp(shot.dragCoef * s / shot.muzzleVelocity) - 1) / shot.dragCoef; }
            var dir = up.InverseTransformDirection((d + v * fly + Vector3.up * (.5f * 9.81f * shot.gravMult * fly * fly)).normalized); wantYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg; wantPitch = Mathf.Clamp(-Mathf.Asin(dir.y) * Mathf.Rad2Deg, -80f, 14f);
        }
        float slow = prey != null ? 1 : .25f; yaw = Mathf.MoveTowardsAngle(yaw, wantYaw, Turn * slow * dt); pitch = Mathf.MoveTowards(pitch, wantPitch, Tip * dt); head.localRotation = Quaternion.Euler(0, yaw, 0); gun.localRotation = Quaternion.Euler(pitch, 0, 0); if (prey != null) off = Mathf.Max(Mathf.Abs(Mathf.DeltaAngle(yaw, wantYaw)), Mathf.Abs(pitch - wantPitch));
        if (off > 1.5f || Time.time < rest) { if (burst > 0 && off > 6f) { burst = 0; rest = Time.time + .3f; } Quiet(); return; }
        if (Time.time - fired < Rate) return; fired = Time.time; Shoot(); if (++burst >= Burst || rounds <= 0) { burst = 0; rest = Time.time + Rest; }
    }
    void Shoot()
    {
        if (!UnitRegistry.TryGetUnit(missile.ownerID, out var from) || from.disabled) from = missile; if (sim == null || shooter != from) { if (sim != null && flying(sim).Count > 0) { foreach (var b in flying(sim)) b.Remove(); flying(sim).Clear(); } if (sim != null) Destroy(sim.gameObject); shooter = from; sim = BulletSim.Create(from, works, null); }
        rounds--; sim.AddBullet(mouth, mouth.forward * shot.muzzleVelocity, 3f, 3f, rounds % 3 == 0, 1f, new Color(.53f, 16f, .25f), 0, prey); foreach (var p in flash) p.Play(); if (!sound) { sound = true; Play(start); Play(loop); }
        if (told == 0 || rounds == 0) { told++; BlueThunderPlugin.Log.LogInfo(rounds == 0 ? "sentry out of ammunition" : $"sentry opens fire on {prey.unitName}"); }
    }
    static void Play(AudioSource s) { if (s.clip == null) return; s.outputAudioMixerGroup = SoundManager.i.EffectsMixer; s.Play(); }
    void Quiet() { if (!sound) return; sound = false; loop.Stop(); Play(end); }
    void Update()
    {
        if (stood < 0) { if (chute != null && chute.gameObject.activeSelf) { float k = Mathf.Clamp01((age - Open) / .7f) * 1.5f; chute.localScale = new Vector3(.1f + k, .1f + k, 1.5f); } return; }
        float t = age - stood; if (chute != null) { chute.position += (Vector3.down * .7f + Vector3.right * 1.2f) * Time.deltaTime; chute.localScale = Vector3.Scale(chute.localScale, Vector3.one * (1 - .35f * Time.deltaTime)); }
        if (t < 9f) for (int i = 0; i < 2; i++) if (covers[i] != null) { float s = Mathf.Min(t, .5f); if (t < .5f) { covers[i].position += (covers[i].right * 2.2f + Vector3.up * (1.2f - 5f * s)) * Time.deltaTime; covers[i].Rotate(0, 0, -170f * Time.deltaTime, Space.Self); } }
        if (t < Unfold + .2f) { for (int i = 0; i < 3; i++) legs[i].localRotation = Quaternion.Euler(Mathf.SmoothStep(0, spread[i], (t - .5f) / .9f), 0, 0); if (t < Unfold) { pitch = Mathf.SmoothStep(-90f, 0, (t - 1.4f) / 1.1f); gun.localRotation = Quaternion.Euler(pitch, 0, 0); } }
        lamp.enabled = t > Unfold && (rounds > 0 ? Time.time % 2f < .15f : Time.time % .5f < .25f); if (rounds <= 0) lamp.color = Color.red;
    }
    void OnDestroy() { if (chute != null) Destroy(chute.gameObject, 5f); foreach (var c in covers) if (c != null) Destroy(c.gameObject, 5f); if (sim != null) Destroy(sim.gameObject, 5f); }
    void Gone(string why) { BlueThunderPlugin.Log.LogInfo("sentry " + why); missile.Networkdisabled = true; enabled = false; Quiet(); Destroy(gameObject, 1f); }
}

static class SentryPatches
{
    [HarmonyPostfix, HarmonyPatch(typeof(Missile), nameof(Missile.Awake))]
    static void Woken(Missile __instance) { if (__instance.definition != null && __instance.definition.jsonKey == "BlueThunder_Sentry") __instance.gameObject.AddComponent<Sentry>(); }
}
