using System.Collections.Generic;
using System.Linq;
using BepInEx;
using HarmonyLib;
using UnityEngine;

// Everything the Blue Thunder does that the game has no part for. Touches no other aircraft.
[BepInPlugin("zander.bluethunder.pontoons", "Thunderbolt Systems", "2.23.0")]
public class BlueThunderPlugin : BaseUnityPlugin
{
    public static BepInEx.Logging.ManualLogSource Log;
    void Awake() { Log = Logger; foreach (var t in new[] { typeof(BlueThunderPlugin), typeof(GrenadeSight), typeof(CannonShots), typeof(TetherPatches), typeof(TetherHeard), typeof(LampHeard), typeof(StoresPagePatch), typeof(TorchPatches), typeof(ZipperPatches), typeof(MonarchPatches), typeof(BlackoutPatches), typeof(MarlinPatches), typeof(LancePatches), typeof(HoistPatches), typeof(Loadouts), typeof(StarPods), typeof(LoudspeakerPatches), typeof(MinePatches), typeof(DrifterPatches), typeof(SentryPatches), typeof(SkipperPatches), typeof(SmokePatches), typeof(FixedSkids), typeof(Stiff), typeof(Voices), typeof(ArsenalPatches), typeof(LaserNosePatches), typeof(BellyGunPatches), typeof(Lent) }) try { Harmony.CreateAndPatchAll(t); } catch (System.Exception e) { Log.LogError($"{t.Name} could not be set up, the rest goes on: {e}"); } UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, _) => { var all = Encyclopedia.i; if (all == null) return; Fits.Fill(all); Lent.Offer(all); }; FlightModel.Install(); TowedDecoy.Install(); ServicePods.Install(); Dazzlers.Install(); }

    [HarmonyPostfix, HarmonyPatch(typeof(Aircraft), nameof(Aircraft.Awake))]
    static void Built(Aircraft __instance) { if (__instance.definition != null && __instance.definition.jsonKey == "BlueThunder") { var g = __instance.gameObject; g.AddComponent<BlueThunder>(); g.AddComponent<Bags>(); g.AddComponent<DashBreak>(); g.AddComponent<Rescue>(); g.AddComponent<Curtain>(); g.AddComponent<Whisper>(); g.AddComponent<Floats>(); g.AddComponent<Searchlights>(); g.AddComponent<ServicePods>(); g.AddComponent<Dazzlers>(); g.AddComponent<LaserNose>(); g.AddComponent<CockpitLife>(); g.AddComponent<MissileEye>(); g.AddComponent<Grenades>(); g.AddComponent<EngineBay>(); g.AddComponent<GroundPower>(); g.AddComponent<Ears>(); g.AddComponent<Crew>(); g.AddComponent<Skids>(); g.AddComponent<FixedSkids>(); g.AddComponent<FireBottles>(); g.AddComponent<Surfaces>(); g.AddComponent<FlightModel>(); Voices.Route(g); } }

    // the radar switch of this helicopter is its whisper mode
    [HarmonyPostfix, HarmonyPatch(typeof(PilotPlayerState), "PlayerControls")]
    static void Key(PilotPlayerState __instance) { if (GameManager.flightControlsEnabled && GameManager.playerInput.GetButtonDown("Radar") && GameManager.GetLocalAircraft(out var a) && a.radar == null && a.GetComponent<Whisper>() != null) a.CmdToggleRadar(); }
    [HarmonyPostfix, HarmonyPatch(typeof(RadialMenuAction), nameof(RadialMenuAction.AllowedOnAircraft))]
    static void Offered(Aircraft aircraft, RadialMenuAction.ActionType ___actionType, ref bool __result) { if (___actionType == RadialMenuAction.ActionType.Radar && aircraft.GetComponent<Whisper>() != null) __result = true; }
    [HarmonyPrefix, HarmonyPatch(typeof(Aircraft), "UserCode_CmdToggleRadar_1821461427")]
    static bool Ask(Aircraft __instance) { var w = __instance.GetComponent<Whisper>(); if (w == null) return true; send.Invoke(__instance, new object[] { !w.On }); return false; }
    [HarmonyPrefix, HarmonyPatch(typeof(Aircraft), "UserCode_RpcToggleRadar_1325449311")]
    static bool Told(Aircraft __instance, bool activated) { var w = __instance.GetComponent<Whisper>(); if (w == null) return true; w.Switch(activated); return false; }
    // the radar slot of the status panels (head-up and on the dashboard) shows whisper mode instead
    [HarmonyPostfix, HarmonyPatch(typeof(SystemStatusDisplay), nameof(SystemStatusDisplay.Initialize)), HarmonyPatch(typeof(SystemStatusDisplay), nameof(SystemStatusDisplay.Refresh))]
    static void Shown(Aircraft ___aircraft, UnityEngine.UI.Image ___systemRadarImg, TMPro.TextMeshProUGUI ___systemRadarTxt) => Lamp(___aircraft, ___systemRadarImg, ___systemRadarTxt);
    [HarmonyPostfix, HarmonyPatch(typeof(SystemIcons), "OnSetRadar")]
    static void Shown2(Aircraft ___aircraft, UnityEngine.UI.Image ___radarFrame, TMPro.TextMeshProUGUI ___radarText) => Lamp(___aircraft, ___radarFrame, ___radarText);
    static void Lamp(Aircraft aircraft, UnityEngine.UI.Image box, TMPro.TextMeshProUGUI text)
    {
        if (aircraft == null || !aircraft.TryGetComponent<Whisper>(out var w)) return; w.Lamps.RemoveAll(q => q.text == null); if (!w.Lamps.Any(q => q.text == text)) w.Lamps.Add((box, text)); w.Light();
    }
    static readonly System.Reflection.MethodInfo send = AccessTools.Method(typeof(Aircraft), "RpcToggleRadar");

    // The game's pilot fires only with its nose within half a degree or so of the target. Right for a cannon; the grenade launcher scatters its shells over ten metres and more, so it may fire from further off.
    [HarmonyPostfix, HarmonyPatch(typeof(AIHeloCombatState), "UseBoresightWeapon")]
    static void Lob(AIHeloCombatState __instance, Aircraft ___aircraft, Pilot ___pilot, Unit ___currentTarget, WeaponInfo ___currentWeaponInfo, float ___targetDist, GlobalPosition ___destination)
    {
        if (___currentTarget == null || ___currentWeaponInfo == null || ___currentWeaponInfo.shortName != "GP-40" || ___targetDist > 1500f || ___aircraft.GetComponent<Grenades>() == null) return;
        float off = Vector3.Angle(___aircraft.transform.forward, ___destination - ___aircraft.GlobalPosition()), tight = 150f * ___currentTarget.maxRadius / ___targetDist, wide = 150f * (___currentTarget.maxRadius + 8f) / ___targetDist;
        if (off >= tight && off < wide) ___pilot.Fire();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HardpointSet), nameof(HardpointSet.SpawnMounts)), HarmonyPatch(typeof(HardpointSet), nameof(HardpointSet.RemoveMounts))]
    static void Fitted(HardpointSet __instance)
    {
        if (__instance.hardpoints.Count == 0) return; var on = __instance.hardpoints[0].part; if (on != null && on.parentUnit != null && on.parentUnit.TryGetComponent<BlueThunder>(out var h)) h.Balance(__instance);
        if (__instance.name.EndsWith("middle wing") && on != null && on.parentUnit != null && on.parentUnit.TryGetComponent<Surfaces>(out _)) Surfaces.Snug(__instance);
        if (on != null && on.parentUnit != null && on.parentUnit.TryGetComponent<LaserNose>(out var ln)) ln.Fit(__instance);
        if (on != null && on.parentUnit != null && on.parentUnit.TryGetComponent<Searchlights>(out var s)) s.Refit();
        if (on != null && on.parentUnit != null && on.parentUnit.TryGetComponent<ServicePods>(out var sp)) sp.Refit();
        if (on != null && on.parentUnit != null && on.parentUnit.TryGetComponent<Dazzlers>(out var dz)) dz.Refit();
        if (on != null && on.parentUnit != null && on.parentUnit.TryGetComponent<Grenades>(out var q)) q.Refit();
        if (__instance.name != "Floats" || __instance.hardpoints.Count == 0) return;
        var part = __instance.hardpoints[0].part; if (part != null && part.parentUnit != null && part.parentUnit.TryGetComponent<Floats>(out var f)) f.Refit();
    }
}

