using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;
using Piece = Japensou.NuclearOption.Kr67Family.Kr67X2.Piece;

namespace Japensou.NuclearOption.Kr67Family
{
    // The game assigns damage IDs in Awake order. Keep the donor hierarchy
    // intact through registration and change only the native attachment.
    public sealed class Kr67WingDamage : MonoBehaviour
    {
        [SerializeField] bool alignX2Joint;
        [SerializeField] AeroPart support;
        [SerializeField] Renderer[] skins;
        [SerializeField] byte[] slots;
        internal void BindRoot(DamageMaterial damage)
        {
            skins=damage.renderers.ToArray();
            slots=damage.indices;
        }
        static readonly AccessTools.FieldRef<AeroPart,PartJoint[]> Links =
            AccessTools.FieldRefAccess<AeroPart,PartJoint[]>("joints");

        internal static void Install(Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(AeroPart),"CreateJoints"),
                postfix:new HarmonyMethod(typeof(Kr67WingDamage),nameof(AlignJoints)));
            h.Patch(AccessTools.Method(typeof(UnitPart),"CreateAttachInfo"),
                prefix:new HarmonyMethod(typeof(Kr67WingDamage),nameof(Resolve)));
            h.Patch(AccessTools.Method(typeof(AeroPart),nameof(AeroPart.Repair)),
                postfix:new HarmonyMethod(typeof(Kr67WingDamage),nameof(RestoreSkin)));
        }

        // Match both ends to the authored X2 seam after the game creates the
        // physical joint. Repeat on a physics rebuild, leaving break limits intact.
        static void AlignJoints(AeroPart __instance)
        {
            if(!__instance.TryGetComponent<Kr67WingDamage>(out var link) || !link.alignX2Joint ||
                !__instance.rb || __instance.rb.transform!=__instance.transform) return;
            foreach(var entry in __instance.Joints)
            {
                if(entry==null || !entry.joint || !entry.anchor || !entry.joint.connectedBody) continue;
                var world=entry.anchor.position;
                var joint=entry.joint;
                joint.autoConfigureConnectedAnchor=false;
                joint.anchor=joint.transform.InverseTransformPoint(world);
                joint.connectedAnchor=joint.connectedBody.transform.InverseTransformPoint(world);
            }
        }

        static void Resolve(UnitPart __instance,ref UnitPart __0)
        {
            if(__instance.TryGetComponent<Kr67WingDamage>(out var link) && link.support)
                __0=link.support;
        }

        // UnitPart.Repair restores HP, but the previous _HitPoints value
        // remains on material instances created by ApplyDamage.
        static void RestoreSkin(AeroPart __instance)
        {
            if(!__instance.TryGetComponent<Kr67WingDamage>(out var link))return;
            if(__instance.TryGetComponent<X2Fracture>(out var tear))tear.Restore();
            for(int i=0;i<link.skins.Length;i++)
            {
                var skin=link.skins[i];
                if(!skin) continue;
                int slot=link.slots!=null && i<link.slots.Length ? link.slots[i] : 0;
                var shared=skin.sharedMaterials;
                if(slot>=shared.Length || !shared[slot] || !shared[slot].HasProperty("_HitPoints") ||
                    shared[slot].GetFloat("_HitPoints")==__instance.hitPoints) continue;
                skin.materials[slot].SetFloat("_HitPoints",__instance.hitPoints);
            }
        }
        void Start()
        {
            // A full physics spawn already separated the rigidbodies. A
            // simplified spawn may still use the prefab transform hierarchy.
            if(support && transform.parent && transform.parent.GetComponent<AeroPart>() &&
                !GetComponent<Rigidbody>()) transform.SetParent(support.transform,true);
        }

        internal static List<Piece> Partition(List<Piece> source)
        {
            const float cut=3.76f;
            var result=new List<Piece>();
            foreach(var p in source)
            {
                // The last pair of sliding lips in the root export is already
                // outside the seam. It leaves with the outboard pocket.
                if(p.mode=="seal" && p.owner.StartsWith("wing1_",StringComparison.Ordinal)
                    && p.vertices.All(v=>Mathf.Abs(v.x)>=cut))
                    p.owner="wing2_"+p.owner.Substring(6);
                if(p.mode!="spar"){result.Add(p);continue;}
                var side=p.owner.Substring(p.owner.Length-1);
                float lo=p.vertices.Min(v=>Mathf.Abs(v.x)),hi=p.vertices.Max(v=>Mathf.Abs(v.x));
                if(lo<cut && hi>cut)
                {
                    result.Add(p.Half("wing1_"+side,cut,false));
                    result.Add(p.Half("wing2_"+side,cut,true));
                }
                else
                {
                    p.owner=(lo>=cut?"wing2_":"wing1_")+side;
                    result.Add(p);
                }
            }
            return result;
        }

        internal static void Configure(Transform root,bool x2,Dictionary<string,AeroPart> parts,
            Dictionary<AeroPart,List<Renderer>> skins,List<Renderer> added,List<Object> resources)
        {
            foreach(var pair in skins)
            {
                var part=pair.Key;
                // Nearby Detach calls SpawnFragments even on intact airfoils.
                // Keep the native Ifrit rule: the skin travels with the debris.
                part.gameObject.AddComponent<Kr67WingDamage>().skins=pair.Value.ToArray();
            }
            foreach(string side in new[]{"R","L"})
            {
                float sign=side=="R"?1:-1;
                var inner=parts["wing1_"+side];
                var outer=parts["wing2_"+side];
                var tip=parts["wingtip_"+side];
                var front=parts["wing2_F"+side];
                var canard=parts["wing1_F"+side];
                var ail=parts["aileron_"+side];
                // Consolidate stock cross-braces which would otherwise keep
                // a detached surface suspended from a physically remote panel.
                void Mount(AeroPart part,AeroPart parent,float x,float z)
                {
                    var original=Links(part);
                    if(x2) part.GetComponent<Kr67WingDamage>().alignX2Joint=true;
                    if(part.transform.parent!=parent.transform)
                        part.GetComponent<Kr67WingDamage>().support=parent;
                    var anchor=new GameObject("KR67 joint "+part.name).transform;
                    anchor.SetParent(part.transform,false);
                    anchor.position=root.TransformPoint(new Vector3(sign*x,0,z));
                    Links(part)=new[]{new PartJoint {connectedPart=parent,anchor=anchor,
                        solverIterations=original.Max(j=>j.solverIterations),
                        breakForce=original.Sum(j=>j.breakForce),breakTorque=original.Sum(j=>j.breakTorque),
                        breakSound=original[0].breakSound}};
                }
                Mount(canard,parts["wingRoot_"+side],1.17f,5.94f);
                Mount(front,outer,x2?4.82f:6.74f,x2?-1.72f:1.11f);
                Mount(ail,x2?tip:outer,x2?8.15f:6.74f,x2?-2.76f:-1.29f);
                Mount(tip,outer,x2?4.865f:7.93f,x2?-4.46f:.54f);
                Mount(parts["flap_"+side],inner,x2?3.45f:4.37f,x2?-4.80f:-2.57f);

                // Split the spanning supports at the same plane as the skin.
                var jointAnchor=new GameObject("KR67 wing seam "+side).transform;
                jointAnchor.SetParent(outer.transform,false);
                jointAnchor.position=root.TransformPoint(new Vector3(sign*(x2?3.76f:5.555f),0,x2?-2.1f:-.54f));
                if(x2) outer.GetComponent<Kr67WingDamage>().alignX2Joint=true;
                Links(outer)=Links(outer).Select(j=>new PartJoint{connectedPart=j.connectedPart,
                    anchor=jointAnchor,tensor=j.tensor,solverIterations=j.solverIterations,
                    breakForce=j.breakForce,breakTorque=j.breakTorque,breakSound=j.breakSound}).ToArray();
                if(x2)
                {
                    var blade=skins[tip].Single(r=>r.name.Contains("sweepwingtip"));
                    var material=added.First(r=>r.name.Contains("spar")).sharedMaterial;
                    BladeFrame(root,blade.transform,sign,material,added,resources);
                    X2Fracture.Bind(root,sign,inner,outer,tip,parts["flap_"+side],front,parts["gearbay_"+side],skins,added,resources);
                }
            }
        }

        // One mesh per blade. The beams run through the thick part of the
        // retractable panel, between the slats and the trailing surfaces.
        static void BladeFrame(Transform root,Transform blade,float sign,Material material,
            List<Renderer> added,List<Object> resources)
        {
            var positions=new List<Vector3>();
            var triangles=new List<int>();
            var local=blade.worldToLocalMatrix*root.localToWorldMatrix;
            void Beam(Vector3 a,Vector3 b)
            {
                var across=Vector3.Cross(Vector3.up,(b-a).normalized)*.019f;
                var up=Vector3.up*.012f;
                var along=(b-a)*.5f;
                var center=(a+b)*.5f;
                void Face(Vector3 offset,Vector3 u,Vector3 v)
                {
                    int k=positions.Count;
                    foreach(var p in new[]{-u-v,u-v,u+v,-u+v})
                        positions.Add(local.MultiplyPoint3x4(center+offset+p));
                    triangles.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
                }
                Face(along,across,up);Face(-along,up,across);
                Face(up,along,across);Face(-up,across,along);
                Face(across,up,along);Face(-across,along,up);
            }
            var stations=new[]{(5.40f,-4.22f,-3.60f),(5.95f,-3.92f,-3.38f),
                (6.46f,-3.46f,-3.02f),(7.04f,-3.09f,-2.68f),(7.57f,-2.69f,-2.30f),
                (8.12f,-2.28f,-1.97f),(8.64f,-1.91f,-1.66f),(9.20f,-1.53f,-1.30f)};
            Vector3 lastA=default,lastB=default;
            foreach(var (x,z1,z2) in stations)
            {
                var a=new Vector3(sign*x,0,z1);var b=new Vector3(sign*x,0,z2);
                Beam(a,b);
                if(lastA!=Vector3.zero){Beam(lastA,a);Beam(lastB,b);}
                lastA=a;lastB=b;
            }
            var frame=new GameObject("X2 spar blade "+blade.name){layer=blade.gameObject.layer};
            frame.transform.SetParent(blade,false);
            var mesh=new Mesh{name=frame.name,vertices=positions.ToArray(),triangles=triangles.ToArray()};
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            resources.Add(mesh);
            frame.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=frame.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
            added.Add(renderer);
        }
    }
}
