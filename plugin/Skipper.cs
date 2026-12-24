using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

// The SK-9 Skipper. One of the game's own bombs with its fuses asleep, so every player sees it fly.
// The host's copy does the thinking: it throws the drum back up off water and ground, sets it off against anything it runs into, and lets it sink beside a hull. Every copy shows the splashes.
public class Skipper : MonoBehaviour
{
    const float Radius = .19f, Spin = -45f; // backwards, radians a second
    static readonly RaycastHit[] hits = new RaycastHit[16];
    Missile missile; Rigidbody rb; float age, slow, sunk = -1, fall, travelled; int hops; bool let; Vector3 last; Unit owner;

    void Awake() { missile = GetComponent<Missile>(); }
    void FixedUpdate()
    {
        if (missile == null || missile.disabled || missile.rb == null) return; rb = missile.rb; float dt = Time.fixedDeltaTime; if (age > 0) travelled += Vector3.ProjectOnPlane(transform.position - last, Vector3.up).magnitude; last = transform.position; age += dt; var v = rb.linearVelocity;
        if (!let && age > 12f) { let = true; if (UnitRegistry.TryGetUnit(missile.ownerID, out var from)) from.DeregisterMissile(missile); }
        if (!NetworkManagerNuclearOption.i.Server.Active) { if (fall < -1.5f && v.y > .3f) Splash(v); fall = v.y; return; }
        if (owner == null) UnitRegistry.TryGetUnit(missile.ownerID, out owner);
        if (sunk >= 0) { if ((sunk += dt) > 1.1f) { if (Hull(14f, out var ship)) Bang($"beside {ship.unitName}, under water", Vector3.up, false); else Gone("sank"); } return; }
        if (age < .25f) { rb.angularVelocity = transform.right * Spin; return; }
        // what is in the way within the next two and a half steps
        float reach = v.magnitude * dt * 2.5f + .05f; int n = v.sqrMagnitude > .01f ? Physics.SphereCastNonAlloc(transform.position, Radius, v.normalized, hits, reach, PhysicsLayers.OnlySolid, QueryTriggerInteraction.Ignore) : 0; int best = -1;
        for (int i = 0; i < n; i++) { var c = hits[i].collider; if (c.transform.IsChildOf(transform)) continue; var d = c.GetComponentInParent<IDamageable>(); var u = d?.GetUnit(); if (u != null && (u == owner || u is Missile)) continue; if (best < 0 || hits[i].distance < hits[best].distance) best = i; }
        if (best >= 0)
        {
            var h = hits[best]; var d = h.collider.GetComponentInParent<IDamageable>(); var normal = h.distance > 0 ? h.normal : Vector3.up;
            if (d != null) { DamageEffects.ArmorPenetrate(transform.position, v.normalized * 1000f, 1000f, missile.GetPierce(), 0f, missile.ownerID); Bang($"against {(d.GetUnit() != null ? d.GetUnit().unitName : h.collider.name)}", normal, true); return; }
            float into = -Vector3.Dot(v, normal); if (normal.y < .55f && into > 8f) { Bang("against a wall", normal, false); return; }
            if (into > 0) Hop(v, normal, into, .42f, .84f, "ground");
        }
        else
        {
            var sea = WaterManager.GetPositionOnWater(transform.position); float over = transform.position.y - sea.y - Radius;
            if (v.y < 0 && over + v.y * dt * 2.5f < 0)
            {
                float flat = new Vector2(v.x, v.z).magnitude; if (flat < 9f || -v.y > flat * .9f) { sunk = 0; BlueThunderPlugin.Log.LogInfo($"skipper goes under after {hops} hops, {travelled:f0} m"); Splash(v); return; }
                Hop(v, Vector3.up, -v.y, .56f, .88f, "water");
            }
        }
        rb.angularVelocity = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(v, Vector3.up).normalized) * Spin;
        slow = v.sqrMagnitude < 9f ? slow + dt : 0; if (slow > 2.5f || age > 40f) Bang("where it stopped", Vector3.up, false);
    }
    void Hop(Vector3 v, Vector3 n, float into, float back, float keep, string on)
    {
        var along = v + n * into; float up = into * back; if (up < .6f) up = 0; rb.linearVelocity = along * (up > 0 ? keep : 1 - 1.1f * Time.fixedDeltaTime) + n * up; if (up <= 0) return;
        hops++; if (hops < 9) BlueThunderPlugin.Log.LogInfo($"skipper hop {hops} off {on} at {travelled:f0} m, {along.magnitude:f0} m/s"); Splash(rb.linearVelocity);
    }
    void Splash(Vector3 v)
    {
        var sea = WaterManager.GetPositionOnWater(transform.position); bool wet = transform.position.y - sea.y < 3f && !Physics.Linecast(transform.position + Vector3.up * .5f, transform.position + Vector3.down * 2f, PhysicsLayers.StaticsMask);
        var o = Instantiate(wet ? GameAssets.i.rotorStrike_water : GameAssets.i.rotorStrike_dirt, wet ? sea : transform.position - Vector3.up * Radius, Quaternion.LookRotation(Vector3.up + new Vector3(v.x, 0, v.z) * .06f)); o.transform.SetParent(Datum.origin, true); Destroy(o, 12f);
    }
    bool Hull(float within, out Unit ship) { ship = null; foreach (var c in Physics.OverlapSphere(transform.position, within, PhysicsLayers.OnlySolid, QueryTriggerInteraction.Ignore)) { var u = c.GetComponentInParent<IDamageable>()?.GetUnit(); if (u is Ship) { ship = u; return true; } } return false; }
    void Bang(string where, Vector3 normal, bool armor) { BlueThunderPlugin.Log.LogInfo($"skipper goes off {where}, {hops} hops, {travelled:f0} m"); missile.Arm(); missile.Detonate(normal, armor, !armor && sunk < 0); enabled = false; }
    void Gone(string why) { BlueThunderPlugin.Log.LogInfo("skipper " + why); missile.Networkdisabled = true; enabled = false; Destroy(gameObject, 1f); }
}

