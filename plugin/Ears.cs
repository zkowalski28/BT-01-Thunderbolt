using System.Collections.Generic;
using System.Linq;
using NuclearOption.Networking;
using UnityEngine;

// Listening gear, as in the film. In whisper mode two arms swing out from under the sponsons: a bundle of microphones on the left that turns to what it hears, and a camera on the right that looks for enemies the way the Eyeball missile does.
// Heard enemies go on the team's map the way sighted ones do, and a hill in between only shortens the range. The slower the helicopter flies, the farther it hears.
// Every game works out the same from what it already knows, so nothing new is sent; only the host puts enemies on the map.
public class Ears : MonoBehaviour
{
    const float Every = 1.5f, Farthest = 4000f, Behind = .6f, Swing = 110f, Farsight = 15000f, Zoom = 2.5f; // the camera makes out a unit at 2.5 times the range the game gives it, the helicopter by itself at 1.5 times
   
    class Ear { public Transform arm, mic; public Quaternion shut; public float sign; }
    Aircraft aircraft; Whisper whisper; Ear[] ears; float open, speed, next, reward; bool was; int slot;
    readonly List<Unit> near = new List<Unit>(100); readonly List<(Unit unit, float range)> heard = new List<(Unit, float)>(); readonly Dictionary<PersistentID, float> told = new Dictionary<PersistentID, float>();
    readonly List<(Unit unit, float range)> seen = new List<(Unit, float)>(); readonly Dictionary<PersistentID, float> shown = new Dictionary<PersistentID, float>();
    public bool Watching => ears.Length == 2 && was && open > .9f; public Unit Seen { get; private set; } public Transform Lens => ears.Length == 2 ? ears[1].mic : null;
    public int Count => heard.Count; public Unit Nearest => heard.Count > 0 ? heard[0].unit : null;

    void Awake()
    {
        aircraft = GetComponent<Aircraft>(); whisper = GetComponent<Whisper>(); var all = GetComponentsInChildren<Transform>(true);
        ears = new[] { "L", "R" }.Select(s => new Ear { sign = s == "L" ? -1 : 1, arm = all.FirstOrDefault(t => t.name == "ear_arm_" + s), mic = all.FirstOrDefault(t => t.name == "ear_mic_" + s) }).Where(e => e.arm != null && e.mic != null).ToArray();
        foreach (var e in ears) e.shut = e.arm.localRotation; if (ears.Length != 2) BlueThunderPlugin.Log.LogWarning($"microphone arms found: {ears.Length} of 2");
        next = Time.time + Random.value * Every;
    }

    // how far off this unit can be heard by a silent listener, in metres
    static float Noise(Unit u)
    {
        if (u is Aircraft a) return !a.Ignition ? 0 : Loudspeaker.Heard(a) ? 4000 : a.GetComponent<Whisper>() is Whisper w ? Mathf.Lerp(4000, 900, w.Amount) : 4000;
        if (u is Ship) return 3500; if (u is GroundVehicle) return u.speed > 1f ? 2500 : 1200; return 0;
    }

    // what the game pays for sighting a unit that is not on the map yet, or no longer where the map has it
    public static float Worth(FactionHQ hq, Unit u) => (!hq.trackingDatabase.ContainsKey(u.persistentID) ? .05f : !hq.IsTargetPositionAccurate(u, 500f) ? .01f : 0) * Mathf.Sqrt(u.definition.value);

    void Listen()
    {
        heard.Clear(); int hidden = 0; var hq = aircraft.NetworkHQ; if (open < .95f || hq == null) return;
        float quiet = Mathf.Lerp(1, .35f, Mathf.InverseLerp(15, 65, aircraft.speed)); var at = transform.position; BattlefieldGrid.GetUnitsInRangeNonAlloc(at.ToGlobalPosition(), Farthest, near);
        foreach (var u in near)
        {
            if (u == null || u.disabled || u.NetworkHQ == null || u.NetworkHQ == hq) continue; float loud = Noise(u) * quiet; if (loud <= 0) continue;
            float d = Vector3.Distance(at, u.transform.position); if (d > loud) continue;
            bool blocked = Physics.Linecast(at, u.transform.position + Vector3.up * 3f, PhysicsLayers.StaticsMask); if (blocked && d > loud * Behind) continue; if (blocked) hidden++; heard.Add((u, d));
        }
        heard.Sort((a, b) => a.range.CompareTo(b.range)); int fresh = 0;
        foreach (var (u, d) in heard)
        {
            if (!told.TryGetValue(u.persistentID, out var last) || Time.time - last > 60f) fresh++; told[u.persistentID] = Time.time;
            Tell(hq, u);
        }
        if (fresh == 0) return; var (n, r) = heard[0]; var to = n.transform.position - at; float bearing = (Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg + 360) % 360;
        BlueThunderPlugin.Log.LogInfo($"listening: {fresh} new, {heard.Count} heard, {hidden} out of sight, nearest {n.definition.unitName} at {r:f0} m bearing {bearing:f0}");
        if (GameManager.IsLocalAircraft(aircraft)) SceneSingleton<AircraftActionsReport>.i?.ReportText($"Heard {heard.Count}, nearest bearing {bearing:000}, {UnitConverter.DistanceReading(r)}", 6f);
    }

