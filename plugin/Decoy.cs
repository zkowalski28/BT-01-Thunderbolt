using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

// The TD-4 towed decoy. The trigger lets a small radar reflector out on a cable, or reels it back in. Radar missiles that come close often steer for it and go off there, which costs the decoy.
// The game already tells every player that the trigger was pulled, so everyone sees it. The host flies the missiles, so the host decides which of them are fooled.
public class TowedDecoy : MonoBehaviour
{
    const float Longest = 60, Reel = 14, Working = 25, Chance = .75f, Notice = 5000, Swing = .0157f; // m, m/s, m, share fooled, m, how strongly the air lifts it against its weight
    public static bool Is(Weapon w) => w is SpecialFlareEjector && w.info != null && w.info.name.StartsWith("BlueThunder_Decoy");
    static readonly Dictionary<PersistentID, List<TowedDecoy>> flown = new Dictionary<PersistentID, List<TowedDecoy>>();
    class Rolled { public TowedDecoy to; public float near = 1e9f; public bool radar; } static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Missile, Rolled> rolls = new System.Runtime.CompilerServices.ConditionalWeakTable<Missile, Rolled>();
    Weapon weapon; Transform fish, seat; Vector3 home, hang = Vector3.down; LineRenderer line; float length, pressed = -9, turn = -9; bool wanted, lost; Unit unit; Vector3 at;
    public bool Lost => lost; bool Works => !lost && length > Working && unit != null && !unit.disabled;

    void Get()
    {
        if (weapon != null) return; weapon = GetComponent<Weapon>(); unit = weapon.attachedUnit; var root = weapon.transform; while (root.parent != null && root.Find("fish") == null) root = root.parent; fish = root.Find("fish"); seat = root; home = fish.localPosition; line = root.GetComponentInChildren<LineRenderer>(true); line.useWorldSpace = true; line.positionCount = 14; line.enabled = false;
        if (!flown.TryGetValue(unit.persistentID, out var l)) flown[unit.persistentID] = l = new List<TowedDecoy>(); l.Add(this);
    }
    public void Press()
    {
        bool held = Time.time - pressed < .35f; pressed = Time.time; if (held) return; Get();
        // with several pods the trigger works one decoy at a time: the one that is out comes in, or the next one goes out, so one missile never costs two
        var l = flown[unit.persistentID]; if (Time.time - l[0].turn < .35f) return; if (!wanted && l.Any(d => d != this && d.wanted && !d.lost)) return;
        if (lost) { if (l.All(d => d.lost)) Tell("Decoy is gone, rearm for a new one"); return; } l[0].turn = Time.time; wanted = !wanted; Tell(wanted ? "Decoy going out" : "Decoy coming in"); BlueThunderPlugin.Log.LogInfo("decoy " + (wanted ? "out" : "in"));
    }
    public void Fresh() { if (weapon == null || !lost) return; lost = false; wanted = false; length = 0; fish.gameObject.SetActive(true); }
    void Tell(string s) { if (unit is Aircraft a && GameManager.IsLocalAircraft(a)) SceneSingleton<AircraftActionsReport>.i?.ReportText(s, 4f); }

    void LateUpdate()
    {
        if (weapon == null) return; if (unit == null || unit.disabled || !weapon.IsAttached()) wanted = false;
        float dt = Time.deltaTime, before = length; var from = seat.TransformPoint(home);
        // which way it hangs: straight down in the hover, behind and a little below in fast flight
        var v = unit != null && unit.rb != null ? unit.rb.linearVelocity : Vector3.zero; var want = (Vector3.down * 9.81f - v * v.magnitude * Swing).normalized; hang = Vector3.Slerp(hang, want, 1 - Mathf.Exp(-dt / .7f));
        // it stays off the ground and the water: the lower you fly, the less cable there is
        float room = Longest; if (hang.y < -.02f) { float height = unit != null ? unit.radarAlt : 0; room = Mathf.Clamp((height - 3f) / -hang.y, 0, Longest); }
        length = wanted ? Mathf.MoveTowards(length, room, (length > room ? 3 : 1) * Reel * dt) : Mathf.MoveTowards(length, 0, Reel * dt); if (before <= Working && length > Working) BlueThunderPlugin.Log.LogInfo($"decoy working, {length:f0} m out");
        bool out_ = length > .05f && !lost; line.enabled = out_; if (!out_) { if (!lost) { fish.localPosition = home; fish.localRotation = Quaternion.identity; } return; }
        var way = Vector3.Slerp(-seat.forward, hang, Mathf.Clamp01(length / 4f)); at = from + way * length; var side = Vector3.Cross(way, Vector3.up) * (Mathf.Sin(Time.time * 1.7f) * .012f * length); at += side; fish.position = at; fish.rotation = Quaternion.LookRotation(-way + Vector3.up * .001f);
        for (int i = 0; i < line.positionCount; i++) { float k = i / (line.positionCount - 1f); line.SetPosition(i, Vector3.Lerp(from - seat.forward * .012f - seat.up * .078f, at - way * .17f, k) + (Vector3.down * .035f * length * (1 - Mathf.Abs(way.y)) + side * .5f) * (4 * k * (1 - k))); }
    }
    void OnDestroy() { if (unit is object && flown.TryGetValue(unit.persistentID, out var l)) { l.Remove(this); if (l.Count == 0) flown.Remove(unit.persistentID); } }

