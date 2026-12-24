using System.Linq;
using HarmonyLib;
using UnityEngine;

// The rescue parachute. When the rotor can no longer carry the helicopter and it falls, a parachute shoots out of the roof behind the mast and brings it down at the speed of a hard landing.
// It needs about 60 m of height. Every game sees the fall for itself; only the game that flies the helicopter works out the pull.
public class Rescue : MonoBehaviour
{
    const float Sink = 6.2f /* m/s under the open parachute */, Falling = 9f, Lowest = 25f, Open = 1.9f, Most = 2.3f /* times the weight */; static readonly Vector3 Eye = new Vector3(0, 1.28f, -.55f);
    static readonly AccessTools.FieldRef<RotorShaft, bool> gone = AccessTools.FieldRefAccess<RotorShaft, bool>("detached"); static readonly AccessTools.FieldRef<RotorShaft, float> nominal = AccessTools.FieldRefAccess<RotorShaft, float>("nominalRPM");
    Aircraft aircraft; RotorShaft shaft; Transform chute; AudioSource crack; UnitPart boom; float bad, age = -1, still, mass, fold, worst; Quaternion lie; bool done;
    public bool Out => age >= 0 && !done;

    void Awake()
    {
        aircraft = GetComponent<Aircraft>(); shaft = GetComponentInChildren<RotorShaft>(true); var all = GetComponentsInChildren<Transform>(true); chute = all.FirstOrDefault(t => t.name == "rescuechute"); boom = GetComponentsInChildren<UnitPart>(true).FirstOrDefault(p => p.name == "tail_F"); crack = GetComponentsInChildren<AudioSource>(true).FirstOrDefault(a => a.name == "chutesound");
        if (chute == null || shaft == null) { BlueThunderPlugin.Log.LogWarning("no rescue parachute"); enabled = false; return; } chute.gameObject.SetActive(false);
    }
    float Openness => Mathf.SmoothStep(0, 1, (age - .45f) / Open);
    bool Hopeless() => shaft == null || gone(shaft) || shaft.GetRPM() < .5f * nominal(shaft) || boom == null || boom.IsDetached();
    Vector3 Fall() => aircraft.rb != null ? aircraft.rb.linearVelocity : Vector3.zero;

