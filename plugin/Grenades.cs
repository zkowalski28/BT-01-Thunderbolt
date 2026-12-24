using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.PhysicalHUD;
using UnityEngine;

// The GP-40's rounds are high explosive, but the game only gives a gun round its blast when a fuse sets it off beside a target.
// This gives rounds that strike something the same blast, there. Only this helicopter's own grenade pods are looked at; the host deals the damage, as with all blasts.
public class Grenades : MonoBehaviour
{
    static readonly AccessTools.FieldRef<Gun, BulletSim> flying = AccessTools.FieldRefAccess<Gun, BulletSim>("bulletSim");
    static readonly AccessTools.FieldRef<BulletSim, List<BulletSim.Bullet>> rounds = AccessTools.FieldRefAccess<BulletSim, List<BulletSim.Bullet>>("bullets");
    Aircraft aircraft; readonly List<Gun> guns = new List<Gun>(); readonly List<BulletSim> sims = new List<BulletSim>(); bool stale; int bursts, aimed; float told, missed;
    public GlobalPosition? Landing; // where the next round comes down, as the sight shows it
    readonly List<(float t, GlobalPosition at)> marks = new List<(float, GlobalPosition)>(); const float Fuse = 14f; // as built into the pod
    public static bool Shell(WeaponInfo i) => i.name.StartsWith("BlueThunder_GP40") || i.name.StartsWith("BlueThunder_RC105");
    void Awake() => aircraft = GetComponent<Aircraft>();
    public void Refit() { stale = true; asked = Time.frameCount; } int asked; // stores just taken off are still there until the frame ends
    void Find()
    {
        stale = false; guns.Clear();
        guns.AddRange(aircraft.partLookup.Where(q => q != null).SelectMany(q => q.GetComponentsInChildren<Gun>(true)).Distinct().Where(g => g.info != null && Shell(g.info)));
        if (guns.Count > 0) BlueThunderPlugin.Log.LogInfo($"grenade pods: {guns.Count(g => g.info.name.StartsWith("BlueThunder_GP40"))}, cannons: {guns.Count(g => g.info.name.StartsWith("BlueThunder_RC105"))}");
    }
    void FixedUpdate()
    {
        if (stale && Time.frameCount > asked + 1) Find();
        if (Landing.HasValue) { marks.Add((Time.timeSinceLevelLoad, Landing.Value)); if (marks.Count > 1000) marks.RemoveRange(0, 200); }
        foreach (var g in guns) if (g != null) { var s = flying(g); if (s != null && !sims.Contains(s)) sims.Add(s); } // rounds in the air outlive their pod
        for (int i = sims.Count - 1; i >= 0; i--)
        {
            if (sims[i] == null) { sims.RemoveAt(i); continue; }
            foreach (var b in rounds(sims[i]))
            {
                if (!b.impacted) continue; b.impacted = false; b.active = false; bursts++; float fired = Time.timeSinceLevelLoad - (Fuse - b.destructTimer); int k = marks.FindIndex(m => m.t >= fired); // the mark as it stood when this round was fired
                if (k >= 0 && marks[k].t < fired + .1f) { missed += FastMath.Distance(b.position, marks[k].at); aimed++; } // no ricochets: it has gone off
                if (NuclearOption.Networking.NetworkManagerNuclearOption.i.Server.Active) DamageEffects.BlastFrag(BlastOf(sims[i]), b.position.ToLocalPosition() + Vector3.up * .3f, aircraft.persistentID, PersistentID.None);
            }
        }
        if (bursts > 0 && Time.time > told + 2f) { told = Time.time; BlueThunderPlugin.Log.LogInfo($"grenades burst on impact: {bursts}" + (aimed > 0 ? $", on average {missed / aimed:0} m from the mark" : "")); bursts = aimed = 0; missed = 0; }
    }
    static readonly AccessTools.FieldRef<BulletSim, WeaponInfo> kind = AccessTools.FieldRefAccess<BulletSim, WeaponInfo>("weaponInfo");
    static float BlastOf(BulletSim s) => kind(s).blastDamage;

    // Flies one round the way the game flies them, in coarse steps, until it meets something.
    public GlobalPosition? Predict(Weapon w, WeaponInfo info)
    {
        var f = w.transform.forward; Vector3 v = aircraft.rb.linearVelocity + f * info.muzzleVelocity, p = w.transform.position + f * 3f; const float dt = .15f;
        for (float t = 0; t < 14f; t += dt)
        {
            v.y -= 9.81f * dt * info.gravMult; v -= v.magnitude * v * (info.dragCoef * dt / info.muzzleVelocity); var q = p + v * dt;
            if (Physics.Linecast(p, q, out var hit, ~(int)PhysicsLayers.ExclusionZonesMask)) return hit.point.ToGlobalPosition();
            if (q.y < Datum.LocalSeaY) return Vector3.Lerp(p, q, (p.y - Datum.LocalSeaY) / Mathf.Max(.01f, p.y - q.y)).ToGlobalPosition();
            p = q;
        }
        return null;
    }
}

