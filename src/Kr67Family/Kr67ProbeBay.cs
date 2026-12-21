using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Japensou.NuclearOption.Kr67Family
{
    // Cockpit-local coordinates shared by the native, tandem and unmanned noses.
    // Clip only the exterior skin, retaining its exact paint, normals and tangents.
    internal sealed class Kr67ProbeBay
    {
        internal static readonly Vector3 Root = new Vector3(-.501f,-.166f,.8194f);
        private static readonly Vector3 Axis = new Vector3(.112f,0,1).normalized;
        private static readonly Vector3 Up = Vector3.Cross(new Vector3(-.94f,.34f,.105f),Axis).normalized;
        internal static readonly Vector3 Normal = Vector3.Cross(Axis,Up);
        private static readonly Vector3 Pivot = Root - Up*.134f + Normal*.004f;
        private static readonly Vector2[] Rim = {
            new Vector2(-.143f,-.086f),new Vector2(-.095f,-.134f),new Vector2(.421f,-.134f),
            new Vector2(.516f,-.056f),new Vector2(.516f,.061f),new Vector2(.44f,.134f),
            new Vector2(-.09f,.134f),new Vector2(-.143f,.08f)
        };

        private MeshFilter hull;
        private Mesh original, cut, lid, back, tub, seam;
        private GameObject door, well, seal;
        private Transform tube;
        private Renderer paint, panel;
        private bool opened;

        private static Vector2 UV(Vector3 p) =>
            new Vector2(Vector3.Dot(p-Root,Axis),Vector3.Dot(p-Root,Up));

        private struct Vertex
        {
            public Vector3 p,n;
            public Vector4 tangent;
            public Vector2 uv;
            public Color32 color;
            public static Vertex Mix(Vertex a,Vertex b,float t) => new Vertex {
                p=Vector3.Lerp(a.p,b.p,t), n=Vector3.Lerp(a.n,b.n,t).normalized,
                tangent=Vector4.Lerp(a.tangent,b.tangent,t), uv=Vector2.Lerp(a.uv,b.uv,t),
                color=Color32.Lerp(a.color,b.color,t)
            };
        }

        private static float Side(int i,Vector3 p)
        {
            if(i==Rim.Length)return Vector3.Dot(p-Root,Normal)+.174f;
            if(i==Rim.Length+1)return .009f-Vector3.Dot(p-Root,Normal);
            var d=Rim[(i+1)%Rim.Length]-Rim[i];
            var q=UV(p)-Rim[i];
            return d.x*q.y-d.y*q.x;
        }

        private static Vector3 Inset(Vector3 p)
        {
            var d=UV(p);
            return p-Axis*((d.x-.186f)*.009f)-Up*(d.y*.022f);
        }

        private void Slice(List<Vector3> edge)
        {
            var xyz=cut.vertices; var normals=cut.normals; var tangents=cut.tangents;
            var tex=cut.uv; var colors=cut.colors32;
            bool colored=colors.Length==xyz.Length;
            var all=new List<Vertex>(xyz.Length+256);
            for(int i=0;i<xyz.Length;i++) all.Add(new Vertex{p=xyz[i],n=normals[i],uv=tex[i],
                tangent=tangents[i],color=colored?colors[i]:default});
            var groups=new List<int>[cut.subMeshCount];
            var flap=new List<Vertex>();
            var indices=new List<int>();
            var inside=new List<Vertex>(12);var outside=new List<Vertex>(12);var next=new List<Vertex>(12);
            void Emit(List<Vertex> polygon,List<Vertex> buffer,List<int> output)
            {
                if(polygon.Count<3)return;
                int start=buffer.Count;
                buffer.AddRange(polygon);
                for(int j=2;j<polygon.Count;j++){
                    output.Add(start);output.Add(start+j-1);output.Add(start+j);
                }
            }
            float area=0;
            // The internal frame crosses the folded tip. Trim the non-skin
            // slots against a bounded volume, never through to the far cheek.
            for(int part=0;part<groups.Length;part++){
                var tris=cut.GetTriangles(part);
                var keep=groups[part]=new List<int>(tris.Length+256);
                for(int i=0;i<tris.Length;i+=3){
                    var a=all[tris[i]];var b=all[tris[i+1]];var c=all[tris[i+2]];
                    void Keep(){keep.Add(tris[i]);keep.Add(tris[i+1]);keep.Add(tris[i+2]);}
                    if(Mathf.Min(a.p.x,Mathf.Min(b.p.x,c.p.x))>-.3f ||
                       Mathf.Max(a.p.z,Mathf.Max(b.p.z,c.p.z))<.64f ||
                       Mathf.Min(a.p.z,Mathf.Min(b.p.z,c.p.z))>1.39f){Keep();continue;}
                    int mark=all.Count, index=keep.Count;
                    inside.Clear();inside.Add(a);inside.Add(b);inside.Add(c);
                    for(int j=0;j<Rim.Length+(part==0?0:2) && inside.Count>=3;j++){
                        outside.Clear();next.Clear();
                        var last=inside[inside.Count-1];float prev=Side(j,last.p);
                        foreach(var v in inside){
                            float d=Side(j,v.p);
                            if((prev<0)!=(d<0)){
                                var hit=Vertex.Mix(last,v,prev/(prev-d));
                                next.Add(hit);outside.Add(hit);
                            }
                            (d<0?outside:next).Add(v);
                            last=v;prev=d;
                        }
                        Emit(outside,all,keep);
                        var swap=inside;inside=next;next=swap;
                    }
                    if(inside.Count<3 || (part==0 && inside.Exists(v=>Mathf.Abs(Vector3.Dot(v.p-Root,Normal))>.024f))){
                        all.RemoveRange(mark,all.Count-mark);keep.RemoveRange(index,keep.Count-index);Keep();continue;
                    }
                    if(part!=0)continue;
                    // Only use the outward winding to form the continuous jamb.
                    if(Vector3.Dot(Vector3.Cross(b.p-a.p,c.p-a.p),Normal)>0){
                        for(int j=0;j<inside.Count;j++){
                            var p=inside[j].p;var q=inside[(j+1)%inside.Count].p;
                            area+=Vector3.Dot(Vector3.Cross(p-Root,q-Root),Normal)*.5f;
                            if((q-p).sqrMagnitude<1e-11f)continue;
                            for(int k=0;k<Rim.Length;k++)
                                if(Mathf.Abs(Side(k,p))+Mathf.Abs(Side(k,q))<.000002f){
                                    edge.Add(p);edge.Add(q);break;
                                }
                        }
                        Emit(inside,flap,indices);
                    }
                }
            }
            float expected=0,length=0,perimeter=0;
            for(int i=0;i<Rim.Length;i++){
                var nextPoint=Rim[(i+1)%Rim.Length];
                expected+=(Rim[i].x*nextPoint.y-nextPoint.x*Rim[i].y)*.5f;
                perimeter+=Vector2.Distance(Rim[i],nextPoint);
            }
            for(int i=0;i<edge.Count;i+=2)length+=Vector2.Distance(UV(edge[i]),UV(edge[i+1]));
            if(Mathf.Abs(area-expected)>.0001f || Mathf.Abs(length-perimeter)>.001f)
                throw new InvalidOperationException("Unmatched port skin area "+area+" rim "+length);
            void Write(Mesh mesh,List<Vertex> data,List<int> faces,bool moving){
                mesh.SetVertices(data.ConvertAll(v=>moving?Inset(v.p):v.p));
                mesh.SetNormals(data.ConvertAll(v=>v.n));mesh.SetTangents(data.ConvertAll(v=>v.tangent));
                mesh.SetUVs(0,data.ConvertAll(v=>v.uv));
                if(colored)mesh.SetColors(data.ConvertAll(v=>v.color));
                mesh.SetTriangles(faces,0,true);
            }
            lid=new Mesh{name="Ifrit port hatch"};
            Write(lid,flap,indices,true);Write(cut,all,groups[0],false);
            for(int i=1;i<groups.Length;i++)cut.SetTriangles(groups[i],i,false);
        }

        private static Mesh Liner(List<Vector3> edge,bool moving)
        {
            var points=new List<Vector3>();var uvs=new List<Vector2>();
            var groups=new[]{new List<int>(),new List<int>(),new List<int>(),new List<int>()};
            var center=Root+Axis*.18f;
            Vector2 Flat(Vector3 p){
                var d=UV(p);
                return new Vector2(((moving?372:610)+(d.x-.18f)*860)/2048f,
                    1-((moving?950:1688)-d.y*920)/2048f);
            }
            void Face(int group,Vector3 a,Vector3 b,Vector3 c){
                var g=groups[group];
                g.Add(points.Count);g.Add(points.Count+1);g.Add(points.Count+2);
                points.Add(a);points.Add(b);points.Add(c);
                uvs.Add(Flat(a));uvs.Add(Flat(b));uvs.Add(Flat(c));
            }
            void Strip(int m,Vector3 a,Vector3 b,Vector3 c,Vector3 d){
                float l=48f,r=l+Vector3.Distance(a,b)*1160;
                float top=m==1&&!moving?11:434,bottom=m==1&&!moving?114:474;
                Vector2 Atlas(float x,float y)=>new Vector2(x/2048f,1-y/2048f);
                int i=points.Count;
                groups[m].AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
                points.Add(a);points.Add(b);points.Add(c);points.Add(d);
                uvs.Add(Atlas(l,top));uvs.Add(Atlas(r,top));uvs.Add(Atlas(r,bottom));uvs.Add(Atlas(l,bottom));
            }
            for(int i=0;i<edge.Count;i+=2){
                var a=edge[i];var b=edge[i+1];
                if(moving){
                    a=Inset(a);b=Inset(b);
                    var c=a-Normal*.014f;var d=b-Normal*.014f;
                    Strip(1,b,a,c,d); Face(2,center-Normal*.017f,d,c);
                }else{
                    var c=a-Normal*.013f;var d=b-Normal*.013f;
                    var e=Inset(c)-Normal*.005f;var f=Inset(d)-Normal*.005f;
                    var h=e-Normal*.146f;var j=f-Normal*.146f;
                    Strip(1,a,b,d,c);Strip(0,c,d,f,e);Strip(1,e,f,j,h);
                    Face(2,center-Normal*.164f,h,j);
                }
            }
            var mesh=new Mesh{name=moving?"Hatch inner skin":"Ifrit probe recess",subMeshCount=4};
            mesh.SetVertices(points);mesh.SetUVs(0,uvs);
            for(int i=0;i<4;i++)mesh.SetTriangles(groups[i],i,false);
            mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
            return mesh;
        }

        // Keep the original renderer and any dynamic livery when stowed.
        // A narrow gasket traces the actual clipped rim, with no second skin.
        private static Mesh Gasket(List<Vector3> edge)
        {
            var p=new List<Vector3>();var indices=new List<int>();
            for(int i=0;i<edge.Count;i+=2){
                var a=edge[i];var b=edge[i+1];
                int k=p.Count;
                p.Add(a+Normal*.00065f);p.Add(b+Normal*.00065f);
                p.Add(Inset(b)+Normal*.00065f);p.Add(Inset(a)+Normal*.00065f);
                indices.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
            }
            var mesh=new Mesh{name="Ifrit port hatch seal"};
            mesh.SetVertices(p);mesh.SetTriangles(indices,0,true);mesh.RecalculateNormals();
            return mesh;
        }

        internal void Fit(Component receiver,Type provider)
        {
            hull=receiver.GetComponent<MeshFilter>();paint=hull.GetComponent<MeshRenderer>();
            original=hull.sharedMesh;
            cut=(Mesh)AccessTools.Method(provider,"Read").Invoke(null,new object[]{original});
            if(!cut || cut==original){cut=null;throw new InvalidOperationException("No private cockpit copy");}
            var edge=new List<Vector3>();Slice(edge);
            tub=Liner(edge,false);back=Liner(edge,true);
            Type Api(string name)=>provider.Assembly.GetType(provider.Namespace+"."+name,true);
            Material[] Finish(string name)=>(Material[])AccessTools.Field(Api("BuddyFinish"),name).GetValue(null);
            GameObject Part(Transform parent,Mesh mesh,Material[] mats){
                var go=new GameObject(mesh.name){layer=hull.gameObject.layer};
                go.transform.SetParent(parent,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials=mats;
                return go;
            }
            well=Part(hull.transform,tub,Finish("Walls"));
            door=Part(hull.transform,lid,new[]{paint.sharedMaterial});
            panel=door.GetComponent<MeshRenderer>();
            Part(door.transform,back,Finish("Cover"));
            AccessTools.Method(Api("BuddyVisual"),"Hinges").Invoke(null,new object[]{door.transform,Pivot,Axis});
            seam=Gasket(edge);
            var rubber=(Material)AccessTools.Method(Api("BuddyFinish"),"Get").Invoke(null,new object[]{"Seal"});
            seal=Part(hull.transform,seam,new[]{rubber});
            well.SetActive(false);door.SetActive(false);
        }

        internal void Open(float amount)
        {
            if(!door || !hull)return;
            if(opened!=(amount>0)){
                opened=amount>0;
                if(hull.sharedMesh==(opened?original:cut))hull.sharedMesh=opened?cut:original;
                if(opened){
                    panel.sharedMaterial=paint.sharedMaterial;
                    var props=new MaterialPropertyBlock();
                    paint.GetPropertyBlock(props);panel.SetPropertyBlock(props);
                    paint.GetPropertyBlock(props,0);if(!props.isEmpty)panel.SetPropertyBlock(props,0);
                }
                door.SetActive(opened);well.SetActive(opened);seal.SetActive(!opened);
            }
            if(!opened)return;
            var q=Quaternion.AngleAxis(104f*amount,Axis);
            door.transform.localPosition=Pivot-q*Pivot;
            door.transform.localRotation=q;
        }

        internal void Swing(Component receiver,float travel)
        {
            if(!tube)tube=(Transform)AccessTools.Field(receiver.GetType(),"tube").GetValue(receiver);
            var swing=Mathf.SmoothStep(0,1,(travel-.21f)/.21f);
            // The swivel is wider than the barrel. Nest it below the door liner.
            tube.localPosition=Root+Normal*Mathf.Lerp(-.104f,.031f,swing);
            tube.localRotation=Quaternion.Slerp(Quaternion.Euler(0,6.4f,0),Quaternion.Euler(-14,-23,0),swing);
        }

        internal void Release()
        {
            if(hull && hull.sharedMesh==cut)hull.sharedMesh=original;
            if(door)Object.Destroy(door);
            if(well)Object.Destroy(well);
            if(seal)Object.Destroy(seal);
            foreach(var mesh in new[]{cut,lid,back,tub,seam})if(mesh)Object.Destroy(mesh);
        }
    }
}
