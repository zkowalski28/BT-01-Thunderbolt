using System.Linq;
using HarmonyLib;
using UnityEngine;

// The cockpit's own instruments: fourteen warning lights in the seven bays under the screens, a floating compass and the cabin lamps.
// Works only for the helicopter the player sits in. Every light reads the real thing, nothing is staged.
public class CockpitLife : MonoBehaviour
{
    const float Tilted = 161.6f - 180f; // the compass window looks at the pilot, not straight back
    static readonly string[] Names = { "ENG 1", "ENG 2", "ROTOR RPM", "TAIL FAN", "FUEL LOW", "MISSILE", "FLOATS", "WHISPER", "GUN LOW", "FLARE LOW", "LOW ALT", "NAV LTS", "FIRE", "TGT SEL" }; const int Count = 14;
    static readonly AccessTools.FieldRef<NavLights, bool> nav = AccessTools.FieldRefAccess<NavLights, bool>("isOn");
    static readonly AccessTools.FieldRef<DuctedFan, bool> broken = AccessTools.FieldRefAccess<DuctedFan, bool>("inoperable");
    Aircraft aircraft; Renderer[] captions, legends, clock; Renderer panel, roofLamps; UnitPart roofPart; Transform card, pedalL, pedalR, headset; Light desk, dome; Material lit, dark; TurbineEngine[] engines; RotorShaft shaft; DuctedFan fan; NavLights navLights; Whisper whisper; Floats floats; FireBottles bottles; FlareEjector[] flares;
    readonly bool[] on = new bool[Count]; readonly float[] since = new float[Count]; float heading, swing, next, foot; Vector2 hang, rate; Vector3 before, pull; bool showing;

    // found at once: the game takes the sections out of the helicopter's own tree when its physics start
    void Awake()
    {
        aircraft = GetComponent<Aircraft>(); var all = GetComponentsInChildren<Transform>(true); Transform T(string n) => all.FirstOrDefault(t => t.name == n);
        captions = Enumerable.Range(1, Count).Select(i => T("caption" + i)?.GetComponent<Renderer>()).ToArray(); legends = new[] { "legends", "legends_roof" }.Select(n => T(n)?.GetComponent<Renderer>()).Where(r => r != null).ToArray(); clock = Enumerable.Range(1, 12).Select(i => T("clock" + i)?.GetComponent<Renderer>()).Where(r => r != null).ToArray(); panel = T("panellamps")?.GetComponent<Renderer>(); roofLamps = T("rooflamps")?.GetComponent<Renderer>(); roofPart = T("rooflamps")?.GetComponentInParent<UnitPart>(true); card = T("compasscard"); pedalL = T("pedal_L"); pedalR = T("pedal_R"); headset = T("headset"); desk = T("desklight")?.GetComponent<Light>(); dome = T("domelight")?.GetComponent<Light>();
        if (panel == null || card == null || captions.Any(c => c == null)) { enabled = false; return; } lit = panel.sharedMaterial; dark = captions[0].sharedMaterial;
        flares = GetComponentsInChildren<FlareEjector>(true); engines = GetComponentsInChildren<TurbineEngine>(true); shaft = GetComponentInChildren<RotorShaft>(true); fan = GetComponentInChildren<DuctedFan>(true); navLights = GetComponent<NavLights>();
    }
    void Start() { if (clock.Length != 12) BlueThunderPlugin.Log.LogWarning($"missile clock: {clock.Length} lamps of 12"); whisper = GetComponent<Whisper>(); floats = GetComponent<Floats>(); bottles = GetComponent<FireBottles>(); heading = transform.eulerAngles.y; }

