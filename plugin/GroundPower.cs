using System.Linq;
using HarmonyLib;
using UnityEngine;

// The power cart. While the helicopter stands at one of its own side's bases with the engines stopped, a cart waits beside it with a cable in the socket in its side.
// The cable keeps the warning panel and the switch lamps lit and fills the capacitor. When an engine is started the cable comes out and the cart backs away; it is gone once the helicopter has left.
// Every player's game does this for itself. The cart has nothing solid about it, so it can never damage anything.
public class GroundPower : MonoBehaviour
{
    const float Beside = 3.75f, Ahead = 1.55f, Back = 5.5f /* how far it backs off */, Pace = 1.3f; static readonly Vector3 Port = new Vector3(.637f, .097f, .238f), PortOut = new Vector3(.995f, 0, -.094f).normalized, Outlet = new Vector3(.20f, .50f, .690f);
    Aircraft aircraft; Floats floats; Transform cart, plug; Transform[] wheels; MeshFilter cord; Mesh rope; float parked, gone, tick, back, room, age, speed, turned; int side; bool shown, plugged; string why, said; Vector3 spot, ahead, seen; RaycastHit hit;
    public bool On => plugged; static readonly AccessTools.FieldRef<PowerSupply, float> chargeOf = AccessTools.FieldRefAccess<PowerSupply, float>("charge");

