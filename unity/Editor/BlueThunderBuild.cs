using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Blueprinter;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Builds the Blue Thunder mod from the stock attack helicopter and the meshes baked by tools/meshtool.
//   BlueThunderBuild.Make   rebuilds everything under Mods/BlueThunder
//   BlueThunderBuild.Shots  renders review pictures into BlueThunder/shots
//   BlueThunderBuild.Pack   writes the .nobp into BlueThunder/next; it moves to out once it has passed the tests
public static partial class BlueThunderBuild
{
    const string Title = "BT-01 Thunderbolt", Key = "BlueThunder", Mod = "Assets/Blueprinter/Mods/BlueThunder", Art = Mod + "/Art", Stock = "Assets/Blueprinter/_donotship/";
    static string Home => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

    class Piece { public Vector3 pivot; public Mesh mesh; public int[] slots; }
    static Dictionary<string, Piece> pieces;
    static Material skin, trim, glassOut, glassIn, lens, blur, fanBlur;
    static GameObject root;
    static readonly Dictionary<string, Transform> donor = new Dictionary<string, Transform>();
    static readonly List<Renderer> near = new List<Renderer>(), far = new List<Renderer>(), cockpitOnly = new List<Renderer>(), outsideOnly = new List<Renderer>();
    static readonly HashSet<Transform> keep = new HashSet<Transform>();
    static readonly Dictionary<string, AeroPart> parts = new Dictionary<string, AeroPart>();

    // ------------------------------------------------------------------ small helpers
    static void Check(bool ok, string message) { if (!ok) throw new Exception("[bt] " + message); }
    static void Say(string message) => Debug.Log("[bt] " + message);
    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    static SerializedProperty Find(SerializedObject so, string path)
    {
        var p = so.FindProperty(System.Text.RegularExpressions.Regex.Replace(path, @"\[(\d+)\]", ".Array.data[$1]"));
        Check(p != null, so.targetObject + " has no " + path); return p;
    }
    static void Put(SerializedProperty p, object v)
    {
        switch (v)
        {
            case null: p.objectReferenceValue = null; break;
            case Object o: p.objectReferenceValue = o; break;
            case bool b: p.boolValue = b; break;
            case string s: p.stringValue = s; break;
            case int i: if (p.propertyType == SerializedPropertyType.Float) p.floatValue = i; else p.intValue = i; break;
            case float f: p.floatValue = f; break;
            case Vector3 w: p.vector3Value = w; break;
            case Vector2 w: p.vector2Value = w; break;
            case Array a: p.arraySize = a.Length; for (int i = 0; i < a.Length; i++) Put(p.GetArrayElementAtIndex(i), a.GetValue(i)); break;
            default: throw new Exception("cannot store " + v.GetType());
        }
    }
    static void Set(Object target, params object[] pairs)
    {
        Check(target, "Set on nothing: " + pairs[0]);
        var so = new SerializedObject(target);
        for (int i = 0; i < pairs.Length; i += 2) Put(Find(so, (string)pairs[i]), pairs[i + 1]);
        so.ApplyModifiedPropertiesWithoutUndo();
    }
    static T StockAsset<T>(string relative) where T : Object { var a = AssetDatabase.LoadAssetAtPath<T>(Stock + relative); Check(a, "missing stock placeholder " + relative); return a; }

    static Transform D(string path) { Check(donor.TryGetValue(path, out var t) && t, "donor has no " + path); return t; }
    static Transform Keep(Transform t, bool tree = false)
    {
        keep.Add(t);
        if (tree) foreach (var c in t.GetComponentsInChildren<Transform>(true)) keep.Add(c);
        return t;
    }
    static Transform Place(Transform t, Transform parent, Vector3 world, Quaternion? rotation = null) { t.SetParent(parent, true); t.localScale = Vector3.one; t.SetPositionAndRotation(world, rotation ?? Quaternion.identity); return t; }
    static Transform Child(string name, Transform parent, Vector3 world, Quaternion? rotation = null) { var t = new GameObject(name) { layer = parent.gameObject.layer }.transform; Place(t, parent, world, rotation); keep.Add(t); return t; }

    static Material For(int slot) => slot >= 100 ? Inside(slot) : slot == 0 ? skin : slot == 1 ? glassOut : slot == 2 ? lens : slot >= 4 ? stores[slot - 4] : trim;
    static MeshRenderer Draw(Transform t, string piece, Material only = null)
    {
        Check(pieces.TryGetValue(piece, out var p), "no baked piece " + piece);
        var f = t.GetComponent<MeshFilter>(); if (!f) f = t.gameObject.AddComponent<MeshFilter>(); f.sharedMesh = p.mesh;
        var r = t.GetComponent<MeshRenderer>(); if (!r) r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterials = p.slots.Select(s => only ? only : For(s)).ToArray(); r.enabled = true;
        return r;
    }
    // Adds a drawn piece (and its far version) under a parent, standing where the model has it.
    static MeshRenderer Hang(string name, Transform parent, string piece, List<Renderer> list = null, bool withFar = true, Material only = null)
    {
        var t = Child(name, parent, pieces[piece].pivot); var r = Draw(t, piece, only); near.Add(r); list?.Add(r);
        if (withFar && pieces.ContainsKey(piece + "_far")) far.Add(Draw(Child(name + "_far", parent, pieces[piece].pivot), piece + "_far", only));
        return r;
    }

    // ------------------------------------------------------------------ assets
    static void ReadPieces()
    {
        pieces = new Dictionary<string, Piece>();
        using (var r = new BinaryReader(File.OpenRead(Home + "/baked/pieces.bin")))
        {
            Check(r.ReadString() == "BTMESH2", "pieces.bin is not this version"); string name;
            while ((name = r.ReadString()) != "")
            {
                var p = new Piece { pivot = V(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) }; int n = r.ReadInt32(); var pos = new Vector3[n]; var nor = new Vector3[n]; var uv = new Vector2[n];
                for (int i = 0; i < n; i++) { pos[i] = V(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); nor[i] = V(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); }
                var m = new Mesh { name = "BT_" + name, indexFormat = n > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 }; m.vertices = pos; m.normals = nor; m.uv = uv;
                // the fan sheet takes its picture seen from the front
                if (name == "fanblur") for (int i = 0; i < n; i++) { float a = Mathf.Atan2(pos[i].y, pos[i].x), k = .5f * uv[i].y; uv[i] = new Vector2(.5f + k * Mathf.Cos(a), .5f + k * Mathf.Sin(a)); }
                m.uv = uv; int subs = r.ReadInt32(); m.subMeshCount = subs; p.slots = new int[subs];
                for (int s = 0; s < subs; s++) { p.slots[s] = r.ReadInt32(); var ix = new int[r.ReadInt32()]; for (int i = 0; i < ix.Length; i++) ix[i] = r.ReadInt32(); m.SetTriangles(ix, s); }
                m.RecalculateBounds(); m.RecalculateTangents(); p.mesh = m; pieces[name] = p;
            }
        }
        bool first = true; foreach (var p in pieces.Values) { if (first) AssetDatabase.CreateAsset(p.mesh, Art + "/Meshes.asset"); else AssetDatabase.AddObjectToAsset(p.mesh, Art + "/Meshes.asset"); first = false; }
        Say($"meshes: {pieces.Count}");
    }