    bool Now(int i)
    {
        switch (i)
        {
            case 0: case 1: return engines.Length <= i || engines[i] == null || !engines[i].IsOperable() || engines[i].GetRPMRatio() < .3f;
            case 2: return shaft == null || shaft.GetRPMRatio() < .85f;
            case 3: return fan == null || broken(fan) || fan.GetRPMRatio() < .4f;
            case 4: return aircraft.GetFuelLevel() < .2f;
            case 5: var w = aircraft.GetMissileWarningSystem(); return w != null && w.IsWarning();
            case 6: return floats != null && floats.Wet > .02f;
            case 7: return whisper != null && whisper.On;
            case 8: var guns = aircraft.weaponStations; if (guns != null) foreach (var s in guns) if (s != null && s.WeaponInfo != null && s.WeaponInfo.gun && s.FullAmmo > 0 && s.Ammo < s.FullAmmo * .2f) return true; return false;
            case 9: { int left = 0, full = 0; foreach (var f in flares) if (f != null) { left += f.ammo; full += f.GetMaxAmmo(); } return full > 0 && left < full * .25f; }
            case 10: return aircraft.radarAlt < 12f && aircraft.speed > 25f;
            case 11: return navLights != null && nav(navLights);
            case 12: return bottles != null && bottles.Burning;
            default: return aircraft.weaponManager != null && aircraft.weaponManager.GetTargetList().Count > 0;
        }
    }
    void LateUpdate()
    {
        if (!GameManager.IsLocalAircraft(aircraft)) { if (showing) Dark(); return; }
        showing = true; if (card == null) return;
        // the card hangs in fluid: it follows late and swings a little past
        float want = transform.eulerAngles.y, dt = Mathf.Min(Time.deltaTime, .05f); swing += (Mathf.DeltaAngle(heading, want) * 30f - swing * 7f) * dt; heading += swing * dt; card.localRotation = Quaternion.Euler(0, Tilted - heading, 0);
        // pedals follow the rudder, one forward as the other comes back; the headset hangs the way the helicopter pulls it, held off the wall behind
        foot = Mathf.Lerp(foot, aircraft.GetInputs().yaw, dt * 12f); if (pedalL != null) pedalL.localRotation = Quaternion.Euler(9f * foot, 0, 0); if (pedalR != null) pedalR.localRotation = Quaternion.Euler(-9f * foot, 0, 0);
        if (headset != null && dt > 0)
        {
            var g = headset.parent.InverseTransformDirection(Physics.gravity - pull); var to = new Vector2(Mathf.Atan2(-g.z, -g.y), Mathf.Atan2(g.x, -g.y)) * Mathf.Rad2Deg;
            rate += ((to - hang) * 45f - rate * 1.6f) * dt; hang += rate * dt; if (hang.x > 5f) { hang.x = 5f; rate.x *= -.3f; } if (hang.x < -50f) { hang.x = -50f; rate.x = 0; } if (Mathf.Abs(hang.y) > 40f) { hang.y = 40f * Mathf.Sign(hang.y); rate.y = 0; }
            headset.localRotation = Quaternion.Euler(hang.x, 0, hang.y);
        }
        if (ground == null) ground = GetComponentInParent<GroundPower>(); bool power = (aircraft.Ignition || ground != null && ground.On) && !aircraft.disabled, blink = Time.time % .4f < .2f;
        if (Time.time >= next)
        {
            next = Time.time + .1f;
            for (int i = 0; i < Count; i++) { bool n = power && Now(i); if (n == on[i]) continue; on[i] = n; since[i] = Time.time; BlueThunderPlugin.Log.LogInfo($"caption {Names[i]} {(n ? "on" : "off")}"); }
            panel.sharedMaterial = power ? lit : dark; if (roofLamps != null) roofLamps.sharedMaterial = power && !(roofPart != null && roofPart.IsDetached()) ? lit : dark; bool night = power && navLights != null && nav(navLights); if (desk != null) desk.enabled = night; if (dome != null) dome.enabled = night; foreach (var r in legends) if (r != null && r.enabled != night) r.enabled = night; // the lettering is lit from behind
        }
        Clock(power);
        // a new warning flashes for three seconds, the missile and fire lights for as long as it lasts; the green ones just light
        for (int i = 0; i < Count; i++) if (captions[i] != null) { bool flash = (i < 6 || i > 7 && i != 11 && i != 13) && (i == 5 || i == 12 || Time.time < since[i] + 3f); var m = on[i] && (!flash || blink) ? lit : dark; if (captions[i].sharedMaterial != m) captions[i].sharedMaterial = m; }
    }
    // The missile clock: each lamp is an hour, twelve is the nose. The nearest missile flashes, faster as it comes closer; the others stand still. All twelve light for a moment when the power comes on.
    readonly bool[] hours = new bool[12]; float powered = -9; bool had; int told;
    GroundPower ground;
    void Clock(bool power)
    {
        if (clock.Length != 12) return; if (power && !had) powered = Time.time; had = power; System.Array.Clear(hours, 0, 12); int nearest = -1; float near = 1e9f; bool test = power && Time.time < powered + 1.6f; var w = aircraft.GetMissileWarningSystem();
        if (power && w != null) foreach (var m in w.knownMissiles) { if (m == null || m.disabled) continue; var d = transform.InverseTransformPoint(m.transform.position); int h = Mathf.RoundToInt(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg / 30f + 12) % 12; hours[h] = true; if (d.magnitude < near) { near = d.magnitude; nearest = h; } }
        float beat = Mathf.Lerp(.10f, .5f, near / 4000f); for (int i = 0; i < 12; i++) { bool on = test || hours[i] && (i != nearest || Time.time % beat < beat * .6f); var m = on ? lit : dark; if (clock[i].sharedMaterial != m) clock[i].sharedMaterial = m; }
        if (nearest + 1 != told) { told = nearest + 1; if (told > 0) BlueThunderPlugin.Log.LogInfo($"missile clock: {(nearest == 0 ? 12 : nearest)} o'clock, {near:f0} m"); }
    }
    void FixedUpdate() { if (!showing || aircraft.rb == null) return; var v = aircraft.rb.linearVelocity; pull = Vector3.Lerp(pull, Vector3.ClampMagnitude((v - before) / Time.fixedDeltaTime, 30f), .15f); before = v; }
    void Dark() { showing = false; foreach (var c in captions.Concat(clock)) if (c != null) c.sharedMaterial = dark; had = false; if (desk != null) desk.enabled = false; if (dome != null) dome.enabled = false; foreach (var r in legends) if (r != null) r.enabled = false; }
}
