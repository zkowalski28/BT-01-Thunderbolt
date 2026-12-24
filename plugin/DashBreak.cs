using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// The instrument panel is drawn as part of the rear cockpit section, because the game's screen code lives there. When the front section is shot off the panel has to go with it:
// at that moment everything inside the panel's space is cut out of the rear section's meshes and hung on the front one, with its screens and lamps dead. Costs nothing before that.
public class DashBreak : MonoBehaviour
{
    // in the helicopter's own frame: the panel with its shroud and screens, and the compass on the windscreen beam
    static readonly Bounds[] spaces = { Space(-.46f, -.06f, 2.27f, .46f, .54f, 2.85f), Space(.10f, .64f, 2.19f, .24f, .80f, 2.33f), Space(-.60f, -1.1f, 1.98f, .62f, .38f, 2.95f) }; // the last: what stands on the front floor (console lamps, pedals, desk lamp); not used for the cabin's own shell
    static readonly HashSet<string> whole = new HashSet<string> { "compasscard", "pedal_L", "pedal_R", "joystick" }; // these move, so they go over as they are
    static readonly HashSet<string> lamps = new HashSet<string> { "panellamps", "legends", "eyemarks", "eyepic", "warningLightMissile", "warningLightTerrain" };
    static Bounds Space(float x0, float y0, float z0, float x1, float y1, float z1) { var b = new Bounds(); b.SetMinMax(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1)); return b; }
    UnitPart front, back; Vector3 seat; Quaternion level; readonly List<(MeshFilter mesh, Matrix4x4 body, Vector3 at, Quaternion turn)> things = new List<(MeshFilter, Matrix4x4, Vector3, Quaternion)>(); readonly List<Object> made = new List<Object>(); bool done;

    // found at once, while everything still stands where it was built: the game takes the sections apart when its physics start
    void Awake()
    {
        var parts = GetComponentsInChildren<UnitPart>(true); front = parts.FirstOrDefault(p => p.name == "cockpit_F"); back = parts.FirstOrDefault(p => p.name == "cockpit_R"); if (front == null || back == null) return;
        foreach (var f in back.GetComponentsInChildren<MeshFilter>(true).Concat(GetComponentsInChildren<Transform>(true).Where(t => t.name == "joystick" && t.GetComponentInParent<UnitPart>(true) != back).SelectMany(t => t.GetComponentsInChildren<MeshFilter>(true))).Distinct())
        {
            if (f.GetComponentInParent<UnitPart>(true) != back && !Stick(f.transform) || f.sharedMesh == null || f.GetComponentInParent<Pilot>(true) != null) continue; var body = transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
            if (!spaces.Any(s => Meets(f.sharedMesh.bounds, body, s))) continue; things.Add((f, body, front.transform.InverseTransformPoint(f.transform.position), Quaternion.Inverse(front.transform.rotation) * f.transform.rotation));
        }
        seat = back.transform.InverseTransformPoint(front.transform.position); level = Quaternion.Inverse(back.transform.rotation) * front.transform.rotation; front.OnDetach += Off;
    }
    static bool Stick(Transform t) => t.name == "joystick" || t.parent != null && t.parent.name == "joystick";
    static bool Meets(Bounds b, Matrix4x4 m, Bounds s) { var r = new Bounds(m.MultiplyPoint3x4(b.center), Vector3.zero); for (int i = 0; i < 8; i++) r.Encapsulate(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)))); return r.Intersects(s); }
    // the game calls a section detached only once it is half a metre away and turned ten degrees; until then the panel would hang in the air
    void LateUpdate()
    {
        if (done || front == null || back == null) { enabled = false; return; }
        if ((back.transform.InverseTransformPoint(front.transform.position) - seat).sqrMagnitude > .15f * .15f || Quaternion.Angle(Quaternion.Inverse(back.transform.rotation) * front.transform.rotation, level) > 12f) Off(front);
    }
    void Off(UnitPart _)
    {
        if (done || front == null) return; done = true; int moved = 0, cut = 0;
        foreach (var (f, body, at, turn) in things)
        {
            if (f == null || !f.TryGetComponent<MeshRenderer>(out var r)) continue; var m = f.sharedMesh; if (m == null) continue; if (!m.isReadable) { BlueThunderPlugin.Log.LogWarning("panel: cannot cut " + f.name); continue; }
            if (whole.Contains(f.name) || Stick(f.transform)) { f.transform.SetParent(front.transform, false); f.transform.localPosition = at; f.transform.localRotation = turn; moved++; continue; }
            var p = m.vertices; var goes = new bool[p.Length]; for (int i = 0; i < p.Length; i++) { var q = body.MultiplyPoint3x4(p[i]); goes[i] = spaces[0].Contains(q) || spaces[1].Contains(q) || f.name != "cabin" && spaces[2].Contains(q); }
            var stay = new List<int[]>(); var leave = new List<int[]>(); int n = 0;
            for (int s = 0; s < m.subMeshCount; s++) { var t = m.GetTriangles(s); var a = new List<int>(t.Length); var b = new List<int>(); for (int i = 0; i < t.Length; i += 3) { var to = goes[t[i]] && goes[t[i + 1]] && goes[t[i + 2]] ? b : a; to.Add(t[i]); to.Add(t[i + 1]); to.Add(t[i + 2]); } stay.Add(a.ToArray()); leave.Add(b.ToArray()); n += b.Count / 3; }
            if (n == 0) continue; cut += n; f.sharedMesh = Part(m, stay); if (lamps.Contains(f.name) || f.name.StartsWith("caption") || f.name.StartsWith("clock")) continue; // a dead lamp is simply dark glass
            var o = new GameObject(f.name + "_off") { layer = f.gameObject.layer }; o.transform.SetParent(front.transform, false); o.transform.localPosition = at; o.transform.localRotation = turn; o.transform.localScale = f.transform.localScale; o.AddComponent<MeshFilter>().sharedMesh = Part(m, leave);
            var d = o.AddComponent<MeshRenderer>(); d.shadowCastingMode = r.shadowCastingMode; d.receiveShadows = r.receiveShadows; d.renderingLayerMask = r.renderingLayerMask; d.sharedMaterials = f.name == "tacScreen" ? new[] { Dead(r.sharedMaterial) } : r.sharedMaterials; d.enabled = r.enabled || f.name == "tacScreen"; moved++;
        }
        foreach (var l in back.GetComponentsInChildren<Light>(true)) if (l.name == "desklight") l.gameObject.SetActive(false);
        BlueThunderPlugin.Log.LogInfo($"panel gone with the front: {moved} pieces, {cut} triangles");
    }
    Mesh Part(Mesh m, List<int[]> t) { var n = Instantiate(m); for (int s = 0; s < t.Count; s++) n.SetTriangles(t[s], s, false); made.Add(n); return n; }
    Material Dead(Material like) { var d = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? like.shader); d.color = new Color(.02f, .022f, .025f); if (d.HasProperty("_Smoothness")) d.SetFloat("_Smoothness", .85f); made.Add(d); return d; }
    void OnDestroy() { if (front != null) front.OnDetach -= Off; foreach (var o in made) if (o != null) Destroy(o); }
}
