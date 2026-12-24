using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

// Blue Thunder's own flight model. It takes the place of the game's rotor, tail fan, power sharing and stick filter for this helicopter only; every number here is Blue Thunder's own.
//   Rotor    one disc: lift from blade pitch and the air flowing through it, the power that costs, ground effect, vortex ring, blade stall, lost blades.
//   Power    the tail fan is served first and the rotor gets the rest. When the engines are at their limit the governor eases the blade pitch, so full collective
//            means "all the power there is" at full rotor speed, and the nose stays where it was.
//   Controls the stick asks for a turning rate and letting go holds the attitude. How hard to push is worked out from the real weight and balance of the moment.
//   Airframe drag of the body, and what the fin, tail planes and stub wings do in the airflow. Each stops counting when it is shot off.
// The game's own rotor and fan parts stay as gauges: the instruments, sounds, damage and computer pilots read and write them as before.
public class FlightModel : MonoBehaviour
{
    // rotor
    const float R = 4.95f, Area = 77f, Solidity = .12f, LiftSlope = 5.7f, DragBase = .0095f, StallLoad = .165f, Extra = 1.15f /* induced losses */;
    const float PitchLow = .050f, PitchRise = .390f, PitchBend = -.125f; // blade pitch in radians over the collective's travel: low + rise*c + bend*c*c
    const float DroopStop = -.12f; // the blades rest on a stop before they reach the end plates of the tailplane, which they meet at -.18
    const float TiltMax = .16f, TiltLag = .07f, HubStiff = 90000f, TorqueMax = 33000f, GovernorLag = .20f;
    // tail fan
    const float FanRight = 10500f, FanLeft = 6500f, FanLag = .06f, FanPower = .52f, FanGear = 7.41f;
    // stick
    static readonly Vector3 Rate = new Vector3(1.05f, 1.35f, 1.75f), Stiff = new Vector3(4.0f, 3.5f, 5.0f), Hold = new Vector3(4.0f, 3.0f, 6.0f); const float GMax = 2.6f, FastFrom = 18f, FastFull = 34f;
    static readonly Vector3 HoverHold = new Vector3(.12f, .001f, .01f), AutoPitch = new Vector3(.020f, .001f, .06f), AutoYaw = new Vector3(.025f, .003f, .04f), AutoRoll = new Vector3(.018f, .0004f, .03f); // per degree
    // auto-hover: it leans back .08 for every m/s of drift (from at most HoverFast m/s), holds height round the collective this helicopter hovers at, and the collective away from that asks for HoverClimb m/s
    static readonly Vector3 HeightHold = new Vector3(.012f, 0f, .004f); const float HoverLean = .08f, HoverFirm = .25f, HoverPush = .55f, HoverFast = 24f, HoverCollective = .39f /* at 3,335 kg */, HoverPerKilo = .000137f, HoverClimb = 9f;
    const float PilotLean = .37f; // how far a computer pilot leans it to speed up or stop, as the slope of the disc
    const float EnginePower = 720000f; // watts, each
    // airframe, m2
    const float DragAhead = .85f, DragSide = 8.5f, DragUp = 6.5f;
    const float G = 9.81f;

    static readonly Dictionary<RotorShaft, FlightModel> byShaft = new Dictionary<RotorShaft, FlightModel>(); static readonly Dictionary<DuctedFan, FlightModel> byFan = new Dictionary<DuctedFan, FlightModel>(); static readonly Dictionary<Transmission, FlightModel> byBox = new Dictionary<Transmission, FlightModel>(); static readonly Dictionary<Aircraft, FlightModel> byCraft = new Dictionary<Aircraft, FlightModel>();
    static AccessTools.FieldRef<T, F> Ref<T, F>(string n) => AccessTools.FieldRefAccess<T, F>(n);
    static readonly AccessTools.FieldRef<RotorShaft, float> omega = Ref<RotorShaft, float>("angularSpeed"), nominal = Ref<RotorShaft, float>("angularSpeedNominal"), ratio = Ref<RotorShaft, float>("angularSpeedRatio"), limit = Ref<RotorShaft, float>("angularSpeedLimit"), position = Ref<RotorShaft, float>("angularPosition"), inertia = Ref<RotorShaft, float>("momentOfInertia"), engineTorque = Ref<RotorShaft, float>("torqueFromEngine"), rotorTorque = Ref<RotorShaft, float>("torqueFromRotors"), thrustShown = Ref<RotorShaft, float>("currentThrust"), vortex = Ref<RotorShaft, float>("VRSSmoothed"), progress = Ref<RotorShaft, float>("startupProgress"), health = Ref<RotorShaft, float>("condition"), power = Ref<RotorShaft, float>("availablePower"), nominalPower = Ref<RotorShaft, float>("nominalPower");
    static readonly AccessTools.FieldRef<RotorShaft, bool> unfolded = Ref<RotorShaft, bool>("unfolded"), gone = Ref<RotorShaft, bool>("detached"), free = Ref<RotorShaft, bool>("disengaged"); static readonly AccessTools.FieldRef<RotorShaft, SwashRotor[]> blades = Ref<RotorShaft, SwashRotor[]>("rotors"); static readonly AccessTools.FieldRef<RotorShaft, Transform> head = Ref<RotorShaft, Transform>("hubRotator"); static readonly AccessTools.FieldRef<RotorShaft, Transmission> box = Ref<RotorShaft, Transmission>("transmission");
    static readonly AccessTools.FieldRef<SwashRotor, float> flap = Ref<SwashRotor, float>("flapAngle"), spin = Ref<SwashRotor, float>("shaftAngularSpeed");
    static readonly AccessTools.FieldRef<DuctedFan, float> fanRpm = Ref<DuctedFan, float>("rpm"), fanThrust = Ref<DuctedFan, float>("currentThrust"), fanMost = Ref<DuctedFan, float>("maxThrust"), fanHas = Ref<DuctedFan, float>("availablePower"); static readonly AccessTools.FieldRef<DuctedFan, bool> fanBroken = Ref<DuctedFan, bool>("inoperable"); static readonly AccessTools.FieldRef<DuctedFan, Transform> fanAxis = Ref<DuctedFan, Transform>("thrustVector"); static readonly AccessTools.FieldRef<DuctedFan, UnitPart> fanPart = Ref<DuctedFan, UnitPart>("unitPart");

