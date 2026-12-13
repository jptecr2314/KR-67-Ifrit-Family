using System;
using HarmonyLib;
using Japensou.NuclearOption.VortexConventional;
using UnityEngine;
using FlyByWire = ControlsFilter.FlyByWire;

#if FS32SV_RUNTIME
namespace Japensou.NuclearOption.Fs32SV
#else
namespace Japensou.NuclearOption.Kr67Family
#endif
{
    public sealed class NgadFlightControls : MonoBehaviour
    {
        private const float Gravity = 9.81f;
        private const float ReferenceG = 9.2f;
        private const float MaximumAlpha = 36f;
        private const float NegativeGBudgetRatio = .46f;
        private const float NativeCorner = 160f;
        private const float NativePitchRate = .75f;
        private const float NativeRollRate = 5.05f;
        private const float YawTightness = 1.2f;
        private const float ManualPitchReferencePressure = 17_000f;
        private static readonly AccessTools.FieldRef<Aircraft, Vector3> Acceleration =
            AccessTools.FieldRefAccess<Aircraft, Vector3>("accel");
        private static readonly AccessTools.FieldRef<FlyByWire, Vector3> Raw =
            AccessTools.FieldRefAccess<FlyByWire, Vector3>("rawInputs");
        private static readonly AccessTools.FieldRef<FlyByWire, float> NativeWeight =
            AccessTools.FieldRefAccess<FlyByWire, float>("limitFactorSmoothed");
        private static readonly AccessTools.FieldRef<FlyByWire, float> PitchBias =
            AccessTools.FieldRefAccess<FlyByWire, float>("pitchAdjuster");

        [SerializeField] private string definitionKey;
        private readonly Fs20PitchGovernor governor = new Fs20PitchGovernor();
        private Vector3 raw, manual;
        private float heldSlope, heldBank, assistWeight, coordinatedYaw;
        private float pitchUp, pathUp, rollTransport;
        private float pitchMemory, pitchLead, assistedPitch, highPressureAssist, slopeTrim;
        private bool engaged, sampled;
        internal float RollRequest { get; private set; }

        internal static void Install(Harmony harmony) =>
            harmony.Patch(AccessTools.Method(typeof(FlyByWire), "Filter"),
                prefix: new HarmonyMethod(typeof(NgadFlightControls), nameof(Prepare)),
                postfix: new HarmonyMethod(typeof(NgadFlightControls), nameof(Complete)));

#if !FS32SV_RUNTIME
        internal static void Configure(Aircraft aircraft) => Configure(aircraft, Kr67NgadPlugin.Key);
#endif

        internal static void Configure(Aircraft aircraft, string key)
        {
            if (string.IsNullOrEmpty(key))
                throw new ArgumentException("An aircraft definition key is required.", nameof(key));
            var filter = aircraft.GetControlsFilter();
            if (!filter) throw new InvalidOperationException("No native flight controls filter for " + key + ".");
            var controller = aircraft.gameObject.AddComponent<NgadFlightControls>();
            controller.definitionKey = key;
            var fbw = filter.GetFlyByWire();
            fbw.Enabled = true;
            Set(fbw, "gLimitPositive", ReferenceG);
            Set(fbw, "cornerSpeed", NativeCorner);
            Set(fbw, "maxPitchAngularVel", NativePitchRate);
            Set(fbw, "pFactorFast", 6.8f);
            Set(fbw, "dFactorFast", .4f);
            Set(fbw, "alphaLimiterStrength", 0f);
            Set(fbw, "yawTightness", YawTightness);
            Set(fbw, "maxRollAngularVel", NativeRollRate);
            Set(fbw, "rollTightness", .84f);
            Set(fbw, "rollTrimRate", .22f);
            AccessTools.Field(typeof(FlyByWire), "inputSmoothing").SetValue(fbw, Vector3.zero);
        }

        private static void Set(FlyByWire fbw, string field, float value) =>
            AccessTools.Field(typeof(FlyByWire), field).SetValue(fbw, value);

        private static void Prepare(FlyByWire __instance, Aircraft __0, ControlInputs __1, Vector3 __2, bool __3,
            out NgadFlightControls __state)
        {
            __state = null;
            if (!__0 || !__0.definition ||
                !__0.TryGetComponent<NgadFlightControls>(out var controller) ||
                controller.definitionKey != __0.definition.jsonKey)
                return;
            var body = __0.CockpitRB();
            if (!body) return;

            var frame = body.transform;
            Vector3 flow = frame.InverseTransformDirection(body.velocity - __0.GetWindVelocity());
            if ((__0.gearDeployed && __0.radarAlt < 3f) || flow.sqrMagnitude < 18f * 18f)
            {
                controller.engaged = controller.sampled = false;
                controller.RollRequest = controller.coordinatedYaw = 0f;
                controller.governor.Reset();
                return;
            }

            controller.ShapeRequest(__instance, __0, __1, __2, __3, frame, flow);
            __state = controller;
        }

        private static void Complete(FlyByWire __instance, ControlInputs __1, NgadFlightControls __state)
        {
            if (!__state) return;
            float assist = __state.assistWeight;
            float yaw = Mathf.Clamp(__1.yaw + Mathf.Clamp(__state.coordinatedYaw *
                YawTightness * __instance.GetRemapFactor(), -.56f, .56f), -1f, 1f);
            float nativePitch = Mathf.Clamp(__1.pitch + __state.pitchLead, -1f, 1f);
            float assisted = Mathf.Lerp(nativePitch, __state.assistedPitch, __state.highPressureAssist);
            __1.pitch = Mathf.Lerp(__state.manual.x, assisted, assist);
            __1.yaw = Mathf.Lerp(__state.manual.y, yaw, assist);
            __1.roll = Mathf.Lerp(__state.manual.z, __1.roll, assist);
            // Keep the native pitch state aligned with the command actually sent to the actuator.
            float nativePitchWeight = assist * (1f - __state.highPressureAssist);
            if (nativePitchWeight < 1f)
                PitchBias(__instance) = Mathf.Lerp(PitchBias(__instance), __1.pitch, (1f - nativePitchWeight) * .62f);
            Raw(__instance) = __state.raw;
        }

        private void ShapeRequest(FlyByWire fbw, Aircraft aircraft, ControlInputs input, Vector3 rates, bool assist,
            Transform frame, Vector3 flow)
        {
            float dt = Time.fixedDeltaTime;
            raw = new Vector3(input.pitch, input.yaw, input.roll);
            RollRequest = raw.z;
            float speed = flow.magnitude;
            float eas = Fs20FlightEnvelope.EquivalentSpeed(speed, aircraft.airDensity);
            float speedPressure = aircraft.speed * aircraft.speed * aircraft.airDensity /
                (NativeCorner * NativeCorner * 1.225f);
            float remap = 1f / Mathf.Max(1f, speedPressure);
            float fullLoadRate = ReferenceG * Gravity / Mathf.Max(aircraft.speed, NativeCorner * .75f) *
                Mathf.Clamp(speedPressure, .30f, 1f);
            float limitWeight = Mathf.Lerp(NativeWeight(fbw), (assist || speedPressure > 1.2f) ? 1f : 0f, dt);
            float fullRate = Mathf.Lerp(NativePitchRate, fullLoadRate, limitWeight);

            Vector3 gravity = frame.InverseTransformDirection(Physics.gravity);
            Vector3 acceleration = frame.InverseTransformDirection(Acceleration(aircraft)) * Gravity;
            float load = (acceleration.y - gravity.y) / Gravity;
            float alpha = -Mathf.Atan2(flow.y, flow.z) * Mathf.Rad2Deg;
            float beta = Mathf.Atan2(flow.x, new Vector2(flow.y, flow.z).magnitude);
            Vector3 airVelocity = frame.TransformDirection(flow);
            float slope = Mathf.Atan2(airVelocity.y, new Vector2(airVelocity.x, airVelocity.z).magnitude);
            float bank = Mathf.Atan2(gravity.x, -gravity.y) * Mathf.Rad2Deg;
            if (!engaged)
            {
                heldSlope = slope;
                heldBank = bank;
                assistWeight = assist ? 1f : 0f;
                pitchMemory = 0f;
                pitchLead = 0f;
                slopeTrim = 0f;
                engaged = true;
            }
            assistWeight = Mathf.MoveTowards(assistWeight, assist ? 1f : 0f, dt / .38f);

            float capture = Blend(35f, 60f, flow.z) * (1f - Blend(18f, 30f, Mathf.Abs(alpha))) *
                (1f - Blend(55f, 78f, Mathf.Abs(bank))) * (1f - Blend(31f, 49f, Mathf.Abs(slope) * Mathf.Rad2Deg));
            if (capture < .5f || Mathf.Abs(raw.x) > .035f)
                heldSlope = slope;
            if (capture < .5f || Mathf.Abs(raw.z) > .035f)
                heldBank = Mathf.Clamp(bank - rates.z * Mathf.Rad2Deg * .13f, -68f, 68f);
            float pitchNeutral = (1f - Blend(.035f, .25f, Mathf.Abs(raw.x))) * capture;
            float rollNeutral = (1f - Blend(.035f, .25f, Mathf.Abs(raw.z))) * capture;

            float fast = Blend(145f, 305f, eas);
            float pitch = raw.x * Mathf.Lerp(Mathf.Lerp(.76f, .52f, fast), 1f, Blend(0f, .75f, Mathf.Abs(raw.x)));
            float roll = Shape(raw.z, Mathf.Lerp(.72f, .46f, fast));
            float assistedRoll = roll;
#if !FS32SV_RUNTIME
            // Preserve fine corrections and full stick. Quicken bank reversals
            // in the mid-stick range where the native speed remap softens roll.
            float rollBlend = Blend(135f, 220f, eas) * Blend(.035f, .20f, Mathf.Abs(raw.z)) *
                (1f - Blend(14f, 26f, Mathf.Abs(alpha)));
            assistedRoll = Mathf.Lerp(roll, raw.z, rollBlend);
#endif
            float yaw = Shape(raw.y, .65f);
            float gravityLoad = -gravity.y / Gravity;

            // FS-20EX 0.7.6.8 player law: request load with airflow available, then
            // predict the incidence ceiling using the local flow transport.
            float budget = ReferenceG * Mathf.Clamp(15_000f / Mathf.Max(15_000f, aircraft.GetMass()), .83f, 1f);
            if (flow.z > 25f)
            {
                float ceiling = ObserveIncidence(flow, acceleration, rates, alpha, dt);
                float reserve = governor.Step(-1f, speed, load, alpha, budget, MaximumAlpha, dt,
                    fullRate / budget, -rates.x, gravityLoad, Vector3.Dot(acceleration, flow) / speed,
                    alphaRateCeiling: ceiling);
                if (pitch < 0f)
                    pitch = Mathf.Max(PitchDemand(pitch, flow, eas, budget, gravityLoad, load, fullRate),
                        Mathf.Min(0f, reserve));
                else if (pitch > 0f)
                {
                    float negativeBudget = budget * NegativeGBudgetRatio;
                    float pushRate = Mathf.Max(0f, negativeBudget + gravityLoad) * Gravity / Mathf.Max(75f, speed);
                    float pushReserve = (1f - Blend(17f, 28f, -alpha)) *
                        (1f - Blend(negativeBudget - .75f, negativeBudget + .45f, -load));
                    pitch = Mathf.Min(pitch, pushRate / Mathf.Max(.08f, fullRate)) * pushReserve;
                }
                ApplyLoadTracking(fbw, load, budget, remap, dt);
            }
            else
            {
                sampled = false;
                governor.Reset();
            }

            // Feed a bounded portion of a growing stick request directly to the
            // pitch actuator while the stock rate servo takes up the command.
            float direction = Mathf.Sign(pitch);
            float rise = Mathf.Abs(pitch) - pitchMemory * direction;
            float desiredLead = direction * Mathf.Clamp(rise * 1.75f * (.85f + .15f * remap), 0f, .56f) *
                Blend(.035f, .14f, Mathf.Abs(raw.x));
            pitchLead = Mathf.MoveTowards(pitchLead, desiredLead, 24f * dt);
            pitchMemory = Mathf.Lerp(pitchMemory, pitch, 1f - Mathf.Exp(-dt / .55f));

            float holdLoad = Mathf.Cos(slope) / Mathf.Max(.58f, Mathf.Cos(bank * Mathf.Deg2Rad));
            float normalError = Mathf.Clamp(holdLoad - load, -1.2f, 1.2f);
            float holdPitchRate = Mathf.Clamp((heldSlope - slope) * 1.45f +
                normalError * Gravity / Mathf.Max(60f, speed) * .9f, -.16f, .16f);
            float holdRollRate = Mathf.Clamp(Mathf.DeltaAngle(bank, heldBank) * .032f, -.64f, .64f);

            float coordination = (gravity.x + rates.z * flow.y) / Mathf.Max(35f, flow.z);
            float coordinationWeight = Blend(35f, 70f, flow.z) * Blend(.55f, .82f, flow.z / speed);
            float betaDegrees = Mathf.Abs(beta) * Mathf.Rad2Deg;
            float pedal = Mathf.Abs(raw.y);
            float slow = 1f - Blend(100f, 160f, eas);
            // As on the FS-20NA, yaw rate includes turn coordination plus
            // pilot demand. The pedal fades beta feedback but leaves a reserve.
            float pedalRelease = 1f - Blend(.02f, .24f, pedal);
            float pedalScale = yaw * beta < 0f ? 1f - .65f * slow * Blend(4f, 15f, betaDegrees) : 1f;
            float normalYaw = Mathf.Clamp(coordination + 2.25f * beta, -.75f, .75f) * pedalRelease;
            float slowYaw = Mathf.Clamp(coordination + 2.25f * beta * (1f - .75f * pedal), -.75f, .75f);
            float yawReference = Mathf.Lerp(normalYaw, slowYaw, slow);
            coordinatedYaw = Mathf.MoveTowards(coordinatedYaw, yawReference * coordinationWeight, 4f * dt);

            float manualPitch = raw.x * Mathf.Lerp(Mathf.Lerp(.76f, .52f, fast), 1f,
                Blend(0f, .75f, Mathf.Abs(raw.x)));
            manualPitch *= 1f - .45f * (manualPitch < 0f ? Blend(24f, 44f, alpha) : Blend(18f, 35f, -alpha));
            float pressure = .5f * aircraft.airDensity * flow.sqrMagnitude;
            highPressureAssist = flow.z > 25f ? Blend(16_000f, 32_000f, pressure) : 0f;
            if (flow.z > 25f)
            {
                // Negative load has a smaller budget. Use the pressure-scheduled
                // actuator earlier when the pilot asks to push through a reversal.
                float protectedPush = Blend(11_000f, 19_000f, pressure) * Blend(.02f, .20f, raw.x);
                highPressureAssist = Mathf.Max(highPressureAssist, protectedPush);
                manualPitch = LimitManualPitch(manualPitch, pressure, rates.x, load, gravityLoad, budget);
            }
            manualPitch += pitchNeutral * Mathf.Clamp(-.85f * rates.x * remap, -.20f, .20f);
            // Share the pressure-scheduled pitch control with FA at speed. Path
            // capture fades out with deliberate stick input and leaves pitch damping in place.
            float slopeHold = assistWeight * highPressureAssist * pitchNeutral;
            slopeTrim = Mathf.Clamp(slopeTrim - .5f * slopeHold * holdPitchRate * dt, -.10f, .10f);
            slopeTrim = Mathf.Lerp(slopeTrim, 0f, Mathf.Clamp01((1f - slopeHold) * 3f * dt));
            assistedPitch = Mathf.Clamp(manualPitch + pitchNeutral * (slopeTrim - .54f * holdPitchRate), -1f, 1f);
            float yawReserve = yaw * beta < 0f ? 1f - .70f * Blend(11f, 30f, betaDegrees) : 1f;
            float damping = Mathf.Clamp(1.8f * beta + coordination - 1.28f * rates.y, -.58f, .58f);
            float manualYaw = yaw * yawReserve + damping * (1f - Mathf.Abs(yaw)) * coordinationWeight;
            float manualRoll = roll + rollNeutral * Mathf.Clamp(.72f * rates.z * remap, -.23f, .23f);
            manual = new Vector3(Mathf.Clamp(manualPitch, -1f, 1f), Mathf.Clamp(manualYaw, -1f, 1f),
                Mathf.Clamp(manualRoll, -1f, 1f));

            input.pitch = Mathf.Clamp(pitch - pitchNeutral * holdPitchRate / Mathf.Max(.08f, fullRate), -1f, 1f);
            input.roll = Mathf.Clamp(assistedRoll + rollNeutral * holdRollRate / (NativeRollRate * .5f), -1f, 1f);
            input.yaw = .72f * yaw * pedalScale;
        }

        private float LimitManualPitch(float demand, float pressure, float pitchRate, float load, float gravityLoad, float budget)
        {
            float weight = Blend(8_000f, 13_000f, pressure);
            float sign = Mathf.Sign(demand);
            float pressureScale = Mathf.Min(1f, ManualPitchReferencePressure / Mathf.Max(1f, pressure));
#if !FS32SV_RUNTIME
            // Recover pitch travel in fast assisted pulls before applying the
            // existing predictive load reserve. Keep manual and push limits.
            if (sign < 0f)
                pressureScale *= 1f + assistWeight * Blend(20000f, 36000f, pressure) *
                    Mathf.Lerp(.32f, .14f, Blend(48000f, 85000f, pressure));
#endif
            float authority = Mathf.Abs(demand) * pressureScale;
            float predictedLoad = load + Mathf.Clamp(governor.LoadRate * .16f, -3f, 3f);
            float limit = sign < 0f ? budget : budget * NegativeGBudgetRatio;
            float neutral = -sign * Mathf.Clamp(gravityLoad, -1f, 1f);
            float requestedLoad = Mathf.Lerp(neutral, limit, Mathf.Abs(demand));
            float excess = -sign * predictedLoad - requestedLoad;
            float reserve = 1f - Blend(.15f, 2.2f, excess);
            float damping = Mathf.Clamp(sign * pitchRate * .48f, 0f, authority * .65f);
            float limited = authority * reserve - damping;
            return Mathf.Lerp(demand, sign * Mathf.Max(0f, limited), weight);
        }

        private float ObserveIncidence(Vector3 flow, Vector3 acceleration, Vector3 rates, float alpha, float dt)
        {
            float denominator = Mathf.Max(900f, flow.y * flow.y + flow.z * flow.z);
            float measuredPath = (flow.z * acceleration.y - flow.y * acceleration.z) / denominator;
            float measuredTransport = -flow.x * (flow.z * rates.z + flow.y * rates.y) / denominator;
            float weight = sampled ? 1f - Mathf.Exp(-dt / .12f) : 1f;
            pitchUp = Mathf.Lerp(pitchUp, -rates.x, weight);
            pathUp = Mathf.Lerp(pathUp, measuredPath, weight);
            rollTransport = Mathf.Lerp(rollTransport, measuredTransport, weight);
            sampled = true;
            float incidenceRate = pitchUp - pathUp - rollTransport;
            return pathUp + .20f * rollTransport + .95f * (MaximumAlpha - alpha) * Mathf.Deg2Rad -
                .25f * incidenceRate - .30f * (-rates.x - pitchUp);
        }

        private static float PitchDemand(float pitch, Vector3 flow, float eas, float limit, float gravityG, float load, float fullRate)
        {
            float pull = -pitch;
            float desiredG = Mathf.Lerp(gravityG, limit, pull);
            float tracking = Mathf.Clamp(.22f * (desiredG - load), -.65f, .65f) * pull;
            float radiusFactor = flow.z / Mathf.Max(900f, flow.y * flow.y + flow.z * flow.z);
            float normalized = (desiredG + tracking - gravityG) * Gravity * radiusFactor / Mathf.Max(.01f, fullRate);
            return -Mathf.Lerp(pull, Mathf.Clamp(normalized, 0f, pull), Blend(140f, 200f, eas));
        }

        private void ApplyLoadTracking(FlyByWire fbw, float load, float limit, float remap, float dt)
        {
            float predictedLoad = load + .20f * governor.LoadRate;
            float error = Mathf.Max(0f, predictedLoad - limit - .25f) +
                Mathf.Min(0f, predictedLoad + limit * NegativeGBudgetRatio + .25f);
            PitchBias(fbw) = Mathf.Clamp(PitchBias(fbw) + Mathf.Clamp(.6f * error, -2f, 2f) * remap * assistWeight * dt, -1f, 1f);
        }

        private static float Shape(float value, float centerGain) =>
            value * Mathf.Lerp(centerGain, 1f, value * value);

        private static float Blend(float start, float end, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));
    }
}
