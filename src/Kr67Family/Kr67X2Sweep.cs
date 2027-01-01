using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace JpT.NuclearOption.Kr67Family
{
    // One writer per X2. Run after the wing actuators on both local and
    // replicated aircraft. No change to the shared definition after registration.
    [DefaultExecutionOrder(100)]
    public sealed class Kr67X2Signature : MonoBehaviour
    {
        // Round only the anchors. Interpolate actual sweep without quantizing it.
        internal const float Folded=0.0025f;
        const float Half=0.0031f, Open=0.0030f;
        [SerializeField] internal Aircraft aircraft;
        [SerializeField] internal Kr67X2[] wings;
        float lastSweep=1f, lastBase, lastTotal;
        double other;
        bool initialized;

        static float Scale(float sweep) => sweep <= .5f
            ? Mathf.SmoothStep(Open,Half,2f*sweep)
            : Mathf.SmoothStep(Half,Folded,2f*sweep-1f);

        void FixedUpdate()
        {
            if(!aircraft || !aircraft.definition || aircraft.definition.jsonKey!=Kr67X2.Key) return;
            float sum=0f;
            int count=0;
            foreach(var wing in wings)
                if(wing && wing.Attached) { sum+=wing.Sweep; count++; }
            if(count==0) return;
            float sweep=sum/count;
            if(sweep==lastSweep || float.IsNaN(sweep)) return;

            // Awake starts folded. Keep native mount, store and other deltas,
            // even when they change at rest. Do not integrate float increments.
            float foldedBase=aircraft.definition.radarSize;
            if(!initialized || aircraft.RCS!=lastTotal)
                other=(double)aircraft.RCS-(initialized ? lastBase : foldedBase);
            lastBase=foldedBase*(Scale(sweep)/Folded);
            lastTotal=(float)(other+lastBase);
            aircraft.RCS=lastTotal;
            initialized=true;
            lastSweep=sweep;
        }
    }

    // The game handles pilot mapping, Auto/Manual handoff, action messages and
    // customAxis1 replication. The two articulated X2 rigs own the actual motion.
    [DefaultExecutionOrder(-100)]
    public sealed class Kr67X2Sweep : MonoBehaviour
    {
        [SerializeField] Aircraft aircraft;
        [SerializeField] SwingWingController controller;
        [SerializeField] Kr67X2[] wings;
        bool stowed, gearDown;
        const float OpenSpeed = 300f, CloseSpeed = 330f;
        static readonly AccessTools.FieldRef<SwingWingController,float> Low =
            AccessTools.FieldRefAccess<SwingWingController,float>("forwardMach");
        static readonly AccessTools.FieldRef<SwingWingController,float> High =
            AccessTools.FieldRefAccess<SwingWingController,float>("sweptMach");
        static readonly System.Reflection.FieldInfo Mode = AccessTools.Field(typeof(SwingWingController),"swingWingMode");
        static readonly object Automatic = Enum.Parse(Mode.FieldType,"Auto");

        internal static void Install(Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(SwingWingController),"AutoSwing"),
                prefix:new HarmonyMethod(typeof(Kr67X2Sweep),nameof(AutomaticTarget)));
            h.Patch(AccessTools.Method(typeof(SwingWingController),"GetWingAngle"),
                prefix:new HarmonyMethod(typeof(Kr67X2Sweep),nameof(ActualAngle)));
        }

        internal static void Attach(Aircraft plane, AircraftParameters parameters, float travel)
        {
            var bridge=plane.gameObject.AddComponent<Kr67X2Sweep>();
            bridge.aircraft=plane;
            bridge.wings=plane.GetComponentsInChildren<Kr67X2>(true);
            var signature=plane.gameObject.AddComponent<Kr67X2Signature>();
            signature.aircraft=plane;
            signature.wings=bridge.wings;
            var control=bridge.controller=plane.gameObject.AddComponent<SwingWingController>();
            // This template is inactive. Populate the native serialized references before Awake.
            void Set(string field,object value) => AccessTools.Field(typeof(SwingWingController),field).SetValue(control,value);
            Set("aircraft",plane);
            var element=AccessTools.Field(typeof(SwingWingController),"rotators").FieldType.GetElementType();
            Set("rotators",Array.CreateInstance(element,0));
            Set("lockingControlSurfaces",Array.Empty<ControlSurface>());
            Set("displayAngleMin",0f);
            Set("displayAngleMax",travel);
            Set("showHUDStatus",true);

            // Only copy the AB-4 gauge into an isolated copy of the Ifrit's HUD.
            var ab4=(AircraftDefinition)Encyclopedia.Lookup["FastBomber1"];
            var source=ab4.aircraftParameters.HUDExtras.GetComponentInChildren<WingAngleGauge>(true);
            var hud=Instantiate(parameters.HUDExtras,plane.transform.parent,false);
            hud.name="KR-67-X2_HUDExtras";
            var manager=hud.GetComponentInChildren<HUDAppManager>(true);
            var gauge=Instantiate(source,manager.transform,false);
            gauge.name=source.name;
            Kr67X2Diagram.Attach(gauge);
            var apps=AccessTools.FieldRefAccess<HUDAppManager,HUDApp[]>("apps");
            apps(manager)=apps(manager).Append(gauge).ToArray();
            parameters.HUDExtras=hud;
        }

        internal bool AutoSweep => Automatic.Equals(Mode.GetValue(controller));

        internal float Command => Mathf.Clamp01(aircraft.GetInputs().customAxis1);
        internal float WingPosition
        {
            get
            {
                // Use the surviving side if the left panel has separated.
                float position=-1f;
                foreach(var wing in wings)
                    if(wing && wing.Attached)
                    {
                        position=wing.Sweep;
                        if(!wing.Right) break;
                    }
                return position;
            }
        }

        void FixedUpdate()
        {
            if (!aircraft || !aircraft.LocalSim) return;
            // Match the native endpoint release tests to this model's automatic
            // thresholds. Keep hysteresis current even during a manual override.
            float sound=LevelInfo.GetSpeedOfSound(aircraft.GlobalPosition().y);
            if (sound>0f) { Low(controller)=OpenSpeed/sound; High(controller)=CloseSpeed/sound; }
            if (aircraft.gearDeployed || aircraft.speed<OpenSpeed) stowed=false;
            else if (aircraft.speed>CloseSpeed) stowed=true;
            if (aircraft.gearDeployed)
            {
                if (!gearDown) Mode.SetValue(controller,Automatic);
                aircraft.GetInputs().customAxis1=0;
            }
            gearDown=aircraft.gearDeployed;
        }

        static bool AutomaticTarget(SwingWingController __instance)
        {
            if (!__instance.TryGetComponent<Kr67X2Sweep>(out var x2)) return true;
            x2.aircraft.GetInputs().customAxis1=x2.stowed?1f:0f;
            return false;
        }

        static bool ActualAngle(SwingWingController __instance,ref float __result)
        {
            if (!__instance.TryGetComponent<Kr67X2Sweep>(out var x2)) return true;
            float total=0;
            int count=0;
            foreach(var wing in x2.wings) if(wing){total+=wing.Sweep; count++;}
            __result=count==0?0f:__instance.GetUpperAngleLimit()*total/count;
            return false;
        }
    }
}