    class Fin { public AeroPart part; public Vector3 at, normal; public float area, set; }
    Aircraft aircraft; RotorShaft shaft; DuctedFan fan; TurbineEngine[] engines; ControlInputs inputs; UnitPart hub; Transform mast; Fin[] fins; SwashRotor[] blade;
    AeroPart[] all; HeloControlsFilter filter; AutopilotHelo pilot;
    bool ringed; float inflow = 8f, thrust, tiltAhead, tiltRight, eased, asked, fanNow, fanWant, measured = -9, mass = 3200f, arm = 5.4f, lift = 1.5f; Vector3 about = new Vector3(9000, 10000, 2600), wrong, centre;

    void Awake()
    {
        aircraft = GetComponent<Aircraft>(); shaft = GetComponentInChildren<RotorShaft>(true); fan = GetComponentInChildren<DuctedFan>(true); engines = GetComponentsInChildren<TurbineEngine>(true); if (shaft == null || fan == null) { BlueThunderPlugin.Log.LogError("flight model: no rotor or tail fan"); enabled = false; return; }
        hub = shaft.GetUnitPart(); mast = shaft.transform; blade = blades(shaft); inputs = aircraft.GetInputs(); all = GetComponentsInChildren<AeroPart>(true); filter = GetComponentInChildren<HeloControlsFilter>(true); pilot = GetComponentInChildren<AutopilotHelo>(true); // looked up here: later the game lets the sections go their own way
        Fin Make(string name, Vector3 normal, float area, float set) { var p = all.FirstOrDefault(q => q.name == name); return p == null ? null : new Fin { part = p, at = p.transform.InverseTransformPoint(Middle(p)), normal = p.transform.InverseTransformDirection(transform.TransformDirection(normal)), area = area, set = set }; }
        fins = new[] { Make("tailfin", Vector3.right, 1.1f, 0), Make("tailrotor", Vector3.right, .9f, 0), Make("elevator_L", Vector3.up, .55f, -.02f), Make("elevator_R", Vector3.up, .55f, -.02f), Make("wing_L", Vector3.up, .55f, .05f), Make("wing_R", Vector3.up, .55f, .05f) }.Where(f => f != null).ToArray();
        byShaft[shaft] = this; byFan[fan] = this; byBox[box(shaft)] = this; byCraft[aircraft] = this;
    }
    static Vector3 Middle(AeroPart p) { var c = p.GetComponent<MeshCollider>(); return c != null && c.sharedMesh != null ? p.transform.TransformPoint(c.sharedMesh.bounds.center) : p.transform.position; }
    void Start()
    {
        fanMost(fan) = FanRight; foreach (var p in all) if (p != null) p.SetWingArea(0); // lift of fins and wings is worked out here; the game keeps the drag of each section and of what hangs on the wings
        // auto-hover and the computer pilots steer through the same stick, so their settings belong to this model too
        var hold = filter == null ? null : AccessTools.Field(typeof(HeloControlsFilter), "autoHover").GetValue(filter); if (hold != null)
        {
            Put(hold, "attitudePIDFactors", HoverHold); Put(hold, "altitudePIDFactors", HeightHold);
            Set(hold, "errorGain", HoverLean); Set(hold, "sensitivity", HoverFirm); Set(hold, "correctionStrength", HoverPush); Set(hold, "maxSpeed", HoverFast); Set(hold, "climbSensitivity", HoverClimb);
        }
        var auto = pilot == null ? null : AccessTools.Field(typeof(AutopilotHelo), "hoverController").GetValue(pilot);
        if (pilot != null) Set(pilot, "maxTilt", PilotLean);
        if (auto != null) foreach (var (gains, loop, v) in new[] { ("pitchHoverPID", "xPID", AutoPitch), ("yawHoverPID", "yPID", AutoYaw), ("rollHoverPID", "zPID", AutoRoll) }) { Put(auto, gains, v); if (AccessTools.Field(auto.GetType(), loop).GetValue(auto) is PID q) q.SetValues(v.x, v.y, v.z); }
        holder = hold; flyer = auto; if (hold != null) holdBase = AccessTools.Field(hold.GetType(), "hoverBaseThrottle"); if (auto != null) flyBase = AccessTools.Field(auto.GetType(), "hoverThrottle");
        foreach (var e in engines) e.maxPower = EnginePower;
        BlueThunderPlugin.Log.LogInfo($"flight model: {all.Length} sections, {engines.Length} engines, {blade.Length} blades, {fins.Length} of 6 fins and wings");
    }
    static void Set(object owner, string field, float v) { var f = AccessTools.Field(owner.GetType(), field); BlueThunderPlugin.Log.LogInfo($"flight model: {field} {f.GetValue(owner)} becomes {v}"); f.SetValue(owner, v); }
    static void Put(object owner, string field, Vector3 v) { var f = AccessTools.Field(owner.GetType(), field); var o = f.GetValue(owner); var gains = AccessTools.Field(typeof(PIDFactors), "PID"); BlueThunderPlugin.Log.LogInfo($"flight model: {field} {(Vector3)gains.GetValue(o):F4} becomes {v:F4}"); gains.SetValue(o, v); f.SetValue(owner, o); }
    void OnDestroy() { if (shaft is object) byShaft.Remove(shaft); if (fan is object) byFan.Remove(fan); if (aircraft is object) byCraft.Remove(aircraft); foreach (var k in byBox.Where(q => q.Value == this).Select(q => q.Key).ToArray()) byBox.Remove(k); }

