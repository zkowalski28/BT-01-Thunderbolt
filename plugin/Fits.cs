using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Fills the wing slots when the game has loaded its weapons: everything the game or any other installed mod hangs on an aircraft goes on the list of the places it has room at.
// Nothing here names another mod, so whatever is installed simply shows up, and without them only the game's own weapons do.
static class Fits
{
    // Made for a weapon bay, a deck, a door or one certain aircraft, or no store at all.
    static readonly string[] Not = { "bay", "rotary", "door", "sidemount", "hook", "jato", "rato", "capacitor", "radome", "radar_", "ufo", "cargo", "container", "stack", "drum", "comb_", "fwd_", "rear_", "silo" };

    // Every time a scene has loaded: other mods add their weapons some time after the game has its own. Going over it again changes nothing.
    public static void Fill(Encyclopedia __instance)
    {
        var def = __instance.aircraft.FirstOrDefault(a => a != null && a.jsonKey == "BlueThunder"); var wm = def != null && def.unitPrefab != null ? def.unitPrefab.GetComponent<Aircraft>().weaponManager : null; var sets = wm != null ? wm.hardpointSets : null; if (sets == null || sets.Length != 11) return;
        int small = 0, big = 0; foreach (var m in __instance.weaponMounts)
        {
            try
            {
                if (m == null || m.prefab == null || m.info == null || m.jsonKey == null || m.jsonKey.StartsWith("BlueThunder") || m.missileBay || m.Cargo || m.Troops || m.tailHook || m.slingloadHook || m.radar || !m.IsAllowed(true)) continue;
                string key = m.jsonKey.ToLowerInvariant(); if (key.Contains("internal") || key.Contains("inernal") || Not.Any(key.Contains) && !key.Contains("pod") || m.turret && !key.Contains("pod")) continue;
                if (!Size(m.prefab, out var b)) continue; float half = Mathf.Max(b.max.x, -b.min.x), deep = -b.min.y, mass = m.mass;
                // Two neighbours are 51 cm apart, so what stays within 25 cm to each side never touches another store; the middle has 60 cm to the body and 80 cm to the ground.
                if (b.max.y > .25f || b.size.z > 5.2f || half > .55f || deep > .78f || mass > 900f) continue;
                bool fits = half <= .25f && deep <= .6f && mass <= 300f; 
                bool added = false; foreach (int i in fits ? new[] { 1, 2, 3, 4 } : new[] { 9, 10 }) if (!sets[i].weaponOptions.Contains(m)) { sets[i].weaponOptions.Add(m); added = true; } if (!added) continue;
                if (fits) small++; else big++; BlueThunderPlugin.Log.LogInfo($"fits {(fits ? "inner and outer" : "middle")}: {m.jsonKey} ({m.mountName}), {half * 2:f2} m wide, {deep:f2} m deep, {b.size.z:f2} m long, {mass:f0} kg");
            }
            catch (System.Exception e) { BlueThunderPlugin.Log.LogWarning($"left out {m.name}: {e.Message}"); }
        }
        if (small + big > 0) BlueThunderPlugin.Log.LogInfo($"wing slots offer {small} more loads for the inner and outer places and {big} for the middle");
    }

    // from the meshes, because a prefab that was never spawned has no bounds of its own
    static bool Size(GameObject o, out Bounds all)
    {
        all = default; bool any = false; var root = o.transform.worldToLocalMatrix; foreach (var r in o.GetComponentsInChildren<Renderer>())
        {
            var mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null; if (mesh == null || !r.enabled) continue; var to = root * r.transform.localToWorldMatrix; var b = mesh.bounds;
            for (int i = 0; i < 8; i++) { var p = to.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))); if (any) all.Encapsulate(p); else { all = new Bounds(p, Vector3.zero); any = true; } }
        }
        return any;
    }
}
