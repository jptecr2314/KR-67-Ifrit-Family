using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NuclearOption.SavedMission;
using HarmonyLib;
using NuclearOption.Jobs;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Japensou.NuclearOption.Kr67Family
{
    // All coordinates in x2.wing are in the unfolded aircraft frame. Parts are
    // unparented by the game, so every pivot and renderer must follow its owner.
    public sealed class Kr67X2 : MonoBehaviour
    {
        internal const string Key = "JP_KR67_X2";
        internal const float Travel = 75.3f;
        internal const float HingeX = 4.865f, HingeZ = -4.46f;
        static readonly AccessTools.FieldRef<UnitPart, DamageMaterial> Damage =
            AccessTools.FieldRefAccess<UnitPart, DamageMaterial>("damageMaterial");
        static readonly AccessTools.FieldRef<AeroPart, Vector3> Center =
            AccessTools.FieldRefAccess<AeroPart, Vector3>("centerOfLift");
        static readonly AccessTools.FieldRef<AeroPart, Transform> Normal =
            AccessTools.FieldRefAccess<AeroPart, Transform>("liftNormal");


        public sealed class Channel : MonoBehaviour
        {
            public AeroPart owner;
            public Transform frame;
            public string mode;
            public Vector3 axis, advance;
            public Vector3 home;
            public Quaternion bind;
            public SkinnedMeshRenderer seals;
            public float[] angles, weights;
        }

        [SerializeField] Aircraft plane;
        [SerializeField] Channel[] channels;
        [SerializeField] float sign;
        [SerializeField] AeroPart blade, outer;
        [SerializeField] Transform innerServo,outerServo;
        [SerializeField] Vector3 tipCenter,aileronCenter,foldAxis,foldCenter;

        public float Sweep {get; private set;} = 1f;
        internal bool Right => sign > 0;
        internal bool Attached => blade && !blade.IsDetached();
        public float Slats {get; private set;}
        public float Levcon {get; private set;}
        [SerializeField] bool hasLevcon;
        const float LevconTravel=14f;
        public float Foreplane {get; private set;}
        public float Inboard {get; private set;}
        public float Outboard {get; private set;}
        float pitch,roll,flap;
        float priorSweep=-1f;
        bool closing=true;
        bool clearOfSpawn;
        Transform launchPad;

        // The Hyperion's moving bays do not set Hangar.elevator. Use the actual
        // pad frame, so a moving ship or vertical travel cannot release a wing.
        bool HoldForLaunch()
        {
            if(clearOfSpawn) return false;
            if(!launchPad && plane.NetworkspawningHangar)
                launchPad=plane.NetworkspawningHangar.GetSpawnTransform();
            if(launchPad)
            {
                var delta=plane.transform.position-launchPad.position;
                if(Vector3.ProjectOnPlane(delta,launchPad.up).sqrMagnitude<13f*13f) return true;
            }
            else if(plane.gearDeployed && plane.speed<12f) return true;
            clearOfSpawn=true;
            launchPad=null;
            return false;
        }

        internal static void Install(Harmony h)
        {
            Kr67WingDamage.Install(h);
            Kr67X2Sweep.Install(h);
            h.Patch(AccessTools.Method(typeof(ControlSurface),nameof(ControlSurface.UpdateJobFields)),
                postfix:new HarmonyMethod(typeof(Kr67X2),nameof(Mix)));
            h.Patch(AccessTools.Method(typeof(AeroPart),nameof(AeroPart.UpdateJobFields)),
                postfix:new HarmonyMethod(typeof(Kr67X2),nameof(Area)));
        }

        static void Mix(ControlSurface __instance,Aircraft ___aircraft,ref PtrAllocation<ControlSurfaceFields> ___JobFields)
        {
            if (!___aircraft || !___aircraft.definition || ___aircraft.definition.jsonKey!=Key ||
                !__instance.TryGetComponent<X2Surface>(out var link) || !link.rig || !___JobFields.IsCreated) return;
            var rig=link.rig;
            ref var fields=ref ___JobFields.Ref();
            ref var input=ref fields.controlInputs;
            float p=Mathf.Clamp(input.pitch,-1,1), r=Mathf.Clamp(input.roll,-1,1);
            if (link.tail)
            {
                // The fins become nearly flat as the tips retract. Use spare
                // stabilator travel while leaving native pitch and yaw intact.
                float spare=Mathf.Max(0f,35f-Mathf.Abs(fields.pitchRange*p)-Mathf.Abs(fields.yawRange*input.yaw));
                fields.rollRange=rig.sign*Mathf.Min(spare,7.5f*Mathf.SmoothStep(0f,1f,rig.Sweep));
                return;
            }
            if (link.inner) { rig.pitch=p; rig.roll=r; }
            // The outer servo parks before sweep starts. Transfer roll when
            // it parks, then hand it back only as the outer panel reappears.
            float limit=link.inner?26f:30f;
            float outerAuthority=rig.closing ? 0f : rig.Exposed;
            // Use more of the existing inner travel for small and intermediate
            // inputs once the long outboard lever is parked. Full stick is unchanged.
            // The outer wing still contributes roll damping during the first
            // part of stowage, even though the aileron is already neutral.
            float remaining=1f-Mathf.Abs(r);
            float damping=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.10f,.75f,rig.Sweep));
            float innerRoll=r*(1f+remaining+damping*remaining*remaining);
            // A parked tip cannot help arrest the roll. Reinforce only an
            // existing opposing servo request, fading out as the roll stops.
            if (link.inner && outerAuthority<1f && r!=0f)
            {
                var body=___aircraft.CockpitRB();
                if (body)
                {
                    float opposed=Mathf.Sign(r)*Vector3.Dot(body.angularVelocity,body.transform.forward);
                    float arrest=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.04f,.40f,opposed));
                    innerRoll+=arrest*Mathf.Clamp(26f*r,-.60f,.60f)*(1f-Mathf.Abs(innerRoll));
                }
            }
            float differential=Mathf.Lerp(24f*innerRoll,16f*r,outerAuthority);
            // Reserve symmetric travel for pitch and flaps before mixing roll.
            float collective=p*7f+rig.flap*6f;
            float room=limit-Mathf.Abs(collective);
            float common=link.inner ? collective-rig.sign*Mathf.Clamp(differential,-room,room)
                : -rig.sign*r*limit*outerAuthority;
            fields.pitchRange=-limit;
            fields.rollRange=fields.yawRange=fields.brakeRange=0;
            input.pitch=Mathf.Clamp(common/limit,-1,1);
            if(link.inner)
            {
                // Only the local split channel reads yaw here. Keep the game's
                // automatic idle brake and allow proportional braking under power.
                fields.yawSplitFactor=1f;
                input.yaw=___aircraft.radarAlt>3f ? Mathf.Clamp01(input.brake) : 0f;
            }
        }

        float Exposed=>Mathf.Clamp01(1-12f*Sweep);
        static void Area(AeroPart __instance,ref PtrAllocation<AeroPartFields> ___JobFields)
        {
            if (!__instance.TryGetComponent<X2Surface>(out var link) || !link.rig || !___JobFields.IsCreated || __instance.IsDetached()) return;
            var rig=link.rig;
            if (link.inner || link.tail) return;
            ref var f=ref ___JobFields.Ref();
            if(link.root)
            {
                // As with the slats, model high lift through the native job.
                // Only this root gets the increment, never the entire aircraft.
                if (rig.Levcon>0 && !__instance.IsDetached())
                {
                    float deployment=rig.Levcon/LevconTravel;
                    f.wingArea*=1f+.055f*deployment;
                    f.dragArea*=1f+.04f*deployment*deployment;
                }
                return;
            }
            float exposed=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.94f,rig.Sweep));
            f.wingArea*=exposed*(1+rig.Slats*.12f);
            f.dragArea*=Mathf.Lerp(.1f,1,exposed);
            f.centerOfLift=__instance==rig.blade?rig.tipCenter:rig.aileronCenter;
        }

        void FixedUpdate()
        {
            if(!plane || !plane.definition || plane.definition.jsonKey!=Key) return;
            float dt=Time.fixedDeltaTime;
            float speed=plane.speed;
            if (float.IsNaN(speed)||float.IsInfinity(speed)) return;
            float eas=speed*Mathf.Sqrt(Mathf.Max(0,plane.airDensity)/1.225f);
            float target=HoldForLaunch() ? 1f : plane.gearDeployed ? 0f : Mathf.Clamp01(plane.GetInputs().customAxis1);
            if (float.IsNaN(target)) return;
            closing=target>0f;
            // Complete every transition. Slats must be seated before the
            // leading edge enters the fairing, including on a rapid reversal.
            float low=(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(96,164,eas)))*Mathf.Clamp01(speed/28);
            Slats=Mathf.MoveTowards(Slats,!closing && Sweep==0?low:0,dt*1.7f);
            if(hasLevcon)
            {
                // Independent of foreplane commands. The inboard pocket
                // lips must be back in line before the moving tip enters.
                float targetAngle=0;
                if(!closing && Sweep==0 && speed>15)
                {
                    var body=plane.CockpitRB();
                    if(body)
                    {
                        var flow=body.transform.InverseTransformDirection(body.velocity-plane.GetWindVelocity());
                        float alpha=Mathf.Atan2(-flow.y,flow.z)*Mathf.Rad2Deg;
                        if(flow.z>15 && !float.IsNaN(alpha))
                        {
                            float lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.5f,12.5f,alpha));
                            float fade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(185,290,eas));
                            float approach=low*.38f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(15,38,flow.z));
                            targetAngle=LevconTravel*fade*Mathf.Lerp(approach,1f,lift);
                        }
                    }
                }
                // Ease into small changes without delaying the interlock.
                float error=Mathf.Abs(targetAngle-Levcon);
                float rate=closing?48f:Mathf.Clamp(error*15f,2f,48f);
                Levcon=Mathf.MoveTowards(Levcon,targetAngle,dt*rate);
            }
            flap=Mathf.MoveTowards(flap,plane.gearDeployed?low:0,dt*1.45f);
            if(!closing || (Slats==0 && Levcon==0 && Mathf.Abs(Outboard)<.2f)) Sweep=Mathf.MoveTowards(Sweep,target,dt*.255f);
            // The canards stay out when the tips retract. Preserve collective
            // travel and taper differential authority at high dynamic pressure.
            float fore=-pitch*10+flap*4;
            float authority=Mathf.Lerp(4f,2f,Mathf.InverseLerp(220f,380f,eas));
            float differential=Mathf.Min(Mathf.Max(0f,10f-Mathf.Abs(fore)),authority)*sign*roll;
            Foreplane=Mathf.MoveTowards(Foreplane,fore-differential,dt*60);
            Inboard=innerServo ? -Mathf.DeltaAngle(0,innerServo.localEulerAngles.x):0;
            Outboard=outerServo ? -Mathf.DeltaAngle(0,outerServo.localEulerAngles.x):0;
            ApplyPose();
        }

        void ApplyPose()
        {
            bool moved=Sweep!=priorSweep;
            if(moved)
                foreach (var hull in hulls)
                    if (hull && hull.part && !hull.part.IsDetached()) hull.Pose(Sweep);
            priorSweep=Sweep;
            float sweep=Travel*sign*Sweep;
            var fold=Quaternion.AngleAxis(-sweep,foldAxis);
            // Center coordinates are stored in each AeroPart's reference frame.
            if(blade) tipCenter=foldCenter+fold*bladeOffset;
            if(outer) aileronCenter=outerPivot+Quaternion.AngleAxis(-sweep,outerAxis)*outerOffset;
            foreach(var ch in channels)
            {
                if(!ch || !ch.frame || !ch.owner || ch.owner.IsDetached()) continue;
                float deflection;
                switch(ch.mode)
                {
                    case "sweep":deflection=sweep;break;
                    case "fin":deflection=sign*(-16+50*Sweep);break;
                    case "canard":deflection=Foreplane;break;
                    case "elevon":deflection=Inboard;break;
                    case "aileron":deflection=sign*Outboard*Exposed;break;
                    case "flaperon":deflection=sign*Mathf.Clamp(19*flap+8*pitch-5*sign*roll,-9,19)*Exposed;break;
                    case "slat":
                        deflection=-18*sign*Slats;
                        ch.frame.localPosition=ch.home+ch.bind*ch.advance*(.01f*Slats);
                        break;
                    case "levcon":
                    case "levconLip":
                        if(!ch.seals)continue;
                        int last=ch.seals.sharedMesh.blendShapeCount-1;
                        float weight=Levcon*(100f/LevconTravel);
                        if(!Mathf.Approximately(ch.seals.GetBlendShapeWeight(last),weight))
                            ch.seals.SetBlendShapeWeight(last,weight);
                        if(ch.mode=="levcon")continue;
                        goto case "seal";
                    case "seal":
                        if(!moved || !ch.seals)continue;
                        int j=1;
                        float a=Sweep*Travel;
                        while(j<ch.angles.Length-1 && ch.angles[j]<a)j++;
                        float t=Mathf.InverseLerp(ch.angles[j-1],ch.angles[j],a);
                        for(int i=0;i<ch.weights.Length/ch.angles.Length;i++)
                        {
                            int k=i*ch.angles.Length+j;
                            float value=Mathf.Lerp(ch.weights[k-1],ch.weights[k],t)*100;
                            if(Mathf.Abs(ch.seals.GetBlendShapeWeight(i)-value)>.01f)ch.seals.SetBlendShapeWeight(i,value);
                        }
                        continue;
                    default:continue;
                }
                ch.frame.localRotation=ch.bind*Quaternion.AngleAxis(-deflection,ch.axis);
            }
        }
        [SerializeField] Vector3 bladeOffset,outerPivot,outerAxis,outerOffset;

        [SerializeField] X2Hull[] hulls;

        // Keep the native collider and part on the same GameObject. Meshes
        // are shared by all spawned aircraft, and no geometry is built in flight.
        static X2Hull FitHull(AeroPart part, Transform root, List<Object> assets, Vector3[] vertices,
            int[] indices, Vector3 origin, Vector3 axis, float start, float end)
        {
            var collider=part.GetComponent<MeshCollider>();
            if (!collider || !collider.convex) throw new InvalidDataException("X2 collider: "+part.name);
            var local=part.transform.worldToLocalMatrix*root.localToWorldMatrix;
            var hull=part.gameObject.AddComponent<X2Hull>();
            hull.target=collider; hull.part=part;
            int n=start==end?1:49;
            hull.poses=new Mesh[n];
            for (int i=0;i<n;i++)
            {
                float angle=Mathf.Lerp(start,end,i/(float)Math.Max(1,n-1));
                var rot=Quaternion.AngleAxis(angle,axis);
                var points=new Vector3[vertices.Length];
                for (int j=0;j<points.Length;j++)
                    points[j]=local.MultiplyPoint3x4(origin+rot*(vertices[j]-origin));
                var mesh=new Mesh {name="X2 hull "+part.name+" "+i,vertices=points,triangles=indices};
                assets.Add(mesh);
                mesh.RecalculateBounds();
                Physics.BakeMesh(mesh.GetInstanceID(),true,collider.cookingOptions);
                hull.poses[i]=mesh;
            }
            hull.Pose(0);
            return hull;
        }

        internal static X2Hull Panel(AeroPart part, Transform root, List<Object> assets, IEnumerable<Piece> pieces,
            Vector3 pivot,float travel,float thickness)
        {
            // A 2D support polygon keeps the moving wing inside the convex
            // cooking limit even with all the painted bevels and slats.
            var vertices=pieces.SelectMany(p=>p.vertices).ToArray();
            var points=new List<Vector3>();
            float y=(vertices.Min(v=>v.y)+vertices.Max(v=>v.y))*.5f;
            for (int i=0;i<32;i++)
            {
                float a=i*Mathf.PI/16;
                var dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                float best=float.NegativeInfinity;
                Vector3 p=Vector3.zero;
                foreach (var vertex in vertices)
                {
                    float dot=Vector3.Dot(dir,vertex);
                    if (dot>best) { p=vertex;best=dot; }
                }
                p.y=y+thickness;
                if (!points.Any(v=>(v-p).sqrMagnitude<.000001f)) points.Add(p);
            }
            int n=points.Count;
            if(n<3)throw new InvalidDataException("X2 empty hull: "+part.name);
            var triangles=new List<int>();
            for (int i=0;i<n;i++)
            {
                int j=(i+1)%n;
                points.Add(points[i]-Vector3.up*(2*thickness));
                triangles.AddRange(new[]{i,j,n+j,i,n+j,n+i});
                if(i>0 && j!=0)triangles.AddRange(new[]{0,j,i,n,n+i,n+j});
            }
            return FitHull(part,root,assets,points.ToArray(),triangles.ToArray(),pivot,Vector3.up,0,travel);
        }

        internal sealed class Piece
        {
            internal string owner,mode,label;
            internal Vector3[] vertices,normals,levconDelta,levconNormals;
            internal Vector2[] uv;
            internal int[] faces;
            internal Vector3 origin,axis,advance;
            internal float[] angles,weights;
            internal Piece Half(string section,float boundary,bool outside)
            {
                // The exported spars are rectangular bars, including the diagonal
                // brace. Cut their end rings along the bar, not along world X.
                var copy=(Piece)MemberwiseClone();
                copy.owner=section;
                copy.vertices=(Vector3[])vertices.Clone();
                var ends=vertices.Distinct().OrderBy(v=>Mathf.Abs(v.x)).ToArray();
                var axis=(ends.Skip(ends.Length/2).Aggregate(Vector3.zero,(a,v)=>a+v)
                    -ends.Take(ends.Length/2).Aggregate(Vector3.zero,(a,v)=>a+v)).normalized;
                for(int i=0;i<vertices.Length;i++)
                {
                    var v=vertices[i];
                    if((Mathf.Abs(v.x)<boundary)==outside)
                        copy.vertices[i]=v+axis*((Mathf.Sign(v.x)*boundary-v.x)/axis.x);
                }
                return copy;
            }
            internal Piece(BinaryReader f,bool authoredLevcon=false)
            {
                string ReadName()=>System.Text.Encoding.UTF8.GetString(f.ReadBytes(f.ReadUInt16()));
                Vector3 V()=>new Vector3(f.ReadSingle(),f.ReadSingle(),f.ReadSingle());
                label=ReadName();owner=ReadName();mode=ReadName();
                origin=V();axis=V();advance=V();
                int poses=f.ReadInt32();
                if(poses!=((mode=="seal"||mode=="levconLip")?85:0))throw new InvalidDataException(label);
                angles=new float[poses];weights=new float[poses];
                for(int i=0;i<poses;i++){angles[i]=f.ReadSingle();weights[i]=f.ReadSingle();}
                int n=f.ReadInt32(),m=f.ReadInt32();
                if(n<3||n>65535||m<3||m>300000||m%3!=0)throw new InvalidDataException(label);
                vertices=new Vector3[n];normals=new Vector3[n];uv=new Vector2[n];faces=new int[m];
                if(authoredLevcon && (mode=="levcon" || mode=="levconLip"))
                {
                    levconDelta=new Vector3[n];levconNormals=new Vector3[n];
                }
                for(int i=0;i<n;i++)
                {
                    vertices[i]=V();normals[i]=V();uv[i]=new Vector2(f.ReadSingle(),f.ReadSingle());
                    if(levconDelta!=null){levconDelta[i]=V();levconNormals[i]=V();}
                }
                for(int i=0;i<m;i++){faces[i]=f.ReadUInt16();if(faces[i]>=n)throw new InvalidDataException(label);}
            }
        }

        internal static HashSet<Renderer> RetireWing(MeshRenderer[] stock)
        {
            var removed=new HashSet<Renderer>();
            foreach(var r in stock)
            {
                var owner=r.GetComponentInParent<AeroPart>(true);
                if(!owner || r.name.StartsWith("navlight_"))continue;
                if(new[]{"wing1_","wing2_","wingtip_","flap_","aileron_"}.Any(s=>owner.name.StartsWith(s,StringComparison.Ordinal)))
                {
                    r.enabled=false;
                    // Loading a blank station re-enables its original cover.
                    if (r.name.StartsWith("pylon_",StringComparison.Ordinal) && r.name.EndsWith("_plug",StringComparison.Ordinal))
                        r.GetComponent<MeshFilter>().sharedMesh=null;
                    removed.Add(r);
                }
            }
            return removed;
        }

        // Measured in aircraft space at the native weapon anchors, not at the
        // renderer pivots. Keep both rails parallel to the aircraft centreline.
        // EKT sweeps forward. X2 stays on the fixed pocket, clear of the blade.
        private static void FitWingRacks(Aircraft aircraft, bool x2, Dictionary<string,AeroPart> parts,
            HashSet<Renderer> removed, List<Renderer> added)
        {
            var root=aircraft.transform;
            var sets=aircraft.weaponManager.hardpointSets;
            for(int i=1;i<=2;i++)
            {
                var group=sets.Single(s=>s.name==(i==1?"Inner Wing Pylons":"Outer Wing Pylons"));
                var anchor=x2
                    ? (i==1 ? new Vector3(3.25f,-.376f,-1.47f) : new Vector3(5.19f,-.36f,-3.47f))
                    : (i==1 ? new Vector3(4.19f,-.272f,-.96f) : new Vector3(6.48f,-.291f,.04f));
                foreach(string side in new[]{"L","R"})
                {
                    var mount=group.hardpoints.Single(h=>h.Pylon && h.Pylon.name=="pylon_"+side+i);
                    var rack=mount.Pylon;
                    var owner=parts["wing"+i+"_"+side];
                    if(mount.part!=owner || rack.transform.parent!=owner.transform ||
                        !mount.transform || !mount.transform.IsChildOf(rack.transform))
                        throw new InvalidOperationException("Unexpected Ifrit wing station "+rack.name);

                    var target=anchor;
                    if(side=="L")target.x=-target.x;
                    rack.transform.position+=root.TransformPoint(target)-mount.transform.position;
                    // Let the native loadout switch the carrier. The uncut skin
                    // already closes each empty station, so leave its old plug retired.
                    removed.Remove(rack);
                    added.Add(rack);
                }
            }
        }

        internal static void CompleteWing(Aircraft aircraft, string code, List<Object> resources, AircraftParameters config,
            Dictionary<string,AeroPart> parts, Dictionary<AeroPart,List<Renderer>> painted,
            HashSet<Renderer> removed, List<Renderer> added)
        {
            var root=aircraft.transform;
            Kr67WingDamage.Configure(root,code=="KR-67-X2",parts,painted,added,resources);
            FitWingRacks(aircraft,code=="KR-67-X2",parts,removed,added);
            Krb67aStores.AddCenterPair(aircraft,code=="KR-67-X2",parts,added);
            X2Contacts.Bind(root);
            var lod=root.GetComponentInChildren<LODGroup>(true);
            var levels=lod.GetLODs();
            var previous=levels.SelectMany(l=>l.renderers).Where(r=>r).Distinct().ToArray();
            var close=levels[0].renderers.Where(r=>r && !removed.Contains(r)).ToArray();
            for(int i=0;i<levels.Length;i++)
                levels[i].renderers=close.Concat(added.Where(r=>i==0||!r.name.Contains("spar"))).Distinct().ToArray();
            var included=new HashSet<Renderer>(levels.SelectMany(l=>l.renderers));
            foreach(var renderer in previous)if(!included.Contains(renderer))renderer.enabled=false;
            lod.SetLODs(levels);lod.RecalculateBounds();
            foreach(var p in parts.Values)
            {
                var src=Damage(p);
                var keep=new List<Renderer>();var slots=new List<byte>();
                if(src?.renderers!=null)
                    for(int i=0;i<src.renderers.Count;i++)
                        if(src.renderers[i]&&!removed.Contains(src.renderers[i]))
                        {
                            keep.Add(src.renderers[i]);
                            slots.Add(src.indices!=null&&i<src.indices.Length?src.indices[i]:(byte)0);
                        }
                // The stock wing roots share the body UVs. Keep their original
                // skin slots registered alongside the new canard shoulders.
                if(p.name=="wingRoot_L" || p.name=="wingRoot_R")
                {
                    foreach(var r in close.Where(r=>r.name==p.name && r.GetComponentInParent<AeroPart>(true)==p))
                    {
                        var materials=r.sharedMaterials;
                        for(int i=0;i<materials.Length;i++)
                        {
                            if(!materials[i] || !materials[i].name.StartsWith("Multirole1_skin",StringComparison.Ordinal))continue;
                            if(Enumerable.Range(0,keep.Count).Any(j=>keep[j]==r && slots[j]==i))continue;
                            keep.Add(r);
                            slots.Add((byte)i);
                        }
                    }
                }
                if(painted.TryGetValue(p,out var members))
                {keep.AddRange(members);slots.AddRange(new byte[members.Count]);}
                Damage(p)=new DamageMaterial{renderers=keep,indices=slots.ToArray(),threshold=src?.threshold??0};
                // The stock root now shares damage with the painted shoulder.
                if((p.name=="wingRoot_L" || p.name=="wingRoot_R") && p.TryGetComponent<Kr67WingDamage>(out var repair))
                    repair.BindRoot(Damage(p));
            }
            // Preserve the clean presets. Keep the native menus and network indices.
            var sets=aircraft.weaponManager.hardpointSets;
            var stockWing=sets.Select(z=>z.name=="Inner Wing Pylons"||z.name=="Outer Wing Pylons").ToArray();
            Kr67Loadouts.Adapt(config, loadout =>
            {
                for (int i=0; i<stockWing.Length && i<loadout.mounts.Count; ++i)
                    if (stockWing[i]) loadout.mounts[i] = Loadout.Mount.Empty;
                Krb67aStores.Normalize(aircraft.weaponManager,loadout);
            });
            Krb67aDamageDisplay.Bind(aircraft,code,resources);
        }

        internal static Krb67aLiveries Assemble(Aircraft aircraft,string folder,List<Object> resources,AircraftParameters config)
        {
            // Tune the cloned X2's native rate loop, keeping the original trim,
            // load limit and the player's flight-assist setting.
            var fbw=aircraft.GetControlsFilter().GetFlyByWire();
            var gain=AccessTools.Field(typeof(ControlsFilter.FlyByWire),"pFactorFast");
            gain.SetValue(fbw,(float)gain.GetValue(fbw)*2.2f);
            var rollGain=AccessTools.Field(typeof(ControlsFilter.FlyByWire),"rollTightness");
            rollGain.SetValue(fbw,(float)rollGain.GetValue(fbw)*1.35f);
            var root=aircraft.transform;
            var parts=aircraft.GetComponentsInChildren<AeroPart>(true).ToDictionary(p=>p.name);
            var stock=aircraft.GetComponentsInChildren<MeshRenderer>(true);
            var materials=stock.SelectMany(r=>r.sharedMaterials).Where(m=>m).GroupBy(m=>m.name).ToDictionary(g=>g.Key,g=>g.First());
            Texture2D Load(string key,bool linear,bool keep) =>
                IfritTexture.Load(folder, key, "X2 ", linear, keep);
            var schemes=new Krb67aLiveries(folder,Load,resources,true);
            var skin=new Material(materials["Multirole1_skin"]){name="KR-67-X2 | skin"};
            var normal=Load("liveries/normal",true,false);
            var surface=Load("liveries/surface",true,false);
            resources.Add(skin);resources.Add(normal);resources.Add(surface);
            skin.SetTexture("_Normal",normal);skin.SetTexture("_Metallic",surface);
            skin.SetTexture("_AO",Texture2D.whiteTexture);
            skin.SetTexture("_Basecolor",schemes.DefaultWing);skin.SetTexture("_Livery",schemes.DefaultWing);
            var pieces=new List<Piece>();
            using(var f=IfritRecipe.Wing(folder,"x2"))
            {
                uint version=f.ReadUInt32();
                bool authored=version==0x36313258; // X216 carries the two full Blender poses.
                if(version!=0x34313258 && version!=0x35313258 && !authored)throw new InvalidDataException("X2 mesh version");
                int count=f.ReadInt32();
                if(count<20||count>500)throw new InvalidDataException("X2 mesh count");
                for(int i=0;i<count;i++)pieces.Add(new Piece(f,authored));
                if(version==0x35313258 || authored)
                    foreach(string side in new[]{"R","L"})
                    {
                        var rootPieces=pieces.Where(p=>p.owner=="wing1_"+side);
                        if(rootPieces.Count(p=>p.mode=="levcon")!=4 || rootPieces.Count(p=>p.mode=="levconLip")!=(authored?10:8))
                            throw new InvalidDataException("X2 incomplete LEVCON "+side);
                    }
                if(f.BaseStream.Position!=f.BaseStream.Length)throw new InvalidDataException("X2 trailing bytes");
            }
            pieces=Kr67WingDamage.Partition(pieces);
            var removed=RetireWing(stock);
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
                var rig=wing.gameObject.AddComponent<Kr67X2>();
                rig.plane=aircraft;rig.sign=sign;rig.blade=tip;rig.outer=ail;
                var channels=new List<Channel>();
                var pivot=new Vector3(sign*HingeX,0,HingeZ);
                var swept=new Dictionary<AeroPart,Transform>();
                Transform Anchor(Transform parent,string label,Vector3 position)
                {
                    var frame=new GameObject("X2 "+side+" "+label){layer=parent.gameObject.layer}.transform;
                    frame.SetParent(parent,false);
                    frame.SetPositionAndRotation(root.TransformPoint(position),root.rotation);
                    return frame;
                }
                Channel Bind(Transform frame,string mode,Vector3 axis)
                {
                    var ch=frame.gameObject.AddComponent<Channel>(); ch.owner=frame.GetComponentInParent<AeroPart>(true);ch.frame=frame;ch.mode=mode;ch.axis=axis;ch.home=frame.localPosition;ch.bind=frame.localRotation;
                    channels.Add(ch);return ch;
                }
                foreach(var part in new[]{tip,ail})
                {
                    var frame=Anchor(part.transform,"pivot",pivot);
                    swept.Add(part,frame);Bind(frame,"sweep",Vector3.up);
                    var link=part.gameObject.AddComponent<X2Surface>();link.rig=rig;
                    // Sweep is driven by the rig. At 20+ Cold Front creates an extra spring hinge.
                    foreach(var joint in part.Joints)
                        if(joint.solverIterations<20) joint.solverIterations=Mathf.Max(joint.solverIterations,18);
                }
                var inner=flap.gameObject.AddComponent<X2Surface>();
                inner.rig=rig;inner.inner=true;
                // The inboard servo must cross neutral promptly when it carries
                // both axes. Set its rate on the clone before the native job starts.
                AccessTools.Field(typeof(ControlSurface),"servoSpeed").SetValue(flap.GetComponent<ControlSurface>(),190f);
                AccessTools.Field(typeof(ControlSurface),"servoSpeed").SetValue(ail.GetComponent<ControlSurface>(),105f);
                Transform Servo(AeroPart part)
                {
                    var neutral=Anchor(part.transform,"neutral",Vector3.zero);
                    var servo=Anchor(neutral,"servo",Vector3.zero);
                    var ctrl=part.GetComponent<ControlSurface>();
                    AccessTools.Field(typeof(ControlSurface),"visibleMesh").SetValue(ctrl,servo.gameObject);
                    Normal(part)=servo;
                    return servo;
                }
                rig.innerServo=Servo(flap);rig.outerServo=Servo(ail);
                var fin=stock.First(r=>r.name=="elevator_"+side+"_visible").transform;
                var finPivot=Anchor(fin.parent,"tail",new Vector3(sign*2.36f,.348f,-5.17f));
                Bind(finPivot,"fin",new Vector3(sign*.061f,.088f,1).normalized);
                fin.SetParent(finPivot,true);
                var slime=stock.FirstOrDefault(r=>r.name=="slimelight_R"+side);
                if(slime && !slime.transform.IsChildOf(fin))slime.transform.SetParent(finPivot,true);
                var groups=pieces.Where(p=>p.owner.EndsWith(side)).GroupBy(p=>
                    p.mode=="slat"?p.label:p.mode+p.owner);
                foreach(var group in groups)
                {
                    var first=group.First();
                    var mode=first.mode;
                    var owner=mode=="canard" ? parts["wing1_F"+side] :
                        mode=="seal" && first.owner=="wing2_"+side ? parts["wing2_F"+side] : parts[first.owner];
                    var origin=first.origin;
                    var frame=Anchor(swept.TryGetValue(owner,out var carrier)?carrier:owner.transform,group.Key,origin);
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
                    Renderer r;
                    if(mode=="seal" || mode=="levconLip" || mode=="levcon")
                    {
                        int offset=0;
                        if(mode!="levcon")foreach(var p in group)
                        {
                            var delta=new Vector3[verts.Count];
                            foreach(var v in p.vertices)delta[offset++]=Vector3.up*(.069f*Mathf.Sign(v.y)-.95f*v.y);
                            mesh.AddBlendShapeFrame(p.label,100,delta,null,null);
                        }
                        if(mode!="seal")
                        {
                            var delta=new Vector3[verts.Count];
                            var normals=new Vector3[verts.Count];
                            if(first.levconDelta!=null)
                            {
                                int start=0;
                                foreach(var p in group)
                                {
                                    p.levconDelta.CopyTo(delta,start);
                                    p.levconNormals.CopyTo(normals,start);
                                    start+=p.vertices.Length;
                                }
                            }
                            else for(int i=0;i<verts.Count;i++)
                            {
                                // R15 has a short flexible return behind the rigid panel.
                                float blend=Mathf.InverseLerp(-.0419f,.042f,Vector3.Dot(verts[i],first.advance));
                                var bend=Quaternion.AngleAxis(LevconTravel*blend,first.axis);
                                delta[i]=bend*verts[i]-verts[i];
                                normals[i]=bend*norms[i]-norms[i];
                            }
                            mesh.AddBlendShapeFrame("LEVCON",100,delta,normals,null);
                            if(mode=="levcon")
                            {
                                rig.hasLevcon=true;
                                var link=wing.gameObject.AddComponent<X2Surface>();
                                link.root=true;link.rig=rig;
                            }
                        }
                        var strips=frame.gameObject.AddComponent<SkinnedMeshRenderer>();
                        strips.sharedMesh=mesh;strips.rootBone=frame;strips.localBounds=mesh.bounds;
                        var ch=Bind(frame,mode,Vector3.zero);
                        ch.seals=strips;ch.angles=first.angles;ch.weights=group.SelectMany(p=>p.weights).ToArray();
                        r=strips;
                    }
                    else
                    {
                        frame.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                        r=frame.gameObject.AddComponent<MeshRenderer>();
                        if(mode!="sweep" && mode!="fixed" && mode!="spar")
                            Bind(frame,mode,first.axis).advance=first.advance;
                    }
                    added.Add(r);
                    if(mode=="spar"){r.sharedMaterial=materials["aircraft_structure"];continue;}
                    r.sharedMaterial=skin;
                    r.gameObject.AddComponent<Krb67aPaintSlot>().Configure(r,0);
                    if(!painted.ContainsKey(owner))painted[owner]=new List<Renderer>();
                    painted[owner].Add(r);
                    if(mode=="canard")Normal(parts["wing1_F"+side])=frame;
                    if(mode=="sweep")
                    {
                        var point=verts.OrderByDescending(v=>sign*v.x).First()+origin;
                        point.x-=sign*.075f;point.z-=.03f;point.y=.018f;
                        Krb67aTipEffects.FitLamp(lamps,side,tip,root.TransformPoint(point),root.up,carrier);
                        var vortex=emitters.Single(e=>e.particles && e.particles.name=="wingtipvortex_"+side);
                        foreach(var emitter in vortex.emitTransforms)
                        {
                            var tr=emitter;
                            tr.SetParent(carrier,true);
                            tr.position=root.TransformPoint(point-Vector3.forward*.19f);
                        }
                    }
                }
                rig.channels=channels.ToArray();
                IEnumerable<Piece> Surface(AeroPart a) => pieces.Where(p=>p.owner==a.name && p.mode!="spar" && p.mode!="seal");
                Panel(wing,root,resources,Surface(wing),pivot,0,.15f);
                var second=parts["wing2_"+side];
                Panel(second,root,resources,Surface(second),pivot,0,.113f);
                Panel(flap,root,resources,Surface(flap),pivot,0,.079f);
                Panel(parts["wing1_F"+side],root,resources,pieces.Where(p=>p.owner.EndsWith(side)&&p.mode=="canard"),pivot,0,.069f);
                Panel(parts["wing2_F"+side],root,resources,pieces.Where(p=>p.owner==second.name&&p.mode=="seal"),pivot,0,.062f);
                var moving=new List<X2Hull>{
                    Panel(tip,root,resources,Surface(tip),pivot,-Travel*sign,.049f),
                    Panel(ail,root,resources,Surface(ail),pivot,-Travel*sign,.031f)
                };
                var tail=parts["elevator_"+side];
                var stabilator=tail.gameObject.AddComponent<X2Surface>();
                stabilator.rig=rig;stabilator.tail=true;
                // The retail collider cannot be read at runtime. Reuse
                // the outline sampled from the neutral Ifrit fin in Blender.
                var finOutline=new[]{
                    new Vector3(2.813f,.69f,-7.926f),new Vector3(4.531f,2.181f,-7.67f),
                    new Vector3(4.48f,2.098f,-6.334f),new Vector3(2.444f,.349f,-4.732f),
                    new Vector3(2.321f,.363f,-5.548f),new Vector3(2.264f,.17f,-7.218f)};
                var shell=new List<Vector3>();
                var faces=new List<int>();
                for(int k=0;k<6;k++)
                {
                    int next=(k+1)%6;
                    var p=finOutline[k];p.x*=sign;
                    var half=new Vector3(-.04f*sign,.045f,0);
                    shell.Add(p+half);shell.Add(p-half);
                    int a=k*2,b=next*2;
                    faces.AddRange(new[]{a,b,b+1,a,b+1,a+1});
                    if(k>0&&next>0)faces.AddRange(new[]{0,b,a,1,a+1,b+1});
                }
                moving.Add(FitHull(tail,root,resources,shell.ToArray(),faces.ToArray(),
                    root.InverseTransformPoint(finPivot.position),new Vector3(sign*.061f,.088f,1).normalized,
                    16*sign,-34*sign));
                rig.hulls=moving.ToArray();
                // Use projected exposed areas. The front portion of wing1 is
                // allocated to the canard and the slats share the outer panel.
                void Plan(AeroPart p,float area,float x,float z)
                {
                    p.SetWingArea(area);
                    Center(p)=p.transform.InverseTransformPoint(root.TransformPoint(new Vector3(sign*x,0,z)));
                }
                Plan(wing,9.40f,3.06f,-1.12f);
                Plan(parts["wing2_"+side],6.52f,4.35f,-2.16f);
                Plan(parts["wing1_F"+side],1.70f,1.64f,5.99f);
                Plan(parts["wing2_F"+side],.38f,4.38f,-1.05f);
                Plan(tip,5.58f,7.13f,-2.32f);Plan(ail,1.52f,8.02f,-2.65f);
                Plan(flap,2.03f,3.76f,-5.04f);
                rig.foldAxis=tip.transform.InverseTransformDirection(root.up);
                rig.outerAxis=ail.transform.InverseTransformDirection(root.up);
                rig.foldCenter=tip.transform.InverseTransformPoint(root.TransformPoint(pivot));
                rig.outerPivot=ail.transform.InverseTransformPoint(root.TransformPoint(pivot));
                rig.tipCenter=Center(tip);rig.aileronCenter=Center(ail);
                rig.bladeOffset=rig.tipCenter-rig.foldCenter;
                rig.outerOffset=rig.aileronCenter-rig.outerPivot;
            }
            Kr67X2Sweep.Attach(aircraft,config,Travel);
            CompleteWing(aircraft,"KR-67-X2",resources,config,parts,painted,removed,added);
            // Bake the closed pose into the inactive template before any clone
            // can enter physics. Compute LOD bounds and damage meshes open first.
            foreach(string side in new[]{"R","L"}) parts["wing1_"+side].GetComponent<Kr67X2>().ApplyPose();
            schemes.Configure(config);
            return schemes;
        }
    }
    // A retracting wing deliberately shares space with its own structure.
    // Suppress only contacts between attached parts on this particular aircraft.
    // Keep the native collision layers, other vehicles and detached parts intact.
    [DefaultExecutionOrder(500)]
    public sealed class X2Contacts : MonoBehaviour
    {
        [SerializeField] Collider[] cells;
        [SerializeField] UnitPart[] owners;
        [SerializeField] int[] changed;
        bool[] active;
        bool[,] ours;
        internal static void Bind(Transform root)
        {
            var c=root.gameObject.AddComponent<X2Contacts>();
            c.cells=root.GetComponentsInChildren<Collider>(true)
                .Where(v=>!v.isTrigger && v.GetComponentInParent<UnitPart>(true)).ToArray();
            c.owners=c.cells.Select(v=>v.GetComponentInParent<UnitPart>(true)).ToArray();
            c.changed=Enumerable.Range(0,c.cells.Length).Where(i=>c.cells[i].GetComponent<X2Hull>()).ToArray();
        }
        void Start()
        {
            active=new bool[cells.Length];
            ours=new bool[changed.Length,cells.Length];
            FixedUpdate();
        }
        void FixedUpdate()
        {
            if (active==null) return;
            bool refresh=false;
            for(int b=0;b<cells.Length;b++)
            {
                bool on=cells[b] && cells[b].enabled && cells[b].gameObject.activeInHierarchy &&
                    owners[b] && !owners[b].IsDetached();
                if(active[b]!=on){active[b]=on;refresh=true;}
            }
            if(refresh) Sync();
        }
        void Sync()
        {
            for(int i=0;i<changed.Length;i++)
            {
                int a=changed[i];
                for(int b=0;b<cells.Length;b++)
                {
                    if(owners[a]==owners[b])continue;
                    if(active[a] && active[b])
                    {
                        if(Physics.GetIgnoreCollision(cells[a],cells[b]))continue;
                        Physics.IgnoreCollision(cells[a],cells[b],true);
                        ours[i,b]=true;
                    }
                    else if(ours[i,b])
                    {
                        if(cells[a] && cells[b])Physics.IgnoreCollision(cells[a],cells[b],false);
                        ours[i,b]=false;
                    }
                }
            }
        }
        void OnDestroy()
        {
            if(active==null)return;
            Array.Clear(active,0,active.Length);
            Sync();
        }
    }

    public sealed class X2Hull : MonoBehaviour
    {
        public MeshCollider target;
        public AeroPart part;
        public Mesh[] poses;
        public void Pose(float ratio)
        {
            if (!target) return;
            var mesh=poses[Mathf.RoundToInt(ratio*(poses.Length-1))];
            if (target.sharedMesh!=mesh) target.sharedMesh=mesh;
        }
    }

    public sealed class X2Surface:MonoBehaviour
    {
        public Kr67X2 rig;
        public bool inner,tail;
        public bool root;
    }
}