// The rack: its motor winds both drums up, backwards, while the Skipper is the chosen weapon, and lets them run down when it is not. The choice of weapon reaches every player, so everyone sees and hears it.
public class SkipRack : MonoBehaviour
{
    const float Full = 45f, Up = 18f, Down = 7f; // radians a second, and how fast that changes
    Aircraft aircraft; WeaponInfo info; Transform[] drums; AudioSource whine; float turn; bool told;
    public static void Fit(MountedMissile w, Aircraft a, WeaponInfo info)
    {
        var rack = w.transform.parent; if (a == null || rack == null || rack.GetComponent<SkipRack>() != null) return; var r = rack.gameObject.AddComponent<SkipRack>(); r.aircraft = a; r.info = info; r.whine = rack.GetComponent<AudioSource>();
        var found = new System.Collections.Generic.List<Transform>(); foreach (var m in rack.GetComponentsInChildren<MountedMissile>(true)) found.Add(m.transform); r.drums = found.ToArray(); if (r.whine != null) r.whine.outputAudioMixerGroup = SoundManager.i.EffectsMixer;
    }
    void Update()
    {
        if (aircraft == null) { enabled = false; return; } var at = aircraft.weaponManager != null ? aircraft.weaponManager.currentWeaponStation : null; bool left = false; foreach (var d in drums) left |= d != null && d.gameObject.activeSelf;
        bool on = left && !aircraft.disabled && aircraft.Ignition && at != null && at.WeaponInfo == info; turn = Mathf.MoveTowards(turn, on ? Full : 0, (on ? Up : Down) * Time.deltaTime);
        if (on && turn >= Full && !told) { told = true; BlueThunderPlugin.Log.LogInfo("skipper drums at full spin"); } if (!on) told = false;
        if (whine != null) { bool heard = turn > 1f && left; if (heard != whine.isPlaying) { if (heard) whine.Play(); else whine.Stop(); } whine.pitch = .25f + .75f * turn / Full; whine.volume = .5f * Mathf.Clamp01(turn / Full * 1.5f); }
        if (turn > 0) foreach (var d in drums) if (d != null) d.Rotate(-turn * Mathf.Rad2Deg * Time.deltaTime, 0, 0, Space.Self);
    }
}

static class SkipperPatches
{
    [HarmonyPostfix, HarmonyPatch(typeof(Missile), nameof(Missile.Awake))]
    static void Woken(Missile __instance) { if (__instance.definition != null && __instance.definition.jsonKey == "BlueThunder_Skipper") __instance.gameObject.AddComponent<Skipper>(); }
    static readonly AccessTools.FieldRef<Weapon, WeaponInfo> kind = AccessTools.FieldRefAccess<Weapon, WeaponInfo>("info");
    [HarmonyPostfix, HarmonyPatch(typeof(MountedMissile), nameof(MountedMissile.AttachToHardpoint))]
    static void Hung(MountedMissile __instance, Aircraft aircraft) { var i = kind(__instance); if (i != null && i.weaponPrefab != null && i.weaponPrefab.name == "BlueThunder_Skipper") SkipRack.Fit(__instance, aircraft, i); }
}
