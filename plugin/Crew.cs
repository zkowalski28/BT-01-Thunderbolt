using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// The crew look around: at the selected target, at what the microphones hear, into a turn, and otherwise here and there. Only where someone can see it.
public class Crew : MonoBehaviour
{
    class Head { public Pilot who; public Transform neck, head, seat; public Vector2 now, idle; public float next; }
    Aircraft aircraft; Ears ears; Head[] heads; bool told; readonly List<Leg> legs = new List<Leg>();
    // Feet where they belong: the pilot's on the pedals, the gunner's on the floor. The game's own seated pose puts boots through our skin.
    class Leg { public Pilot who; public Transform seat, hip, knee, foot; public Vector3 ankle, bend; public Quaternion sole; }
    static readonly (Vector3 right, Vector3 left, float toes)[] Feet = { (new Vector3(.52f, -.36f, 2.33f), new Vector3(.18f, -.36f, 2.33f), 35f), (new Vector3(-.19f, -.60f, 1.17f), new Vector3(-.19f, -.60f, .90f), 0f) };
    void Legs()
    {
        var all = GetComponentsInChildren<Pilot>(true); for (int i = 0; i < all.Length && i < Feet.Length; i++) foreach (var s in new[] { "R", "L" })
        {
            var bones = all[i].GetComponentsInChildren<Transform>(true); Transform B(string n) => bones.FirstOrDefault(t => t.name == n + "_" + s); var leg = new Leg { who = all[i], seat = all[i].transform, hip = B("thigh"), knee = B("shin"), foot = B("foot") }; if (leg.hip == null || leg.knee == null || leg.foot == null) { BlueThunderPlugin.Log.LogWarning("crew leg not found"); continue; }
            leg.ankle = leg.seat.InverseTransformPoint(transform.TransformPoint(s == "R" ? Feet[i].right : Feet[i].left)); leg.bend = leg.seat.InverseTransformDirection(transform.up); leg.sole = new Quaternion(0, 0, 0, 0); legs.Add(leg);
        }
    }
    void Step(Leg l, float toes)
    {
        if (l.who == null || l.who.dead || l.who.ejected || l.foot == null || !l.seat.gameObject.activeInHierarchy) return;
        if (l.sole.w == 0 && l.sole.x == 0 && l.sole.y == 0 && l.sole.z == 0) l.sole = Quaternion.Inverse(l.seat.rotation) * l.foot.rotation; // as the game holds it, once
        Vector3 h = l.hip.position, to = l.seat.TransformPoint(l.ankle) - h; float a = (l.knee.position - h).magnitude, b = (l.foot.position - l.knee.position).magnitude, d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + .01f, a + b - .004f), x = (d * d + a * a - b * b) / (2 * d); var along = to.normalized; var up = Vector3.ProjectOnPlane(l.seat.TransformDirection(l.bend), along).normalized;
        var k = h + along * x + up * Mathf.Sqrt(Mathf.Max(a * a - x * x, 0)); l.hip.rotation = Quaternion.FromToRotation(l.knee.position - h, k - h) * l.hip.rotation; l.knee.rotation = Quaternion.FromToRotation(l.foot.position - l.knee.position, h + along * d - l.knee.position) * l.knee.rotation;
        l.foot.rotation = Quaternion.AngleAxis(-toes, l.seat.right) * l.seat.rotation * l.sole;
    }
    void Awake()
    {
        aircraft = GetComponent<Aircraft>(); Legs();
        heads = GetComponentsInChildren<Pilot>(true).Select(p => { var all = p.GetComponentsInChildren<Transform>(true); return new Head { who = p, seat = p.transform, neck = all.FirstOrDefault(t => t.name == "neck"), head = all.FirstOrDefault(t => t.name == "head") }; }).Where(h => h.neck != null && h.head != null).ToArray();
        if (heads.Length != 2) BlueThunderPlugin.Log.LogWarning($"crew heads found: {heads.Length} of 2");
    }
    void Start() => ears = GetComponent<Ears>();

    void LateUpdate()
    {
        var cams = SceneSingleton<CameraStateManager>.i; if (cams == null || cams.transform == null) return; bool inside = cams.currentState == cams.cockpitState && GameManager.IsLocalAircraft(aircraft);
        float away = (cams.transform.position - transform.position).sqrMagnitude; if (away < 250 * 250) foreach (var l in legs) Step(l, Feet[heads.Length > 0 && l.who == heads[0].who ? 0 : 1].toes);
        if (away > 80 * 80) return;
        Unit mark = null; var list = aircraft.weaponManager != null ? aircraft.weaponManager.GetTargetList() : null; if (list != null && list.Count > 0) mark = list[0]; if (mark == null && ears != null) mark = ears.Nearest;
        for (int i = 0; i < heads.Length; i++)
        {
            var h = heads[i]; if (h.who == null || h.who.dead || h.who.ejected || h.head == null || !h.seat.gameObject.activeInHierarchy) continue; bool flying = i == 0; if (flying && inside) continue; // the player's own head
            if (Time.time > h.next) { h.next = Time.time + Random.Range(1.5f, 5f); h.idle = Random.value < .4f ? new Vector2(0, flying ? 8 : 18) : new Vector2(Random.Range(-45f, 45f), Random.Range(-10f, 22f)); }
            var want = h.idle; if (flying && aircraft.rb != null) want.x = Mathf.Clamp(want.x + aircraft.rb.angularVelocity.y * 60f, -60, 60);
            if (mark != null)
            {
                var to = h.seat.InverseTransformDirection(mark.transform.position - h.head.position); float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                if (Mathf.Abs(yaw) < 110) want = new Vector2(Mathf.Clamp(yaw, -72, 72), Mathf.Clamp(pitch, -35, 40));
            }
            h.now = Vector2.Lerp(h.now, want, 1 - Mathf.Exp(-5f * Time.deltaTime)); var up = h.seat.up; var right = h.seat.right;
            h.neck.rotation = Quaternion.AngleAxis(h.now.x * .35f, up) * h.neck.rotation; h.head.rotation = Quaternion.AngleAxis(h.now.x * .65f, up) * Quaternion.AngleAxis(h.now.y, Quaternion.AngleAxis(h.now.x * .35f, up) * right) * h.head.rotation;
        }
        if (mark != null != told) { told = mark != null; if (told) BlueThunderPlugin.Log.LogInfo("crew look at " + mark.definition.unitName + ", heads " + string.Join(" and ", heads.Select(h => $"{h.now.x:f0}"))); }
    }
}
