using System.Linq;
using HarmonyLib;
using UnityEngine;

// What moves on the rescue hoist: the drum turns with the cable, the hook swings down from its rest under the winch, and the collar unfolds once there is room for it.
// Lowering, catching, reeling in and rescue are the game's own cargo hook.
public class Hoist : MonoBehaviour
{
    const float Drum = .055f; static readonly Quaternion Stowed = Quaternion.Euler(-88, 0, 0);
    SlingloadHook line; Transform drum, hook, collar; LineRenderer rope; LineRenderer[] legs; float last, sway; Unit held; Transform chest; SlingloadHook.DeployState was; Aircraft aircraft;
    public void Fit(SlingloadHook l, Aircraft a)
    {
        line = l; aircraft = a; var all = GetComponentsInChildren<Transform>(true); drum = all.FirstOrDefault(t => t.name == "winchdrum"); hook = all.FirstOrDefault(t => t.name == "hook"); collar = all.FirstOrDefault(t => t.name == "collar");
        rope = all.FirstOrDefault(t => t.name == "WinchPos")?.GetComponent<LineRenderer>(); legs = all.Where(t => t.name.StartsWith("Sling")).Select(t => t.GetComponent<LineRenderer>()).Where(r => r != null).ToArray();
        if (drum == null || hook == null || collar == null) { BlueThunderPlugin.Log.LogWarning("hoist: a piece is missing"); Destroy(this); }
    }
    void LateUpdate()
    {
        if (line == null) return; float length = line.GetLineLength();
        if (line.deployState != was) { was = line.deployState; BlueThunderPlugin.Log.LogInfo($"hoist {was}, cable {length:f1} m"); }
        if (length != last) { drum.Rotate(Mathf.Clamp(length - last, -.5f, .5f) / Drum * Mathf.Rad2Deg, 0, 0, Space.Self); last = length; }
        // the game hangs a load by its very top: hold the hook above that, so the collar goes round the chest and the straps spread to the corners of a pallet
        var load = line.deployState == SlingloadHook.DeployState.Connected || line.deployState == SlingloadHook.DeployState.RescuePilot ? line.GetSuspendedUnit() : null; bool person = load is PilotDismounted;
        bool noose = length > 1.4f && (load == null || person); if (collar.gameObject.activeSelf != noose) collar.gameObject.SetActive(noose); bool lifting = load != null && !person; foreach (var g in legs) if (g.gameObject.activeSelf != lifting) g.gameObject.SetActive(lifting);
        if (line.deployState == SlingloadHook.DeployState.Retracted) { hook.localRotation = Stowed; hook.localPosition = Vector3.zero; return; }
        var end = line.hook.position; var top = line.winch.position; float raise = load == null ? 0 : Mathf.Clamp(Vector3.Distance(top, end) - .25f, 0, person ? .37f : 1.3f); var at = Vector3.MoveTowards(end, top, raise); hook.position = at;
        if (rope != null && raise > 0) for (int i = 0; i < rope.positionCount; i++) rope.SetPosition(i, Vector3.Lerp(top, at, i / (rope.positionCount - 1f)));
        // hangs plumb, trailing a little in the wind of its own speed; the collar faces the way its passenger does
        var trail = aircraft.rb != null ? Vector3.ClampMagnitude(-aircraft.rb.linearVelocity * .012f, .45f) : Vector3.zero; trail.y = 0; sway += Time.deltaTime; var up = load != null ? (top - at).normalized : (Vector3.up - trail + new Vector3(Mathf.Sin(sway * 1.3f), 0, Mathf.Sin(sway * 1.7f)) * .03f).normalized;
        if (load != held) { held = load; chest = person ? load.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "chest") : null; if (person && chest == null) BlueThunderPlugin.Log.LogWarning("hoist: the pilot has no chest bone"); }
        if (chest != null) { var reach = at - chest.position; up = reach.normalized; }
        var plumb = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0, (load != null ? load : (Unit)aircraft).transform.eulerAngles.y, 0); hook.rotation = Quaternion.Slerp(hook.parent.rotation * Stowed, plumb, Mathf.Clamp01(length / .5f));
        if (!lifting) return; var d = load.definition; var low = hook.position - hook.up * .17f;
        for (int i = 0; i < legs.Length; i++)
        {
            var g = legs[i]; g.useWorldSpace = true; g.positionCount = 2; g.SetPosition(0, low); g.SetPosition(1, load.transform.TransformPoint((i % 2 * 2 - 1) * d.width * .42f, d.height * .45f, (i / 2 * 2 - 1) * d.length * .42f));
        }
    }
}

[HarmonyPatch]
static class HoistPatches
{
    [HarmonyPostfix, HarmonyPatch(typeof(SlingloadHook), nameof(SlingloadHook.AttachToUnit))]
    static void Fitted(SlingloadHook __instance, Unit unit) { if (unit is Aircraft a && a.GetComponent<BlueThunder>() != null && __instance.GetComponent<Hoist>() == null) __instance.gameObject.AddComponent<Hoist>().Fit(__instance, a); }
}
