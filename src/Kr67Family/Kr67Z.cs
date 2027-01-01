#if KR67Z_LAB
using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Mirage;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JpT.NuclearOption.Kr67Family
{
    // Single-seat high-speed Ifrit. Uses the native airframe and standard UVs.
    public sealed class Kr67Z : MonoBehaviour
    {
        internal const string Key = "JP_KR67_Z";
        private const int Id = 0x6767000b;
        internal static AircraftDefinition Variant { get; private set; }
        private static readonly FieldInfo Stages = AccessTools.Field(typeof(JetNozzle), "afterburners");
        private static readonly FieldInfo Rating = AccessTools.Field(Stages.FieldType.GetElementType(), "thrust");
        [SerializeField] private Aircraft owner;
        [SerializeField] private float[] nominal;
        private object[] stages;
        private float last = -1f;

        private static object[] Read(JetNozzle nozzle) =>
            ((Array)Stages.GetValue(nozzle)).Cast<object>().ToArray();

        // Applied once on the inactive Z clone. Leave live damage scaling and the FBW alone.
        private static void Reinforce(Aircraft plane)
        {
            const float strength = 1.5f;
            foreach (var part in plane.GetComponentsInChildren<AeroPart>(true))
            {
                if (part.Joints == null) continue;
                foreach (var link in part.Joints)
                {
                    if (link == null || !link.connectedPart) continue;
                    if (link.breakForce > 0f && link.breakForce <= float.MaxValue / strength)
                        link.breakForce *= strength;
                    if (link.breakTorque > 0f && link.breakTorque <= float.MaxValue / strength)
                        link.breakTorque *= strength;
                }
            }
        }

        private static void Configure(Aircraft plane)
        {
            plane.gameObject.AddComponent<Kr67ZAssist>();
            var engines = plane.GetComponentsInChildren<Turbojet>(true);
            if (engines.Length != 2) throw new InvalidOperationException("KR-67Z expects two donor engines.");
            foreach (var engine in engines)
            {
                if (!(engine.maxThrust > 0f)) throw new InvalidOperationException("Missing Ifrit rating.");
                engine.maxThrust *= Kr67ZProfile.Rating;
                // Altitude and transition are applied once per nozzle, including reheat.
                AccessTools.Field(typeof(Turbojet), "altitudeThrust").SetValue(engine,
                    AnimationCurve.Linear(0f, 1f, Kr67ZProfile.Ceiling, 1f));
                AccessTools.Field(typeof(Turbojet), "minDensity").SetValue(engine, -.001f);
                AccessTools.Field(typeof(Turbojet), "maxSpeed").SetValue(engine, Kr67ZProfile.FadeEnd);
                var nozzles = (JetNozzle[])AccessTools.Field(typeof(Turbojet), "nozzles").GetValue(engine);
                if (nozzles.Length == 0) throw new InvalidOperationException("Missing Ifrit exhaust.");
                foreach (var nozzle in nozzles)
                {
                    if (!nozzle || !nozzle.transform.IsChildOf(plane.transform) || nozzle.GetComponent<Kr67Z>())
                        throw new InvalidOperationException("Unexpected Ifrit nozzle binding.");
                    var z = nozzle.gameObject.AddComponent<Kr67Z>();
                    z.owner = plane;
                    z.nominal = Read(nozzle).Select(stage => (float)Rating.GetValue(stage) * Kr67ZProfile.Rating).ToArray();
                    if (z.nominal.Length == 0) throw new InvalidOperationException("Missing Ifrit reheat.");
                }
            }
        }

        internal static float AvailableOutput(Aircraft owner)
        {
            float target = owner ? Kr67ZProfile.Output(owner.transform.position.y - Datum.LocalSeaY, owner.speed) : 0f;
            // Match multiplayer flight to the stock game's supported speed envelope.
            // Taper the actual dry and reheat thrust together, including in a tailwind.
            if (owner && GameManager.gameState == GameState.Multiplayer)
            {
                var rb = owner.CockpitRB();
                float speed = rb ? rb.linearVelocity.magnitude : owner.speed;
                target *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(760f, 850f, speed));
            }
            // A deliberate brake command takes priority over both thrust stages.
            if (owner && owner.radarAlt>3f && owner.GetInputs() is ControlInputs controls)
                target *= 1f-Mathf.Clamp01(controls.brake);
            return target;
        }

        internal void Scale(ref float thrust)
        {
            float gain = Kr67ZProfile.Recover(last, AvailableOutput(owner), Time.fixedDeltaTime);
            thrust = gain > 0f ? thrust * gain : 0f;
            if (stages != null && gain == last) return;
            if (stages == null) stages = Read(GetComponent<JetNozzle>());
            for (int i = 0; i < stages.Length; i++) Rating.SetValue(stages[i], nominal[i] * gain);
            last = gain;
        }

        internal static void Extend(Hangar hangar, AircraftDefinition donor, FieldInfo field)
        {
            if (Variant && field.GetValue(hangar) is AircraftDefinition[] available &&
                available.Contains(donor) && !available.Contains(Variant))
                field.SetValue(hangar, available.Append(Variant).ToArray());
        }

        internal static void Register(Encyclopedia catalog, AircraftDefinition donor)
        {
            if (Variant) return;
            if (Encyclopedia.Lookup.ContainsKey(Key) || catalog.IndexLookup.OfType<UnitDefinition>().Any(d =>
                d && d.unitPrefab && d.unitPrefab.TryGetComponent<NetworkIdentity>(out var id) && id.PrefabHash == Id))
                throw new InvalidOperationException("KR-67Z registration conflict.");
            var holder = new GameObject("KR-67Z template");
            holder.SetActive(false);
            Object.DontDestroyOnLoad(holder);
            var copy = Object.Instantiate(donor);
            var parameters = Object.Instantiate(donor.aircraftParameters);
            try
            {
                var prefab = Object.Instantiate(donor.unitPrefab, holder.transform, false);
                var plane = prefab.GetComponent<Aircraft>();
                Reinforce(plane);
                Configure(plane);
                copy.name = copy.jsonKey = prefab.name = Key;
                copy.unitName = parameters.aircraftName = "KR-67Z Ifrit";
                copy.code = "KR-67Z";
                copy.description = "Experimental Ifrit with a reinforced airframe and a simulated high-speed scramjet mode.";
                copy.aircraftParameters = parameters;
                copy.unitPrefab = prefab;
                ((Unit)plane).definition = copy;
                prefab.GetComponent<NetworkIdentity>().PrefabHash = Id;
                prefab.SetActive(true);
                ((INetworkDefinition)copy).LookupIndex = catalog.IndexLookup.Count;
                catalog.IndexLookup.Add(copy);
                Encyclopedia.Lookup.Add(Key, copy);
                catalog.aircraft.Add(copy);
                Variant = copy;
            }
            catch
            {
                if (Encyclopedia.Lookup.TryGetValue(Key, out var item) && item == copy) Encyclopedia.Lookup.Remove(Key);
                catalog.IndexLookup.Remove(copy);
                catalog.aircraft.Remove(copy);
                Object.Destroy(holder);
                Object.Destroy(parameters);
                Object.Destroy(copy);
                throw;
            }
            var field = AccessTools.Field(typeof(Hangar), "availableAircraft");
            foreach (var h in Resources.FindObjectsOfTypeAll<Hangar>()) Extend(h, donor, field);
        }
    }

    // One controller per aircraft. Only mix into the stock servo, never write the
    // transform or velocity. Roll, rudder and normal-altitude flight stay native.
    public sealed class Kr67ZAssist : MonoBehaviour
    {
        private float height, trim, input;
        private bool engaged;

        internal static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(Turbojet), "UseFuel"),
                prefix: new HarmonyMethod(typeof(Kr67ZAssist), nameof(HighSpeedBurn)));
            harmony.Patch(AccessTools.Method(typeof(ControlsFilter.FlyByWire), "Filter"),
                prefix: new HarmonyMethod(typeof(Kr67ZAssist), nameof(Begin)),
                postfix: new HarmonyMethod(typeof(Kr67ZAssist), nameof(End)));
        }

        // Scale the native once-per-engine debit, including active reheat.
        // Never take fuel separately or charge for power the limiter cut.
        private static void HighSpeedBurn(Aircraft ___aircraft, ref float __0)
        {
            if (!___aircraft || !___aircraft.LocalSim || !(__0 > 0f) ||
                !___aircraft.TryGetComponent<Kr67ZAssist>(out _) || !(___aircraft.speed > 480f)) return;
            var input = ___aircraft.GetInputs();
            if (input == null) return;
            float power = Mathf.Clamp01(input.throttle) * Kr67Z.AvailableOutput(___aircraft);
            float ramp = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(480f, 1200f, ___aircraft.speed));
            if (power > 0f) __0 *= 1f + .8f * power * ramp;
        }

        private static void Begin(Aircraft __0, ControlInputs __1, bool __3, out Kr67ZAssist __state)
        {
            __state = null;
            if (!__0 || !__0.TryGetComponent<Kr67ZAssist>(out var assist)) return;
            if (!__3 || !__0.LocalSim || __0.disabled || __0.gearDeployed || !__0.Player)
            {
                assist.engaged = false;
                return;
            }
            assist.input = __1.pitch;
            __state = assist;
        }

        private static void End(Aircraft __0, ControlInputs __1, Vector3 __2, Kr67ZAssist __state)
        {
            if (__state) __state.Mix(__0, __1, __2);
        }

        private static float Fade(float lo, float hi, float x) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(lo, hi, x));

        private void Mix(Aircraft aircraft, ControlInputs controls, Vector3 rates)
        {
            var body = aircraft.CockpitRB();
            if (!body) { engaged = false; return; }
            var frame = body.transform;
            float alt = aircraft.transform.position.y - Datum.LocalSeaY;
            Vector3 flow = frame.InverseTransformDirection(body.velocity - aircraft.GetWindVelocity());
            float upright = frame.up.y;
            float alpha = -Mathf.Atan2(flow.y, flow.z) * Mathf.Rad2Deg;
            float blend = Fade(16000f, 21500f, alt) * Fade(700f, 1050f, flow.z) *
                Fade(.17f, .5f, upright) * (1f - Fade(13f, 22f, Mathf.Abs(alpha)));
            if (!(blend > 0f)) { engaged = false; return; }
            if (!engaged)
            {
                height = alt;
                trim = 0f;
                engaged = true;
            }

            float dt = Time.fixedDeltaTime;
            float stick = Fade(.025f, .15f, Mathf.Abs(input));
            if (stick > 0f || blend < .5f) height = alt;
            height = Mathf.Clamp(height, alt - 100f, alt + 100f);
            float recovery = Mathf.Clamp((height - alt) * .065f - body.velocity.y * .45f, -7f, 10f);
            float target = (9.81f + recovery * (1f - stick)) / Mathf.Max(.45f, upright) - input * 24f;
            float pressure = Mathf.Max(3000f, .5f * aircraft.airDensity * flow.sqrMagnitude);
            float aim = Mathf.Clamp(target * 3300f / pressure, -5f, 11f);
            float error = aim - alpha;
            trim = Mathf.Clamp(trim + error * .07f * blend * dt, -.28f, .28f);
            // The same pitch pulse can overdrive the stock servo on the way up
            // through denser air. Scale the fast terms, retaining steady trim.
            float authority = Mathf.Min(1f, 13500f / pressure);
            float travel = .12f + .78f * authority;
            float elevator = Mathf.Clamp(-trim - authority * (error * .085f + rates.x * 1.65f),
                -travel, Mathf.Min(.8f, travel));
            controls.pitch = Mathf.Lerp(controls.pitch, elevator, blend);
        }
    }
}
#endif
