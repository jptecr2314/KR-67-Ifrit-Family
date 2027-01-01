using System;
using HarmonyLib;
using NuclearOption.Jobs;
using UnityEngine;

namespace JpT.NuclearOption.Kr67Family
{
    // Bound once per spawned aircraft, before its parts leave the prefab hierarchy.
    // Only a surviving inner wing contributes, and only to the native aero job.
    public sealed class IfritEnergy : MonoBehaviour
    {
        Aircraft plane;
        float profile, induced, highAlpha;
        bool highSpeed;
        static readonly AccessTools.FieldRef<ControlSurface,float> SplitDrag =
            AccessTools.FieldRefAccess<ControlSurface,float>("splitDrag");

        internal static void Install(Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(Aircraft),"Awake"),
                prefix:new HarmonyMethod(typeof(IfritEnergy),nameof(Bind)));
            h.Patch(AccessTools.Method(typeof(AeroPart), nameof(AeroPart.UpdateJobFields)),
                postfix:new HarmonyMethod(typeof(IfritEnergy),nameof(Drag)));
            h.Patch(AccessTools.Method(typeof(ControlSurface), nameof(ControlSurface.UpdateJobFields)),
                postfix:new HarmonyMethod(typeof(IfritEnergy),nameof(Brake)){priority=Priority.Last});
        }

        static void Bind(Aircraft __instance)
        {
            var def = ((Unit)__instance).definition;
            if (!def) return;
            float cruise, turn, brake;
            // Added effective drag area per inner panel at cruise and high incidence.
            switch (def.jsonKey)
            {
                case "JP_KRB67_A": cruise=.035f; turn=2.7f; brake=.083f; break;
                case "JP_KRB67_B": cruise=.051f; turn=2.7f; brake=.083f; break;
                case "JP_KR67_NGAD": cruise=.018f; turn=2.1f; brake=0; break;
                case "JP_KR67_X2": cruise=.033f; turn=1.65f; brake=.069f; break;
                case "JP_KR67_EKT": cruise=.022f; turn=1.1f; brake=.058f; break;
                case "JP_KR67_B": cruise=.016f; turn=.15f; brake=.05f; break;
                case "JP_KR67_E": cruise=.023f; turn=.15f; brake=.05f; break;
                case "JP_KR67_U": cruise=0; turn=.55f; brake=.05f; break;
                case "JP_KR67_Z": cruise=0; turn=.22f; brake=.05f; break;
                default: return;
            }
            foreach (var part in __instance.GetComponentsInChildren<AeroPart>(true))
            {
                if (part.name=="wing1_L" || part.name=="wing1_R")
                {
                    var link = part.gameObject.AddComponent<IfritEnergy>();
                    link.plane=__instance;
                    link.profile=cruise;
                    link.highSpeed=def.jsonKey=="JP_KR67_Z";
                    link.induced=turn;
                    switch (def.jsonKey)
                    {
                        case "JP_KR67_NGAD": link.highAlpha=1.1f; break;
                        case "JP_KRB67_A": link.highAlpha=.3f; break;
                        case "JP_KRB67_B": link.highAlpha=1.15f; break;
                    }
                }
                if (brake>0 && (part.name=="flap_L" || part.name=="flap_R") &&
                    part.TryGetComponent<ControlSurface>(out var flap)) SplitDrag(flap)=brake;
            }
        }

        static void Drag(AeroPart __instance, ref PtrAllocation<AeroPartFields> ___JobFields)
        {
            if (!___JobFields.IsCreated || !__instance.TryGetComponent<IfritEnergy>(out var link) ||
                !link.plane || __instance.IsDetached()) return;
            ref var f=ref ___JobFields.Ref();
            if (!(f.wingArea>0)) return;
            var body=link.plane.CockpitRB();
            if (!body) return;
            var air=body.transform.InverseTransformDirection(body.linearVelocity-link.plane.GetWindVelocity());
            if (!(air.sqrMagnitude>25f) || !float.IsFinite(air.sqrMagnitude)) return;
            // Bleed off excess dive speed through the intact wing pair in multiplayer.
            // Bound the additional force at sea level and the area in thin air.
            if (link.highSpeed && GameManager.gameState == GameState.Multiplayer)
            {
                float speed=body.linearVelocity.magnitude;
                if (speed>835f)
                {
                    float pressure=.5f*air.sqrMagnitude*Mathf.Max(0f,link.plane.airDensity);
                    float factor=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(835f,875f,speed));
                    f.dragArea+=factor*Mathf.Min(6f,135000f/Mathf.Max(1f,pressure));
                }
            }
            // Fade at approach speeds. A squared incidence ramp leaves trim alone.
            float alpha=Mathf.Abs(Mathf.Atan2(air.y,Mathf.Abs(air.z)))*Mathf.Rad2Deg;
            float incidence=Mathf.InverseLerp(4f,22f,alpha);
            float eas=Mathf.Sqrt(air.sqrMagnitude*Mathf.Max(0,link.plane.airDensity)/1.225f);
            float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(65f,125f,eas));
            // The extra term starts at 12 degrees. Keep fast transients bounded
            // and wash out with the original ramp near approach speed.
            float extra=0;
            if (link.highAlpha>0 && alpha>12f)
            {
                float ramp=Mathf.SmoothStep(0,1,Mathf.InverseLerp(12f,22f,alpha));
                extra=link.highAlpha*ramp*Mathf.Min(1f,40000f/(eas*eas+1f));
            }
            f.dragArea+=link.profile+(link.induced*incidence*incidence+extra)*blend;
        }

        static void Brake(Aircraft ___aircraft, ref PtrAllocation<ControlSurfaceFields> ___JobFields)
        {
            if (!___JobFields.IsCreated || !___aircraft || !___aircraft.definition || ___aircraft.radarAlt<=3f) return;
            ref var f=ref ___JobFields.Ref();
            if (f.IsDetached || f.maxSplit<=0 || f.controlInputs.brake<=0) return;
            switch (___aircraft.definition.jsonKey)
            {
                // NG, X2 and both deltas already have their own split mixers.
                case "JP_KR67_B": case "JP_KR67_E": case "JP_KR67_EKT":
                case "JP_KR67_Z": case "JP_KR67_U":
                    // Use the stock split servo, without touching rudders or wheel brakes.
                    if (f.yawRange!=0f) return;
                    f.yawSplitFactor=1f;
                    f.controlInputs.yaw=Mathf.Clamp01(f.controlInputs.brake);
                    break;
            }
        }
    }
}
