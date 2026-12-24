using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

// Every sound the mod brings goes through the game's own mixer, so the volume sliders in the settings work on it: the parachute, the float bags, the tail fan, the loudspeaker, all of them.
[HarmonyPatch]
static class Voices
{
    static readonly HashSet<string> told = new HashSet<string>();
    public static void Route(GameObject o)
    {
        var m = SoundManager.i; if (m == null || o == null) return;
        foreach (var a in o.GetComponentsInChildren<AudioSource>(true)) { var g = a.outputAudioMixerGroup; if (g != null && g.audioMixer == m.EffectsMixer.audioMixer) continue; a.outputAudioMixerGroup = m.EffectsMixer; if (told.Add(o.name + a.name)) BlueThunderPlugin.Log.LogInfo($"sound on the effects slider: {a.name} of {o.name}{(g != null ? " (was " + g.name + ")" : "")}"); }
    }
    [HarmonyPostfix, HarmonyPatch(typeof(Hardpoint), nameof(Hardpoint.SpawnMount))]
    static void Mounted(Aircraft aircraft, GameObject __result) { if (__result != null && __result.name.StartsWith("BlueThunder") || aircraft != null && aircraft.definition != null && aircraft.definition.jsonKey == "BlueThunder") Route(__result); }
    [HarmonyPostfix, HarmonyPatch(typeof(Missile), nameof(Missile.Awake))]
    static void Woken(Missile __instance) { if (__instance.definition != null && __instance.definition.jsonKey != null && __instance.definition.jsonKey.StartsWith("BlueThunder")) Route(__instance.gameObject); }
}
