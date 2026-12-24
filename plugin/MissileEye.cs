using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// The front side monitor shows the view from the nose of the missile the player fired last, and snow for a moment when it is gone. Then the monitor goes back to its normal page.
// In whisper mode, with no missile in the air, it shows what the camera on the right arm looks at.
// Only in the cockpit of the player's own helicopter; nothing is sent.
public class MissileEye : MonoBehaviour
{
    const float SnowTime = .8f, Ready = .25f; const int W = 448, H = 330;
    static readonly HashSet<string> blind = new HashSet<string> { "BlueThunder_Skipper", "BlueThunder_Torch", "BlueThunder_Zipper", "BlueThunder_Monarch", "BlueThunder_MonarchMine", "BlueThunder_Mine", "BlueThunder_Drifter", "BlueThunder_Sentry" }; // things that fall or roll carry no camera
    Aircraft aircraft; Renderer pic, marks, tac; Camera cam; Volume volume; ColorAdjustments tones; RenderTexture rt; Texture2D snow; Material screen; string[] slots; readonly List<Missile> fired = new List<Missile>(); Missile on; float gone = -9, since, wide = 20f; bool broken, spying; Ears ears; bool Spying => ears != null && ears.Watching && GameManager.IsLocalAircraft(aircraft);

    void Awake()
    {
        aircraft = GetComponent<Aircraft>(); var all = GetComponentsInChildren<Renderer>(true); pic = all.FirstOrDefault(r => r.name == "eyepic"); marks = all.FirstOrDefault(r => r.name == "eyemarks"); tac = all.FirstOrDefault(r => r.name == "tacScreen");
        if (pic == null || marks == null || tac == null) { BlueThunderPlugin.Log.LogWarning("missile eye: no monitor"); enabled = false; return; } pic.enabled = marks.enabled = false; aircraft.onRegisterMissile += Fired;
    }
    void OnDestroy() { if (aircraft != null) aircraft.onRegisterMissile -= Fired; if (cam != null) Destroy(cam.transform.root == transform.root ? cam.gameObject : cam.gameObject); if (rt != null) { rt.Release(); Destroy(rt); } if (snow != null) Destroy(snow); if (screen != null) Destroy(screen); }
    void Fired(Missile m) { if (broken || m == null || !GameManager.IsLocalAircraft(aircraft) || m.definition != null && blind.Contains(m.definition.jsonKey)) return; fired.Add(m); }

    bool Build()
    {
        if (cam != null) return true; var made = Instantiate(GameAssets.i.targetCam, Datum.origin); var cams = made.GetComponentsInChildren<Camera>(); cam = cams[0]; foreach (var c in cams) c.enabled = false; volume = cam.GetComponentInChildren<Volume>(); if (volume == null || !volume.profile.TryGet(out tones)) { broken = true; Destroy(made); cam = null; BlueThunderPlugin.Log.LogWarning("missile eye: no camera"); return false; }
        cam.GetUniversalAdditionalCameraData()?.cameraStack?.Clear(); rt = new RenderTexture(W, H, 24, RenderTextureFormat.DefaultHDR) { name = "bt_missile_eye" }; cam.targetTexture = rt; cam.nearClipPlane = .2f; cam.farClipPlane = 30000f; cam.fieldOfView = 42f;
        snow = new Texture2D(112, 82, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat }; var px = new Color32[112 * 82]; var rnd = new System.Random(9); for (int i = 0; i < px.Length; i++) { byte v = (byte)(rnd.NextDouble() < .5 ? rnd.Next(10, 60) : rnd.Next(60, 210)); px[i] = new Color32(v, v, v, 255); } snow.SetPixels32(px); snow.Apply();
        screen = new Material(tac.sharedMaterial); slots = screen.GetTexturePropertyNames().Where(n => screen.GetTexture(n) is RenderTexture).ToArray(); if (slots.Length == 0) slots = screen.GetTexturePropertyNames().Where(n => screen.GetTexture(n) != null).ToArray(); pic.sharedMaterial = screen; BlueThunderPlugin.Log.LogInfo($"missile eye: screen takes {string.Join(" ", slots)}"); return slots.Length > 0;
    }
    static bool Flying(Missile m) => m != null && !m.disabled;

