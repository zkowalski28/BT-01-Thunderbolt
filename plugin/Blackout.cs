using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

// The EP-2 Blackout. The host bursts it in the air above its target; from then on the game's own jamming is laid over every enemy radar in reach until the pulse has worn off.
// Everyone sees the burst through the game's own message and draws the flash, the ring and the sparks for themselves.
public class Blackout : MonoBehaviour
{
    const float Above = 70f, Close = 150f;
    Missile missile; Unit prey; float age;
    void Awake() => missile = GetComponent<Missile>();
    void FixedUpdate()
    {
        age += Time.fixedDeltaTime; if (missile == null || missile.disabled || missile.rb == null || !NetworkManagerNuclearOption.i.Server.Active || age < 1.2f) return;
        if (UnitRegistry.TryGetUnit(missile.targetID, out var u)) prey = u; if (prey == null) return; var to = prey.transform.position - transform.position; float flat = new Vector2(to.x, to.z).magnitude;
        if (to.magnitude > Close && !(flat < Above && to.magnitude < 2.2f * Close)) return; missile.Arm(); missile.Detonate(missile.rb.linearVelocity, false, false);
    }
    public void Burst(Vector3 at) => Pulse.Go(this, at, missile.ownerID, missile.NetworkHQ);
}

public class Pulse : MonoBehaviour
{
    public const float Reach = 500f, Last = 25f; const float Every = .08f; // often, because a radar shakes jamming off within a tenth of a second
    readonly List<Unit> dark = new List<Unit>(); Unit owner; FactionHQ side; LineRenderer ring; LineRenderer[] sparks; Light flash; float[] crackle; float age, tick; int asked, shut; bool over;
    public static void Go(Blackout from, Vector3 at, PersistentID dealer, FactionHQ side)
    {
        var p = new GameObject("BlueThunder_Pulse").AddComponent<Pulse>(); p.transform.SetParent(Datum.origin, false); p.transform.position = at; p.side = side; UnitRegistry.TryGetUnit(dealer, out p.owner);
        var arc = from.transform.Find("arc").GetComponent<LineRenderer>(); p.ring = Line(arc, p.transform, 72, .5f); p.ring.loop = true; 
        p.flash = new GameObject("flash").AddComponent<Light>(); p.flash.transform.SetParent(p.transform, false); p.flash.type = LightType.Point; p.flash.color = new Color(.55f, .75f, 1f); p.flash.range = 900; p.flash.intensity = 0;
        var zap = from.transform.Find("zap"); zap.SetParent(p.transform, false); zap.localPosition = Vector3.zero; if (zap.TryGetComponent<AudioSource>(out var s)) { s.outputAudioMixerGroup = SoundManager.i.EffectsMixer; s.Play(); }
        foreach (var u in UnitRegistry.allUnits) if (u != null && !u.disabled && !(u is Missile) && u.NetworkHQ != side && u.HasRadarEmission() && Vector3.Distance(u.transform.position, at) < Reach) p.dark.Add(u);
        p.sparks = new LineRenderer[Mathf.Min(p.dark.Count, 8)]; p.crackle = new float[p.sparks.Length]; for (int i = 0; i < p.sparks.Length; i++) { p.sparks[i] = Line(arc, p.transform, 9, .11f); p.sparks[i].enabled = false; }
        BlueThunderPlugin.Log.LogInfo($"blackout pulse, {p.dark.Count} radars dark: {string.Join(", ", p.dark.Select(u => u.unitName))}");
        if (p.owner is Aircraft a && GameManager.IsLocalAircraft(a)) SceneSingleton<AircraftActionsReport>.i?.ReportText(p.dark.Count == 0 ? "Blackout: no radar in reach" : p.dark.Count == 1 ? "Blackout: 1 radar dark" : $"Blackout: {p.dark.Count} radars dark", 6f);
    }
    static LineRenderer Line(LineRenderer like, Transform home, int points, float wide) { var l = Instantiate(like.gameObject, home).GetComponent<LineRenderer>(); l.positionCount = points; l.widthMultiplier = wide; l.enabled = true; return l; }
    void Update()
    {
        age += Time.deltaTime; float bright = Mathf.Exp(-age * 7f); flash.intensity = 60000f * bright; if (flash.enabled && age > 1.2f) flash.enabled = false;
        if (ring.enabled) { float k = age / 1.3f; if (k >= 1) ring.enabled = false; else { float r = Reach * (1 - (1 - k) * (1 - k)); for (int i = 0; i < ring.positionCount; i++) { float a = i * Mathf.PI * 2 / ring.positionCount; var q = transform.position + new Vector3(Mathf.Cos(a) * r, -55f * k, Mathf.Sin(a) * r); if (Physics.Raycast(q + Vector3.up * 300f, Vector3.down, out var hit, 308f, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore)) q = hit.point + Vector3.up * 8f; ring.SetPosition(i, q); } ring.widthMultiplier = 1f + 7f * k; ring.startColor = ring.endColor = new Color(1, 1, 1, (1 - k) * .8f); } }
        if (age > Last) { if (!over) { over = true; foreach (var l in sparks) l.enabled = false; BlueThunderPlugin.Log.LogInfo($"blackout over, radars shut down {(asked == 0 ? 0 : 100f * shut / asked):f0} percent of the time"); Destroy(gameObject, 1f); } return; }
        // sparks jump about on every dark radar
        for (int n = 0; n < sparks.Length; n++)
        {
            if (Time.time < crackle[n]) continue; crackle[n] = Time.time + Random.Range(.04f, .14f); var u = dark[n]; var l = sparks[n]; l.enabled = u != null && !u.disabled && Random.value < .6f; if (!l.enabled) continue;
            var top = (u.radar != null ? u.radar.GetScanPoint() : u.transform).position; var a = top + Random.onUnitSphere * 1.8f; var b = top + Random.onUnitSphere * 1.8f; for (int i = 0; i < 9; i++) l.SetPosition(i, Vector3.Lerp(a, b, i / 8f) + (i % 8 == 0 ? Vector3.zero : Random.insideUnitSphere * .45f));
        }
        if (age < tick) return; tick = age + Every; // every player's game does this for itself, so nothing has to be sent
        foreach (var u in dark) if (u != null && !u.disabled && u.radar is Radar r) { asked++; if (r.IsJammed()) shut++; } foreach (var u in dark) if (u != null && !u.disabled) u.UserCode_RpcJam_569024588(new Unit.JamEventArgs { jammingUnit = owner != null ? owner : u, jamAmount = 1f });
    }
}

[HarmonyPatch]
static class BlackoutPatches
{
    [HarmonyPostfix, HarmonyPatch(typeof(Missile), nameof(Missile.Awake))]
    static void Woken(Missile __instance) { if (__instance.definition != null && __instance.definition.jsonKey == "BlueThunder_Blackout") __instance.gameObject.AddComponent<Blackout>(); }
    [HarmonyPrefix, HarmonyPatch(typeof(Missile), "UserCode_RpcDetonate_897349600")]
    static void Burst(Missile __instance, Unit relativeUnit, bool useUnit, Vector3 pos, bool armed) { if (armed && __instance.TryGetComponent<Blackout>(out var t)) t.Burst(useUnit && relativeUnit != null ? relativeUnit.transform.TransformPoint(pos) : new GlobalPosition(pos.x, pos.y, pos.z).ToLocalPosition()); }
}
