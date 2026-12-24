using System.Linq;
using HarmonyLib;
using UnityEngine;

// The loudspeaker pod. The trigger switches the music on and off, and it runs until it is switched off, the pod is gone or the helicopter is out of action.
// The game already tells every player that the trigger was pulled, so everyone hears it without anything new being sent.
public class Loudspeaker : MonoBehaviour
{
    Weapon weapon; AudioSource voice; float pressed = -9; bool on; public bool Playing => on;
    public static bool Is(Weapon w) => w is SpecialFlareEjector && w.info != null && w.info.name.StartsWith("BlueThunder_Speaker");
    // the wings are bodies of their own, outside the helicopter's own tree, so the pods are found part by part
    static System.Collections.Generic.IEnumerable<Loudspeaker> On(Unit u) => u is Aircraft a ? a.partLookup.Where(p => p != null).SelectMany(p => p.GetComponentsInChildren<Loudspeaker>()).Distinct() : Enumerable.Empty<Loudspeaker>();
    public static bool Heard(Aircraft a) => On(a).Any(s => s.on);
    public void Press()
    {
        bool held = Time.time - pressed < .35f; pressed = Time.time; if (held) return; // the game calls this every step for as long as the trigger is held
        if (weapon == null) { weapon = GetComponent<Weapon>(); voice = GetComponent<AudioSource>(); } on = !on;
        // two pods would only play over each other: the first one speaks for both
        var first = On(weapon.attachedUnit).FirstOrDefault(); if (on && first == this) voice.Play(); else voice.Stop(); BlueThunderPlugin.Log.LogInfo($"loudspeaker {(on ? "on" : "off")}{(voice.isPlaying ? ", playing " + voice.clip.name : "")}");
    }
    void Update() { if (on && (weapon.attachedUnit == null || weapon.attachedUnit.disabled || !weapon.IsAttached())) { on = false; voice.Stop(); } }
}

[HarmonyPatch]
static class LoudspeakerPatches
{
    [HarmonyPrefix, HarmonyPatch(typeof(SpecialFlareEjector), nameof(SpecialFlareEjector.Fire))]
    static bool Fire(SpecialFlareEjector __instance, WeaponStation weaponStation) { if (!Loudspeaker.Is(__instance)) return true; weaponStation?.UpdateLastFired(0); /* or the other computers may never hear of it */ if (__instance.attachedUnit != null && !__instance.attachedUnit.disabled && __instance.IsAttached()) (__instance.GetComponent<Loudspeaker>() ?? __instance.gameObject.AddComponent<Loudspeaker>()).Press(); return false; }
    // it never runs out
    [HarmonyPostfix, HarmonyPatch(typeof(Weapon), nameof(Weapon.GetFullAmmo))] static void Full(Weapon __instance, ref int __result) { if (Loudspeaker.Is(__instance)) __result = 1; }
    [HarmonyPostfix, HarmonyPatch(typeof(Weapon), nameof(Weapon.GetAmmoTotal))] static void Total(Weapon __instance, ref int __result) { if (Loudspeaker.Is(__instance)) __result = 1; }
    [HarmonyPostfix, HarmonyPatch(typeof(Weapon), nameof(Weapon.GetAmmoLoaded))] static void Loaded(Weapon __instance, ref int __result) { if (Loudspeaker.Is(__instance)) __result = 1; }
}