    static Texture2D Picture(string file, bool srgb = true, bool normal = false, bool alpha = false, int size = 4096, bool sprite = false)
    {
        var path = Art + "/" + Path.GetFileName(file); File.Copy(Home + "/baked/" + file, Path.Combine(Application.dataPath, "..", path), true); AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var im = (TextureImporter)AssetImporter.GetAtPath(path); im.textureType = sprite ? TextureImporterType.Sprite : normal ? TextureImporterType.NormalMap : TextureImporterType.Default; if (sprite) im.spriteImportMode = SpriteImportMode.Single;
        im.sRGBTexture = srgb; im.alphaIsTransparency = alpha; im.maxTextureSize = size; im.mipmapEnabled = !sprite; im.anisoLevel = sprite ? 1 : 8; im.wrapMode = TextureWrapMode.Clamp; im.textureCompression = sprite ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ; im.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
    static Material Copy(string name, string from, params object[] pairs)
    {
        var m = new Material(StockAsset<Material>("Material/" + from + "_PLACEHOLDER.mat")) { name = name };
        for (int i = 0; i < pairs.Length; i += 2)
        {
            var k = (string)pairs[i]; Check(m.HasProperty(k), name + " has no " + k);
            if (pairs[i + 1] is Texture t) m.SetTexture(k, t); else if (pairs[i + 1] is Color c) m.SetColor(k, c); else m.SetFloat(k, Convert.ToSingle(pairs[i + 1]));
        }
        AssetDatabase.CreateAsset(m, Art + "/" + name + ".mat"); return m;
    }
    static Texture2D Flat(string name, Color32 c, bool srgb)
    {
        var t = new Texture2D(8, 8, TextureFormat.RGBA32, false, !srgb) { name = name }; t.SetPixels32(Enumerable.Repeat(c, 64).ToArray()); t.Apply(false, false); AssetDatabase.CreateAsset(t, Art + "/" + name + ".asset"); return t;
    }

    const string InnerPicture = "Texture2D_15033af04b7f42909945f09cd1b851a9"; // what the game calls the picture on its inner glass
    static Texture2D livery, blueLivery; static readonly Material[] stores = new Material[4]; // two sheets of painted weapons, one for the metal parts of the helicopter and one for the C.O.W.
    static void Paint()
    {
        livery = Picture("BT_Marines.png"); blueLivery = Picture("BT_Livery.png"); var bumps = Picture("BT_Normal.png", false, true); var pal = Picture("BT_Palette.png"); var palM = Picture("BT_PaletteMetal.png", false);
        var white = Flat("BT_White", new Color32(255, 255, 255, 255), false); var sheen = Flat("BT_Sheen", new Color32(20, 20, 20, 120), false);
        skin = Copy("BT_Skin", "AttackHelo1_skin", "_Basecolor", livery, "_Livery", livery, "_Normal", bumps, "_AO", white, "_Metallic", sheen, "_BasecolorDmg", Picture("BT_Damage.png", true, false, false, 2048), "_NormalDmg", Picture("BT_DamageNormal.png", false, true, false, 2048), "_HitPoints", 100f, "_Glossiness", .22f);
        trim = Copy("BT_Trim", "attackHelo1_rotor", "_BaseMap", pal, "_MetallicGlossMap", palM, "_Smoothness", 1f);
        trim.SetTexture("_MainTex", pal); trim.SetTexture("_BumpMap", null); trim.DisableKeyword("_NORMALMAP"); trim.EnableKeyword("_METALLICSPECGLOSSMAP"); EditorUtility.SetDirty(trim);
        for (int i = 0; i < 4; i++) { var no = i == 0 ? "" : $"{i + 1}"; stores[i] = Copy("BT_Stores" + no, "attackHelo1_rotor", "_BaseMap", Picture("BT_Stores" + no + ".png"), "_MetallicGlossMap", Picture("BT_StoresMask" + no + ".png", false, false, false, 2048), "_BumpMap", Picture("BT_StoresNormal" + no + ".png", false, true, false, 2048), "_Smoothness", 1f); stores[i].SetTexture("_MainTex", stores[i].GetTexture("_BaseMap")); stores[i].EnableKeyword("_NORMALMAP"); stores[i].EnableKeyword("_METALLICSPECGLOSSMAP"); EditorUtility.SetDirty(stores[i]); }
        // our own pictures of the spinning blades, in the kind of see-through material the game uses for them
        var dull = Flat("BT_SpinGloss", new Color32(0, 0, 0, 70), false); Material Spin(string name, string picture) { var m = Copy(name, "attackHelo1_rotor_blur", "_BaseMap", Picture(picture, true, false, true, 1024), "_Smoothness", .25f); m.SetTexture("_MetallicGlossMap", dull); m.SetTexture("_MainTex", m.GetTexture("_BaseMap")); /* the game only carries this kind of material with a gloss picture */ EditorUtility.SetDirty(m); return m; }
        blur = Spin("BT_RotorBlur", "BT_RotorBlur.png"); fanBlur = Spin("BT_FanBlur", "BT_FanBlur.png");
        glassOut = Copy("BT_Glass", "AttackHelo1_glass", "_Color", new Color(.40f, .48f, .49f, .19f)); glassIn = Copy("BT_GlassIn", "AttackHelo1_glass_int", InnerPicture, Picture("BT_GlassIn.png", true, false, true, 512)); lens = Copy("BT_LampGlass", "gearLight", "_EmissionColor", Color.black, "_BaseColor", new Color(.62f, .66f, .70f, 1), "_Smoothness", .92f); // plain glass; the plugin puts the lit bulb in while the landing lights burn
    }

    // A convex shell for a part, from its coarse mesh: the outermost points along evenly spread directions, pulled in a little.
    static Mesh Shell(string name, IEnumerable<Vector3> world, Vector3 pivot, float inset)
    {
        var pts = world.ToArray(); Check(pts.Length > 3, "no points for shell " + name); var picked = new HashSet<Vector3>(); const int n = 90;
        for (int i = 0; i < n; i++) { float y = 1 - (i + .5f) * 2 / n, a = i * 2.39996323f, s = Mathf.Sqrt(1 - y * y); var d = V(s * Mathf.Cos(a), y, s * Mathf.Sin(a)); var best = pts[0]; float top = float.MinValue; foreach (var p in pts) { float k = Vector3.Dot(p, d); if (k > top) { top = k; best = p; } } picked.Add(best); }
        var b = new Bounds(pts[0], Vector3.zero); foreach (var p in picked) b.Encapsulate(p);
        var pulled = picked.Select(p => { var d = p - b.center; for (int k = 0; k < 3; k++) d[k] = Mathf.Sign(d[k]) * Mathf.Max(Mathf.Abs(d[k]) - Mathf.Min(inset, b.extents[k] * .4f), 0); return b.center + d - pivot; }).ToArray();
        // the physics engine refuses a shape that is flat in any direction, and then that section cannot be hit at all
        float thin = float.MaxValue; for (int i = 0; i < 400; i++) { float y = 1 - (i + .5f) / 400, h = i * 2.39996323f, s = Mathf.Sqrt(1 - y * y); var d = V(s * Mathf.Cos(h), y, s * Mathf.Sin(h)); float lo = float.MaxValue, hi = float.MinValue; foreach (var q in pulled) { float k = Vector3.Dot(q, d); lo = Mathf.Min(lo, k); hi = Mathf.Max(hi, k); } thin = Mathf.Min(thin, hi - lo); }
        if (thin < .04f) Say($"FLAT shell {name}: {pulled.Length} points, {thin:f3} m thick");
        var m = new Mesh { name = "BT_shell_" + name, vertices = pulled }; var tri = new List<int>(); for (int i = 0; i + 2 < pulled.Length; i++) tri.AddRange(new[] { i, i + 1, i + 2 }); m.triangles = tri.ToArray(); m.RecalculateBounds();
        AssetDatabase.AddObjectToAsset(m, Art + "/Meshes.asset"); return m;
    }
    static IEnumerable<Vector3> Close(string piece, Func<Vector3, bool> only) => pieces[piece].mesh.vertices.Select(v => v + pieces[piece].pivot).Where(only);
    static IEnumerable<Vector3> Points(string piece, Func<Vector3, bool> only = null) => pieces[piece + "_far"].mesh.vertices.Select(v => v + pieces[piece].pivot).Where(v => only == null || only(v));

    // One damage section: keeps the donor's object and settings, swaps position, drawing, shell, mass and air drag.
    static AeroPart Section(string donorPath, string parent, string piece, float mass, float wing, float drag, Func<Vector3, bool> shellPart = null, string[] shellFrom = null, float inset = .015f, bool fine = false)
    {
        var t = donorPath == "" ? root.transform : Keep(D(donorPath)); var name = donorPath == "" ? "root" : t.name; var p = t.GetComponent<AeroPart>(); Check(p, donorPath + " is not a section");
        var pivot = donorPath == "" ? Vector3.zero : pieces[piece].pivot; if (donorPath != "") Place(t, parent == "root" ? root.transform : parts[parent].transform, pivot);
        var shows = new List<Renderer>();
        bool bends = piece != null && piece.StartsWith("skid_"); if (bends) { Object.DestroyImmediate(t.GetComponent<MeshRenderer>()); Object.DestroyImmediate(t.GetComponent<MeshFilter>()); } // drawn on a child, which the plugin bends under the weight (class Skids)
        if (piece != null) { var r = Draw(bends ? Child("form_" + piece, t, pivot) : t, piece); near.Add(r); shows.Add(r); var f = Draw(Child(t.name + "_far", t, pivot), piece + "_far"); far.Add(f); shows.Add(f); }
        var hull = Shell(name, (shellFrom ?? new[] { piece }).SelectMany(s => fine ? Close(s, shellPart).Select(q => V(q.x, q.y, Mathf.Max(q.z, -6.06f - .3f * (q.y - 1.93f)))) /* clear of the slanting front edge of the fin behind it */ : Points(s, shellPart)), pivot, inset);
        var c = t.GetComponent<MeshCollider>(); Check(c, donorPath + " has no collider"); c.sharedMesh = hull; c.convex = true;
        Set(p, "mass", mass, "wingArea", wing, "dragArea", drag, "damageMaterial.renderers", shows.ToArray(), "disintegrateObjects", new Object[0]);
        parts[name] = p; return p;
    }
    // A section the donor does not have: a bare copy of one of its sections, which then becomes a normal section of ours.
    static void Extra(string name, string model)
    {
        var t = Object.Instantiate(D(model).gameObject).transform; t.name = name; t.SetParent(root.transform, false); foreach (var c in t.Cast<Transform>().ToArray()) Object.DestroyImmediate(c.gameObject);
        foreach (var c in t.GetComponents<Component>()) if (!(c is Transform || c is MeshFilter || c is MeshRenderer || c is MeshCollider || c is AeroPart)) Object.DestroyImmediate(c);
        Set(t.GetComponent<AeroPart>(), "liftNormal", null, "connectedAnchor", null, "centerOfMass", null, "damageMaterial.renderers", new Object[0], "disintegrateObjects", new Object[0], "disintegrationEffects", new Object[0]); donor[name] = t;
    }
    // Each section hangs on its parent; the extra links go past the parent and let go together with it, so a chain always breaks clean where it was hit.
    static void Join(string part, params (string to, float strength)[] links)
    {
        var so = new SerializedObject(parts[part]); var j = Find(so, "joints"); var sound = j.arraySize > 0 ? j.GetArrayElementAtIndex(0).FindPropertyRelative("breakSound").objectReferenceValue : null; j.arraySize = links.Length;
        for (int i = 0; i < links.Length; i++)
        {
            var e = j.GetArrayElementAtIndex(i); e.FindPropertyRelative("connectedPart").objectReferenceValue = parts[links[i].to]; e.FindPropertyRelative("tensor").objectReferenceValue = i == 0 || parts[links[i].to].transform != parts[links[0].to].transform.parent ? null : parts[links[0].to]; e.FindPropertyRelative("solverIterations").intValue = part.StartsWith("tail") || part == "fuselage_R" ? 12 : 6;
            e.FindPropertyRelative("breakForce").floatValue = links[i].strength; e.FindPropertyRelative("breakTorque").floatValue = links[i].strength; e.FindPropertyRelative("angleOffset").floatValue = 0; e.FindPropertyRelative("anchor").objectReferenceValue = null; if (sound) e.FindPropertyRelative("breakSound").objectReferenceValue = sound;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }
    static Transform Lift(string donorPath, AeroPart part, float dihedralSide = 0) { var t = Keep(D(donorPath)); var r = t.rotation; t.SetParent(part.transform, false); t.localScale = Vector3.one; t.SetPositionAndRotation(part.transform.position, r); return t; }

    // ------------------------------------------------------------------ the helicopter
    public static void Make()
    {
        var uni = Type.GetType("Cysharp.Threading.Tasks.PlayerLoopHelper, UniTask"); uni?.GetMethod("Init", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic, null, Type.EmptyTypes, null)?.Invoke(null, null);
        foreach (var bag in new System.Collections.IList[] { near, far, cockpitOnly, outsideOnly }) bag.Clear(); donor.Clear(); keep.Clear(); parts.Clear();
        AssetDatabase.DeleteAsset(Mod);
        var was = Bridge.Args; Bridge.Args = new[] { "", "-cloneDonor", "AttackHelo1", "-cloneKey", Key, "-cloneName", "Blue Thunder", "-cloneMod", "BlueThunder" };
        try { CloneAircraftTool.CloneAircraft.Clone(); } finally { Bridge.Args = was; }
        AssetDatabase.CreateFolder(Mod, "Art"); ReadPieces(); ReadInside(); Paint(); PaintInside(); OwnMounts();
        var def = Load<AircraftDefinition>(); var cfg = Load<AircraftParameters>(); var path = AssetDatabase.GetAssetPath(def.unitPrefab);
        root = PrefabUtility.LoadPrefabContents(path);
        try { Assemble(def); OwnTies(); PrefabUtility.SaveAsPrefabAsset(root, path, out var saved); Check(saved, "the prefab did not save"); }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Describe(def, cfg, AssetDatabase.LoadAssetAtPath<GameObject>(path));
        ModInfo.Save("BlueThunder", Title, "2.23.0"); AssetDatabase.SaveAssets(); AssetDatabase.Refresh(); Say("MAKE DONE");
    }
    static T Load<T>() where T : Object { var all = AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { Mod }).Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g))).ToArray(); Check(all.Length == 1, $"{all.Length} {typeof(T).Name} in the mod"); return all[0]; }

    static void Assemble(AircraftDefinition def)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) { var n = AnimationUtility.CalculateTransformPath(t, root.transform); if (!donor.ContainsKey(n)) donor[n] = t; }
        keep.Add(root.transform); var ac = root.GetComponent<Aircraft>();
        const string CR = "cockpit_R", CF = CR + "/cockpit_F", TM = CF + "/turretMount", NO = CF + "/nose", CA = CR + "/canopyframe", WL = "weaponbay_L", WR = "weaponbay_R", TF = "tail_F", TR = TF + "/tail_R", FAN = TR + "/tailrotor", FIN = FAN + "/tailfin", HUB = "rotorhub";

        foreach (var n in new[] { "fuselage_R", "tail_M", "spine", "sponson_L", "sponson_R" }) Extra(n, TR); foreach (var n in new[] { "sidepanel_L", "sidepanel_R", "gunbarrels", "fan", "fin_front", "endplate_L", "endplate_R" }) Extra(n, "weaponbay_L/wing_L/wingtip_L");

        // sections: mass in kg, lifting area, drag area
        Section("", null, "fuselage", 0, 1.0f, .11f, v => v.y < .80f, new[] { "fuselage" });
        Section(CR, "root", "cabin", 310, 0, .03f);
        Section(CF, "cockpit_R", "noseframe", 110, 0, .03f);
        Section(TM, "cockpit_F", null, 50, 0, .01f, null, new[] { "turretdrum" }, .03f, "turretdrum");
        Section("gunbarrels", "turretMount", null, 10, 0, 0, v => v.z > 3.76f && v.z < 4.45f, new[] { "gun" }, .005f, "gun");
        Section(NO, "cockpit_F", "sight", 30, 0, .01f);
        Section(CA, "cockpit_R", "roof", 60, .4f, .01f, null, new[] { "roof", "door_L", "door_R" }, .02f);
        Section("fuselage_R", "root", "fuselage_R", 200, 0, .03f, v => v.y < .74f, null, .03f);
        Section("spine", "root", "spine", 40, 0, .02f, v => v.y > .90f, null, .02f); Hang("gearbox", root.transform, "gearbox"); Hang("mastcooler", root.transform, "mastcooler", null, false);
        foreach (var s in new[] { "L", "R" })
        {
            Section(CF + "/shoulder_" + s, "root", "skid_" + s, 45, 0, .03f, v => v.y < -.70f, null, .04f);
            Section("sidepanel_" + s, "root", "sidepanel_" + s, 20, 0, .01f, v => v.y < .62f, null, .02f);
            Section("engine_" + s, "sidepanel_" + s, "engine_" + s, 105, 0, .01f, v => Mathf.Abs(v.x) > .52f && v.y > .86f, null, .02f);
            Section("weaponbay_" + s, "engine_" + s, "duct_" + s, 30, 0, .02f, v => v.y > .82f, null, .025f);
            Section("sponson_" + s, "root", "sponson_" + s, 45, 0, .02f, v => v.z < 1.95f && v.z > -.45f && Mathf.Abs(v.x) > .72f, null, .035f);
            Section("weaponbay_" + s + "/wing_" + s, "root", null, 45, .5f, .01f, v => Mathf.Abs(v.x) > .68f, new[] { "pod_" + s }, .01f, "pod_" + s);
        }
        Section(HUB, "root", null, 220, 0, .03f, v => v.y > 1.55f, new[] { "hub" }, .02f, "hub");
        Section(TF, "fuselage_R", "tail_F", 75, .5f, .02f, v => v.y > -.20f && v.y < .70f);
        Section("tail_M", "tail_F", "tail_M", 65, 0, .05f, v => v.y > .02f);
        Section(TR, "tail_M", "tail_R", 60, 0, .06f);
        Section(FAN, "tail_R", "fan_shroud", 60, .5f, .10f);
        Section("fan", "tailrotor", "fanhub", 25, 0, 0);
        Section(FIN, "tailrotor", "fin", 18, .6f, .01f, v => v.y > 1.9f); Set(parts["tailfin"], "centerOfMass", Child("weight", parts["tailfin"].transform, V(-.10f, 2.1f, -6.95f))); // stands on the same ledge as fin_front
        Section("fin_front", "tailrotor", "fin_front", 9, 0, .01f, v => v.y > 2.3f && v.y < 2.95f, null, .012f, true); Set(parts["fin_front"], "centerOfMass", Child("weight", parts["fin_front"].transform, V(.10f, 2.1f, -5.62f))); // it stands on a flat ledge, so it is made to topple once loose
        foreach (var s in new[] { "L", "R" }) { Section(FIN + "/elevator_" + s, "tail_R", null, 8, .5f, .01f, null, new[] { "stab_" + s }, .01f, "stab_" + s); Section("endplate_" + s, "elevator_" + s, null, 3, 0, .01f, null, new[] { "endplate_" + s }, .004f, "endplate_" + s); }

        // weight ahead of where the air pushes: loose pieces tumble instead of falling flat, and the game only counts a section as gone once it has turned
        foreach (var s in new[] { "L", "R" }) { float k = s == "L" ? -1 : 1; Set(parts["shoulder_" + s], "centerOfMass", Child("weight", parts["shoulder_" + s].transform, V(k * .90f, -1f, 1.15f))); Set(parts["weaponbay_" + s], "centerOfMass", Child("weight", parts["weaponbay_" + s].transform, V(k * .86f, .95f, -.60f))); /* rolls off the body and falls behind the weapon beam */ Set(parts["endplate_" + s], "centerOfMass", Child("weight", parts["endplate_" + s].transform, V(k * 1.20f, .50f, -4.95f))); }

        Join("cockpit_R", ("root", 120000)); Join("cockpit_F", ("cockpit_R", 40000), ("root", 25000)); Join("turretMount", ("cockpit_F", 40000), ("cockpit_R", 20000)); Join("gunbarrels", ("turretMount", 15000)); Join("nose", ("cockpit_F", 40000));
        Join("canopyframe", ("cockpit_R", 25000), ("cockpit_F", 25000)); Join("fuselage_R", ("root", 60000)); Join("spine", ("root", 20000)); Join("rotorhub", ("root", 160000));
        foreach (var s in new[] { "L", "R" })
        {
            Join("shoulder_" + s, ("root", 40000)); Join("sidepanel_" + s, ("root", 20000)); Join("engine_" + s, ("sidepanel_" + s, 30000), ("root", 20000)); Join("weaponbay_" + s, ("engine_" + s, 20000), ("sidepanel_" + s, 15000)); Join("sponson_" + s, ("root", 40000));
            Join("wing_" + s, ("root", 40000)); Join("elevator_" + s, ("tail_R", 6000), ("tail_M", 5000)); Join("endplate_" + s, ("elevator_" + s, 2500));
        }
        Join("tail_F", ("fuselage_R", 40000), ("root", 30000)); Join("tail_M", ("tail_F", 30000), ("fuselage_R", 20000)); Join("tail_R", ("tail_M", 25000), ("tail_F", 20000)); Join("tailrotor", ("tail_R", 30000), ("tail_M", 20000)); Join("fan", ("tailrotor", 20000));
        Join("tailfin", ("tailrotor", 8000), ("tail_R", 6000)); Join("fin_front", ("tailrotor", 8000), ("tail_R", 6000));
        // a section lets go when its health runs out; light ones a little before that. Heavy frames keep the donor's limit of zero.
        foreach (var p in parts) if (p.Key != "root") Set(p.Value, "structuralThreshold", p.Value.mass > 100 || p.Key.StartsWith("cockpit") ? 1f : p.Value.mass > 28 ? 5f : 15f);

        Lift("fuselage_liftNormal", parts["root"]); Lift(CA + "/canopyFrame_liftNormal", parts["canopyframe"]); Lift("tail_F/tail_F_liftNormal", parts["tail_F"]); Lift(FAN + "/tailRotor_liftNormal", parts["tailrotor"]); Lift(FIN + "/tailfin_liftnormal", parts["tailfin"]);
        foreach (var s in new[] { "L", "R" }) { var n = Lift($"weaponbay_{s}/wing_{s}/wing_{s}_liftNormal", parts["wing_" + s]); n.rotation = Quaternion.Euler(-2, 0, 0); }

        Crew(ac, CR, CF); Doors(CA); Turret(TM); Sight(NO); Engines(); Rotor(HUB); Tail(FAN, FIN); Stores(CR); Skids(FAN); Lights(CF, FIN); Loose(ac);
        Prune(); Lod(); Balance(def); CheckShells(); Leftovers();
    }

    static void Section(string donorPath, string parent, string piece, float mass, float wing, float drag, Func<Vector3, bool> shellPart, string[] shellFrom, float inset, string at)
    {
        // a section whose drawing sits on a moving child: stand it at that piece's pivot without drawing on itself
        var t = Keep(D(donorPath)); Place(t, parent == "root" ? root.transform : parts[parent].transform, pieces[at].pivot);
        foreach (var r in t.GetComponents<MeshRenderer>()) Object.DestroyImmediate(r); foreach (var f in t.GetComponents<MeshFilter>()) Object.DestroyImmediate(f);
        t.GetComponent<MeshCollider>().sharedMesh = Shell(t.name, shellFrom.SelectMany(s => Points(s, shellPart)), pieces[at].pivot, inset); t.GetComponent<MeshCollider>().convex = true;
        var p = t.GetComponent<AeroPart>(); Set(p, "mass", mass, "wingArea", wing, "dragArea", drag, "damageMaterial.renderers", new Object[0], "disintegrateObjects", new Object[0]); parts[t.name] = p;
    }
    // one more surface that takes the helicopter's paint scheme and shows its damage
    static void Painted(string part, Renderer r) { var list = new SerializedObject(parts[part]); var worn = Find(list, "damageMaterial.renderers"); worn.arraySize++; worn.GetArrayElementAtIndex(worn.arraySize - 1).objectReferenceValue = r; list.ApplyModifiedPropertiesWithoutUndo(); }
    static void Wears(string part, params Renderer[] shown) => Set(parts[part], "damageMaterial.renderers", shown);

    static void Crew(Aircraft ac, string CR, string CF)
    {
        var cab = parts["cockpit_R"].transform; Keep(D(CR + "/pilot"), true); Keep(D(CF + "/gunner"), true);
        foreach (var seat in new[] { CR + "/pilot/EjectionSeat", CF + "/gunner/EjectionSeat" }) { var s = D(seat); foreach (var t in s.GetComponentsInChildren<Transform>(true)) keep.Remove(t); }
        var pilot = Place(D(CR + "/pilot"), cab, V(.35f, -.20f, 1.62f)); var gunner = Place(D(CF + "/gunner"), cab, V(.22f, -.19f, 1.04f), Quaternion.Euler(0, -90, 0));
        Set(pilot.GetComponent<Pilot>(), "ejectionSeat", false, "exitDirection", 1); Set(gunner.GetComponent<Pilot>(), "ejectionSeat", false, "unitPart", parts["cockpit_R"], "exitDirection", 1);
        foreach (var r in new[] { pilot, gunner }.SelectMany(t => t.GetComponentsInChildren<Renderer>(true)).Where(r => r is SkinnedMeshRenderer)) near.Add(r);

        // instruments: the stock tactical screen and warning lights on this panel
        var dash = Place(Keep(D(CR + "/cockpit_R_interior")), cab, cab.position); foreach (var c in dash.GetComponents<MeshRenderer>()) Object.DestroyImmediate(c); foreach (var c in dash.GetComponents<MeshFilter>()) Object.DestroyImmediate(c);
        var screen = Keep(D(CR + "/cockpit_R_interior/tacScreen")); Place(screen, dash, pieces["displays"].pivot); screen.localScale = Vector3.one; screen.GetComponent<MeshFilter>().sharedMesh = pieces["displays"].mesh; Set(cab.GetComponent<Cockpit>(), "tacScreenUIPrefab", ScreenPages(cab.GetComponent<Cockpit>())); near.Add(screen.GetComponent<MeshRenderer>()); cockpitOnly.Add(screen.GetComponent<MeshRenderer>());
        int i = 0; foreach (var n in new[] { "warningLightMissile", "warningLightTerrain" }) { var w = Keep(D(CR + "/cockpit_R_interior/" + n)); Place(w, dash, V(.08f + .06f * i++, .285f, 2.37f)); w.localScale = V(.045f, .022f, 1); w.GetComponent<MeshFilter>().sharedMesh = pieces["quad"].mesh; near.Add(w.GetComponent<MeshRenderer>()); }
        Place(Keep(D(CR + "/cockpit_R_interior/TacScreenAudioSource")), dash, V(.2f, .16f, 2.4f));
        foreach (var (n, piece) in new[] { ("joystick", "cyclic"), ("collective", "collective") }) { var t = Place(Keep(D(n)), root.transform, pieces[piece].pivot); near.Add(Draw(t, piece + "_in")); }
        Set(cab.GetComponent<Cockpit>(), "joysticks[0].range", 8f, "throttles[0].range", -42f);
        Cabin(cab);
    }
    // Warning strip, compass, lit switches, desk lamp. The plugin finds them by name (CockpitLife): what hangs here in the dark material it lights when there is reason to.
    static void Cabin(Transform cab)
    {
        var sheet = Picture("BT_Lamps.png", true, false, false, 1024); Material Glow(string name, float bright) => Copy(name, "slimelight_on", "_EmissionMap", sheet, "_EmissionColor", new Color(bright, bright, bright, 1));
        var lit = Glow("BT_LampsLit", 1.7f); var dark = Glow("BT_LampsDark", .035f); var card = Glow("BT_LampsCard", .30f);
        foreach (var q in new[] { "cabinfit", "pedal_L", "pedal_R", "headset" }) Inner(q, cab, q); Inner("cabin", cab); Inner("noseframe", parts["cockpit_F"].transform); Inner("roof", parts["canopyframe"].transform); Legends(cab, parts["canopyframe"].transform); cockpitOnly.Add(Hang("panellamps", cab, "panellamps", null, false, lit)); cockpitOnly.Add(Hang("rooflamps", parts["canopyframe"].transform, "rooflamps", null, false, lit)); /* the overhead panel is part of the roof */ cockpitOnly.Add(Hang("compasscard", cab, "compasscard", null, false, card));
        for (int i = 1; i <= 14; i++) cockpitOnly.Add(Hang("caption" + i, cab, "caption" + i, null, false, dark));
        cockpitOnly.Add(Hang("clockcase", cab, "clockcase", null, false)); cockpitOnly.Add(Hang("eyepic", cab, "eyepic", null, false, dark)); cockpitOnly.Add(Hang("eyemarks", cab, "eyemarks", null, false, lit)); /* the missile camera's picture (MissileEye in the plugin) */ for (int i = 1; i <= 12; i++) cockpitOnly.Add(Hang("clock" + i, cab, "clock" + i, null, false, dark));
        var l = Child("desklight", cab, V(-.325f, .07f, 2.03f), Quaternion.LookRotation(V(.42f, -1f, -.1f))).gameObject.AddComponent<Light>(); l.type = LightType.Spot; l.range = 1.3f; l.spotAngle = 95f; l.innerSpotAngle = 40f; l.intensity = .22f; l.color = new Color(1f, .80f, .55f); l.shadows = LightShadows.None; l.enabled = false;
        var d = Child("domelight", parts["canopyframe"].transform, V(0f, .70f, 1.30f)).gameObject.AddComponent<Light>(); d.type = LightType.Point; d.range = 1.9f; d.intensity = .35f; d.color = new Color(1f, .22f, .14f); d.shadows = LightShadows.None; d.enabled = false;
    }

    static void Doors(string CA)
    {
        var frame = parts["canopyframe"].transform; var canopy = frame.GetComponent<Canopy>(); var glass = new List<Renderer>(); var worn = new List<Renderer>(); var so = new SerializedObject(parts["canopyframe"]); var a = Find(so, "damageMaterial.renderers"); for (int k = 0; k < a.arraySize; k++) worn.Add((Renderer)a.GetArrayElementAtIndex(k).objectReferenceValue);
        void Pane(string name, Transform parent, string piece) { outsideOnly.Add(Hang(name + "_out", parent, piece)); var r = Hang(name + "_in", parent, piece, null, false, glassIn); r.GetComponent<MeshFilter>().sharedMesh = Clear(pieces[piece].mesh, pieces[piece].pivot); r.gameObject.layer = 3; /* "Cockpit": on the shared layer the outside camera drew it as well and cut it off in a straight line */ r.enabled = false; cockpitOnly.Add(r); glass.Add(r); }
        var hinges = new List<Transform>();
        foreach (var (s, donorName) in new[] { ("L", "front"), ("R", "rear") })
        {
            var h = pieces["door_" + s].pivot; var a1 = Place(Keep(D($"{CA}/canopyframe_{donorName}hingea")), frame, h, Quaternion.Euler(0, 0, 90)); a1.name = "doorhinge_" + s + "a"; var b1 = Keep(D($"{CA}/canopyframe_{donorName}hingea/canopyframe_{donorName}hingeb")); b1.name = "doorhinge_" + s; b1.SetParent(a1, false); b1.localPosition = Vector3.zero; b1.localRotation = Quaternion.identity; b1.localScale = Vector3.one; hinges.Add(b1);
            worn.Add(Hang("door_" + s, b1, "door_" + s)); Inner("handle_" + s, b1, "handle_" + s); Inner("door_" + s, b1, "door_" + s + "_in"); Pane("doorglass_" + s, b1, "doorglass_" + s);
        }
        Pane("windshield", parts["cockpit_F"].transform, "noseglass");
        Set(parts["canopyframe"], "damageMaterial.renderers", worn.ToArray());
        Set(canopy, "ejectionTransform", frame, "mass", 40f, "canopyHinges[0].transform", hinges[0], "canopyHinges[0].hingeAngle", 62f, "canopyHinges[1].transform", hinges[1], "canopyHinges[1].hingeAngle", -62f, "glassRenderers", glass.ToArray());
    }

    // Every inner pane takes our whole window picture, seal to seal.
    // One clean flat sheet for each window, facing the crew: no thickness, no outline of the blister on the outside.
    static Mesh Clear(Mesh m, Vector3 pivot)
    {
        var P = m.vertices; var T = m.triangles; var b = m.bounds; int u = b.size.x < b.size.z ? 2 : 0, v = b.size.y < .2f ? 2 - u : 1; var eye = V(0, .30f, 1.6f) - pivot;
        // which triangles hang together
        var up = new Dictionary<Vector3Int, Vector3Int>(); Vector3Int K(Vector3 p) => Vector3Int.RoundToInt(p * 1000f); Vector3Int Top(Vector3Int k) { while (up.TryGetValue(k, out var q) && q != k) k = q; return k; }
        for (int i = 0; i < T.Length; i += 3) for (int k = 1; k < 3; k++) { var x = Top(K(P[T[i]])); var y = Top(K(P[T[i + k]])); if (x != y) up[y] = x; }
        var sheets = new List<(Vector3Int top, Vector3 n, float area, HashSet<Vector3> pts)>();
        for (int i = 0; i < T.Length; i += 3)
        {
            Vector3 p0 = P[T[i]], p1 = P[T[i + 1]], p2 = P[T[i + 2]], n = Vector3.Cross(p1 - p0, p2 - p0); float area = n.magnitude / 2; if (area < 1e-7f) continue; n = n.normalized; if (Vector3.Dot(n, eye - p0) <= 0) continue; var top = Top(K(p0));
            int at = sheets.FindIndex(q => q.top == top && Vector3.Dot(q.n.normalized, n) > .97f); if (at < 0) { sheets.Add((top, n * area, area, new HashSet<Vector3> { p0, p1, p2 })); continue; } var s = sheets[at]; s.pts.Add(p0); s.pts.Add(p1); s.pts.Add(p2); sheets[at] = (top, s.n + n * area, s.area + area, s.pts);
        }
        var op = new List<Vector3>(); var on = new List<Vector3>(); var ot = new List<int>();
        foreach (var s in sheets.Where(q => q.area > .02f))
        {
            var n = s.n.normalized; var ex = Vector3.Cross(n, Mathf.Abs(n.y) < .9f ? Vector3.up : Vector3.forward).normalized; var ey = Vector3.Cross(n, ex); // ex, ey, n: turning from ex to ey is the way round n
            var flat = s.pts.Select(p => (p, x: Vector3.Dot(p, ex), y: Vector3.Dot(p, ey))).OrderBy(q => q.x).ThenBy(q => q.y).ToList(); var rim = new List<(Vector3 p, float x, float y)>();
            for (int pass = 0; pass < 2; pass++) { int from = rim.Count; foreach (var q in flat) { while (rim.Count >= from + 2) { var a = rim[rim.Count - 2]; var c = rim[rim.Count - 1]; if ((c.x - a.x) * (q.y - a.y) - (c.y - a.y) * (q.x - a.x) > 1e-6f) break; rim.RemoveAt(rim.Count - 1); } rim.Add(q); } rim.RemoveAt(rim.Count - 1); flat.Reverse(); }
            int o0 = op.Count; foreach (var q in rim) { op.Add(q.p); on.Add(n); } var t0 = new List<int>(); for (int k = 1; k + 1 < rim.Count; k++) { t0.Add(o0); t0.Add(o0 + k); t0.Add(o0 + k + 1); }
            if (Vector3.Dot(Vector3.Cross(op[o0 + 1] - op[o0], op[o0 + 2] - op[o0]), n) < 0) t0.Reverse(); ot.AddRange(t0);
        }
        var o = new Mesh { name = m.name + "_inner" }; o.SetVertices(op); o.SetNormals(on); o.SetTriangles(ot, 0);
        o.uv = op.Select(p => new Vector2(Mathf.Lerp(.01f, .99f, Mathf.InverseLerp(b.min[u], b.max[u], p[u])), Mathf.Lerp(.01f, .99f, Mathf.InverseLerp(b.min[v], b.max[v], p[v])))).ToArray(); o.RecalculateTangents(); o.RecalculateBounds(); Debug.Log($"inner pane {o.name}: {sheets.Count(q => q.area > .02f)} sheets, {ot.Count / 3} triangles from {T.Length / 3}");
        AssetDatabase.AddObjectToAsset(o, Art + "/Meshes.asset"); return o;
    }

    static void Turret(string TM)
    {
        var mount = parts["turretMount"].transform; var post = pieces["turretdrum"].pivot; var tur = Place(Keep(D(TM + "/turret")), mount, post); var r = Draw(tur, "turretdrum"); near.Add(r); Hang("turretpost", tur, "turretpost"); far.Add(Draw(Child("turret_far", tur, post), "turretdrum_far"));
        var axis = pieces["gun"].pivot; var gun = Place(Keep(D(TM + "/turret/gun")), tur, axis); var barrel = Place(Keep(D(TM + "/turret/gun/barrel")), gun, axis); near.Add(Draw(barrel, "gun")); far.Add(Draw(Child("barrel_far", barrel, axis), "gun_far"));
        Place(Keep(D(TM + "/turret/gun/muzzle"), true), gun, V(axis.x, axis.y, 4.62f));
        foreach (var n in new[] { "firingConePositive", "firingConeNegative" }) { var t = Keep(D(TM + "/" + n)); var q = t.rotation; Place(t, mount, post, q); }
        Wears("turretMount", r); GunBreak(gun, barrel);
        Set(tur.GetComponent<Turret>(), "criticalParts", new Object[] { parts["turretMount"], parts["gunbarrels"] }); Set(tur.GetComponent<Turret>(), "minElevation", -50f, "maxElevation", 8f, "traverseRate", 60f, "elevationRate", 45f, "traverseRange", 88f /* beyond about 100 degrees the barrels would pass through the nose; under 90 it can always swing back the other way */);
        Set(gun.GetComponentInChildren<Gun>(true), "recoilImpulse", 250f, "magazineCapacity", 400, "fireStart", Sound("BT_gun_start"), "fireSustained", Sound("BT_gun_loop"), "fireEnd", Sound("BT_gun_end"));
        Brass(gun.GetComponentInChildren<Gun>(true), tur, post + V(-.17f, .02f, .02f), V(-1, -.35f, -.15f), "case30");
    }

    // The gun turns with the turret, so it cannot be a jointed section itself. Its section stands in for it: when that breaks off, the turret's gun is hidden and the same gun appears on the falling section.
    static void GunBreak(Transform gun, Transform barrel)
    {
        var o = new GameObject("BT_LooseGun"); foreach (var (n, piece) in new[] { ("gun", "gun") }) { o.AddComponent<MeshFilter>().sharedMesh = pieces[piece].mesh; o.AddComponent<MeshRenderer>().sharedMaterials = pieces[piece].slots.Select(For).ToArray(); }
        // the game removes a spawned part effect once its particles are gone, so one unseen, long-lived particle keeps the gun lying there
        var dot = new GameObject("lifetime"); dot.transform.SetParent(o.transform, false); var ps = dot.AddComponent<ParticleSystem>(); var main = ps.main; main.duration = 1; main.loop = false; main.startLifetime = 120; main.startSpeed = 0; main.maxParticles = 1; var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0, 1) }); var sh = ps.shape; sh.enabled = false; dot.GetComponent<ParticleSystemRenderer>().enabled = false;
        var dp = o.AddComponent<DamageParticles>(); Set(dp, "systemBehaviours", new Object[0]); var so = new SerializedObject(dp); var a = Find(so, "systemBehaviours"); a.arraySize = 1; a.GetArrayElementAtIndex(0).FindPropertyRelative("system").objectReferenceValue = ps; a.GetArrayElementAtIndex(0).FindPropertyRelative("globalSim").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo();
        var prefab = PrefabUtility.SaveAsPrefabAsset(o, Art + "/BT_LooseGun.prefab"); Object.DestroyImmediate(o); Check(prefab, "loose gun prefab");
        Set(parts["gunbarrels"], "integrityThreshold", 15f, "disintegrationEffects", new Object[] { prefab }, "disintegrateObjects", new Object[] { barrel.gameObject, barrel.Find("barrel_far").gameObject });
    }

    static void Sight(string NO)
    {
        var nose = parts["nose"].transform; var look = Keep(D(NO + "/targetCamForward")); Place(look, nose, V(0, .38f, 3.62f)); foreach (var c in look.GetComponents<MeshRenderer>()) Object.DestroyImmediate(c); foreach (var c in look.GetComponents<MeshFilter>()) Object.DestroyImmediate(c);
        Place(Keep(D(NO + "/landingCam")), nose, V(0, -.95f, -.9f), Quaternion.Euler(10, 0, 0)); Place(Keep(D(NO + "/targetCamRear")), nose, V(0, .2f, -7.2f), Quaternion.Euler(0, 180, 0));
    }

    static void Engines()
    {
        // one turboshaft in each nacelle, each its own section: either can be lost while the other keeps the rotor turning
        foreach (var s in new[] { "L", "R" })
        {
            float k = s == "L" ? -1 : 1; var body = parts["engine_" + s]; var e = body.transform; var outlet = V(k * .765f, 1.075f, -2.02f);
            var haze = Keep(D($"engine_{s}/exhaust_{s}/HeatBlur_{s}"), true); Place(haze, e, outlet, Quaternion.LookRotation(V(k * .38f, .05f, -1))); near.Add(haze.GetComponent<ParticleSystemRenderer>());
            var ir = Place(Keep(D($"engine_{s}/exhaust_{s}/IRSource_exhaust{s}")), e, outlet, Quaternion.LookRotation(V(k * .38f, .05f, -1))); var fail = Place(Keep(D($"engine_{s}/engineFailEffect_{s}")), e, V(k * .66f, 1.20f, -.70f), Quaternion.LookRotation(V(0, .5f, -.9f)));
            Set(e.GetComponent<TurbineEngine>(), "maxPower", 720000f, "maxFuelConsumption", .038f, "criticalParts", new Object[] { body }, "IRSourceTransform", ir, "failureTransform", fail, "heatHazeParticles", new Object[] { haze.GetComponent<ParticleSystem>() });
            Set(parts["weaponbay_" + s].GetComponent<FuelTank>(), "fuelCapacity", 110f, "fuelMass", 110f);
            // the cover over the engine opens when parked and the compressor turns with the engine (plugin, class EngineBay)
            var cowl = Hang("cowl_" + s, parts["weaponbay_" + s].transform, "cowl_" + s); Painted("weaponbay_" + s, cowl);
            foreach (int i in new[] { 1, 2 }) Painted("sponson_" + s, Hang($"baydoor{i}_" + s, parts["sponson_" + s].transform, $"baydoor{i}_" + s));
            Painted("tail_F", Hang("equipdoor_" + s, parts["tail_F"].transform, "equipdoor_" + s)); Painted("tail_F", Hang("batdoor_" + s, parts["tail_F"].transform, "batdoor_" + s)); Painted("fuselage_R", Hang("oxydoor_" + s, parts["fuselage_R"].transform, "oxydoor_" + s)); if (s == "L") { Painted("spine", Hang("gearlid", parts["spine"].transform, "gearlid")); Painted("tail_M", Hang("shaftlid", parts["tail_M"].transform, "shaftlid")); }
            Hang("compressor_" + s, e, "compressor_" + s, null, false); for (int i = 1; i <= 5; i++) Hang($"exhaustvane_{s}{i}", e, $"exhaustvane_{s}{i}", null, false);
            // microphones that swing out in whisper mode (plugin, class Ears)
            for (int i = 0; i < 2; i++) { var t = Kid(parts["shoulder_" + s].transform, $"floatbag_{s}{i + 1}", Vector3.zero); t.position = root.transform.TransformPoint(V(k * 1.24f, -1.24f, i == 0 ? -.60f : 1.36f)); t.rotation = root.transform.rotation; keep.Add(t); Draw(t, "floatbag"); t.GetComponent<MeshRenderer>().enabled = false; } if (s == "L") { var can = Kid(root.transform, "rescuechute", V(0, 1.28f, -.55f)); keep.Add(can); Draw(can, "rescuechute"); can.gameObject.SetActive(false); var cart = Kid(root.transform, "groundcart", Vector3.zero); keep.Add(cart); Draw(cart, "groundcart"); foreach (var (wx, wz) in new[] { (-1f, -1f), (-1f, 1f), (1f, -1f), (1f, 1f) }) { var w = Kid(cart, "wheel", V(wx * .315f, .150f, wz * .42f)); w.localRotation = Quaternion.Euler(0, wx > 0 ? 0 : 180, 0); keep.Add(w); Draw(w, "groundwheel"); } var plug = Kid(cart, "plug", Vector3.zero); keep.Add(plug); Draw(plug, "groundplug"); var cord = Kid(cart, "cord", Vector3.zero); keep.Add(cord); cord.gameObject.AddComponent<MeshFilter>(); cord.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Copy("BT_Cord", "attackHelo1_rotor", "_BaseMap", Flat("BT_CordInk", new Color32(22, 22, 24, 255), true), "_MetallicGlossMap", Flat("BT_CordGloss", new Color32(0, 0, 0, 90), false), "_Smoothness", 1f); cart.gameObject.SetActive(false); var bang = Kid(parts["root"].transform, "chutesound", V(0, 1.3f, -.5f)).gameObject.AddComponent<AudioSource>(); keep.Add(bang.transform); bang.clip = Sound("BT_chute"); bang.playOnAwake = false; bang.spatialBlend = 1; bang.volume = 1; bang.minDistance = 12; bang.maxDistance = 900; bang.dopplerLevel = 0; bang.priority = 60; var gas = Kid(parts["root"].transform, "baghiss", V(0, -1f, 0)).gameObject.AddComponent<AudioSource>(); keep.Add(gas.transform); gas.clip = Sound("BT_bags"); gas.playOnAwake = false; gas.spatialBlend = 1; gas.volume = .9f; gas.minDistance = 8; gas.maxDistance = 400; gas.dopplerLevel = 0; gas.priority = 90; } var arm = Hang("ear_arm_" + s, parts["sponson_" + s].transform, "ear_arm_" + s, null, false); Hang("ear_mic_" + s, arm.transform, "ear_mic_" + s, null, false);
        }
        Set(root.GetComponent<FuelTank>(), "fuelCapacity", 200f, "fuelMass", 200f);
    }

    static void Rotor(string HUB)
    {
        const float hinge = .30f, seg = .99f; var hub = parts["rotorhub"].transform; var spin = Place(Keep(D(HUB + "/rotorhub_visible")), hub, pieces["hub"].pivot); var r = Draw(spin, "hub"); near.Add(r); Wears("rotorhub", r); far.Add(Draw(Child("hub_far", spin, pieces["hub"].pivot), "hub_far"));
        // the stock head has three blades: the fourth is a copy of the first, made before anything is moved
        const int blades = 4; const float share = 3f / blades; { string from = HUB + "/rotorhub_visible/hinge1", to = HUB + "/rotorhub_visible/hinge4"; var src = D(from); var copy = Object.Instantiate(src.gameObject, src.parent).transform; copy.name = "hinge4"; copy.Find("blade1").name = "blade4"; foreach (var t in copy.GetComponentsInChildren<Transform>(true)) { var n = AnimationUtility.CalculateTransformPath(t, copy); donor[n == "" ? to : to + "/" + n] = t; } }
        var rotors = new List<Object>();
        for (int i = 1; i <= blades; i++)
        {
            string at = $"{HUB}/rotorhub_visible/hinge{i}"; var q = Quaternion.Euler(0, 360f / blades * (i - 1), 0); var h = Place(Keep(D(at)), spin, spin.position + q * V(0, 0, hinge), q); var b = Keep(D(at + "/blade" + i)); b.SetParent(h, false); b.localPosition = Vector3.zero; b.localRotation = Quaternion.identity; b.localScale = Vector3.one;
            var box = b.GetComponent<BoxCollider>(); if (box) { box.center = V(0, 0, 2.5f); box.size = V(.17f, .03f, 4.9f); }
            var tip = Keep(D(at + $"/blade{i}/rotorTip")); tip.SetParent(b, false); tip.localScale = Vector3.one; tip.localPosition = V(0, 0, 4.95f); tip.localRotation = Quaternion.Euler(0, 90, 0);
            var so = new SerializedObject(b.GetComponent<SwashRotor>()); var up = b; string chain = at + "/blade" + i;
            for (int s = 1; s <= 5; s++)
            {
                chain += "/segment" + s; var t = Keep(D(chain)); t.SetParent(up, false); t.localPosition = s == 1 ? Vector3.zero : V(0, 0, seg); t.localRotation = Quaternion.identity; t.localScale = Vector3.one; near.Add(Draw(t, "blade" + s)); up = t; var e = "segments[" + (s - 1) + "].";
                foreach (var (field, value) in new (string, Object)[] { ("transform", t), ("meshFilter", t.GetComponent<MeshFilter>()), ("meshRenderer", t.GetComponent<MeshRenderer>()), ("slowMaterial", trim), ("fastMaterial", blur), ("slowMesh", pieces["blade" + s].mesh), ("fastMesh", pieces["blur" + s].mesh) }) Put(Find(so, e + field), value);
            }
            Check(Find(so, "segments").arraySize == 5, "blade segments"); so.ApplyModifiedPropertiesWithoutUndo(); rotors.Add(b.GetComponent<SwashRotor>());
        }
        var up2 = Keep(D(HUB + "/thrustDirection")); Place(up2, hub, hub.position, Quaternion.LookRotation(Vector3.up, Vector3.back));
        Set(hub.GetComponent<RotorShaft>(), "rotors", rotors.ToArray(), "bladeLength", 4.95f, "bladeMass", 25f * share, "flapSpringUp", 12200f * share, "flapSpringDown", 12200f * share, "flapDamp", 3600f * share, "cyclicTravel", 7.4f, "liftNumber", .040f * share, "stallAngle", 13f, "dragBase", .0008f * share, "dragExponent", .40f * share, "washout", 8f, "hubRadius", hinge, "torqueLimit", 31000f, "shaftFriction", 800f, "nominalPower", 1080000f, "nominalRPM", 378f, "pitch", .95f);
        var wash = Keep(D("downwash"), true); wash.position = V(0, -2f, 0); Set(wash.GetComponent<Downwash>(), "downwashSources[0].maxThrust", 34000f);
    }

    static void Tail(string FAN, string FIN)
    {
        var box = parts["tailrotor"].transform; var c = pieces["fan"].pivot; var blades = Place(Keep(D(FAN + "/tailRotorBlades")), parts["fan"].transform, c, Quaternion.LookRotation(Vector3.right)); var r = blades.GetComponent<MeshRenderer>(); r.sharedMaterials = new[] { trim }; var turned = Turned(pieces["fan"].mesh, Quaternion.Inverse(blades.rotation)); blades.GetComponent<MeshFilter>().sharedMesh = turned; near.Add(r);
        var push = Place(Keep(D(FAN + "/tailRotorThrustVector")), box, c, Quaternion.LookRotation(Vector3.left));
        Set(box.GetComponent<DuctedFan>(), "criticalParts", new Object[] { parts["tailrotor"], parts["fan"] }, "yawCoef", 4200f, "gearing", 7.41f, "nominalPower", 290000f, "area", 2.5f, "slowMesh", turned, "fastMesh", pieces["fanblur"].mesh, "slowMaterial", trim, "fastMaterial", fanBlur, "thrustVector", push, "rotator", blades);
        // the shrouded fan's whine: the game has the hook (DuctedFan.fanSource), the stock open tail rotor leaves it empty
        var voice = Child("fanvoice", parts["fan"].transform, box.position).gameObject.AddComponent<AudioSource>(); EditorUtility.CopySerialized(parts["rotorhub"].GetComponent<AudioSource>(), voice); voice.clip = Whine(); voice.loop = true; voice.playOnAwake = true; voice.volume = 0; voice.maxDistance = 900; voice.spatialBlend = 1;
        Set(box.GetComponent<DuctedFan>(), "fanSource", voice, "exteriorSound", voice.clip, "interiorSound", voice.clip, "unthrottledVolume", .16f, "throttledVolume", .30f, "pitch", 1f);
        // the autopilot's hover settings are for a heavier helicopter; with those this one rocks 30 degrees each way in a descent with the collective nearly down
        Set(root.GetComponentInChildren<AutopilotHelo>(true), "hoverController.pitchHoverPID.PID", V(.025f, .001f, .5f), "hoverController.rollHoverPID.PID", V(.035f, .0007f, .25f));
        Set(parts["cockpit_R"].GetComponent<HeloControlsFilter>(), "tailRotorDist", 5.4f, "autoHover.attitudePIDFactors.PID", V(.25f, .001f, .3f) /* stock .1 let it rock side to side for good after a push */, "heloFlyByWire.maxAngularVel", V(1.05f, 1.3f, 1.75f), "heloFlyByWire.gLimit", 3.5f);
        foreach (var s in new[] { "L", "R" })
        {
            var e = parts["elevator_" + s].transform; var p = pieces["stab_" + s].pivot; string at = FIN + "/elevator_" + s; var show = Place(Keep(D($"{at}/elevator_{s}_visible")), e, p); var m = Draw(show, "stab_" + s); near.Add(m); far.Add(Draw(Child("stab_far", show, p), "stab_" + s + "_far")); Wears("elevator_" + s, m);
            var tip = parts["endplate_" + s].transform; var t1 = Hang("endplate_" + s + "_near", tip, "endplate_" + s); var rud = Hang("rudder_" + s, tip, "rudder_" + s, null, false); Wears("endplate_" + s, t1, rud);
            var n = Keep(D($"{at}/elevator_{s}_visible/elevator_{s}_liftNormal")); Place(n, show, p); Set(e.GetComponent<ControlSurface>(), "pitchRange", -10f, "rollRange", 0f);
        }
    }
    static Mesh Turned(Mesh m, Quaternion q) { var o = Object.Instantiate(m); o.name = m.name + "_axis"; o.vertices = m.vertices.Select(v => q * v).ToArray(); o.normals = m.normals.Select(v => q * v).ToArray(); o.RecalculateBounds(); o.RecalculateTangents(); AssetDatabase.AddObjectToAsset(o, Art + "/Meshes.asset"); return o; }

    // same numbers as Parts.cs in the mesh tool
    const float BellyY = -.828f, BellyZ = .42f; // the black tray under the cabin
    const float WingY = -.15f, InnerX = 1.35f, OuterX = 1.86f, TipX = 2.11f, HangY = -.30f, MidX = 1.605f, MidY = -.36f, SkidX = 1.12f, SkidY = -1.34f, FrontZ = 1.25f, RearZ = -.65f, FloatX = 1.10f, FloatY = -1.00f, FloatZ = .60f;
    static readonly string[] under = { "RocketPod1_single", "hvr", "hornet", "gp40", "AGM1_double_compact", "AGM_scanner1_double_compact", "IRMS1_double", "Rocket2_4Pod", "AAM1_single", "searchlight", "star", "mines", "drifter", "sentry", "smoke", "snare", "hotnet", "boost", "speaker", "skipper", "decoy", "service", "cannon", "tether", "torch", "zipper", "monarch", "dazzler", "blackout", "marlin", "lance", "a1", "a2", "a3", "a4", "a5", "a6", "a7", "a8", "a9", "a10", "a11", "a12", "a13", "a14", "a15", "a16", "a17", "a18", "a19", "a20", "a21", "a22", "a23", "a24", "a25", "a26", "a27", "a29", "a30" }, tips = { "IRMS1_single", "AAM3_single", "AAM1_single" };

    // What holds it up on water with pontoons on: the hovercraft's own air cushion, switched off here and switched on by the small plugin when the mount is fitted.
    // (The game's part buoyancy cannot do it: it caps the lift of a wet section by how fast that section moves, so anything at rest sinks.)
    // Reach is a little less than the distance down to the bottom of the floats, so it feels water but not the ground under parked skids.
    static void Cushion(Aircraft ac)
    {
        // Four of them, one per end of each float, so it rights itself; losing one side's skid makes it list.
        const float top = -.665f, reach = .375f; var unit = ac.transform; Physics.SyncTransforms();
        foreach (var s in new[] { "L", "R" })
        {
            var crit = new[] { parts["shoulder_" + s], parts["root"] }; var off = (unit.InverseTransformPoint(crit[0].transform.position) + unit.InverseTransformPoint(crit[1].transform.position)) / 2; off.y = 0; // the push lands this far from the measuring point
            foreach (var (e, z) in new[] { ("front", .85f), ("rear", -.85f) })
            {
                var push = V(s == "L" ? -.93f : .93f, top, z); var t = Child($"pontoon_lift_{s}_{e}", parts["root"].transform, push - unit.TransformVector(off)); var c = t.gameObject.AddComponent<AirCushion>();
                Set(c, "attachedUnit", ac, "spring", 41000f, "damp", 4000f, "aligningStrength", .25f, "maxHeight", reach, "sinkRate", 3000f, "dragForward", 11f, "dragLateral", 65f, "steerAxisDamping", .15f, "conditionMin", .4f, "castTransform", t, "criticalParts", crit.Cast<Object>().ToArray()); c.enabled = false;
                foreach (var h in Physics.RaycastAll(t.position, Vector3.down, reach)) Say($"CUSHION BLOCKED by {h.collider.name} at {h.distance:f2}"); Say($"cushion {s} {e} feels at {t.position}, pushes at {push}");
            }
        }
    }

    static void Stores(string CR)
    {
        var wm = parts["cockpit_R"].GetComponent<WeaponManager>(); var so = new SerializedObject(wm); var sets = Find(so, "hardpointSets"); Check(sets.arraySize == 5, "hardpoint sets changed"); sets.arraySize = 11;
        void Fill(int i, string name, string[] options, params (string at, UnitPart part, Vector3 where, Quaternion turn, int index, Renderer shown)[] points)
        {
            var e = sets.GetArrayElementAtIndex(i); e.FindPropertyRelative("name").stringValue = name; e.FindPropertyRelative("SymmetryWithPrev").boolValue = false; e.FindPropertyRelative("SymmetryName").stringValue = ""; e.FindPropertyRelative("precludingHardpointSets").arraySize = 0;
            var o = e.FindPropertyRelative("weaponOptions"); o.arraySize = options.Length + 1; o.GetArrayElementAtIndex(0).objectReferenceValue = null; for (int k = 0; k < options.Length; k++) o.GetArrayElementAtIndex(k + 1).objectReferenceValue = Mount(options[k]);
            var hp = e.FindPropertyRelative("hardpoints"); hp.arraySize = points.Length;
            for (int k = 0; k < points.Length; k++)
            {
                var (at, part, where, turn, index, shown) = points[k]; var h = hp.GetArrayElementAtIndex(k); h.FindPropertyRelative("transform").objectReferenceValue = Child(at, part.transform, where, turn); h.FindPropertyRelative("part").objectReferenceValue = part; h.FindPropertyRelative("HardpointIndex").intValue = index; h.FindPropertyRelative("doorOpenDuration").floatValue = 0;
                foreach (var list in new[] { "bayDoors", "BuiltInWeapons", "BuiltInTurrets" }) h.FindPropertyRelative(list).arraySize = 0; foreach (var f in new[] { "Pylon", "Plug", "editorCameraPoint" }) h.FindPropertyRelative(f).objectReferenceValue = null;
                var py = h.FindPropertyRelative("pylonOptions"); py.arraySize = shown ? 1 : 0; if (shown) { var q = py.GetArrayElementAtIndex(0); q.FindPropertyRelative("cargo").boolValue = false; q.FindPropertyRelative("mount").objectReferenceValue = null; q.FindPropertyRelative("renderer").objectReferenceValue = shown; }
            }
        }
        // Each station shows its own copy of the whole wing while something hangs on it (the game's own pylon switch), so the wing is there when any of the three is in use and gone when none is.
        var wing = new Dictionary<string, Renderer[]>(); var mid = new Dictionary<string, Renderer>();
        foreach (var s in new[] { "L", "R" }) { var w = parts["wing_" + s]; wing[s] = new[] { "in", "out", "tip" }.Select(n => { var r = Draw(Child($"wing_{s}_{n}", w.transform, w.transform.position), "pod_" + s); r.enabled = false; near.Add(r); far.Add(r); return (Renderer)r; }).ToArray(); 
            // the moving flap pieces: the plugin shows them together with the wing and turns them about their hinges
            var flaps = new[] { "flap1_", "flap2_" }.SelectMany(n => { var r = Hang(n + s, w.transform, n + s, null, false); var f = Draw(Child("flap_far", r.transform, pieces[n + s].pivot), n + s + "_far"); far.Add(f); r.enabled = f.enabled = false; return new Renderer[] { r, f }; }).ToArray();
            mid[s] = Draw(Child($"wing_{s}_mid", w.transform, w.transform.position), "strongwing_" + s); mid[s].enabled = false; near.Add(mid[s]); far.Add(mid[s]);
            Wears("wing_" + s, wing[s].Concat(flaps).Append(mid[s]).ToArray()); }
        Quaternion Out(string s) => Quaternion.Euler(0, 0, s == "L" ? -90 : 90); var flat = Quaternion.identity; var back = Quaternion.Euler(0, 180, 0);
        // Every place on the wings is a slot of its own. The right one is linked to the left one: while both carry the same the loadout screen shows them as one, with the game's own button to split them.
        int slot = 1; void Pair(string name, string[] options, float x, float y, int left, int right, int n, bool tip)
        {
            foreach (var s in new[] { "L", "R" })
            {
                Fill(slot, (s == "L" ? "Left " : "Right ") + name, options, (name.Split(' ')[0].ToLower().Replace("wingtip", "tip") + "_" + s, parts["wing_" + s], V(s == "L" ? -x : x, y, tip ? .30f : .35f), tip ? Out(s) : flat, s == "L" ? left : right, slot >= 9 ? mid[s] : wing[s][n]));
                var e = sets.GetArrayElementAtIndex(slot); e.FindPropertyRelative("SymmetryWithPrev").boolValue = s == "R"; e.FindPropertyRelative("SymmetryName").stringValue = char.ToUpper(name[0]) + name.Substring(1) + "s"; slot++;
            }
        }
        Pair("inner wing", under, InnerX, HangY, 4, 2, 0, false); Pair("outer wing", under, OuterX, HangY, 5, 1, 1, false); Pair("wingtip", tips, TipX, WingY, 6, 0, 2, true);
        Fill(7, "Floats", new[] { "pontoons" }, new[] { "L", "R" }.Select(s => ("pontoon_" + s, (UnitPart)parts["shoulder_" + s], V(s == "L" ? -FloatX : FloatX, FloatY, FloatZ), flat, -1, (Renderer)null)).ToArray()); parts["shoulder_L"].transform.Find("pontoon_L").localScale = new Vector3(-1, 1, 1); // the left float is the right one mirrored
        Fill(8, "Belly", new[] { "hoist", "belly127", "belly20", "belly40", "bellylaser", "a31" }, ("belly", parts["root"], V(0, BellyY, BellyZ), flat, -1, null));
        // The big rack in the middle comes last so that saved loadouts keep their places. What hangs there reaches over both neighbours, so they have to stay empty; the rest of its list is filled when the game starts (plugin/Fits.cs).
        slot = 9; Pair("middle wing", new[] { "trio22", "trio23", "trio24", "trio16", "trio26" }, MidX, MidY, 8, 7, 0, false); foreach (int i in new[] { 1, 2, 3, 4 }) { var p = Find(so, $"hardpointSets[{i}].precludingHardpointSets"); p.arraySize = 1; p.GetArrayElementAtIndex(0).intValue = i % 2 == 1 ? 9 : 10; }
        Find(so, "hardpointSets[0].weaponOptions[1]").objectReferenceValue = Mount("gun_30mmHE_750_turret"); var gunAt = Find(so, "hardpointSets[0].hardpoints"); Check(gunAt.arraySize == 1, "gun hardpoints"); gunAt.GetArrayElementAtIndex(0).FindPropertyRelative("part").objectReferenceValue = parts["gunbarrels"]; gunAt.GetArrayElementAtIndex(0).FindPropertyRelative("transform").objectReferenceValue = Child("nosestore", parts["nose"].transform, pieces["lasernose"].pivot); /* the gun itself is built in, only the laser nose stands here */
        var noseOptions = Find(so, "hardpointSets[0].weaponOptions"); noseOptions.arraySize = 3; noseOptions.GetArrayElementAtIndex(2).objectReferenceValue = Mount("lasernose");
        so.ApplyModifiedPropertiesWithoutUndo();
    }
    // everything fitted, for the review pictures
    static void Fit(GameObject o)
    {
        var so = new SerializedObject(o.GetComponentInChildren<WeaponManager>(true)); var sets = Find(so, "hardpointSets");
        foreach (var (set, mount) in new[] { (1, "RocketPod1_single"), (2, "RocketPod1_single"), (3, "AGM1_double_compact"), (4, "AGM1_double_compact"), (5, "IRMS1_single"), (6, "IRMS1_single"), (7, "BlueThunder_Pontoons"), (8, "BlueThunder_Hoist_mount") })
        {
            var hp = sets.GetArrayElementAtIndex(set).FindPropertyRelative("hardpoints"); var m = (WeaponMount)(set >= 7 ? AssetDatabase.LoadAssetAtPath<ScriptableObject>(Mod + "/" + mount + ".asset") : StockAsset<ScriptableObject>("MonoBehaviour/" + mount + "_PLACEHOLDER.asset"));
            for (int i = 0; i < hp.arraySize; i++) { var h = hp.GetArrayElementAtIndex(i); var g = (GameObject)Object.Instantiate((Object)m.prefab, (Transform)h.FindPropertyRelative("transform").objectReferenceValue); var py = h.FindPropertyRelative("pylonOptions"); for (int k = 0; k < py.arraySize; k++) ((Renderer)py.GetArrayElementAtIndex(k).FindPropertyRelative("renderer").objectReferenceValue).enabled = true; }
        }
    }
    static Object Mount(string name) => own.TryGetValue(name, out var mine) ? mine : StockAsset<ScriptableObject>("MonoBehaviour/" + name + "_PLACEHOLDER.asset");
    // Blueprinter cannot relink stock mounts inside a default loadout (its entries are structs in a list), so the default weapons are our own copies of the stock mounts.
    static readonly Dictionary<string, Object> own = new Dictionary<string, Object>();
    static void OwnMounts()
    {
        own.Clear();
        foreach (var (stock, key) in new[] { ("gun_30mmHE_750_turret", "BlueThunder_30mm"), ("RocketPod1_single", "BlueThunder_RocketPod"), ("AGM1_double_compact", "BlueThunder_AGM"), ("IRMS1_single", "BlueThunder_TipMissile") })
        {
            var m = Object.Instantiate(StockAsset<ScriptableObject>("MonoBehaviour/" + stock + "_PLACEHOLDER.asset")); m.name = key; AssetDatabase.CreateAsset(m, Mod + "/" + key + ".asset"); Set(m, "jsonKey", key); if (key == "BlueThunder_30mm") Set(m, "mass", 200f, "ammo", 400, "mountName", "30mm HE x400"); own[stock] = m; // half a kilo a round, and this is a light helicopter
        }
        // the pontoons: a mount with no weapon in it. What makes them float is in Cushion.
        var half = new GameObject("BlueThunder_Pontoon"); foreach (var n in new[] { "pontoon", "floatposts" }) Draw(Child(n, half.transform, Vector3.zero), n); var prefab = PrefabUtility.SaveAsPrefabAsset(half, Mod + "/BlueThunder_Pontoon.prefab"); Object.DestroyImmediate(half);
        var f = Object.Instantiate(StockAsset<ScriptableObject>("MonoBehaviour/ECMPod1_PLACEHOLDER.asset")); f.name = "BlueThunder_Pontoons"; AssetDatabase.CreateAsset(f, Mod + "/BlueThunder_Pontoons.asset");
        Set(f, "prefab", prefab, "jsonKey", "BlueThunder_Pontoons", "info", null, "mountName", "Pontoons", "description", "Boat hulls built round the skids for landing on water. They add 180 kg and drag.", "ammo", 0, "turret", false, "radar", false, "countermeasure", false, "colorable", false, "emptyMass", 90f, "mass", 90f, "drag", .12f, "emptyDrag", .12f, "emptyCost", .01f, "RCS", .001f, "emptyRCS", .001f); own["pontoons"] = f;
        Rocket127(); Grenades40(); Searchlight(); Hoist(); StarShells(); Mines(); Drifters(); Sentries(); SmokeShells(); Snares(); Hornets(); Boosters(); Speaker(); Skippers(); Decoys(); Services(); Recoilless(); Tethers(); Torches(); Zippers(); Monarchs(); Dazzlers(); Blackouts(); Marlins(); Lances(); LaserNose(); BellyGuns(); Arsenal();
    }

    // A copy of a stock prefab or asset that belongs to this mod.
    static GameObject Copy(string stock) { var o = (GameObject)Object.Instantiate((Object)StockAsset<GameObject>("GameObject/" + stock + "_PLACEHOLDER.prefab")); return o; }
    static T Own<T>(string stock, string key) where T : Object { var m = Object.Instantiate(StockAsset<T>("MonoBehaviour/" + stock + "_PLACEHOLDER.asset")); m.name = key; AssetDatabase.CreateAsset(m, Mod + "/" + key + ".asset"); return m; }

    // HVR-127: the stock laser-guided rocket (AGR-18) grown to 127 mm. Heavier, slower to fire, a far bigger warhead, four to a pod.
    static void Rocket127()
    {
        var def = Own<ScriptableObject>("Rocket1", "BlueThunder_HVR127"); var info = Own<ScriptableObject>("info_rocket1", "BlueThunder_HVR127_info");
        var o = Copy("Rocket1"); o.name = "BlueThunder_HVR127"; Draw(o.transform, "rocket127"); foreach (var l in o.GetComponentsInChildren<Transform>(true)) if (l.name == "FireParticles" || l.name == "smokeParticles") l.localPosition = V(0, 0, -.88f);
        var cap = o.GetComponent<CapsuleCollider>(); cap.radius = .064f; cap.height = 1.72f; cap.center = Vector3.zero;
        var m = o.GetComponent<Missile>(); Set(m, "definition", def, "mass", 40f, "finArea", .05f, "blastYield", 9f, "pierceDamage", 900f, "motors[0].thrust", 16500f, "motors[0].burnTime", 1.3f, "motors[0].fuelMass", 13f);
        var rocket = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_HVR127.prefab"); Object.DestroyImmediate(o);
        Set(def, "jsonKey", "BlueThunder_HVR127", "unitName", "HVR-127", "description", "127mm laser guided rocket carried by the Thunderbolt. Heavy warhead against buildings, ships and armor.", "unitPrefab", rocket, "length", 1.72f, "width", .13f, "height", .13f, "value", .1f);
        Picture("BT_HVRIcon.png", true, false, true, 512, true); Set(info, "weaponIcon", AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/BT_HVRIcon.png"));
        Set(info, "weaponPrefab", rocket, "weaponName", "HVR-127", "shortName", "HVR-127", "description", "127mm rocket with a laser guidance package and a heavy blast warhead. Launching aircraft must aim at the target and keep it selected to provide guidance.", "fireInterval", .35f, "costPerRound", .1f, "massPerRound", 40f, "pK", .5f, "maxSpeed", -1f, "armorTierEffectiveness", 6f, "effectiveness.antiSurface", .8f);

        var pod = new GameObject("BlueThunder_HVRPod"); Draw(Kid(pod.transform, "pod", V(0, -.275f, .05f)), "pod127"); var box = pod.AddComponent<BoxCollider>(); box.center = V(0, -.275f, .05f); box.size = V(.39f, .41f, 1.84f);
        var stock = Copy("RocketPod1_single"); var pattern = stock.GetComponentInChildren<MountedMissile>(true);
        for (int i = 0; i < 4; i++)
        {
            var t = Kid(pod.transform.Find("pod"), "hvr" + (i + 1), V((i % 2 * 2 - 1) * .088f, (i / 2 * 2 - 1) * .088f, .06f)); Draw(t, "rocket127"); var w = t.gameObject.AddComponent<MountedMissile>(); EditorUtility.CopySerialized(pattern, w); Set(w, "info", info);
        }
        Object.DestroyImmediate(stock); var prefab = PrefabUtility.SaveAsPrefabAsset(pod, Mod + "/BlueThunder_HVRPod.prefab"); Object.DestroyImmediate(pod);
        var mount = Own<ScriptableObject>("RocketPod1_single", "BlueThunder_HVRPod_mount"); Set(mount, "prefab", prefab, "jsonKey", "BlueThunder_HVRPod", "info", info, "mountName", "HVR-127 x4", "ammo", 4, "emptyMass", 45f, "mass", 205f, "drag", .16f, "emptyDrag", .14f, "RCS", .008f, "emptyRCS", .008f, "emptyCost", .04f); own["hvr"] = mount;
    }
    // Dazzler: a ball turret that blinds heat-seeking missiles. It has nothing to fire, so it hangs there without a weapon, like the service pod; the plugin (class Dazzlers) turns it and draws the beam.
    static void Dazzlers()
    {
        const string says = "Works by itself: its ball turret turns to the nearest heat-seeking missile coming at you and blinds it with a beam. It needs almost two seconds for each missile and six to cool down, so a second missile or one from close by gets through. Two pods share the work. It cannot see through the helicopter, only to the sides and below.";
        var o = new GameObject("BlueThunder_DazzlerPod"); Draw(Kid(o.transform, "body", Vector3.zero), "dazzler"); var arms = Kid(o.transform, "dazzlerarms", V(0, -.262f, .20f)); Draw(arms, "dazzlerarms"); var eye = Kid(arms, "dazzlereye", V(0, -.130f, 0)); Draw(eye, "dazzlereye");
        var beam = Kid(o.transform, "beam", Vector3.zero).gameObject.AddComponent<LineRenderer>(); beam.sharedMaterial = Glow("BT_DazzlerBeam", new Color(3f, .4f, .2f, .5f)); beam.positionCount = 2; beam.useWorldSpace = true; beam.enabled = false; beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var box = o.AddComponent<BoxCollider>(); box.center = V(0, -.18f, 0); box.size = V(.28f, .22f, .94f);
        var prefab = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_DazzlerPod.prefab"); Object.DestroyImmediate(o);
        var f = Own<ScriptableObject>("ECMPod1", "BlueThunder_DazzlerPod_mount"); Set(f, "prefab", prefab, "jsonKey", "BlueThunder_DazzlerPod", "info", null, "mountName", "DZ-1 Dazzler", "description", says, "ammo", 0, "turret", false, "radar", false, "countermeasure", false, "colorable", false, "emptyMass", 74f, "mass", 74f, "drag", .09f, "emptyDrag", .09f, "emptyCost", .06f, "RCS", .006f, "emptyRCS", .006f); own["dazzler"] = f;
    }

    // Blackout: the Hornet's sort of missile, bigger, with next to no explosive. The plugin (class Blackout) bursts it above the target and jams the radars around it.
    static void Blackouts()
    {
        const string says = "Fire and forget. It bursts high over the selected target, and the pulse shuts down every enemy radar within 500 m for 25 seconds. Radar missiles on their way from there lose their guide. It destroys nothing, so follow it with something that does. Guns and heat seekers keep working.";
        var def = Own<ScriptableObject>("AGM2", "BlueThunder_Blackout"); var info = Own<ScriptableObject>("info_AGM2", "BlueThunder_Blackout_info");
        var o = Copy("AGM2"); o.name = "BlueThunder_Blackout"; Draw(o.transform, "blackout"); foreach (var l in o.GetComponentsInChildren<Transform>(true)) if (l != o.transform && l.localPosition.z < -.3f) l.localPosition = V(0, 0, -.79f);
        var cap = o.GetComponent<CapsuleCollider>(); cap.radius = .085f; cap.height = 1.56f; cap.center = Vector3.zero;
        Set(o.GetComponent<Missile>(), "definition", def, "info", info, "mass", 46f, "finArea", .12f, "blastYield", .5f, "pierceDamage", 1f, "motors[0].thrust", 5200f, "motors[0].burnTime", 4f, "motors[0].fuelMass", 12f);
        Set(o.GetComponent<OpticalSeeker>(), "topAttackAngle", 25f, "guidanceDelay", .4f, "topAttack.Amount", 200f, "topAttack.TooCloseRange", 900f);
        var arc = Kid(o.transform, "arc", Vector3.zero).gameObject.AddComponent<LineRenderer>(); arc.sharedMaterial = Glow("BT_Pulse", new Color(2.2f, 3.6f, 6f, .9f)); arc.useWorldSpace = true; arc.enabled = false; arc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var zap = Kid(o.transform, "zap", Vector3.zero).gameObject.AddComponent<AudioSource>(); zap.clip = Sound("BT_pulse"); zap.volume = 1; zap.dopplerLevel = 0; zap.priority = 60; zap.playOnAwake = false; zap.spatialBlend = 1; zap.minDistance = 120; zap.maxDistance = 5000;
        var missile = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_Blackout.prefab"); Object.DestroyImmediate(o);
        Set(def, "jsonKey", "BlueThunder_Blackout", "unitName", "EP-2 Blackout", "description", says, "unitPrefab", missile, "length", 1.56f, "width", .17f, "height", .17f, "value", .12f);
        Picture("BT_BlackoutIcon.png", true, false, true, 512, true);
        Set(info, "weaponPrefab", missile, "weaponName", "EP-2 Blackout", "shortName", "EP-2", "description", says, "weaponIcon", AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/BT_BlackoutIcon.png"), "fireInterval", 1f, "costPerRound", .12f, "massPerRound", 46f, "blastDamage", .5f, "pierceDamage", 1f, "effectiveness.antiSurface", 0f /* computer pilots leave it alone */);

        var rail = new GameObject("BlueThunder_BlackoutRail"); Draw(Kid(rail.transform, "rail", Vector3.zero), "blackoutrail"); var box = rail.AddComponent<BoxCollider>(); box.center = V(0, -.21f, .02f); box.size = V(.52f, .30f, 1.52f);
        var stock = Copy("RocketPod1_single"); var pattern = stock.GetComponentInChildren<MountedMissile>(true);
        for (int i = 0; i < 2; i++) { var t = Kid(rail.transform.Find("rail"), "blackout" + (i + 1), V(i == 0 ? -.165f : .165f, -.250f, .04f)); Draw(t, "blackout"); var w = t.gameObject.AddComponent<MountedMissile>(); EditorUtility.CopySerialized(pattern, w); Set(w, "info", info); }
        Object.DestroyImmediate(stock); var prefab = PrefabUtility.SaveAsPrefabAsset(rail, Mod + "/BlueThunder_BlackoutRail.prefab"); Object.DestroyImmediate(rail);
        var mount = Own<ScriptableObject>("RocketPod1_single", "BlueThunder_BlackoutRail_mount"); Set(mount, "prefab", prefab, "jsonKey", "BlueThunder_BlackoutRail", "info", info, "mountName", "EP-2 Blackout x2", "description", says, "ammo", 2, "emptyMass", 20f, "mass", 112f, "drag", .14f, "emptyDrag", .04f, "RCS", .010f, "emptyRCS", .003f, "emptyCost", .02f); own["blackout"] = mount;
    }
    static Material Glow(string name, Color color)
    {
        var glow = new Material(Shader.Find("Universal Render Pipeline/Unlit")); glow.name = name; glow.SetFloat("_Surface", 1); glow.SetFloat("_Blend", 2); glow.SetOverrideTag("RenderType", "Transparent"); glow.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); glow.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One); glow.SetInt("_ZWrite", 0); glow.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); glow.renderQueue = 3000; glow.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(glow, Mod + "/" + name + ".mat"); return glow;
    }

    // Lance: the stock laser weapon in a pod of our own. The plugin (class LanceCell) adds its battery and turns the ball.
    static void Lances()
    {
        const string says = "Laser pod with a battery of its own. Select a target within 20 degrees of the nose and hold fire: the beam hits at once and burns it for as long as the capacitor lasts, about eight seconds. Then it recharges in fifteen, so it never needs rearming. Trucks, launchers, light aircraft and missiles burn, tanks hardly notice. Reaches vehicles at up to 4 km. Smoke and hills stop it.";
        var info = Own<ScriptableObject>("Laser_EW1", "BlueThunder_Lance_info"); var o = new GameObject("BlueThunder_LancePod"); Draw(Kid(o.transform, "body", Vector3.zero), "lance"); var box = o.AddComponent<BoxCollider>(); box.center = V(0, -.22f, 0); box.size = V(.30f, .36f, 1.70f);
        var gun = Copy("Laser_EW1"); gun.name = "lancegun"; gun.transform.SetParent(o.transform, false); gun.transform.localPosition = V(0, -.240f, .800f); gun.transform.localRotation = Quaternion.identity; gun.transform.localScale = Vector3.one; var laser = gun.GetComponentInChildren<Laser>(true); var aim = (Transform)Find(new SerializedObject(laser), "directionTransform").objectReferenceValue; Check(aim && aim != laser.transform, "laser aim"); Draw(Kid(aim, "lancehead", Vector3.zero), "lancehead");
        var glow = Kid(o.transform, "coilglow", V(0, -.240f, .245f)).gameObject.AddComponent<Light>(); glow.type = LightType.Point; glow.range = 1.1f; glow.intensity = 1.3f; glow.color = new Color(.35f, .65f, 1f); glow.shadows = LightShadows.None; glow.enabled = false;
        Set(laser, "info", info, "power", 110f, "minCharge", 30f, "maxAngle", 20f, "nearClip", 4.5f, "blastDamage", 0f, "fireDamage", 60f, "damageTickRate", .25f, "volume", 1.1f, "pitch", 1.15f);
        var range = new SerializedObject(laser); Find(range, "damageAtRange").animationCurveValue = new AnimationCurve(new Keyframe(0, 1), new Keyframe(4000, .85f), new Keyframe(9000, 0)); Find(range, "color").colorValue = new Color(160f, 1100f, 4000f, 1f); var ray = ((Renderer)Find(range, "beamRenderer").objectReferenceValue).transform; ray.localScale = V(.7f, .7f, 100f); var flash = Copy("BT_LanceFlash", "laserFlash1", "_EmissionColor", new Color(4f, 40f, 150f, 1f)); foreach (var p in gun.GetComponentsInChildren<ParticleSystem>(true)) { var main = p.main; main.startSizeMultiplier = 1.3f; p.GetComponent<ParticleSystemRenderer>().sharedMaterial = flash; } range.ApplyModifiedPropertiesWithoutUndo();
        Picture("BT_LanceIcon.png", true, false, true, 512, true); Set(info, "weaponName", "LN-2 Lance", "shortName", "LANCE", "description", says, "effectiveness.antiSurface", .25f, "effectiveness.antiAir", .15f, "effectiveness.antiMissile", .2f, "targetRequirements.maxRange", 4500f, "targetRequirements.minAlignment", 20f, "useWeaponDoors", false, "weaponIcon", AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/BT_LanceIcon.png"));
        var prefab = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_LancePod.prefab"); Object.DestroyImmediate(o);
        var mount = Own<ScriptableObject>("__dedupe/laser_EW1", "BlueThunder_LancePod_mount"); Set(mount, "prefab", prefab, "jsonKey", "BlueThunder_LancePod", "info", info, "mountName", "LN-2 Lance", "description", says, "ammo", 1, "colorable", false, "emptyMass", 145f, "mass", 145f, "drag", .10f, "emptyDrag", .10f, "RCS", .008f, "emptyRCS", .008f, "emptyCost", .25f, "disabled", false, "dontAutomaticallyAddToEncyclopedia", false); own["lance"] = mount;
    }

    // Marlin: a light torpedo. The plugin (class Marlin) hangs it on its parachute and swims it to the ship.
    static void Marlins()
    {
        const string says = "Homing torpedo. Select a ship, point the nose at it and drop from low and slow, at least 300 m away. It falls on a parachute, swims 3 m under the surface at 100 km/h where no gun or radar reaches it, and goes off under the hull. Runs 4.5 km. Without a target it follows the nearest enemy ship it hears ahead. Useless over land.";
        var def = Own<ScriptableObject>("Bomb_125_HD", "BlueThunder_Marlin"); var info = Own<ScriptableObject>("info_bomb_125_HD", "BlueThunder_Marlin_info");
        var o = Copy("bomb_125_HD"); o.name = "BlueThunder_Marlin"; foreach (var c in o.GetComponentsInChildren<MeshRenderer>(true)) { var f = c.GetComponent<MeshFilter>(); Object.DestroyImmediate(c); if (f) Object.DestroyImmediate(f); } Draw(o.transform, "marlinbody");
        Draw(Kid(o.transform, "screw", V(0, 0, -.95f)), "marlinscrew"); Draw(Kid(o.transform, "can", V(0, 0, -.97f)), "marlincan"); Draw(Kid(o.transform, "chute", V(0, 0, -.97f)), "marlinchute");
        var track = Kid(o.transform, "track", Vector3.zero).gameObject.AddComponent<LineRenderer>(); track.sharedMaterial = Glow("BT_Bubbles", new Color(.75f, .85f, .88f, .30f)); track.positionCount = 0; track.alignment = LineAlignment.TransformZ; track.transform.localRotation = Quaternion.Euler(90, 0, 0); track.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; track.numCornerVertices = 2;
        track.widthCurve = new AnimationCurve(new Keyframe(0, 3.2f), new Keyframe(1, .7f)); track.colorGradient = new Gradient { colorKeys = new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, alphaKeys = new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.55f, .5f), new GradientAlphaKey(1, 1) } };
        foreach (var c in o.GetComponents<Collider>()) Object.DestroyImmediate(c); var shape = o.AddComponent<CapsuleCollider>(); shape.direction = 2; shape.radius = .125f; shape.height = 2.10f;
        Set(o.GetComponent<MissileSeeker>(), "armDelay", 1e9f);
        Set(o.GetComponent<Missile>(), "definition", def, "info", info, "mass", 160f, "finArea", .02f, "torque", 0f, "blastYield", 160f, "pierceDamage", 900f, "impactFuse", false);
        var fish = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_Marlin.prefab"); Object.DestroyImmediate(o);
        Set(def, "jsonKey", "BlueThunder_Marlin", "unitName", "TP-12 Marlin", "description", says, "unitPrefab", fish, "length", 2.1f, "width", .25f, "height", .25f, "value", .15f);
        Picture("BT_MarlinIcon.png", true, false, true, 512, true); Set(info, "weaponPrefab", fish, "weaponName", "TP-12 Marlin", "shortName", "TP-12", "description", says, "fireInterval", 1f, "costPerRound", .15f, "massPerRound", 160f, "blastDamage", 160f, "pierceDamage", 900f, "effectiveness.antiSurface", 0f /* computer pilots leave it alone */, "weaponIcon", AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/BT_MarlinIcon.png"));

        var cradle = new GameObject("BlueThunder_MarlinCradle"); Draw(Kid(cradle.transform, "cradle", Vector3.zero), "marlincradle"); var box = cradle.AddComponent<BoxCollider>(); box.center = V(0, -.23f, 0); box.size = V(.28f, .34f, 2.1f); var stock = Copy("bomb_125HD_triple"); var pattern = stock.GetComponentInChildren<MountedMissile>(true);
        { var t = Kid(cradle.transform, "marlin1", V(0, -.262f, .03f)); Draw(t, "marlin"); var w = t.gameObject.AddComponent<MountedMissile>(); EditorUtility.CopySerialized(pattern, w); Set(w, "info", info); }
        Object.DestroyImmediate(stock); var prefab = PrefabUtility.SaveAsPrefabAsset(cradle, Mod + "/BlueThunder_MarlinCradle.prefab"); Object.DestroyImmediate(cradle);
        var mount = Own<ScriptableObject>("bomb_125HD_triple", "BlueThunder_MarlinCradle_mount"); Set(mount, "prefab", prefab, "jsonKey", "BlueThunder_MarlinCradle", "disabled", false, "dontAutomaticallyAddToEncyclopedia", false, "description", says, "info", info, "mountName", "TP-12 Marlin", "ammo", 1, "colorable", false, "emptyMass", 18f, "mass", 178f, "drag", .15f, "emptyDrag", .04f, "RCS", .01f, "emptyRCS", .003f, "emptyCost", .01f); own["marlin"] = mount;
    }

    // Torch: two tanks of burning fuel side by side. Begins as the game's small high-drag bomb without its fins; the plugin (class Torch) lays a strip of the game's own flames where it bursts.
    static void Torches()
    {
        const string says = "Two canisters of jellied fuel. Drop one in fast, low flight and it leaves a burning strip 70 meters long for 22 seconds; drop it in the hover and it leaves a pool. Trucks, launchers and troops in it burn out, tanks are only hurt. Do not fly through the flames.";
        var def = Own<ScriptableObject>("Bomb_125_HD", "BlueThunder_Torch"); var info = Own<ScriptableObject>("info_bomb_125_HD", "BlueThunder_Torch_info");
        var o = Copy("bomb_125_HD"); o.name = "BlueThunder_Torch"; foreach (var c in o.GetComponentsInChildren<MeshRenderer>(true)) { var f = c.GetComponent<MeshFilter>(); Object.DestroyImmediate(c); if (f) Object.DestroyImmediate(f); } Draw(o.transform, "torch");
        foreach (var c in o.GetComponents<Collider>()) Object.DestroyImmediate(c); var shape = o.AddComponent<CapsuleCollider>(); shape.direction = 2; shape.radius = .13f; shape.height = 1.44f;
        Set(o.GetComponent<Missile>(), "definition", def, "info", info, "mass", 110f, "finArea", .02f, "torque", 0f, "blastYield", 5f, "pierceDamage", 20f);
        var flames = Copy("fire_uppermed"); foreach (var c in flames.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(c); flames.name = "flames"; flames.transform.SetParent(o.transform, false); flames.transform.localPosition = Vector3.zero;
        foreach (var q in flames.GetComponentsInChildren<ParticleSystem>(true)) { var main = q.main; main.loop = true; main.playOnAwake = true; main.scalingMode = ParticleSystemScalingMode.Hierarchy; main.stopAction = ParticleSystemStopAction.None; Say($"torch flames {q.name}: life {main.startLifetime.constantMax} size {main.startSize.constantMax} rate {q.emission.rateOverTime.constantMax} space {main.simulationSpace} max {main.maxParticles}"); }
        var roar = Kid(flames.transform, "roar", Vector3.zero).gameObject.AddComponent<AudioSource>(); roar.clip = Sound("BT_fire"); roar.volume = .85f; roar.dopplerLevel = 0; roar.priority = 120; roar.loop = true; roar.playOnAwake = true; roar.spatialBlend = 1; roar.minDistance = 12; roar.maxDistance = 600; flames.SetActive(false);
        var tank = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_Torch.prefab"); Object.DestroyImmediate(o);
        Set(def, "jsonKey", "BlueThunder_Torch", "unitName", "FB-3 Torch", "description", says, "unitPrefab", tank, "length", 1.44f, "width", .26f, "height", .26f, "value", .03f);
        Picture("BT_TorchIcon.png", true, false, true, 512, true); Set(info, "weaponPrefab", tank, "weaponName", "FB-3 Torch", "shortName", "FB-3", "description", says, "fireInterval", .6f, "costPerRound", .03f, "massPerRound", 110f, "blastDamage", 5f, "pierceDamage", 20f, "effectiveness.antiSurface", 0f /* computer pilots leave it alone */, "weaponIcon", AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/BT_TorchIcon.png"));

        var rack = new GameObject("BlueThunder_TorchRack"); Draw(Kid(rack.transform, "rack", Vector3.zero), "torchrack"); var box = rack.AddComponent<BoxCollider>(); box.center = V(0, -.23f, 0); box.size = V(.56f, .34f, 1.44f); var stock = Copy("bomb_125HD_triple"); var pattern = stock.GetComponentInChildren<MountedMissile>(true);
        for (int i = 0; i < 2; i++) { var t = Kid(rack.transform, "torch" + (i + 1), V(i == 0 ? -.150f : .150f, -.265f, .02f)); Draw(t, "torch"); var w = t.gameObject.AddComponent<MountedMissile>(); EditorUtility.CopySerialized(pattern, w); Set(w, "info", info); }
        Object.DestroyImmediate(stock); var prefab = PrefabUtility.SaveAsPrefabAsset(rack, Mod + "/BlueThunder_TorchRack.prefab"); Object.DestroyImmediate(rack);
        var mount = Own<ScriptableObject>("bomb_125HD_triple", "BlueThunder_TorchRack_mount"); Set(mount, "prefab", prefab, "jsonKey", "BlueThunder_TorchRack", "disabled", false, "dontAutomaticallyAddToEncyclopedia", false, "description", says, "info", info, "mountName", "FB-3 Torch x2", "ammo", 2, "colorable", false, "emptyMass", 22f, "mass", 242f, "drag", .16f, "emptyDrag", .04f, "RCS", .01f, "emptyRCS", .003f, "emptyCost", .01f); own["torch"] = mount;
    }

    // Zipper: a tow rocket and a bin of explosive cord, two to a rack. Begins as the game's small bomb without its fins; the plugin (class Zipper) pushes it, draws the cord and blows it.
    static void Zippers()
    {
        const string says = "Two rockets that each pull 90 meters of explosive cord out of a bin. Fire one from the hover or in slow flight, 10 to 50 meters up. The cord falls to the ground straight ahead and goes off from one end to the other. It kills trucks and launchers along the line and sets off mines. Tanks are only hurt.";
        var def = Own<ScriptableObject>("Bomb_125_HD", "BlueThunder_Zipper"); var info = Own<ScriptableObject>("info_bomb_125_HD", "BlueThunder_Zipper_info");
        var o = Copy("bomb_125_HD"); o.name = "BlueThunder_Zipper"; foreach (var c in o.GetComponentsInChildren<MeshRenderer>(true)) { var f = c.GetComponent<MeshFilter>(); Object.DestroyImmediate(c); if (f) Object.DestroyImmediate(f); } Draw(o.transform, "zipper");
        foreach (var c in o.GetComponents<Collider>()) Object.DestroyImmediate(c); var shape = o.AddComponent<CapsuleCollider>(); shape.direction = 2; shape.radius = .074f; shape.height = 1.5f;
        Set(o.GetComponent<Missile>(), "definition", def, "info", info, "mass", 60f, "finArea", .02f, "torque", 0f, "blastYield", .1f, "pierceDamage", 0f);
        var small = Copy("Rocket2"); var from = new SerializedObject(small.GetComponent<Missile>()); foreach (var e in new[] { "airEffect", "armorEffect", "terrainEffect", "waterSurfaceEffect", "underwaterEffect" }) Set(o.GetComponent<Missile>(), "warhead." + e, Find(from, "warhead." + e).objectReferenceValue); Object.DestroyImmediate(small);
        var hot = Copy("AGM2"); var flame = hot.GetComponentsInChildren<ParticleSystemRenderer>(true).First(r => r.name == "FireParticles").sharedMaterial; Object.DestroyImmediate(hot); var jato = Copy("JATO_R"); var fire = jato.GetComponentInChildren<ParticleSystem>(true); fire.transform.SetParent(o.transform, false); Object.DestroyImmediate(jato);
        fire.name = "ZipperFire"; fire.gameObject.SetActive(true); fire.transform.localScale = Vector3.one; fire.transform.localPosition = V(0, 0, -.72f); fire.transform.localRotation = Quaternion.Euler(0, 180, 0); var a = fire.main; a.playOnAwake = false; a.loop = true; a.startSize = .34f; a.startSpeed = 16f; a.startLifetime = .13f; var rate = fire.emission; rate.rateOverTime = 110; fire.GetComponent<ParticleSystemRenderer>().sharedMaterial = flame;
        var cord = Kid(o.transform, "cord", Vector3.zero).gameObject.AddComponent<LineRenderer>(); cord.sharedMaterial = Copy("BT_BlastCord", "attackHelo1_rotor", "_BaseMap", Flat("BT_BlastCordInk", new Color32(92, 98, 46, 255), true), "_MetallicGlossMap", Flat("BT_BlastCordGloss", new Color32(0, 0, 0, 90), false), "_Smoothness", 1f); cord.useWorldSpace = true; cord.positionCount = 0; cord.widthMultiplier = .06f; cord.enabled = false; cord.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var rocket = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_Zipper.prefab"); Object.DestroyImmediate(o);
        Set(def, "jsonKey", "BlueThunder_Zipper", "unitName", "LC-9 Zipper", "description", says, "unitPrefab", rocket, "length", 1.5f, "width", .15f, "height", .15f, "value", .05f);
        Picture("BT_ZipperIcon.png", true, false, true, 512, true); Set(info, "weaponPrefab", rocket, "weaponName", "LC-9 Zipper", "shortName", "LC-9", "description", says, "fireInterval", 1f, "costPerRound", .05f, "massPerRound", 115f, "blastDamage", 12f, "pierceDamage", 0f, "effectiveness.antiSurface", 0f /* computer pilots leave it alone */, "weaponIcon", AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/BT_ZipperIcon.png"));

        var rack = new GameObject("BlueThunder_ZipperRack"); Draw(Kid(rack.transform, "rack", Vector3.zero), "zipperrack"); var box = rack.AddComponent<BoxCollider>(); box.center = V(0, -.28f, 0); box.size = V(.50f, .42f, 1.50f); var stock = Copy("bomb_125HD_triple"); var pattern = stock.GetComponentInChildren<MountedMissile>(true);
        for (int i = 0; i < 2; i++) { var t = Kid(rack.transform, "zipper" + (i + 1), V(i == 0 ? -.140f : .140f, -.415f, .05f)); Draw(t, "zipper"); var w = t.gameObject.AddComponent<MountedMissile>(); EditorUtility.CopySerialized(pattern, w); Set(w, "info", info); }
        Object.DestroyImmediate(stock); var prefab = PrefabUtility.SaveAsPrefabAsset(rack, Mod + "/BlueThunder_ZipperRack.prefab"); Object.DestroyImmediate(rack);
        var mount = Own<ScriptableObject>("bomb_125HD_triple", "BlueThunder_ZipperRack_mount"); Set(mount, "prefab", prefab, "jsonKey", "BlueThunder_ZipperRack", "disabled", false, "dontAutomaticallyAddToEncyclopedia", false, "description", says, "info", info, "mountName", "LC-9 Zipper x2", "ammo", 2, "colorable", false, "emptyMass", 40f, "mass", 270f, "drag", .20f, "emptyDrag", .14f, "RCS", .012f, "emptyRCS", .008f, "emptyCost", .02f); own["zipper"] = mount;
    }

    // Monarch: a rocket that sheds sixteen winged mines, each with a very small nuclear charge. Both begin as the game's small bomb; the plugin flies the rocket (class Monarch) and watches the mines (class Mine).
    // The mount carries the game's own "event content" mark, so it can only be taken along in missions that allow event content.
    static void Monarchs()
    {
        const string says = "Rocket with sixteen winged mines. It flies straight ahead, starts dropping them 200 meters out and leaves a strip 210 meters long. Each mine arms itself three seconds after it lands and goes off when an enemy vehicle comes within a few meters. The nuclear charge inside is very small, but it kills any tank. Only for missions that allow event content.";
        string[] kinds = { "airEffect", "armorEffect", "terrainEffect", "waterSurfaceEffect", "underwaterEffect" };
        GameObject Bare(string name, string piece) { var b = Copy("bomb_125_HD"); b.name = name; foreach (var c in b.GetComponentsInChildren<MeshRenderer>(true)) { var f = c.GetComponent<MeshFilter>(); Object.DestroyImmediate(c); if (f) Object.DestroyImmediate(f); } foreach (var c in b.GetComponents<Collider>()) Object.DestroyImmediate(c); Draw(b.transform, piece); return b; }

        var def = Own<ScriptableObject>("Bomb_125_HD", "BlueThunder_MonarchMine"); var info = Own<ScriptableObject>("info_bomb_125_HD", "BlueThunder_MonarchMine_info");
        var o = Bare("BlueThunder_MonarchMine", "monarchmine"); var shape = o.AddComponent<BoxCollider>(); shape.center = V(-.004f, 0, .01f); shape.size = V(.30f, .042f, .17f);
        Set(o.GetComponent<MissileSeeker>(), "armDelay", 1e9f); // the stock seeker blows up any armed bomb that is slow and low
        Set(o.GetComponent<Missile>(), "definition", def, "info", info, "mass", 3f, "finArea", .01f, "torque", 0f, "blastYield", 150f, "pierceDamage", 700f, "impactFuse", false);
        var from = Copy("bomb_125_HD"); var stockShell = new SerializedObject(from.GetComponent<Missile>()); foreach (var e in kinds) Set(o.GetComponent<Missile>(), "warhead." + e, Find(stockShell, "warhead." + e).objectReferenceValue); Object.DestroyImmediate(from);
        // the look of the game's 1000 kg bomb, on the damage of a 150 kg one; the plugin (MonarchPatches) keeps that effect's own shockwave harmless
        { GameObject StockPrefab(string n) => StockAsset<GameObject>("GameObject/" + n + "_PLACEHOLDER.prefab"); Set(o.GetComponent<Missile>(), "warhead.airEffect", StockPrefab("explosion_1000kg"), "warhead.armorEffect", StockPrefab("explosion_1000kg"), "warhead.terrainEffect", StockPrefab("explosion_1000kg_dusty")); }
        var mine = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_MonarchMine.prefab"); Object.DestroyImmediate(o);
        Set(def, "jsonKey", "BlueThunder_MonarchMine", "unitName", "Monarch Mine", "description", says, "unitPrefab", mine, "length", .17f, "width", .32f, "height", .05f, "value", .1f);
        Picture("BT_MonarchIcon.png", true, false, true, 512, true); var icon = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/BT_MonarchIcon.png"); Set(info, "weaponPrefab", mine, "weaponName", "Monarch Mine", "shortName", "Monarch", "description", says, "costPerRound", .1f, "massPerRound", 3f, "blastDamage", 150f, "pierceDamage", 700f, "effectiveness.antiSurface", 0f, "weaponIcon", icon);

        def = Own<ScriptableObject>("Bomb_125_HD", "BlueThunder_Monarch"); info = Own<ScriptableObject>("info_bomb_125_HD", "BlueThunder_Monarch_info");
        o = Bare("BlueThunder_Monarch", "monarch"); for (int i = 0; i < 4; i++) Draw(Kid(o.transform, "load" + (i + 1), V(0, 0, -.06f + .72f * (i + .5f) / 4)), "monarchload");
        var tube = o.AddComponent<CapsuleCollider>(); tube.direction = 2; tube.radius = .165f; tube.height = 2.2f; Set(o.GetComponent<Missile>(), "definition", def, "info", info, "mass", 180f, "finArea", .04f, "torque", 0f, "blastYield", .1f, "pierceDamage", 0f);
        var hot = Copy("AGM2"); var flame = hot.GetComponentsInChildren<ParticleSystemRenderer>(true).First(r => r.name == "FireParticles").sharedMaterial; Object.DestroyImmediate(hot); var jato = Copy("JATO_R"); var fire = jato.GetComponentInChildren<ParticleSystem>(true); fire.transform.SetParent(o.transform, false); Object.DestroyImmediate(jato);
        fire.name = "MonarchFire"; fire.gameObject.SetActive(true); fire.transform.localScale = Vector3.one; fire.transform.localPosition = V(0, 0, -1.08f); fire.transform.localRotation = Quaternion.Euler(0, 180, 0); var a = fire.main; a.playOnAwake = false; a.loop = true; a.startSize = .52f; a.startSpeed = 22f; a.startLifetime = .15f; var rate = fire.emission; rate.rateOverTime = 120; fire.GetComponent<ParticleSystemRenderer>().sharedMaterial = flame;
        var rocket = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_Monarch.prefab"); Object.DestroyImmediate(o);
        Set(def, "jsonKey", "BlueThunder_Monarch", "unitName", "BR-16 Monarch", "description", says, "unitPrefab", rocket, "length", 2.2f, "width", .33f, "height", .33f, "value", 1f);
        Set(info, "weaponPrefab", rocket, "weaponName", "BR-16 Monarch", "shortName", "BR-16", "description", says, "fireInterval", 1.5f, "costPerRound", 1.6f, "massPerRound", 180f, "blastDamage", 150f, "pierceDamage", 0f, "effectiveness.antiSurface", 0f /* computer pilots leave it alone */, "weaponIcon", icon);

        var rack = new GameObject("BlueThunder_MonarchRack"); Draw(Kid(rack.transform, "rack", Vector3.zero), "monarchrack"); var box = rack.AddComponent<BoxCollider>(); box.center = V(0, -.25f, 0); box.size = V(.33f, .36f, 2.0f); var stock = Copy("bomb_125HD_triple"); var pattern = stock.GetComponentInChildren<MountedMissile>(true);
        var t = Kid(rack.transform, "monarch1", V(0, -.268f, 0)); Draw(t, "monarchfull"); var w = t.gameObject.AddComponent<MountedMissile>(); EditorUtility.CopySerialized(pattern, w); Set(w, "info", info);
        Object.DestroyImmediate(stock); var prefab = PrefabUtility.SaveAsPrefabAsset(rack, Mod + "/BlueThunder_MonarchRack.prefab"); Object.DestroyImmediate(rack);
        var mount = Own<ScriptableObject>("bomb_125HD_triple", "BlueThunder_MonarchRack_mount"); Set(mount, "prefab", prefab, "jsonKey", "BlueThunder_MonarchRack", "disabled", false, "isEventContent", true, "dontAutomaticallyAddToEncyclopedia", false, "description", says, "info", info, "mountName", "BR-16 Monarch", "ammo", 1, "colorable", false, "emptyMass", 18f, "mass", 198f, "drag", .18f, "emptyDrag", .05f, "RCS", .015f, "emptyRCS", .003f, "emptyCost", .02f); own["monarch"] = mount;
    }

    // Tether: a wire-guided missile, four to a pod. Begins as the game's small optical missile; the plugin (class Tether) steers it with the helicopter's nose and draws the wire.
    static void Tethers()
    {
        const string says = "Wire-guided missile. Fire, then keep looking at the target: the sight follows your view, up to 60 degrees off the nose, and the missile flies where you look until it hits. Within a few degrees of the selected target the sight steadies itself. Needs no lock and cannot be fooled by flares or smoke. Goes through the heaviest armor. 3.7 km of wire.";
        var def = Own<ScriptableObject>("AGM2", "BlueThunder_Tether"); var info = Own<ScriptableObject>("info_AGM2", "BlueThunder_Tether_info");
        var o = Copy("AGM2"); o.name = "BlueThunder_Tether"; Draw(o.transform, "tether"); foreach (var l in o.GetComponentsInChildren<Transform>(true)) if (l != o.transform && l.localPosition.z < -.3f) l.localPosition = V(0, 0, -.60f);
        var cap = o.GetComponent<CapsuleCollider>(); cap.radius = .068f; cap.height = 1.16f; cap.center = Vector3.zero;
        var m = o.GetComponent<Missile>(); Set(m, "definition", def, "info", info, "mass", 24f, "finArea", .10f, "blastYield", 9f, "pierceDamage", 2700f, "motors[0].thrust", 1900f, "motors[0].burnTime", 3.4f, "motors[0].fuelMass", 5f);
        var rope = AssetDatabase.LoadAssetAtPath<GameObject>(Mod + "/BlueThunder_Hoist.prefab").GetComponentsInChildren<LineRenderer>(true).First(l => l.name == "WinchPos"); var wire = Kid(o.transform, "wire", Vector3.zero).gameObject.AddComponent<LineRenderer>(); wire.sharedMaterials = rope.sharedMaterials; wire.enabled = false;
        var missile = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_Tether.prefab"); Object.DestroyImmediate(o);
        Set(def, "jsonKey", "BlueThunder_Tether", "unitName", "WG-4 Tether", "description", says, "unitPrefab", missile, "length", 1.16f, "width", .14f, "height", .14f, "value", .05f);
        Picture("BT_TetherIcon.png", true, false, true, 512, true);
        Set(info, "weaponPrefab", missile, "weaponName", "WG-4 Tether", "shortName", "WG-4", "description", says, "weaponIcon", AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/BT_TetherIcon.png"), "boresight", true, "missile", false, "muzzleVelocity", 0f, "targetRequirements.minRange", 150f, "targetRequirements.maxRange", 3700f, "targetRequirements.minAlignment", 5f, "fireInterval", 1.5f, "costPerRound", .05f, "massPerRound", 24f, "blastDamage", 9f, "pierceDamage", 2700f, "effectiveness.antiSurface", 0f /* computer pilots leave it alone */);

        var pod = new GameObject("BlueThunder_TetherPod"); Draw(Kid(pod.transform, "pod", Vector3.zero), "tetherpod"); var box = pod.AddComponent<BoxCollider>(); box.center = V(0, -.215f, 0); box.size = V(.38f, .38f, 1.32f);
        var stock = Copy("RocketPod1_single"); var pattern = stock.GetComponentInChildren<MountedMissile>(true);
        for (int i = 0; i < 4; i++) { var t = Kid(pod.transform.Find("pod"), "tether" + (i + 1), V((i % 2 - .5f) * .190f, -.225f + (.5f - i / 2) * .190f, .02f)); Draw(t, "tether"); var w = t.gameObject.AddComponent<MountedMissile>(); EditorUtility.CopySerialized(pattern, w); Set(w, "info", info); }
        Object.DestroyImmediate(stock); var prefab = PrefabUtility.SaveAsPrefabAsset(pod, Mod + "/BlueThunder_TetherPod.prefab"); Object.DestroyImmediate(pod);
        var mount = Own<ScriptableObject>("RocketPod1_single", "BlueThunder_TetherPod_mount"); Set(mount, "prefab", prefab, "jsonKey", "BlueThunder_TetherPod", "info", info, "mountName", "WG-4 Tether x4", "description", says, "ammo", 4, "emptyMass", 42f, "mass", 138f, "drag", .16f, "emptyDrag", .15f, "RCS", .008f, "emptyRCS", .008f, "emptyCost", .05f); own["tether"] = mount;
    }

    // Hornet: a 70 mm fire-and-forget missile, twelve to a pod. Begins as the game's small optical missile; with several targets selected the game itself sends one to each.
    static void Hornets()
    {
        const string says = "Small fire-and-forget missile. Select several targets and hold the trigger: every one of them gets its own Hornet. Good against trucks, launchers and light armor.";
        var def = Own<ScriptableObject>("AGM2", "BlueThunder_Hornet"); var info = Own<ScriptableObject>("info_AGM2", "BlueThunder_Hornet_info");
        var o = Copy("AGM2"); o.name = "BlueThunder_Hornet"; Draw(o.transform, "hornet"); foreach (var l in o.GetComponentsInChildren<Transform>(true)) if (l != o.transform && l.localPosition.z < -.3f) l.localPosition = V(0, 0, -.48f);
        var cap = o.GetComponent<CapsuleCollider>(); cap.radius = .035f; cap.height = .94f; cap.center = Vector3.zero;
        var m = o.GetComponent<Missile>(); Set(m, "definition", def, "mass", 9.5f, "finArea", .026f, "blastYield", 1.3f, "pierceDamage", 420f, "motors[0].thrust", 1700f, "motors[0].burnTime", 1.7f, "motors[0].fuelMass", 2.6f);
        var seeker = o.GetComponent<OpticalSeeker>(); Set(seeker, "topAttackAngle", 25f, "guidanceDelay", .3f, "topAttack.Amount", 90f, "topAttack.TooCloseRange", 700f);
        var missile = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_Hornet.prefab"); Object.DestroyImmediate(o);
        Set(def, "jsonKey", "BlueThunder_Hornet", "unitName", "Hornet", "description", says, "unitPrefab", missile, "length", .94f, "width", .07f, "height", .07f, "value", .03f);
        Picture("BT_HornetIcon.png", true, false, true, 512, true);
        Set(info, "weaponPrefab", missile, "weaponName", "Hornet", "shortName", "HORNET", "description", says, "weaponIcon", AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/BT_HornetIcon.png"), "fireInterval", .22f, "costPerRound", .03f, "massPerRound", 9.5f);

        var pod = new GameObject("BlueThunder_HornetPod"); Draw(Kid(pod.transform, "pod", Vector3.zero), "hornetpod"); var box = pod.AddComponent<BoxCollider>(); box.center = V(0, -.205f, .04f); box.size = V(.38f, .29f, 1.04f);
        var stock = Copy("RocketPod1_single"); var pattern = stock.GetComponentInChildren<MountedMissile>(true);
        for (int i = 0; i < 12; i++) { var t = Kid(pod.transform.Find("pod"), "hornet" + (i + 1), V((i % 4 - 1.5f) * .088f, -.205f + (1 - i / 4) * .088f, .06f)); Draw(t, "hornet"); var w = t.gameObject.AddComponent<MountedMissile>(); EditorUtility.CopySerialized(pattern, w); Set(w, "info", info); }
        Object.DestroyImmediate(stock); var prefab = PrefabUtility.SaveAsPrefabAsset(pod, Mod + "/BlueThunder_HornetPod.prefab"); Object.DestroyImmediate(pod);
        var mount = Own<ScriptableObject>("RocketPod1_single", "BlueThunder_HornetPod_mount"); Set(mount, "prefab", prefab, "jsonKey", "BlueThunder_HornetPod", "info", info, "mountName", "Hornet x12", "description", says, "ammo", 12, "emptyMass", 38f, "mass", 152f, "drag", .15f, "emptyDrag", .14f, "RCS", .008f, "emptyRCS", .008f, "emptyCost", .05f); own["hornet"] = mount;
    }
    // Boost bottles: the game's take-off rockets shrunk to two small motors a pod. Every pod carried burns at once, so left and right always push together.
    static void Boosters()
    {
        const string says = "Two solid rocket motors that push the helicopter forward for five seconds. One use until rearmed. All bottles on the wings light together.";
        var info = Own<ScriptableObject>("JATO_R", "BlueThunder_Boost_info"); Picture("BT_BoostIcon.png", true, false, true, 512, true);
        Set(info, "weaponName", "Boost Bottles", "shortName", "BOOST", "description", says, "weaponIcon", AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/BT_BoostIcon.png"), "costPerRound", .01f, "massPerRound", 46f, "useWeaponDoors", false, "visibilityWhenFired", 3f);
        var o = Copy("JATO_R"); o.name = "BlueThunder_BoostPod"; Draw(Kid(o.transform, "body", Vector3.zero), "boostpod"); int side = -1; var hot = Copy("AGM2"); var flame = hot.GetComponentsInChildren<ParticleSystemRenderer>(true).First(r => r.name == "FireParticles").sharedMaterial; Object.DestroyImmediate(hot);
        foreach (var t in o.transform.Cast<Transform>().Where(t => t.name.StartsWith("Cylinder")).ToArray())
        {
            var fire = t.GetComponentInChildren<ParticleSystem>(true); fire.transform.SetParent(o.transform, false); fire.name = side < 0 ? "FireLeft" : "FireRight"; /* two of one name: Blueprinter gives only the first its picture back */ fire.transform.localScale = Vector3.one; fire.transform.localPosition = V(side * .100f, -.215f, -.67f); fire.transform.localRotation = Quaternion.Euler(0, 180, 0); side = 1; Object.DestroyImmediate(t.gameObject);
            var a = fire.main; a.startSize = .26f; a.startSpeed = 14f; a.startLifetime = .11f; var rate = fire.emission; rate.rateOverTime = 90; fire.GetComponent<ParticleSystemRenderer>().sharedMaterial = flame; // the stock flame picture comes out pink through Blueprinter
        }
        var push = o.GetComponentsInChildren<Transform>(true).First(t => t.name == "thrustTransform"); push.localPosition = V(0, -.215f, -.66f); push.localRotation = Quaternion.identity;
        var smoke = push.GetComponentsInChildren<Transform>(true).First(t => t.name == "smokeParticles"); foreach (Transform t in smoke.Cast<Transform>().ToArray()) Object.DestroyImmediate(t.gameObject); smoke.localPosition = V(0, 0, -.35f);
        var s = smoke.GetComponent<ParticleSystem>(); var b = s.main; b.startSize = new ParticleSystem.MinMaxCurve(1.6f, 2.6f); b.startSpeed = new ParticleSystem.MinMaxCurve(12, 20); b.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3.2f); var c = s.emission; c.rateOverTime = 45;
        foreach (var l in o.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(l); var box = o.AddComponent<BoxCollider>(); box.center = V(0, -.20f, 0); box.size = V(.38f, .20f, 1.28f);
        Set(o.GetComponent<MountedJATO>(), "info", info, "thrust", 9500f, "burnTime", 5f, "fuelMass", 46f, "ignitionDelay", .15f);
        var prefab = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_BoostPod.prefab"); Object.DestroyImmediate(o);
        var mount = Own<ScriptableObject>("RocketPod1_single", "BlueThunder_BoostPod_mount"); Set(mount, "prefab", prefab, "jsonKey", "BlueThunder_BoostPod", "info", info, "mountName", "Boost Bottles", "description", says, "ammo", 1, "emptyMass", 26f, "mass", 72f, "drag", .10f, "emptyDrag", .10f, "RCS", .004f, "emptyRCS", .004f, "emptyCost", .02f); own["boost"] = mount;
    }
    // Loudspeaker pod: the trigger switches the music on and off (plugin, class Loudspeaker). Without the plugin it stays silent.
    static void Speaker()
    {
        const string says = "Four horns that play the Ride of the Valkyries. Fire switches the music on and off, and everyone nearby hears it. Whisper mode does not hide you while it plays.";
        var info = Own<ScriptableObject>("SpecialFlarePod_info", "BlueThunder_Speaker_info"); Picture("BT_SpeakerIcon.png", true, false, true, 512, true);
        Set(info, "weaponName", "Loudspeaker", "shortName", "MUSIC", "description", says, "costPerRound", 0f, "massPerRound", 0f, "boresight", false, "useWeaponDoors", false, "energy", false, "pierceDamage", 0f, "blastDamage", 0f, "weaponIcon", AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/BT_SpeakerIcon.png"));
        var o = Copy("SpecialFlarePod"); o.name = "BlueThunder_SpeakerPod"; var pod = o.transform.GetChild(0); Object.DestroyImmediate(pod.GetComponent<MeshRenderer>()); Object.DestroyImmediate(pod.GetComponent<MeshFilter>()); Draw(Kid(o.transform, "body", Vector3.zero), "speakerpod");
        var eject = o.GetComponentInChildren<SpecialFlareEjector>(true); eject.ejectionPoint.SetPositionAndRotation(o.transform.TransformPoint(V(0, -.225f, .40f)), o.transform.rotation); Set(eject, "info", info, "flarePrefab", null, "ammo", 1);
        var box = o.AddComponent<BoxCollider>(); box.size = V(.37f, .31f, .80f); box.center = V(0, -.225f, -.03f);
        var from = AssetDatabase.LoadAssetAtPath<GameObject>(Mod + "/BlueThunder_StarPod.prefab").GetComponentInChildren<AudioSource>(true); var voice = eject.gameObject.AddComponent<AudioSource>(); EditorUtility.CopySerialized(from, voice);
        voice.clip = Sound("BT_speaker"); voice.loop = true; voice.playOnAwake = false; voice.spatialBlend = 1; voice.volume = .8f; voice.dopplerLevel = .5f; voice.rolloffMode = AudioRolloffMode.Logarithmic; voice.minDistance = 25; voice.maxDistance = 3000; voice.priority = 60;
        var prefab = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_SpeakerPod.prefab"); Object.DestroyImmediate(o);
        var m = Own<ScriptableObject>("SpecialFlarePod", "BlueThunder_SpeakerPod_mount"); Set(m, "prefab", prefab, "jsonKey", "BlueThunder_SpeakerPod", "info", info, "mountName", "Loudspeaker", "description", says, "ammo", 1, "colorable", false, "disabled", false, "dontAutomaticallyAddToEncyclopedia", false, "emptyMass", 60f, "mass", 60f, "drag", .12f, "emptyDrag", .12f, "RCS", .006f, "emptyRCS", .006f, "emptyCost", .01f); own["speaker"] = m;
    }
    // SP-6: a pannier with ammunition and tools. Parked, the plugin (class ServicePods) opens its doors and makes the helicopter one of the game's supply points.
    static void Services()
    {
        const string says = "Ammunition and tools for others. Land and stand still: the doors open, friendly vehicles and aircraft within 70 m are rearmed out of the 400 kg in each pod, and damaged buildings within 150 m are repaired. Park at an airbase or supply point to fill it up again. It does not rearm the helicopter that carries it.";
        var o = new GameObject("BlueThunder_ServicePod"); Draw(Kid(o.transform, "body", Vector3.zero), "servicepod"); foreach (var s in new[] { "L", "R" }) Draw(Kid(o.transform, "servicedoor_" + s, pieces["servicedoor_" + s].pivot), "servicedoor_" + s);
        var box = o.AddComponent<BoxCollider>(); box.center = V(0, -.25f, 0); box.size = V(.38f, .31f, 1.5f);
        var prefab = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_ServicePod.prefab"); Object.DestroyImmediate(o);
        var f = Own<ScriptableObject>("ECMPod1", "BlueThunder_ServicePod_mount"); Set(f, "prefab", prefab, "jsonKey", "BlueThunder_ServicePod", "info", null, "mountName", "Service Pod", "description", says, "ammo", 0, "turret", false, "radar", false, "countermeasure", false, "colorable", false, "emptyMass", 450f, "mass", 450f, "drag", .10f, "emptyDrag", .10f, "emptyCost", .05f, "RCS", .008f, "emptyRCS", .008f); own["service"] = f;
    }
    // RC-105: the stock 57 mm gun pod's gun with the tank's sound and blast, in front and, as it is recoilless, behind as well. One shell in the barrel, the drum brings the next: a magazine of one, so that
    // all pods of a station fire together in every player's game. The plugin (class Grenades) gives the shells their burst where they land and draws the mark.
    static void Recoilless()
    {
        const string says = "Recoilless cannon with six 105mm shells in a drum that turns one step per shot. Goes through armour and bursts where it lands. The blast leaves through the back, so the helicopter does not kick.";
        var info = Own<ScriptableObject>("Gun57mm_Pod", "BlueThunder_RC105_info"); Picture("BT_CannonIcon.png", true, false, true, 512, true);
        Set(info, "weaponIcon", AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/BT_CannonIcon.png"), "weaponName", "RC-105", "shortName", "RC-105", "description", says, "boresight", true, "muzzleVelocity", 520f, "maxSpeed", 520f, "fireInterval", .3f, "pierceDamage", 2100f, "dragCoef", .05f, "blastDamage", 4f, "armorTierEffectiveness", 8f, "massPerRound", 17f, "costPerRound", .002f, "targetRequirements.minRange", 100f, "targetRequirements.minAlignment", 5f, "targetRequirements.maxRange", 1600f, "effectiveness.antiSurface", .6f, "effectiveness.antiAir", 0f);
        var o = Copy("gun_57mm_pod"); o.name = "BlueThunder_RC105"; var gun = o.GetComponentInChildren<Gun>(true);
        foreach (var r in o.GetComponentsInChildren<MeshRenderer>(true)) { var f = r.GetComponent<MeshFilter>(); Object.DestroyImmediate(r); if (f) Object.DestroyImmediate(f); }
        foreach (var a in gun.GetComponents<AudioSource>().Skip(1)) Object.DestroyImmediate(a);
        Draw(Kid(o.transform, "body", Vector3.zero), "cannon"); var drum = Kid(o.transform, "drum", pieces["cannondrum"].pivot); Draw(drum, "cannondrum");
        var muzzle = o.GetComponentsInChildren<Transform>(true).First(t => t.name == "muzzle"); foreach (var p in muzzle.GetComponentsInChildren<ParticleSystem>(true)) Object.DestroyImmediate(p.gameObject); gun.transform.rotation = Quaternion.identity /* the stock pod looks 3 degrees down */; muzzle.position = V(0, -.190f, 1.64f); muzzle.rotation = Quaternion.identity;
        var tank = Copy("MBT"); var big = tank.GetComponentsInChildren<Gun>(true).First(g => g.transform.Find("barrel") || g.name == "MBT_gun"); var from = new SerializedObject(big); var to = new SerializedObject(gun);
        foreach (var n in new[] { "impactEffectGround", "impactEffectConcrete", "impactEffectArmor", "impactEffectWater", "fireSounds", "tracerColor" }) to.CopyFromSerializedProperty(from.FindProperty(n)); to.ApplyModifiedPropertiesWithoutUndo();
        var end = (Transform)Find(from, "muzzles").GetArrayElementAtIndex(0).objectReferenceValue; var puffs = new List<ParticleSystem>(); var list = Find(from, "muzzleParticles");
        foreach (var (name, z, turn, size) in new[] { ("front", 1.64f, 0f, .30f /* more hides the target from the pilot */), ("rear", -1.12f, 180f, .85f) })
        {
            var hold = Kid(o.transform, "blast_" + name, V(0, -.190f, z)); hold.localRotation = Quaternion.Euler(0, turn, 0);
            for (int i = 0; i < list.arraySize; i++)
            {
                var src = (ParticleSystem)list.GetArrayElementAtIndex(i).objectReferenceValue; var at = end.InverseTransformPoint(src.transform.position); var way = Quaternion.Inverse(end.rotation) * src.transform.rotation; var c = Object.Instantiate(src.gameObject, hold); c.name = src.name; c.transform.localPosition = at * size; c.transform.localRotation = way; c.transform.localScale = Vector3.one * size;
                foreach (var q in c.GetComponentsInChildren<ParticleSystem>(true)) { var main = q.main; main.scalingMode = ParticleSystemScalingMode.Hierarchy; main.playOnAwake = false; } foreach (var g in c.GetComponentsInChildren<SetGlobalParticles>(true)) Set(g, "systems", c.GetComponentsInChildren<ParticleSystem>(true).Cast<Object>().ToArray()); /* its list named the tank's own smoke */ puffs.Add(c.GetComponent<ParticleSystem>()); Say($"cannon blast {name}: {src.name} at {at}");
            }
        }
        Object.DestroyImmediate(tank);
        foreach (var c in o.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c); var box = o.AddComponent<BoxCollider>(); box.center = V(0, -.22f, .26f); box.size = V(.28f, .36f, 2.70f);
        Set(gun, "info", info, "tracerRatio", 0, "tracerSize", 5f, "bulletSelfDestruct", 14f, "bulletSpread", .3f, "fireRate", 280f /* below 300 every shot is sent to the other players by itself; the plugin keeps that to one shot per cannon */, "magazineCapacity", 1, "magazines", 5, "reloadTime", 1.6f, "proximityTimer", false, "volume", .9f, "pitch", 1.08f, "pitchVariation", .03f, "recoilTransform", null, "recoilImpulse", 0f, "recoilTravel", 0f, "spinTransform", drum, "spinRate", 120f /* slows from this to nothing in a second: 60 degrees, one chamber */, "heatEnabled", false, "ejectionTransform", null, "muzzleParticles", puffs.Cast<Object>().ToArray());
        foreach (var q in o.GetComponentsInChildren<SetGlobalParticles>(true)) { var live = q.GetComponentsInChildren<ParticleSystem>(true); if (live.Length == 0) Object.DestroyImmediate(q); else Set(q, "systems", live.Cast<Object>().ToArray()); }
        /* the stock pod lists its own renderers for the livery; they are gone, and one empty entry stops the game from setting up any weapon */ Set(o.GetComponent<ColorableMount>(), "colorableRenderers", new Object[0], "skinnableRenderers", new Object[0]);
        var prefab = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_RC105.prefab"); Object.DestroyImmediate(o);
        var m = Own<ScriptableObject>("gun_57mm_pod", "BlueThunder_RC105_mount"); Set(m, "prefab", prefab, "jsonKey", "BlueThunder_RC105", "info", info, "mountName", "RC-105 cannon (6 shells)", "description", says, "ammo", 6, "colorable", false, "emptyMass", 135f, "mass", 237f, "drag", .09f, "emptyDrag", .09f, "RCS", .008f, "emptyRCS", .008f, "emptyCost", .05f); own["cannon"] = m;
    }
    // TD-4: the trigger lets a radar decoy out on a cable and reels it back in (plugin, class TowedDecoy).
    static void Decoys()
    {
        const string says = "A radar decoy on a 60 m cable. Fire lets it out or reels it in. About three out of four radar missiles steer for it instead of you, and the first one to hit it uses it up. It needs height: close to the ground there is no room for the cable.";
        var info = Own<ScriptableObject>("SpecialFlarePod_info", "BlueThunder_Decoy_info"); Picture("BT_DecoyIcon.png", true, false, true, 512, true);
        Set(info, "weaponName", "Towed Decoy", "shortName", "DECOY", "description", says, "costPerRound", .03f, "massPerRound", 0f, "boresight", false, "useWeaponDoors", false, "energy", false, "pierceDamage", 0f, "blastDamage", 0f, "weaponIcon", AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/BT_DecoyIcon.png"));
        var o = Copy("SpecialFlarePod"); o.name = "BlueThunder_DecoyPod"; var pod = o.transform.GetChild(0); Object.DestroyImmediate(pod.GetComponent<MeshRenderer>()); Object.DestroyImmediate(pod.GetComponent<MeshFilter>()); Draw(Kid(o.transform, "body", Vector3.zero), "decoypod"); Draw(Kid(o.transform, "fish", V(0, -.205f, -.52f)), "decoyfish");
        var eject = o.GetComponentInChildren<SpecialFlareEjector>(true); eject.ejectionPoint.SetPositionAndRotation(o.transform.TransformPoint(V(0, -.205f, -.52f)), o.transform.rotation); Set(eject, "info", info, "flarePrefab", null, "ammo", 1);
        var rope = AssetDatabase.LoadAssetAtPath<GameObject>(Mod + "/BlueThunder_Hoist.prefab").GetComponentsInChildren<LineRenderer>(true).First(l => l.name == "WinchPos"); var cable = Kid(o.transform, "cable", Vector3.zero).gameObject.AddComponent<LineRenderer>(); cable.sharedMaterials = rope.sharedMaterials; cable.widthMultiplier = .012f; cable.enabled = false;
        var box = o.AddComponent<BoxCollider>(); box.size = V(.24f, .24f, 1.1f); box.center = V(0, -.205f, .03f);
        var prefab = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_DecoyPod.prefab"); Object.DestroyImmediate(o);
        var m = Own<ScriptableObject>("SpecialFlarePod", "BlueThunder_DecoyPod_mount"); Set(m, "prefab", prefab, "jsonKey", "BlueThunder_DecoyPod", "info", info, "mountName", "Towed Decoy", "description", says, "ammo", 1, "colorable", false, "disabled", false, "dontAutomaticallyAddToEncyclopedia", false, "emptyMass", 45f, "mass", 45f, "drag", .08f, "emptyDrag", .08f, "RCS", .004f, "emptyRCS", .004f, "emptyCost", .02f); own["decoy"] = m;
    }
    static Transform Kid(Transform parent, string name, Vector3 at) { var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = at; return t; }

    // Empty cartridges thrown out with every shot: one more of the effects the game plays each time a gun fires.
    static void Brass(Gun gun, Transform on, Vector3 at, Vector3 way, string piece)
    {
        var o = new GameObject("brass"); keep.Add(o.transform); o.transform.SetParent(on, false); o.transform.SetPositionAndRotation(at, Quaternion.LookRotation(way)); var ps = o.AddComponent<ParticleSystem>(); ps.Stop();
        var m = ps.main; m.duration = .05f; m.loop = false; m.playOnAwake = false; m.startLifetime = 3.5f; m.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 3.4f); m.startSize = 1; m.gravityModifier = 1; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 80; m.startRotation3D = true;
        m.startRotationX = m.startRotationY = m.startRotationZ = new ParticleSystem.MinMaxCurve(0, 6.28f); var e = ps.emission; e.rateOverTime = 0; e.SetBursts(new[] { new ParticleSystem.Burst(0, 1) }); var s = ps.shape; s.shapeType = ParticleSystemShapeType.Cone; s.angle = 9; s.radius = .01f;
        var v = ps.inheritVelocity; v.enabled = true; v.mode = ParticleSystemInheritVelocityMode.Initial; v.curve = 1; var r = ps.rotationOverLifetime; r.enabled = true; r.separateAxes = true; r.x = new ParticleSystem.MinMaxCurve(-14, 14); r.y = new ParticleSystem.MinMaxCurve(-6, 6); r.z = new ParticleSystem.MinMaxCurve(-14, 14);
        var d = o.GetComponent<ParticleSystemRenderer>(); d.renderMode = ParticleSystemRenderMode.Mesh; d.mesh = pieces[piece].mesh; d.sharedMaterial = For(pieces[piece].slots[0]); d.alignment = ParticleSystemRenderSpace.World; d.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var so = new SerializedObject(gun); var a = Find(so, "muzzleParticles"); a.arraySize++; a.GetArrayElementAtIndex(a.arraySize - 1).objectReferenceValue = ps; so.ApplyModifiedPropertiesWithoutUndo();
    }

    // GP-40: the stock fixed 20 mm gun pod with the ground robot's 40 mm grenades in it. The rounds burst beside a selected soft target (a stock fuse);
    // the plugin (class Grenades) gives rounds that hit the ground the same blast.
    static void Grenades40()
    {
        var info = Own<ScriptableObject>("Grenade_40mm", "BlueThunder_GP40_info"); Picture("BT_GP40Icon.png", true, false, true, 512, true);
        Set(info, "weaponIcon", AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/BT_GP40Icon.png"), "weaponName", "GP-40", "shortName", "GP-40", "description", "Pod with a six-barrel 40mm grenade launcher. Slow, lobbed shells that burst beside a selected soft target or where they land. For groups of light vehicles and small buildings.", "boresight", true, "targetRequirements.minRange", 100f, "targetRequirements.minAlignment", 8f, "targetRequirements.maxRange", 1800f, "blastDamage", .5f, "effectiveness.antiSurface", .3f, "effectiveness.antiAir", 0f);
        var o = Copy("gun_20mm_pod"); o.name = "BlueThunder_GP40"; var gun = o.GetComponentInChildren<Gun>(true); var robot = Copy("turret_40mm_grenade"); var from = new SerializedObject(robot.GetComponentInChildren<Gun>(true)); var to = new SerializedObject(gun);
        foreach (var n in new[] { "impactEffectGround", "impactEffectConcrete", "impactEffectArmor", "impactEffectWater", "selfDestructEffect", "fireSounds", "volume", "pitch" }) to.CopyFromSerializedProperty(from.FindProperty(n)); to.ApplyModifiedPropertiesWithoutUndo(); Object.DestroyImmediate(robot);
        foreach (var r in o.GetComponentsInChildren<MeshRenderer>(true)) { var f = r.GetComponent<MeshFilter>(); Object.DestroyImmediate(r); if (f) Object.DestroyImmediate(f); }
        foreach (var a in gun.GetComponents<AudioSource>().Skip(1)) Object.DestroyImmediate(a); // one source: the game plays a shot at a time; two: a loop
        Draw(Kid(o.transform, "body", Vector3.zero), "pod40"); var tubes = Kid(o.transform, "tubes", pieces["tubes40"].pivot); Draw(tubes, "tubes40");
        var muzzle = o.GetComponentsInChildren<Transform>(true).First(t => t.name == "muzzle"); muzzle.position = V(0, pieces["tubes40"].pivot.y, .70f);
        foreach (var c in o.GetComponentsInChildren<CapsuleCollider>(true)) { c.direction = 2; c.radius = .15f; c.height = 1.3f; c.center = c.transform.InverseTransformPoint(V(0, pieces["tubes40"].pivot.y, 0)); }
        Set(gun, "info", info, "tracerRatio", 0, "tracerSize", 1f, "bulletSelfDestruct", 14f, "bulletSpread", 1.6f, "fireRate", 320f /* 300 or less: every shot is sent to the other players by itself and makes all pods fire there */, "magazineCapacity", 60, "proximityTimer", true, "pitchVariation", .05f, "recoilImpulse", 150f, "spinTransform", tubes, "spinRate", 320f);
        Brass(gun, o.transform, V(.02f, pieces["tubes40"].pivot.y - .15f, -.30f), V(.1f, -1, -.1f), "case40");
        var prefab = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_GP40.prefab"); Object.DestroyImmediate(o);
        var mount = Own<ScriptableObject>("gun_20mm_pod", "BlueThunder_GP40_mount"); Set(mount, "prefab", prefab, "jsonKey", "BlueThunder_GP40", "info", info, "mountName", "GP-40 grenades (60 rounds)", "ammo", 60, "colorable", false, "emptyMass", 58f, "mass", 82f, "drag", .08f, "emptyDrag", .08f, "RCS", .006f, "emptyRCS", .006f, "emptyCost", .03f); own["gp40"] = mount;
    }

    // The film's searchlight. The plugin turns it (class Searchlight); without the plugin it just shines ahead and down.
    static void Searchlight()
    {
        var o = new GameObject("BlueThunder_Searchlight"); Draw(Kid(o.transform, "lampmount", V(0, 0, 0)), "lampmount"); var yoke = Kid(o.transform, "lampyoke", V(0, -.235f, .04f)); Draw(yoke, "lampyoke"); var lamp = Kid(yoke, "lamp", Vector3.zero); Draw(lamp, "lamp"); lamp.localRotation = Quaternion.Euler(12, 0, 0);
        var box = o.AddComponent<BoxCollider>(); box.center = V(0, -.2f, 0); box.size = V(.40f, .42f, .40f);
        // the stock landing light whole, glow included, only narrower, further and brighter
        var helo = Copy("AttackHelo1"); var beam = Object.Instantiate(helo.GetComponentsInChildren<Light>(true).First(l => l.transform.name == "spotlight_L_effects").gameObject).transform; Object.DestroyImmediate(helo);
        beam.name = "beam"; beam.SetParent(lamp, false); beam.localPosition = V(0, 0, .36f) /* the glow fades within 30 cm of anything solid */; beam.localRotation = Quaternion.identity; beam.localScale = Vector3.one; beam.gameObject.SetActive(true);
        var light = beam.GetComponent<Light>(); light.enabled = true; light.type = LightType.Spot; light.range = 1800; light.spotAngle = 9; light.innerSpotAngle = 5; light.intensity = 90000; light.shadows = LightShadows.None;
        // the lit lens, in the game's own lit-bulb material; the plugin shows it while the lamp burns
        var lens = Kid(lamp, "lit", V(0, 0, .122f)); lens.gameObject.AddComponent<MeshFilter>().sharedMesh = Disc(.152f); lens.gameObject.AddComponent<MeshRenderer>().sharedMaterial = StockAsset<Material>("Material/gearLight_PLACEHOLDER.mat");
        var prefab = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_Searchlight.prefab"); Object.DestroyImmediate(o);
        var f = Own<ScriptableObject>("ECMPod1", "BlueThunder_Searchlight_mount"); Set(f, "prefab", prefab, "jsonKey", "BlueThunder_Searchlight", "info", null, "mountName", "Searchlight", "description", "Steerable searchlight. Follows the selected target, or shines ahead of the helicopter when nothing is selected.", "ammo", 0, "turret", false, "radar", false, "countermeasure", false, "colorable", false, "emptyMass", 32f, "mass", 32f, "drag", .05f, "emptyDrag", .05f, "emptyCost", .01f, "RCS", .001f, "emptyRCS", .001f); own["searchlight"] = f;
    }

    // Rescue hoist: the game's own cargo hook, which already knows how to pick up a downed pilot, with our winch, cable drum, hook and rescue collar. The plugin turns the drum (class Hoist).
    static void Hoist()
    {
        const string says = "Winch under the belly with a 25 m cable. Select a downed pilot, hover above and fire to lower the hook; fire again to reel them in. Also lifts light cargo.";
        var info = Own<ScriptableObject>("CargoHook_info", "BlueThunder_Hoist_info"); Set(info, "weaponName", "Rescue Hoist", "shortName", "HOIST", "description", says);
        var o = Copy("CargoHook"); o.name = "BlueThunder_Hoist"; T Find1<T>(string n) where T : Component => o.GetComponentsInChildren<T>(true).First(c => c.transform.name == n);
        var hook = Find1<Transform>("hook"); Object.DestroyImmediate(hook.GetComponent<MeshRenderer>()); Object.DestroyImmediate(hook.GetComponent<MeshFilter>()); Find1<Transform>("WinchPos").localPosition = V(0, -.150f, .062f); Find1<Transform>("HookPos").localPosition = V(0, -.150f, .062f);
        Draw(Kid(o.transform, "winch", Vector3.zero), "winch"); Draw(Kid(o.transform, "winchdrum", V(0, -.085f, 0)), "winchdrum"); hook.localPosition = Vector3.zero; hook.localRotation = Quaternion.Euler(-88, 0, 0); hook.localScale = Vector3.one; Draw(Kid(hook, "hoisthook", Vector3.zero), "hook"); var collar = Kid(hook, "collar", Vector3.zero); Draw(collar, "collar"); collar.gameObject.SetActive(false);
        Find1<LineRenderer>("WinchPos").widthMultiplier *= .45f;
        Set(o.GetComponent<Weapon>(), "info", info, "lineMaxLength", 25f, "breakForce", 90000f);
        var prefab = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_Hoist.prefab"); Object.DestroyImmediate(o);
        var f = Own<ScriptableObject>("CargoHook", "BlueThunder_Hoist_mount"); Set(f, "prefab", prefab, "jsonKey", "BlueThunder_Hoist", "info", info, "mountName", "Rescue Hoist", "description", says, "emptyMass", 48f, "mass", 48f, "drag", .03f, "emptyDrag", .03f, "emptyCost", .02f, "RCS", .001f, "emptyRCS", .001f); own["hoist"] = f;
    }

    // Parachute flares. The trigger is the game's airshow flare pod; the plugin flies the flare (class StarShell) and counts the load.
    static void StarShells()
    {
        const string says = "Seven parachute flares. Each climbs ahead of the helicopter, opens and drifts down for 45 seconds, lighting the ground and putting enemies within 450 m of it on the map.";
        var f = new GameObject("BlueThunder_StarShell"); Draw(Kid(f.transform, "body", Vector3.zero), "starshell"); var chute = Kid(f.transform, "chute", Vector3.zero); Draw(chute, "starchute"); chute.gameObject.SetActive(false);
        var show = Copy("SpecialFlare"); var stock = show.GetComponent<SpecialFlare>(); var sparks = stock.listSparks[5]; Object.DestroyImmediate(stock); foreach (Transform k in show.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(k.gameObject);
        show.name = "glow"; show.transform.SetParent(f.transform, false); show.transform.localPosition = V(0, -.30f, 0); show.GetComponent<ParticleSystemRenderer>().sharedMaterial = sparks; var main = show.GetComponent<ParticleSystem>().main; main.startColor = new Color(1, .93f, .74f); main.playOnAwake = false;
        var light = show.GetComponent<Light>(); light.enabled = false; light.type = LightType.Point; light.color = new Color(1, .90f, .70f); light.range = 900; light.intensity = 13000; light.shadows = LightShadows.None;
        var rocket = Copy("Rocket1"); var smoke = rocket.GetComponentsInChildren<Transform>(true).First(t => t.name == "smokeTrail"); Object.DestroyImmediate(smoke.GetComponent<TrailEmitter>()); smoke.SetParent(f.transform, false); smoke.localPosition = Vector3.zero; smoke.gameObject.SetActive(true); Object.DestroyImmediate(rocket);
        var flare = PrefabUtility.SaveAsPrefabAsset(f, Mod + "/BlueThunder_StarShell.prefab"); Object.DestroyImmediate(f);
        var info = Own<ScriptableObject>("SpecialFlarePod_info", "BlueThunder_Star_info"); Picture("BT_StarIcon.png", true, false, true, 512, true); Set(info, "weaponName", "Star Shells", "shortName", "STAR", "description", says, "costPerRound", .002f, "massPerRound", 4f, "useWeaponDoors", false, "energy", false, "pierceDamage", 0f, "blastDamage", 0f, "weaponIcon", AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/BT_StarIcon.png"));
        var o = Copy("SpecialFlarePod"); o.name = "BlueThunder_StarPod"; var pod = o.transform.GetChild(0); Object.DestroyImmediate(pod.GetComponent<MeshRenderer>()); Object.DestroyImmediate(pod.GetComponent<MeshFilter>()); Draw(Kid(o.transform, "body", Vector3.zero), "starpod");
        for (int i = 0; i < 7; i++) Draw(Kid(o.transform, "star_" + i, i == 0 ? V(0, -.215f, .27f) : V(Mathf.Cos((i - 1) * Mathf.PI / 3 + .52f) * .078f, -.215f + Mathf.Sin((i - 1) * Mathf.PI / 3 + .52f) * .078f, .27f)), "starshell");
        var eject = o.GetComponentInChildren<SpecialFlareEjector>(true); eject.ejectionPoint.SetPositionAndRotation(o.transform.TransformPoint(V(0, -.215f, .62f)), o.transform.rotation); /* the stock pod throws backwards */ Set(eject, "info", info, "flarePrefab", flare, "ejectionInterval", 1f, "ejectionVelocityVariance", 0f, "ammo", 7);
        var box = o.AddComponent<CapsuleCollider>(); box.direction = 2; box.radius = .13f; box.height = 1.08f; box.center = V(0, -.215f, .02f);
        var gun = new SerializedObject(AssetDatabase.LoadAssetAtPath<GameObject>(Mod + "/BlueThunder_GP40.prefab").GetComponentInChildren<Gun>(true)); var shot = Find(gun, "fireSounds").GetArrayElementAtIndex(0).objectReferenceValue as AudioClip; var voice = eject.gameObject.AddComponent<AudioSource>(); EditorUtility.CopySerialized(AssetDatabase.LoadAssetAtPath<GameObject>(Mod + "/BlueThunder_GP40.prefab").GetComponentInChildren<AudioSource>(true), voice); voice.clip = shot; voice.playOnAwake = false; voice.loop = false;
        var prefab = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_StarPod.prefab"); Object.DestroyImmediate(o);
        var m = Own<ScriptableObject>("SpecialFlarePod", "BlueThunder_StarPod_mount"); Set(m, "prefab", prefab, "jsonKey", "BlueThunder_StarPod", "info", info, "mountName", "Star Shells x7", "description", says, "ammo", 7, "colorable", false, "disabled", false, "dontAutomaticallyAddToEncyclopedia", false, "emptyMass", 34f, "mass", 62f, "drag", .06f, "emptyDrag", .06f, "RCS", .003f, "emptyRCS", .003f, "emptyCost", .01f); own["star"] = m;
    }

    // Smoke shells. Same trigger as the parachute flares; the plugin (class SmokeShell) flies the shell and keeps the cloud.
    static void SmokeShells()
    {
        const string says = "Eight smoke shells. Each bursts where it lands, or after six seconds, into a cloud 70 metres wide that stands for 45 seconds. Nothing behind it can be seen by eye, laser or heat seeker, on either side. Radar looks straight through.";
        var f = new GameObject("BlueThunder_SmokeShell"); Draw(Kid(f.transform, "body", Vector3.zero), "smokeshell");
        // the rolling dust of a stock explosion, with its own bursts and forces off: the plugin places every puff
        var blast = Copy("explosion_100kg_dusty"); var smoke = blast.GetComponentsInChildren<ParticleSystem>(true).First(t => t.name == "persistentDust"); smoke.transform.SetParent(f.transform, false); smoke.transform.localPosition = Vector3.zero; smoke.name = "smokeTrail"; smoke.gameObject.SetActive(true);
        foreach (var c in smoke.GetComponents<MonoBehaviour>()) Object.DestroyImmediate(c); foreach (Transform c in smoke.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(c.gameObject);
        var run = smoke.main; run.playOnAwake = false; run.loop = true; run.maxParticles = 400; run.stopAction = ParticleSystemStopAction.None; var give = smoke.emission; give.enabled = false; var form = smoke.shape; form.enabled = false; var push = smoke.forceOverLifetime; push.enabled = false; var blow = smoke.externalForces; blow.enabled = false;
        var tint = smoke.colorOverLifetime; var ramp = new Gradient(); ramp.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .05f), new GradientAlphaKey(1, .72f), new GradientAlphaKey(0, 1) }); tint.enabled = true; tint.color = ramp;
        var swell = smoke.sizeOverLifetime; swell.enabled = true; swell.separateAxes = false; swell.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, .35f, 0, 6), new Keyframe(.10f, .80f, 1.5f, 1.5f), new Keyframe(1, 1.2f, .3f, 0)));
        smoke.GetComponent<ParticleSystemRenderer>().maxParticleSize = 2f; Object.DestroyImmediate(blast);
        var shell = PrefabUtility.SaveAsPrefabAsset(f, Mod + "/BlueThunder_SmokeShell.prefab"); Object.DestroyImmediate(f);
        var info = Own<ScriptableObject>("SpecialFlarePod_info", "BlueThunder_Smoke_info"); Picture("BT_SmokeIcon.png", true, false, true, 512, true); Set(info, "weaponName", "Smoke Shells", "shortName", "SMOKE", "description", says, "costPerRound", .002f, "massPerRound", 5f, "boresight", true, "useWeaponDoors", false, "energy", false, "pierceDamage", 0f, "blastDamage", 0f, "weaponIcon", AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/BT_SmokeIcon.png"));
        var o = Copy("SpecialFlarePod"); o.name = "BlueThunder_SmokePod"; var pod = o.transform.GetChild(0); Object.DestroyImmediate(pod.GetComponent<MeshRenderer>()); Object.DestroyImmediate(pod.GetComponent<MeshFilter>()); Draw(Kid(o.transform, "body", Vector3.zero), "smokepod");
        for (int i = 0; i < 8; i++) Draw(Kid(o.transform, "star_" + i, V((i % 4 - 1.5f) * .092f, i < 4 ? -.150f : -.244f, .15f)), "smokeshell");
        var eject = o.GetComponentInChildren<SpecialFlareEjector>(true); eject.ejectionPoint.SetPositionAndRotation(o.transform.TransformPoint(V(0, -.197f, .60f)), o.transform.rotation); Set(eject, "info", info, "flarePrefab", shell, "ejectionInterval", .35f, "ejectionVelocityVariance", 0f, "ammo", 8);
        var box = o.AddComponent<BoxCollider>(); box.size = V(.38f, .20f, .72f); box.center = V(0, -.197f, .0f);
        var from = AssetDatabase.LoadAssetAtPath<GameObject>(Mod + "/BlueThunder_StarPod.prefab").GetComponentInChildren<AudioSource>(true); var voice = eject.gameObject.AddComponent<AudioSource>(); EditorUtility.CopySerialized(from, voice);
        var prefab = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_SmokePod.prefab"); Object.DestroyImmediate(o);
        var m = Own<ScriptableObject>("SpecialFlarePod", "BlueThunder_SmokePod_mount"); Set(m, "prefab", prefab, "jsonKey", "BlueThunder_SmokePod", "info", info, "mountName", "Smoke Shells x8", "description", says, "ammo", 8, "colorable", false, "disabled", false, "dontAutomaticallyAddToEncyclopedia", false, "emptyMass", 38f, "mass", 78f, "drag", .08f, "emptyDrag", .08f, "RCS", .004f, "emptyRCS", .004f, "emptyCost", .01f); own["smoke"] = m;
    }

    // NT-4 Snare: net shells on the same trigger as the smoke shells; the plugin (class SnareShell) flies them, spreads the net and holds what it catches.
    static void Snares() { Snare(false); Snare(true); } // the second one is made of explosive cord and only comes with event content
    static void Snare(bool cord)
    {
        string no = cord ? "SnareCord" : "Snare", label = cord ? "NT-4X Hot Net" : "NT-4 Snare", says = cord ? "Four net shells, and the net is made of explosive cord. It drops over what stands below, comes to rest, and then goes off from one side to the other. Friends under it go with it. Only for missions that allow event content." : "Four net shells. Each opens above the ground and drops a net 18 metres wide. Trucks, launchers and tanks under it can neither drive nor turn their weapons for a minute. It does no damage, and it catches friends as well.";
        var f = new GameObject("BlueThunder_" + no + "Shell"); Draw(Kid(f.transform, "body", Vector3.zero), "snareshell"); var rope = Kid(f.transform, "rope", Vector3.zero); Draw(rope, "snarerope"); rope.gameObject.SetActive(false);
        var from = AssetDatabase.LoadAssetAtPath<GameObject>(Mod + "/BlueThunder_StarPod.prefab").GetComponentInChildren<AudioSource>(true); var pop = f.AddComponent<AudioSource>(); EditorUtility.CopySerialized(from, pop); pop.playOnAwake = false;
        var shell = PrefabUtility.SaveAsPrefabAsset(f, Mod + "/BlueThunder_" + no + "Shell.prefab"); Object.DestroyImmediate(f);
        var info = Own<ScriptableObject>("SpecialFlarePod_info", "BlueThunder_" + no + "_info"); if (!cord) Picture("BT_SnareIcon.png", true, false, true, 512, true); Set(info, "weaponName", label, "shortName", cord ? "HOTNET" : "NET", "description", says, "costPerRound", .004f, "massPerRound", 14f, "boresight", true, "useWeaponDoors", false, "energy", false, "pierceDamage", 0f, "blastDamage", 0f, "weaponIcon", AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/BT_SnareIcon.png"));
        var o = Copy("SpecialFlarePod"); o.name = "BlueThunder_" + no + "Pod"; var pod = o.transform.GetChild(0); Object.DestroyImmediate(pod.GetComponent<MeshRenderer>()); Object.DestroyImmediate(pod.GetComponent<MeshFilter>()); Draw(Kid(o.transform, "body", Vector3.zero), "snarepod");
        for (int i = 0; i < 4; i++) Draw(Kid(o.transform, "star_" + i, V((i % 2 - .5f) * .172f, -.232f + (i < 2 ? .5f : -.5f) * .172f, .20f)), "snareshell");
        var eject = o.GetComponentInChildren<SpecialFlareEjector>(true); eject.ejectionPoint.SetPositionAndRotation(o.transform.TransformPoint(V(0, -.232f, .65f)), o.transform.rotation); Set(eject, "info", info, "flarePrefab", shell, "ejectionInterval", .8f, "ejectionVelocityVariance", 0f, "ammo", 4);
        var box = o.AddComponent<BoxCollider>(); box.size = V(.36f, .36f, .84f); box.center = V(0, -.232f, 0); var voice = eject.gameObject.AddComponent<AudioSource>(); EditorUtility.CopySerialized(from, voice);
        var prefab = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_" + no + "Pod.prefab"); Object.DestroyImmediate(o);
        var m = Own<ScriptableObject>("SpecialFlarePod", "BlueThunder_" + no + "Pod_mount"); Set(m, "prefab", prefab, "jsonKey", "BlueThunder_" + no + "Pod", "isEventContent", cord, "info", info, "mountName", label + " x4", "description", says, "ammo", 4, "colorable", false, "disabled", false, "dontAutomaticallyAddToEncyclopedia", false, "emptyMass", 42f, "mass", 98f, "drag", .09f, "emptyDrag", .09f, "RCS", .006f, "emptyRCS", .006f, "emptyCost", .012f); own[cord ? "hotnet" : "snare"] = m;
    }

    // MP-10: the small stock high-drag bomb made into a mine. Its fuses never go off by themselves; the plugin (class Mine) lets it lie in wait and sets it off.
    static void Mines()
    {
        const string says = "Pod of ten anti-vehicle mines. Fly low and slow and drop them on a road. Each arms itself three seconds after it comes to rest and goes off when an enemy vehicle passes within a few meters. They give up after ten minutes.";
        var def = Own<ScriptableObject>("Bomb_125_HD", "BlueThunder_Mine"); var info = Own<ScriptableObject>("info_bomb_125_HD", "BlueThunder_Mine_info");
        var o = Copy("bomb_125_HD"); o.name = "BlueThunder_Mine"; foreach (var c in o.GetComponentsInChildren<MeshRenderer>(true)) { var f = c.GetComponent<MeshFilter>(); Object.DestroyImmediate(c); if (f) Object.DestroyImmediate(f); } Draw(o.transform, "mine");
        foreach (var c in o.GetComponents<Collider>()) Object.DestroyImmediate(c); var shape = o.AddComponent<BoxCollider>(); shape.center = V(0, -.004f, 0); shape.size = V(.17f, .074f, .17f);
        var seeker = o.GetComponent<MissileSeeker>(); Set(seeker, "armDelay", 1e9f); // the stock seeker blows up any armed bomb that is slow and low
        Set(o.GetComponent<Missile>(), "definition", def, "info", info, "mass", 9f, "finArea", .02f, "torque", 0f, "blastYield", 7f, "pierceDamage", 700f, "impactFuse", false);
        // the bomb's fireball is made for 100 kg; the 10 kg rocket's effects fit a mine
        var small = Copy("Rocket2"); var from = new SerializedObject(small.GetComponent<Missile>()); foreach (var e in new[] { "airEffect", "armorEffect", "terrainEffect", "waterSurfaceEffect", "underwaterEffect" }) Set(o.GetComponent<Missile>(), "warhead." + e, Find(from, "warhead." + e).objectReferenceValue); Object.DestroyImmediate(small);
        var mine = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_Mine.prefab"); Object.DestroyImmediate(o);
        Set(def, "jsonKey", "BlueThunder_Mine", "unitName", "MP-10 Mine", "description", says, "unitPrefab", mine, "length", .19f, "width", .19f, "height", .08f, "value", .01f);
        Picture("BT_MineIcon.png", true, false, true, 512, true); Set(info, "weaponPrefab", mine, "weaponName", "MP-10 Mine", "shortName", "MP-10", "description", says, "fireInterval", .22f, "costPerRound", .012f, "massPerRound", 9f, "blastDamage", 7f, "pierceDamage", 700f, "effectiveness.antiSurface", 0f /* computer pilots leave it alone */, "weaponIcon", AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/BT_MineIcon.png"));

        var pod = new GameObject("BlueThunder_MinePod"); Draw(Kid(pod.transform, "pod", Vector3.zero), "minepod"); var box = pod.AddComponent<BoxCollider>(); box.center = V(0, -.193f, .02f); box.size = V(.42f, .14f, 1.30f); var stock = Copy("bomb_125HD_triple"); var pattern = stock.GetComponentInChildren<MountedMissile>(true);
        for (int i = 0; i < 10; i++) { var t = Kid(pod.transform, "mine" + (i + 1), V((i % 2 * 2 - 1) * .104f, -.232f, .43f - i / 2 * .215f)); Draw(t, "mine"); var w = t.gameObject.AddComponent<MountedMissile>(); EditorUtility.CopySerialized(pattern, w); Set(w, "info", info); }
        Object.DestroyImmediate(stock); var prefab = PrefabUtility.SaveAsPrefabAsset(pod, Mod + "/BlueThunder_MinePod.prefab"); Object.DestroyImmediate(pod);
        var mount = Own<ScriptableObject>("bomb_125HD_triple", "BlueThunder_MinePod_mount"); Set(mount, "prefab", prefab, "jsonKey", "BlueThunder_MinePod", "disabled", false, "dontAutomaticallyAddToEncyclopedia", false, "description", says, "info", info, "mountName", "MP-10 mines x10", "ammo", 10, "colorable", false, "emptyMass", 42f, "mass", 132f, "drag", .09f, "emptyDrag", .09f, "RCS", .005f, "emptyRCS", .005f, "emptyCost", .01f); own["mines"] = mount;
    }

    // BM-6: the same stock bomb again, hung under a balloon as a mine for the air; the plugin (class Drifter) flies it and sets it off.
    static void Drifters()
    {
        const string says = "Six mines for the air. Each falls clear, fills a balloon and hangs at that height, drifting with the wind. It wakes after three seconds and goes off when an enemy aircraft flies past within about 16 meters. After four minutes the balloon gives up.";
        var def = Own<ScriptableObject>("Bomb_125_HD", "BlueThunder_Drifter"); var info = Own<ScriptableObject>("info_bomb_125_HD", "BlueThunder_Drifter_info");
        var o = Copy("bomb_125_HD"); o.name = "BlueThunder_Drifter"; foreach (var c in o.GetComponentsInChildren<MeshRenderer>(true)) { var f = c.GetComponent<MeshFilter>(); Object.DestroyImmediate(c); if (f) Object.DestroyImmediate(f); } Draw(o.transform, "driftercan"); var bal = Kid(o.transform, "balloon", V(0, .125f, 0)); Draw(bal, "drifterballoon");
        foreach (var c in o.GetComponents<Collider>()) Object.DestroyImmediate(c); var shape = o.AddComponent<CapsuleCollider>(); shape.direction = 1; shape.radius = .084f; shape.height = .25f;
        var gas = o.AddComponent<AudioSource>(); gas.clip = Sound("BT_bags"); gas.playOnAwake = false; gas.spatialBlend = 1; gas.volume = .8f; gas.minDistance = 6; gas.maxDistance = 300; gas.dopplerLevel = 0; gas.priority = 110;
        Set(o.GetComponent<MissileSeeker>(), "armDelay", 1e9f);
        Set(o.GetComponent<Missile>(), "definition", def, "info", info, "mass", 11f, "finArea", .02f, "torque", 0f, "blastYield", 32f, "pierceDamage", 60f, "impactFuse", false);
        var small = Copy("Rocket2"); var from = new SerializedObject(small.GetComponent<Missile>()); foreach (var e in new[] { "airEffect", "armorEffect", "terrainEffect", "waterSurfaceEffect", "underwaterEffect" }) Set(o.GetComponent<Missile>(), "warhead." + e, Find(from, "warhead." + e).objectReferenceValue); Object.DestroyImmediate(small);
        var can = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_Drifter.prefab"); Object.DestroyImmediate(o);
        Set(def, "jsonKey", "BlueThunder_Drifter", "unitName", "BM-6 Drifter", "description", says, "unitPrefab", can, "length", .17f, "width", .17f, "height", .26f, "value", .02f);
        Picture("BT_DriftIcon.png", true, false, true, 512, true); Set(info, "weaponPrefab", can, "weaponName", "BM-6 Drifter", "shortName", "BM-6", "description", says, "fireInterval", .5f, "costPerRound", .02f, "massPerRound", 11f, "blastDamage", 32f, "pierceDamage", 60f, "effectiveness.antiSurface", 0f /* computer pilots leave it alone */, "weaponIcon", AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/BT_DriftIcon.png"));

        var pod = new GameObject("BlueThunder_DrifterPod"); Draw(Kid(pod.transform, "pod", Vector3.zero), "drifterpod"); var box = pod.AddComponent<BoxCollider>(); box.center = V(0, -.19f, .015f); box.size = V(.44f, .20f, .90f); var stock = Copy("bomb_125HD_triple"); var pattern = stock.GetComponentInChildren<MountedMissile>(true);
        for (int i = 0; i < 6; i++) { var t = Kid(pod.transform, "drifter" + (i + 1), V((i % 2 * 2 - 1) * .108f, -.262f, (1 - i / 2) * .222f)); Draw(t, "driftercan"); var w = t.gameObject.AddComponent<MountedMissile>(); EditorUtility.CopySerialized(pattern, w); Set(w, "info", info); }
        Object.DestroyImmediate(stock); var prefab = PrefabUtility.SaveAsPrefabAsset(pod, Mod + "/BlueThunder_DrifterPod.prefab"); Object.DestroyImmediate(pod);
        var mount = Own<ScriptableObject>("bomb_125HD_triple", "BlueThunder_DrifterPod_mount"); Set(mount, "prefab", prefab, "jsonKey", "BlueThunder_DrifterPod", "disabled", false, "dontAutomaticallyAddToEncyclopedia", false, "description", says, "info", info, "mountName", "BM-6 Drifter x6", "ammo", 6, "colorable", false, "emptyMass", 40f, "mass", 106f, "drag", .09f, "emptyDrag", .09f, "RCS", .005f, "emptyRCS", .005f, "emptyCost", .01f); own["drifter"] = mount;
    }

    // SG-2: once more the stock bomb with its fuses asleep, with the works of the game's 12.7 mm door gun inside; the plugin (class Sentry) sets it up on the ground and aims it.
    static Transform Canister(Transform parent, Vector3 at)
    {
        var up = Kid(parent, "up", at + V(0, 0, .62f)); up.localRotation = Quaternion.Euler(-90, 0, 0); /* it lies foot first: its own up is the missile's back */ Draw(up, "sentrytrunk");
        for (int i = 0; i < 3; i++) { var turn = Kid(up, "side" + i, Vector3.zero); turn.localRotation = Quaternion.Euler(0, i * 120, 0); Draw(Kid(turn, "leg", pieces["sentryleg"].pivot), "sentryleg"); }
        foreach (var k in new[] { 0, 1 }) { var c = Kid(up, "cover" + k, Vector3.zero); c.localRotation = Quaternion.Euler(0, k * 180, 0); Draw(c, "sentrycover"); } return up;
    }
    static void Sentries()
    {
        const string says = "Two sentry guns. Each comes down on a parachute, stands itself up on three legs and guards the place for ten minutes: it fires its 12.7 mm gun at enemy vehicles, launchers and low aircraft within 900 meters that it can see. Tanks are too thick for it. 240 rounds each.";
        var def = Own<ScriptableObject>("Bomb_125_HD", "BlueThunder_Sentry"); var info = Own<ScriptableObject>("info_bomb_125_HD", "BlueThunder_Sentry_info"); var shot = Own<ScriptableObject>("Gun12.7mm", "BlueThunder_SentryGun_info"); Set(shot, "weaponName", "SG-2 Sentry", "shortName", "SG-2", "description", says);
        var o = Copy("bomb_125_HD"); o.name = "BlueThunder_Sentry"; foreach (var c in o.GetComponentsInChildren<MeshRenderer>(true)) { var f = c.GetComponent<MeshFilter>(); Object.DestroyImmediate(c); if (f) Object.DestroyImmediate(f); }
        var up = Canister(o.transform, Vector3.zero); var head = Kid(up, "head", pieces["sentryhead"].pivot); Draw(head, "sentryhead"); var gun = Kid(head, "gun", pieces["sentrygun"].pivot - pieces["sentryhead"].pivot); Draw(gun, "sentrygun"); gun.localRotation = Quaternion.Euler(-90, 0, 0); var mouth = Kid(gun, "muzzle", V(0, 0, .52f)); var chute = Kid(o.transform, "chute", V(0, 0, -.60f)); Draw(chute, "marlinchute");
        foreach (var c in o.GetComponents<Collider>()) Object.DestroyImmediate(c); var shape = o.AddComponent<CapsuleCollider>(); shape.direction = 2; shape.radius = .11f; shape.height = 1.24f;
        // the door gun's trigger group: what its bullets do and how it sounds
        var door = Copy("turret_12.7mm_door"); var stock = door.GetComponentInChildren<Gun>(true); var from = new SerializedObject(stock); var works = Kid(o.transform, "works", Vector3.zero).gameObject.AddComponent<Gun>(); EditorUtility.CopySerialized(stock, works); Set(works, "info", shot, "ForceServerAuthority", true);
        var to = new SerializedObject(works); foreach (var n in new[] { "muzzles", "muzzleParticles" }) Find(to, n).ClearArray(); foreach (var n in new[] { "reloadSound", "recoilTransform", "attachedUnit", "velocityInherit" }) Find(to, n).objectReferenceValue = null; to.ApplyModifiedPropertiesWithoutUndo();
        foreach (var (n, clip) in new[] { ("fireStart", "start"), ("fireSustained", "loop"), ("fireEnd", "end") }) { var s = Kid(mouth, "sound_" + clip, Vector3.zero).gameObject.AddComponent<AudioSource>(); s.clip = (AudioClip)Find(from, n).objectReferenceValue; s.loop = clip == "loop"; s.playOnAwake = false; s.spatialBlend = 1; s.volume = .7f; s.minDistance = 12; s.maxDistance = 1500; s.dopplerLevel = 0; s.priority = 120; }
        var flash = door.GetComponentsInChildren<Transform>(true).First(t => t.name == "muzzleFlash"); flash.SetParent(mouth, false); flash.localPosition = Vector3.zero; flash.localRotation = Quaternion.identity; Object.DestroyImmediate(door);
        var lamp = Kid(head, "lamp", V(.066f, .13f, .06f)).gameObject.AddComponent<Light>(); lamp.type = LightType.Point; lamp.color = new Color(.3f, 1f, .35f); lamp.range = .5f; lamp.intensity = .12f; lamp.enabled = false;
        Set(o.GetComponent<MissileSeeker>(), "armDelay", 1e9f); Set(o.GetComponent<Missile>(), "definition", def, "info", info, "mass", 62f, "finArea", .02f, "torque", 0f, "blastYield", 1.5f, "pierceDamage", 20f, "impactFuse", false);
        var small = Copy("Rocket2"); var sm = new SerializedObject(small.GetComponent<Missile>()); foreach (var e in new[] { "airEffect", "armorEffect", "terrainEffect", "waterSurfaceEffect", "underwaterEffect" }) Set(o.GetComponent<Missile>(), "warhead." + e, Find(sm, "warhead." + e).objectReferenceValue); Object.DestroyImmediate(small);
        var one = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_Sentry.prefab"); Object.DestroyImmediate(o);
        Set(def, "jsonKey", "BlueThunder_Sentry", "unitName", "SG-2 Sentry", "description", says, "unitPrefab", one, "length", 1.24f, "width", .25f, "height", .25f, "value", .08f);
        Picture("BT_SentryIcon.png", true, false, true, 512, true); Set(info, "weaponPrefab", one, "weaponName", "SG-2 Sentry", "shortName", "SG-2", "description", says, "fireInterval", .8f, "costPerRound", .08f, "massPerRound", 62f, "blastDamage", 1f, "pierceDamage", 20f, "effectiveness.antiSurface", 0f /* computer pilots leave it alone */, "weaponIcon", AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/BT_SentryIcon.png"));

        var pod = new GameObject("BlueThunder_SentryRack"); Draw(Kid(pod.transform, "rack", Vector3.zero), "sentryrack"); var box = pod.AddComponent<BoxCollider>(); box.center = V(0, -.25f, 0); box.size = V(.52f, .24f, 1.24f); var triple = Copy("bomb_125HD_triple"); var pattern = triple.GetComponentInChildren<MountedMissile>(true);
        for (int i = 0; i < 2; i++) { var t = Kid(pod.transform, "sentry" + (i + 1), V(i == 0 ? -.150f : .150f, -.262f, 0)); Canister(t, Vector3.zero); var w = t.gameObject.AddComponent<MountedMissile>(); EditorUtility.CopySerialized(pattern, w); Set(w, "info", info); }
        Object.DestroyImmediate(triple); var prefab = PrefabUtility.SaveAsPrefabAsset(pod, Mod + "/BlueThunder_SentryRack.prefab"); Object.DestroyImmediate(pod);
        var mount = Own<ScriptableObject>("bomb_125HD_triple", "BlueThunder_SentryRack_mount"); Set(mount, "prefab", prefab, "jsonKey", "BlueThunder_SentryRack", "disabled", false, "dontAutomaticallyAddToEncyclopedia", false, "description", says, "info", info, "mountName", "SG-2 Sentry x2", "ammo", 2, "colorable", false, "emptyMass", 22f, "mass", 146f, "drag", .10f, "emptyDrag", .04f, "RCS", .006f, "emptyRCS", .003f, "emptyCost", .01f); own["sentry"] = mount;
    }

    // SK-9: the stock high-drag bomb made into a drum that skips. Its fuses never go off by themselves; the plugin (class Skipper) flies it and sets it off.
    static void Skippers()
    {
        const string says = "Two drum bombs, spun backwards before they drop. Fly low and fast at a ship and let one go a few hundred meters short: it skips across the water, goes off against the hull, or sinks beside it and goes off there. It also bounces along the ground into vehicles and buildings.";
        var def = Own<ScriptableObject>("Bomb_125_HD", "BlueThunder_Skipper"); var info = Own<ScriptableObject>("info_bomb_125_HD", "BlueThunder_Skipper_info");
        var o = Copy("bomb_125_HD"); o.name = "BlueThunder_Skipper"; foreach (var c in o.GetComponentsInChildren<MeshRenderer>(true)) { var f = c.GetComponent<MeshFilter>(); Object.DestroyImmediate(c); if (f) Object.DestroyImmediate(f); } Draw(o.transform, "skipdrum");
        foreach (var c in o.GetComponents<Collider>()) Object.DestroyImmediate(c); var shape = o.AddComponent<CapsuleCollider>(); shape.direction = 0; shape.radius = .185f; shape.height = .40f;
        Set(o.GetComponent<MissileSeeker>(), "armDelay", 1e9f);
        Set(o.GetComponent<Missile>(), "definition", def, "info", info, "mass", 80f, "finArea", .02f, "torque", 0f, "blastYield", 60f, "pierceDamage", 200f, "impactFuse", false);
        var drum = PrefabUtility.SaveAsPrefabAsset(o, Mod + "/BlueThunder_Skipper.prefab"); Object.DestroyImmediate(o);
        Set(def, "jsonKey", "BlueThunder_Skipper", "unitName", "SK-9 Skipper", "description", says, "unitPrefab", drum, "length", .37f, "width", .37f, "height", .37f, "value", .04f);
        Picture("BT_SkipIcon.png", true, false, true, 512, true); Set(info, "weaponPrefab", drum, "weaponName", "SK-9 Skipper", "shortName", "SK-9", "description", says, "fireInterval", .8f, "costPerRound", .04f, "massPerRound", 80f, "blastDamage", 60f, "pierceDamage", 200f, "effectiveness.antiSurface", 0f /* computer pilots leave it alone */, "weaponIcon", AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/BT_SkipIcon.png"));

        var rack = new GameObject("BlueThunder_SkipRack"); Draw(Kid(rack.transform, "rack", Vector3.zero), "skiprack"); var box = rack.AddComponent<BoxCollider>(); box.center = V(0, -.28f, 0); box.size = V(.42f, .40f, .86f); var stock = Copy("bomb_125HD_triple"); var pattern = stock.GetComponentInChildren<MountedMissile>(true);
        for (int i = 0; i < 2; i++) { var t = Kid(rack.transform, "drum" + (i + 1), V(0, -.315f, i == 0 ? .235f : -.235f)); Draw(t, "skipdrum"); var w = t.gameObject.AddComponent<MountedMissile>(); EditorUtility.CopySerialized(pattern, w); Set(w, "info", info); }
        var hum = rack.AddComponent<AudioSource>(); hum.clip = Sound("BT_skip_motor"); hum.loop = true; hum.playOnAwake = false; hum.spatialBlend = 1; hum.volume = .5f; hum.minDistance = 3; hum.maxDistance = 120; hum.dopplerLevel = .3f; hum.priority = 140;
        Object.DestroyImmediate(stock); var prefab = PrefabUtility.SaveAsPrefabAsset(rack, Mod + "/BlueThunder_SkipRack.prefab"); Object.DestroyImmediate(rack);
        var mount = Own<ScriptableObject>("bomb_125HD_triple", "BlueThunder_SkipRack_mount"); Set(mount, "prefab", prefab, "jsonKey", "BlueThunder_SkipRack", "disabled", false, "dontAutomaticallyAddToEncyclopedia", false, "description", says, "info", info, "mountName", "SK-9 Skipper x2", "ammo", 2, "colorable", false, "emptyMass", 34f, "mass", 194f, "drag", .14f, "emptyDrag", .06f, "RCS", .01f, "emptyRCS", .005f, "emptyCost", .01f); own["skipper"] = mount;
    }

    static void Skids(string FAN)
    {
        var from = D(FAN + "/gearHinge_R"); var gears = new List<LandingGear>();
        foreach (var s in new[] { "L", "R" }) foreach (var (end, z) in new[] { ("front", 1.90f), ("rear", -.90f) })
        {
            float x = s == "L" ? -1.23f : 1.23f, /* just outside the skid collider, which the springs would otherwise feel as ground */  travel = .74f, sag = .06f, tipY = -1.395f; var hinge = Object.Instantiate(from.gameObject).transform; hinge.name = "skidspring_" + s + "_" + end; Place(hinge, parts["root"].transform, V(x, -1.23f, z)); Keep(hinge, true);
            var g = hinge.GetComponentInChildren<LandingGear>(true); var so = new SerializedObject(g); Transform At(string f) { var v = Find(so, f).objectReferenceValue; return v is GameObject o ? o.transform : ((Component)v).transform; }
            var body = g.transform; Place(body, hinge, hinge.position); var stop = At("bumpStop"); var hub = At("unsprung"); var axle = At("axle"); var wheel = At("wheels[0]"); var top = V(x, tipY + travel - sag, z); Place(stop, body, top); Place(hub, body, top - V(0, travel - .04f, 0)); Place(axle, body, top); Place(wheel, hub, hub.position);
            foreach (var t in hinge.GetComponentsInChildren<Transform>(true).ToArray()) if (t && t.name.StartsWith("chocks")) Object.DestroyImmediate(t.gameObject);
            foreach (var r in hinge.GetComponentsInChildren<MeshRenderer>(true)) Object.DestroyImmediate(r); foreach (var f in hinge.GetComponentsInChildren<MeshFilter>(true)) Object.DestroyImmediate(f);
            foreach (var r in hinge.GetComponentsInChildren<ParticleSystemRenderer>(true)) near.Add(r); var box = body.GetComponent<BoxCollider>(); box.center = Vector3.zero; box.size = Vector3.one * .06f;
            Put(Find(so, "gearDoors"), new Object[0]); so.ApplyModifiedPropertiesWithoutUndo();
            // the springs push on the heavy fuselage: on the light shoulder their damping overshoots every physics step and throws the nose up
            Set(g, "attachedPart", parts["root"], "extendedDrag", .14f, "suspensionTravel", travel, "springRate", 110000f, "dampingRate", 13500f, "castPoint", stop, "wheelRadius", .30f, "frictionCoef", .9f, "rollingResistance", .5f, "maxCompression", .70f, "mass", 1f, "gearHinge", hinge, "foldDegrees", 1f, "foldSpeed", 1f, "steering", false, "braked", true, "foldVolume", 0f, "latchVolume", 0f, "contactArea", .1f);
            gears.Add(g);
        }
        var gp = root.GetComponent<SetGlobalParticles>(); var gpo = new SerializedObject(gp); var list = Find(gpo, "systems"); var kept = Enumerable.Range(0, list.arraySize).Select(i => list.GetArrayElementAtIndex(i).objectReferenceValue as ParticleSystem).Where(p => p && keep.Contains(p.transform)).Concat(gears.SelectMany(g => g.GetComponentsInChildren<ParticleSystem>(true))).Distinct().ToArray(); Put(list, kept); gpo.ApplyModifiedPropertiesWithoutUndo();
        // the shock struts: the body swings on the belly, the rod stands on the skid's crossbar; the plugin keeps them in line (class Skids)
        foreach (var s in new[] { "L", "R" }) for (int e = 0; e < 2; e++) { Hang($"shockbody_{s}{e}", parts["root"].transform, $"shockbody_{s}{e}", null, false); Hang($"shockrod_{s}{e}", parts["shoulder_" + s].transform.Find("form_skid_" + s), $"shockrod_{s}{e}", null, false); }
        Say("skid springs: " + gears.Count);
    }

    static void Lights(string CF, string FIN)
    {
        var bulb = Ball(.028f);
        void Nav(string at, Transform parent, Vector3 where, string effects, bool showBulb)
        {
            var t = Keep(D(at), true); var fx = D(at + "/" + effects); var turn = fx.rotation; Place(t, parent, where); Place(fx, t, where, turn); foreach (var l in fx.GetComponentsInChildren<Light>(true)) l.transform.position = where;
            var r = t.GetComponent<MeshRenderer>(); t.GetComponent<MeshFilter>().sharedMesh = bulb; r.enabled = showBulb; near.Add(r); foreach (var q in t.GetComponentsInChildren<ParticleSystemRenderer>(true)) near.Add(q);
        }
        Nav("weaponbay_L/wing_L/wingtip_L/navlight_L", parts["weaponbay_L"].transform.Find("cowl_L") /* rides on the engine cover */, V(-.975f, 1.02f, -.30f), "navlight_effects_L", true); Nav("weaponbay_R/wing_R/wingtip_R/navlight_R", parts["weaponbay_R"].transform.Find("cowl_R"), V(.975f, 1.02f, -.30f), "navlight_effects_R", true);
        Nav(FIN + "/taillight", parts["tailfin"].transform, V(0, 3.09f, -7.11f), "taillight_effects", true);
        foreach (var s in new[] { "L", "R" }) 
        {
            // the headlamps in the front of the sponsons; the plugin alone switches them, at night
            float k = s == "L" ? -1 : 1; var look = V(k * .16f, -.03f, 1f).normalized; var at = V(k * .812f, -.412f, 2.215f) + look * .090f;
            Nav($"{CF}/shoulder_{s}/spotlight_{s}", parts["sponson_" + s].transform, at + look * .24f + V(k * .04f, -.02f, 0) /* clear of the window frame, which caught a glint */, $"spotlight_{s}_effects", false);
            var lit = Child("lamplit_" + s, parts["sponson_" + s].transform, at, Quaternion.LookRotation(look)); lit.gameObject.AddComponent<MeshFilter>().sharedMesh = Disc(.050f); var face = lit.gameObject.AddComponent<MeshRenderer>(); face.sharedMaterial = StockAsset<Material>("Material/gearLight_PLACEHOLDER.mat"); face.enabled = false;
        }
        var so = new SerializedObject(root.GetComponent<NavLights>()); var a = Find(so, "navLights");
        for (int i = a.arraySize - 1; i >= 0; i--) { var r = a.GetArrayElementAtIndex(i).FindPropertyRelative("renderer").objectReferenceValue as Renderer; if (r && r.name.StartsWith("spotlight_")) a.DeleteArrayElementAtIndex(i); }
        for (int i = 0; i < a.arraySize; i++) { var e = a.GetArrayElementAtIndex(i); var r = e.FindPropertyRelative("renderer").objectReferenceValue as Renderer; e.FindPropertyRelative("gear").objectReferenceValue = null; if (r) e.FindPropertyRelative("part").objectReferenceValue = r.GetComponentInParent<AeroPart>(true); }
        // formation strips, the stock fighters' glow, on the same switch; one for each section so it goes dark when that breaks off
        var glow = StockAsset<Material>("Material/slimelight_on_PLACEHOLDER.mat");
        foreach (var (part, piece) in new[] { ("tail_M", "slime_boom"), ("tailfin", "slime_fin"), ("endplate_L", "slime_endplate_L"), ("endplate_R", "slime_endplate_R") })
        {
            var strip = Hang(piece, parts[part].transform, piece, null, false); far.Add(strip); int i = a.arraySize++; var e = a.GetArrayElementAtIndex(i); e.FindPropertyRelative("renderer").objectReferenceValue = strip; e.FindPropertyRelative("objects").arraySize = 0; e.FindPropertyRelative("litMaterial").objectReferenceValue = glow; e.FindPropertyRelative("part").objectReferenceValue = parts[part]; e.FindPropertyRelative("gear").objectReferenceValue = null; e.FindPropertyRelative("controlState").enumValueIndex = 1;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }
    // Two seconds that loop exactly: ten blades set at uneven angles, 40 turns a second, so the whine is a cluster of tones and not one siren, over a breath of air.
    static AudioClip Whine()
    {
        const int rate = 44100, n = rate * 2, turns = 40, blades = 10; var x = new double[n]; var rnd = new System.Random(5);
        double[] at = Enumerable.Range(0, blades).Select(i => (i + .16 * Math.Sin(i * 2 * Math.PI * 3 / blades)) / blades).ToArray();
        for (int h = 1; h <= 90; h++)
        {
            double re = 0, im = 0; foreach (var a in at) { re += Math.Cos(2 * Math.PI * h * a); im += Math.Sin(2 * Math.PI * h * a); } double amp = Math.Sqrt(re * re + im * im) / blades / Math.Pow(1 + h / 14.0, 1.6), ph = Math.Atan2(im, re) + h * h * .37;
            for (int i = 0; i < n; i++) x[i] += amp * Math.Sin(2 * Math.PI * h * turns * i / rate - ph);
        }
        // air: noise built from whole cycles, so it loops too, breathing with the blades
        var air = new double[n]; for (int k = 0; k < 260; k++) { int c = (int)(2 * (300 + 2600 * Math.Pow(rnd.NextDouble(), 1.5))); double ph = rnd.NextDouble() * 6.283; for (int i = 0; i < n; i++) air[i] += Math.Sin(2 * Math.PI * c * i / (double)n + ph); }
        for (int i = 0; i < n; i++) x[i] += air[i] * .018 * (1 + .35 * Math.Sin(2 * Math.PI * turns * i / rate));
        double top = x.Max(v => Math.Abs(v)); string path = Art + "/BT_fan.wav";
        using (var w = new BinaryWriter(File.Create(path))) { w.Write("RIFF".ToCharArray()); w.Write(36 + n * 2); w.Write("WAVEfmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16); w.Write("data".ToCharArray()); w.Write(n * 2); foreach (var v in x) w.Write((short)(v / top * 26000)); }
        AssetDatabase.ImportAsset(path); return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }
    static AudioClip Sound(string name)
    {
        var path = Art + "/" + name + ".wav"; File.Copy(Home + "/baked/sounds/" + name + ".wav", Path.Combine(Application.dataPath, "..", path), true); AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var im = (AudioImporter)AssetImporter.GetAtPath(path); var s = im.defaultSampleSettings; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = .8f; s.loadType = name == "BT_takeoff" ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad; im.defaultSampleSettings = s; im.SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }
    // What is still the Chicane's once everything is in place: its engine and rotor sounds, its paint on the lamps, and its names.
    static void OwnTies()
    {
        AudioClip outside = Sound("BT_rotor_out"), inside = Sound("BT_rotor_in"), away = Sound("BT_rotor_far"), turbine = Sound("BT_turbine"), start = Sound("BT_startup"); int n = 0;
        Set(parts["rotorhub"].GetComponent<RotorShaft>(), "exteriorSound", outside, "interiorSound", inside);
        foreach (var a in root.GetComponentsInChildren<AudioSource>(true)) { var was = a.clip ? a.clip.name : ""; var now = was.StartsWith("chicane_exterior") ? outside : was.StartsWith("chicane_distant") ? away : was.StartsWith("chicane_turbine") ? turbine : was.StartsWith("chicane_startup") ? start : null; if (now) { a.clip = now; n++; } }
        Material Coloured(string name, Color c) => Copy(name, "gearLight", "_EmissionColor", Color.black, "_BaseColor", c, "_Smoothness", .92f); Material red = Coloured("BT_LampRed", new Color(.30f, .02f, .02f, 1)), green = Coloured("BT_LampGreen", new Color(.02f, .22f, .07f, 1));
        foreach (var r in root.GetComponentsInChildren<Renderer>(true)) if (r.sharedMaterials.Any(m => m && m.name.StartsWith("AttackHelo1_skin"))) r.sharedMaterials = r.sharedMaterials.Select(m => m && m.name.StartsWith("AttackHelo1_skin") ? (r.name == "navlight_L" ? red : r.name == "navlight_R" ? green : lens) : m).ToArray();
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("attackHelo1_")) t.name = "BT_" + t.name.Substring(12);
        Check(n == 5, $"own sounds on {n} sources, not 5"); Say("own sounds in place");
    }
    static void OwnRecords(AircraftDefinition def, AircraftParameters cfg, string paints, string[] ours)
    {
        Set(def, "WorkshopTag", Title); Set(cfg, "takeoffMusic", Sound("BT_takeoff"));
        foreach (var g in AssetDatabase.FindAssets("t:LiveryData", new[] { paints })) { var at = AssetDatabase.GUIDToAssetPath(g); if (!ours.Contains(Path.GetFileNameWithoutExtension(at))) { Say("removed the donor's paint " + Path.GetFileName(at)); AssetDatabase.DeleteAsset(at); } }
        // a plain symmetric section for the stub wings, fins and tailplane: lift rises evenly to 16 degrees, falls off, then acts like a flat plate
        AnimationCurve Curve(Func<float, float> f) { var c = new AnimationCurve(); for (int d = -180; d <= 180; d += d >= -28 && d < 28 ? 4 : 8) c.AddKey(d * Mathf.Deg2Rad, f(d * Mathf.Deg2Rad)); for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0); return c; }
        float Lift(float a) { float plate = 1.02f * Mathf.Sin(2 * a), smooth = 3.5f * a, t = Mathf.SmoothStep(0, 1, (Mathf.Abs(a) - .24f) / .16f); return Mathf.Abs(a) > 1.2f ? plate * .9f : Mathf.Lerp(smooth, plate, t); }
        var so = new SerializedObject(cfg); var foils = Find(so, "airfoils"); Check(foils.arraySize == 1, "airfoils"); var foil = foils.GetArrayElementAtIndex(0);
        foil.FindPropertyRelative("name").stringValue = "BlueThunder_wing"; foil.FindPropertyRelative("liftCoef").animationCurveValue = Curve(Lift); foil.FindPropertyRelative("dragCoef").animationCurveValue = Curve(a => .013f + 1.0f * Mathf.Pow(Mathf.Sin(a), 2)); so.ApplyModifiedPropertiesWithoutUndo();
    }
    static Mesh Disc(float r)
    {
        const int n = 36; var p = new List<Vector3> { V(0, 0, .008f) }; var ix = new List<int>(); for (int i = 0; i < n; i++) { float a = i * 2 * Mathf.PI / n; p.Add(V(r * Mathf.Cos(a), r * Mathf.Sin(a), 0)); ix.AddRange(new[] { 0, 1 + i, 1 + (i + 1) % n }); }
        var m = new Mesh { name = "BT_lit" }; m.SetVertices(p); m.SetUVs(0, p.Select(q => new Vector2(.5f, .5f)).ToList()); m.SetTriangles(ix, 0); m.RecalculateNormals(); m.RecalculateBounds(); AssetDatabase.AddObjectToAsset(m, Art + "/Meshes.asset"); return m; // faces +Z
    }
    static Mesh Ball(float r)
    {
        var s = GameObject.CreatePrimitive(PrimitiveType.Sphere); var m = Object.Instantiate(s.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(s); m.name = "BT_bulb"; m.vertices = m.vertices.Select(v => v * 2 * r).ToArray(); m.RecalculateBounds(); AssetDatabase.AddObjectToAsset(m, Art + "/Meshes.asset"); return m;
    }

    static void Loose(Aircraft ac)
    {
        Keep(D("UILogicHolder")); D("UILogicHolder").position = V(0, -.8f, 1.6f); Keep(D("contactSparks"), true); near.Add(D("contactSparks").GetComponent<ParticleSystemRenderer>()); Place(Keep(D("helmetCamPoint (1)")), root.transform, V(.35f, .52f, 1.6f));
        foreach (var s in new[] { "L", "R" }) { var t = Keep(D($"weaponbay_{s}/flareEjector{s}")); var q = t.rotation; Place(t, parts["tail_F"].transform, V(s == "L" ? -.42f : .42f, .13f, -1.98f), q); }
        Set(ac, "groundEquipment", new Object[0], "cockpitRenderers", cockpitOnly.ToArray(), "exteriorRenderers", outsideOnly.ToArray());
        Set(root.GetComponent<FlareEjector>(), "ammo", 48);
        Set(root.GetComponent<Rigidbody>(), "m_Mass", 800f);
    }

    static void Prune()
    {
        var gone = root.GetComponentsInChildren<Transform>(true).Where(t => !keep.Contains(t)).ToArray(); int n = gone.Length;
        foreach (var t in gone) if (t) { foreach (Transform c in t.GetComponentsInChildren<Transform>(true)) if (c != t && keep.Contains(c)) throw new Exception("[bt] kept object under a removed one: " + c.name); Object.DestroyImmediate(t.gameObject); }
        foreach (var g in root.GetComponentsInChildren<Gun>(true)) { var m = new SerializedObject(g).FindProperty("muzzleParticles"); for (int i = 0; i < m.arraySize; i++) Check(m.GetArrayElementAtIndex(i).objectReferenceValue != null, g.name + " has lost a muzzle effect"); }
        Say($"removed {n} donor objects, {root.GetComponentsInChildren<Transform>(true).Length} left");
    }
    static void Lod()
    {
        var g = parts["cockpit_R"].GetComponent<LODGroup>(); var was = g.GetLODs(); Check(was.Length == 2, "LOD count"); was[0].renderers = near.Where(r => r).Distinct().ToArray(); was[1].renderers = far.Where(r => r).Distinct().ToArray(); was[0].screenRelativeTransitionHeight = .12f; /* the light model takes over at about 85 m, where its largest error is a quarter of a pixel; the game's own helicopter switches at .04 */ g.SetLODs(was); g.localReferencePoint = V(0, .4f, -1.2f) - g.transform.position; g.size = 11.6f;
        var loose = root.GetComponentsInChildren<Renderer>(true).Except(was[0].renderers).Except(was[1].renderers).Select(r => r.name).ToArray(); long a = Tris(was[0].renderers), b = Tris(was[1].renderers);
        Say($"near {was[0].renderers.Length} renderers {a} triangles, far {was[1].renderers.Length} renderers {b} triangles; outside the LOD group: {string.Join(", ", loose)}");
    }
    static long Tris(IEnumerable<Renderer> rs) => rs.Select(r => r.GetComponent<MeshFilter>()).Where(f => f && f.sharedMesh).Sum(f => (long)f.sharedMesh.triangles.Length / 3);

    // Puts the empty centre of gravity under the mast with the default weapons on, by choosing where the root section's own weight sits.
    static void Balance(AircraftDefinition def)
    {
        float total = 0; var sum = Vector3.zero;
        foreach (var p in parts.Where(p => p.Key != "root")) { float m = new SerializedObject(p.Value).FindProperty("mass").floatValue; total += m; sum += m * p.Value.GetComponent<MeshCollider>().bounds.center; if (!p.Value.gameObject.activeInHierarchy) Say("inactive " + p.Key); }
        foreach (var (at, kg) in new[] { (V(0, -.5f, 3.4f), 200f), (V(0, -.45f, .35f), 494f) }) sum += kg * (at - V(0, .15f, .03f)); // the default gun and pods hang off these sections
        const float whole = 2430; float rootMass = whole - total; Set(parts["root"], "mass", rootMass); var want = V(0, .15f, -.17f); // measured in game this lands about .2 m further forward, just ahead of the mast
         var c = (want * (total + rootMass) - sum) / rootMass; Say($"empty mass {total + rootMass:f0} kg, middle section {rootMass:f0} kg; root weight sits at {c}"); Check(Mathf.Abs(c.z) < 1.7f, "the root section cannot balance the rest");
        var t = Child("centre_of_mass", root.transform, c); Set(parts["root"], "centerOfMass", t);
    }

    // Shells of sections that are not joined to each other push each other apart in the game, so none may overlap.
    static void CheckShells()
    {
        Physics.SyncTransforms(); var joined = new HashSet<(AeroPart, AeroPart)>();
        foreach (var p in parts.Values) { var j = new SerializedObject(p).FindProperty("joints"); for (int i = 0; i < j.arraySize; i++) { var o = (AeroPart)j.GetArrayElementAtIndex(i).FindPropertyRelative("connectedPart").objectReferenceValue; joined.Add((p, o)); joined.Add((o, p)); } }
        var list = parts.ToArray(); int bad = 0;
        for (int a = 0; a < list.Length; a++) for (int b = a + 1; b < list.Length; b++)
        {
            if (joined.Contains((list[a].Value, list[b].Value))) continue; var x = list[a].Value.GetComponent<MeshCollider>(); var y = list[b].Value.GetComponent<MeshCollider>();
            if (Physics.ComputePenetration(x, x.transform.position, x.transform.rotation, y, y.transform.position, y.transform.rotation, out _, out var depth) && depth > .001f) { bad++; Say($"SHELLS OVERLAP {list[a].Key} / {list[b].Key} by {depth:f3} m"); }
        }
        Say($"shell check: {list.Length} sections, {bad} overlapping pairs that are not joined");
    }
    static void Leftovers()
    {
        foreach (var c in root.GetComponentsInChildren<Component>(true))
        {
            if (!c) { Say("MISSING SCRIPT"); continue; }
            var so = new SerializedObject(c); var p = so.GetIterator();
            while (p.Next(true)) if (p.propertyType == SerializedPropertyType.ObjectReference && !p.objectReferenceValue && p.objectReferenceInstanceIDValue != 0 && !p.propertyPath.EndsWith("Sound")) Say($"DEAD REFERENCE {c.name}.{c.GetType().Name}.{p.propertyPath}");
        }
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) { var names = t.Cast<Transform>().GroupBy(k => k.name).Where(k => k.Count() > 1); foreach (var k in names) Say($"SAME NAME {k.Key} under {t.name}"); }
    }

    // ------------------------------------------------------------------ name, loadout, paint list, icons
    static void Describe(AircraftDefinition def, AircraftParameters cfg, GameObject prefab)
    {
        var icon = Picture("BT_Icon.png", true, false, true, 256, true); var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GetAssetPath(icon));
        Set(def, "unitName", Title, "code", "BT-01", "description", "A two-seat police surveillance and attack helicopter with a shrouded tail rotor, a six-barrel gun under the nose and stub wings with three weapon stations a side. The wings come off when nothing hangs on them, and pontoons can be fitted for water landings.", "length", 11.6f, "width", 4.9f, "height", 4.0f, "value", 22f, "mass", 2430f, "radarSize", .012f, "spawnOffset", V(0, 1.415f, .6f), "restRotation", Vector3.zero, "mapIcon", sprite, "aircraftInfo.emptyWeight", 2430f, "aircraftInfo.maxSpeed", 300f, "aircraftInfo.maxWeight", 4200f, "aircraftInfo.maneuverability", 4.5f);
        Set(cfg, "aircraftName", Title, "rankRequired", 1, "DefaultFuelLevel", .6f);
        var so = new SerializedObject(cfg); var m = Find(so, "DefaultPlayerLoadout._mounts"); string[] Both(string[] w) => new[] { w[0], w[1], w[1], w[2], w[2], w[3], w[3], w[4], w[5], null, null }; var std = Both(new[] { "gun_30mmHE_750_turret", "RocketPod1_single", "AGM1_double_compact", "IRMS1_single", null, null }); m.arraySize = std.Length; for (int i = 0; i < std.Length; i++) Find(so, $"DefaultPlayerLoadout._mounts[{i}].WeaponMount").objectReferenceValue = std[i] == null ? null : Mount(std[i]);
        // what computer pilots take off with, one picked at random each time
        var sets = Find(so, "StandardLoadouts"); var jobs = new (string name, float fuel, string[] on)[] { ("Tank hunter", .6f, new[] { "gun_30mmHE_750_turret", "hvr", "AGM1_double_compact", "IRMS1_single", null, null }), ("Patrol", .8f, new[] { "gun_30mmHE_750_turret", "gp40", "AGM1_double_compact", "IRMS1_single", null, null }), ("Rocket strike", .5f, new[] { "gun_30mmHE_750_turret", "hvr", "hvr", null, null, null }), ("Escort", .7f, new[] { "gun_30mmHE_750_turret", "IRMS1_double", "RocketPod1_single", "IRMS1_single", null, null }) };
        for (int j = 0; j < jobs.Length; j++) jobs[j].on = Both(jobs[j].on); sets.arraySize = jobs.Length; for (int j = 0; j < jobs.Length; j++)
        {
            var e = sets.GetArrayElementAtIndex(j); e.FindPropertyRelative("Name").stringValue = jobs[j].name; e.FindPropertyRelative("disabled").boolValue = false; e.FindPropertyRelative("FuelRatio").floatValue = jobs[j].fuel; var on = e.FindPropertyRelative("loadout._mounts"); on.arraySize = jobs[j].on.Length;
            for (int i = 0; i < jobs[j].on.Length; i++) { var q = jobs[j].on[i]; on.GetArrayElementAtIndex(i).FindPropertyRelative("WeaponMount").objectReferenceValue = q == null ? null : own.TryGetValue(q, out var mine) ? mine : Mount(q); }
        }
        // five paints, open to both sides; the first is the one it comes in
        var paints = Find(so, "liveries"); var coats = new (string name, string file, float gloss, Color32 seen)[] { ("Marines Grey", "BT_Marines", .22f, new Color32(126, 130, 134, 255)), ("Midnight Blue", "BT_Livery", .22f, new Color32(33, 47, 76, 255)), ("Night Operations", "BT_Night", .16f, new Color32(36, 38, 42, 255)), ("Desert", "BT_Desert", .16f, new Color32(170, 142, 114, 255)), ("Woodland", "BT_Woodland", .16f, new Color32(82, 82, 60, 255)) };
        Check(paints.arraySize >= 2, "paints"); var first = AssetDatabase.GUIDToAssetPath(paints.GetArrayElementAtIndex(0).FindPropertyRelative("assetReference.m_AssetGUID").stringValue); var folder = System.IO.Path.GetDirectoryName(first).Replace('\\', '/'); while (paints.arraySize < coats.Length) paints.InsertArrayElementAtIndex(paints.arraySize - 1);
        for (int i = 0; i < coats.Length; i++)
        {
            var e = paints.GetArrayElementAtIndex(i); var at = folder + "/" + coats[i].file + ".asset"; if (!AssetDatabase.LoadAssetAtPath<LiveryData>(at)) { Check(AssetDatabase.CopyAsset(first, at), "copy livery " + at); AssetDatabase.ImportAsset(at); }
            var data = AssetDatabase.LoadAssetAtPath<LiveryData>(at); data.Texture = Picture(coats[i].file + ".png"); data.Glossiness = coats[i].gloss; data.Colors = new[] { new LiveryData.TextureColor { Color = coats[i].seen, Count = 1 } }; EditorUtility.SetDirty(data);
            e.FindPropertyRelative("assetReference.m_AssetGUID").stringValue = AssetDatabase.AssetPathToGUID(at); e.FindPropertyRelative("name").stringValue = coats[i].name; e.FindPropertyRelative("faction").objectReferenceValue = null;
        }
        so.ApplyModifiedPropertiesWithoutUndo(); Set(cfg, "StatusDisplay", StatusPanel(cfg)); OwnView(cfg); def.CacheMass(); OwnRecords(def, cfg, folder, coats.Select(c => c.file).ToArray()); EditorUtility.SetDirty(def); Say($"definition mass {def.mass}, paints {paints.arraySize}");
    }

    // our copy of the stock tactical screen, without the scope page: this helicopter has no radar. The clock takes its place until the target camera comes on.
    const string BootEnd = "beep_positive_echo";
    static GameObject ScreenPages(Cockpit cockpit)
    {
        var from = (GameObject)Find(new SerializedObject(cockpit), "tacScreenUIPrefab").objectReferenceValue; var path = Mod + "/Art/BT_TacScreen.prefab"; Check(AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(from), path), "tactical screen copy"); var p = PrefabUtility.LoadPrefabContents(path);
        try
        {
            Transform Page(string n) { var t = p.GetComponentsInChildren<Transform>(true).Single(q => q.name == n); return t; }
            foreach (var t in p.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true)) if (t.text == "R.BAY" || t.text == "L.BAY") t.text = t.text[0] + ".INNER"; else if (t.text == "R.PYLON" || t.text == "L.PYLON") t.text = t.text[0] + ".OUTER";
            Page("Radar").gameObject.SetActive(false); Page("leftButtons").gameObject.SetActive(false);
            var clock = (RectTransform)Page("TimeObject"); clock.anchorMin = clock.anchorMax = clock.pivot = Vector2.one * .5f; clock.anchoredPosition = Vector2.zero; clock.localScale = Vector3.one * 3;
            // Every page is laid out in the shape of the panel it shows on (Displays() in Bake.cs cuts the glass out of these same rectangles).
            void Frame(Transform t) { var i = t.GetComponent<UnityEngine.UI.Image>(); if (i) i.enabled = false; } // the panel's own rim is the frame
            void At(Transform t, float x0, float y0, float x1, float y1, float scale) { var q = (RectTransform)t; q.anchorMin = q.anchorMax = q.pivot = Vector2.one * .5f; q.anchoredPosition = new Vector2((x0 + x1) / 2 - 512, (y0 + y1) / 2 - 256); q.sizeDelta = new Vector2(x1 - x0, y1 - y0) / scale; q.localScale = Vector3.one * scale; q.localRotation = Quaternion.identity; }
            void Put2(Transform t, float x, float y, float scale = 0) { var q = (RectTransform)t; q.anchorMin = q.anchorMax = Vector2.one * .5f; q.pivot = Vector2.one * .5f; q.anchoredPosition = new Vector2(x, y); if (scale > 0) q.localScale = Vector3.one * scale; var x2 = t.GetComponent<TMPro.TextMeshProUGUI>(); if (x2) x2.horizontalAlignment = TMPro.HorizontalAlignmentOptions.Center; }
            void Wide(Transform t, float w) { var q = (RectTransform)t; q.sizeDelta = new Vector2(w, q.sizeDelta.y); }
            clock.localScale = Vector3.one * 5; foreach (var n in new[] { "TargetCam", "LandingCam" }) { var q = (RectTransform)Page(n); q.anchoredPosition = new Vector2(2.5f, -1); q.localScale = new Vector3(1.4f, 381f / 240, 1.4f); q.Find("block1").gameObject.SetActive(false); q.Find("block2").gameObject.SetActive(false); }
            var canvas = Page("MainRight").parent; canvas.Find("Border").gameObject.SetActive(false); canvas.Find("VertDivider").gameObject.SetActive(false);
            var mr = (RectTransform)Page("MainRight"); mr.anchoredPosition = new Vector2(137, 64.5f); Wide(mr, 272); Wide(Page("WeaponPanel"), 491); foreach (var n in new[] { "WeaponPanel", "StatusGauges" }) { Frame(Page(n)); foreach (RectTransform q in Page(n)) if (q.name != "Mass" && q.name != "TWR") q.anchoredPosition = new Vector2(q.anchoredPosition.x * 1.08f, q.anchoredPosition.y); }
            var bfi = Page("BasicFlightInstrument"); At(bfi, 791, 281, 1021, 511, 1.278f); Frame(bfi); Put2(bfi.Find("VerticalLadder"), 62, 0); Put2(bfi.Find("AoAlLadder"), -62, 0); bfi.Find("Horizon").localScale = Vector3.one * .85f; /* the glass has eight sides: what stood in its corners was cut off */ foreach (var (n, x, y) in new[] { ("VerticalLadder/VSI", -11f, 58f), ("AoAlLadder/AoA", 11f, 58f), ("Heading", 0f, 76f), ("RadarAlt", 0f, -76f) }) ((RectTransform)bfi.Find(n)).anchoredPosition = new Vector2(x, y);
            var wp = Page("StatusPanel"); At(wp, 791, 58, 1021, 268, 1.05f); Frame(Page("WeaponCMStatus")); ((RectTransform)Page("WeaponImage")).sizeDelta = new Vector2(120, 60); Wide(Page("EWBarContainer"), 150); Wide(Page("Bar"), 150); var ir = (RectTransform)Page("IRValueText").parent; Wide(ir, 150); ((RectTransform)Page("IRValueText")).anchoredPosition = new Vector2(75, -10); ((RectTransform)Page("EWValueBox")).anchoredPosition = new Vector2(75, -10);
            var tp = Page("TelemetryPanel"); Object.DestroyImmediate(tp.GetComponent<UnityEngine.UI.VerticalLayoutGroup>()); At(tp, 0, 0, 1024, 512, 1);
            void Gauge(Transform g, float x, float y, float scale, float rx, float ry, float rs, float tx, float ty, float ts) { Put2(g, x, y, scale); Put2(g.Find("reading"), rx, ry, rs); Put2(g.Find("Title") ? g.Find("Title") : g.Find("PowerTitle"), tx, ty, ts); }
            foreach (var (n, x0, x1) in new[] { ("TelemetryTurbineL", 4f, 151f), ("TelemetryTurbineR", 155f, 319f) })
            {
                var t = Page(n); At(t, x0, 0, x1, 128, .64f); Frame(t); Put2(t.Find("Title"), -57, 82, .41f); Put2(t.Find("status"), 57, 82, .40f);
                Gauge(t.Find("RPMGauge1"), -57, -12, 1.02f, 0, 68, .65f, 0, -62, .5f); Gauge(t.Find("PowerGauge1"), 57, -12, 1.02f, 0, 68, .65f, 0, -62, .5f);
            }
            var tf = Page("TelemetryTailDuct"); At(tf, 322, 0, 433, 128, .64f); Frame(tf); Put2(tf.Find("Title"), 0, 87, .41f); Put2(tf.Find("status"), 0, -88, .40f);
            Gauge(tf.Find("RPMGauge1"), 39, 37, .74f, -115, 12, .8f, -115, -18, .5f); Gauge(tf.Find("ThrustGauge"), 39, -41, .74f, -115, 12, .8f, -115, -18, .42f);
            // the stock start-up script and its video are not in the project, so a copy of the prefab loses them and the screens never light on a ground start: this one has its own script, and no video
            AudioClip Clip(string n) { var c = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Blueprinter/_donotship/AudioClip/" + n + "_PLACEHOLDER.ogg"); Check(c, n); return c; }
            var boot = ScriptableObject.CreateInstance<BootSequence>(); boot.bootTitleText = "{platform_name} START-UP"; boot.bootSequenceAudio = Clip("boot_start"); boot.bootEndAudio = Clip(BootEnd); boot.screenAnimationType = BootSequence.ScreenAnimationType.PULSE;
            BootSequence.BootSequenceElement Step(BootSequence.BootSequenceElementType t, float d, string x) => new BootSequence.BootSequenceElement { type = t, duration = d, text = x }; var now = BootSequence.BootSequenceElementType.INSTANTANEOUS; var lines = BootSequence.BootSequenceElementType.LINE_BY_LINE;
            boot.sequence = new List<BootSequence.BootSequenceElement> { Step(now, 1, "> POWER ON"), Step(lines, 3, "> MEMORY CHECK OK\n> DISPLAY BUS OK\n> ENGINE SENSORS OK"), Step(now, 1, "{new_line}"), Step(lines, 3, "> CREW: {player_name}\n> AREA: {map_name}\n> UNIT: {faction}"), Step(lines, 4, "{hud_start}> WEAPON BEAMS {hardpoint_status}\n> JAMMER {jammer_status}\n> LASER DESIGNATOR {designator_status}\n> NOSE CAMERA OK"), Step(now, 1, "> READY") };
            AssetDatabase.CreateAsset(boot, Mod + "/Art/BT_BootSequence.asset"); var handler = p.GetComponentInChildren<BootHandler>(true); Set(handler, "bootSequence", boot); ((UnityEngine.UI.RawImage)Find(new SerializedObject(handler), "bootVideoImage").objectReferenceValue).enabled = false;
            OwnFront(p); PrefabUtility.SaveAsPrefabAsset(p, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(p); }
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }
    static GameObject StatusPanel(AircraftParameters cfg)
    {
        var path = Mod + "/Art/BT_StatusDisplay.prefab"; Check(AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(cfg.StatusDisplay), path), "status panel copy"); var p = PrefabUtility.LoadPrefabContents(path);
        try
        {
            Sprite S(string n) { var file = "status/" + n + ".png"; var t = Picture(file, true, false, true, 256, true); return AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GetAssetPath(t)); }
            var show = p.GetComponentInChildren<StatusDisplay>(true); var so = new SerializedObject(show); var back = (UnityEngine.UI.Image)Find(so, "aircraftBackground").objectReferenceValue; var list = Find(so, "statusDisplays"); var old = Enumerable.Range(0, list.arraySize).Select(i => (UnityEngine.UI.Image)list.GetArrayElementAtIndex(i).FindPropertyRelative("partImage").objectReferenceValue).Where(i => i).ToArray();
            Say($"status panel: background {back.rectTransform.rect.size} at {back.rectTransform.anchoredPosition}, {old.Length} part images, first {(old.Length > 0 ? old[0].name + " " + old[0].color : "-")}"); var tint = old.Length > 0 ? old[0].color : new Color(1, 1, 0, 0); float side = Mathf.Max(back.rectTransform.rect.width, back.rectTransform.rect.height);
            foreach (var i in old) if (i != back) Object.DestroyImmediate(i.gameObject); back.sprite = S("all"); back.type = UnityEngine.UI.Image.Type.Simple; back.preserveAspect = true; back.rectTransform.sizeDelta = Vector2.one * side;
            var map = new (string part, string art)[] { ("*", "fuselage"), ("cockpit_R", "cabin"), ("cockpit_F", "noseframe"), ("nose", "sight"), ("turretMount", "turretdrum"), ("canopyframe", "roof"), ("shoulder_L", "skid_L"), ("shoulder_R", "skid_R"), ("engine_L", "engine_L"), ("engine_R", "engine_R"), ("spine", "spine"), ("sponson_L", "sponson_L"), ("sponson_R", "sponson_R"), ("fuselage_R", "fuselage_R"), ("sidepanel_L", "sidepanel_L"), ("sidepanel_R", "sidepanel_R"), ("gunbarrels", "gun"), ("weaponbay_L", "duct_L"), ("weaponbay_R", "duct_R"), ("wing_L", "pod_L"), ("wing_R", "pod_R"), ("tail_F", "tail_F"), ("tail_M", "tail_M"), ("tail_R", "tail_R"), ("tailrotor", "fan_shroud"), ("fan", "fanhub"), ("fin_front", "fin_front"), ("endplate_L", "endplate_L"), ("endplate_R", "endplate_R"), ("tailfin", "fin"), ("elevator_L", "stab_L"), ("elevator_R", "stab_R"), ("rotorhub", "hub_disc") };
            list.arraySize = map.Length; var rootName = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(Load<AircraftDefinition>().unitPrefab));
            for (int i = 0; i < map.Length; i++)
            {
                var o = new GameObject(map[i].part == "*" ? rootName : map[i].part, typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image)) { layer = back.gameObject.layer }; o.transform.SetParent(back.transform, false); var im = o.GetComponent<UnityEngine.UI.Image>(); im.sprite = S(map[i].art); im.color = tint; im.raycastTarget = false; im.rectTransform.anchorMin = im.rectTransform.anchorMax = Vector2.one * .5f; im.rectTransform.sizeDelta = Vector2.one * side; im.rectTransform.anchoredPosition = Vector2.zero;
                var e = list.GetArrayElementAtIndex(i); e.FindPropertyRelative("partImage").objectReferenceValue = im; e.FindPropertyRelative("redStatusThreshold").floatValue = 20;
            }
            so.ApplyModifiedPropertiesWithoutUndo(); PrefabUtility.SaveAsPrefabAsset(p, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(p); }
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    // ------------------------------------------------------------------ package and review pictures
    // Everything that can hang on it and everything that moves, tried against the airframe: lists what passes through what. Reads the finished prefab, changes nothing.
    public static void Clash()
    {
        var o = (GameObject)Object.Instantiate(Load<AircraftDefinition>().unitPrefab); foreach (var c in o.GetComponentsInChildren<Collider>(true)) c.enabled = false; Physics.queriesHitBackfaces = true;
        var body = new Dictionary<Collider, string>(); var from = new Dictionary<Collider, Transform>(); var holder = new GameObject("clash_holder"); foreach (var r in o.GetComponentsInChildren<MeshRenderer>(true)) { var f = r.GetComponent<MeshFilter>(); if (!f || !f.sharedMesh || r.name.EndsWith("_far") || f.sharedMesh.name.EndsWith("_far") || !r.gameObject.activeInHierarchy || f.sharedMesh.name.Contains("blade") || r.name.Contains("blur") || !f.sharedMesh.name.StartsWith("BT_")) continue;
            // on objects of their own: a detailed collider under a moving rigid body is silently dropped
            var g = new GameObject("clash_" + f.sharedMesh.name); g.transform.SetParent(holder.transform); g.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); g.transform.localScale = r.transform.lossyScale; var c = g.AddComponent<MeshCollider>(); c.sharedMesh = f.sharedMesh; body[c] = f.sharedMesh.name.Substring(3); from[c] = r.transform; }
        Physics.SyncTransforms(); int felt = 0; foreach (var c in body.Keys)
        {
            var m = ((MeshCollider)c).sharedMesh; var v = m.vertices; var t = m.triangles; bool ok = false;
            for (int i = 0; i + 2 < t.Length && !ok; i += 3) { var a = c.transform.TransformPoint(v[t[i]]); var b = c.transform.TransformPoint(v[t[i + 1]]); var d = c.transform.TransformPoint(v[t[i + 2]]); var n = Vector3.Cross(b - a, d - a).normalized; if (n == Vector3.zero) continue; ok = Physics.RaycastAll((a + b + d) / 3 + n * .01f, -n, .02f).Any(h => h.collider == c); }
            if (ok) felt++; else Say("CLASH BLIND to " + body[c]);
        }
        Say($"clash self-test: {felt} of {body.Count} parts can be felt"); Say("clash bodies: " + body.Count + "  " + string.Join(" ", body.Values.Distinct()));
        var turned = Quaternion.identity; var about = Vector3.zero;
        void Try(string what, IEnumerable<MeshFilter> parts, Func<string, bool> skip)
        {
            var hits = new Dictionary<string, (int n, Vector3 lo, Vector3 hi)>(); var mine = new HashSet<Transform>(parts.Select(p => p.transform));
            foreach (var f in parts)
            {
                if (!f || !f.sharedMesh) continue; var v = f.sharedMesh.vertices.Select(p => f.transform.TransformPoint(p)).ToArray(); var t = f.sharedMesh.triangles; var seen = new HashSet<(int, int)>();
                for (int i = 0; i < t.Length; i++) { int a = t[i], b = t[i % 3 == 2 ? i - 2 : i + 1]; if (!seen.Add((Mathf.Min(a, b), Mathf.Max(a, b)))) continue; foreach (var h in Physics.RaycastAll(v[a], v[b] - v[a], (v[b] - v[a]).magnitude)) { if (!body.TryGetValue(h.collider, out var n) || mine.Contains(from[h.collider]) || skip(n)) continue; var q = hits.TryGetValue(n, out var e) ? e : (0, h.point, h.point); if (what.StartsWith("turret") && h.point.y < -.3f) Say($"CLASH AT {what}: {f.sharedMesh.name} at {h.point:f3}, at rest {Quaternion.Inverse(turned) * (h.point - about) + about:f3}"); hits[n] = (q.Item1 + 1, Vector3.Min(q.Item2, h.point), Vector3.Max(q.Item3, h.point)); } }
            }
            Say($"CLASH TRIED {what}: {parts.Count()} pieces, {parts.Where(f => f && f.sharedMesh).Sum(f => f.sharedMesh.triangles.Length / 3)} triangles"); foreach (var h in hits.OrderByDescending(h => h.Value.n)) Say($"CLASH {what} through {h.Key}: {h.Value.n} edges, {h.Value.lo:f2} .. {h.Value.hi:f2}");
        }
        int Count(MeshFilter[] parts, Func<string, bool> skip)
        {
            int n = 0; var mine = new HashSet<Transform>(parts.Select(p => p.transform)); foreach (var f in parts) { var v = f.sharedMesh.vertices.Select(p => f.transform.TransformPoint(p)).ToArray(); var t = f.sharedMesh.triangles; for (int i = 0; i < t.Length; i++) { int a = t[i], b = t[i % 3 == 2 ? i - 2 : i + 1]; if (Physics.RaycastAll(v[a], v[b] - v[a], (v[b] - v[a]).magnitude).Any(h => body.TryGetValue(h.collider, out var q) && !mine.Contains(from[h.collider]) && !skip(q))) n++; } } return n;
        }
        var so = new SerializedObject(o.GetComponentInChildren<WeaponManager>(true)); var sets = Find(so, "hardpointSets");
        for (int s = 1; s < sets.arraySize; s++)
        {
            var e = sets.GetArrayElementAtIndex(s); var opts = e.FindPropertyRelative("weaponOptions"); var hp = e.FindPropertyRelative("hardpoints");
            for (int k = 1; k < opts.arraySize; k++) { var m = opts.GetArrayElementAtIndex(k).objectReferenceValue as WeaponMount; if (!m || !m.prefab) continue; for (int i = 0; i < hp.arraySize; i++) { var at = (Transform)hp.GetArrayElementAtIndex(i).FindPropertyRelative("transform").objectReferenceValue; if (at.position.x > .01f) continue; var g = (GameObject)Object.Instantiate((Object)m.prefab, at); Try($"{e.FindPropertyRelative("name").stringValue}: {m.name} at {at.name}", g.GetComponentsInChildren<MeshRenderer>(false).Where(r => r.enabled).Select(r => r.GetComponent<MeshFilter>()).ToArray(), n => n.StartsWith("pod_")); Object.DestroyImmediate(g); } }
        }
        Transform T(string n) => o.GetComponentsInChildren<Transform>(true).First(t => t.name == n); IEnumerable<MeshFilter> F(Transform t) => t.GetComponentsInChildren<MeshFilter>().Where(f => f.name.StartsWith("clash_") == false && !f.name.EndsWith("_far"));
        void Turn(string n, string label, Quaternion[] turns, Func<string, bool> skip) { var t = T(n); var was = t.localRotation; foreach (var q in turns) { t.localRotation = was; var r0 = t.rotation; t.localRotation = was * q; turned = t.rotation * Quaternion.Inverse(r0); about = t.position; Physics.SyncTransforms(); Try($"{label} {q.eulerAngles:f0}", F(t).ToArray(), skip); } t.localRotation = was; Physics.SyncTransforms(); }
        Turn("turret", "turret", new[] { 0f, 8, 15, 22, 30, 37, 45, 60, 75, 90, -8, -15, -22, -30, -37, -45, -60, -75, -90 }.Select(a => Quaternion.Euler(0, a, 0)).ToArray(), n => false);
        Turn("gun", "gun up/down", new[] { -8f, 15, 30, 50 }.Select(a => Quaternion.Euler(a, 0, 0)).ToArray(), n => n.StartsWith("turret"));
        var up = new[] { 0f, 35, 70, 105 }; Turn("gearlid", "gearbox hatch", up.Select(a => Quaternion.Euler(0, 0, a)).ToArray(), n => n.StartsWith("spine")); Turn("shaftlid", "tail shaft cover", up.Select(a => Quaternion.AngleAxis(a, new Vector3(0, -.0625f, 1))).ToArray(), n => n.StartsWith("tail_"));
        foreach (var (s, k) in new[] { ("L", -1f), ("R", 1f) }) Turn("equipdoor_" + s, "equipment door " + s, new[] { 0f, 30, 60, 100 }.Select(a => Quaternion.AngleAxis(k * a, new Vector3(k * .105f, 0, 1))).ToArray(), n => n.StartsWith("tail_")); foreach (var (s, k) in new[] { ("L", -1f), ("R", 1f) }) { Turn("oxydoor_" + s, "oxygen door " + s, new[] { 0f, 30, 65 }.Select(a => Quaternion.AngleAxis(k * a, new Vector3(k * .1322f, 0, 1))).ToArray(), n => n.StartsWith("fuselage_R")); Turn("batdoor_" + s, "battery door " + s, new[] { 0f, 30, 60, 100 }.Select(a => Quaternion.AngleAxis(k * a, new Vector3(k * .1019f, 0, 1))).ToArray(), n => n.StartsWith("tail_")); }
        foreach (var (s, k) in new[] { ("L", 1f), ("R", -1f) }) { Turn("doorhinge_" + s, "door " + s, new[] { 0f, 20, 40, 62 }.Select(a => Quaternion.Euler(k * a, 0, 0)).ToArray(), n => n.StartsWith("handle")); foreach (int i in new[] { 1, 2 }) Turn($"baydoor{i}_" + s, $"bay door {i} {s}", new[] { 0f, 30, 60, 92 }.Select(a => Quaternion.Euler(0, 0, -k * a)).ToArray(), n => n.StartsWith("sponson")); Turn("cowl_" + s, "engine cover " + s, new[] { 0f, 30, 60, 100 }.Select(a => Quaternion.Euler(0, 0, -k * a)).ToArray(), n => n.StartsWith("engine")); Turn("ear_arm_" + s, "microphone " + s, new[] { 0f, .5f, 1f }.Select(a => Quaternion.Euler(0, k * 110f * a, 0)).ToArray(), n => false);
            foreach (var f in new[] { "flap1_", "flap2_" }) Turn(f + s, "flap " + f + s, new[] { 0f, 15, 30, 37 }.Select(a => Quaternion.AngleAxis(a, new Vector3(1, .0122f * k, -.058f * k))).ToArray(), n => false);
            Turn("rudder_" + s, "rudder " + s, new[] { 0f, 10, 20, -10, -20 }.Select(a => Quaternion.AngleAxis(a, new Vector3(.2243f * k, 1, -.3206f))).ToArray(), n => false); }
        // where the door hinge would have to sit to swing clear
        { var t = T("doorhinge_L"); var p0 = t.position; var r0 = t.rotation; var lr = t.localRotation; var set = F(t).ToArray(); var res = new List<(int, string)>();
          foreach (var dx in new[] { -.06f, -.03f, 0f, .03f, .06f, .09f }) foreach (var dz in new[] { -.06f, -.03f, 0f, .03f, .06f, .09f, .12f })
          {
              int sum = 0; string by = ""; var piv = p0 + new Vector3(-dx, 0, dz); foreach (var a in new[] { 10f, 20f, 40f, 62f }) { t.localRotation = lr * Quaternion.Euler(a, 0, 0); var turn = t.rotation * Quaternion.Inverse(r0); t.position = piv + turn * (p0 - piv); int n = Count(set, q => q.StartsWith("handle") || q.StartsWith("door")); sum += n; by += " " + n; } t.localRotation = lr; t.position = p0; res.Add((sum, $"out {dx:f2} ahead {dz:f2}: {sum} ({by} )"));
          }
          foreach (var r in res.OrderBy(r => r.Item1).Take(12)) Say("HINGE " + r.Item2); Say("HINGE now " + res.First(r => r.Item2.StartsWith("out 0.00 ahead 0.00")).Item2); }
        Object.DestroyImmediate(o); Object.DestroyImmediate(holder); Say("CLASH DONE");
    }
    public static void All() { Make(); Shots(); Pack(); }
    public static void Pack()
    {
        var was = Bridge.Args; Bridge.Args = new[] { "", "-bpMod", "BlueThunder", "-bpOut", Home + "/next", "-bpDisplayName", Title };
        try { Directory.CreateDirectory("BlueprinterCache/Assetbundles"); BlueprinterBatchTool.BlueprinterBatch.BuildMod(); } finally { Bridge.Args = was; }
    }
    public static void Shots()
    {
        var prefab = Load<AircraftDefinition>().unitPrefab; var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene(); Directory.CreateDirectory(Home + "/shots");
        try
        {
            var o = (GameObject)Object.Instantiate(prefab, scene) ; foreach (var g in o.GetComponentsInChildren<LODGroup>(true)) g.enabled = false; Fit(o); foreach (var r in o.GetComponentsInChildren<Renderer>(true)) if (r.name.EndsWith("_far") || r is ParticleSystemRenderer) r.enabled = false;
            // plain materials: stock shaders are only stand-ins inside the editor
            var lit = Shader.Find("Universal Render Pipeline/Lit"); var paint = new Material(lit); paint.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "/BT_Marines.png")); foreach (var r in o.GetComponentsInChildren<Renderer>(true)) r.sharedMaterials = r.sharedMaterials.Select(m => m && m.name == "BT_Skin" ? paint : m).ToArray();
            var sun = new GameObject("sun").AddComponent<Light>(); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(sun.gameObject, scene); sun.type = LightType.Directional; sun.intensity = 1.6f; sun.transform.rotation = Quaternion.Euler(42, 140, 0); var fill = Object.Instantiate(sun); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fill.gameObject, scene); fill.intensity = .7f; fill.transform.rotation = Quaternion.Euler(10, -60, 0);
            var cam = new GameObject("cam").AddComponent<Camera>(); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cam.gameObject, scene); cam.scene = scene; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.55f, .62f, .7f); cam.nearClipPlane = .05f; cam.farClipPlane = 200;
            foreach (var (n, from, to, fov) in new[] { ("front", V(-6, 1.6f, 9), V(0, .3f, .3f), 45f), ("side", V(-14, .8f, -1.2f), V(0, .7f, -1.2f), 45f), ("rear", V(7, 2.5f, -11), V(0, .7f, -1.5f), 45f), ("top", V(0, 18, -1.2f), V(0, 0, -1.19f), 45f), ("eye", V(.35f, .52f, 1.6f), V(.3f, .3f, 3), 70f), ("low", V(-5, -1.0f, 5), V(0, -.5f, .3f), 32f), ("ahead", V(0, 0, 14), V(0, 0, 0), 24f), ("under", V(-3, -6, 2), V(0, -.5f, .2f), 40f) })
            {
                var rt = new RenderTexture(1280, 800, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; cam.fieldOfView = fov; cam.transform.position = from; cam.transform.LookAt(to, n == "top" ? Vector3.forward : Vector3.up); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; var t = new Texture2D(1280, 800, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); File.WriteAllBytes($"{Home}/shots/{n}.png", t.EncodeToPNG()); RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt);
            }
        }
        finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }
        Say("SHOTS DONE");
    }
}
