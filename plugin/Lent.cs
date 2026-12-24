using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;

// Offers this helicopter's weapons to every other aircraft as extra choices. A slot is known by a stock store it can carry, so modded aircraft get them too. Nothing is taken away, and computer pilots keep picking from what they had.
[HarmonyPatch]
static class Lent
{
    static readonly (string[] like, string[] get)[] Table =
    {
        // helicopters and tiltrotors
        (new[] { "AGM1_double_compact" }, new[] { "HVRPod", "HornetPod", "RC105", "MinePod", "SentryRack", "SnarePod", "A1_Pod", "A3_Pod", "A14_Pod" }),
        // light pylons
        (new[] { "RocketPod1_single" }, new[] { "HVRPod", "HornetPod", "A2_Pod", "A3_Pod", "A11_Pod", "A13_Pod", "A14_Pod" }),
        // attack aircraft and fighters
        (new[] { "Rocket2_4Pod" }, new[] { "HVRPod", "A9_Pod", "A11_Pod", "A12_Pod", "A13_Pod" }),
        (new[] { "bomb_250_single", "bomb_250_triple", "bomb_500_single" }, new[] { "TorchRack", "A20_Pod", "A21_Pod", "A22_Pod", "A23_Pod", "A24_Pod", "A26_Pod", "A27_Pod" }),
        (new[] { "ARM1_single" }, new[] { "A15_Pod", "A16_Pod", "A18_Pod", "A21_Pod" }),
        // the bays of the Darkreach and the AB-4, one bay and both together, and the Mercator's
        (new[] { "bomb_250_triple" }, new[] { "A16_Trio", "A22_Trio", "A23_Trio", "A24_Trio", "A26_Trio" }),
        (new[] { "bomb_250_internalx8", "bomb_500_internalx8", "bomb_250_rotaryx10" }, new[] { "A16_Bay", "A20_Bay", "A21_Bay", "A22_Bay", "A23_Bay", "A24_Bay", "A26_Bay" }),
        (new[] { "bomb_250_rotaryx30", "BallisticMissile1_internalx2" }, new[] { "A27_Bay" }),
        (new[] { "bomb_demolition_bayx2" }, new[] { "A16_Drop", "A20_Drop", "A21_Drop", "A22_Drop", "A23_Drop", "A24_Drop", "A26_Drop", "A27_Drop" }),
    };

    public static void Offer(Encyclopedia __instance)
    {
        var ours = __instance.weaponMounts.Where(m => m != null && m.jsonKey != null && m.jsonKey.StartsWith("BlueThunder_")).GroupBy(m => m.jsonKey.Substring(12)).ToDictionary(g => g.Key, g => g.First()); if (ours.Count == 0) return; // not loaded yet, the next scene tries again
        foreach (var k in Table.SelectMany(t => t.get).Distinct()) if (!ours.ContainsKey(k)) BlueThunderPlugin.Log.LogWarning("no such weapon to lend: " + k);
        foreach (var def in __instance.aircraft)
        {
            if (def == null || def.unitPrefab == null || def.jsonKey == "BlueThunder" || !def.unitPrefab.TryGetComponent<Aircraft>(out var a) || a.weaponManager == null || a.weaponManager.hardpointSets == null) continue; var got = new HashSet<string>();
            foreach (var set in a.weaponManager.hardpointSets) foreach (var (like, get) in Table)
            {
                if (set == null || set.weaponOptions == null || !set.weaponOptions.Any(m => m != null && like.Contains(m.jsonKey))) continue;
                foreach (var k in get) if (ours.TryGetValue(k, out var m) && !set.weaponOptions.Contains(m)) { set.weaponOptions.Add(m); got.Add(k); }
            }
            if (got.Count > 0) BlueThunderPlugin.Log.LogInfo($"{def.unitName} can also carry {got.Count}: {string.Join(" ", got)}");
        }
    }

    static WeaponManager chooser;
    [HarmonyPrefix, HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.SelectAIAircraftWeapons))] static void Before(WeaponManager __instance) => chooser = __instance;
    [HarmonyFinalizer, HarmonyPatch(typeof(WeaponManager), nameof(WeaponManager.SelectAIAircraftWeapons))]
    static void After(WeaponManager __instance, Loadout __result)
    {
        chooser = null; if (__result == null) return; var sets = __instance.hardpointSets; if (sets.Length != 11 || sets[8].name != "Belly") return;
        for (int i = 9; i < __result.mounts.Count; i++) __result.mounts[i] = Loadout.Mount.Empty; // the random pick does not know that the middle needs its neighbours empty
    }
    [HarmonyPostfix, HarmonyPatch(typeof(WeaponChecker), nameof(WeaponChecker.GetAvailableWeaponsNonAlloc))]
    static void Available(List<WeaponMount> outAvailable)
    {
        if (chooser == null || chooser.hardpointSets.Length == 11 && chooser.hardpointSets[8].name == "Belly") return;
        outAvailable.RemoveAll(m => m != null && m.jsonKey != null && m.jsonKey.StartsWith("BlueThunder_"));
    }
}