    // Weight, balance and how hard each axis is to turn, from the sections that are still attached.
    object holder, flyer; System.Reflection.FieldInfo holdBase, flyBase;
    void Measure()
    {
        measured = Time.time; float m = 0; Vector3 c = Vector3.zero; bodies.Clear(); foreach (var p in aircraft.partLookup) if (p != null && !p.IsDetached() && p.rb != null && !bodies.Contains(p.rb)) { bodies.Add(p.rb); m += p.rb.mass; c += p.rb.mass * p.rb.worldCenterOfMass; }
        if (m < 100f) return; c /= m; mass = m; var sum = Vector3.zero; foreach (var b in bodies) { var d = transform.InverseTransformDirection(b.worldCenterOfMass - c); var i = b.inertiaTensor; sum += i + b.mass * new Vector3(d.y * d.y + d.z * d.z, d.x * d.x + d.z * d.z, d.x * d.x + d.y * d.y); }
        about = Vector3.Max(sum, new Vector3(2000, 2000, 700)); centre = transform.InverseTransformPoint(c); lift = Mathf.Max(transform.InverseTransformPoint(mast.position).y - centre.y, .3f); arm = Mathf.Max(centre.z - transform.InverseTransformPoint(fanAxis(fan).position).z, 1f);
        // a heavy helicopter hovers with more collective; auto-hover's middle moves with it, so switching it on in a hover holds the height
        float middle = Mathf.Clamp(HoverCollective + (m - 3335f) * HoverPerKilo, .3f, .75f); holdBase?.SetValue(holder, middle); flyBase?.SetValue(flyer, middle);
    }
    readonly List<Rigidbody> bodies = new List<Rigidbody>();

