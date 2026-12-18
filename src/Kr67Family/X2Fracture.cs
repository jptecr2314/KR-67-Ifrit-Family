using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Japensou.NuclearOption.Kr67Family
{
    // Visual states are baked once on the inactive template. The original
    // renderers keep their livery, damage shader, LOD membership and pivots.
    public sealed class X2Fracture : MonoBehaviour
    {
        [SerializeField] AeroPart section, flap;
        [SerializeField] SkinnedMeshRenderer rootSkin;
        [SerializeField] MeshFilter panel, elevon;
        [SerializeField] Mesh rootWhole, rootTorn, panelWhole, panelTorn, flapWhole, flapTorn;
        [SerializeField] MeshCollider flapCollider;
        [SerializeField] Mesh originalHull, shortHull;
        [SerializeField] X2Fracture socket;
        [SerializeField] SkinnedMeshRenderer seals;
        [SerializeField] Mesh openSeal, closedSeal, openPanel, openDebris;
        [SerializeField] MeshRenderer stump;
        [SerializeField] SkinnedMeshRenderer paintSource;
        bool missingBlade;
        bool separated, shortened;

        void Awake() => section.OnDetach+=Separate;
        void OnDestroy()
        {
            if(section) section.OnDetach-=Separate;
        }

        void Separate(UnitPart part)
        {
            if(separated || part!=section)return;
            separated=true;
            if(stump && paintSource)
            {
                var block=new MaterialPropertyBlock();
                paintSource.GetPropertyBlock(block,0);
                stump.sharedMaterial=paintSource.sharedMaterial;
                stump.SetPropertyBlock(block,0);
                stump.gameObject.SetActive(true);
            }
            if(panel)panel.sharedMesh=missingBlade?openDebris:panelTorn;
            if(socket)socket.OpenPocket(true);
            if(rootSkin)ChangeRoot(rootTorn);
            if(flap && !flap.IsDetached() && elevon && flapCollider)
            {
                shortened=true;
                elevon.sharedMesh=flapTorn;
                flapCollider.sharedMesh=shortHull;
            }
        }

        void OpenPocket(bool open)
        {
            missingBlade=open;
            if(panel)panel.sharedMesh=separated?(open?openDebris:panelTorn):(open?openPanel:panelWhole);
            if(!seals)return;
            var weights=new float[seals.sharedMesh.blendShapeCount];
            for(int i=0;i<weights.Length;i++)weights[i]=seals.GetBlendShapeWeight(i);
            seals.sharedMesh=open?openSeal:closedSeal;
            for(int i=0;i<weights.Length;i++)seals.SetBlendShapeWeight(i,weights[i]);
        }

        void ChangeRoot(Mesh mesh)
        {
            float deployment=rootSkin.GetBlendShapeWeight(0);
            rootSkin.sharedMesh=mesh;
            rootSkin.SetBlendShapeWeight(0,deployment);
        }

        internal void Restore()
        {
            if(!separated)return;
            separated=false;
            if(stump)stump.gameObject.SetActive(false);
            if(panel)panel.sharedMesh=missingBlade?openPanel:panelWhole;
            if(socket)socket.OpenPocket(false);
            if(rootSkin)ChangeRoot(rootWhole);
            if(shortened && elevon && flapCollider)
            {
                elevon.sharedMesh=flapWhole;
                flapCollider.sharedMesh=originalHull;
            }
            shortened=false;
        }

        internal static void Bind(Transform root,float sign,AeroPart inner,AeroPart outer,AeroPart tip,AeroPart flap,
            AeroPart front,AeroPart gearBay,Dictionary<AeroPart,List<Renderer>> skins,List<Renderer> added,List<Object> resources)
        {
            var lev=skins[inner].OfType<SkinnedMeshRenderer>().FirstOrDefault(r=>r.sharedMesh.blendShapeCount==1 &&
                r.sharedMesh.GetBlendShapeName(0)=="LEVCON");
            if(!lev)return; // old X214 export without a deformable root
            MeshFilter Find(AeroPart part,string token)=>skins[part].Single(r=>r.name.Contains(token)).GetComponent<MeshFilter>();
            var joint=outer.gameObject.AddComponent<X2Fracture>();
            joint.section=outer;
            joint.rootSkin=lev;
            joint.rootWhole=lev.sharedMesh;
            joint.panel=Find(outer,"fixedwing2_");
            joint.panelWhole=joint.panel.sharedMesh;
            joint.flap=flap;
            joint.elevon=Find(flap,"elevonflap_");
            joint.flapWhole=joint.elevon.sharedMesh;
            // Stations (longitudinal, span) follow the bays between the ribs.
            // Both torn faces use the same path. The small material loss and
            // different upper and lower lips expose the uncut spar ends.
            var path=new (float z,float x)[]{
                (-6.10f,3.23f),(-5.74f,3.46f),(-5.66f,3.42f),(-5.61f,3.60f),
                (-5.39f,3.54f),(-5.34f,3.74f),(-5.14f,3.66f),(-4.94f,3.87f),
                (-4.82f,3.72f),(-4.80f,3.61f),(-4.56f,3.48f),(-4.52f,3.65f),
                (-4.46f,3.43f),(-4.13f,3.37f),(-4.06f,3.54f),(-3.89f,3.50f),
                (-3.66f,3.79f),(-3.63f,3.71f),(-3.57f,3.98f),(-3.19f,4.02f),
                (-3.07f,3.83f),(-2.89f,3.87f),(-2.82f,3.66f),(-2.79f,3.72f),
                (-2.57f,3.50f),(-2.53f,3.59f),(-2.47f,3.35f),(-2.11f,3.32f),
                (-1.88f,3.40f),(-1.80f,3.31f),(-1.64f,3.56f),(-1.56f,3.47f),
                (-1.50f,3.68f),(-1.12f,3.85f),(-.96f,3.79f),(-.88f,3.94f),
                (-.63f,3.82f),(-.57f,3.63f),(-.42f,3.68f),(-.28f,3.76f),(.24f,3.76f)};
            if(sign<0)
                for(int i=0;i<path.Length-2;i++)
                {
                    var p=path[i];
                    path[i]=(p.z,3.66f+(3.66f-p.x)*.83f+.09f*Mathf.Sin(3*p.z));
                }
            var seam=new Cut(root,sign,path);
            joint.rootTorn=seam.Build(lev.transform,true,resources,lev.transform,joint.panel.transform);
            joint.panelTorn=seam.Build(joint.panel.transform,false,resources,lev.transform,joint.panel.transform);
            joint.flapTorn=seam.Build(joint.elevon.transform,true,resources,joint.elevon.transform);
            joint.flapCollider=flap.GetComponent<MeshCollider>();
            joint.originalHull=joint.flapCollider.sharedMesh;
            var local=flap.transform.worldToLocalMatrix*joint.elevon.transform.localToWorldMatrix;
            joint.shortHull=new Mesh{name="X2 broken elevon hull",vertices=joint.flapTorn.vertices.Select(local.MultiplyPoint3x4).ToArray(),
                triangles=joint.flapTorn.triangles};
            resources.Add(joint.shortHull);
            Physics.BakeMesh(joint.shortHull.GetInstanceID(),true,joint.flapCollider.cookingOptions);

            var blade=tip.gameObject.AddComponent<X2Fracture>();
            blade.section=tip;
            blade.panel=Find(tip,"sweepwingtip");
            blade.panelWhole=blade.panel.sharedMesh;
            var hinge=new Cut(root,sign,new (float,float)[]{
                (-4.8f,5.33f),(-4.56f,5.31f),(-4.49f,5.17f),(-4.26f,5.19f),
                (-4.13f,5.38f),(-4.08f,5.28f),(-3.97f,5.53f),(-3.70f,5.41f),
                (-3.49f,5.25f),(-3.43f,5.32f),(-3.3f,5.16f),(-.5f,5.16f)});
            blade.panelTorn=hinge.Build(blade.panel.transform,false,resources,blade.panel.transform);

            // Tearing the pivot out takes part of the pocket with it. The
            // joint may fail before or after the blade, so bake both states.
            blade.socket=joint;
            var socketCut=new Cut(root,sign,new (float,float)[]{
                (-6f,6.14f),(-4.65f,6.14f),(-4.50f,5.62f),(-4.39f,5.67f),
                (-4.35f,5.42f),(-4.11f,5.34f),(-3.93f,5.52f),(-3.89f,5.38f),
                (-3.57f,5.47f),(-3.51f,5.41f),(-3.34f,5.66f),(-.4f,6.14f)});
            joint.openPanel=socketCut.Build(joint.panel.transform,true,resources,joint.panel.transform);
            joint.panel.sharedMesh=joint.panelTorn;
            try { joint.openDebris=socketCut.Build(joint.panel.transform,true,resources,joint.panel.transform); }
            finally { joint.panel.sharedMesh=joint.panelWhole; }
            joint.seals=skins[front].OfType<SkinnedMeshRenderer>().Single();
            joint.closedSeal=joint.seals.sharedMesh;
            joint.openSeal=Object.Instantiate(joint.closedSeal);
            resources.Add(joint.openSeal);
            var strips=joint.openSeal.vertices;
            var faces=joint.openSeal.triangles;
            var keep=new List<int>();
            for(int i=0;i<faces.Length;i+=3)
            {
                float z=(strips[faces[i]].z+strips[faces[i+1]].z+strips[faces[i+2]].z)/3f;
                if(z< -3.39f && z> -4.56f)continue;
                keep.Add(faces[i]);keep.Add(faces[i+1]);keep.Add(faces[i+2]);
            }
            joint.openSeal.triangles=keep.ToArray();

            // Leave a narrow strip on the fuselage when the whole root goes.
            var baseJoint=inner.gameObject.AddComponent<X2Fracture>();
            baseJoint.section=inner;
            baseJoint.paintSource=lev;
            var stub=new GameObject("X2 root fracture "+inner.name){layer=lev.gameObject.layer};
            stub.SetActive(false);
            stub.transform.SetParent(gearBay.transform,false);
            stub.transform.SetPositionAndRotation(root.position,root.rotation);
            var rootCut=new Cut(root,sign,new (float,float)[]{
                (-5.6f,1.7f),(-4.24f,1.9f),(-3.96f,2.32f),(-3.74f,2.27f),(-3.67f,2.58f),
                (-3.54f,2.43f),(-3.12f,2.46f),(-3.06f,2.31f),(-2.86f,2.37f),(-2.63f,2.22f),
                (-1.52f,2.23f),(-1.47f,2.45f),(-1.29f,2.36f),(-.72f,2.58f),(-.45f,2.45f),
                (-.27f,2.54f),(-.08f,2.24f),(.52f,2.27f),(.95f,2.44f),(1.13f,2.27f),(2.6f,1.71f),(4f,1.71f)});
            stub.AddComponent<MeshFilter>().sharedMesh=rootCut.Build(stub.transform,true,resources,lev.transform);
            baseJoint.stump=stub.AddComponent<MeshRenderer>();
            baseJoint.stump.sharedMaterial=lev.sharedMaterial;
            added.Add(baseJoint.stump);
        }

        struct Vertex
        {
            public Vector3 p,n,delta,dn;
            public Vector2 uv;
            public Vector4 tangent;
            public static Vertex Mix(Vertex a,Vertex b,float t)=>new Vertex{
                p=Vector3.LerpUnclamped(a.p,b.p,t),n=Vector3.LerpUnclamped(a.n,b.n,t),
                uv=Vector2.LerpUnclamped(a.uv,b.uv,t),tangent=Vector4.LerpUnclamped(a.tangent,b.tangent,t),
                delta=Vector3.LerpUnclamped(a.delta,b.delta,t),dn=Vector3.LerpUnclamped(a.dn,b.dn,t)};
        }

        // Clip only triangles close to the joint. Clipping along each change
        // of direction avoids stretching the texture over long source faces.
        sealed class Cut
        {
            readonly Transform root;
            readonly float sign;
            readonly (float z,float x)[] path;
            readonly Vertex[] a=new Vertex[10],b=new Vertex[10];
            readonly List<Vertex> verts=new List<Vertex>();
            readonly List<int> tris=new List<int>();
            bool inside;
            public Cut(Transform root,float sign,(float z,float x)[] path)
            {
                this.root=root;this.sign=sign;
                this.path=new (float z,float x)[path.Length+2];
                Array.Copy(path,0,this.path,1,path.Length);
                this.path[0]=(-30f,path[0].x);
                this.path[path.Length+1]=(30f,path[path.Length-1].x);
            }

            public Mesh Build(Transform dest,bool inboard,List<Object> assets,params Transform[] sources)
            {
                inside=inboard;
                verts.Clear();tris.Clear();
                foreach(var src in sources)
                {
                    var skin=src.GetComponent<SkinnedMeshRenderer>();
                    var mesh=skin?skin.sharedMesh:src.GetComponent<MeshFilter>().sharedMesh;
                    var points=mesh.vertices;var normals=mesh.normals;var uv=mesh.uv;var tangents=mesh.tangents;
                    var indices=mesh.triangles;
                    var delta=new Vector3[points.Length];var dn=new Vector3[points.Length];
                    if(skin)mesh.GetBlendShapeFrameVertices(0,0,delta,dn,null);
                    var srcVertices=new Vertex[points.Length];
                    // At registration these frames have the aircraft rotation.
                    var shift=root.InverseTransformPoint(src.position);
                    for(int i=0;i<points.Length;i++)
                        srcVertices[i]=new Vertex{p=points[i]+shift,n=normals[i],uv=uv[i],tangent=tangents[i],delta=delta[i],dn=dn[i]};
                    for(int i=0;i<indices.Length;i+=3)
                    {
                        var v=srcVertices[indices[i]];var w=srcVertices[indices[i+1]];var u=srcVertices[indices[i+2]];
                        // Drop both old planar end caps where the sections meet.
                        if(sources.Length==2 && OnSeam(v)&&OnSeam(w)&&OnSeam(u))continue;
                        Split(v,w,u);
                    }
                }
                var offset=root.InverseTransformPoint(dest.position);
                var output=new Mesh{name=dest.name+" | fracture",vertices=verts.Select(v=>v.p-offset).ToArray(),
                    normals=verts.Select(v=>v.n).ToArray(),tangents=verts.Select(v=>v.tangent).ToArray(),
                    uv=verts.Select(v=>v.uv).ToArray(),triangles=tris.ToArray()};
                if(dest.GetComponent<SkinnedMeshRenderer>())
                    output.AddBlendShapeFrame("LEVCON",100,verts.Select(v=>v.delta).ToArray(),verts.Select(v=>v.dn).ToArray(),null);
                output.RecalculateBounds();assets.Add(output);
                return output;
            }
            bool OnSeam(Vertex v)=>Mathf.Abs(sign*v.p.x-3.76f)<.0001f;

            void Split(Vertex v,Vertex w,Vertex u)
            {
                float x0=sign*v.p.x,x1=sign*w.p.x,x2=sign*u.p.x;
                float bottom=Mathf.Min(v.p.z,Mathf.Min(w.p.z,u.p.z));
                float top=Mathf.Max(v.p.z,Mathf.Max(w.p.z,u.p.z));
                // Keep the source triangulation away from the cut, including
                // long faces whose span overlaps a tear elsewhere on the wing.
                int first=1;
                while(first<path.Length-1 && bottom>=path[first].z)first++;
                int last=first;
                float lo=path[first-1].x,hi=lo;
                for(;;last++)
                {
                    lo=Mathf.Min(lo,path[last].x);
                    hi=Mathf.Max(hi,path[last].x);
                    if(last==path.Length-1 || top<=path[last].z)break;
                }
                lo-=.05f;hi+=.05f;
                if((x0<lo&&x1<lo&&x2<lo)||(x0>hi&&x1>hi&&x2>hi))
                {
                    if((x0<lo)==inside){a[0]=v;a[1]=w;a[2]=u;Emit(3);}
                    return;
                }
                for(int j=first;j<=last;j++)
                {
                    var s=path[j-1];var t=path[j];
                    a[0]=v;a[1]=w;a[2]=u;
                    int count=Clip(a,b,3,0,1,-s.z);
                    count=Clip(b,a,count,0,-1,t.z);
                    if(count<3)continue;
                    float side=inside?1:-1;
                    float lip=v.p.y+w.p.y+u.p.y<0?.048f:.012f;
                    float start=s.x-side*(s.z>=-.28f?0:lip);
                    float end=t.x-side*(t.z>=-.28f?0:lip);
                    float slope=(end-start)/(t.z-s.z);
                    count=Clip(a,b,count,-side*sign,side*slope,side*(start-slope*s.z));
                    if(count<3)continue;
                    Array.Copy(b,a,count);
                    Emit(count);
                }
            }

            static int Clip(Vertex[] input,Vertex[] output,int count,float x,float z,float c)
            {
                if(count<3)return 0;
                int n=0;
                var p=input[count-1];
                float d=x*p.p.x+z*p.p.z+c;
                for(int i=0;i<count;i++)
                {
                    var q=input[i];
                    float e=x*q.p.x+z*q.p.z+c;
                    if((d<0)!=(e<0))output[n++]=Vertex.Mix(p,q,d/(d-e));
                    if(e>=0)output[n++]=q;
                    p=q;d=e;
                }
                return n;
            }

            void Emit(int count)
            {
                int start=verts.Count;
                for(int i=0;i<count;i++)verts.Add(a[i]);
                for(int i=2;i<count;i++)
                {
                    if(Vector3.Cross(a[i-1].p-a[0].p,a[i].p-a[0].p).sqrMagnitude<1e-16f)continue;
                    tris.Add(start);tris.Add(start+i-1);tris.Add(start+i);
                }
            }
        }
    }
}

