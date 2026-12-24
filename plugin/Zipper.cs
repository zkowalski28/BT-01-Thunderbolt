using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

// The LC-9 Zipper. One of the game's own bombs with a rocket motor: the host pushes it forward for a second, and it drags a cord of explosive behind it.
// Where the rocket comes down the cord settles on the ground and goes off from one end to the other. The landing reaches every player through the game, and everyone lays and blows their own cord; only the host's hurts.
public class Zipper : MonoBehaviour
{
    const float Wait = .22f, Burn = 1.0f, Push = 72f, Lift = 7f;
    public const float Gap = 3f, Clear = 12f; public const int Most = 31; const float Far = Clear + Gap * (Most - 1); /* the cord is made fast at the launching place: when it has run out it stops the rocket */
    Missile missile; float age; Vector3 way, start; bool out_; ParticleSystem fire; LineRenderer line; readonly List<Vector3> cord = new List<Vector3>(); // in the world's own frame, so that a shift of the origin does not matter
    void Awake() { missile = GetComponent<Missile>(); fire = GetComponentInChildren<ParticleSystem>(true); line = GetComponentInChildren<LineRenderer>(true); start = Datum.origin.InverseTransformPoint(transform.position); }
    void FixedUpdate()
    {
        if (missile == null || missile.disabled || missile.rb == null) return; float dt = Time.fixedDeltaTime; age += dt;
        if (way == Vector3.zero) { way = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized; way = Quaternion.AngleAxis(-Lift, Vector3.Cross(Vector3.up, way)) * way; }
        bool burning = age > Wait && age < Wait + Burn; if (fire != null) { if (burning && !fire.isPlaying) fire.Play(true); else if (!burning && fire.isPlaying) fire.Stop(true, ParticleSystemStopBehavior.StopEmitting); }
        var here = Datum.origin.InverseTransformPoint(transform.position); for (int i = 0; i < cord.Count; i++) cord[i] += Vector3.down * (3.5f * dt); // the slack hangs lower and lower
        var gone = here - start; gone.y = 0; if (cord.Count < Most && gone.magnitude > Clear && (cord.Count == 0 || Flat(here - cord[cord.Count - 1]) >= Gap)) cord.Add(here);
        if (!NetworkManagerNuclearOption.i.Server.Active) return;
        if (burning && gone.magnitude < Far) missile.rb.linearVelocity += way * (Push * dt);
        var v = missile.rb.linearVelocity; if (gone.magnitude > Far) { v = new Vector3(v.x * Mathf.Exp(-9f * dt), v.y, v.z * Mathf.Exp(-9f * dt)); missile.rb.linearVelocity = v; } if (v.sqrMagnitude > 100f) { missile.rb.angularVelocity = Vector3.zero; missile.rb.MoveRotation(Quaternion.RotateTowards(missile.rb.rotation, Quaternion.LookRotation(v), 160f * dt)); }
    }
    static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    void LateUpdate()
    {
        if (line == null) return; bool show = !missile.disabled && cord.Count > 0; if (line.enabled != show) line.enabled = show; if (!show) return;
        line.positionCount = cord.Count + 1; for (int i = 0; i < cord.Count; i++) line.SetPosition(i, Datum.origin.TransformPoint(cord[i])); line.SetPosition(cord.Count, transform.position - transform.forward * .75f);
    }
    public void Land(Missile.Warhead warhead) { if (out_) return; out_ = true; if (line != null) line.enabled = false; Cord.Lay(cord, line, warhead, missile.ownerID); }
}