    // Stick and pedals in, tilt of the rotor disc and thrust of the tail fan out.
    void Steer(ControlInputs stick, Vector3 turning)
    {
        steered = Time.fixedTime; if (Time.time - measured > .5f) Measure(); float dt = Time.fixedDeltaTime, v = Vector3.Dot(aircraft.rb.linearVelocity, Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized), fast = Mathf.InverseLerp(FastFrom, FastFull, v);
        var want = new Vector3(stick.pitch * Rate.x, stick.yaw * Rate.y * Mathf.Lerp(1, .45f, fast), -stick.roll * Rate.z);
        if (fast > 0)
        {
            // at speed it turns like an aeroplane: banking brings the nose round, and the nose follows the way it is going
            var level = transform.InverseTransformDirection(Vector3.up); float bank = Mathf.Clamp(Mathf.Atan2(-transform.right.y, Mathf.Max(transform.up.y, .2f)), -1.2f, 1.2f); if (transform.up.y > .1f) want += level * (fast * G * Mathf.Tan(bank) / Mathf.Max(v, 15f));
            var way = transform.InverseTransformDirection(aircraft.rb.linearVelocity); want.y += fast * Mathf.Clamp(Mathf.Atan2(way.x, Mathf.Max(way.z, 5f)) * 1.2f, -.5f, .5f);
            float most = GMax * G / Mathf.Max(v, 10f); want.x = Mathf.Clamp(want.x, -most, most * .7f);
        }
        var off = want - turning; float grip = Mathf.Clamp(thrust, .25f * mass * G, 2f * mass * G) * lift + HubStiff; var most3 = new Vector3(TiltMax * grip / about.x, 0, TiltMax * grip / about.z);
        bool resting = aircraft.radarAlt < aircraft.definition.spawnOffset.y + .25f && thrust < .9f * mass * G; if (resting) wrong = Vector3.zero;
        var push = Vector3.Scale(off, Stiff) + Vector3.Scale(wrong, Hold);
        float ahead = push.x / most3.x, right = -push.z / most3.z;
        // what the stick cannot reach is not saved up
        if (!resting) { if (Mathf.Abs(ahead) < 1 || ahead * off.x < 0) wrong.x += off.x * dt; if (Mathf.Abs(right) < 1 || right * -off.z < 0) wrong.z += off.z * dt; }
        float need = (engineTorque(shaft) + about.y * push.y) / arm; if (!resting && (need < FanRight && need > -FanLeft || need * off.y < 0)) wrong.y += off.y * dt; wrong = new Vector3(Mathf.Clamp(wrong.x, -.8f, .8f), Mathf.Clamp(wrong.y, -.8f, .8f), Mathf.Clamp(wrong.z, -.8f, .8f));
        fanWant = Mathf.Clamp(need, -FanLeft, FanRight); stick.pitch = Mathf.Clamp(ahead, -1, 1); stick.roll = Mathf.Clamp(right, -1, 1); stick.yaw = Mathf.Clamp(about.y * push.y / arm / 5000f, -1, 1);
    }