    void Tell(FactionHQ hq, Unit u)
    {
        if (!NetworkManagerNuclearOption.i.Server.Active) return; var player = aircraft.GetPlayer(); if (player != null) reward += Worth(hq, u); // what the game pays for a sighting
        hq.RpcUpdateTrackingInfo(u.persistentID); if (player != null && reward > 1f) { hq.ReportReconAction(player, reward); reward = 0; }
    }

    // the camera: everything in plain sight, all the way round, as the Eyeball sees it; a hill in between hides it
    void Look()
    {
        seen.Clear(); var hq = aircraft.NetworkHQ; if (open < .95f || ears.Length != 2 || ears[1].mic == null || hq == null) { Seen = null; return; }
        var at = ears[1].mic.position; BattlefieldGrid.GetUnitsInRangeNonAlloc(at.ToGlobalPosition(), Farsight, near); int fresh = 0;
        foreach (var u in near)
        {
            if (u == null || u.disabled || u is Scenery || u is Missile || u.NetworkHQ == null || u.NetworkHQ == hq) continue; float d = Vector3.Distance(at, u.transform.position); if (d > Mathf.Min(Farsight, u.GetVisibility() * Zoom)) continue;
            if (Physics.Linecast(at, u.transform.position + Vector3.up * 2f, PhysicsLayers.StaticsMask)) continue; seen.Add((u, d));
        }
        seen.Sort((a, b) => a.range.CompareTo(b.range)); Unit first = null; float off = 0;
        foreach (var (u, d) in seen) { if (Worth(hq, u) > 0 && (!shown.TryGetValue(u.persistentID, out var last) || Time.time - last > 60f)) { fresh++; if (first == null) { first = u; off = d; } } shown[u.persistentID] = Time.time; Tell(hq, u); }
        // stays with what it is looking at for as long as it can see it, unless something new turns up
        if (first != null) Seen = first; else if (Seen == null || !seen.Any(s => s.unit == Seen)) Seen = seen.Count > 0 ? seen[0].unit : null;
        if (fresh == 0) return; var to = first.transform.position - at; float bearing = (Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg + 360) % 360;
        BlueThunderPlugin.Log.LogInfo($"camera: {fresh} new, {seen.Count} in sight, {first.definition.unitName} at {off:f0} m bearing {bearing:f0}");
        if (GameManager.IsLocalAircraft(aircraft)) SceneSingleton<AircraftActionsReport>.i?.ReportText($"Camera: {fresh} new, bearing {bearing:000}, {UnitConverter.DistanceReading(off)}", 6f);
    }

    void Update()
    {
        if (ears.Length == 0) return; bool want = whisper != null && whisper.On && !aircraft.disabled && aircraft.radarAlt > 2.5f;
        if (want != was) { was = want; BlueThunderPlugin.Log.LogInfo("microphones " + (want ? "out" : "in")); if (!want) { heard.Clear(); seen.Clear(); Seen = null; } }
        if (Time.time >= next) { next = Time.time + Every; if (want) { Listen(); Look(); } }
        if (!want && open < .001f) return; open = Mathf.SmoothDamp(open, want ? 1 : 0, ref speed, .55f);
        foreach (var e in ears)
        {
            if (e.arm == null || e.mic == null) continue; e.arm.localRotation = e.shut * Quaternion.Euler(0, -e.sign * Swing * open, 0); var rest = Quaternion.identity;
            if (want && open > .7f)
            {
                // the nearest one heard on this side, else ahead, slowly looking about
                Vector3 dir = Quaternion.AngleAxis(e.sign * (35 + 25 * Mathf.Sin(Time.time * .5f)), transform.up) * transform.forward - transform.up * .25f;
                bool eye = e == ears[ears.Length - 1] && ears.Length == 2; if (eye && Seen != null) dir = Seen.transform.position + Vector3.up - e.mic.position; else if (!eye) foreach (var (u, _) in heard) if (u != null) { var t = u.transform.position - e.mic.position; if (Vector3.Dot(t, transform.right) * e.sign > 0) { dir = t; break; } }
                var l = transform.InverseTransformDirection(dir); float yaw = Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg, pitch = Mathf.Clamp(-Mathf.Atan2(l.y, new Vector2(l.x, l.z).magnitude) * Mathf.Rad2Deg, -10, 60);
                rest = Quaternion.Inverse(e.arm.rotation) * transform.rotation * Quaternion.Euler(pitch, yaw, 0);
            }
            e.mic.localRotation = Quaternion.RotateTowards(e.mic.localRotation, rest, Time.deltaTime * (want ? 70 : 220));
        }
    }
}
