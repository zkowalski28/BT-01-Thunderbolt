using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;

// The BR-16 Monarch. One of the game's own bombs with a rocket motor: it flies straight ahead at a steady height over the ground and sheds sixteen winged mines, then falls away empty.
// Only the host steers it and lets the mines go; every mine is a bomb of its own, so all players see the same field. The mines themselves are watched by the class Mine.
public class Monarch : MonoBehaviour
{
    const float Wait = .35f, Burn = 2.4f, Speed = 110f, First = 200f, Gap = 14f, Low = 45f, High = 80f; const int Mines = 16;
    static readonly RaycastHit[] hits = new RaycastHit[12];
    Missile missile; ParticleSystem fire; Vector3 way, start; float age, height = -1; int gone; readonly List<GameObject> loads = new List<GameObject>(); static MissileDefinition mine;
    void Awake() { missile = GetComponent<Missile>(); fire = GetComponentInChildren<ParticleSystem>(true); start = Datum.origin.InverseTransformPoint(transform.position); foreach (Transform t in transform) if (t.name.StartsWith("load")) loads.Add(t.gameObject); }
    static float Floor(Vector3 p) { float best = WaterManager.GetPositionOnWater(p).y; int n = Physics.RaycastNonAlloc(new Vector3(p.x, p.y + 400f, p.z), Vector3.down, hits, 3000f, PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) best = Mathf.Max(best, hits[i].point.y); return best; }
    void FixedUpdate()
    {
        if (missile == null || missile.disabled || missile.rb == null) return; float dt = Time.fixedDeltaTime; age += dt;
        if (way == Vector3.zero) way = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        bool burning = age > Wait && age < Wait + Burn; if (fire != null) { if (burning && !fire.isPlaying) fire.Play(true); else if (!burning && fire.isPlaying) fire.Stop(true, ParticleSystemStopBehavior.StopEmitting); }
        var far = Datum.origin.InverseTransformPoint(transform.position) - start; far.y = 0; float run = far.magnitude; int due = run < First ? 0 : Mathf.Min(Mines, 1 + (int)((run - First) / Gap));
        for (int i = 0; i < loads.Count; i++) { bool there = due < (i + 1) * Mines / loads.Count; if (loads[i].activeSelf != there) loads[i].SetActive(there); }
        if (!NetworkManagerNuclearOption.i.Server.Active || age < Wait) return; var rb = missile.rb;
        if (gone < Mines && age < 20f)
        {
            if (height < 0) height = Mathf.Clamp(transform.position.y - Floor(transform.position), Low, High);
            var v = rb.linearVelocity; float flat = Mathf.MoveTowards(Vector3.Dot(v, way), Speed, 50f * dt); // looks two seconds ahead, so that it climbs before the hill
            float floor = Mathf.Max(Floor(transform.position), Mathf.Max(Floor(transform.position + way * flat), Floor(transform.position + way * (flat * 2f)))); float climb = Mathf.Clamp((floor + height - transform.position.y) * 1.1f, -22f, 32f);
            rb.linearVelocity = way * flat + Vector3.up * Mathf.MoveTowards(v.y, climb, 45f * dt);
        }
        var now = rb.linearVelocity; if (now.sqrMagnitude > 100f) { rb.angularVelocity = Vector3.zero; rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(now), 160f * dt)); }
        while (gone < due) Drop();
    }
    void Drop()
    {
        int i = gone++; if (mine == null) mine = Encyclopedia.i.missiles.FirstOrDefault(m => m != null && m.jsonKey == "BlueThunder_MonarchMine"); if (mine == null) { BlueThunderPlugin.Log.LogWarning("monarch: no mine to drop"); return; }
        Unit from = UnitRegistry.TryGetUnit(missile.ownerID, out var owner) && owner != null ? owner : missile; var side = Vector3.Cross(Vector3.up, way) * ((i % 2 == 0 ? 1 : -1) * Random.Range(1f, 6.5f));
        NetworkSceneSingleton<Spawner>.i.SpawnMissile(mine, transform.position - transform.up * .7f, Quaternion.Euler(0, Random.Range(0f, 360f), 0), missile.rb.linearVelocity * .12f + side + Vector3.down * 5f, null, from);
        if (gone == Mines) BlueThunderPlugin.Log.LogInfo($"monarch: {Mines} mines dropped, {height:f0} m over the ground");
    }
}

[HarmonyPatch]
static class MonarchPatches
{
    [HarmonyPostfix, HarmonyPatch(typeof(Missile), nameof(Missile.Awake))]
    static void Woken(Missile __instance) { if (__instance.definition != null && __instance.definition.jsonKey == "BlueThunder_Monarch") __instance.gameObject.AddComponent<Monarch>(); }
    // the empty rocket only breaks up
    [HarmonyPrefix, HarmonyPatch(typeof(Missile), "UserCode_RpcDetonate_897349600")]
    static void Burst(Missile __instance, ref bool armed) { if (__instance.TryGetComponent<Monarch>(out _)) armed = false; }
    // The mine shows the game's 1000 kg explosion on a 150 kg blast. That effect carries a shockwave which would do the damage of the big bomb by itself: told the true yield before it starts, it only draws.
    [HarmonyPostfix, HarmonyPatch(typeof(Missile), "UserCode_RpcDetonate_897349600")]
    static void Burnt(Missile __instance, bool armed)
    {
        if (!armed || __instance.definition == null || __instance.definition.jsonKey != "BlueThunder_MonarchMine") return;
        for (int i = Datum.origin.childCount - 1; i >= 0; i--)
        {
            var c = Datum.origin.GetChild(i); if (!c.name.StartsWith("explosion_1000kg") || (c.position - __instance.transform.position).sqrMagnitude > 9f) continue;
            foreach (var w in c.GetComponentsInChildren<Shockwave>(true)) w.SetOwner(PersistentID.None, .00015f); BlueThunderPlugin.Log.LogInfo("monarch blast"); break;
        }
    }
}
