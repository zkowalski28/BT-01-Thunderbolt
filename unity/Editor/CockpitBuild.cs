using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// The cockpit: light meshes with their own three texture sheets, made by tools/meshtool (Interior*.cs). Nothing here comes from another aircraft's cockpit
// but the kind of material, which the game must already carry: CAS1_cockpit, with every picture replaced.
public static partial class BlueThunderBuild
{
    static Material[] inside; static Material legendsOff;
    static readonly HashSet<string> insideParts = new HashSet<string>();

    static void ReadInside()
    {
        insideParts.Clear();
        using (var r = new BinaryReader(File.OpenRead(Home + "/baked/interior.bin")))
        {
            Check(r.ReadString() == "BTINSIDE1", "interior.bin is not this version"); string name; long tris = 0, far = 0;
            while ((name = r.ReadString()) != "")
            {
                var p = new Piece { pivot = V(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) }; int n = r.ReadInt32(); var pos = new Vector3[n]; var nor = new Vector3[n]; var tan = new Vector4[n]; var uv = new Vector2[n];
                for (int i = 0; i < n; i++) { pos[i] = V(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); nor[i] = V(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); tan[i] = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); }
                var m = new Mesh { name = "BT_" + name, indexFormat = n > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 }; m.vertices = pos; m.normals = nor; m.tangents = tan; m.uv = uv; int subs = r.ReadInt32(); m.subMeshCount = subs; p.slots = new int[subs];
                for (int s = 0; s < subs; s++) { p.slots[s] = 100 + r.ReadInt32(); var ix = new int[r.ReadInt32()]; for (int i = 0; i < ix.Length; i++) ix[i] = r.ReadInt32(); m.SetTriangles(ix, s); if (name.EndsWith("_far")) far += ix.Length / 3; else tris += ix.Length / 3; }
                m.RecalculateBounds(); MeshUtility.Optimize(m); p.mesh = m; pieces[name] = p; insideParts.Add(name); AssetDatabase.AddObjectToAsset(m, Art + "/Meshes.asset");
            }
            Say($"cockpit: {tris} triangles near, {far} far");
        }
    }
    static void PaintInside()
    {
        Material Sheet(string n)
        {
            var paint = Picture($"BT_{n}.png"); if (n == "Cabin") { var im = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(paint)); im.textureCompression = TextureImporterCompression.Compressed; im.SaveAndReimport(); } /* plain painted walls: half the size, nothing to see */ var mask = Picture($"BT_{n}Mask.png", false, false, false, 2048); var m = Copy("BT_" + n, "CAS1_cockpit", "_BaseMap", paint, "_BumpMap", Picture($"BT_{n}Normal.png", false, true, false, 2048), "_MetallicGlossMap", mask, "_OcclusionMap", mask, "_Smoothness", 1f, "_BumpScale", 1f, "_OcclusionStrength", 1f, "_BaseColor", Color.white);
            m.SetTexture("_MainTex", m.GetTexture("_BaseMap")); EditorUtility.SetDirty(m); return m;
        }
        inside = new[] { Sheet("Panels"), Sheet("Cabin"), Sheet("Racks") };
        legendsOff = Copy("BT_Legends", "CockpitWarningLight", "_EmissionMap", Picture("BT_Legends.png", true, false, false, 2048), "_BaseColor", new Color(0, 0, 0, 0), "_EmissionColor", new Color(.20f, .30f, .22f, 1)); legendsOff.SetTexture("_BaseMap", null); legendsOff.renderQueue = 3000; EditorUtility.SetDirty(legendsOff);
    }
    static Material Inside(int slot) => slot == 109 ? legendsOff : inside[slot - 100];
    // The inner face of a section, hung in the same place as its outer one.
    static MeshRenderer Inner(string piece, Transform parent, string called = null) => Hang(called ?? piece, parent, piece + "_in");
    static void Legends(Transform cab, Transform roof) { foreach (var (n, at) in new[] { ("legends", cab), ("legends_roof", roof) }) { var r = Hang(n, at, n, null, false); r.enabled = false; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; cockpitOnly.Add(r); } }
}
public static partial class BlueThunderBuild
{
    // The figures in the pilot's view: our own copies, laid out from the game's utility helicopter, whose view shows the same things and one gauge more (its pusher propeller), which goes.
    static void OwnView(AircraftParameters cfg)
    {
        GameObject Own(string from, string name, string gone)
        {
            var path = Mod + "/Art/" + name + ".prefab"; var src = StockAsset<GameObject>("GameObject/" + from + "_PLACEHOLDER.prefab"); Check(src, from); Check(AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(src), path), name); var p = PrefabUtility.LoadPrefabContents(path);
            try { foreach (var q in p.GetComponentsInChildren<Transform>(true)) if (q && PrefabUtility.IsOutermostPrefabInstanceRoot(q.gameObject)) PrefabUtility.UnpackPrefabInstance(q.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction); /* the gauges are prefabs of their own, and the builder cannot link into those */ var t = p.GetComponentsInChildren<Transform>(true).FirstOrDefault(q => q.name == gone); Check(t, gone); Object.DestroyImmediate(t.gameObject);
                // the start-up list names gauges by kind only: point it at our own, not at the game's prefabs
                foreach (var b in p.GetComponentsInChildren<MonoBehaviour>(true)) { if (!b) continue; var so = new SerializedObject(b); var list = so.FindProperty("appsToShowFirst"); if (list == null) continue; for (int i = list.arraySize - 1; i >= 0; i--) { var was = list.GetArrayElementAtIndex(i).objectReferenceValue; var ours = was ? p.GetComponentInChildren(was.GetType(), true) : null; if (ours) list.GetArrayElementAtIndex(i).objectReferenceValue = ours; else { list.GetArrayElementAtIndex(i).objectReferenceValue = null; list.DeleteArrayElementAtIndex(i); } } Say($"view starts with {list.arraySize} gauges of our own"); so.ApplyModifiedPropertiesWithoutUndo(); }
                // this helicopter's rotor and limits: the warning horn below 310 turns (normal is 378, whisper mode 333), the dial to 400, the speed warning at 110 m/s
                int told = 0; foreach (var b in p.GetComponentsInChildren<MonoBehaviour>(true)) { if (!b) continue; var so = new SerializedObject(b); var rotors = so.FindProperty("sourceNames"); if (rotors != null && rotors.arraySize > 0 && rotors.GetArrayElementAtIndex(0).stringValue.StartsWith("hub_")) { rotors.arraySize = 1; rotors.GetArrayElementAtIndex(0).stringValue = "rotorhub"; told++; } foreach (var (n, v) in new[] { ("warningThreshold", 310f), ("rpmWarningThreshold", 310f), ("maxRPM", 400f), ("maxRpm", 400f), ("overspeedThreshold", 110f) }) { var q = so.FindProperty(n); if (q != null) { q.floatValue = v; told++; } } so.ApplyModifiedPropertiesWithoutUndo(); }
                Check(told >= 4, "the view's gauges did not take our rotor: " + told); Say($"{name}: {told} settings of our own"); p.name = name; PrefabUtility.SaveAsPrefabAsset(p, path); } finally { PrefabUtility.UnloadPrefabContents(p); }
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        Set(cfg, "HUDExtras", Own("UtilityHelo1_HUDExtras", "BT_View", "customAxis1Gauge"), "physicalHUDExtras", Own("UtilityHelo1_PhysicalHUDExtras", "BT_ViewSolid", "PhysicalPusherPropGauge"));
    }
    // the helicopter on the status page: ours, drawn from the front by the mesh tool
    static void OwnFront(GameObject page) { Picture("BT_Front.png", true, false, true, 1024, true); var i = page.GetComponentsInChildren<UnityEngine.UI.Image>(true).Single(q => q.name == "frontProfile"); i.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Mod + "/Art/BT_Front.png"); i.preserveAspect = true; Check(i.sprite, "front view"); }
}