// The cannons reload after every shell, so each shell is announced to the other players by itself, and there the game answers every announcement with a shot from every cannon.
// One shot per cannon and salvo is right: the rest are dropped. The host also starts out thinking another player's stores are empty and would tell them so; it counts them first.
[HarmonyPatch]
static class CannonShots
{
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Gun, float[]> last = new System.Runtime.CompilerServices.ConditionalWeakTable<Gun, float[]>();
    static bool Slow(WeaponInfo i) => i != null && (i.name.StartsWith("BlueThunder_RC105") || i.name is "BlueThunder_A5_info" or "BlueThunder_A6_info" or "BlueThunder_A7_info" or "BlueThunder_A9_info");
    [HarmonyPatch(typeof(Gun), nameof(Gun.RemoteSingleFire)), HarmonyPrefix]
    static bool Once(Gun __instance)
    {
        if (!Slow(__instance.info)) return true;
        var t = last.GetValue(__instance, _ => new[] { -9f }); if (Time.timeSinceLevelLoad - t[0] < (__instance.info.name.StartsWith("BlueThunder_RC105") ? .8f : __instance.info.fireInterval * .7f)) return false; t[0] = Time.timeSinceLevelLoad; if (__instance.ammo > 0) __instance.ammo--; return true;
    }
    [HarmonyPatch(typeof(Unit), "UserCode_CmdSingleRemoteFire_1708169300"), HarmonyPrefix]
    static void Count(Unit __instance, byte stationIndex)
    {
        if (stationIndex >= __instance.weaponStations.Count) return;
        var s = __instance.weaponStations[stationIndex]; if (s.Ammo <= 0 && Slow(s.WeaponInfo) && s.Weapons.All(w => w != null)) s.AccountAmmo();
    }
}

// The stock fixed-gun sight leads a selected target. For the grenade pods it also shows where the rounds will land: a ring with a dot, made of the sight's own ring.
// For the smoke pods it shows two rings, one where the next shell of each pod will burst.
// The game has two cockpit displays, a flat one and one that stands in the cockpit; each has its own sight.
static class GrenadeSight
{
    static Component on; static readonly Component[] ring = new Component[2]; static readonly Vector3?[] at = new Vector3?[2]; static Vector3 size;
    static bool Aim(Component sight, Aircraft aircraft, WeaponStation station, Component pip)
    {
        at[0] = at[1] = null; if (aircraft == null || !aircraft.TryGetComponent<Grenades>(out var g)) return false;
        var info = station?.WeaponInfo; g.Landing = null; bool smoke = false;
        if (info != null && station.Ammo > 0 && !aircraft.gearDeployed && station.Weapons.Count > 0)
        {
            if (Grenades.Shell(info) && station.Weapons[0] != null) { g.Landing = g.Predict(station.Weapons[0], info); if (g.Landing.HasValue) at[0] = at[1] = g.Landing.Value.ToLocalPosition(); }
            else if (info.name.StartsWith("BlueThunder_Smoke") || info.name.StartsWith("BlueThunder_Snare")) { smoke = true; int n = 0; foreach (var w in station.Weapons) if (n < 2 && w != null && StarPods.NextSmoke(aircraft, w, out var p)) at[n++] = p; }
        }
        if (on != sight || ring[0] == null) { if (!at[0].HasValue) return false; on = sight; size = pip.transform.localScale; for (int i = 0; i < 2; i++) { ring[i] = Object.Instantiate(pip, pip.transform.parent); ring[i].name = "bt_landing"; } }
        ring[0].transform.localScale = size * 1.5f; ring[1].transform.localScale = size * (smoke ? 1.5f : .3f); return true;
    }
    static Color Green => NuclearOption.UIStyleSystem.ThemeManager.Active.ColorTheme.AllClear;
    [HarmonyPatch(typeof(HUDBoresightState), nameof(HUDBoresightState.UpdateWeaponDisplay)), HarmonyPostfix]
    static void Flat(HUDBoresightState __instance, Aircraft aircraft, UnityEngine.UI.Image ___projectedPosition, WeaponStation ___weaponStation)
    {
        if (!Aim(__instance, aircraft, ___weaponStation, ___projectedPosition)) return;
        for (int i = 0; i < 2; i++) { var m = (UnityEngine.UI.Image)ring[i]; bool show = at[i].HasValue; if (show) { var p = SceneSingleton<CameraStateManager>.i.mainCamera.WorldToScreenPoint(at[i].Value); show = p.z > 0; p.z = 0; m.transform.position = p; m.color = Green; } m.enabled = show; }
    }
    [HarmonyPatch(typeof(PhysicalHUDBoresightState), nameof(PhysicalHUDBoresightState.UpdateWeaponDisplay)), HarmonyPostfix]
    static void Standing(PhysicalHUDBoresightState __instance, Aircraft aircraft, MeshRenderer ___projectedPip, WeaponStation ___weaponStation)
    {
        if (!Aim(__instance, aircraft, ___weaponStation, ___projectedPip)) return;
        for (int i = 0; i < 2; i++) { var m = (MeshRenderer)ring[i]; bool show = at[i].HasValue; if (show) { var p = SceneSingleton<CameraStateManager>.i.mainCamera.WorldToCollimatedLocal(__instance.transform, at[i].Value, out show, SceneSingleton<PhysicalHUDRoot>.i.CollimationDistance); if (show) { m.transform.localPosition = p; m.SetColor(Green); } } m.enabled = show; }
    }
}
