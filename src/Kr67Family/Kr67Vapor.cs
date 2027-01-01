using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.Jobs;
using UnityEngine;
using Cloud = JpT.NuclearOption.VortexConventional.Fs20TVaporEnvelope;

namespace JpT.NuclearOption.Kr67Family
{
    // Visuals only. Read a completed job once per wing part, even when a part owns multiple skins.
    public sealed class Kr67Vapor : MonoBehaviour
    {
        private static readonly AccessTools.FieldRef<Aircraft, Vector3> Wind = AccessTools.FieldRefAccess<Aircraft, Vector3>("windVelocity");
        private static readonly System.Reflection.FieldInfo Emitters = AccessTools.Field(typeof(VaporEffect), "emitters");
        private static readonly System.Reflection.FieldInfo Cockpit = AccessTools.Field(typeof(Aircraft), "cockpit");
        private static readonly AccessTools.FieldRef<UnitPart, bool> Fragmented = AccessTools.FieldRefAccess<UnitPart, bool>("fragmented");
        private static readonly Dictionary<AeroPart, Sample> samples = new Dictionary<AeroPart, Sample>();
        private static readonly float[] weights = Enumerable.Range(0,16).Select(i => Cloud.ChordWeight((i+.5f)/16f)).ToArray();

        internal static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(Aircraft), "LocalSimFixedUpdate"),
                postfix: new HarmonyMethod(typeof(Kr67Vapor), nameof(Activate)));
            harmony.Patch(AccessTools.Method(typeof(AeroPart), "ApplyJobFields"),
                postfix: new HarmonyMethod(typeof(Kr67Vapor), nameof(ReadLoad)));
        }

        private static void Activate(Aircraft __instance)
        {
            switch (__instance.definition?.jsonKey)
            {
                case "JP_KR67_Z": case "JP_KR67_EKT": case "JP_KR67_X2": case "JP_KR67_B": case "JP_KR67_E": case "JP_KR67_U": case "JP_KRB67_A": case "JP_KRB67_B": case Kr67NgadPlugin.Key:
                    if (!__instance.TryGetComponent<Kr67Vapor>(out _))
                        __instance.gameObject.AddComponent<Kr67Vapor>().plane = __instance;
                    break;
            }
        }
        private sealed class Sample
        {
            internal AeroPart part;
            internal float lift, area, time;
        }
        private static void ReadLoad(AeroPart __instance, ref PtrAllocation<AeroPartFields> ___JobFields)
        {
            if (samples.Count == 0 || !samples.TryGetValue(__instance, out var sample) || !___JobFields.IsCreated) return;
            ref AeroPartFields f = ref ___JobFields.Ref();
            var normal = __instance.GetLiftTransform();
            var up = normal ? normal.up : __instance.transform.up;
            sample.lift = f.hasForce == JobForceType.NoForce || f.submergedAmount > 0 ? 0 :
                Vector3.Dot(f.force, Vector3.ProjectOnPlane(up, f.velocity).normalized);
            sample.area = f.wingArea;
            sample.time = Time.fixedTime;
        }
        private static bool Attached(UnitPart part) => part && !part.IsDetached() && !Fragmented(part);
        private static bool Skin(string name, string side)
        {
            // Mist follows the fixed X2 shell. The separate vortex emitter
            // is parented to the retracting tip, so never bake it into the mask.
            if (name.StartsWith("EKT " + side + " ", StringComparison.Ordinal) &&
                (name.Contains("wing") || name.Contains("flap") || name.Contains("aileron"))) return true;
            if (name=="X2 "+side+" fixedwing1_"+side || name=="X2 "+side+" fixedwing2_"+side) return true;
            if (name == "wingRoot_"+side || name == "wing1_"+side || name == "wing2_"+side ||
                name == "wingtip_"+side || name == "wing1_F"+side || name == "wing2_F"+side ||
                name == "aileron_"+side+"_visible" || name == "flap_upper_"+side+"_visible") return true;
            if (!name.EndsWith(" | LOD0", StringComparison.Ordinal)) return false;
            return name.Contains("Asa fixa "+side+" |") || name.Contains(" "+side+" | skin |") ||
                (name.StartsWith("KRB-67A | ",StringComparison.Ordinal) && name.Contains(" "+side+" | Superior |")) ||
                name.Contains("NGAD | wingRoot_"+side) || name.Contains("continuous shoulder and wing "+side) ||
                (name.Contains("leading slat "+side+"-") && !name.Contains("guide"));
        }

        private sealed class Wing
        {
            internal readonly float[] profile = new float[16];
            internal float tip, pressure, carry;
            internal VaporEmitter vortex;
            internal Sample[] sources;
            internal MeshFilter[] skins;
            internal UnitPart[] owners;
            internal AeroPart tipPart, main;
            internal string key;
            internal Kr67VaporVolume mist;
            private int mask = -1;

            internal void Fit()
            {
                int current = 0;
                for (int i=0; i<skins.Length; ++i)
                    if (skins[i] && Attached(owners[i])) current |= 1 << i;
                if (current == mask) return;
                if (current != 0)
                    mist.Fit(key, skins.Where((m,i) => (current & (1<<i)) != 0), current != (1<<skins.Length)-1);
                mask = current;
            }
            internal void Reset()
            {
                mist?.Hide();
                Array.Clear(profile,0,16);
                tip = carry = pressure = 0;
            }
            internal void Update(Cloud.Atmosphere air, float density, Vector3 flow, float dt)
            {
                Fit();
                if (mask == 0 || !Attached(main)) { Reset(); return; }
                float lift=0, area=0;
                foreach (var s in sources)
                {
                    if (!Attached(s.part) || Time.fixedTime-s.time > .15f || !Cloud.Finite(s.lift) || !(s.area > .001f)) continue;
                    lift += s.lift;
                    area += s.area;
                }
                pressure = area > 0 && flow.z > 1 ? Mathf.Max(0,lift)/area : 0;
                // Suppress the steady trim load, especially on the tailless NG.
                float maneuver = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3600f, 6500f, pressure));
                float span = Mathf.Max(.1f,Mathf.Abs(mist.Tip.x));
                float water = 0, retention = Mathf.Exp(-(area/span)/(15*Mathf.Max(1,flow.z)*.06f));
                for (int i=0; i<profile.Length; ++i)
                {
                    var cloud = maneuver > 0f ? Cloud.Evaluate(air,.5f*pressure*weights[i],.6f) : default;
                    water = Mathf.Max(cloud.Water, water*retention);
                    // Diffuse the trailing edge rather than tracing the flap outline.
                    float falloff = 1f - Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(5,15,i));
                    profile[i] = Cloud.Approach(profile[i],(1-Mathf.Exp(-370f*water))*falloff*maneuver,dt);
                }
                float suction = Cloud.TipSuction(lift,density,flow.magnitude,span,area/span);
                tip = Attached(tipPart) ? Cloud.Approach(tip,Cloud.Evaluate(air,suction,.15f).Opacity*maneuver,dt) : 0;
            }

            internal void Draw(Rigidbody body, Vector3 flow, float visibility, Vector3 transport)
            {
                mist.Draw(profile,flow,visibility,transport);
                var ps = vortex.particles;
                if (!ps || !Attached(tipPart) || !Attached(main) || tip*visibility < .01f) return;
                var origin = vortex.emitTransforms[0];
                if (!origin) return;
                if (!ps.isPlaying) ps.Play(false);
                carry = Mathf.Min(2, carry+Time.deltaTime*vortex.emitFrequency*Mathf.Clamp01(flow.magnitude/Mathf.Max(1,vortex.minSpeed)));
                if (carry < 1) return;
                carry -= 1;
                ps.Emit(new ParticleSystem.EmitParams {
                    position = origin.GlobalPosition().AsVector3(), velocity = body.velocity,
                    startColor = new Color(1,1,1,tip*visibility), applyShapeToPosition = false
                },1);
            }
        }

        private Aircraft plane;
        private UnitPart cockpit;
        private readonly List<Wing> wings = new List<Wing>();
        private VaporEmitter[] original;
        private VaporEffect native;
        private Vector3 transport;
        private float elapsed;
        private bool visible;
        private Camera view;
        private float nextCheck;

        private void Bind()
        {
            native = plane.GetComponent<VaporEffect>();
            cockpit = (UnitPart)Cockpit.GetValue(plane);
            var emitters = (VaporEmitter[])Emitters.GetValue(native);
            var template = plane.definition.unitPrefab.transform;
            var lod = template.GetComponentInChildren<LODGroup>(true).GetLODs()[0].renderers;
            var parts = plane.GetAllParts().OfType<AeroPart>().ToArray();
            foreach (string side in new[]{"L","R"})
            {
                var w = new Wing();
                wings.Add(w);
                w.key = plane.definition.jsonKey+side;
                w.vortex = emitters.Single(e => e.particles && e.particles.name=="wingtipvortex_"+side);
                w.tipPart = parts.Single(p => p.name=="wingtip_"+side);
                w.main = parts.Single(p => p.name=="wing1_"+side);
                w.sources = parts.Where(p => p.name=="wingRoot_"+side || p.name=="wing1_"+side ||
                    p.name=="wing2_"+side || p.name=="wingtip_"+side || p.name=="wing1_F"+side ||
                    p.name=="wing2_F"+side).Select(p => new Sample { part=p }).ToArray();
                w.skins = lod.Where(r => r && Skin(r.name,side)).Select(r=>r.GetComponent<MeshFilter>())
                    .Where(m=>m && m.sharedMesh).Distinct().ToArray();
                if (w.skins.Length == 0 || w.skins.Length > 30 || !w.vortex.emitTransforms[0])
                    throw new InvalidOperationException("Unexpected Ifrit wing layout: "+w.key);
                // Game physics unparents parts after spawn. Bake in rest coordinates,
                // then anchor each volume to the moving inner wing instead of the network root.
                w.owners = w.skins.Select(m => parts.First(p => p.name == m.GetComponentInParent<UnitPart>(true).name)).Cast<UnitPart>().ToArray();
                var anchor = template.GetComponentsInChildren<AeroPart>(true).First(p => p.name == w.main.name);
                w.mist = new Kr67VaporVolume(template,anchor.transform,w.main.transform,w.vortex.particles.gameObject.layer,side);
                w.Fit();
            }
            // Preserve the original transonic cone and any unrelated emitters.
            original = emitters;
            Emitters.SetValue(native, emitters.Where(e => !e.particles || !(e.particles.name.StartsWith("wingVapor_",StringComparison.Ordinal) ||
                e.particles.name.StartsWith("wingtipvortex_",StringComparison.Ordinal))).ToArray());
            foreach (var e in emitters)
                if (e.particles && e.particles.name.StartsWith("wingVapor_",StringComparison.Ordinal))
                    e.particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach (var w in wings)
            {
                foreach (var sample in w.sources) samples[sample.part] = sample;
                if (plane.definition.jsonKey == Kr67NgadPlugin.Key)
                    w.vortex.emitTransforms[0].position = w.mist.WorldTip;
            }
        }

        private void LateUpdate()
        {
            try
            {
                if (!plane) return;
                float gate = Mathf.Clamp01((plane.displayDetail-.4f)/.35f);
                if (Time.unscaledTime >= nextCheck)
                {
                    view = Camera.main;
                    nextCheck = Time.unscaledTime + .5f;
                }
                if (view) gate *= 1f - Mathf.SmoothStep(0,1,Mathf.InverseLerp(200,1200,Vector3.Distance(view.transform.position,transform.position)));
                if (gate <= 0) { if (visible) OnDisable(); return; }
                if (original == null) Bind();
                var body = cockpit && cockpit.rb ? cockpit.rb : plane.rb;
                if (!body) { if (visible) OnDisable(); return; }
                var flow = transform.InverseTransformDirection(body.velocity-Wind(plane));
                transport -= Vector3.Scale(flow,new Vector3(.42f,1.25f,.23f))*(Time.deltaTime*(.008f/.23f));
                for (int i=0; i<3; i++) transport[i] = Mathf.Repeat(transport[i],1f);
                elapsed += Time.deltaTime;
                if (elapsed >= .04f || !visible)
                {
                    var air = Cloud.Ambient(plane.airDensity,body.transform.GlobalPosition().y,.85f);
                    foreach (var w in wings) w.Update(air,plane.airDensity,flow,elapsed);
                    elapsed=0;
                }
                visible=true;
                foreach (var w in wings) w.Draw(body,flow,gate,transport);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Ifrit vapor reverted to native: "+ex);
                Cleanup();
                enabled=false;
            }
        }
        private void OnDisable()
        {
            visible=false;
            foreach (var w in wings) w.Reset();
        }
        private void OnDestroy() => Cleanup();
        private void Cleanup()
        {
            if (native && original != null) Emitters.SetValue(native,original);
            original=null;
            foreach (var w in wings)
            {
                if (w.sources != null) foreach (var s in w.sources) samples.Remove(s.part);
                w.mist?.Dispose();
            }
            wings.Clear();
        }
    }
}