public class BlueThunder : MonoBehaviour
{
    // The game counts a section as gone only when it is half a metre away and has also turned ten degrees
    // (AeroPart.CheckAttachment). Skids and the gun drop flat, so here distance alone is enough.
    class Link { public AeroPart part; public Transform parent; public Vector3 at; public bool held; public float loose; }
    readonly List<Link> links = new List<Link>(); Aircraft aircraft; int next;

    // The gun and its rounds weigh 300 kg and sit in the nose. Without them the helicopter is tail-heavy and can rear up and over, so ballast takes their place.
    const float Ballast = 160f; bool ballast; DuctedFan fan;
    public bool FanRuns => fan != null && fan.GetRPM() >= 1000f;
    public void Balance(HardpointSet set)
    {
        if (aircraft == null || aircraft.weaponManager == null || set != aircraft.weaponManager.hardpointSets[0]) return;
        var part = set.hardpoints[0].part; if (part == null || part.rb == null) return;
        bool want = set.mount.WeaponMount == null; if (want == ballast) return;
        ballast = want; part.ModifyMass(want ? Ballast : -Ballast); Debug.Log("[Blue Thunder] nose ballast " + (want ? "in" : "out"));
    }

    void Awake()
    {
        aircraft = GetComponent<Aircraft>();
        fan = GetComponentInChildren<DuctedFan>(true);
        foreach (var p in GetComponentsInChildren<AeroPart>(true)) if (p.transform.parent != null && p.transform.parent.GetComponentInParent<AeroPart>() != null) links.Add(new Link { part = p, parent = p.transform.parent, at = p.transform.localPosition });
    }

