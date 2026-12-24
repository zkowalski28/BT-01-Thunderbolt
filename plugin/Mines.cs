using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

// The Blue Thunder's mines. Each is one of the game's own bombs with its fuses asleep, so every player sees it fall and lie there.
// Only the host's copy thinks: it settles the mine on the ground, watches for enemy vehicles, and sets it off through the game's own detonation, which reaches everyone.
public class Mine : MonoBehaviour
{
    public const float Reach = 3.5f, Wake = 3f, Life = 600f;
    static readonly List<Unit> near = new List<Unit>(); static readonly RaycastHit[] hits = new RaycastHit[12];
    Missile missile; float still, laid = -1, next, age; bool let;

    public static readonly HashSet<Mine> All = new HashSet<Mine>();
    bool winged, fell; /* the Monarch's: spins down like a maple seed */
    void Awake() { missile = GetComponent<Missile>(); winged = missile.definition.jsonKey == "BlueThunder_MonarchMine"; All.Add(this); }
    void OnDestroy() => All.Remove(this);
    void FixedUpdate()
    {
        if (missile == null || missile.disabled || missile.rb == null) return; age += Time.fixedDeltaTime;
        // off the owner's list of weapons in flight, on every player's computer
        if (!let && age > 6f) { let = true; if (UnitRegistry.TryGetUnit(missile.ownerID, out var from)) from.DeregisterMissile(missile); }
        if (!NetworkManagerNuclearOption.i.Server.Active) return;
        if (laid < 0)
        {
            if (winged && age > .15f) { var v = missile.rb.linearVelocity; float slow = Mathf.Exp(-.8f * Time.fixedDeltaTime); missile.rb.linearVelocity = new Vector3(v.x * slow, Mathf.Max(v.y, -15f), v.z * slow); if (v.y < -4f) missile.rb.angularVelocity = Vector3.up * 14f; }
            if (WaterManager.IsUnderWater(transform.position)) { Gone("sank"); return; }
            bool rests = missile.rb.linearVelocity.sqrMagnitude < .6f; if (winged) { float down = -missile.rb.linearVelocity.y; if (down > 6f) fell = true; rests |= fell && Mathf.Abs(down) < 2.5f; } /* it would slide a long way down a slope */
            still = rests && age > 1f ? still + Time.fixedDeltaTime : 0; if (still > .35f || age > 25f) Lay(); return;
        }
        if (age - laid > Life) { Gone("gave up"); return; }
        if (age - laid < Wake || Time.time < next) return; next = Time.time + .1f; // a truck at 30 m/s covers three meters between two looks
        BattlefieldGrid.GetUnitsInRangeNonAlloc(transform.GlobalPosition(), 60f, near);
        foreach (var u in near)
        {
            if (!(u is GroundVehicle) || u.disabled || u.NetworkHQ == null || u.NetworkHQ == missile.NetworkHQ) continue;
            var d = u.transform.position - transform.position; if (Mathf.Abs(d.y) > 5f) continue; d.y = 0; if (d.magnitude > (winged ? 6f : Reach) + Mathf.Min(u.maxRadius, 6f) * .4f) continue;
            BlueThunderPlugin.Log.LogInfo($"mine goes off under {u.unitName} at {d.magnitude:f1} m"); missile.Arm(); missile.Detonate(Vector3.up, false, true); return;
        }
    }
    void Lay()
    {
        laid = age; int n = Physics.RaycastNonAlloc(transform.position + Vector3.up * .6f, Vector3.down, hits, 4f, PhysicsLayers.StaticsMask); int best = -1; for (int i = 0; i < n; i++) if (best < 0 || hits[i].distance < hits[best].distance) best = i;
        missile.rb.linearVelocity = missile.rb.angularVelocity = Vector3.zero; missile.rb.isKinematic = true;
        if (best >= 0) { var turn = Quaternion.FromToRotation(transform.up, hits[best].normal) * transform.rotation; transform.SetPositionAndRotation(hits[best].point + hits[best].normal * (winged ? .021f : .040f), turn); }
        BlueThunderPlugin.Log.LogInfo($"mine laid after {age:f1} s, ground {(best >= 0 ? "found" : "not found")}");
    }
    // set off by the Zipper's cord, whoever laid it
    public bool Sweep() { if (missile == null || missile.disabled) return false; BlueThunderPlugin.Log.LogInfo("mine swept"); missile.Arm(); missile.Detonate(Vector3.up, false, true); return true; }
    void Gone(string why) { BlueThunderPlugin.Log.LogInfo("mine " + why); missile.Networkdisabled = true; enabled = false; Destroy(gameObject, 1f); }
}

static class MinePatches
{
    [HarmonyPostfix, HarmonyPatch(typeof(Missile), nameof(Missile.Awake))]
    static void Woken(Missile __instance) { if (__instance.definition != null && __instance.definition.jsonKey is "BlueThunder_Mine" or "BlueThunder_MonarchMine") __instance.gameObject.AddComponent<Mine>(); }
}
