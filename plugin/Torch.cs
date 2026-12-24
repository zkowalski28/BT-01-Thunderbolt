using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

// The FB-3 Torch. One of the game's own bombs, without fins, so it tumbles; where it bursts it leaves a strip of burning fuel along the way it was going.
// The burst reaches every player through the game, and everyone draws their own flames from it. Only the host's fire hurts.
public class Torch : MonoBehaviour
{
    Missile missile; Vector3 last, going; float age; Vector3 spin;
    void Awake() { missile = GetComponent<Missile>(); last = transform.position; }
    void FixedUpdate()
    {
        var step = transform.position - last; last = transform.position; age += Time.fixedDeltaTime; if (step.sqrMagnitude > 1e-6f && step.sqrMagnitude < 400f) going = step / Time.fixedDeltaTime;
        if (missile == null || missile.disabled || missile.rb == null || !NetworkManagerNuclearOption.i.Server.Active || age < .35f) return;
        if (spin == Vector3.zero) spin = transform.right * 3.4f + transform.up * Random.Range(-.7f, .7f); missile.rb.angularVelocity = spin;
    }
    public void Burst(Vector3 at) => FireStrip.Light(transform.Find("flames"), at, going, missile.ownerID);
}

public class FireStrip : MonoBehaviour
{
    const int Points = 12; const float Step = 6f, Burn = 22f, Reach = 5.5f, Tick = .5f, Heat = 22f, Armored = 12f, Flying = 8f;
    static readonly Collider[] near = new Collider[256]; readonly HashSet<IDamageable> hot = new HashSet<IDamageable>(); readonly HashSet<string> names = new HashSet<string>();
    readonly List<(Transform t, float from)> fires = new List<(Transform, float)>(); PersistentID dealer; float age, next; bool dying; Light[] lights; float[] bright; AudioSource roar; float loud;

    public static void Light(Transform flames, Vector3 at, Vector3 going, PersistentID dealer)
    {
        if (flames == null) return; var f = new GameObject("BlueThunder_FireStrip").AddComponent<FireStrip>(); f.transform.SetParent(Datum.origin, false); f.transform.position = at; f.dealer = dealer;
        var way = Vector3.ProjectOnPlane(going, Vector3.up); float speed = way.magnitude; way = speed > 1f ? way / speed : Vector3.forward; var side = Vector3.Cross(Vector3.up, way); float step = Mathf.Lerp(2.6f, Step, speed / 45f); var lamps = new List<Light>(); int wet = 0; // a slow drop makes a pool, a fast one a strip
        for (int i = 0; i < Points; i++)
        {
            var p = at + way * ((i - 1) * step) + side * (((i * 7) % 5 - 2) * 1.7f); var sea = WaterManager.GetPositionOnWater(p);
            if (Physics.Raycast(p + Vector3.up * 12f, Vector3.down, out var hit, 40f, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore) && hit.point.y > sea.y) p = hit.point; else if (p.y - sea.y < 25f) { p = sea; wet++; } else continue;
            var o = Instantiate(flames.gameObject, f.transform); o.transform.SetPositionAndRotation(p, Quaternion.identity); o.transform.localScale = Vector3.one * (.75f + .35f * ((i * 5) % 7) / 6f); f.fires.Add((o.transform, i * step / Mathf.Max(speed, 20f)));
            foreach (var q in o.GetComponentsInChildren<ParticleSystem>(true)) { var main = q.main; main.simulationSpace = ParticleSystemSimulationSpace.Custom; main.customSimulationSpace = Datum.origin; if (q.name == "smoke") { if (i % 4 == 1) { main.startSizeMultiplier *= .4f; main.startLifetimeMultiplier *= .5f; } else Destroy(q.gameObject); } }
            foreach (var l in o.GetComponentsInChildren<Light>(true)) if (i % 4 == 1) lamps.Add(l); else Destroy(l.gameObject); foreach (var a in o.GetComponentsInChildren<AudioSource>(true)) if (i == Points / 2) f.roar = a; else Destroy(a.gameObject);
        }
        f.lights = lamps.ToArray(); f.bright = System.Array.ConvertAll(f.lights, l => l.intensity); if (f.roar != null) { f.loud = f.roar.volume; f.roar.outputAudioMixerGroup = SoundManager.i.EffectsMixer; }
        BlueThunderPlugin.Log.LogInfo($"torch burns: {f.fires.Count} fires over {step * (Points - 1):f0} m, {wet} on water");
    }
    void Update()
    {
        age += Time.deltaTime; foreach (var (t, from) in fires) if (t != null && !t.gameObject.activeSelf && age >= from && !dying) t.gameObject.SetActive(true);
        float dim = Mathf.Clamp01((Burn + 3f - age) / 5f); for (int i = 0; i < lights.Length; i++) if (lights[i] != null) lights[i].intensity = bright[i] * dim * (.7f + .5f * Mathf.PerlinNoise(i * 9f, Time.time * 4f)); if (roar != null) roar.volume = loud * dim;
        if (!dying && age > Burn) { dying = true; foreach (var p in GetComponentsInChildren<ParticleSystem>()) p.Stop(true, ParticleSystemStopBehavior.StopEmitting); BlueThunderPlugin.Log.LogInfo("torch burnt out, it touched: " + (names.Count == 0 ? "nothing" : string.Join(", ", names))); Destroy(gameObject, 25f); }
        if (dying || age < next || !NetworkManagerNuclearOption.i.Server.Active) return; next = age + Tick; hot.Clear();
        foreach (var (t, from) in fires) { if (t == null || age < from) continue; int n = Physics.OverlapSphereNonAlloc(t.position + Vector3.up * 1.5f, Reach, near, PhysicsLayers.OnlySolid, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) { var d = near[i].GetComponentInParent<IDamageable>(); if (d != null) hot.Add(d); } }
        foreach (var d in hot) { var u = d.GetUnit(); if (u is Missile) continue; if (u != null) names.Add(u.unitName); d.TakeDamage(0, 0, 1, u is Aircraft ? Flying : d.GetArmorProperties().pierceArmor > 300f ? Armored : Heat, 0, dealer); }
    }
}

[HarmonyPatch]
static class TorchPatches
{
    [HarmonyPostfix, HarmonyPatch(typeof(Missile), nameof(Missile.Awake))]
    static void Woken(Missile __instance) { if (__instance.definition != null && __instance.definition.jsonKey == "BlueThunder_Torch") __instance.gameObject.AddComponent<Torch>(); }
    [HarmonyPrefix, HarmonyPatch(typeof(Missile), "UserCode_RpcDetonate_897349600")]
    static void Burst(Missile __instance, Unit relativeUnit, bool useUnit, Vector3 pos, bool armed) { if (armed && __instance.TryGetComponent<Torch>(out var t)) t.Burst(useUnit && relativeUnit != null ? relativeUnit.transform.TransformPoint(pos) : new GlobalPosition(pos.x, pos.y, pos.z).ToLocalPosition()); }
}
