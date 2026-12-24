using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

// The weapon page on the dashboard: the helicopter from the front with a box for every place a weapon hangs. The game's own part for it (PylonIndicator) is also on the head-up display, and interface mods that tidy up that one
// (NOWT-UI) switch off every PylonIndicator they find, which left the upper half of our big screen black. So this page is kept by a part of our own with the same colours.
public class StoresPage : MonoBehaviour
{
    static readonly FieldInfo Sets = AccessTools.Field(typeof(PylonIndicator), "pylonElementSets"), Whose = AccessTools.Field(typeof(PylonIndicator), "attachedAircraft"); static MethodInfo paint, prepare;
    Array sets; Aircraft aircraft; float next; readonly int[] shown = new int[16];
    public static void Take(TacScreen screen, Aircraft aircraft)
    {
        foreach (var p in screen.GetComponentsInChildren<PylonIndicator>(true))
        {
            var page = p.gameObject.AddComponent<StoresPage>(); page.aircraft = aircraft; page.sets = (Array)Sets.GetValue(p); var kind = Sets.FieldType.GetElementType(); paint ??= AccessTools.Method(kind, "Update"); prepare ??= AccessTools.Method(kind, "ComputeSaturationRatios");
            for (int i = 0; i < page.sets.Length; i++) { prepare.Invoke(page.sets.GetValue(i), null); page.shown[i] = -1; } Whose.SetValue(p, aircraft); p.enabled = false; DestroyImmediate(p); // it lets go of the aircraft's events as it goes, which needs an aircraft
        }
    }
    void Update()
    {
        if (Time.time < next || aircraft == null || aircraft.weaponManager == null) return; next = Time.time + .5f; var at = aircraft.weaponManager.HardpointsIndexes; var theme = NuclearOption.UIStyleSystem.ThemeManager.Active.ColorTheme;
        for (int i = 0; i < sets.Length && i < shown.Length; i++)
        {
            int now = 1; if (at.TryGetValue(i, out var weapons)) { int left = 0; foreach (var w in weapons) if (w != null) left += w.ammo; now = left > 0 ? 3 : 2; } if (now == shown[i]) continue; shown[i] = now;
            paint.Invoke(sets.GetValue(i), new object[] { now == 1 ? Color.gray : now == 2 ? (Color)theme.Alert : (Color)theme.AllClear, now != 1 });
        }
    }
}

[HarmonyPatch(typeof(TacScreen), nameof(TacScreen.Initialize))]
static class StoresPagePatch { [HarmonyPostfix] static void Ours(TacScreen __instance, Aircraft aircraft) { if (aircraft != null && aircraft.definition != null && aircraft.definition.jsonKey == "BlueThunder") StoresPage.Take(__instance, aircraft); } }
