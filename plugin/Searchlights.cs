using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Turns every searchlight on the helicopter to where the pilot looks from the cockpit, as the gun and the wire-guided missile do. From outside, and for computer pilots: at the first selected target
// within the lamp's reach, else ahead and a little down. The pilot's own game sends the direction five times a second along the road the game has for gun turrets, under a station number no helicopter has.
public class Searchlights : MonoBehaviour
{
    const float Rate = 120f /* degrees a second, as quick as the gun */, Pan = 110f, Down = 85f, Up = 20f, Reach = 1800f;
    public const byte Line = 254; float sent = -9; Vector3 way; class Lamp { public Transform mount, yoke, lamp; public Light light; public GameObject lens; public ParticleSystem glow; public float pan, tilt = 12f; }
    readonly List<Lamp> lamps = new List<Lamp>(); Aircraft aircraft; bool stale; float told; FixedSkids key; public bool Burning => lamps.Count > 0 && Lit; bool Lit => !aircraft.disabled && aircraft.Ignition && !(key != null && key.Shut);
    void Awake() { aircraft = GetComponent<Aircraft>(); key = GetComponent<FixedSkids>(); }
    public void Refit() { stale = true; asked = Time.frameCount; } int asked; // stores just taken off are still there until the frame ends
    void Find()
    {
        stale = false; lamps.Clear();
        foreach (var l in aircraft.partLookup.Where(q => q != null).SelectMany(q => q.GetComponentsInChildren<Light>(true)).Distinct()) if (l.name == "beam" && l.transform.parent.name == "lamp") { var lamp = l.transform.parent; lamps.Add(new Lamp { light = l, glow = l.GetComponent<ParticleSystem>(), lens = lamp.Find("lit")?.gameObject, lamp = lamp, yoke = lamp.parent, mount = lamp.parent.parent}); }
        if (lamps.Count > 0) BlueThunderPlugin.Log.LogInfo($"searchlights: {lamps.Count}");
    }
    void LateUpdate()
    {
        if (stale && Time.frameCount > asked + 1) Find(); if (lamps.Count == 0) return;
        var targets = aircraft.weaponManager != null ? aircraft.weaponManager.GetTargetList() : null; var target = targets != null && targets.Count > 0 ? targets[0] : null; if (key == null) key = GetComponent<FixedSkids>(); bool lit = Lit;
        var view = SceneSingleton<CameraStateManager>.i; if (aircraft.Player != null && aircraft.LocalSim && GameManager.IsLocalAircraft(aircraft) && view != null && view.currentState == view.cockpitState)
        {
            var f = view.transform.forward; Tether.Told(aircraft, f); if (lit && Time.time - sent > .2f && (Vector3.Angle(f, way) > .3f || Time.time - sent > .8f)) { sent = Time.time; way = f; aircraft.SetTurretVector(Line, f); }
        }
        bool led = Tether.Sight(aircraft, 1.6f, out var sight);
        foreach (var l in lamps)
        {
            if (l.lamp == null || l.mount == null) continue; float pan = 0, tilt = 12f; bool held = false;
            if (led) { var d = l.mount.InverseTransformDirection(sight); pan = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; tilt = -Mathf.Asin(Mathf.Clamp(d.y, -1, 1)) * Mathf.Rad2Deg; }
            else if (target != null) { var d = l.mount.InverseTransformPoint(target.transform.position) - l.yoke.localPosition; if (d.magnitude < Reach) { pan = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; tilt = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg; held = Mathf.Abs(pan) < Pan && tilt < Down && tilt > -Up; } }
            l.pan = Mathf.MoveTowards(l.pan, Mathf.Clamp(pan, -Pan, Pan), Rate * Time.deltaTime); l.tilt = Mathf.MoveTowards(l.tilt, Mathf.Clamp(tilt, -Up, Down), Rate * Time.deltaTime);
            l.yoke.localRotation = Quaternion.Euler(0, l.pan, 0); l.lamp.localRotation = Quaternion.Euler(l.tilt, 0, 0); if (l.light.gameObject.activeSelf != lit) { l.light.gameObject.SetActive(lit); if (l.lens != null) l.lens.SetActive(lit); }
            if (lit && l.glow != null) FixedSkids.Front(l.light.transform, l.glow.GetComponent<ParticleSystemRenderer>());
            if (lit && l.glow != null && l.glow.particleCount == 0) l.glow.Emit(1); // the stock glow is one lasting spark that does not light itself on a mount
            if (led && Time.time > told + 5f) { told = Time.time; BlueThunderPlugin.Log.LogInfo($"searchlight on the sight: off by {Vector3.Angle(l.lamp.forward, sight):f1} degrees, pan {l.pan:f0} tilt {l.tilt:f0}"); }
            if (held && Time.time > told + 5f) { told = Time.time; BlueThunderPlugin.Log.LogInfo($"searchlight on {target.name}: off by {Vector3.Angle(l.lamp.forward, target.transform.position - l.lamp.position):f1} degrees"); }
        }
    }
}

// The host hears a player's lamp here and passes it on; every other game hears it from the host.
[HarmonyLib.HarmonyPatch]
static class LampHeard
{
    static IEnumerable<System.Reflection.MethodBase> TargetMethods() => HarmonyLib.AccessTools.GetDeclaredMethods(typeof(Aircraft)).Where(m => m.Name.StartsWith("UserCode_CmdSetTurretVector") || m.Name.StartsWith("UserCode_RpcSetTurretVector"));
    [HarmonyLib.HarmonyPrefix]
    static bool Heard(System.Reflection.MethodBase __originalMethod, Aircraft __instance, byte weaponStationIndex, Vector3Compressed direction)
    {
        if (weaponStationIndex != Searchlights.Line) return true; if (!NetworkFloatHelper.Validate(direction, false, null)) return false;
        if (__originalMethod.Name.Contains("Cmd")) { Tether.Told(__instance, direction.Decompress()); __instance.RpcSetTurretVector(weaponStationIndex, direction); } else if (!__instance.LocalSim) Tether.Told(__instance, direction.Decompress());
        return false;
    }
}
