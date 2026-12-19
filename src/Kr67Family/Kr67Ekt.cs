using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using NuclearOption.Jobs;
using UnityEngine;
using Object = UnityEngine.Object;

using Piece = Japensou.NuclearOption.Kr67Family.Kr67X2.Piece;
using Channel = Japensou.NuclearOption.Kr67Family.Kr67X2.Channel;

namespace Japensou.NuclearOption.Kr67Family
{
    public sealed class Kr67Ekt : MonoBehaviour
    {
        internal const string Key = "JP_KR67_EKT";
        static readonly AccessTools.FieldRef<AeroPart, Vector3> Center =
            AccessTools.FieldRefAccess<AeroPart, Vector3>("centerOfLift");
        static readonly AccessTools.FieldRef<AeroPart, Transform> Normal =
            AccessTools.FieldRefAccess<AeroPart, Transform>("liftNormal");


        [SerializeField] Aircraft plane;
        [SerializeField] Channel[] channels;
        [SerializeField] float sign;
        [SerializeField] Transform innerServo,outerServo;
        float flap,pitch;
        public float Slats {get; private set;}
        public float Foreplane {get; private set;}
        public float Inboard {get; private set;}
        public float Outboard {get; private set;}

        internal static void Install(Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(ControlSurface),nameof(ControlSurface.UpdateJobFields)),
                postfix:new HarmonyMethod(typeof(Kr67Ekt),nameof(Mix)));
            h.Patch(AccessTools.Method(typeof(AeroPart),nameof(AeroPart.UpdateJobFields)),
                postfix:new HarmonyMethod(typeof(Kr67Ekt),nameof(WingJob)));
        }

        // Simplified physics applies force at liftNormal.TransformPoint(centerOfLift).
        // The full-physics job instead rotates the arm and adds torque to the
        // individual rigidbody. Keep its original part-relative offset, including
        // when the game rebuilds job fields after a physics LOD change.
        static void WingJob(AeroPart __instance,ref PtrAllocation<AeroPartFields> ___JobFields)
        {
            if (!___JobFields.IsCreated || !__instance.TryGetComponent<EktAero>(out var link) || !link.rig || __instance.IsDetached()) return;
            ref var fields=ref ___JobFields.Ref();
            fields.centerOfLift=link.partOffset;
            if(link.fraction>0) fields.wingArea*=1+.12f*link.rig.Slats*link.fraction;
        }
        // Keep the stock filters, damage and power loss.
        static void Mix(ControlSurface __instance,Aircraft ___aircraft,ref PtrAllocation<ControlSurfaceFields> ___JobFields)
        {
            if (!___aircraft || !___aircraft.definition || ___aircraft.definition.jsonKey!=Key ||
                !__instance.TryGetComponent<EktSurface>(out var link) || !link.rig || !___JobFields.IsCreated) return;
            var rig=link.rig;
            ref var fields=ref ___JobFields.Ref();
            ref var input=ref fields.controlInputs;
            float roll=Mathf.Clamp(input.roll,-1,1)*rig.sign;
            rig.pitch=Mathf.Clamp(input.pitch,-1,1);
            // Keep both flaps at the requested mean angle even at full stick.
            float limit=link.inner ? 26f : 30f;
            float droop=18f*rig.flap;
            float command=link.inner ? droop-Mathf.Min(21f,limit-droop)*roll : -limit*roll;
            fields.pitchRange=-limit;
            fields.rollRange=fields.yawRange=fields.brakeRange=0;
            input.pitch=Mathf.Clamp(command/limit,-1,1);
        }

        void FixedUpdate()
        {
            if(!plane || !plane.definition || plane.definition.jsonKey!=Key) return;
            float dt=Time.fixedDeltaTime;
            float speed=plane.speed;
            if (float.IsNaN(speed)||float.IsInfinity(speed)) return;
            float eas=speed*Mathf.Sqrt(Mathf.Max(0,plane.airDensity)/1.225f);
            float low=(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(98,166,eas)))*Mathf.Clamp01(speed/28);
            Slats=Mathf.MoveTowards(Slats,low,dt*1.7f);
            flap=Mathf.MoveTowards(flap,plane.gearDeployed?low:0,dt*1.45f);
            Foreplane=Mathf.MoveTowards(Foreplane,Mathf.Clamp(-pitch*9+flap*6,-9,9),dt*60);
            Inboard=innerServo ? -Mathf.DeltaAngle(0,innerServo.localEulerAngles.x):0;
            Outboard=outerServo ? -Mathf.DeltaAngle(0,outerServo.localEulerAngles.x):0;
            foreach(var ch in channels)
            {
                if(!ch || !ch.frame || !ch.owner || ch.owner.IsDetached()) continue;
                float angle=ch.mode=="canard"?Foreplane:ch.mode=="slat"?-16*Slats:ch.mode=="flap"?Inboard:Outboard;
                ch.frame.localRotation=ch.bind*Quaternion.AngleAxis(-angle,ch.axis);
            }
        }

        internal static Krb67aLiveries Assemble(Aircraft aircraft,string folder,List<Object> resources,AircraftParameters config)
        {
            var root=aircraft.transform;
            var parts=aircraft.GetComponentsInChildren<AeroPart>(true).ToDictionary(p=>p.name);
            var stock=aircraft.GetComponentsInChildren<MeshRenderer>(true);
            var materials=stock.SelectMany(r=>r.sharedMaterials).Where(m=>m).GroupBy(m=>m.name).ToDictionary(g=>g.Key,g=>g.First());
            Texture2D Load(string key,bool linear,bool keep)
            {
                var tex=new Texture2D(2,2,TextureFormat.RGBA32,true,linear){name="EKT "+key,anisoLevel=8,filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
                if(!ImageConversion.LoadImage(tex,File.ReadAllBytes(Path.Combine(folder,key+".png")),!keep))throw new InvalidDataException(key);
                return tex;
            }
            var schemes=new Krb67aLiveries(folder,Load,resources,model:"EKT");
            var skin=new Material(materials["Multirole1_skin"]){name="KR-67-EKT | skin"};
            var normal=Load("liveries/normal",true,false);
            var surface=Load("liveries/surface",true,false);
            resources.Add(skin);resources.Add(normal);resources.Add(surface);
            skin.SetTexture("_Normal",normal);skin.SetTexture("_Metallic",surface);
            skin.SetTexture("_AO",Texture2D.whiteTexture);
            skin.SetTexture("_Basecolor",schemes.DefaultWing);skin.SetTexture("_Livery",schemes.DefaultWing);
            var pieces=new List<Piece>();
            using(var f=new BinaryReader(File.OpenRead(Path.Combine(folder,"ekt.mesh"))))
            {
                if(f.ReadUInt32()!=0x33544B45)throw new InvalidDataException("EKT mesh version");
                int count=f.ReadInt32();
                if(count!=48)throw new InvalidDataException("EKT mesh count");
                for(int i=0;i<count;i++)pieces.Add(new Piece(f));
                if(f.BaseStream.Position!=f.BaseStream.Length)throw new InvalidDataException("EKT trailing bytes");
            }
            var removed=Kr67X2.RetireWing(stock);
            var painted=new Dictionary<AeroPart,List<Renderer>>();
            var added=new List<Renderer>();
            var lamps=(Array)AccessTools.Field(typeof(NavLights),"navLights").GetValue(aircraft.GetComponentInChildren<NavLights>(true));
            var emitters=(VaporEmitter[])AccessTools.Field(typeof(VaporEffect),"emitters").GetValue(aircraft.GetComponent<VaporEffect>());
            foreach(string side in new[]{"R","L"})
            {
                float sign=side=="R"?1:-1;
                var wing=parts["wing1_"+side];
                var tip=parts["wingtip_"+side];
                var ail=parts["aileron_"+side];
                var flap=parts["flap_"+side];
                var rig=wing.gameObject.AddComponent<Kr67Ekt>();
                rig.plane=aircraft;rig.sign=sign;
                // Keep the inboard slat with its own section when the outer
                // panel departs. Both hinges are collinear in the source mesh.
                var slats=pieces.Where(p=>p.mode=="slat" && p.owner.EndsWith(side))
                    .OrderBy(p=>Mathf.Abs(p.origin.x)).ToArray();
                if(slats.Length!=2)throw new InvalidDataException("EKT slats "+side);
                slats[0].owner=wing.name;
                var inboard=wing.gameObject.AddComponent<EktAero>();
                inboard.rig=rig;inboard.fraction=1.675f/(14.61f+1.675f);
                var outboard=parts["wing2_F"+side].gameObject.AddComponent<EktAero>();
                outboard.rig=rig;outboard.fraction=1;
                var channels=new List<Channel>();
                Transform Anchor(Transform parent,string label,Vector3 position)
                {
                    var frame=new GameObject("EKT "+side+" "+label){layer=parent.gameObject.layer}.transform;
                    frame.SetParent(parent,false);
                    frame.SetPositionAndRotation(root.TransformPoint(position),root.rotation);
                    return frame;
                }
                Channel Bind(Transform frame,string mode,Vector3 axis)
                {
                    var ch=frame.gameObject.AddComponent<Channel>(); ch.owner=frame.GetComponentInParent<AeroPart>(true);ch.frame=frame;ch.mode=mode;ch.axis=axis;ch.home=frame.localPosition;ch.bind=frame.localRotation;
                    channels.Add(ch);return ch;
                }
                foreach(var panel in new[]{flap,ail})
                {
                    var link=panel.gameObject.AddComponent<EktSurface>();
                    link.rig=rig;link.inner=panel==flap;
                }
                Transform Servo(AeroPart part)
                {
                    var neutral=Anchor(part.transform,"neutral",Vector3.zero);
                    var servo=Anchor(neutral,"servo",Vector3.zero);
                    var ctrl=part.GetComponent<ControlSurface>();
                    AccessTools.Field(typeof(ControlSurface),"servoSpeed").SetValue(ctrl,105f);
                    AccessTools.Field(typeof(ControlSurface),"visibleMesh").SetValue(ctrl,servo.gameObject);
                    Normal(part)=servo;
                    return servo;
                }
                rig.innerServo=Servo(flap);rig.outerServo=Servo(ail);
                foreach(var group in pieces.Where(p=>p.owner.EndsWith(side)).GroupBy(p=>p.mode+p.owner))
                {
                    var first=group.First();
                    var mode=first.mode;
                    var owner=parts[first.owner];
                    var origin=first.origin;
                    var frame=Anchor(owner.transform,group.Key,origin);
                    var mesh=new Mesh{name=frame.name};
                    var verts=new List<Vector3>();var norms=new List<Vector3>();var uvs=new List<Vector2>();var tris=new List<int>();
                    foreach(var p in group)
                    {
                        int start=verts.Count;
                        verts.AddRange(p.vertices.Select(v=>v-origin));norms.AddRange(p.normals);uvs.AddRange(p.uv);
                        tris.AddRange(p.faces.Select(i=>start+i));
                    }
                    mesh.SetVertices(verts);mesh.SetNormals(norms);mesh.SetUVs(0,uvs);
                    mesh.SetTriangles(tris,0);mesh.RecalculateBounds();mesh.RecalculateTangents();
                    resources.Add(mesh);
                    frame.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var r=frame.gameObject.AddComponent<MeshRenderer>();
                    if(mode!="fixed" && mode!="spar")Bind(frame,mode,first.axis);
                    added.Add(r);
                    if(mode=="spar"){r.sharedMaterial=materials["aircraft_structure"];continue;}
                    r.sharedMaterial=skin;
                    r.gameObject.AddComponent<Krb67aPaintSlot>().Configure(r,0);
                    if(!painted.ContainsKey(owner))painted[owner]=new List<Renderer>();
                    painted[owner].Add(r);
                    if(mode=="canard")Normal(parts["wing1_F"+side])=frame;
                    if(owner==tip)
                    {
                        var point=new Vector3(sign*8.22f,-.02f,1.59f);
                        Krb67aTipEffects.FitLamp(lamps,side,tip,root.TransformPoint(point),root.up,frame);
                        var vortex=emitters.Single(e=>e.particles && e.particles.name=="wingtipvortex_"+side);
                        foreach(var tr in vortex.emitTransforms)
                        {
                            tr.SetParent(frame,true);
                            tr.position=root.TransformPoint(new Vector3(sign*8.21f,-.02f,-.46f));
                        }
                    }
                }
                rig.channels=channels.ToArray();
                // Preserve the original area and first moments when splitting
                // the slat allocation across the two damage owners.
                void Plan(AeroPart p,float area,float x,float z,float thickness)
                {
                    p.SetWingArea(area);
                    var point=root.TransformPoint(new Vector3(sign*x,0,z));
                    var normal=Normal(p);
                    var partOffset=p.transform.InverseTransformPoint(point);
                    Center(p)=normal && normal!=p.transform ? normal.InverseTransformPoint(point) : partOffset;
                    if(p.TryGetComponent<EktAero>(out var link) || (normal && normal!=p.transform))
                    {
                        if(!link) link=p.gameObject.AddComponent<EktAero>();
                        link.rig=rig;
                        link.partOffset=partOffset;
                    }
                    Kr67X2.Panel(p,root,resources,pieces.Where(t=>t.owner==p.name && t.mode!="spar"),Vector3.zero,0,thickness);
                }
                Plan(wing,16.285f,(14.61f*3.54f+1.675f*4.4825f)/16.285f,
                    (-14.61f*1.58f+1.675f*.856f)/16.285f,.162f);
                Plan(parts["wing2_"+side],5.84f,6.64f,-.29f,.103f);
                Plan(parts["wing1_F"+side],1.70f,1.73f,5.99f,.052f);
                Plan(parts["wing2_F"+side],1.675f,6.8575f,1.464f,.093f);
                Plan(tip,.97f,8.07f,.57f,.052f);
                Plan(ail,1.86f,6.66f,-1.65f,.047f);
                Plan(flap,2.61f,4.30f,-3.20f,.084f);
            }
            Kr67X2.CompleteWing(aircraft,"KR-67EKT",resources,config,parts,painted,removed,added);
            schemes.Configure(config);
            return schemes;
        }
    }
    public sealed class EktAero : MonoBehaviour
    {
        public Vector3 partOffset;
        public float fraction;
        public Kr67Ekt rig;
    }
    public sealed class EktSurface : MonoBehaviour
    {
        public Kr67Ekt rig;
        public bool inner;
    }
}
