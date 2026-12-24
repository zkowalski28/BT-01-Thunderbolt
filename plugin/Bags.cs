using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Emergency float bags. Four are rolled up under covers on the skid tubes. When the skids reach water without pontoons they fill with gas in two seconds and carry the helicopter.
// Set down on land they let the gas out again and go back under their covers. Every game sees the skids reach the water for itself, so nothing is sent.
public class Bags : MonoBehaviour
{
    const float Low = 1.34f /* skids below the middle */, Catch = .45f, Time_ = 1.8f, Fastest = 32f, Repack = 6f;
    class Bag { public Transform form; public Renderer look; public UnitPart part; public Vector3 home; }
    Bag[] bags; Aircraft aircraft; Floats floats; AudioSource hiss; float full, onLand, drop; bool deep; bool outNow; RaycastHit hit;
    public bool Out => outNow; public float Full => full;

    void Awake()
    {
        aircraft = GetComponent<Aircraft>(); bags = GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("floatbag_")).Select(t => new Bag { form = t, look = t.GetComponent<Renderer>(), part = t.GetComponentInParent<UnitPart>(), home = t.localPosition }).Where(b => b.look != null && b.part != null).ToArray();
        if (bags.Length != 4) BlueThunderPlugin.Log.LogWarning($"float bags found: {bags.Length} of 4"); hiss = GetComponentsInChildren<AudioSource>(true).FirstOrDefault(a => a.name == "baghiss"); Shape();
    }
    bool Land(float below) => Physics.Linecast(transform.position, transform.position - Vector3.up * (Low + below), out hit, PhysicsLayers.StaticsMask);
    void Shape()
    {
        foreach (var b in bags)
        {
            if (b.look == null) continue; b.look.enabled = full > .01f; float wide = Mathf.Lerp(.22f, 1, Mathf.Sqrt(full)), flap = full < 1 && outNow ? 1 + .05f * Mathf.Sin(Time.time * 31f + b.form.localPosition.z * 5f) * (1 - full) : 1; b.form.localPosition = b.home - b.form.parent.InverseTransformDirection(transform.up) * drop; b.form.localScale = new Vector3(wide * flap, wide / flap, Mathf.Lerp(.62f, 1, full));
        }
    }
    void Update()
    {
        if (floats == null) { floats = GetComponent<Floats>(); if (floats == null) return; }
        float skids = transform.position.y - Low - Datum.LocalSeaY;
        if (!outNow)
        {
            if (full > 0) { full = Mathf.Max(0, full - Time.deltaTime / 4f); Shape(); floats.Blow(null, 0); }
            if (floats.Carried || aircraft.disabled || skids > Catch || aircraft.speed > Fastest || transform.up.y < .3f || Land(1.2f)) return;
            outNow = true; onLand = 0; drop = 0; deep = aircraft.partLookup.Any(p => p != null && p.GetComponentsInChildren<Transform>().Any(t => t.name.StartsWith("BlueThunder_A8") || t.name.StartsWith("BlueThunder_A27"))); /* these two hang low, so the bags go under them */ if (hiss != null) hiss.Play(); BlueThunderPlugin.Log.LogInfo($"float bags out, skids {skids:f2} m over the water at {aircraft.speed:f0} m/s"); if (GameManager.IsLocalAircraft(aircraft)) SceneSingleton<AircraftActionsReport>.i?.ReportText("Float bags out", 5f); return;
        }
        float want = Land(.45f) ? -.13f : deep ? .15f : 0; if (full < 1 || drop != want) { full = Mathf.Min(1, full + Time.deltaTime / Time_); drop = Mathf.MoveTowards(drop, want, Time.deltaTime * .4f); Shape(); } /* on land they are pushed up beside the skids */
        floats.Blow(bags.Where(b => b.look != null && !b.part.IsDetached()).Select(b => (b.part, b.form)), full);
        onLand = skids > .1f && aircraft.speed < 2f && Land(.8f) ? onLand + Time.deltaTime : 0; if (onLand < Repack && !floats.Carried) return;
        outNow = false; floats.Blow(null, 0); BlueThunderPlugin.Log.LogInfo("float bags packed again"); if (GameManager.IsLocalAircraft(aircraft)) SceneSingleton<AircraftActionsReport>.i?.ReportText("Float bags packed", 4f);
    }
}
