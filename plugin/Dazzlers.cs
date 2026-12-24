using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

// The DZ-1 Dazzler pods and the FS-1 Flyswatter under the belly, which burns through any missile instead of blinding the heat-seeking ones. Every player's game finds the heat-seeking missiles that are after this helicopter, turns the ball turrets to them and draws the beam, all from what the game already sends around.
// Only the host decides that a missile has been blinded: it makes the missile's own seeker lose its lock, which every player then sees.
public class Dazzlers : MonoBehaviour
{
    const float Far = 2200, Near = 120, Turn = 260f /* degrees a second */, Up = .30f /* how far above level it sees, as a sine */;
    class Pod { public bool kills; public float Burn => kills ? 1.2f : 1.7f; public float Cool => kills ? 8f : 6f; public Transform body, arms, eye; public LineRenderer beam; public Missile at; public float burnt, cool; }
    readonly List<Pod> pods = new List<Pod>(); static readonly List<Missile> flying = new List<Missile>(); Aircraft aircraft; bool stale; int asked;
    void Awake() => aircraft = GetComponent<Aircraft>();
    public void Refit() { stale = true; asked = Time.frameCount; }
    void Find()
    {
        stale = false; pods.Clear(); foreach (var t in aircraft.partLookup.Where(q => q != null).SelectMany(q => q.GetComponentsInChildren<Transform>(true)).Where(t => t.name == "dazzlerarms" || t.name == "swatterarms").Distinct()) pods.Add(new Pod { kills = t.name == "swatterarms", arms = t, eye = t.Find("dazzlereye") ?? t.Find("swattereye"), body = t.parent, beam = t.parent.GetComponentInChildren<LineRenderer>(true) });
        if (pods.Count > 0) BlueThunderPlugin.Log.LogInfo($"dazzlers: {pods.Count}");
    }
    bool Sees(Pod p, Missile m, out float far)
    {
        far = 0; if (m == null || m.disabled || m.targetID != aircraft.persistentID || !p.kills && !m.TryGetComponent<IRSeeker>(out _)) return false; var to = m.transform.position - p.eye.position; far = to.magnitude; if (far > Far || far < Near) return false;
        return Vector3.Dot(to / far, p.body.up) < Up && !Physics.Linecast(p.eye.position, m.transform.position, PhysicsLayers.StaticsMask);
    }
    void Update()
    {
        if (stale && Time.frameCount > asked + 1) Find(); if (pods.Count == 0) return; float dt = Time.deltaTime; bool works = !aircraft.disabled;
        foreach (var p in pods)
        {
            if (p.arms == null) { stale = true; asked = Time.frameCount; continue; } p.cool -= dt; float far = 0;
            if (p.at != null && (!works || !Sees(p, p.at, out far)))
            {
                // the host's word that the missile is blind can get here before our own beam has run its time
                if (works && p.at != null && p.burnt > p.Burn * .5f && !NetworkManagerNuclearOption.i.Server.Active && (p.kills ? p.at.disabled : !p.at.disabled && p.at.targetID != aircraft.persistentID)) Done(p, Vector3.Distance(p.eye.position, p.at.transform.position));
                p.at = null; p.burnt = 0; p.beam.enabled = false;
            }
            if (p.at == null && works && p.cool <= 0) { float best = 1e9f; foreach (var m in flying) if (Sees(p, m, out var d) && d < best && !pods.Any(o => o != p && o.at == m)) { best = d; p.at = m; p.burnt = 0; far = d; } } // each pod takes its own missile
            // turn: the arms go round, the eye tips; at rest it looks ahead
            var want = p.at != null ? p.body.InverseTransformDirection(p.at.transform.position - p.eye.position) : Vector3.forward; float yaw = Mathf.Atan2(want.x, want.z) * Mathf.Rad2Deg, tip = -Mathf.Asin(Mathf.Clamp(want.normalized.y, -1, 1)) * Mathf.Rad2Deg, rate = (p.at != null ? Turn : 60f) * dt;
            p.arms.localRotation = Quaternion.RotateTowards(p.arms.localRotation, Quaternion.Euler(0, yaw, 0), rate); p.eye.localRotation = Quaternion.RotateTowards(p.eye.localRotation, Quaternion.Euler(tip, 0, 0), rate);
            bool on = p.at != null && Vector3.Angle(p.eye.forward, p.at.transform.position - p.eye.position) < 1.5f; if (on && !p.beam.enabled) BlueThunderPlugin.Log.LogInfo($"{(p.kills ? "flyswatter" : "dazzler")} beam on, {far:f0} m"); p.beam.enabled = on; if (!on) continue;
            var a = p.eye.position + p.eye.forward * .09f; p.beam.SetPosition(0, a); p.beam.SetPosition(1, p.at.transform.position); p.beam.startWidth = .035f; p.beam.endWidth = .035f + far * .0012f; float flick = .55f + .45f * Mathf.PerlinNoise(Time.time * 30f, p.eye.GetInstanceID() % 97); p.beam.startColor = new Color(1, 1, 1, flick); p.beam.endColor = new Color(1, 1, 1, flick * .25f);
            p.burnt += dt; if (p.burnt < p.Burn) continue; var hit = p.at; p.at = null; p.burnt = 0; Done(p, far);
            if (!NetworkManagerNuclearOption.i.Server.Active) continue; if (p.kills) hit.Detonate(-p.eye.forward, false, false); else if (hit.TryGetComponent<IRSeeker>(out var s)) Blind(s);
        }
    }
    void Done(Pod p, float far) { p.cool = p.Cool; p.beam.enabled = false; BlueThunderPlugin.Log.LogInfo(p.kills ? $"flyswatter burns a missile at {far:f0} m" : $"dazzler blinds a missile at {far:f0} m"); if (GameManager.IsLocalAircraft(aircraft)) SceneSingleton<AircraftActionsReport>.i?.ReportText(p.kills ? "Flyswatter: missile destroyed" : "Dazzler: missile blinded", 4f); }
    static readonly System.Reflection.MethodInfo lose = AccessTools.Method(typeof(IRSeeker), "LoseLock"); static readonly AccessTools.FieldRef<IRSeeker, IRSource> source = AccessTools.FieldRefAccess<IRSeeker, IRSource>("IRTarget");
    static readonly AccessTools.FieldRef<IRSeeker, Vector3> drift = AccessTools.FieldRefAccess<IRSeeker, Vector3>("driftError");
    // a blind missile would still fly on to where it last saw us, so the glare also throws its aim well off to one side
    static void Blind(IRSeeker s) { lose.Invoke(s, null); source(s) = null; var side = Vector3.Cross(Vector3.up, s.transform.forward).normalized * (Random.value < .5f ? -1 : 1); drift(s) = side * 160f + Vector3.up * Random.Range(30f, 90f); }
    void OnDisable() { foreach (var p in pods) if (p.beam != null) p.beam.enabled = false; }

    [HarmonyPatch]
    static class Patches
    {
        [HarmonyPostfix, HarmonyPatch(typeof(Missile), nameof(Missile.Awake))]
        static void Woken(Missile __instance) { flying.RemoveAll(m => m == null); flying.Add(__instance); }
    }
    public static void Install() => Harmony.CreateAndPatchAll(typeof(Patches));
}
