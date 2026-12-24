using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

// Whisper mode, as in the film. The helicopter has no radar, so the game's radar key (and its entry in the radial menu) works it;
// the game already sends that switch to every player.
// Quieter and slower rotor, baffled and cooled exhaust, noticed from less far. The price is lift: about a fifth less.
public class Whisper : MonoBehaviour
{
    const float Rotor = .88f, Loudness = .22f, Pitch = .80f, Heat = .35f, Seen = .30f, Change = 2.5f;
    static readonly AccessTools.FieldRef<RotorShaft, float> volume = AccessTools.FieldRefAccess<RotorShaft, float>("volume"), pitch = AccessTools.FieldRefAccess<RotorShaft, float>("pitch"), nominal = AccessTools.FieldRefAccess<RotorShaft, float>("angularSpeedNominal");
    static readonly AccessTools.FieldRef<TurbineEngine, float> loud = AccessTools.FieldRefAccess<TurbineEngine, float>("volume"), cold = AccessTools.FieldRefAccess<TurbineEngine, float>("IRMin"), hot = AccessTools.FieldRefAccess<TurbineEngine, float>("IRMax");
    static readonly AccessTools.FieldRef<DuctedFan, float> idle = AccessTools.FieldRefAccess<DuctedFan, float>("unthrottledVolume"), work = AccessTools.FieldRefAccess<DuctedFan, float>("throttledVolume");
    Aircraft aircraft; RotorShaft shaft; DuctedFan fan; float v, p, n, i0, w0; (Transform t, Quaternion still, float side)[] vanes; TurbineEngine[] engines; (float loud, float cold, float hot)[] stock; float amount, hidden;
    public bool On { get; private set; }
    public float Amount => amount;

    // found at once: the game takes the sections out of the helicopter's own tree when its physics start
    void Awake() { aircraft = GetComponent<Aircraft>(); shaft = GetComponentInChildren<RotorShaft>(true); engines = GetComponentsInChildren<TurbineEngine>(true); fan = GetComponentInChildren<DuctedFan>(true); vanes = GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("exhaustvane_")).Select(t => (t, t.localRotation, t.name[12] == 'L' ? -1f : 1f)).ToArray(); if (vanes.Length != 10) BlueThunderPlugin.Log.LogWarning($"exhaust vanes found: {vanes.Length} of 10"); }
    void Start()
    {
        v = volume(shaft); p = pitch(shaft); n = nominal(shaft); if (fan != null) { i0 = idle(fan); w0 = work(fan); } stock = engines.Select(e => (loud(e), cold(e), hot(e))).ToArray();
    }
    public readonly List<(UnityEngine.UI.Image box, TMPro.TextMeshProUGUI text)> Lamps = new List<(UnityEngine.UI.Image, TMPro.TextMeshProUGUI)>();
    public void Light()
    {
        var c = On ? NuclearOption.UIStyleSystem.ThemeManager.Active.ColorTheme.AllClear : Color.grey;
        foreach (var (box, text) in Lamps) if (text != null) { if (text.text != "WSPR") text.text = "WSPR"; text.color = c; if (box != null) box.color = c; }
    }
    public void Switch(bool on)
    {
        On = on; Light(); if (GameManager.IsLocalAircraft(aircraft)) SceneSingleton<AircraftActionsReport>.i?.ReportText(on ? "Whisper mode on" : "Whisper mode off", 5f);
    }
    void Update()
    {
        float to = On && !aircraft.disabled ? 1 : 0; if (shaft == null || Mathf.Approximately(amount, to)) return; amount = Mathf.MoveTowards(amount, to, Time.deltaTime / Change); float k = Mathf.SmoothStep(0, 1, amount);
        volume(shaft) = v * Mathf.Lerp(1, Loudness, k); pitch(shaft) = p * Mathf.Lerp(1, Pitch, k); nominal(shaft) = n * Mathf.Lerp(1, Rotor, k);
        foreach (var (t, still, side) in vanes) if (t != null) t.localRotation = still * Quaternion.Euler(0, side * 52f * k, 0); // the vanes in the exhausts close and the gas mixes with cold air before it gets out
        if (fan != null) { idle(fan) = i0 * Mathf.Lerp(1, Loudness, k); work(fan) = w0 * Mathf.Lerp(1, Loudness, k); }
        for (int i = 0; i < engines.Length; i++) if (engines[i] != null) { loud(engines[i]) = stock[i].loud * Mathf.Lerp(1, Loudness, k); cold(engines[i]) = stock[i].cold * Mathf.Lerp(1, Heat, k); hot(engines[i]) = stock[i].hot * Mathf.Lerp(1, Heat, k); }
        float hide = aircraft.definition.visibleRange * Seen * k; aircraft.ModifyVisibility(hidden - hide); hidden = hide;
        if (amount == to) BlueThunderPlugin.Log.LogInfo($"whisper {(On ? "on" : "off")}: rotor {shaft.GetRPM():f0} rpm, loudness {volume(shaft):f2}, heat {string.Join("/", engines.Select(e => hot(e).ToString("f2")))}, seen from {aircraft.GetVisibility():f0} m");
    }
}