    float steered;
    void Step()
    {
        // the game's take-off routine leaves the stick alone until a metre up; until then the model holds itself level and straight
        if (aircraft.LocalSim && !aircraft.disabled && aircraft.rb != null && aircraft.radarAlt < 4f && Time.fixedTime - steered > .05f && !aircraft.cockpit.IsDetached()) { float s0 = steered; inputs.pitch = inputs.roll = inputs.yaw = 0; var body = aircraft.CockpitRB(); Steer(inputs, body.transform.InverseTransformDirection(body.angularVelocity)); steered = s0; }
        float dt = Time.fixedDeltaTime, w0 = Mathf.Max(nominal(shaft), 1f), w = omega(shaft), rho = Mathf.Max(aircraft.airDensity, .2f), tip = Mathf.Max(w * R, 1f); bool live = !aircraft.disabled, fitted = !gone(shaft) && hub != null && hub.rb != null, ours = aircraft.LocalSim && aircraft.rb != null;
        if (!fitted) { omega(shaft) = Mathf.MoveTowards(w, 0, 20f * dt); ratio(shaft) = omega(shaft) / limit(shaft); engineTorque(shaft) = rotorTorque(shaft) = thrustShown(shaft) = 0; foreach (var e in engines) if (e != null) e.Throttle(0); if (ours) Airframe(rho); Fan(dt, rho, 0, ours); return; }
        var wind = NetworkSceneSingleton<LevelInfo>.i != null ? NetworkSceneSingleton<LevelInfo>.i.GetWind(hub.xform.GlobalPosition()) : Vector3.zero; var u = hub.rb.linearVelocity - wind; Vector3 up = mast.up, fore = Vector3.ProjectOnPlane(transform.forward, up).normalized, side = Vector3.Cross(up, fore);
        float climb = Vector3.Dot(u, up), across = Vector3.ProjectOnPlane(u, up).magnitude, mu = across / Mathf.Max(tip, 40f);

        // how much of the blades is left, and where the missing part pulls
        float whole = 0; var lost = Vector3.zero; foreach (var b in blade) { float k = Mathf.Clamp01(b.GetLength() / R); whole += k * k * k / blade.Length; lost += b.hinge.forward * (1 - k); }

        // disc tilt follows the stick with the blades' own small delay
        if (live) { tiltAhead += (Mathf.Clamp(inputs.pitch, -1, 1) * TiltMax - tiltAhead) * Mathf.Min(dt / TiltLag, 1); tiltRight += (Mathf.Clamp(inputs.roll, -1, 1) * TiltMax - tiltRight) * Mathf.Min(dt / TiltLag, 1); }
        float c = live && unfolded(shaft) ? Mathf.Clamp01(inputs.throttle) : 0; asked = Mathf.MoveTowards(asked, c, 2.5f * dt); float pitch = PitchLow + PitchRise * asked + PitchBend * asked * asked - eased; if (!unfolded(shaft)) pitch = 0;

        // lift of the blades and the air they draw down, settled together
        float dynamic = .5f * rho * LiftSlope * Solidity * Area * tip * tip, most = rho * Area * tip * tip * Solidity * StallLoad * whole, stalled = 0, hub0 = Mathf.Max(aircraft.radarAlt + 1.4f, 1.6f), t = thrust;
        for (int i = 0; i < 4; i++)
        {
            float flow = (climb + inflow) / tip; t = dynamic * whole * (pitch / 3f * (1 + 1.5f * mu * mu) - flow / 2f); float over = Mathf.Abs(t) / Mathf.Max(most, 1f); stalled = Mathf.Clamp01((over - .8f) / .6f); if (over > .8f) t = Mathf.Sign(t) * most * (.8f + .2f * (1 - Mathf.Exp(-(over - .8f) / .2f)));
            float vh = Mathf.Sqrt(Mathf.Abs(t) / (2 * rho * Area)) + .01f, x = climb / vh, still;
            if (t > 0 && x < 0 && x > -2f) still = vh * (1 - 1.125f * x - 1.372f * x * x - 1.718f * x * x * x - .655f * x * x * x * x); else if (t > 0 && x <= -2f) still = vh * (-x / 2 - Mathf.Sqrt(x * x / 4 - 1)); else still = Mathf.Sign(t) * vh * (Mathf.Sqrt(x * x / 4 + 1) - Mathf.Abs(x) / 2 * Mathf.Sign(x * t));
            float moving = Mathf.Sign(t) * vh * vh / Mathf.Max(Mathf.Sqrt(across * across + (climb + inflow) * (climb + inflow)), .3f * vh), target = Mathf.Lerp(still, moving, Mathf.InverseLerp(.5f, 1.4f, across / vh));
            float near = R / (4 * hub0); near *= near; target *= 1 - Mathf.Min(near, .35f) / (1 + across * across / (vh * vh));
            inflow += (target - inflow) * Mathf.Min(dt / 4 / .10f, 1);
        }
        // Vortex ring state: sinking straight down into its own wash. Measured against the weight it carries, not the thrust it asks for, so more collective does not end it but feeds it:
        // the lift stays below the weight until it flies forward out of the dirty air (some 55 km/h clears it), or falls faster than its own wash.
        // The game's computer pilots drop straight down when they start to fight and do not know the way out, so for them it only costs some lift, as it always did.
        if (aircraft.Player == null) { float vh = Mathf.Sqrt(Mathf.Abs(t) / (2 * rho * Area)) + 3f, x = -climb / vh, bad = Mathf.InverseLerp(.55f, .95f, x) * Mathf.InverseLerp(1.9f, 1.5f, x) * Mathf.InverseLerp(.9f, .4f, across / vh) * (aircraft.radarAlt > 6f ? 1 : 0); vortex(shaft) = Mathf.Lerp(vortex(shaft), bad, .8f * dt); t *= 1 - .22f * vortex(shaft) * (1 + .3f * Mathf.Sin(Time.timeSinceLevelLoad * 9f)); if (ours && vortex(shaft) > .2f) aircraft.ShakeAircraft(vortex(shaft) * .02f, 0f); }
        else
        {
            float vh = Mathf.Sqrt(mass * G / (2 * rho * Area)) + 3f, x = -climb / vh, bad = Mathf.InverseLerp(.55f, .85f, x) * Mathf.InverseLerp(2.1f, 1.8f, x) * Mathf.InverseLerp(.95f, .45f, across / vh) * (aircraft.radarAlt > 6f ? 1 : 0);
            vortex(shaft) = Mathf.Lerp(vortex(shaft), bad, (bad > vortex(shaft) ? 1.2f : .8f) * dt); float deep = Mathf.Clamp01(vortex(shaft) * 1.8f - .1f), left = mass * G * (.90f - .22f * asked) * (1 + .06f * Mathf.Sin(Time.timeSinceLevelLoad * 9f)); if (t > left) t = Mathf.Lerp(t, left, deep);
            if (ours && vortex(shaft) > .15f) aircraft.ShakeAircraft(vortex(shaft) * .03f, 0f);
            if (deep > .5f != ringed) { ringed = !ringed; if (ours) BlueThunderPlugin.Log.LogInfo(ringed ? $"vortex ring state: sinking at {-climb:f1} m/s" : $"out of vortex ring state at {across:f1} m/s across, {climb:f1} m/s up"); }
        }
        thrust = t;

        // what the rotor costs to turn
        float mach = (tip + across) / 335f, waste = Solidity * (DragBase * (1 + 4.65f * mu * mu) + .09f * Mathf.Max(mach - .80f, 0) + .05f * stalled) / 8 * rho * Area * tip * tip * tip, cost = t * (climb + inflow * (inflow > 0 ? Extra : 1)) + waste * Mathf.Max(whole, .3f);
        float fanCost = fanBroken(fan) ? 0 : FanPower * Mathf.Pow(Mathf.Abs(fanNow), 1.5f) / Mathf.Sqrt(2 * rho * 2.5f) / .62f;

        // engines: ask for what is needed, tail fan first
        float can = 0, now = 0; foreach (var e in engines) if (e != null) { now += e.GetPower(); if (e.IsOperable()) can += e.GetMaxPower() * Mathf.Min(rho / 1.225f, 1f) * Mathf.Clamp01(e.GetRPMRatio()); }
        float full = Mathf.Max(engines.Sum(e => e != null ? e.GetMaxPower() : 0), 1f), start = Mathf.Clamp01(progress(shaft)); if (progress(shaft) < 1 && now > full * .02f) progress(shaft) += (w < .9f * w0 ? .03f : .2f) * dt;
        float demand = Mathf.Max(cost, 0) + fanCost + 12000f + inertia(shaft) * w0 * (w0 - w) * 2.5f; if (!unfolded(shaft)) demand = .1f * full; float throttle = Mathf.Clamp(demand / Mathf.Max(can, 1f), .03f, 1f); lever += (throttle - lever) * Mathf.Min(dt / GovernorLag, 1); foreach (var e in engines) if (e != null) e.Throttle(live && aircraft.Ignition ? lever : 0);
        float rest = Mathf.Max(now - fanCost, 0) * health(shaft), torque = free(shaft) || !unfolded(shaft) ? 0 : Mathf.Min(rest / Mathf.Max(w, 4f), TorqueMax * start); power(shaft) = rest; fanHas(fan) = fanCost;
        // the governor: with nothing left in the engines it eases the blade pitch until the rotor keeps its speed
        if (can > .1f * full && start >= 1 && live) { float short_ = (.992f - w / w0), overload = (Mathf.Max(cost, 0) + fanCost + 12000f - can) / full; eased = Mathf.Clamp(eased + (Mathf.Clamp(short_ * 6f, -.25f, .5f) + Mathf.Clamp(overload * 1.2f, -.25f, .5f)) * dt, 0, .20f); } else eased = Mathf.MoveTowards(eased, 0, .1f * dt);

        engineTorque(shaft) = torque; rotorTorque(shaft) = -cost / Mathf.Max(w, 4f); w = Mathf.Max(w + (torque + rotorTorque(shaft) - 250f * Mathf.Clamp01(w)) * dt / inertia(shaft), 0); w = Mathf.Min(w, w0 * 1.25f); Fold(dt, ref w); omega(shaft) = w; ratio(shaft) = w / limit(shaft); thrustShown(shaft) = t;
        Turn(dt, w, pitch, t); if (unfolded(shaft)) foreach (var b in blade) b.CheckCollisions();
        Fan(dt, rho, w, ours); if (!ours) return;
        Airframe(rho);
        // the disc leans just enough to cancel the sideways push of the tail fan, so it hovers without creeping
        var force = t * (up + fore * tiltAhead + side * tiltRight).normalized; hub.rb.AddForce(force); hub.rb.AddTorque(HubStiff * Mathf.Clamp01(w / w0) * (side * tiltAhead - fore * tiltRight) - up * torque);
        if (!fanBroken(fan) && fanPart(fan) != null && !fanPart(fan).IsDetached()) { float lean = Mathf.Clamp(fanNow, -.2f * Mathf.Abs(t), .2f * Mathf.Abs(t)); hub.rb.AddForceAtPosition(side * lean, mast.position + up * (transform.InverseTransformPoint(fanAxis(fan).position).y - transform.InverseTransformPoint(mast.position).y)); }
        if (lost.sqrMagnitude > .01f) { var pull = Vector3.ClampMagnitude(-lost * (18.75f * w * w * R * .5f), 26000f); hub.rb.AddForce(pull); hub.rb.AddTorque(Vector3.Cross(-lost, up) * (Mathf.Abs(t) * R * .12f)); }
    }
    float lever;