    // one step of a radar missile that is after this helicopter; true when it now steers for the decoy
    static void Lead(Missile m, ref GlobalPosition aim)
    {
        if (m.disabled || flown.Count == 0) return; var r = rolls.GetOrCreateValue(m); if (r.near == 1e9f) { var kind = m.GetSeekerType(); r.radar = kind == "ARH" || kind == "SARH"; r.near = 1e8f; } if (!r.radar) return;
        if (r.to == null)
        {
            if (m.targetID.NotValid || !flown.TryGetValue(m.targetID, out var l) || m.seekerMode != Missile.SeekerMode.activeLock) return;
            foreach (var d in l) { if (!d.Works || d.met.Contains(m)) continue; float far = Vector3.Distance(m.transform.position, d.at); if (far > Notice || far < 150) continue; d.met.Add(m); bool fooled = Random.value < Chance; BlueThunderPlugin.Log.LogInfo($"decoy {(fooled ? "fools" : "does not fool")} a missile at {far:f0} m"); if (fooled) { r.to = d; r.near = 1e8f; break; } }
            if (r.to == null) return;
        }
        var t = r.to; if (t == null || !t.Works) { r.to = null; if (t != null && t.unit != null) m.SetProxyFuse(t.unit.transform, t.unit.rb); return; }
        float gap = Vector3.Distance(m.transform.position, t.at), step = m.speed * Time.fixedDeltaTime; if (gap < step + 4f || (gap < 45f && gap > r.near)) { t.Hit(m); r.to = null; return; } r.near = Mathf.Min(r.near, gap);
        var vel = t.unit.rb != null ? t.unit.rb.linearVelocity : Vector3.zero; aim = (t.at + vel * Mathf.Min(gap / Mathf.Max(m.speed, 100f), 5f)).ToGlobalPosition(); m.SetProxyFuse(t.fish, t.unit.rb);
    }
    readonly HashSet<Missile> met = new HashSet<Missile>();
    void Hit(Missile m) { BlueThunderPlugin.Log.LogInfo($"decoy hit, {Vector3.Distance(at, unit.transform.position):f0} m from the helicopter"); m.Arm(); m.Detonate(m.rb.linearVelocity, false, false); Break(); }
    // every copy of the game sees the missile go off beside the decoy and takes it away
    void Break() { if (lost) return; lost = true; wanted = false; length = 0; fish.gameObject.SetActive(false); line.enabled = false; Tell(flown.TryGetValue(unit.persistentID, out var l) && l.Any(d => !d.lost) || unit.GetComponentsInChildren<SpecialFlareEjector>().Any(w => Is(w) && w.GetComponent<TowedDecoy>() == null) ? "Decoy hit, trigger for the next one" : "Decoy hit"); }

    [HarmonyPatch]
    static class Patches
    {
        [HarmonyPrefix, HarmonyPatch(typeof(Missile), nameof(Missile.SetAimpoint))] static void Aim(Missile __instance, ref GlobalPosition aimPoint) { if (flown.Count > 0 && NetworkManagerNuclearOption.i.Server.Active) Lead(__instance, ref aimPoint); }
        [HarmonyPostfix, HarmonyPatch(typeof(Missile), nameof(Missile.UserCode_RpcDetonate_897349600))]
        static void Gone(Missile __instance) { foreach (var l in flown.Values) foreach (var d in l) if (!d.lost && d.length > Working && Vector3.Distance(d.at, __instance.transform.position) < 20) d.Break(); }
        [HarmonyPrefix, HarmonyPatch(typeof(SpecialFlareEjector), nameof(SpecialFlareEjector.Fire))]
        static bool Fire(SpecialFlareEjector __instance, WeaponStation weaponStation) { if (!Is(__instance)) return true; weaponStation?.UpdateLastFired(0); /* or the other computers may never hear of it */ if (__instance.attachedUnit != null && !__instance.attachedUnit.disabled && __instance.IsAttached()) (__instance.GetComponent<TowedDecoy>() ?? __instance.gameObject.AddComponent<TowedDecoy>()).Press(); return false; }
        static int Left(Weapon w) { var d = w.GetComponent<TowedDecoy>(); return d != null && d.lost ? 0 : 1; }
        [HarmonyPostfix, HarmonyPatch(typeof(Weapon), nameof(Weapon.GetFullAmmo))] static void Full(Weapon __instance, ref int __result) { if (Is(__instance)) __result = 1; }
        [HarmonyPostfix, HarmonyPatch(typeof(Weapon), nameof(Weapon.GetAmmoTotal))] static void Total(Weapon __instance, ref int __result) { if (Is(__instance)) __result = Left(__instance); }
        [HarmonyPostfix, HarmonyPatch(typeof(Weapon), nameof(Weapon.GetAmmoLoaded))] static void Loaded(Weapon __instance, ref int __result) { if (Is(__instance)) __result = Left(__instance); }
        [HarmonyPostfix, HarmonyPatch(typeof(Weapon), nameof(Weapon.Rearm))] static void Again(Weapon __instance) { if (Is(__instance)) __instance.GetComponent<TowedDecoy>()?.Fresh(); }
    }
    public static void Install() => Harmony.CreateAndPatchAll(typeof(Patches));
}
