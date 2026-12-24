using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

// The skids are fixed: there is nothing to lower or raise. The game ties a lot to its gear switch (locked weapons, hidden target markers, warnings), so for this helicopter the switch
// stays at "up" for good, whoever moves it, and the springs under the skids carry on working all the same.
public class FixedSkids : MonoBehaviour
{
    static readonly Type light = typeof(NavLights).GetNestedType("NavLight", BindingFlags.NonPublic); static readonly FieldInfo list = AccessTools.Field(typeof(NavLights), "navLights"), mode = AccessTools.Field(light, "controlState"); static readonly MethodInfo turn = AccessTools.Method(light, "Toggle"), landing = AccessTools.Method(typeof(TargetCam), "TargetCam_OnSetGear");
    Aircraft aircraft; NavLights lights; TargetCam cam; bool lit, viewing, met; float next;
    static bool Ours(Aircraft a) => a != null && a.definition != null && a.definition.jsonKey == "BlueThunder";
    // The glow of a lamp is a flat spark in front of its glass: from behind, and so from the cockpit, it must not show.
    (Light lamp, ParticleSystemRenderer[] glow)[] lamps;
    Renderer[] faces; bool dark, burning; bool? should; public bool Shut { get; private set; } // the pilot has switched every outside light off
    static bool ordered;
    void Awake()
    {
        // loading puts our two see-through blur materials back among the solid ones, where the ground and sky are painted over them
        if (!ordered) foreach (var m in Resources.FindObjectsOfTypeAll<Material>()) if (m.name == "BT_RotorBlur" || m.name == "BT_FanBlur") { m.renderQueue = 3000; ordered = true; } else if (m.name == "BT_Bubble" || m.name == "BT_HoleRing" || m.name.StartsWith("BT_Beam") || m.name.StartsWith("BT_Ray")) m.renderQueue = 3048; /* the game puts its own shader in and forgets the order */
        faces = GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith("lamplit_")).ToArray();
        lamps = GetComponentsInChildren<Light>(true).Where(l => l.name.StartsWith("spotlight_")).Select(l => (l, l.GetComponentsInChildren<ParticleSystemRenderer>(true))).ToArray();
    }
    // The headlamps burn only at night. The lit face shows while they burn and are looked at from the front; a lamp whose side panel is shot away stays dark.
    static bool Night() { var l = NetworkSceneSingleton<LevelInfo>.i; return l != null && (l.timeOfDay < 6f || l.timeOfDay >= 18f); }
    void Lamps() { foreach (var (lamp, _) in lamps) if (lamp != null && lamp.gameObject.activeSelf != burning) lamp.gameObject.SetActive(burning); var eye = Camera.main; foreach (var f in faces) if (f != null) { bool on = burning && eye != null && Vector3.Dot(eye.transform.position - f.transform.position, f.transform.forward) > 0; if (f.enabled != on) f.enabled = on; } }
    void LateUpdate() { foreach (var (lamp, glow) in lamps) if (lamp != null) Front(lamp.transform, glow); Lamps(); }
    public static void Front(Transform lamp, params ParticleSystemRenderer[] glow) { var eye = Camera.main; if (eye == null) return; bool seen = Vector3.Dot(eye.transform.position - lamp.position, lamp.forward) > 0; foreach (var g in glow) if (g != null && g.enabled != seen) g.enabled = seen; }
    void Start() { BlueThunderPlugin.Log.LogInfo($"landing lamps: {lamps.Length} with {lamps.Sum(l => l.glow.Length)} glows"); aircraft = GetComponent<Aircraft>(); lights = GetComponentInChildren<NavLights>(true);
        foreach (var (lamp, _) in lamps) { var part = lamp.GetComponentInParent<UnitPart>(true); if (part != null) part.OnDetach += _ => { lamps = lamps.Where(q => q.lamp != lamp).ToArray(); lamp.gameObject.SetActive(false); faces = faces.Where(f => f != null && f.transform.parent != lamp.transform.parent && f.GetComponentInParent<UnitPart>(true) != part).ToArray(); foreach (var f in part.GetComponentsInChildren<MeshRenderer>(true)) if (f.name.StartsWith("lamplit_")) f.enabled = false; }; }
        cam = GetComponentInChildren<TargetCam>(true); }
    void Switch(bool on) { lit = on; burning = on && dark; if (lights != null) foreach (var l in (Array)list.GetValue(lights)) if (l != null && (int)mode.GetValue(l) != 0) { mode.SetValue(l, Enum.ToObject(mode.FieldType, 1)); turn.Invoke(l, new object[] { on }); } }
    [HarmonyPrefix, HarmonyPatch(typeof(NavLights), nameof(NavLights.ToggleNavLights))]
    static bool Key(Aircraft ___aircraft) { if (!Ours(___aircraft) || !___aircraft.TryGetComponent<FixedSkids>(out var f)) return true; bool any = f.lit || f.TryGetComponent<Searchlights>(out var s) && s.Burning; f.Shut = any; f.Switch(!any); BlueThunderPlugin.Log.LogInfo("light key: outside lights " + (any ? "off" : "on")); return false; }
    void Update()
    {
        if (Time.time < next || aircraft == null) return; next = Time.time + .25f; if (aircraft.gearState == LandingGear.GearState.Uninitialized || aircraft.disabled) return;
        float up = aircraft.radarAlt;
        // Navigation lights: on by themselves near the ground, and all night at any height. The light key turns everything off, searchlight too, and it stays off until the key is pressed again; by day it leaves the headlamps dark.
        dark = Night(); bool cold = !aircraft.Ignition && up < 1f; /* parked with the engines off by day they stay dark, or they would bathe the open engine bays in red and green */ bool want = dark || !cold && (should == true ? up < 15f : up < 1f); if (want != should) { should = want; if (!Shut) Switch(want); } burning = dark && lit;
        // The view down to the landing spot comes up by itself when low and slow with nothing targeted.
        if (cam == null || !aircraft.LocalSim || aircraft.Player == null) return; bool free = aircraft.weaponManager != null && aircraft.weaponManager.GetTargetList().Count == 0, see = free && (viewing ? up < 25f && aircraft.speed < 20f : up < 15f && aircraft.speed < 12f);
        if (see != viewing || !met) { viewing = see; if (see || met) landing.Invoke(cam, new object[] { new Aircraft.OnSetGear { gearState = see ? LandingGear.GearState.LockedExtended : LandingGear.GearState.LockedRetracted } }); met = true; }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(Aircraft), nameof(Aircraft.SetGear), typeof(bool))]
    static bool Asked(Aircraft __instance, ref bool deployed) { if (!Ours(__instance)) return true; if (__instance.gearState == LandingGear.GearState.LockedRetracted && !__instance.gearDeployed) return false; deployed = false; return true; }
    [HarmonyPrefix, HarmonyPatch(typeof(Aircraft), "GearStateChanged")]
    static void Changed(Aircraft __instance, ref bool gearDeployed) { if (Ours(__instance)) gearDeployed = false; }
    [HarmonyPrefix, HarmonyPatch(typeof(Aircraft), "UserCode_CmdSetGear_-1969689879")]
    static void Told(Aircraft __instance, ref bool deployed) { if (Ours(__instance)) deployed = false; }
    [HarmonyPrefix, HarmonyPatch(typeof(Aircraft), nameof(Aircraft.SetGear), typeof(LandingGear.GearState))]
    static void Set(Aircraft __instance, ref LandingGear.GearState gearState) { if (Ours(__instance)) gearState = LandingGear.GearState.LockedRetracted; }
    // the springs: always out, and the drag of the skids is part of the helicopter's own
    [HarmonyPrefix, HarmonyPatch(typeof(LandingGear), "LandingGear_OnSetGear")]
    static void Spring(Aircraft ___aircraft, float ___retractedDrag, ref float ___extendedDrag, ref Aircraft.OnSetGear e) { if (!Ours(___aircraft)) return; ___extendedDrag = ___retractedDrag; e.gearState = LandingGear.GearState.LockedExtended; }
    // nobody asks for gear that is not there
    [HarmonyPrefix, HarmonyPatch(typeof(GearIndicator), nameof(GearIndicator.Refresh))]
    static void Quiet(Aircraft ___aircraft, ref bool ___lowerGearWarning) { if (Ours(___aircraft)) ___lowerGearWarning = false; }
    [HarmonyPrefix, HarmonyPatch(typeof(NuclearOption.PhysicalHUD.PhysicalGearIndicator), nameof(NuclearOption.PhysicalHUD.PhysicalGearIndicator.Refresh))]
    static void Quiet2(Aircraft ___aircraft, ref bool ___lowerGearWarning) { if (Ours(___aircraft)) ___lowerGearWarning = false; }
    [HarmonyPostfix, HarmonyPatch(typeof(RadialMenuAction), nameof(RadialMenuAction.AllowedOnAircraft))]
    static void Menu(Aircraft aircraft, RadialMenuAction.ActionType ___actionType, ref bool __result) { if (___actionType == RadialMenuAction.ActionType.Gear && Ours(aircraft)) __result = false; }
}
