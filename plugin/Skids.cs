using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

// The skid legs are springy tubes: they hang a little in the air, spread as the weight comes on and give in a hard landing. Only the drawing bends; the springs underneath are the game's own landing gear.
public class Skids : MonoBehaviour
{
    const float Rest = .058f /* how far the springs sit in when parked, which is how the skids are modelled */, Arm = .76f;
    static readonly AccessTools.FieldRef<LandingGear, float> squeeze = AccessTools.FieldRefAccess<LandingGear, float>("compressionDistance");
    static readonly AccessTools.FieldRef<LandingGear, Transform> stop = AccessTools.FieldRefAccess<LandingGear, Transform>("castPoint"); bool low;
    class Side { public Transform form; public LandingGear[] springs; public Vector3 root, at; public Quaternion still; public float sign, bend; } Side[] sides; class Strut { public Transform body, rod; public Quaternion bodyStill, rodStill; public Vector3 line; }
    readonly List<Strut> struts = new List<Strut>(); Aircraft aircraft; Floats pontoons; float most; bool down;
    void Awake()
    {
        aircraft = GetComponent<Aircraft>(); var all = GetComponentsInChildren<Transform>(true); sides = new[] { "L", "R" }.Select(s => { var f = all.FirstOrDefault(t => t.name == "form_skid_" + s); if (f == null) return null; float k = s == "L" ? -1 : 1;
            return new Side { form = f, sign = k, at = f.localPosition, still = f.localRotation, root = f.parent.InverseTransformPoint(transform.TransformPoint(new Vector3(k * .36f, -.50f, 0))), springs = all.Where(t => t.name.StartsWith("skidspring_" + s)).Select(t => t.GetComponentInChildren<LandingGear>(true)).ToArray() }; }).Where(s => s != null && s.springs.Length == 2).ToArray();
        foreach (var b in all.Where(t => t.name.StartsWith("shockbody_"))) { var r = all.FirstOrDefault(t => t.name == "shockrod_" + b.name.Substring(10)); if (r == null) continue; struts.Add(new Strut { body = b, rod = r, bodyStill = Quaternion.Inverse(transform.rotation) * b.rotation, rodStill = Quaternion.Inverse(transform.rotation) * r.rotation, line = transform.InverseTransformDirection(r.position - b.position) }); }
        if (struts.Count != 4) BlueThunderPlugin.Log.LogWarning($"shock struts found: {struts.Count} of 4");
        if (sides.Length != 2) BlueThunderPlugin.Log.LogWarning($"skids found: {sides.Length} of 2");
    }
    void LateUpdate()
    {
        if (pontoons == null) pontoons = GetComponent<Floats>(); bool floats = pontoons != null && pontoons.Carried; float deepest = 0;
        // the hulls reach 4 cm lower than the skids inside them, and so do the springs then
        if (floats != low) { low = floats; foreach (var g in sides.SelectMany(s => s.springs)) if (g != null && stop(g) != null) stop(g).position -= stop(g).up * (floats ? .042f : -.042f); }
        foreach (var s in sides)
        {
            if (s.form == null || s.springs.Any(g => g == null)) continue; float sink = s.springs.Average(g => squeeze(g)); deepest = Mathf.Max(deepest, sink); float want = floats ? 0 : Mathf.Clamp((sink - Rest) / Arm * Mathf.Rad2Deg, -4.4f, 24f);
            s.bend = Mathf.Lerp(s.bend, want, 1 - Mathf.Exp(-(want > s.bend ? 40f : 9f) * Time.deltaTime)); var q = Quaternion.Euler(0, 0, s.sign * s.bend); s.form.localRotation = q * s.still; s.form.localPosition = s.root + q * (s.at - s.root);
        }
        // each strut points from its eye on the belly to its eye on the crossbar, and the rod slides in the body as the legs give
        foreach (var s in struts) { if (s.body == null || s.rod == null) continue; var now = s.rod.position - s.body.position; if (now.sqrMagnitude > 1.2f) continue; var turn = transform.rotation * Quaternion.FromToRotation(s.line, transform.InverseTransformDirection(now)); s.body.rotation = turn * s.bodyStill; s.rod.rotation = turn * s.rodStill; }
        most = Mathf.Max(most, deepest); if (deepest > .01f != down) { down = !down; if (down) most = deepest; } if (down && most > 0 && deepest < most * .75f) { BlueThunderPlugin.Log.LogInfo($"skids took {most * 100:f0} cm, legs at {string.Join(" and ", sides.Select(s => s.bend.ToString("f1")))} degrees"); most = 0; }
    }
}
