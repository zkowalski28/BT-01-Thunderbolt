using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

// The LD-10 laser nose stands where the gun is built in. While it is fitted the gun is out of sight and out of use, and the helicopter's own designator holds ten targets.
public class LaserNose : MonoBehaviour
{
    public const string Key = "BlueThunder_LaserNose"; const int Many = 10;
    static readonly AccessTools.FieldRef<LaserDesignator, int> most = AccessTools.FieldRefAccess<LaserDesignator, int>("maxTargets"); static readonly AccessTools.FieldRef<UnitPart, GameObject[]> debris = AccessTools.FieldRefAccess<UnitPart, GameObject[]>("disintegrationEffects");
    Aircraft aircraft; List<Renderer> gun; UnitPart barrels; GameObject[] loose; int few; bool on;
    void Awake() => aircraft = GetComponent<Aircraft>();
    void Start() { var laser = aircraft.GetLaserDesignator(); int seen = 0; if (laser != null) laser.OnLasedTargetsChanged += () => { int n = laser.LasedTargetCount(); if (n != seen) BlueThunderPlugin.Log.LogInfo($"lasers {seen = n} targets"); }; }
    public void Fit(HardpointSet set)
    {
        if (aircraft.weaponManager == null || set != aircraft.weaponManager.hardpointSets[0]) return; bool want = set.mount.WeaponMount != null && set.mount.WeaponMount.jsonKey == Key; if (want == on) return; on = want; var laser = aircraft.GetLaserDesignator();
        if (gun == null) { gun = set.hardpoints[0].BuiltInTurrets[0].GetComponentsInChildren<Renderer>(true).Where(r => !(r is ParticleSystemRenderer) && r.enabled).ToList(); barrels = set.hardpoints[0].part; loose = debris(barrels); if (laser != null) few = most(laser); }
        foreach (var r in gun) if (r != null) r.enabled = !on; debris(barrels) = on ? new GameObject[0] : loose; if (laser != null) most(laser) = on ? Many : few;
        BlueThunderPlugin.Log.LogInfo($"laser nose {(on ? "in" : "out")}, {(laser != null ? laser.GetMaxTargets() : 0)} targets, {gun.Count} gun pieces");
    }
}

[HarmonyPatch]
static class LaserNosePatches
{
    // the game loads the built-in gun for whatever is fitted in its place
    [HarmonyPrefix, HarmonyPatch(typeof(Hardpoint), nameof(Hardpoint.SpawnMount))]
    static void Without(Hardpoint __instance, Loadout.Mount mount, out (Weapon[], Turret[]) __state) { __state = (__instance.BuiltInWeapons, __instance.BuiltInTurrets); if (mount.WeaponMount == null || mount.WeaponMount.jsonKey != LaserNose.Key) return; __instance.BuiltInWeapons = new Weapon[0]; __instance.BuiltInTurrets = new Turret[0]; }
    [HarmonyFinalizer, HarmonyPatch(typeof(Hardpoint), nameof(Hardpoint.SpawnMount))]
    static void Again(Hardpoint __instance, (Weapon[], Turret[]) __state) => (__instance.BuiltInWeapons, __instance.BuiltInTurrets) = __state;
}

// The turret guns under the belly.
[HarmonyPatch]
static class BellyGunPatches
{
    static readonly AccessTools.FieldRef<Turret, float> range = AccessTools.FieldRefAccess<Turret, float>("traverseRange");
    // The legs, skids and pontoons stand all round the turret and the game lets a bullet hit its own helicopter. A shot that would start its way through one of our parts starts behind it.
    [HarmonyPrefix, HarmonyPatch(typeof(BulletSim.Bullet), nameof(BulletSim.Bullet.TrajectoryTrace))]
    static void Past(BulletSim.Bullet __instance, ref Transform muzzle, WeaponInfo info, Unit owner)
    {
        if (muzzle == null || info == null || !info.name.StartsWith("BlueThunder_Belly")) return; const float clear = 4; var way = __instance.velocity.normalized; float past = 0;
        foreach (var h in Physics.RaycastAll(muzzle.position, way, clear)) if (h.collider.GetComponentInParent<IDamageable>() is IDamageable d && d.GetUnit() == owner) past = clear;
        if (past == 0) return; __instance.position = (muzzle.position + way * past).ToGlobalPosition(); muzzle = null;
    }
    // with pontoons on, a gun turned further would stand in them
    [HarmonyPostfix, HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.SpawnWeapons))]
    static void Between(WeaponManager __instance)
    {
        var sets = __instance.hardpointSets; if (sets.Length < 9 || sets[8].name != "Belly" || sets[8].mount.WeaponMount == null) return; bool floats = sets[7].mount.WeaponMount != null;
        foreach (var h in sets[8].hardpoints) if (h.GetSpawnedPrefab() != null) foreach (var t in h.GetSpawnedPrefab().GetComponentsInChildren<Turret>(true)) range(t) = floats ? 40 : 1000;
    }
}
