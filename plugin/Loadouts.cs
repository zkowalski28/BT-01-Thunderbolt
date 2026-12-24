using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

// Left and right wing have slots of their own since 2.3.0: gun, inner left and right, outer left and right, wingtip left and right, floats, belly. Missions made before that name both wings as one,
// in five or six slots, and the game would misread or throw away such a loadout: spread it over all of them. Since 2.21.0 the middle left and right follow at the end, so nine slots only need two empty ones more.
[HarmonyPatch]
static class Loadouts
{
    static readonly int[] From = { 0, 1, 1, 2, 2, 3, 3, 4, 5 };
    static List<T> Spread<T>(List<T> old, System.Func<T, T> copy, T none) { var l = new List<T>(); if (old.Count == From.Length) l.AddRange(old); else foreach (int i in From) l.Add(i < old.Count ? copy(old[i]) : none); l.Add(none); l.Add(none); return l; }
    static bool Old(int count, WeaponManager w) => (count == 5 || count == 6 || count == From.Length) && w != null && w.hardpointSets.Length == From.Length + 2 && w.hardpointSets[8].name == "Belly";

    [HarmonyPrefix, HarmonyPatch(typeof(SavedLoadout), nameof(SavedLoadout.CreateLoadout), typeof(WeaponManager))]
    static void Mission(SavedLoadout __instance, WeaponManager weaponManager) { if (Old(__instance.Selected.Count, weaponManager)) __instance.Selected = Spread(__instance.Selected, m => (SavedMount)m.Clone(), SavedMount.Empty); }

    // One empty livery slot on any mount stops the game before it sets up the weapons: no ammunition, no livery (2.17.0 and earlier, RC-105 cannon). Empty slots are dropped.
    [HarmonyPrefix, HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.UpdateColorables))]
    static void Livery(List<Renderer> ___skinnables, Aircraft ___aircraft) { ___skinnables.RemoveAll(r => r == null); }
    [HarmonyPrefix, HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.InitializeWeaponManager))]
    static void Spawned(WeaponManager __instance, Aircraft ___aircraft)
    {
        if (___aircraft == null || ___aircraft.definition == null || ___aircraft.definition.jsonKey != "BlueThunder") return; var l = ___aircraft.loadout;
        if (l != null && Old(l.mounts.Count, __instance)) { var all = Spread(l.mounts, m => m, default); l.mounts.Clear(); l.mounts.AddRange(all); }
    }
}
