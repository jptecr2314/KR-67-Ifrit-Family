using System;
using HarmonyLib;
using NuclearOption.Jobs;
using UnityEngine;

namespace JpT.NuclearOption.Kr67Family
{
    public sealed class Krb67aWingActuator : MonoBehaviour
    {
        private const float PitchTravel = 7f;
        private const float DroopTravel = 5f;
        private static readonly AccessTools.FieldRef<ControlSurface,PtrAllocation<ControlSurfaceFields>> Fields =
            AccessTools.FieldRefAccess<ControlSurface,PtrAllocation<ControlSurfaceFields>>("JobFields");

        [SerializeField] private ControlSurface elevon, aileron;
        [SerializeField] private LandingGear mainWheel;
        [SerializeField] private float side;
        public float FlapPosition { get; private set; }

        internal static Krb67aWingActuator Bind(Aircraft aircraft, ControlSurface elevon, ControlSurface aileron, LandingGear mainWheel, float side)
        {
            if (!elevon || !aileron) throw new InvalidOperationException("Missing KRB-67A trailing actuator on "+aircraft.name);
            var channel=elevon.gameObject.AddComponent<Krb67aWingActuator>();
            channel.elevon=elevon;
            channel.aileron=aileron;
            channel.mainWheel=mainWheel;
            channel.side=side;
            return channel;
        }

        internal static void Install(Harmony harmony) => harmony.Patch(
            AccessTools.Method(typeof(ControlSurface),nameof(ControlSurface.UpdateJobFields)),
            postfix:new HarmonyMethod(typeof(Krb67aWingActuator),nameof(UpdateElevon)));

        private static void UpdateElevon(ControlSurface __instance, Aircraft ___aircraft,
            ref PtrAllocation<ControlSurfaceFields> ___JobFields)
        {
            if (!___aircraft || !___JobFields.IsCreated || !___aircraft.definition) return;
            string model = ___aircraft.definition.jsonKey;
            if (model != Krb67aPlugin.Key && model != Krb67aPlugin.TandemKey) return;
            bool inner = __instance.TryGetComponent<Krb67aWingActuator>(out var actuator);
            ref var surface=ref ___JobFields.Ref();
            ref var inputs=ref surface.controlInputs;
            float eas=___aircraft.speed*Mathf.Sqrt(Mathf.Max(0,___aircraft.airDensity)/1.225f);
            // Limit roll on the delta's own job copy. Keep full travel at normal
            // dynamic pressures, leave the pilot input and damage thresholds alone.
            if (eas > 388f && !surface.IsDetached && (inner || surface.rollRange != 0f))
            {
                float relief = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(388f, 438f, eas));
                float limit = Mathf.Lerp(1f, .25f, relief);
                inputs.roll = Mathf.Clamp(inputs.roll, -limit, limit);
            }
            if (!inner) return;
            bool gearDown=surface.gearState==LandingGear.GearState.LockedExtended || surface.gearState==LandingGear.GearState.Extending;
            float target=0f;
            if (gearDown && !surface.IsDetached)
            {
                target=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(95f,155f,eas));
                if (___aircraft.radarAlt < 6f && ((actuator.mainWheel && actuator.mainWheel.WeightOnWheel(.03f)) || ___aircraft.IsLanded()))
                {
                    float groundSpeed=Vector3.ProjectOnPlane(___aircraft.rb.velocity,Vector3.up).magnitude;
                    target*=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(13f,37f,groundSpeed));
                }
            }
            actuator.FlapPosition=Mathf.MoveTowards(actuator.FlapPosition,target,1.5f*Time.fixedDeltaTime);

            // Keep the original roll servo and use the flaperon's native force
            // and split drag for the new pitch contribution and airborne brake.
            surface.pitchRange=-(PitchTravel+DroopTravel);
            inputs.pitch=(inputs.pitch*PitchTravel+actuator.FlapPosition*DroopTravel)/(PitchTravel+DroopTravel);
            surface.yawRange=0;
            surface.yawSplitFactor=1;
            // Leave the real throttle on the job. The stock servo opens both
            // leaves at idle and clamps any additional brake demand to maxSplit.
            inputs.yaw=___aircraft.radarAlt>3f ? Mathf.Clamp01(inputs.brake) : 0f;
        }

        internal float Pitch => elevon && Fields(elevon).IsCreated
            ? Mathf.Clamp((-Fields(elevon).Ref().currentPitch-DroopTravel*FlapPosition)/PitchTravel,-1f,1f) : 0f;

        internal float Roll(bool inner)
        {
            var servo=inner?elevon:aileron;
            if (!servo || !Fields(servo).IsCreated) return 0f;
            ref var fields=ref Fields(servo).Ref();
            return -side*fields.currentRoll/Mathf.Max(Mathf.Abs(fields.rollRange),1f);
        }

        internal float Split => elevon && Fields(elevon).IsCreated
            ? Mathf.Clamp01(Fields(elevon).Ref().splitAmount/Mathf.Max(Fields(elevon).Ref().maxSplit,1f)) : 0f;
    }
}