    void FixedUpdate()
    {
        if (links.Count == 0 || !aircraft.LocalSim) return;
        next = (next + 1) % links.Count; var l = links[next];
        if (l.part == null || l.parent == null || l.part.rb == null || l.part.IsDetached()) { links.RemoveAt(next); return; }
        // a section whose joints have all broken can come to rest on the airframe and ride along; after a second it is pushed off
        var joints = l.part.Joints; if (joints != null && joints.Length > 0)
        {
            if (joints.Any(j => j.joint != null)) { l.held = true; l.loose = 0; }
            else if (l.held)
            {
                if (l.loose == 0) l.loose = Time.time;
                else if (Time.time - l.loose > 1.2f)
                {
                    var away = l.part.transform.position - aircraft.transform.position; away -= Vector3.Project(away, aircraft.transform.forward); l.part.rb.linearVelocity += away.normalized * 3f - aircraft.transform.forward * 2f;
                    BlueThunderPlugin.Log.LogInfo($"pushed off a loose {l.part.name}"); aircraft.BreakPart(l.part.id, l.part.rb.linearVelocity, l.part.transform.position - aircraft.transform.position); links.RemoveAt(next); return;
                }
            }
        }
        if ((l.parent.InverseTransformPoint(l.part.transform.position) - l.at).sqrMagnitude > 1f) { aircraft.BreakPart(l.part.id, l.part.rb.linearVelocity, l.part.transform.position - aircraft.transform.position); links.RemoveAt(next); }
    }
}
