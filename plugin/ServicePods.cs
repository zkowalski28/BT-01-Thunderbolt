using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

// Service pods: parked, their doors fold down and the helicopter becomes a supply point of the game's own kind. Friendly vehicles, ships and other aircraft that stand close by are rearmed out of the pods,
// and damaged buildings nearby are repaired. Parked beside another supply point the pods fill up again. The host hands things out; the doors are worked out by every player's game.
public class ServicePods : MonoBehaviour
{
    const float Each = 400 /* kg of ammunition a pod */, Reach = 70, Mend = 150, Rate = 5;
    class Pod { public Transform left, right; public Quaternion shutL, shutR; }
    readonly List<Pod> pods = new List<Pod>(); Aircraft aircraft; Rearmer store; FactionHQ open; int fitted; float rest, swing, speed, next; bool stale, was; int asked; float gave;
    void Awake() => aircraft = GetComponent<Aircraft>();
    public void Refit() { stale = true; asked = Time.frameCount; }
    static readonly AccessTools.FieldRef<Rearmer, Transform> Door = AccessTools.FieldRefAccess<Rearmer, Transform>("accessTransform"); static readonly AccessTools.FieldRef<Rearmer, float> Most = AccessTools.FieldRefAccess<Rearmer, float>("maxCapacity");
    void Find()
    {
        stale = false; pods.Clear(); foreach (var t in aircraft.partLookup.Where(q => q != null).SelectMany(q => q.GetComponentsInChildren<Transform>(true)).Where(t => t.name == "servicedoor_L").Distinct()) { var r = t.parent.Find("servicedoor_R"); pods.Add(new Pod { left = t, right = r, shutL = t.localRotation, shutR = r.localRotation }); }
        if (pods.Count == fitted) return; float used = store != null ? Most(store) - store.Capacity : 0; fitted = pods.Count; if (fitted == 0) { Close(); if (store != null) { Destroy(store); store = null; } return; }
        if (store == null) { store = gameObject.AddComponent<Rearmer>(); store.Range = Reach; store.AvailableForMission = false; store.OnRearmProcessed += Given; used = 0; }
        Most(store) = Each * fitted; store.Capacity = Mathf.Max(0, Each * fitted - used); BlueThunderPlugin.Log.LogInfo($"service pods: {fitted}, {store.Capacity:f0} kg");
    }
    void Given(RearmerEventArgs e) { if (e.RearmedUnit == null) return; BlueThunderPlugin.Log.LogInfo($"service pods rearmed {e.RearmedUnit.unitName}, {store.Capacity:f0} kg left"); }
    void Close() { if (open != null && store != null) open.RearmMissionController.DeregisterRearmer(store); open = null; }
    void Update()
    {
        if (stale && Time.frameCount > asked + 1) Find(); if (fitted == 0) return;
        bool parked = !aircraft.disabled && aircraft.speed < 1f && aircraft.radarAlt < 4f && aircraft.pilots != null; rest = parked ? rest + Time.deltaTime : 0; bool want = rest > 1.5f; swing = Mathf.SmoothDamp(swing, want ? 1 : 0, ref speed, want ? .6f : .25f);
        foreach (var p in pods) if (p.left != null && p.right != null) { p.left.localRotation = p.shutL * Quaternion.Euler(0, 0, 112 * swing); p.right.localRotation = p.shutR * Quaternion.Euler(0, 0, -112 * swing); }
        if (want != was) { was = want; BlueThunderPlugin.Log.LogInfo("service pods " + (want ? "open" : "closed")); if (GameManager.IsLocalAircraft(aircraft)) SceneSingleton<AircraftActionsReport>.i?.ReportText(want ? $"Service pods open, {store.Capacity:f0} kg" : "Service pods closed", 5f); }
        var hq = want ? aircraft.NetworkHQ : null; if (hq != open) { Close(); if (hq != null) { open = hq; hq.RearmMissionController.RegisterRearmer(store); } }
        if (gave != store.Capacity) { if (gave > store.Capacity && want && GameManager.IsLocalAircraft(aircraft)) SceneSingleton<AircraftActionsReport>.i?.ReportText($"Ammunition handed out, {store.Capacity:f0} kg left", 5f); gave = store.Capacity; }
        if (open == null || Time.time < next || !NetworkManagerNuclearOption.i.Server.Active) return; next = Time.time + 5f;
        if (store.Capacity < Most(store) * .99f && open.RearmMissionController.TryGetRearmer(aircraft, out var other)) { other.RefillOtherRearmer(store); BlueThunderPlugin.Log.LogInfo("service pods filled up"); }
        if (open.TryGetUnitNeedingRepair(aircraft, Mend, out var broken) && FastMath.InRange(broken.GlobalPosition(), aircraft.GlobalPosition(), Mend) && broken is IRepairable r && r.NeedsRepair()) { r.Repair(aircraft, Rate); if (!r.NeedsRepair()) BlueThunderPlugin.Log.LogInfo("service pods repaired " + broken.unitName); }
    }
    void OnDestroy() => Close();

    // the game's supply point expects to be told who it belongs to before it wakes up
    [HarmonyPatch(typeof(Rearmer), "Awake")] static class Ready { static void Prefix(Rearmer __instance) { if (__instance.attachedUnit == null) { __instance.attachedUnit = __instance.GetComponent<Unit>(); Door(__instance) = __instance.transform; } } }
    public static void Install() => Harmony.CreateAndPatchAll(typeof(Ready));
}
