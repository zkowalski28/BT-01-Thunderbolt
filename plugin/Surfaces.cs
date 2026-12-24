using System.Linq;
using UnityEngine;

// The flap pieces behind the stub wings and the rudders on the end plates. In a hover the flaps stand up out of the rotor's wash; they lie down as the helicopter picks up speed, and split a little in a roll. The rudders follow the pedals.
// Only for the eye: how the helicopter flies is untouched, and every player's game works it out from what it already knows of the helicopter.
public class Surfaces : MonoBehaviour
{
    class Flap { public Transform t; public Quaternion still; public Vector3 axis; public float side, at; public Renderer[] shown, wing; }
    class Rudder { public Transform t; public Quaternion still; public Vector3 axis; }
    const float Up = 30f, Split = 7f, Yaw = 20f; Aircraft aircraft; Flap[] flaps; Rudder[] rudders; float foot; bool raised;
    void Awake()
    {
        aircraft = GetComponent<Aircraft>(); var all = GetComponentsInChildren<Transform>(true); // before the sections come apart into bodies of their own
        flaps = all.Where(t => t.name.Length == 7 && t.name.StartsWith("flap") && t.name[5] == '_').Select(t =>
        {
            string s = t.name.Substring(6); float k = s == "L" ? -1 : 1;
            return new Flap { t = t, still = t.localRotation, side = k, axis = t.parent.InverseTransformDirection(transform.TransformDirection(new Vector3(1, -.0122f * k, .058f * k))).normalized, shown = t.GetComponentsInChildren<Renderer>(true), wing = all.Where(w => w.name.StartsWith("wing_" + s + "_")).Select(w => w.GetComponent<Renderer>()).Where(r => r != null).ToArray() };
        }).ToArray();
        rudders = all.Where(t => t.name == "rudder_L" || t.name == "rudder_R").Select(t => new Rudder { t = t, still = t.localRotation, axis = t.parent.InverseTransformDirection(transform.TransformDirection(new Vector3(t.name == "rudder_L" ? .2243f : -.2243f, 1, -.3206f))).normalized }).ToArray();
        if (flaps.Length != 4 || rudders.Length != 2 || flaps.Any(f => f.wing.Length != 4)) BlueThunderPlugin.Log.LogWarning($"moving surfaces found: {flaps.Length} of 4 flaps, {rudders.Length} of 2 rudders");
        Show();
    }
    // the wings are only there while something hangs on them, and so are their flaps
    // With something on the middle place the heavy wing with its one rack takes the place of the slim one with two.
    // A load on one side only still brings out both wings; the game itself shows just the loaded one.
    void Show()
    {
        var sets = aircraft.weaponManager != null ? aircraft.weaponManager.hardpointSets : null; if (sets != null && sets.Length == 11)
        {
            bool Has(int side, int n) => sets[1 + 2 * n + side].mount.WeaponMount != null; bool any = false; for (int i = 0; i < 6; i++) any |= Has(i % 2, i / 2); any |= Has(0, 4) || Has(1, 4);
            foreach (var f in flaps) { int side = f.side < 0 ? 0 : 1; bool own = Has(side, 4) || Has(side, 0) || Has(side, 1) || Has(side, 2); foreach (var w in f.wing) { if (w == null) continue; int n = w.name.EndsWith("_in") ? 0 : w.name.EndsWith("_out") ? 1 : w.name.EndsWith("_tip") ? 2 : 4; bool strong = Has(side, 4) || !own && Has(1 - side, 4), want = n == 4 ? strong : !strong && (Has(side, n) || any && !own && n == 2); if (w.enabled != want) w.enabled = want; } }
        }
        Shown();
    }
    // The racks of the game hang at different depths below their own zero: lift each until its top meets the foot of the heavy rack.
    public static void Snug(HardpointSet set)
    {
        foreach (var h in set.hardpoints) for (int i = 0; h.transform != null && i < h.transform.childCount; i++)
        {
            var t = h.transform.GetChild(i); float top = float.NegativeInfinity; foreach (var f in t.GetComponentsInChildren<MeshFilter>())
            {
                if (f.sharedMesh == null || !f.TryGetComponent<Renderer>(out _)) continue; var b = f.sharedMesh.bounds; var lo = Vector3.positiveInfinity; var hi = Vector3.negativeInfinity;
                for (int c = 0; c < 8; c++) { var p = h.transform.InverseTransformPoint(f.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1)))); lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); } if (lo.x < .02f && hi.x > -.02f) top = Mathf.Max(top, hi.y);
            }
            if (top > -.4f && top < -.005f) { t.localPosition += Vector3.up * (.005f - top); BlueThunderPlugin.Log.LogInfo($"{set.name}: {t.name} lifted {(.005f - top) * 1000:f0} mm to its rack"); }
        }
    }
    void Shown() { foreach (var f in flaps) { bool on = f.wing.Any(w => w != null && w.enabled); foreach (var r in f.shown) if (r != null && r.enabled != on) r.enabled = on; } }
    void LateUpdate()
    {
        Show(); var cam = SceneSingleton<CameraStateManager>.i; if (cam == null || !FastMath.InRange(transform.position, cam.transform.position, 200f)) return;
        var input = aircraft.GetInputs(); bool alive = aircraft.Ignition && !aircraft.disabled; float dt = Time.deltaTime, hover = alive ? Mathf.InverseLerp(38f, 14f, aircraft.speed) : 0, roll = alive ? Mathf.Clamp(input.roll, -1, 1) : 0;
        foreach (var f in flaps) { if (f.t == null) continue; f.at = Mathf.MoveTowards(f.at, Mathf.Clamp(Up * hover + Split * roll * f.side, 0, Up + Split), 25f * dt); f.t.localRotation = Quaternion.AngleAxis(f.at, f.axis) * f.still; }
        foot = Mathf.MoveTowards(foot, alive ? Mathf.Clamp(input.yaw, -1, 1) : 0, 4f * dt); foreach (var r in rudders) if (r.t != null) r.t.localRotation = Quaternion.AngleAxis(-Yaw * foot, r.axis) * r.still;
        bool up = hover > .5f; if (up != raised) { raised = up; BlueThunderPlugin.Log.LogInfo($"flaps {(up ? "rising" : "lying down")} at {aircraft.speed * 3.6f:f0} km/h"); }
    }
}
