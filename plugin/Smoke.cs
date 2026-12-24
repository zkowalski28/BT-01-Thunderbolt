using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.Jobs;
using UnityEngine;

// A smoke shell and the cloud it leaves. The shell flies like a thrown stone and bursts where it lands, or after six seconds.
// The game asks one question before an eye, a laser or a heat seeker may see something: is there ground in between? A cloud now counts as ground. Radar is not asked, so it still sees through.
// Everyone's game flies its own copy, like the flares; sightings are the host's business and a player's own.
public class SmokeShell : MonoBehaviour
{
    public const float Radius = 35f, Life = 45f, Fuse = 6f, Grow = 5f, Fade = 9f; const int Puffs = 54;
    static readonly List<SmokeShell> clouds = new List<SmokeShell>(); static readonly HashSet<int> told = new HashSet<int>();
    Vector3 v, heart; float age, burst = -1, puffs; Transform body; ParticleSystem smoke;

    Vector3? mark; static Vector3 Start(Vector3 forward, Vector3 speed) => speed + (forward + Vector3.up * .06f) * 85f; static Vector3 Slow(Vector3 v, float dt) { v += Vector3.down * 9.81f * dt; return v - v.normalized * v.sqrMagnitude * .0006f * dt; }
    // Where a shell fired now would burst: the same flight in coarse steps.
    public static Vector3 Predict(Vector3 p, Vector3 forward, Vector3 speed)
    {
        var v = Start(forward, speed); const float dt = .1f;
        for (float t = 0; t < Fuse; t += dt) { v = Slow(v, dt); var q = p + v * dt; if (Physics.Linecast(p, q, out var hit, PhysicsLayers.StaticsMask)) return hit.point; if (WaterManager.IsUnderWater(q)) return q; p = q; }
        return p;
    }
    public void Launch(Vector3 forward, Vector3 speed)
    {
        mark = Predict(transform.position, forward, speed) - Datum.origin.position; v = Start(forward, speed); var all = GetComponentsInChildren<Transform>(true); body = all.First(t => t.name == "body"); smoke = all.First(t => t.name == "smokeTrail").GetComponent<ParticleSystem>();
        var m = smoke.main; m.simulationSpace = ParticleSystemSimulationSpace.Custom; m.customSimulationSpace = Datum.origin; m.maxParticles = 400; transform.rotation = Quaternion.LookRotation(v);
    }
    float Size => burst < 0 ? 0 : Radius * Mathf.Sqrt(Mathf.Clamp01((age - burst) / Grow)) * Mathf.Clamp01((burst + Life - age) / Fade);
    void Update()
    {
        float dt = Time.deltaTime; age += dt;
        if (burst < 0)
        {
            v = Slow(v, dt); transform.rotation = Quaternion.LookRotation(v); var step = v * dt;
            if (Physics.Linecast(transform.position, transform.position + step * 1.05f, out var hit, PhysicsLayers.StaticsMask)) Burst(hit.point, true); else { transform.position += step; if (WaterManager.IsUnderWater(transform.position)) Burst(transform.position, true); else if (age > Fuse) Burst(transform.position, false); }
            puffs += dt * 40f; while (puffs > 1) { puffs--; Puff(transform.position, v * .05f, 1.2f, 3f, .3f); } return;
        }
        var level = NetworkSceneSingleton<LevelInfo>.i; var wind = level != null ? level.GetWind(transform.GlobalPosition()) * .35f : Vector3.zero; transform.position += wind * dt; float t = age - burst;
        puffs += t < Grow ? dt * Puffs / Grow : 0; while (puffs > 1) { puffs--; var way = Random.insideUnitSphere; way.y = Mathf.Abs(way.y) * .7f; Puff(transform.position + Vector3.up * 3f + way * Mathf.Max(6f, Size * .75f), wind + way * 1.2f, Random.Range(24f, 34f), Life - t, .75f); }
        heart = Vector3.up * 10f; if (t > Life) { clouds.Remove(this); BlueThunderPlugin.Log.LogInfo("smoke cloud gone"); Destroy(gameObject); }
    }
    void Puff(Vector3 at, Vector3 drift, float size, float life, float solid) { float g = Random.Range(.80f, .92f); smoke.Emit(new ParticleSystem.EmitParams { position = at.ToGlobalPosition().AsVector3(), velocity = drift, startColor = new Color(g, g, g, solid), startSize = size, startLifetime = life, rotation = Random.value * 360f }, 1); }
    void Burst(Vector3 at, bool ground) { burst = age; puffs = 14; transform.position = at; transform.rotation = Quaternion.identity; body.gameObject.SetActive(false); clouds.Add(this); if (clouds.Count == 1) told.Clear(); BlueThunderPlugin.Log.LogInfo($"smoke shell bursts {(ground ? "on the ground" : "in the air")} after {age:f1} s, {Vector3.Distance(at, mark.Value + Datum.origin.position):f0} m from its mark"); }
    void OnDestroy() => clouds.Remove(this);

