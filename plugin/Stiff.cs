using HarmonyLib;
using UnityEngine;

// The helicopter is a chain of sections held by joints, and the game lets its physics settle such a chain only a few times each step: the long tail gave way sideways in every turn and swung back.
// Settling it more often makes every joint firm. What it takes to break one stays the same.
[HarmonyPatch]
static class Stiff
{
    const int Rounds = 48, SpeedRounds = 6;
    [HarmonyPostfix, HarmonyPatch(typeof(AeroPart), nameof(AeroPart.CreateJoints))]
    static void Firm(AeroPart __instance) { var u = __instance.parentUnit; if (u == null || u.definition == null || u.definition.jsonKey != "BlueThunder" || __instance.rb == null) return; __instance.rb.solverIterations = Rounds; __instance.rb.solverVelocityIterations = SpeedRounds; }
}
