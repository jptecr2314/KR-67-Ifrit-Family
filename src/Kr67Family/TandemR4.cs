using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace JpT.NuclearOption.Kr67Family
{
    // The resource has only displacement records and the new bow and seals.
    // Preserve the installed renderer, its damage slots, layer, collider owners and LOD entries.
    internal static class TandemR4
    {
        internal static void Install(Aircraft plane, List<Object> owned, bool delta, bool stock=false)
        {
            var root = plane.transform;
            var filters = root.GetComponentsInChildren<MeshFilter>(true)
                .GroupBy(x => x.name).ToDictionary(x => x.Key,x => x.First());
            filters["Multirole1"] = plane.GetComponent<MeshFilter>();
            using var r = new BinaryReader(IfritRecipe.Resource("Kr67B/tandem-r4.bin"));
            if (r.ReadInt32()!=0x34305254 || r.ReadInt32()!=28) throw new InvalidDataException("Tandem finish");
            for(int j=0;j<28;j++)
            {
                var key=System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));
                int count=r.ReadInt32(), edits=r.ReadInt32();
                bool alt=key.StartsWith("delta/");
                if(alt)key=key.Substring(6);
                if((key.StartsWith("wingRoot_") || key.StartsWith("gearbay_") || key.StartsWith("intake_")) && alt!=delta)
                {
                    r.BaseStream.Seek(edits*14,SeekOrigin.Current);
                    continue;
                }
                var filter=filters[key];
                var src=filter.sharedMesh;
                if(src.vertexCount!=count || edits>count || src.blendShapeCount!=0)
                    throw new InvalidDataException("Tandem part changed: "+key+" "+src.vertexCount+" vs "+count);
                var mesh=Clone(src,owned);
                var toPart=filter.transform.worldToLocalMatrix*root.localToWorldMatrix;
                var toPlane=toPart.inverse;
                var v=mesh.vertices;
                var original=(Vector3[])v.Clone();
                for(int k=0;k<edits;k++)
                {
                    var id=r.ReadUInt16();
                    v[id]+=toPart.MultiplyVector(Read(r));
                }
                var n=mesh.normals;
                var tri=mesh.triangles;
                var oldArea=new Vector3[count]; var newArea=new Vector3[count];
                void Areas(Vector3[] vs,Vector3[] sums)
                {
                    for(int i=0;i<tri.Length;i+=3){
                        int a=tri[i],b=tri[i+1],c=tri[i+2];
                        var cross=Vector3.Cross(vs[b]-vs[a],vs[c]-vs[a]);
                        sums[a]+=cross;sums[b]+=cross;sums[c]+=cross;
                    }
                }
                Areas(original,oldArea);Areas(v,newArea);
                for(int i=0;i<count;i++)
                    if(oldArea[i].sqrMagnitude>1e-10f && newArea[i].sqrMagnitude>1e-10f)
                        n[i]=Quaternion.FromToRotation(oldArea[i],newArea[i])*n[i];
                if(key=="cockpit" || key=="fuselage_F")
                    Coat(mesh,toPlane,v,n);
                mesh.vertices=v;
                mesh.normals=n;
                if(key=="cockpit" || key=="fuselage_F")
                    Cover(mesh,toPlane,v,n,key=="fuselage_F",stock);
                mesh.RecalculateTangents();mesh.RecalculateBounds();
                filter.sharedMesh=mesh;
            }
            var bow=filters["Canopy | centre bow"];
            var slots=bow.GetComponent<Renderer>().sharedMaterials;
            var rail=new Material(slots[0]){name="Tandem bow | satin"};
            owned.Add(rail);
            if(rail.HasProperty("_BaseColor"))rail.SetColor("_BaseColor",new Color(.195f,.222f,.247f));
            if(rail.HasProperty("_Smoothness"))rail.SetFloat("_Smoothness",.39f);
            var trim=new Mesh{name="KR-67 | inclined bow"};
            owned.Add(trim);bow.sharedMesh=trim;
            AddStrip(bow,rail);AddStrip(bow,slots[1]);
            AddStrip(filters["canopyFrame_F"],slots[1]);
            void AddStrip(MeshFilter mf,Material finish)
            {
                var m=mf.sharedMesh;
                var local=mf.transform.worldToLocalMatrix*root.localToWorldMatrix;
                var normal=local.inverse.transpose;
                var vs=m.vertices.ToList();var ns=m.normals.ToList();var uv=m.uv.ToList();
                int offset=vs.Count,size=r.ReadInt32(),length=r.ReadInt32();
                for(int i=0;i<size;i++)vs.Add(local.MultiplyPoint3x4(Read(r)));
                for(int i=0;i<size;i++){ns.Add(normal.MultiplyVector(Read(r)).normalized);uv.Add(Vector2.zero);}
                int[] ix=new int[length];for(int i=0;i<length;i++)ix[i]=r.ReadInt32()+offset;
                var renderer=mf.GetComponent<MeshRenderer>();
                var materials=offset==0?new List<Material>():renderer.sharedMaterials.ToList();
                m.SetVertices(vs);m.SetNormals(ns);m.SetUVs(0,uv);
                int slot=materials.Count;
                materials.Add(finish);m.subMeshCount=slot+1;m.SetTriangles(ix,slot,true);
                renderer.sharedMaterials=materials.ToArray();
            }
            if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("Tandem trailing data");
            var frame=filters["canopyFrame_R"];
            Kr67BVisual.FitCanopyCollider(frame.GetComponent<Canopy>(),new Renderer[]{frame.GetComponent<MeshRenderer>(),filters["canopy_R"].GetComponent<MeshRenderer>(),bow.GetComponent<MeshRenderer>()});
            root.GetComponentInChildren<LODGroup>(true).RecalculateBounds();
        }

        private static Vector3 Read(BinaryReader r)=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        private static byte[] Bytes(GraphicsBuffer buffer)
        {
            using(buffer)
            {
                var req=AsyncGPUReadback.Request(buffer);
                req.WaitForCompletion();
                if(req.hasError)throw new InvalidDataException("Tandem readback");
                return req.GetData<byte>().ToArray();
            }
        }

        static Mesh Clone(Mesh src,List<Object> owned)
        {
            var m=src.isReadable?Object.Instantiate(src):new Mesh();
            owned.Add(m);m.name=src.name+" | R4";
            if(src.isReadable)return m;
            const MeshUpdateFlags flags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontNotifyMeshUsers;
            m.SetVertexBufferParams(src.vertexCount,src.GetVertexAttributes());
            for(int j=0;j<src.vertexBufferCount;j++){
                var bytes=Bytes(src.GetVertexBuffer(j));
                m.SetVertexBufferData(bytes,0,0,src.vertexCount*src.GetVertexBufferStride(j),j,flags);
            }
            var faces=Bytes(src.GetIndexBuffer());
            m.SetIndexBufferParams(faces.Length/(src.indexFormat==IndexFormat.UInt32?4:2),src.indexFormat);
            m.SetIndexBufferData(faces,0,0,faces.Length,flags);
            m.subMeshCount=src.subMeshCount;
            for(int j=0;j<src.subMeshCount;j++)m.SetSubMesh(j,src.GetSubMesh(j),flags);
            return m;
        }
        // Embed the shoulder outline in the two existing skins. No duplicate face, decal
        // renderer, separate damage slot or new hitbox. Keep UV and normal interpolation.
        static void Cover(Mesh mesh, Matrix4x4 toPlane, Vector3[] v, Vector3[] n, bool fuselage, bool stock)
        {
            var uv=mesh.uv;
            var local=new Vector3[v.Length];
            var width=new Vector2[v.Length];
            foreach(int j in mesh.GetTriangles(0).Distinct())
            {
                var p=local[j]=toPlane.MultiplyPoint3x4(v[j]);
                float x=Mathf.Abs(p.x), y=p.z, h=p.y+.215f*y, d=y-3.83f;
                width[j]=new Vector2(d,.76f*(h-1.474f)-.708f*(x-.72f-.044f*d));
                if(!stock || y<2.87f || y>4.72f || x<.45f || x>.95f || h<1.18f || h>1.61f)continue;
                // Keep the grey donor's compressed intake chart off the tandem fairing.
                var t=uv[j];
                bool right=p.x>0;
                if(fuselage && (right? t.x>.74f && t.x<.812f && t.y>.71f && t.y<.747f:
                                         t.x>.082f && t.x<.151f && t.y>.038f && t.y<.075f))
                {
                    float u=.165f+(x-.705f)*.038f+(y-3.53f)*.004f;
                    uv[j]=new Vector2(right?u:.232f-u,.028f+(y-3.55f)*.013f-(x-.705f)*.028f);
                }
                if(!fuselage && h>1.34f && h<1.55f && t.y<.042f)
                    uv[j]=Vector2.Lerp(t,new Vector2(right?.165f:.067f,.03f),.52f*Fade(.036f,.005f,t.y));
            }
            var vs=v.ToList();var ns=n.ToList();var tex=uv.ToList();
            var src=mesh.GetTriangles(0);
            var ix=new List<int>(src.Length+1500);
            var axes=new[]{Vector2.up,Vector2.down,Vector2.right,Vector2.left,
                new Vector2(1,1),new Vector2(1,-1),new Vector2(-1,1),new Vector2(-1,-1)};
            for(int i=0;i<src.Length;i+=3)
            {
                int a=src[i],b=src[i+1],c=src[i+2];
                var pos=(local[a]+local[b]+local[c])/3f;
                float side=Mathf.Sign(pos.x);
                var face=Vector3.Cross(local[b]-local[a],local[c]-local[a]).normalized;
                if(pos.z<2.8f || pos.z>4.95f || Mathf.Abs(pos.x)<.44f || Mathf.Abs(pos.x)>1.05f ||
                   face.x*side+face.y<.33f || axes.Any(axis=>Mathf.Min(Vector2.Dot(axis,width[a]),Mathf.Min(Vector2.Dot(axis,width[b]),Vector2.Dot(axis,width[c])))>Limit(axis)))
                {ix.Add(a);ix.Add(b);ix.Add(c);continue;}
                float Limit(Vector2 axis)=>axis.x==0?.111f:axis.y==0?.571f:.61f;
                var polygon=new List<int>{a,b,c};
                for(int layer=0;layer<2 && polygon.Count!=0;layer++)
                {
                    foreach(var axis in axes)
                    {
                        if(polygon.Count==0)break;
                        var inside=new List<int>(); var outside=new List<int>();
                        int prev=polygon.Last();
                        float Distance(int j)
                        {
                            var p=toPlane.MultiplyPoint3x4(vs[j]);float d=p.z-3.83f;
                            return d*axis.x+axis.y*(.76f*(p.y+.215f*p.z-1.474f)-.708f*(side*p.x-.72f-.044f*d))-Limit(axis)+layer*.007f*axis.magnitude;
                        }
                        float prevD=Distance(prev);
                        foreach(var cur in polygon){
                            float curD=Distance(cur);
                            if((prevD>0)!=(curD>0)){
                                var weight=prevD/(prevD-curD);
                                inside.Add(vs.Count);outside.Add(vs.Count);
                                vs.Add(Vector3.Lerp(vs[prev],vs[cur],weight));
                                ns.Add(Vector3.Lerp(ns[prev],ns[cur],weight).normalized);
                                tex.Add(Vector2.Lerp(tex[prev],tex[cur],weight));
                            }
                            (curD>0?outside:inside).Add(cur); prev=cur;prevD=curD;
                        }
                        Emit(outside,layer==1);polygon=inside;
                    }
                }
                Emit(polygon,false);
                void Emit(List<int> points,bool groove)
                {
                    if(points.Count<3)return;
                    if(groove){
                        var tilt=toPlane.transpose.MultiplyVector(new Vector3(.19f*side,-.32f,-.05f));
                        for(int k=0;k<points.Count;k++){
                            int j=points[k];points[k]=vs.Count;vs.Add(vs[j]);ns.Add((ns[j]+tilt).normalized);tex.Add(tex[j]);
                        }
                    }
                    for(int j=2;j<points.Count;j++){
                        int x=points[0],y=points[j-1],z=points[j];
                        if(Vector3.Cross(vs[y]-vs[x],vs[z]-vs[x]).sqrMagnitude>1e-18f){ix.Add(x);ix.Add(y);ix.Add(z);}
                    }
                }
            }
            mesh.SetVertices(vs); mesh.SetNormals(ns); mesh.SetUVs(0,tex); mesh.SetTriangles(ix,0);
        }
        static float Fade(float a,float b,float v)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));
        static void Coat(Mesh mesh,Matrix4x4 m,Vector3[] v,Vector3[] normals)
        {
            var toPlane=m.inverse.transpose;
            var toPart=m.transpose;
            foreach(int i in mesh.GetTriangles(0).Distinct()){
                var p=m.MultiplyPoint3x4(v[i]);
                float x=Mathf.Abs(p.x), y=p.z, h=p.y+.215f*y;
                if(x<.30f || x>1.21f || y<2.2f || y>5.16f || h<1.04f)continue;
                var n=toPlane.MultiplyVector(normals[i]).normalized;
                float sign=Mathf.Sign(n.x*p.x);
                if(Mathf.Abs(n.x)<.30f)continue;
                float t=Fade(2.81f,4.19f,y), ht=Fade(1.16f,1.60f,h);
                float w=Fade(.34f,.52f,x)*Fade(1.20f,.93f,x)*Fade(2.35f,3.04f,y)*Fade(5.15f,4.36f,y)*Fade(1.055f,1.26f,h)*Fade(1.76f,1.555f,h);
                var coat=new Vector3(Mathf.Sign(p.x)*(.62f+.135f*ht+.066f*t),.776f-.121f*ht-.075f*t,-.016f+.198f*t).normalized;
                n=Vector3.Lerp(n,coat*sign,w*.96f).normalized;
                float q=y-4.093f, dh=h-(1.630f+(q>0?.104f:.238f)*q*q);
                float s=Fade(3.315f,3.58f,y)*Fade(4.68f,4.25f,y)*Fade(-.101f,-.035f,dh)*Fade(.33f,.178f,dh)*Fade(.32f,.404f,x);
                var rim=new Vector3(Mathf.Sign(p.x)*.841f,.539f,.022f+.096f*t).normalized;
                normals[i]=toPart.MultiplyVector(Vector3.Lerp(n,rim*sign,s)).normalized;
            }
        }
    }
}

