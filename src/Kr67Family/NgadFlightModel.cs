using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HarmonyLib;
using NuclearOption.Jobs;
using UnityEngine;

namespace JpT.NuclearOption.Kr67Family
{
    internal static class NgadFlightModel
    {
        private const float DryThrustNewtons = 115_000f;
        // Cold Front AeroPart.CreateJoints selects a spring hinge at 20 and above.
        // These are rigid load paths. The split leaves already have their own servo.
        private const int WingJointSolverIterations = 18;
        private static readonly AccessTools.FieldRef<AeroPart, Vector3> Center = AccessTools.FieldRefAccess<AeroPart, Vector3>("centerOfLift");
        private static readonly AccessTools.FieldRef<AeroPart, float> Drag = AccessTools.FieldRefAccess<AeroPart, float>("dragArea");
        private static readonly AccessTools.FieldRef<AeroPart, Transform> LiftNormal = AccessTools.FieldRefAccess<AeroPart, Transform>("liftNormal");
        private static readonly AccessTools.FieldRef<ControlSurface, GameObject> Visible = AccessTools.FieldRefAccess<ControlSurface, GameObject>("visibleMesh");
        private static readonly AccessTools.FieldRef<ControlSurface, float> Split = AccessTools.FieldRefAccess<ControlSurface, float>("maxSplit");
        private static readonly AccessTools.FieldRef<ControlSurface, float> SplitDrag = AccessTools.FieldRefAccess<ControlSurface, float>("splitDrag");
        private static readonly AccessTools.FieldRef<ControlSurface, Transform> Upper = AccessTools.FieldRefAccess<ControlSurface, Transform>("splitUpper");
        private static readonly AccessTools.FieldRef<ControlSurface, Transform> Lower = AccessTools.FieldRefAccess<ControlSurface, Transform>("splitLower");
        private static readonly AccessTools.FieldRef<HighLiftDevice, float> DeployedArea = AccessTools.FieldRefAccess<HighLiftDevice, float>("deployedArea");