public class Cord : MonoBehaviour
{
    const float Yield = 12f, Run = 240f /* metres a second along the cord, slow enough to see it go */;
    static readonly AccessTools.FieldRef<Missile.Warhead, GameObject> ground = AccessTools.FieldRefAccess<Missile.Warhead, GameObject>("terrainEffect"), splash = AccessTools.FieldRefAccess<Missile.Warhead, GameObject>("waterSurfaceEffect");
    float closest = 1e9f; Vector3[] at, floor, up; bool[] wet; LineRenderer line; GameObject bang, wash; PersistentID dealer; float age, lit = -1; int done, mines;
    public static void Lay(List<Vector3> points, LineRenderer like, Missile.Warhead warhead, PersistentID dealer)
    {
        if (points.Count < 2) { BlueThunderPlugin.Log.LogInfo("zipper: no cord out"); return; }
        var c = new GameObject("BlueThunder_Cord").AddComponent<Cord>(); c.transform.SetParent(Datum.origin, false); c.dealer = dealer; c.bang = ground(warhead); c.wash = splash(warhead); int n = points.Count; c.at = points.ToArray(); c.floor = new Vector3[n]; c.up = new Vector3[n]; c.wet = new bool[n]; float long_ = 0;
        for (int i = 0; i < n; i++)
        {
            var p = Datum.origin.TransformPoint(points[i]); var sea = WaterManager.GetPositionOnWater(p); c.up[i] = Vector3.up;
            if (Physics.Raycast(p + Vector3.up * 8f, Vector3.down, out var hit, 400f, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore) && hit.point.y > sea.y) { p = hit.point + hit.normal * .04f; c.up[i] = hit.normal; } else { p = sea; c.wet[i] = true; }
            c.floor[i] = Datum.origin.InverseTransformPoint(p); if (i > 0) long_ += (c.floor[i] - c.floor[i - 1]).magnitude;
        }
        var l = c.line = c.gameObject.AddComponent<LineRenderer>(); if (like != null) { l.sharedMaterials = like.sharedMaterials; l.widthMultiplier = like.widthMultiplier; } l.useWorldSpace = false; l.positionCount = n; l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; l.SetPositions(c.at);
        BlueThunderPlugin.Log.LogInfo($"zipper cord down: {long_:f0} m");
    }
    void Update()
    {
        age += Time.deltaTime; int n = at.Length;
        if (lit < 0)
        {
            bool all = true; for (int i = 0; i < n; i++) { at[i] = new Vector3(Mathf.Lerp(at[i].x, floor[i].x, .2f), Mathf.Max(at[i].y - (4f + 12f * age) * Time.deltaTime, floor[i].y), Mathf.Lerp(at[i].z, floor[i].z, .2f)); if (at[i].y > floor[i].y + .01f) all = false; } line.SetPositions(at);
            if (all && age > .7f || age > 4f) lit = age; return;
        }
        bool host = NetworkManagerNuclearOption.i.Server.Active; int to = Mathf.Min(n, 1 + (int)((age - lit) * Run / Zipper.Gap));
        for (; done < to; done++)
        {
            var p = transform.TransformPoint(floor[done]); if (done % 2 == 0) { var e = wet[done] ? wash : bang; if (e != null) { var o = Instantiate(e, Datum.origin); o.transform.SetPositionAndRotation(p, wet[done] ? Quaternion.identity : Quaternion.LookRotation(up[done])); Destroy(o, 30f); } }
            if (!host) continue; foreach (var m in new List<Mine>(Mine.All)) if (m != null) { float far = (m.transform.position - p).magnitude; closest = Mathf.Min(closest, far); if (far < 8f && m.Sweep()) mines++; }
            if (done % 2 == 0) DamageEffects.BlastFrag(Yield, p + Vector3.up * .5f, dealer, PersistentID.None);
        }
        if (done < n) { line.positionCount = n - done; for (int i = done; i < n; i++) line.SetPosition(i - done, floor[i]); return; }
        BlueThunderPlugin.Log.LogInfo($"zipper cord gone off: {n} points" + (host ? $", {mines} mines cleared" + (closest < 1e8f ? $", nearest {closest:f1} m" : "") : "")); Destroy(gameObject);
    }
}

[HarmonyPatch]
static class ZipperPatches
{
    static readonly AccessTools.FieldRef<Missile, Missile.Warhead> warhead = AccessTools.FieldRefAccess<Missile, Missile.Warhead>("warhead");
    [HarmonyPostfix, HarmonyPatch(typeof(Missile), nameof(Missile.Awake))]
    static void Woken(Missile __instance) { if (__instance.definition != null && __instance.definition.jsonKey == "BlueThunder_Zipper") __instance.gameObject.AddComponent<Zipper>(); }
    // the rocket itself carries nothing that explodes
    [HarmonyPrefix, HarmonyPatch(typeof(Missile), "UserCode_RpcDetonate_897349600")]
    static void Burst(Missile __instance, ref bool armed) { if (!__instance.TryGetComponent<Zipper>(out var z)) return; armed = false; z.Land(warhead(__instance)); }
}
