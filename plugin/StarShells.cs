using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

// A parachute flare. Leaves the pod level, clears the rotor, climbs on its rocket, then opens a parachute and burns as it drifts down.
// Everyone's game flies its own copy. The host puts enemies in its light on the team's map.
public class StarShell : MonoBehaviour
{
    public const float Burn = 45f, Lit = 450f; const float Sink = 5.5f, Climb = 2.4f;
    static readonly List<StarShell> burning = new List<StarShell>(); public static int Burning => burning.Count;
    Vector3 v; float age, open = -1, next, puff, reward, seed, left = Burn; Aircraft from; FactionHQ side; Transform chute, body; Light lamp; ParticleSystem glow, trail; float full; int most; bool down;

    public void Launch(Aircraft a, Vector3 forward, Vector3 speed)
    {
        from = a; side = a.NetworkHQ; v = speed + forward * 95f; seed = Random.value * 10; var all = GetComponentsInChildren<Transform>(true); chute = all.First(t => t.name == "chute"); body = all.First(t => t.name == "body"); lamp = GetComponentInChildren<Light>(true); full = lamp.intensity; lamp.enabled = false;
        glow = all.First(t => t.name == "glow").GetComponent<ParticleSystem>(); trail = all.First(t => t.name == "smokeTrail").GetComponent<ParticleSystem>(); foreach (var p in new[] { glow, trail }) { var m = p.main; m.simulationSpace = ParticleSystemSimulationSpace.Custom; m.customSimulationSpace = Datum.origin; }
        glow.Stop(); chute.gameObject.SetActive(false); transform.rotation = Quaternion.LookRotation(v);
    }
    void Update()
    {
        float dt = Time.deltaTime; age += dt; var level = NetworkSceneSingleton<LevelInfo>.i; var wind = level != null ? level.GetWind(transform.GlobalPosition()) : Vector3.zero;
        if (!down)
        {
            if (open < 0)
            {
                bool rocket = age > .45f && age < .45f + Climb; v += Vector3.down * 9.81f * dt; v -= v.normalized * v.sqrMagnitude * .0012f * dt; if (rocket) { v += (Vector3.up * 34f - Vector3.ProjectOnPlane(v, Vector3.up) * .12f) * dt; Puff(dt, .02f); }
                transform.rotation = Quaternion.LookRotation(v); if (age > .45f + Climb && (v.y < 6f || age > 9f)) Open();
            }
            else
            {
                float t = age - open; chute.localScale = Vector3.one * Mathf.SmoothStep(.1f, 1f, t / .9f) * 1.7f; v = Vector3.Lerp(v, wind + Vector3.down * Sink, 1 - Mathf.Exp(-2.2f * dt));
                transform.rotation = Quaternion.Euler(Mathf.Sin(age * .9f + seed) * 9f, seed * 36f + age * 6f, Mathf.Cos(age * .7f + seed) * 9f); Puff(dt, .5f);
            }
            var step = v * dt; if (Physics.Linecast(transform.position, transform.position + step * 1.05f, out var hit, PhysicsLayers.StaticsMask)) Land(hit.point + hit.normal * .15f); else transform.position += step; if (WaterManager.IsUnderWater(transform.position)) { Land(transform.position); left = Mathf.Min(left, .5f); }
        }
        if (open < 0) return; left -= dt; float bright = Mathf.Clamp01((age - open) / .8f) * Mathf.Clamp01(left / 3f) * (.9f + .1f * Mathf.PerlinNoise(age * 9f, seed)); lamp.intensity = full * bright;
        if (Time.time > next && left > 2f) { next = Time.time + 2f; Look(); }
        if (left <= 0) { BlueThunderPlugin.Log.LogInfo($"star shell out after {age:f0} s"); burning.Remove(this); Destroy(gameObject); }
    }
    void Puff(float dt, float every) { puff += dt; if (puff < every) return; puff = 0; var e = new ParticleSystem.EmitParams { position = transform.GlobalPosition().AsVector3(), velocity = v * .1f + Random.insideUnitSphere * 1.5f, startColor = new Color(1, 1, 1, open < 0 ? .35f : .12f), startSize = open < 0 ? 1.6f : 1.1f, startLifetime = open < 0 ? 5f : 7f }; trail.Emit(e, 1); }
    void Open() { open = age; burning.Add(this); chute.gameObject.SetActive(true); body.localRotation = Quaternion.Euler(-90, 0, 0); lamp.enabled = true; glow.Play(); BlueThunderPlugin.Log.LogInfo($"star shell open after {age:f1} s, {Vector3.Distance(transform.position, from != null ? from.transform.position : transform.position):f0} m out"); }
    void Land(Vector3 at) { if (open < 0) Open(); down = true; transform.position = at; chute.gameObject.SetActive(false); left = Mathf.Min(left, 8f); BlueThunderPlugin.Log.LogInfo($"star shell down after {age:f0} s"); }
    void OnDestroy() => burning.Remove(this);

    static readonly List<Unit> near = new List<Unit>(100);
    void Look()
    {
        if (side == null) return; BattlefieldGrid.GetUnitsInRangeNonAlloc(transform.GlobalPosition(), Lit, near); int seen = 0; bool host = NetworkManagerNuclearOption.i.Server.Active; var player = from != null ? from.GetPlayer() : null;
        foreach (var u in near)
        {
            if (u == null || u.disabled || u.NetworkHQ == null || u.NetworkHQ == side || Vector3.Distance(transform.position, u.transform.position) > Lit || Physics.Linecast(transform.position, u.transform.position + Vector3.up * 2.5f, PhysicsLayers.StaticsMask)) continue;
            seen++; if (!host) continue; if (player != null) reward += Ears.Worth(side, u); side.RpcUpdateTrackingInfo(u.persistentID);
        }
        if (host && player != null && reward > 1f) { side.ReportReconAction(player, reward); reward = 0; }
        if (seen > most) { most = seen; BlueThunderPlugin.Log.LogInfo($"star shell shows {seen}"); if (from != null && GameManager.IsLocalAircraft(from)) SceneSingleton<AircraftActionsReport>.i?.ReportText($"Flare shows {seen}", 4f); }
    }
}