    void LateUpdate()
    {
        if (ears == null) ears = GetComponent<Ears>(); bool spy = Spying; if (fired.Count == 0 && on is null && Time.time > gone + SnowTime && !spy) { spying = false; if (pic.enabled) Off(); return; }
        if (aircraft.disabled) { Off(); fired.Clear(); on = null; enabled = false; return; }
        if (!(on is null) && !Flying(on)) { BlueThunderPlugin.Log.LogInfo($"missile eye: picture lost after {Time.time - since:f1} s"); on = null; gone = Time.time; }
        fired.RemoveAll(m => !Flying(m)); var last = fired.Count > 0 ? fired[fired.Count - 1] : null;
        if (last != null && last != on && (on is null ? Time.time > gone + SnowTime : true) && last.timeSinceSpawn > Ready) { on = last; since = Time.time; BlueThunderPlugin.Log.LogInfo($"missile eye: watching from {(on.definition != null ? on.definition.unitName : on.name)}"); }
        bool snowing = on is null && Time.time < gone + SnowTime; if (on is null && !snowing && !spy) { Off(); return; } bool now = on is null && !snowing; if (now != spying) { spying = now; if (now) BlueThunderPlugin.Log.LogInfo("side monitor: camera picture"); }
        var view = SceneSingleton<CameraStateManager>.i; bool inside = view != null && view.currentState == view.cockpitState; if (!inside || !Build()) { if (cam != null) cam.enabled = false; pic.enabled = marks.enabled = false; return; }
        pic.enabled = true; marks.enabled = !snowing; Show(snowing ? (Texture)snow : rt, snowing ? new Vector2(Random.value, Random.value) : Vector2.zero); screen.SetColor("_EmissionColor", tac.sharedMaterial.GetColor("_EmissionColor"));
        if (snowing) { cam.enabled = false; volume.enabled = false; return; }
        if (on is null)
        {
            var eye = ears.Lens; var see = eye.forward; float want = 20f; if (ears.Seen != null) { var to = ears.Seen.transform.position + Vector3.up - eye.position; if (Vector3.Angle(to, see) < 4f) { see = to.normalized; want = Mathf.Clamp(Mathf.Max(ears.Seen.definition.length, 6f) * 3.2f / to.magnitude * Mathf.Rad2Deg, .35f, 20f); } }
            wide *= Mathf.Pow(want / wide, 1 - Mathf.Exp(-3f * Time.deltaTime)); cam.fieldOfView = wide; cam.transform.SetPositionAndRotation(eye.position - transform.up * .1f + see * .25f, Quaternion.LookRotation(see, Vector3.up)); Tone(); return;
        }
        cam.fieldOfView = 42f; wide = 20f; var t = on.transform; float nose = (on.definition != null ? on.definition.length : 2f) * .5f + .25f; var ahead = t.forward; cam.transform.SetPositionAndRotation(t.position + ahead * nose, Quaternion.LookRotation(ahead, Mathf.Abs(ahead.y) > .97f ? t.up : Vector3.up));
        Tone();
    }
    void Tone()
    {
        volume.enabled = true; float light = NetworkSceneSingleton<LevelInfo>.i.GetAmbientLight(), bright = Mathf.InverseLerp(.02f, .4f, light), hour = NetworkSceneSingleton<LevelInfo>.i.timeOfDay; bool night = hour < 6f || hour > 18f; // the same tones as the game's own target camera, which share one set of dials
        tones.saturation.overrideState = night; tones.postExposure.value = night ? Mathf.Lerp(3f, -.5f, bright) : Mathf.Lerp(.5f, -1f, bright); tones.contrast.value = night ? 1f : 5f;
        cam.enabled = (Time.frameCount & 1) == 0; // every other frame is plenty for a small monitor
    }
    void Show(Texture x, Vector2 at) { foreach (var n in slots) { screen.SetTexture(n, x); screen.SetTextureOffset(n, at); } }
    void Off() { if (cam != null) cam.enabled = false; if (volume != null) volume.enabled = false; pic.enabled = marks.enabled = false; }
}