    // the tail fan: thrust follows the pedals quickly and stays full as long as the rotor turns
    void Fan(float dt, float rho, float w, bool ours)
    {
        if (fanBroken(fan) || fanPart(fan) == null || fanPart(fan).IsDetached()) { fanNow = 0; return; }
        float k = Mathf.Clamp01(w / Mathf.Max(nominal(shaft), 1f)), can = k * k * Mathf.Min(rho / 1.1f, 1); if (!ours) fanWant = engineTorque(shaft) / arm; fanNow += (Mathf.Clamp(fanWant, -FanLeft * can, FanRight * can) - fanNow) * Mathf.Min(dt / FanLag, 1); fanRpm(fan) = w * 9.5493f * FanGear; fanThrust(fan) = fanNow;
        if (ours && fanPart(fan).rb != null) { var at = fanAxis(fan); fanPart(fan).rb.AddForceAtPosition(at.forward * fanNow, at.position); }
    }

    void Airframe(float rho)
    {
        var rb = aircraft.rb; var wind = NetworkSceneSingleton<LevelInfo>.i != null ? NetworkSceneSingleton<LevelInfo>.i.GetWind(aircraft.GlobalPosition()) : Vector3.zero; var u = transform.InverseTransformDirection(rb.linearVelocity - wind); var pull = -.5f * rho * new Vector3(DragSide * u.x * Mathf.Abs(u.x), DragUp * u.y * Mathf.Abs(u.y), DragAhead * u.z * Mathf.Abs(u.z)); rb.AddForceAtPosition(transform.TransformDirection(Vector3.ClampMagnitude(pull, 3f * mass * G)), transform.TransformPoint(centre));
        foreach (var f in fins)
        {
            if (f.part == null || f.part.IsDetached() || f.part.rb == null) continue; var at = f.part.transform.TransformPoint(f.at); var n = f.part.transform.TransformDirection(f.normal); var a = f.part.rb.GetPointVelocity(at) - wind; float v = a.magnitude; if (v < 3f) continue;
            float angle = Mathf.Asin(Mathf.Clamp(-Vector3.Dot(a, n) / v, -1, 1)) + f.set * Mathf.Clamp01(Vector3.Dot(a, transform.forward) / v); f.part.rb.AddForceAtPosition(n * (.5f * rho * v * v * f.area * Mathf.Clamp(3.4f * angle, -1, 1)), at);
        }
    }