// The pod's trigger. It is built on the game's airshow flare pod, which never runs out; ours are counted: seven flares, eight smoke shells or four nets.
[HarmonyPatch]
static class StarPods
{
    static bool Smoke(Weapon w) => w.info.name.StartsWith("BlueThunder_Smoke"); static bool Net(Weapon w) => w.info.name.StartsWith("BlueThunder_Snare"); static int Load(Weapon w) => Net(w) ? 4 : Smoke(w) ? 8 : 7; static bool Ours(Weapon w) => w is SpecialFlareEjector && w.info != null && (w.info.name.StartsWith("BlueThunder_Star") || Smoke(w) || Net(w));
    [HarmonyPrefix, HarmonyPatch(typeof(SpecialFlareEjector), nameof(SpecialFlareEjector.Fire))]
    static bool Fire(SpecialFlareEjector __instance, WeaponStation weaponStation, ref float ___lastEjectionTime, float ___ejectionInterval, GameObject ___flarePrefab)
    {
        if (!Ours(__instance)) return true; var a = __instance.attachedUnit as Aircraft; if (a == null || a.disabled || !__instance.IsAttached() || __instance.ammo <= 0 || Time.timeSinceLevelLoad - ___lastEjectionTime < ___ejectionInterval) return false;
        ___lastEjectionTime = Time.timeSinceLevelLoad; __instance.ammo--; weaponStation.UpdateLastFired(1); weaponStation.Updated(); Show(__instance); var mouth = __instance.ejectionPoint; var o = NetworkSceneSingleton<Spawner>.i.SpawnLocal(___flarePrefab, Datum.origin); o.transform.position = mouth.position; o.SetActive(true);
        var speed = a.rb != null ? a.rb.linearVelocity : Vector3.zero; if (Smoke(__instance)) {
            // the shells fan out: the left pod sends its own to the left and the right pod to the right, each a little further out than the last, so a few of them make a wall
            o.AddComponent<SmokeShell>().Launch(Way(a, mouth, __instance.ammo + 1), speed);
        } else if (Net(__instance)) o.AddComponent<SnareShell>().Launch(a, Aside(a, mouth), speed, __instance.info.name.StartsWith("BlueThunder_SnareCord")); else o.AddComponent<StarShell>().Launch(a, mouth.forward, speed); var s = __instance.GetComponent<AudioSource>(); if (s != null && s.clip != null) s.PlayOneShot(s.clip, 1f); return false;
    }
    static Vector3 Way(Aircraft a, Transform mouth, int left) => Quaternion.AngleAxis((a.transform.InverseTransformPoint(mouth.position).x < 0 ? -1 : 1) * (4.5f + 9f * ((8 - left) % 4)), a.transform.up) * mouth.forward;
    // the two pods throw their nets side by side
    static Vector3 Aside(Aircraft a, Transform mouth) => Quaternion.AngleAxis((a.transform.InverseTransformPoint(mouth.position).x < 0 ? -1 : 1) * 1.6f, a.transform.up) * mouth.forward;
    // For the sight: where the next smoke shell or net of this pod will burst.
    public static bool NextSmoke(Aircraft a, Weapon w, out Vector3 at)
    {
        at = default; if (!(w is SpecialFlareEjector e) || e.info == null || !(Smoke(e) || Net(e)) || e.ammo <= 0 || !e.IsAttached() || a.rb == null) return false; at = Net(e) ? SnareShell.Predict(e.ejectionPoint.position, Aside(a, e.ejectionPoint), a.rb.linearVelocity) : SmokeShell.Predict(e.ejectionPoint.position, Way(a, e.ejectionPoint, e.ammo), a.rb.linearVelocity); return true;
    }
    static void Show(Weapon w) { foreach (Transform t in w.transform.parent) if (t.name.StartsWith("star_")) t.gameObject.SetActive(int.Parse(t.name.Substring(5)) < w.ammo); }
    [HarmonyPostfix, HarmonyPatch(typeof(Weapon), nameof(Weapon.GetFullAmmo))] static void Full(Weapon __instance, ref int __result) { if (Ours(__instance)) __result = Load(__instance); }
    [HarmonyPostfix, HarmonyPatch(typeof(Weapon), nameof(Weapon.GetAmmoTotal))] static void Total(Weapon __instance, ref int __result) { if (Ours(__instance)) __result = __instance.ammo; }
    [HarmonyPostfix, HarmonyPatch(typeof(Weapon), nameof(Weapon.GetAmmoLoaded))] static void Loaded(Weapon __instance, ref int __result) { if (Ours(__instance)) __result = __instance.ammo; }
    [HarmonyPostfix, HarmonyPatch(typeof(Weapon), nameof(Weapon.SetAmmoLevel))] static void Level(Weapon __instance, float ratio) { if (Ours(__instance)) { __instance.ammo = Mathf.RoundToInt(Load(__instance) * ratio); Show(__instance); } }
    [HarmonyPostfix, HarmonyPatch(typeof(Weapon), nameof(Weapon.Rearm))] static void Refill(Weapon __instance, int ammoToRearm) { if (Ours(__instance)) { __instance.ammo = Mathf.Min(Load(__instance), __instance.ammo + Mathf.Max(0, ammoToRearm)); Show(__instance); } }
}
