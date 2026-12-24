using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

// The BM-6 Drifter: a mine for the air. It falls clear of the helicopter, fills a balloon and stays at that height, drifting with the wind, until an enemy aircraft comes past.
// Like the ground mines it is one of the game's own bombs with its fuses asleep. The host flies it and sets it off; every player's game blows up its own balloon.
public class Drifter : MonoBehaviour
{
    public const float Reach = 16f, Wake = 3f, Life = 240f, Fill = 1.6f; const float Blow = 1.3f, Floor = 7f;
    static readonly List<Unit> all = new List<Unit>(); static readonly Dictionary<Aircraft, float> served = new Dictionary<Aircraft, float>(); // one mine at a time for each aircraft, the others keep hanging
    readonly List<Aircraft> near = new List<Aircraft>();
    Missile missile; Transform balloon; float age, next, height, seed; bool let, full;

    void Awake() { missile = GetComponent<Missile>(); balloon = transform.Find("balloon"); balloon.gameObject.SetActive(false); seed = Random.value * 10; }
    void Update()
    {
        if (full || age < Fill || missile == null || missile.disabled) return; float t = (age - Fill) / Blow;
        if (!balloon.gameObject.activeSelf) { balloon.gameObject.SetActive(true); if (TryGetComponent<AudioSource>(out var s) && s.clip != null) { s.outputAudioMixerGroup = SoundManager.i.EffectsMixer; s.Play(); } BlueThunderPlugin.Log.LogInfo("drifter fills its balloon"); }
        float k = Mathf.SmoothStep(.08f, 1, t); balloon.localScale = new Vector3(k, Mathf.SmoothStep(.25f, 1, t * 1.4f), k); full = t >= 1;
    }
    void FixedUpdate()
    {
        if (missile == null || missile.disabled || missile.rb == null) return; float dt = Time.fixedDeltaTime; age += dt;
        if (!let && age > 6f) { let = true; if (UnitRegistry.TryGetUnit(missile.ownerID, out var from)) from.DeregisterMissile(missile); }
        if (!NetworkManagerNuclearOption.i.Server.Active || age < Fill) return;
        if (WaterManager.IsUnderWater(transform.position)) { Gone("sank"); return; } if (age > Life) { Gone("gave up"); return; }
        var rb = missile.rb; if (height == 0) { rb.useGravity = false; height = transform.GlobalPosition().y; if (Physics.Raycast(transform.position, Vector3.down, out var low, Floor, PhysicsLayers.StaticsMask)) height += Floor - low.distance; }
        // hangs under the balloon: the wind carries it, the balloon holds the height, and it swings a little
        var wind = NetworkSceneSingleton<LevelInfo>.i.GetWind(transform.GlobalPosition()); float grip = Mathf.Clamp01((age - Fill) / Blow); var want = new Vector3(wind.x, Mathf.Clamp((height - transform.GlobalPosition().y) * .6f, -3f, 3f), wind.z);
        rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, want, 1 - Mathf.Exp(-(.5f + 2.5f * grip) * dt)); rb.angularVelocity = Vector3.zero; rb.MoveRotation(Quaternion.Slerp(rb.rotation, Quaternion.Euler(Mathf.Sin(age * 1.1f + seed) * 4f, seed * 36f + age * 5f, Mathf.Cos(age * .8f + seed) * 4f), 1 - Mathf.Exp(-3f * dt)));
        if (age < Wake) return;
        if (Time.time > next) { next = Time.time + .2f; near.Clear(); BattlefieldGrid.GetUnitsInRangeNonAlloc(transform.GlobalPosition(), 500f, all); foreach (var u in all) if (u is Aircraft a && !a.disabled && a.NetworkHQ != null && a.NetworkHQ != missile.NetworkHQ) near.Add(a); }
        foreach (var a in near)
        {
            if (a == null || a.disabled || a.rb == null || a.radarAlt < 2f || served.TryGetValue(a, out float last) && Time.time >= last && Time.time < last + .12f) continue; var d = a.transform.position - transform.position; float far = d.magnitude; if (far > Reach + Mathf.Min(a.maxRadius, 10f) * .5f) continue;
            var v = a.rb.linearVelocity - rb.linearVelocity; if (far > 7f && Vector3.Dot(d, v) < -v.sqrMagnitude * dt) continue; // still coming closer: wait for the best moment
            BlueThunderPlugin.Log.LogInfo($"drifter goes off {far:f1} m from {a.unitName}"); served[a] = Time.time; missile.Arm(); missile.Detonate(-d.normalized, false, false); return;
        }
    }
    void Gone(string why) { BlueThunderPlugin.Log.LogInfo("drifter " + why); missile.Networkdisabled = true; enabled = false; Destroy(gameObject, .1f); }
}

static class DrifterPatches
{
    [HarmonyPostfix, HarmonyPatch(typeof(Missile), nameof(Missile.Awake))]
    static void Woken(Missile __instance) { if (__instance.definition != null && __instance.definition.jsonKey == "BlueThunder_Drifter") __instance.gameObject.AddComponent<Drifter>(); }
}
