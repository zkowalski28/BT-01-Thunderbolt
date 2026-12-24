using System.Linq;
using UnityEngine;

// Parked with the engines stopped, the covers over both engines, the gearbox and the tail shaft and the doors of the equipment, avionics and ammunition bays swing up; they close as soon as an engine is started. The compressor behind each intake turns with its engine.
// Only for the eye: every player's game works it out from what it already knows of the helicopter.
public class EngineBay : MonoBehaviour
{
    class Side { public string name; public Transform cover, wheel; public Transform[] doors; public TurbineEngine engine; public Quaternion shut, still; public float sign, turned; }
    Aircraft aircraft; Side[] sides; float open, speed, rest; bool was;
    // lids over the gearbox and the tail shaft, doors of the equipment bays: hinge line in the helicopter's own axes and how far they swing
    class Lid { public Transform t; public Quaternion shut; public Vector3 axis; public float angle; } readonly System.Collections.Generic.List<Lid> lids = new System.Collections.Generic.List<Lid>();
    static readonly Vector3 Shaft = new Vector3(0, -.0625f, 1).normalized;
    void Awake()
    {
        aircraft = GetComponent<Aircraft>(); var all = GetComponentsInChildren<Transform>(true); var engines = GetComponentsInChildren<TurbineEngine>(true); // before the sections come apart into bodies of their own
        sides = new[] { "L", "R" }.Select(s => new Side { name = s, sign = s == "L" ? -1 : 1, cover = all.FirstOrDefault(t => t.name == "cowl_" + s), wheel = all.FirstOrDefault(t => t.name == "compressor_" + s), doors = all.Where(t => t.name == "baydoor1_" + s || t.name == "baydoor2_" + s).ToArray(), engine = engines.FirstOrDefault(e => e.name == "engine_" + s) }).Where(s => s.cover != null && s.wheel != null && s.engine != null).ToArray();
        foreach (var s in sides) { s.shut = s.cover.localRotation; s.still = s.wheel.localRotation; }
        void Add(string name, Vector3 axis, float angle) { var t = all.FirstOrDefault(q => q.name == name); if (t != null) lids.Add(new Lid { t = t, shut = t.localRotation, axis = t.InverseTransformDirection(transform.TransformDirection(axis)), angle = angle }); else BlueThunderPlugin.Log.LogWarning("no " + name); }
        Add("gearlid", Vector3.forward, 105); /* the tail shaft cover stays shut: only a mechanic would open it */ Add("equipdoor_L", new Vector3(-.105f, 0, 1).normalized, -100); Add("equipdoor_R", new Vector3(.105f, 0, 1).normalized, 100);
        foreach (int k in new[] { -1, 1 }) { string s = k < 0 ? "L" : "R"; Add("oxydoor_" + s, new Vector3(k * .1322f, 0, 1).normalized, k * 65); Add("batdoor_" + s, new Vector3(k * .1019f, 0, 1).normalized, k * 100); }
        if (sides.Length != 2) BlueThunderPlugin.Log.LogWarning($"engine covers found: {sides.Length} of 2");
    }
    void Update()
    {
        bool parked = !aircraft.Ignition && aircraft.speed < 1f && aircraft.radarAlt < 4f && sides.All(s => s.engine == null || s.engine.RPMRatio < .05f);
        rest = parked ? rest + Time.deltaTime : 0; bool want = rest > 2f;
        if (want != was) { was = want; BlueThunderPlugin.Log.LogInfo("engine covers " + (want ? "opening" : "closing")); }
        open = Mathf.SmoothDamp(open, want ? 1 : 0, ref speed, want ? .9f : .35f); bool near = SceneSingleton<CameraStateManager>.i != null && FastMath.InRange(transform.position, SceneSingleton<CameraStateManager>.i.transform.position, 150f);
        foreach (var l in lids) if (l.t != null) l.t.localRotation = l.shut * Quaternion.AngleAxis(l.angle * open, l.axis);
        foreach (var s in sides)
        {
            if (s.cover != null) s.cover.localRotation = s.shut * Quaternion.Euler(0, 0, s.sign * 100f * open); foreach (var d in s.doors) if (d != null) d.localRotation = Quaternion.Euler(0, 0, s.sign * 92f * open);
            if (near && s.wheel != null && s.engine != null && s.engine.RPMRatio > .001f) { s.turned = (s.turned + Mathf.Min(s.engine.RPMRatio, 1f) * 1900f * Time.deltaTime) % 360f; s.wheel.localRotation = s.still * Quaternion.Euler(0, 0, s.turned); }
        }
    }
}
