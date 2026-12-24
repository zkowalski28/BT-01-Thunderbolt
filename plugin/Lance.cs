using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

// The LN-2 Lance is the game's own laser weapon in a pod of our own, with a battery that adds to the helicopter's capacitor. This turns the ball to the target before the shot and lights the coils while the beam is on.
public class LanceCell : MonoBehaviour
{
    const float Store = 770f /* kJ, eight seconds of beam */, Fill = 45f /* kW from its own generator */, Burn = 420f, Most = 9f, Tick = .25f, Reach = 20f, Speed = 90f;
    static readonly AccessTools.FieldRef<Laser, Renderer> beamOf = AccessTools.FieldRefAccess<Laser, Renderer>("beamRenderer"); static readonly AccessTools.FieldRef<Laser, Transform> aimOf = AccessTools.FieldRefAccess<Laser, Transform>("directionTransform");
    static readonly AccessTools.FieldRef<Laser, Transform> hitOf = AccessTools.FieldRefAccess<Laser, Transform>("hitTransform"); static readonly AccessTools.FieldRef<PowerSupply, float> chargeOf = AccessTools.FieldRefAccess<PowerSupply, float>("charge"); static readonly AccessTools.FieldRef<Laser, float> ratioOf = AccessTools.FieldRefAccess<Laser, float>("powerRatio"); float ticked;
    Laser laser; PowerSupply supply; Renderer beam; Transform aim; Light glow; Aircraft aircraft; Quaternion now = Quaternion.identity; float shone; bool told;

    public static bool Is(Laser l) => l != null && l.info != null && l.info.weaponName == "LN-2 Lance";
    public static void Fit(Laser l, Unit u)
    {
        if (l.GetComponent<LanceCell>() != null || !(u is Aircraft a)) return; var c = l.gameObject.AddComponent<LanceCell>(); c.laser = l; c.aircraft = a; c.beam = beamOf(l); c.aim = aimOf(l); c.glow = l.transform.parent.GetComponentInChildren<Light>(true); if (c.glow != null) c.glow.enabled = false;
        c.supply = u.GetPowerSupply(); if (c.supply != null) { c.supply.ModifyCapacitance(Store); if (a.radarAlt > a.definition.spawnOffset.y + 1f) chargeOf(c.supply) += Store; c.supply.enabled = true; } BlueThunderPlugin.Log.LogInfo("lance fitted");
    }
    void OnDestroy() { if (supply != null) { supply.ModifyCapacitance(-Store); } }
    // The game's own lasers do nothing to anything that stands still, and a tank would melt sooner than a truck. So the heat is counted here, by how thick the skin is; missiles are left to the game.
    void FixedUpdate()
    {
        if (supply != null && (beam == null || !beam.enabled) && aircraft.Ignition && !aircraft.disabled && supply.GetCharge() < .9995f) { chargeOf(supply) += Fill * Time.fixedDeltaTime; supply.enabled = true; }
        if (beam == null || !beam.enabled || Time.time - ticked < Tick || !NetworkManagerNuclearOption.i.Server.Active) return; var hit = hitOf(laser); if (hit == null || !hit.TryGetComponent<IDamageable>(out var skin)) return; var unit = skin.GetUnit(); if (unit is Missile || unit == aircraft) return;
        ticked = Time.time; float heat = Mathf.Min(Most, Burn / Mathf.Max(skin.GetArmorProperties().blastArmor, 40f)) * ratioOf(laser) * Mathf.Clamp01(laser.GetTheoreticalEffectiveness(hit.position.ToGlobalPosition(), false)); if (heat > .01f) skin.TakeDamage(0, 0, 1, 0, heat, aircraft.persistentID);
    }
    void LateUpdate()
    {
        if (laser == null || aircraft == null || aim == null) return; bool on = beam != null && beam.enabled; if (glow != null) { glow.enabled = on; if (on) glow.intensity = 1.1f + .5f * Mathf.PerlinNoise(Time.time * 23f, 0); }
        if (on) { shone += Time.deltaTime; now = Quaternion.Inverse(transform.rotation) * aim.rotation; if (!told) { told = true; BlueThunderPlugin.Log.LogInfo($"lance beam on, {(supply != null ? supply.GetChargeKJ() : 0):f0} kJ"); } return; }
        if (told) { told = false; BlueThunderPlugin.Log.LogInfo($"lance beam off after {shone:f1} s, {(supply != null ? supply.GetChargeKJ() : 0):f0} kJ left"); shone = 0; }
        var station = aircraft.weaponManager != null ? aircraft.weaponManager.currentWeaponStation : null; var target = laser.GetTarget(); var want = Vector3.forward; if (!aircraft.disabled && station != null && station.WeaponInfo == laser.info && target != null) want = Vector3.RotateTowards(Vector3.forward, transform.InverseTransformPoint(target.transform.position).normalized, Reach * Mathf.Deg2Rad, 0);
        now = Quaternion.RotateTowards(now, Quaternion.LookRotation(want), Speed * Time.deltaTime); aim.rotation = transform.rotation * now;
    }
}

[HarmonyPatch]
static class LancePatches
{
    [HarmonyPostfix, HarmonyPatch(typeof(Laser), nameof(Laser.AttachToUnit))]
    static void Fitted(Laser __instance, Unit unit) { if (LanceCell.Is(__instance)) LanceCell.Fit(__instance, unit); }
}
