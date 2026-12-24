using System.Linq;
using HarmonyLib;
using UnityEngine;

// A fire bottle in each engine bay. When the engine or the fuel tank in that bay burns, the bottle goes off after three seconds: a white cloud, the flames die, the smoke fades.
// The game's own tank fire never stops: it eats the sections around it until the bay breaks away. One bottle per side stops one such fire; a tank set alight again burns as in the stock game.
// Every player's game sees the same engine failure or tank fire, so each works out the bottle by itself. The burning damage is dealt by the host alone, so only there does stopping it count.
public class FireBottles : MonoBehaviour
{
    const float Wait = 3f;
    static readonly AccessTools.FieldRef<TurbineEngine, bool> runs = AccessTools.FieldRefAccess<TurbineEngine, bool>("operable");
    static readonly AccessTools.FieldRef<TurbineEngine, Transform> seat = AccessTools.FieldRefAccess<TurbineEngine, Transform>("failureTransform");
    static readonly AccessTools.FieldRef<FuelTank, bool> alight = AccessTools.FieldRefAccess<FuelTank, bool>("onFire");
    static readonly AccessTools.FieldRef<FuelTank, float> heat = AccessTools.FieldRefAccess<FuelTank, float>("fireIntensity");
    static readonly AccessTools.FieldRef<FuelTank, DamageParticles> flames = AccessTools.FieldRefAccess<FuelTank, DamageParticles>("fireParticles");
    static readonly AccessTools.FieldRef<FuelTank, GameObject> spawned = AccessTools.FieldRefAccess<FuelTank, GameObject>("fireEffectSpawn");
    static readonly AccessTools.FieldRef<DamageParticles, float> clock = AccessTools.FieldRefAccess<DamageParticles, float>("time");
    class Bay { public string side; public TurbineEngine engine; public FuelTank tank; public float burning, heat; public bool used, again, doused; }
    Aircraft aircraft; Bay[] bays; public bool Burning => bays != null && bays.Any(b => b.burning > 0 && !b.doused);

    void Awake()
    {
        aircraft = GetComponent<Aircraft>(); var engines = GetComponentsInChildren<TurbineEngine>(true); var tanks = GetComponentsInChildren<FuelTank>(true); // before the sections come apart into bodies of their own
        bays = new[] { "L", "R" }.Select(s => new Bay { side = s == "L" ? "Left" : "Right", engine = engines.FirstOrDefault(e => e.name == "engine_" + s), tank = tanks.FirstOrDefault(t => t.name == "weaponbay_" + s) }).ToArray();
        foreach (var b in bays) { if (b.tank != null) b.heat = heat(b.tank); if (b.engine == null || b.tank == null) BlueThunderPlugin.Log.LogWarning($"fire bottle {b.side}: engine {b.engine != null}, tank {b.tank != null}"); }
    }
    void Update()
    {
        foreach (var b in bays)
        {
            bool tank = b.tank != null && alight(b.tank);
            if (b.used)
            {
                // the first fire's damage loop still ticks at zero; a second fire adds another loop, so each deals half
                if (b.doused && !b.again && tank) { b.again = true; heat(b.tank) = b.heat / 2; }
                continue;
            }
            bool engine = b.engine != null && !runs(b.engine); if (!tank && !engine) continue;
            b.burning += Time.deltaTime; if (b.burning < Wait) continue; b.used = true; if (aircraft.disabled) continue;
            bool any = false; if (engine) { var at = seat(b.engine); var f = at != null ? at.GetComponentInChildren<DamageParticles>() : null; if (f != null) { Out(f, true); any = true; } }
            if (tank) { var f = flames(b.tank); if (f != null) Out(f, false); any = true; b.doused = true; heat(b.tank) = 0; alight(b.tank) = false; spawned(b.tank) = null; }
            if (!any) continue;
            BlueThunderPlugin.Log.LogInfo($"fire bottle {b.side} used on {(tank ? "tank" : "engine")}, flames out"); if (GameManager.IsLocalAircraft(aircraft)) SceneSingleton<AircraftActionsReport>.i?.ReportText($"{b.side} fire bottle used", 4f);
        }
    }
    static void Out(DamageParticles fire, bool smoulders)
    {
        var all = fire.GetComponentsInChildren<ParticleSystem>(); var smoke = all.FirstOrDefault(p => p.name.Contains("Smoke"));
        if (smoke != null)
        {
            // the cloud is the fire's own smoke once more, white and short
            var c = Instantiate(smoke, smoke.transform.position, smoke.transform.rotation, fire.transform.parent); c.name = "bottle_cloud"; c.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = c.main; m.loop = false; m.duration = 1.4f; m.startColor = new ParticleSystem.MinMaxGradient(new Color(.95f, .97f, 1f, .75f)); m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.6f); m.startSize = new ParticleSystem.MinMaxCurve(1.3f, 2.4f); m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f); m.stopAction = ParticleSystemStopAction.Destroy; var e = c.emission; e.rateOverTime = 45f; c.Play();
        }
        foreach (var p in all) if (p != smoke || !smoulders) p.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        clock(fire) = 1000f; // the stock effect now thinks it is past its end and fades its smoke out by itself
        foreach (var l in fire.GetComponentsInChildren<Light>()) l.enabled = false;
    }
}
