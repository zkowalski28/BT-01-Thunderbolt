using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

// The TP-12 Marlin. One of the game's own bombs as far as launching and sending it to every player goes.
// It falls on a parachute; in the water the host's copy swims it to the ship, below the reach of guns and radar, and sets it off under the hull. Every copy shows the parachute, the screw and the track of bubbles.
public class Marlin : MonoBehaviour
{
    const float Open = .45f, Fall = 24f /* m/s under the parachute */, Swim = 27f, Depth = 3f, Turn = 14f /* degrees a second */, Range = 4500f, Hears = 4000f, Settle = 1.2f;
    Missile missile; Transform screw, can, chute; LineRenderer track; Unit prey, owner; float age, wet = -1, way, gone; bool told; Vector3 heading, last; readonly List<Vector3> bubbles = new List<Vector3>(); readonly List<float> born = new List<float>(); static readonly Collider[] near = new Collider[64]; static readonly Quaternion Flat = Quaternion.Euler(90, 0, 0); // the track lies on the water

    void Awake()
    {
        missile = GetComponent<Missile>(); screw = transform.Find("screw"); can = transform.Find("can"); chute = transform.Find("chute"); chute.gameObject.SetActive(false); last = transform.position;
        track = transform.Find("track").GetComponent<LineRenderer>(); track.transform.SetParent(Datum.origin, false); track.transform.localPosition = Vector3.zero; track.transform.localRotation = Flat; track.transform.localScale = Vector3.one; track.useWorldSpace = false; track.positionCount = 0;
    }
    bool Host => NetworkManagerNuclearOption.i.Server.Active;
    void FixedUpdate()
    {
        if (missile == null || missile.disabled || missile.rb == null) return; float dt = Time.fixedDeltaTime; age += dt; var rb = missile.rb; var sea = WaterManager.GetPositionOnWater(transform.position);
        if (wet < 0)
        {
            bool open = age > Open; if (open != chute.gameObject.activeSelf) { chute.gameObject.SetActive(open); can.gameObject.SetActive(!open); }
            if (Host && open) { var v = rb.linearVelocity; rb.linearVelocity -= Vector3.ClampMagnitude(v * v.magnitude * (9.81f / (Fall * Fall)) * dt * Mathf.Clamp01((age - Open) * 1.5f), v.magnitude * .2f); rb.angularVelocity = Vector3.zero; if (v.sqrMagnitude > 4f) rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(v), 90f * dt)); }
            if (transform.position.y < sea.y + .1f && !Physics.Linecast(transform.position + Vector3.up * 3f, transform.position + Vector3.down * .5f, PhysicsLayers.StaticsMask)) Wet(sea);
            else if (Host && age > 1f && (rb.linearVelocity.sqrMagnitude < 4f || Physics.Raycast(transform.position, Vector3.down, 1.2f, PhysicsLayers.StaticsMask) && transform.position.y > sea.y + .5f)) Lost("landed on dry ground");
            last = transform.position; return;
        }
        wet += dt; if (!Host) return;
        if (wet < Settle) { rb.linearVelocity = heading * Mathf.Lerp(4f, 12f, wet / Settle) + Vector3.up * Mathf.Clamp((sea.y - Depth - transform.position.y) * 1.5f, -4f, 4f); rb.angularVelocity = Vector3.zero; return; }
        if (prey == null || prey.disabled) prey = Find(); float speed = Mathf.Lerp(12f, Swim, (wet - Settle) / 4f);
        var to = prey != null ? prey.transform.position - transform.position : heading; to.y = 0; if (prey != null) { if (prey.rb != null) to += Vector3.ProjectOnPlane(prey.rb.linearVelocity, Vector3.up) * Mathf.Min(to.magnitude / Swim, 60f); if (to.sqrMagnitude > 1f) heading = Vector3.RotateTowards(heading, to.normalized, Turn * Mathf.Deg2Rad * dt, 0); }
        float deep = sea.y - Depth; if (Physics.Raycast(transform.position + heading * 25f + Vector3.up * 40f, Vector3.down, out var bed, 60f, PhysicsLayers.StaticsMask) && bed.point.y > deep - 1.2f) { if (bed.point.y > sea.y - .8f && Physics.Raycast(transform.position, heading, 6f, PhysicsLayers.StaticsMask)) { Lost("ran ashore"); return; } deep = Mathf.Min(bed.point.y + 1.2f, sea.y - .6f); }
        rb.linearVelocity = heading * speed + Vector3.up * Mathf.Clamp((deep - transform.position.y) * 1.2f, -4f, 4f); rb.angularVelocity = Vector3.zero; rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(heading), 60f * dt)); way += speed * dt;
        if (Hull(out var ship)) { Bang(ship); return; } if (way > Range) Lost("battery empty");
    }
    void Wet(Vector3 sea)
    {
        wet = 0; heading = Vector3.ProjectOnPlane(missile.rb.linearVelocity.sqrMagnitude > 1f ? missile.rb.linearVelocity : transform.forward, Vector3.up); if (heading.sqrMagnitude < .5f) heading = Vector3.ProjectOnPlane(transform.up, Vector3.up); heading.Normalize(); UnitRegistry.TryGetUnit(missile.ownerID, out owner); if (UnitRegistry.TryGetUnit(missile.targetID, out var t) && t is Ship) prey = t;
        var o = Instantiate(GameAssets.i.rotorStrike_water, sea, Quaternion.LookRotation(Vector3.up)); o.transform.SetParent(Datum.origin, true); Destroy(o, 12f); chute.SetParent(Datum.origin, true); chute.gameObject.SetActive(true); can.gameObject.SetActive(false);
        BlueThunderPlugin.Log.LogInfo($"marlin in the water after {age:f1} s"); if (owner != null) owner.DeregisterMissile(missile); missile.ModifyVisibility(-missile.GetVisibility());
        if (Host && missile.NetworkHQ != null) missile.NetworkHQ.factionRadarReturn.Remove(missile.persistentID); // nothing on the surface sees it now
    }
    Unit Find()
    {
        Unit best = null; float least = Hears; foreach (var u in UnitRegistry.allUnits) { if (!(u is Ship) || u.disabled || u.NetworkHQ == missile.NetworkHQ) continue; var d = u.transform.position - transform.position; d.y = 0; float far = d.magnitude; if (far < least && Vector3.Angle(heading, d) < 70f) { least = far; best = u; } }
        if (best != null) BlueThunderPlugin.Log.LogInfo($"marlin hears {best.unitName} at {least:f0} m"); return best;
    }
    // the hull is looked for ahead and above, because it swims deeper than small ships reach
    bool Hull(out Unit ship) { ship = null; int n = Physics.OverlapCapsuleNonAlloc(transform.position + heading * 1.5f, transform.position + heading * 1.5f + Vector3.up * 4f, 1.6f, near, PhysicsLayers.OnlySolid, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) { var u = near[i].GetComponentInParent<IDamageable>()?.GetUnit(); if (u is Ship && u != owner) { ship = u; return true; } } return false; }
    void Bang(Unit ship) { BlueThunderPlugin.Log.LogInfo($"marlin goes off under {ship.unitName} after {way:f0} m"); DamageEffects.ArmorPenetrate(transform.position, Vector3.Lerp(heading, Vector3.up, .5f).normalized * 1000f, 1000f, missile.GetPierce(), 0f, missile.ownerID); missile.Arm(); missile.Detonate(Vector3.up, true, false); }
    void Lost(string why) { if (told) return; told = true; BlueThunderPlugin.Log.LogInfo($"marlin {why} after {way:f0} m"); missile.Networkdisabled = true; Destroy(gameObject, 1f); }

    void Update()
    {
        if (wet < 0) { if (chute.gameObject.activeSelf) { float k = Mathf.Clamp01((age - Open) / .7f); chute.localScale = new Vector3(.15f + .85f * k, .15f + .85f * k, 1); } return; }
        screw.Rotate(0, 0, 1900f * Mathf.Clamp01(wet / 2f) * Time.deltaTime, Space.Self); gone += Time.deltaTime; if (chute != null) { chute.position += Vector3.down * .5f * Time.deltaTime; if (gone > 9f) Destroy(chute.gameObject); }
        if (missile == null || missile.disabled) return; if (bubbles.Count == 0 || (transform.position - last).sqrMagnitude > 16f) { last = transform.position; var p = WaterManager.GetPositionOnWater(transform.position) + Vector3.up * .12f; bubbles.Add(p - Datum.origin.position); born.Add(Time.time); if (bubbles.Count > 90) { bubbles.RemoveAt(0); born.RemoveAt(0); } track.positionCount = bubbles.Count; for (int i = 0; i < bubbles.Count; i++) track.SetPosition(i, Quaternion.Inverse(Flat) * bubbles[i]); }
    }
    void OnDestroy() { if (track != null) Destroy(track.gameObject, 8f); if (chute != null) Destroy(chute.gameObject, 5f); }
}

[HarmonyPatch]
static class MarlinPatches
{
    [HarmonyPostfix, HarmonyPatch(typeof(Missile), nameof(Missile.Awake))]
    static void Woken(Missile __instance) { if (__instance.definition != null && __instance.definition.jsonKey == "BlueThunder_Marlin") __instance.gameObject.AddComponent<Marlin>(); }
}