        internal static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(ControlSurface), nameof(ControlSurface.UpdateJobFields)),
                postfix: new HarmonyMethod(typeof(NgadTrailingControl), nameof(NgadTrailingControl.Mix)));
            harmony.Patch(AccessTools.Method(typeof(AeroPart), nameof(AeroPart.UpdateJobFields)),
                postfix: new HarmonyMethod(typeof(NgadWingSpoiler), nameof(NgadWingSpoiler.UpdateAerodynamics)));
            NgadEngineNozzle.Install(harmony);
        }

        // In full physics the donor braces span several independent panels.
        // On this wing the aileron holds a destroyed tip in place, and the
        // outboard slat bypasses the broken wing seam. Keep each removable
        // panel on its own native parent and retain the summed load limits.
        private static void MountExternalPanel(AeroPart panel, AeroPart outerWing)
        {
            var links = panel.Joints;
            var mount = links.Single(link => link.connectedPart == outerWing);
            panel.Joints = new[]
            {
                new PartJoint
                {
                    connectedPart = outerWing,
                    anchor = mount.anchor,
                    solverIterations = links.Max(link => link.solverIterations),
                    breakForce = links.Sum(link => link.breakForce),
                    breakTorque = links.Sum(link => link.breakTorque),
                    breakSound = mount.breakSound
                }
            };
        }

        internal static void Apply(Aircraft aircraft, Dictionary<string, AeroPart> parts, string directory)
        {
            var surfaces = IfritRecipe.Lines(Path.Combine(directory, "planform.csv")).Select(line => line.Split(',')).ToDictionary(
                fields => fields[0], fields => fields.Skip(1).Select(value => float.Parse(value, CultureInfo.InvariantCulture)).ToArray());
            if (surfaces.Count != 16 || surfaces.Values.Any(v => v.Length != 4 || v[0] <= 0 || v.Any(n => float.IsNaN(n) || float.IsInfinity(n))))
                throw new InvalidDataException("Invalid NGAD wing planform.");

            foreach (string side in new[] { "L", "R" })
            {
                var root = aircraft.transform;
                var upperWing = parts["wing1_" + side];
                var outerWing = parts["wing2_" + side];
                var innerControl = parts["flap_" + side];
                var outerControl = parts["aileron_" + side];
                MountExternalPanel(outerControl, outerWing);
                MountExternalPanel(parts["wing2_F" + side], outerWing);
                MountExternalPanel(parts["wingtip_" + side], outerWing);
                NgadPanelSeparation.Bind(outerWing, upperWing);
                NgadPanelSeparation.Bind(parts["wingtip_" + side], outerWing);
                // Effective control area includes a share of the upstream panel
                // whose circulation changes with the deflection.
                float innerTransfer = surfaces[upperWing.name][0] * .145f;
                float outerTransfer = surfaces[outerWing.name][0] * .14f;
                foreach (string name in new[] { "wingRoot_" + side, upperWing.name, outerWing.name, "wingtip_" + side,
                             "wing1_F" + side, "wing2_F" + side, innerControl.name, outerControl.name })
                {
                    var part = parts[name];
                    // The stock joints accumulate visible error along the longer NGAD wing.
                    // Solve the existing constraints more tightly while retaining their break loads.
                    foreach (var joint in part.Joints)
                        if (joint.solverIterations < 20) joint.solverIterations = Mathf.Max(joint.solverIterations, WingJointSolverIterations);
                    var values = surfaces[name];
                    float delta = part == upperWing ? -innerTransfer : part == outerWing ? -outerTransfer :
                        part == innerControl ? innerTransfer : part == outerControl ? outerTransfer : 0;
                    part.SetWingArea(values[0] + delta);
                    Vector3 center = root.InverseTransformPoint(part.transform.TransformPoint(Center(part)));
                    center.x = values[1];
                    center.z = values[3];
                    Center(part) = part.transform.InverseTransformPoint(root.TransformPoint(center));
                    if (part != innerControl && part != outerControl)
                    {
                        float incidence = part == upperWing ? 2f : part == outerWing ? 1.1f :
                            part.name.StartsWith("wingRoot_", StringComparison.Ordinal) ? 2.3f : .5f;
                        LiftNormal(part) = AirfoilFrame(part.transform, root, "NGAD lift reference");
                        LiftNormal(part).rotation = root.rotation * Quaternion.Euler(-incidence, 0f, 0f);
                    }
                }

                var oldFin = parts["elevator_" + side];
                oldFin.SetWingArea(0f);
                Drag(oldFin) = 0f;
                // The short exhaust fairing remains exposed, with less side area than the donor.
                parts["tail_" + side].SetWingArea(1.2f);
                DeployedArea(upperWing.GetComponent<HighLiftDevice>()) = 3.4f;
                BindElevon(root, innerControl, side, false);
                BindElevon(root, outerControl, side, true);
                outerWing.gameObject.AddComponent<NgadWingSpoiler>().Bind(aircraft, side == "L" ? 0 : 1);

                var engine = parts["engine_" + side].GetComponent<Turbojet>();
                engine.maxThrust = DryThrustNewtons;
                NgadEngineNozzle.Configure(engine, aircraft);
                NgadNativeVector.Configure(aircraft, engine, parts["nozzle_" + side].transform, side);
            }
        }

        private static void BindElevon(Transform root, AeroPart part, string side, bool outer)
        {
            var surface = part.GetComponent<ControlSurface>();
            float sign = side == "L" ? -1f : 1f;
            var neutral = AirfoilFrame(part.transform, root, "NGAD elevon neutral");
            var hinge = AirfoilFrame(neutral, root, "NGAD elevon force normal");
            // Native control job rotates this frame and the native aero job reads
            // its normal. Keep it independent from the three visual LODs.
            Visible(surface) = hinge.gameObject;
            LiftNormal(part) = hinge;
            Split(surface) = NgadTrailingControl.MaxSplit;
            SplitDrag(surface) = outer ? .022f : .029f;
            Upper(surface) = AirfoilFrame(hinge, root, "NGAD split upper reference");
            Lower(surface) = AirfoilFrame(hinge, root, "NGAD split lower reference");
            part.gameObject.AddComponent<NgadTrailingControl>().Bind(hinge, sign, outer);
        }

        private static Transform AirfoilFrame(Transform owner, Transform root, string name)
        {
            var frame = new GameObject(name).transform;
            frame.SetParent(owner, false);
            frame.rotation = root.rotation;
            return frame;
        }
    }

    public sealed class NgadTrailingControl : MonoBehaviour
    {
        internal const float MaxSplit = 45f;
        private const float MaxCommon = 25f;
        private const float MaxLeaf = 50f;
        [SerializeField] private Transform hinge;
        [SerializeField] private float side;
        [SerializeField] private bool outer;
        private static readonly AccessTools.FieldRef<ControlSurface, float> SplitAmount =
            AccessTools.FieldRefAccess<ControlSurface, float>("splitAmount");

        internal void Bind(Transform reference, float sign, bool outboard)
        {
            hinge = reference;
            side = sign;
            outer = outboard;
        }

        internal float CommonAngle => -Mathf.DeltaAngle(0f, hinge.localEulerAngles.x);
        internal static float Opening(ControlSurface surface) => SplitAmount(surface);

        internal static void Mix(ControlSurface __instance, Aircraft ___aircraft, ref PtrAllocation<ControlSurfaceFields> ___JobFields)
        {
            if (!___aircraft || !___aircraft.definition || ___aircraft.definition.jsonKey != Kr67NgadPlugin.Key ||
                !__instance.TryGetComponent<NgadTrailingControl>(out var panel)) return;

            ref var fields = ref ___JobFields.Ref();
            ref var inputs = ref fields.controlInputs;
            float eas = ___aircraft.speed * Mathf.Sqrt(Mathf.Max(0f, ___aircraft.airDensity) / 1.225f);
            float droop = ___aircraft.gearDeployed ? (panel.outer ? 5f : 8f) * (1f - Blend(110f, 175f, eas)) : 0f;
            float pitch = (panel.outer ? 13f : 20f) * inputs.pitch + droop;
            float roll = -panel.side * (panel.outer ? 25f : 18f) * inputs.roll;
            float first = Mathf.Clamp(panel.outer ? roll : pitch, -MaxCommon, MaxCommon);
            float remaining = panel.outer ? pitch : roll;
            float common = first + Mathf.Clamp(remaining, -MaxCommon - first, MaxCommon - first);

            // Match the game's zero-throttle airbrake before mixing differential
            // yaw and limiting travel. Keep the separate proportional brake.
            float brake = inputs.throttle == 0f ? 1f : Mathf.Clamp01(inputs.brake);
            float yaw = panel.side * inputs.yaw;
            float aeroYaw = (panel.outer ? .88f : .48f) * Mathf.Lerp(.25f, 1f, Blend(78f, 170f, eas));
            float split = brake + aeroYaw * (Mathf.Max(0f, yaw) * (1f - brake) + Mathf.Min(0f, yaw) * brake);
            if (___aircraft.radarAlt < 3f)
                split = brake;
            split = Mathf.Min(split, (MaxLeaf - Mathf.Max(Mathf.Abs(common), Mathf.Abs(fields.currentPitch))) / MaxSplit);

            // Idle is already included. Mask it only on this panel's job copy
            // so the stock servo cannot add it again after the travel limit.
            fields.flap = false;
            fields.pitchRange = -MaxCommon;
            fields.rollRange = fields.yawRange = 0f;
            fields.yawSplitFactor = 1f;
            fields.servoSpeed = 68f;
            inputs.pitch = common / MaxCommon;
            inputs.roll = 0f;
            inputs.yaw = Mathf.Clamp01(split);
            inputs.throttle = 1f;
        }

        internal static float Blend(float start, float end, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));
    }

    [DefaultExecutionOrder(-100)]
    public sealed class NgadNativeVector : MonoBehaviour
    {
        public const float MaxYaw = 13f;
        internal static readonly AccessTools.FieldRef<Turbojet, Vector3> Angles = AccessTools.FieldRefAccess<Turbojet, Vector3>("nozzleAngles");
        private static readonly AccessTools.FieldRef<Turbojet, Vector3> Limits = AccessTools.FieldRefAccess<Turbojet, Vector3>("thrustVectoring");
        private static readonly AccessTools.FieldRef<Turbojet, Transform[]> Frames = AccessTools.FieldRefAccess<Turbojet, Transform[]>("vectoringTransforms");
        private static readonly AccessTools.FieldRef<Turbojet, Vector3> Gain = AccessTools.FieldRefAccess<Turbojet, Vector3>("thrustVectoringGain");
        private static readonly AccessTools.FieldRef<Turbojet, float> Cutoff = AccessTools.FieldRefAccess<Turbojet, float>("thrustVectoringMaxAirspeed");
        [SerializeField] private Aircraft aircraft;
        [SerializeField] private Turbojet jet;
        [SerializeField] private Transform[] pitchFrames;
        [SerializeField] private Transform lateralCarrier;
        [SerializeField] private Transform lateralLeafGuide;
        [SerializeField] private float differentialRoll;
        private float authority;
        internal Transform LateralCarrier => lateralCarrier;
        internal Transform LateralLeafGuide => lateralLeafGuide;

        internal static void Configure(Aircraft aircraft, Turbojet jet, Transform nozzle, string side)
        {
            var component = jet.gameObject.AddComponent<NgadNativeVector>();
            component.aircraft = aircraft;
            component.jet = jet;
            // Retain the donor's differential vectoring direction on each engine.
            float nativeRoll = Limits(jet).z;
            component.differentialRoll = nativeRoll == 0f ? (side == "L" ? 1f : -1f) : Mathf.Sign(nativeRoll);
            var thrust = Frames(jet).Single(t => t.name.StartsWith("thrustTransform_", StringComparison.Ordinal));
            component.pitchFrames = Frames(jet).Where(t => t != thrust).ToArray();
            var upper = component.pitchFrames.Single(frame => frame.name == "nozzle_upper_" + side);
            var lower = component.pitchFrames.Single(frame => frame.name == "nozzle_lower_" + side);
            if (upper.parent != nozzle || lower.parent != nozzle)
                throw new InvalidOperationException("Unexpected NGAD nozzle hinge hierarchy on " + side);
            // The authored lateral hinges and bearings ride on the pitch axis
            // halfway between the two native flap hinges.
            var carrier = new GameObject("NGAD lateral petal pitch " + side).transform;
            carrier.SetParent(nozzle, false);
            carrier.localPosition = (upper.localPosition + lower.localPosition) * .5f;
            component.lateralCarrier = carrier;
            var leaves = new GameObject("NGAD lateral leaf guide " + side).transform;
            leaves.SetParent(carrier, false);
            component.lateralLeafGuide = leaves;
            Frames(jet) = new[] { thrust };
            Gain(jet) = new Vector3(1f, 1f, 1f);
            Cutoff(jet) = float.MaxValue;
        }

        private void FixedUpdate()
        {
            if (!jet || !aircraft) return;
            var body = aircraft.CockpitRB();
            if (!body) return;
            Vector3 flow = body.transform.InverseTransformDirection(body.velocity - aircraft.GetWindVelocity());
            float eas = flow.magnitude * Mathf.Sqrt(Mathf.Max(0f, aircraft.airDensity) / 1.225f);
            float alpha = Mathf.Abs(Mathf.Atan2(flow.y, flow.z) * Mathf.Rad2Deg);
            float highAlpha = NgadTrailingControl.Blend(16f, 37f, alpha) * (1f - NgadTrailingControl.Blend(170f, 250f, eas));
            float wingAuthority = NgadTrailingControl.Blend(104f, 260f, eas);
            float target = Mathf.Max(1f - .89f * wingAuthority, highAlpha);
            authority = Mathf.MoveTowards(authority, target, 6f * Time.fixedDeltaTime);
            Limits(jet) = authority * new Vector3(16f, MaxYaw, differentialRoll * 6f);
        }

        private void LateUpdate()
        {
            if (!jet) return;
            Vector3 angles = Angles(jet);
            float degrees = Mathf.Clamp(angles.x + angles.z, -20f, 20f);
            var pitch = Quaternion.Euler(degrees, 0f, 0f);
            foreach (var frame in pitchFrames)
                if (frame) frame.localRotation = pitch;
            if (!lateralCarrier || !lateralLeafGuide) return;
            lateralCarrier.localRotation = pitch;
            // The native plates pitch about separate hinges. Accommodate the
            // narrower opening with the leaf edges while the bearings stay rigid.
            float relief = 3.30f * (1f - Mathf.Cos(degrees * Mathf.Deg2Rad)) +
                .014f * NgadTrailingControl.Blend(0f, 5f, Mathf.Abs(degrees));
            lateralLeafGuide.localScale = new Vector3(1f, 1f - relief, 1f);
        }
    }

    public sealed class NgadWingSpoiler : MonoBehaviour
    {
        [SerializeField] private Aircraft aircraft;
        [SerializeField] private NgadFlightControls controls;
        [SerializeField] private int side;
        internal float Opening { get; private set; }

        internal void Bind(Aircraft owner, int wingSide)
        {
            aircraft = owner;
            controls = owner.GetComponent<NgadFlightControls>();
            side = wingSide;
        }

        internal static void UpdateAerodynamics(AeroPart __instance, ref PtrAllocation<AeroPartFields> ___JobFields)
        {
            if (!__instance.TryGetComponent<NgadWingSpoiler>(out var spoiler))
                return;

            var aircraft = spoiler.aircraft;
            var cockpit = aircraft ? aircraft.CockpitRB() : null;
            var inputs = aircraft ? aircraft.GetInputs() : null;
            float target = 0f;
            if (cockpit && inputs != null && !__instance.IsDetached() && aircraft.radarAlt > 4f)
            {
                Vector3 flow = cockpit.transform.InverseTransformDirection(cockpit.velocity - aircraft.GetWindVelocity());
                float alpha = Mathf.Abs(Mathf.Atan2(flow.y, flow.z) * Mathf.Rad2Deg);
                float beta = Mathf.Abs(Mathf.Atan2(flow.x, flow.z) * Mathf.Rad2Deg);
                float eas = flow.magnitude * Mathf.Sqrt(Mathf.Max(0f, aircraft.airDensity) / 1.225f);
                float direction = spoiler.side == 0 ? -1f : 1f;
                float roll = inputs.roll * direction;
                float rollRequest = spoiler.controls ? spoiler.controls.RollRequest * direction : roll;
                float threshold = Mathf.Lerp(.68f, .42f, Mathf.Abs(inputs.pitch));
                target = NgadTrailingControl.Blend(threshold, .96f, roll)
                    * NgadTrailingControl.Blend(.22f, .60f, rollRequest)
                    * NgadTrailingControl.Blend(82f, 133f, eas)
                    * (1f - NgadTrailingControl.Blend(14f, 27f, alpha))
                    * (1f - NgadTrailingControl.Blend(6f, 15f, beta));
            }

            float strokeRate = target > spoiler.Opening ? 6f : 12f;
            spoiler.Opening = Mathf.MoveTowards(spoiler.Opening, target, strokeRate * Time.deltaTime);
            ref var fields = ref ___JobFields.Ref();
            fields.wingArea *= 1f - .19f * spoiler.Opening;
            fields.dragArea += .075f * spoiler.Opening;
        }
    }

    public sealed class NgadEngineNozzle : MonoBehaviour
    {
        private static readonly AccessTools.FieldRef<Turbojet, float> Spool = AccessTools.FieldRefAccess<Turbojet, float>("spoolRate");
        private static readonly AccessTools.FieldRef<Turbojet, JetNozzle[]> Nozzles = AccessTools.FieldRefAccess<Turbojet, JetNozzle[]>("nozzles");
        private static readonly System.Reflection.FieldInfo Stages = AccessTools.Field(typeof(JetNozzle), "afterburners");
        private static readonly System.Reflection.FieldInfo ReheatThrust = AccessTools.Field(Stages.FieldType.GetElementType(), "thrust");
        private static readonly System.Reflection.FieldInfo Fuel = AccessTools.Field(Stages.FieldType.GetElementType(), "fuelConsumption");

        [SerializeField] private Aircraft aircraft;
        [SerializeField] private float[] ratings;
        private object[] stages;

        internal static void Install(Harmony harmony) =>
            harmony.Patch(AccessTools.Method(typeof(JetNozzle), nameof(JetNozzle.Thrust)),
                prefix: new HarmonyMethod(typeof(NgadEngineNozzle), nameof(ScaleThrust)));

        internal static void Configure(Turbojet jet, Aircraft aircraft)
        {
            Spool(jet) *= 1.35f;
            var nozzles = Nozzles(jet).Where(nozzle => nozzle).ToArray();
            float original = nozzles.Sum(nozzle => nozzle.GetMaxThrust());
            if (original <= 0f)
                throw new InvalidOperationException("The NGAD donor has no afterburner.");
            float factor = 77_000f / original;
            foreach (var nozzle in nozzles)
            {
                var tuning = nozzle.gameObject.AddComponent<NgadEngineNozzle>();
                tuning.aircraft = aircraft;
                var stages = ReadStages(nozzle);
                tuning.ratings = new float[stages.Length];
                for (int i = 0; i < stages.Length; i++)
                {
                    var item = stages[i];
                    tuning.ratings[i] = (float)ReheatThrust.GetValue(item) * factor;
                    ReheatThrust.SetValue(item, tuning.ratings[i]);
                    Fuel.SetValue(item, (float)Fuel.GetValue(item) * 1.25f);
                }
            }
        }

        private static object[] ReadStages(JetNozzle nozzle) => ((Array)Stages.GetValue(nozzle)).Cast<object>().ToArray();

        private static void ScaleThrust(JetNozzle __instance, ref float __0)
        {
#if KR67Z_LAB
            if (__instance.TryGetComponent<Kr67Z>(out var z))
            {
                z.Scale(ref __0);
                return;
            }
#endif
            if (!__instance.TryGetComponent<NgadEngineNozzle>(out var tuning) || !tuning.aircraft)
                return;
            var aircraft = tuning.aircraft;
            float sound = LevelInfo.GetSpeedOfSound(aircraft.transform.GlobalPosition().y);
            float mach = aircraft.speed / Mathf.Max(sound, 1f);
            __0 *= 1f - .32f * NgadTrailingControl.Blend(.78f, 1.40f, mach);
            float reheat = 1f - .69f * NgadTrailingControl.Blend(.81f, 1.53f, mach);
            var stages = tuning.stages ?? (tuning.stages = ReadStages(__instance));
            for (int i = 0; i < stages.Length; i++)
                ReheatThrust.SetValue(stages[i], tuning.ratings[i] * reheat);
        }
    }

    // A free panel can travel hundreds of metres parallel to the aircraft
    // before the native CheckAttachment angle test notices the separation.
    // Observe only actual joint breaks on the two NG outer sections.
    public sealed class NgadPanelSeparation : MonoBehaviour
    {
        [SerializeField] private AeroPart panel;
        [SerializeField] private AeroPart support;
        [SerializeField] private Vector3 rest;
        private bool pending;

        internal static void Bind(AeroPart panel, AeroPart support)
        {
            var watcher = panel.gameObject.AddComponent<NgadPanelSeparation>();
            watcher.panel = panel;
            watcher.support = support;
            watcher.rest = support.transform.InverseTransformPoint(panel.transform.position);
        }

        private bool CanReport() => panel && support && panel.parentUnit && panel.parentUnit.LocalSim &&
            !panel.IsDetached() && !support.IsDetached() && panel.rb && panel.hitPoints <= 0f;

        private void OnJointBreak(float force)
        {
            if (pending || !isActiveAndEnabled || !CanReport()) return;
            pending = true;
            StartCoroutine(Observe());
        }

        private System.Collections.IEnumerator Observe()
        {
            var wait = new WaitForFixedUpdate();
            for (int tick = 0; tick < 60; ++tick)
            {
                yield return wait;
                if (!CanReport()) break;
                var pos = panel.transform.position;
                if ((pos - support.transform.TransformPoint(rest)).sqrMagnitude < 1f) continue;
                var mounts = panel.Joints;
                if (mounts == null || mounts.Length == 0 || mounts.Any(m => m.joint)) continue;
                var unit = panel.parentUnit;
                unit.BreakPart(panel.id, panel.rb.linearVelocity, pos - unit.transform.position);
                break;
            }
            pending = false;
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            pending = false;
        }
    }
}