// The pontoons float slice by slice: each slice lifts by how deep it sits and drags through the water, so the helicopter
// bobs, trims and heels, and a side with a shot-up float settles.
public class Floats : MonoBehaviour
{
    const int Slices = 12; const float Lift = 128000f /* N, both floats fully under */, Damping = 1700f, Sideways = 560f, Ahead = 55f, Swell = .035f;
    const float BagLift = 92000f /* N, all four bags fully under */, BagRadius = .32f, BagLong = 1.9f; const int Cuts = 5; struct Slice { public Vector3 at; public UnitPart part; public float lift, radius, drag; }
    readonly List<Slice> slices = new List<Slice>(), bags = new List<Slice>(), wetted = new List<Slice>(); Aircraft aircraft; float radius = .21f; bool stale;
    public float Wet { get; private set; } public bool Carried => slices.Count > 0;
    void Awake() => aircraft = GetComponent<Aircraft>();
    public void Refit() { stale = true; asked = Time.frameCount; } int asked; // stores just taken off are still there until the frame ends
    // the emergency bags, as full as they are now; nothing takes them away
    public void Blow(IEnumerable<(UnitPart part, Transform form)> list, float full)
    {
        bags.Clear(); if (list == null || full <= 0) return;
        foreach (var (part, form) in list) for (int i = 0; i < Cuts; i++) bags.Add(new Slice { part = part, at = transform.InverseTransformPoint(form.position + transform.forward * BagLong * ((i + .5f) / Cuts - .5f)), lift = BagLift / (4 * Cuts) * full, radius = BagRadius * Mathf.Lerp(.3f, 1, full), drag = 24f / (4 * Cuts) });
    }
    void Find()
    {
        stale = false; slices.Clear();
        foreach (var f in aircraft.partLookup.Where(q => q != null).SelectMany(q => q.GetComponentsInChildren<MeshFilter>()).Distinct()) if (f.sharedMesh != null && f.sharedMesh.name.ToLowerInvariant().Contains("pontoon"))
        {
            var r = f.GetComponent<Renderer>(); if (r == null || !r.enabled) continue; var b = f.sharedMesh.bounds; radius = b.extents.y; var part = f.GetComponentInParent<UnitPart>();
            for (int i = 0; i < Slices; i++) slices.Add(new Slice { part = part, lift = Lift / (2 * Slices), radius = radius, drag = 1, at = transform.InverseTransformPoint(f.transform.TransformPoint(b.center + Vector3.forward * b.size.z * ((i + .5f) / Slices - .5f))) });
        }
        BlueThunderPlugin.Log.LogInfo($"pontoons: {slices.Count} slices, radius {radius:f2}, first at {(slices.Count > 0 ? slices[0].at : Vector3.zero)}");
    }
    void FixedUpdate()
    {
        if (stale && Time.frameCount > asked + 1) Find(); wetted.Clear(); wetted.AddRange(slices); wetted.AddRange(bags); if (wetted.Count == 0 || !aircraft.LocalSim || aircraft.rb == null) { Wet = 0; return; }
        float wet = 0, sea = Datum.LocalSeaY, t = Time.timeSinceLevelLoad; if (transform.position.y - sea > 6) { Wet = 0; return; }
        Vector3 ahead = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized, side = Vector3.Cross(Vector3.up, ahead); var rb = aircraft.rb;
        foreach (var s in wetted)
        {
            if (s.part == null || s.part.IsDetached()) continue; float radius = s.radius, each = s.lift; var at = transform.TransformPoint(s.at); var world = at - Datum.origin.position;
            float level = sea + Swell * (Mathf.Sin(t * 1.1f + world.x * .5f) + Mathf.Sin(t * .73f + world.z * .37f)), under = Mathf.Clamp01((level - at.y + radius) / (2 * radius)); if (under <= 0) continue;
            float air = Mathf.Clamp01(s.part.hitPoints / 100f); var u = rb.GetPointVelocity(at); float a = Vector3.Dot(u, ahead), b = Vector3.Dot(u, side);
            float up = each * under * air + Mathf.Clamp(-u.y * Damping * s.drag * under, -each, each * 1.5f);
            var drag = ahead * (a * Mathf.Abs(a) * Ahead + a * 30f) + side * (b * Mathf.Abs(b) * Sideways + b * 200f);
            rb.AddForceAtPosition(Vector3.up * up - Vector3.ClampMagnitude(drag * s.drag * under, each), at); wet += under / wetted.Count;
        }
        Wet = wet;
    }
}