    void FixedUpdate()
    {
        if (done || aircraft.rb == null) return; var v = Fall();
        if (age < 0)
        {
            if (aircraft.disabled || v.y > -Falling || aircraft.radarAlt < Lowest || transform.position.y - Datum.LocalSeaY < Lowest || !Hopeless()) { bad = 0; return; }
            bad += Time.fixedDeltaTime; if (bad < .25f) return; age = 0; mass = aircraft.partLookup.Where(p => p != null && !p.IsDetached()).Select(p => p.rb).Where(r => r != null).Distinct().Sum(r => r.mass); chute.gameObject.SetActive(true); chute.localScale = new Vector3(.05f, .05f, .05f); lie = Quaternion.LookRotation(-v.normalized, transform.forward);
            if (crack != null) crack.Play(); if (shaft != null && !gone(shaft)) shaft.RotorStrike(1e7f); // the lines stop what is left of the rotor
            BlueThunderPlugin.Log.LogInfo($"rescue parachute out at {aircraft.radarAlt:f0} m, falling at {-v.y:f0} m/s, {mass:f0} kg"); if (GameManager.IsLocalAircraft(aircraft)) SceneSingleton<AircraftActionsReport>.i?.ReportText("Rescue parachute", 6f); return;
        }
        age += Time.fixedDeltaTime; if (!aircraft.LocalSim || still > 0) return; float open = Openness; if (open <= 0) return;
        var eye = transform.TransformPoint(Eye); var air = aircraft.rb.GetPointVelocity(eye); float weight = mass * 9.81f, speed = air.magnitude, pull = Mathf.Min(weight * open * speed * speed / (Sink * Sink), weight * Most); var along = Vector3.Slerp(-air.normalized, Vector3.up, .35f);
        var centre = Vector3.zero; float all = 0; foreach (var p in aircraft.partLookup) if (p != null && !p.IsDetached() && p.rb != null) { centre += p.rb.worldCenterOfMass * p.mass; all += p.mass; } centre = all > 0 ? centre / all : eye;
        aircraft.rb.AddForceAtPosition(along * pull, centre + transform.up * 1.3f); /* the risers are cut so that it hangs level */ foreach (var p in aircraft.partLookup) if (p != null && !p.IsDetached() && p.rb != null) { p.rb.angularVelocity *= Mathf.Exp(-1.6f * open * Time.fixedDeltaTime); }
    }
    void LateUpdate()
    {
        if (age < 0 || done || chute == null) return; var v = Fall(); float open = Openness;
        chute.position = transform.TransformPoint(Eye);
        if (still <= 0)
        {
            var up = v.sqrMagnitude > 4f ? Vector3.Slerp(-v.normalized, Vector3.up, .35f + .35f * open) : Vector3.up; float t = Time.time; up += new Vector3(Mathf.Sin(t * .9f), 0, Mathf.Cos(t * 1.13f)) * .05f * open; lie = Quaternion.Slerp(lie, Quaternion.LookRotation(up, transform.forward), 1 - Mathf.Exp(-3f * Time.deltaTime)); worst = Mathf.Max(worst, open > .99f ? -v.y : 0);
            float wide = Mathf.Lerp(.07f, 1, open) * (1 + .015f * Mathf.Sin(t * 7f)); chute.rotation = lie; chute.localScale = new Vector3(wide, wide, Mathf.Clamp(age / .4f, .05f, 1) * Mathf.Lerp(1.06f, 1, open));
            if (age > 1.5f && v.magnitude < 1.2f && (aircraft.radarAlt < 4f || transform.position.y - Datum.LocalSeaY < 4f)) { still = .01f; BlueThunderPlugin.Log.LogInfo($"rescue parachute down after {age:f0} s, fastest under the open canopy {worst:f1} m/s, {(aircraft.disabled ? "lost" : "crew alive")}"); }
            return;
        }
        // on the ground the canopy loses its air, tips over and is gone
        still += Time.deltaTime; fold = Mathf.SmoothStep(0, 1, still / 4f); var flat = Vector3.ProjectOnPlane(lie * Vector3.forward + transform.right * .4f, Vector3.up).normalized; chute.rotation = Quaternion.Slerp(lie, Quaternion.LookRotation(flat + Vector3.down * .17f, Vector3.up), fold); chute.localScale = new Vector3(Mathf.Lerp(1, .8f, fold), Mathf.Lerp(1, .05f, fold), Mathf.Lerp(1, .85f, fold));
        if (still > 14f) { done = true; chute.gameObject.SetActive(false); }
    }
    void OnDestroy() { if (chute != null) Destroy(chute.gameObject); }
}

// Flares leave in two wings: each pair is thrown at another angle than the last, so a held button draws a curtain behind the helicopter and not one stream.
public class Curtain : MonoBehaviour
{
    static readonly float[] Climb = { 8, 34, -16, 52, 20, -30 }, Out = { 0, 12, -8, 4, 22, 6 }; static readonly AccessTools.FieldRef<FlareEjector, float> last = AccessTools.FieldRefAccess<FlareEjector, float>("lastEjectionTime"); static readonly AccessTools.FieldRef<FlareEjector, FlareEjector.EjectionPoint[]> points = AccessTools.FieldRefAccess<FlareEjector, FlareEjector.EjectionPoint[]>("ejectionPoints");
    FlareEjector ejector; (Transform t, Quaternion still)[] mouths; float seen; int step;
    void Awake() { ejector = GetComponent<FlareEjector>(); mouths = ejector == null ? new (Transform, Quaternion)[0] : points(ejector).Where(p => p.transform != null).Select(p => (p.transform, Quaternion.Inverse(transform.rotation) * p.transform.rotation)).ToArray(); if (mouths.Length != 2) BlueThunderPlugin.Log.LogWarning($"flare mouths found: {mouths.Length} of 2"); seen = ejector == null ? 0 : last(ejector); }
    void LateUpdate()
    {
        if (ejector == null || last(ejector) == seen) return; float now = Time.timeSinceLevelLoad; if (now - seen > 2.5f) step = 0; seen = last(ejector); step = (step + 1) % Climb.Length; StartCoroutine(Turn());
    }
    // a moment later, because the game throws the flares at the next physics step
    System.Collections.IEnumerator Turn()
    {
        yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
        foreach (var (t, still) in mouths) if (t != null) { var ahead = still * Vector3.forward; float side = Mathf.Sign(ahead.x == 0 ? t.localPosition.x : ahead.x); var to = Quaternion.AngleAxis(-Climb[step], Vector3.forward * -side) * ahead; to = Quaternion.AngleAxis(side * Out[step], Vector3.up) * to; t.rotation = transform.rotation * Quaternion.LookRotation(to); }
    }
}