    // Does any cloud lie across the line between the two points?
    public static bool Between(Vector3 a, Vector3 b)
    {
        for (int i = 0; i < clouds.Count; i++)
        {
            var c = clouds[i]; if (c == null) continue; float r = c.Size * .85f; if (r < 8f) continue; var p = c.transform.position + c.heart; var d = b - a; float t = Mathf.Clamp01(Vector3.Dot(p - a, d) / Mathf.Max(d.sqrMagnitude, .01f)); if ((a + d * t - p).sqrMagnitude < r * r) return true;
        }
        return false;
    }
    public static bool Any => clouds.Count > 0;
    public static void Tell(string who, Object from, Unit what) { if (what != null && told.Add(who.GetHashCode() * 31 + what.GetInstanceID())) BlueThunderPlugin.Log.LogInfo($"smoke hides {what.name} from {who} {(from != null ? from.name : "")}"); }
}

[HarmonyPatch]
static class SmokePatches
{
    [HarmonyPostfix, HarmonyPatch(typeof(Unit), nameof(Unit.LineOfSight))]
    static void Sight(Unit __instance, Vector3 origin, ref bool __result) { if (__result && SmokeShell.Any && SmokeShell.Between(origin, __instance.transform.position)) { __result = false; SmokeShell.Tell("a seeker or pilot", null, __instance); } }
    // eyes only: the radar has its own check, and smoke does not stop it
    [HarmonyPrefix, HarmonyPatch(typeof(TargetDetector), nameof(TargetDetector.InVisualRange))]
    static bool Eyes(TargetDetector __instance, Unit target, ref bool __result) { if (!SmokeShell.Any || !SmokeShell.Between(__instance.GetScanPoint().position, target.transform.position)) return true; __result = false; SmokeShell.Tell("the eyes of", __instance.GetAttachedUnit(), target); return false; }
    // the usual sweep fills a list of what to look at; what the smoke hides is taken off it again
    static int before;
    [HarmonyPrefix, HarmonyPatch(typeof(TargetDetector), "VisualCheck")] static void Start() { if (SmokeShell.Any) before = DetectorManager.GetLoSRequests().Count; }
    [HarmonyPostfix, HarmonyPatch(typeof(TargetDetector), "VisualCheck")]
    static void Sweep(TargetDetector __instance)
    {
        if (!SmokeShell.Any) return; var list = DetectorManager.GetLoSRequests(); var eye = __instance.GetScanPoint().position;
        for (int i = list.Count - 1; i >= before && i >= 0; i--) if (list[i].target != null && SmokeShell.Between(eye, list[i].target.transform.position)) { SmokeShell.Tell("the eyes of", __instance.GetAttachedUnit(), list[i].target); list.RemoveAt(i); }
    }
}