    void Awake()
    {
        aircraft = GetComponent<Aircraft>(); cart = GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "groundcart"); if (cart == null) { BlueThunderPlugin.Log.LogWarning("no power cart"); enabled = false; return; }
        plug = cart.Find("plug"); cord = cart.Find("cord").GetComponent<MeshFilter>(); wheels = cart.Cast<Transform>().Where(t => t.name == "wheel").ToArray(); rope = new Mesh { name = "cord" }; cord.sharedMesh = rope; cart.gameObject.SetActive(false);
    }
    void OnDestroy() { if (cart != null) Destroy(cart.gameObject); if (rope != null) Destroy(rope); }

    static bool Floor(Vector3 at, float up, out RaycastHit hit) => Physics.Linecast(at + Vector3.up * up, at - Vector3.up * 1.6f, out hit, PhysicsLayers.StaticsMask);
    // is there level ground here, with nothing on it?
    bool Free(Vector3 at, Vector3 forward)
    {
        if (!Floor(at, 1.2f, out hit) || hit.normal.y < .97f || Mathf.Abs(hit.point.y - (transform.position.y - 1.34f)) > .6f) { why = "uneven ground"; return false; }
        foreach (var c in Physics.OverlapBox(hit.point + Vector3.up * .75f, new Vector3(.42f, .40f, .95f), Quaternion.LookRotation(forward), ~0, QueryTriggerInteraction.Ignore)) { var p = c.GetComponentInParent<UnitPart>(); if ((p == null || p.parentUnit != aircraft) && c.GetComponentInParent<Aircraft>() != aircraft) { why = "in the way: " + c.name; return false; } }
        return true;
    }
    bool Home() { var hq = aircraft.NetworkHQ; if (hq == null) return false; var b = hq.GetNearestAirbase(transform.position); return b != null && b.center != null && FastMath.InRange(b.center.position, transform.position, Mathf.Max(b.GetRadius(), 1200f)); }
    bool Place()
    {
        var f = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized; var r = Vector3.Cross(Vector3.up, f); why = "not at a base of its own"; if (!Home()) return false;
        foreach (int k in new[] { 1, -1 })
        {
            var at = transform.position + f * Ahead + r * (k * Beside) - Vector3.up * 1.34f; if (!Free(at, -r * k)) continue; side = k; spot = at; ahead = -r * k; room = 0;
            for (float d = 1; d <= Back; d += .75f) { if (!Free(at - ahead * d, ahead)) break; room = d; } return true;
        }
        return false;
    }
    void Stand()
    {
        var at = spot - ahead * back; float y = at.y; var n = Vector3.up; if (Floor(at + ahead * .42f, 1.2f, out var a) && Floor(at - ahead * .42f, 1.2f, out var b)) { y = (a.point.y + b.point.y) / 2; n = Vector3.Cross(a.point - b.point, Vector3.Cross(Vector3.up, ahead)).normalized; if (n.y < 0) n = -n; }
        cart.SetPositionAndRotation(new Vector3(at.x, y, at.z), Quaternion.LookRotation(Vector3.ProjectOnPlane(ahead, n), n)); foreach (var w in wheels) if (w != null) w.localRotation = Quaternion.Euler(0, w.localPosition.x > 0 ? 0 : 180, 0) * Quaternion.Euler(w.localPosition.x > 0 ? turned : -turned, 0, 0);
    }
    Vector3 Socket => transform.TransformPoint(new Vector3(Port.x * side, Port.y, Port.z)); Vector3 SocketOut => transform.TransformDirection(new Vector3(PortOut.x * side, 0, PortOut.z));
    void Plug(bool on)
    {
        plugged = on; plug.gameObject.SetActive(on); cord.gameObject.SetActive(on); if (!on) return;
        Vector3 s = Socket, o = SocketOut; plug.SetPositionAndRotation(s, Quaternion.LookRotation(o, transform.up)); seen = cart.InverseTransformPoint(s);
        // out of the socket, down in front of the wing, under whatever hangs there, along the ground and up into the cart
        Vector3 At(float x, float y, float z) => transform.TransformPoint(new Vector3(x * side, y, z)); Vector3 Low(float x, float z) { var p = At(x, -1.2f, z); return Floor(p, .8f, out var g) ? g.point + Vector3.up * .02f : p; } bool big = floats != null && floats.Carried; var mouth = cart.TransformPoint(Outlet);
        var path = new[] { s + o * .09f, s + o * .22f, At(1.06f, .03f, .62f), big ? At(1.30f, -.45f, 1.02f) : At(1.12f, -.55f, .98f), big ? At(1.78f, -.72f, 1.22f) : At(1.42f, -1.02f, 1.16f), Low(2.05f, 1.34f), Low(2.50f, 1.62f), mouth + cart.forward * .20f - cart.up * .10f, mouth + cart.forward * .01f };
        const int Per = 7, Sides = 8; const float R = .016f; int rings = (path.Length - 1) * Per + 1; var v = new Vector3[rings * Sides]; var nn = new Vector3[v.Length]; var uv = new Vector2[v.Length]; var tri = new int[(rings - 1) * Sides * 6]; var c = new Vector3[rings];
        for (int i = 0; i < rings; i++) { int k = Mathf.Min(i / Per, path.Length - 2); float t = (i - k * Per) / (float)Per; Vector3 p0 = path[Mathf.Max(k - 1, 0)], p1 = path[k], p2 = path[k + 1], p3 = path[Mathf.Min(k + 2, path.Length - 1)]; c[i] = .5f * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t * t * t); if (k >= 3 && Floor(c[i], .7f, out var g)) c[i].y = Mathf.Max(c[i].y, g.point.y + R); }
        var u = Vector3.up; for (int i = 0; i < rings; i++)
        {
            var d = (c[Mathf.Min(i + 1, rings - 1)] - c[Mathf.Max(i - 1, 0)]).normalized; u = Vector3.ProjectOnPlane(u, d).normalized; var w = Vector3.Cross(d, u);
            for (int j = 0; j < Sides; j++) { float g = j * Mathf.PI * 2 / Sides; var q = u * Mathf.Cos(g) + w * Mathf.Sin(g); int m = i * Sides + j; v[m] = cord.transform.InverseTransformPoint(c[i] + q * R); nn[m] = cord.transform.InverseTransformDirection(q); if (i == rings - 1) continue; int x = m, y = i * Sides + (j + 1) % Sides, z = m * 6; tri[z] = x; tri[z + 1] = y; tri[z + 2] = x + Sides; tri[z + 3] = y; tri[z + 4] = y + Sides; tri[z + 5] = x + Sides; }
        }
        rope.Clear(); rope.vertices = v; rope.normals = nn; rope.uv = uv; rope.triangles = tri; rope.RecalculateBounds();
    }
    void Hide() { shown = false; Plug(false); cart.gameObject.SetActive(false); }

    void Update()
    {
        if (cart == null) return; age += Time.deltaTime; if (floats == null) floats = GetComponent<Floats>();
        bool still = !aircraft.Ignition && !aircraft.disabled && aircraft.speed < .3f && aircraft.radarAlt < 4f && transform.up.y > .97f; parked = still ? parked + Time.deltaTime : 0;
        if (!shown)
        {
            if (parked < .5f || Time.time < tick) return; tick = Time.time + 2f; if (!Place()) { if (why != said) { said = why; BlueThunderPlugin.Log.LogInfo("no power cart, " + why); } return; }
            shown = true; gone = 0; speed = 0; bool early = age < 8f; back = early ? 0 : room; if (cart.parent == transform) cart.SetParent(Datum.origin, true); cart.gameObject.SetActive(true); Stand(); Plug(early); BlueThunderPlugin.Log.LogInfo($"power cart {(early ? "waiting" : "coming")}, side {side}, room {room:f1} m");
            if (early) Told(); return;
        }
        if (aircraft.disabled || !FastMath.InRange(cart.position, transform.position, 60f)) { gone += Time.deltaTime; if (gone > 3f) { Hide(); BlueThunderPlugin.Log.LogInfo("power cart gone"); } }
        if (plugged)
        {
            if (!still) { Plug(false); BlueThunderPlugin.Log.LogInfo("power cable out"); return; }
            if ((cart.InverseTransformPoint(Socket) - seen).sqrMagnitude > .00002f) Plug(true); var supply = aircraft.GetPowerSupply(); if (supply != null && supply.GetCharge() < .9995f) { chargeOf(supply) += 40f * Time.deltaTime; supply.enabled = true; /* it caps itself and tells the display */ } return;
        }
        if (parked > 3f && (new Vector3(transform.position.x, 0, transform.position.z) - new Vector3(spot.x, 0, spot.z)).magnitude > Beside + Ahead) { Hide(); return; } // came to rest somewhere else nearby: start afresh from there
        float want = parked > 3f ? 0 : room; if (Mathf.Abs(want - back) > .001f) { speed = Mathf.MoveTowards(speed, Mathf.Clamp((want - back) * 1.5f, -Pace, Pace), Time.deltaTime * 1.2f); float was = back; back += speed * Time.deltaTime; if ((want - back) * (want - was) <= 0 || Mathf.Abs(want - back) < .004f) { back = want; speed = 0; } turned = (turned - (back - was) / .15f * Mathf.Rad2Deg) % 360f; Stand(); }
        else if (want == 0) { Plug(true); BlueThunderPlugin.Log.LogInfo("power cable in"); Told(); }
    }
    void Told() { if (GameManager.IsLocalAircraft(aircraft)) SceneSingleton<AircraftActionsReport>.i?.ReportText("Ground power connected", 4f); }
}