    // Parked with cold engines the rotor stops with its blades at the four corners and they swing back over the tail boom; starting the engines swings them out again before the rotor may turn. Every player's game does this by itself.
    const float FoldTime = 7f, OutTime = 4.5f, BackFront = 161f, BackRear = 175f; float fold = -1, parked; bool square; Quaternion[] arms; Transform[] roots;
    void Fold(float dt, ref float w)
    {
        if (arms == null) { roots = blade.Select(b => b.hinge).ToArray(); arms = roots.Select(h => h.localRotation).ToArray(); }
        bool down = aircraft.radarAlt < aircraft.definition.spawnOffset.y + 1f; if (fold < 0) { square = down && w < .5f && progress(shaft) < .5f; fold = square ? 1 : 0; if (square) position(shaft) = Mathf.PI / 4; }
        bool rest = !aircraft.Ignition && !aircraft.disabled && down && health(shaft) > .5f && blade.All(b => b != null && b.GetLength() > R * .97f);
        if (rest && !square && w < .6f) { float quarter = Mathf.PI / 2, left = Mathf.Repeat(quarter / 2 - Mathf.Repeat(position(shaft), quarter), quarter); w = .6f; if (left <= w * dt * 1.5f) { position(shaft) += left; w = 0; square = true; BlueThunderPlugin.Log.LogInfo("rotor stopped square"); } }
        if (square) { if (rest || fold > 0) w = 0; else if (w > .8f) square = false; }
        parked = rest && square ? parked + dt : 0; float was = fold; if (rest && parked > 1.5f) fold = Mathf.Min(fold + dt / FoldTime, 1); else if (!rest) fold = Mathf.Max(fold - dt / OutTime, 0); if (fold > 0 && aircraft.radarAlt > aircraft.definition.spawnOffset.y + 4f) { fold = was = 0; square = false; unfolded(shaft) = true; for (int i = 0; i < roots.Length; i++) if (roots[i] != null) roots[i].localRotation = arms[i]; return; } // in the air already when this player's game first saw it
       
        if (fold != was && (fold == 0 || fold == 1)) BlueThunderPlugin.Log.LogInfo("rotor blades " + (fold == 1 ? "folded" : "spread")); unfolded(shaft) = fold <= 0; if (fold <= 0 && was <= 0) return;
        float s = Mathf.SmoothStep(0, 1, fold), a = position(shaft) * Mathf.Rad2Deg; for (int i = 0; i < roots.Length; i++) { if (roots[i] == null) continue; float at = Mathf.DeltaAngle(0, a + arms[i].eulerAngles.y), to = Mathf.Sign(at) * (Mathf.Abs(at) < 90 ? BackFront : BackRear); roots[i].localRotation = arms[i] * Quaternion.Euler(0, (to - at) * s, 0); }
    }

    // drawing: the blades turn, cone up under load, sag when slow, and tilt with the disc
    void Turn(float dt, float w, float pitch, float t)
    {
        var h = head(shaft); float a = position(shaft) + w * dt; if (a > 2 * Mathf.PI) a -= 2 * Mathf.PI; position(shaft) = a; h.localEulerAngles = new Vector3(0, a * Mathf.Rad2Deg, 0); float k = Mathf.Clamp01(w / nominal(shaft)), cone = Mathf.Clamp(t / 33000f * .055f, -.03f, .12f) * k * k - .07f * (1 - k) * (1 - k);
        foreach (var b in blade) { var d = transform.InverseTransformDirection(b.hinge.forward); float f = Mathf.Max(cone - (d.z * tiltAhead + d.x * tiltRight) * k, DroopStop); if (fold > 0) f = Mathf.Lerp(f, b.hinge.localPosition.z * Mathf.Cos(position(shaft)) - b.hinge.localPosition.x * Mathf.Sin(position(shaft)) > 0 ? .012f : -.045f, Mathf.Clamp01(fold * 2)); flap(b) = f; spin(b) = w; b.transform.localEulerAngles = new Vector3(-f * Mathf.Rad2Deg, 0, (pitch + (d.z * tiltRight - d.x * tiltAhead) * .8f) * Mathf.Rad2Deg); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(RotorShaft), "FixedUpdate")] static bool Rotor(RotorShaft __instance) { if (!byShaft.TryGetValue(__instance, out var f) || !f.enabled) return true; f.Step(); return false; }
    [HarmonyPrefix, HarmonyPatch(typeof(DuctedFan), "FixedUpdate")] static bool Tail(DuctedFan __instance) => !byFan.TryGetValue(__instance, out var f) || !f.enabled || fanBroken(__instance);
    [HarmonyPrefix, HarmonyPatch(typeof(Transmission), "FixedUpdate")] static bool Box(Transmission __instance) => !byBox.TryGetValue(__instance, out var f) || !f.enabled;
    // A computer pilot fires guns, rockets and grenades only while the nose is within a fraction of a degree of the aim point, but steers with a plain pull towards it, which leaves a degree or two over for good.
    // So it is shown the point a little further on: twice the error, plus what has kept being left over. Only while it lines up a shot.
    Vector2 leftover; static readonly AccessTools.FieldRef<Autopilot, Aircraft> flown = AccessTools.FieldRefAccess<Autopilot, Aircraft>("aircraft");
    [HarmonyPrefix, HarmonyPatch(typeof(AutopilotHelo), nameof(AutopilotHelo.BoresightAim))]
    static void Aim(AutopilotHelo __instance, ref GlobalPosition aimPoint)
    {
        var a = flown(__instance); if (a == null || !byCraft.TryGetValue(a, out var f) || !f.enabled) return; var d = aimPoint - a.GlobalPosition(); float far = d.magnitude; if (far < 1f) return;
        var l = a.transform.InverseTransformDirection(d / far); if (l.z < .5f) { f.leftover = Vector2.zero; return; } var off = new Vector2(Mathf.Atan2(l.x, l.z), Mathf.Asin(Mathf.Clamp(l.y, -1, 1))) * Mathf.Rad2Deg;
        f.leftover = off.magnitude < AimNear ? Vector2.ClampMagnitude(f.leftover + Vector2.Scale(off, AimLearn) * Time.fixedDeltaTime, AimMost) : Vector2.zero; var to = off + Vector2.ClampMagnitude(Vector2.Scale(off, AimMore), 4f) + f.leftover;
        aimPoint = a.GlobalPosition() + a.transform.rotation * Quaternion.Euler(-to.y, to.x, 0) * Vector3.forward * far;
    }
    const float AimNear = 7f, AimMost = 6f; static readonly Vector2 AimLearn = new Vector2(.6f, 1.6f), AimMore = new Vector2(1.2f, 1f); // degrees; sideways and up: degrees a second per degree, times
    [HarmonyPatch] static class Stick
    {
        static System.Reflection.MethodBase TargetMethod() => AccessTools.Method(typeof(HeloControlsFilter).GetNestedType("HeloFlyByWire", System.Reflection.BindingFlags.NonPublic), "Filter");
        static bool Prefix(Aircraft aircraft, ControlInputs inputs, Vector3 localAngularVelocity) { if (!byCraft.TryGetValue(aircraft, out var f) || !f.enabled) return true; f.Steer(inputs, localAngularVelocity); return false; }
    }
    public static void Install() { Harmony.CreateAndPatchAll(typeof(FlightModel)); Harmony.CreateAndPatchAll(typeof(Stick)); }
}
