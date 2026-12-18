using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Japensou.NuclearOption.Kr67Family
{
    internal sealed class Krb67aPylonFit
    {
        private readonly List<(Vector3 a, Vector3 b, Vector3 c)> skin = new List<(Vector3,Vector3,Vector3)>();
        private readonly Dictionary<string,(Vector3 center,Vector3[] flange,Vector3[] envelope)> landmarks =
            new Dictionary<string,(Vector3,Vector3[],Vector3[])>();

        internal Krb67aPylonFit(string directory)
        {
            using (var file = new BinaryReader(File.OpenRead(Path.Combine(directory,"pylon-seats.bin"))))
            {
                if (file.ReadUInt32()!=0x3230504B || file.ReadInt32()!=4) throw new InvalidDataException("Unknown Ifrit carrier seating data.");
                for (int n=0;n<4;n++)
                {
                    var name=Encoding.UTF8.GetString(file.ReadBytes(file.ReadUInt16()));
                    var center=(ReadVector(file)+ReadVector(file))*.5f;
                    int flangeCount=file.ReadInt32(),envelopeCount=file.ReadInt32();
                    landmarks.Add(name,(center,ReadPoints(file,flangeCount),ReadPoints(file,envelopeCount)));
                }
                if (file.BaseStream.Position!=file.BaseStream.Length) throw new InvalidDataException("Trailing carrier seating data.");
            }
        }

        internal void AddWingSkin(Mesh mesh,int slot)
        {
            var vertices = mesh.vertices;
            var indices = mesh.GetTriangles(slot);
            for (int i=0;i<indices.Length;i+=3)
                skin.Add((vertices[indices[i]],vertices[indices[i+1]],vertices[indices[i+2]]));
        }

        internal Vector3 Seat(Transform root,Hardpoint donor,Renderer carrier,Vector3 datum,out Quaternion tilt)
        {
            var original = donor.Pylon;
            var originalTransform = original.transform;
            var shared = original.GetComponent<MeshFilter>().sharedMesh;
            if (!shared || skin.Count==0) throw new InvalidOperationException("Missing Ifrit carrier or KRB-67A wing seat.");

            // The stock carrier and its weapon anchor move as one rigid assembly.
            var originalDatum = root.InverseTransformPoint(donor.transform.position);
            var relative = root.worldToLocalMatrix*originalTransform.localToWorldMatrix;
            var (center,flange,envelope)=landmarks[original.name];
            if (Vector3.Distance(relative.MultiplyPoint3x4(shared.bounds.center),center)>.06f)
                throw new InvalidOperationException("The native Ifrit pylon has moved relative to the seating record: " + original.name);
            tilt=Quaternion.identity;
            var seat = MeasureSeat(datum,originalDatum,tilt,flange,envelope);
            float slide=0;
            // The delta's outboard leading edge may cut across the original footprint.
            // Keep the lateral station and look for the nearest usable place along the chord.
            foreach (float pitch in new[] { 0f,1f,2f })
            {
                if (seat.covered==flange.Length && seat.gap<=.004f) break;
                var candidateTilt=Quaternion.AngleAxis(pitch,Vector3.right);
                for (int step=0; step<=7; step++)
                {
                    if (seat.covered==flange.Length && seat.gap<=.004f) break;
                    // The tip station needs room at the aft edge of the fixed wing.
                    float shift=step*.05f;
                    var candidate=MeasureSeat(datum+Vector3.forward*shift,originalDatum,candidateTilt,flange,envelope);
                    if (candidate.covered>seat.covered || (candidate.covered==seat.covered && candidate.gap<seat.gap-.0003f))
                    {
                        slide=shift;
                        seat=candidate;
                        tilt=candidateTilt;
                    }
                }
            }
            if (seat.covered!=flange.Length || seat.gap>.004f)
                throw new InvalidOperationException("Native Ifrit carrier has no safe seat at " + carrier.name);
            var adjustment=new Vector3(0,seat.lift,slide);
            carrier.GetComponent<MeshFilter>().sharedMesh=shared;
            carrier.sharedMaterials=original.sharedMaterials;
            var position=datum+adjustment+tilt*(root.InverseTransformPoint(originalTransform.position)-originalDatum);
            var rotation=root.rotation*tilt*Quaternion.Inverse(root.rotation)*originalTransform.rotation;
            carrier.transform.SetPositionAndRotation(root.TransformPoint(position),rotation);
            var scale=originalTransform.lossyScale;
            var parent=carrier.transform.parent.lossyScale;
            carrier.transform.localScale=new Vector3(scale.x/parent.x,scale.y/parent.y,scale.z/parent.z);
            Debug.Log($"[KRB-67A] Native {original.name} at {carrier.name}: height {seat.lift*1000:F1} mm, chordwise shift {slide*1000:F1} mm, pitch adjustment {Quaternion.Angle(Quaternion.identity,tilt):F1}°, {seat.covered}/{flange.Length} flange samples inside wing footprint, maximum flange gap {seat.gap*1000:F1} mm.");
            return datum+adjustment;
        }

        private (int covered,float lift,float gap) MeasureSeat(Vector3 datum,Vector3 originalDatum,Quaternion tilt,
            Vector3[] flange,Vector3[] envelope)
        {
            int covered=0;
            float firstContact=float.PositiveInfinity,lastContact=float.NegativeInfinity,roof=float.PositiveInfinity;
            foreach (var vertex in flange)
            {
                var point=datum+tilt*(vertex-originalDatum);
                if (!Surface(point.x,point.z,out float low,out float high)) continue;
                covered++;
                firstContact=Mathf.Min(firstContact,low-point.y);
                lastContact=Mathf.Max(lastContact,low-point.y);
                roof=Mathf.Min(roof,high-point.y);
            }
            foreach (var vertex in envelope)
            {
                var point=datum+tilt*(vertex-originalDatum);
                if (Surface(point.x,point.z,out _,out float high)) roof=Mathf.Min(roof,high-point.y);
            }
            // Sink the flange just inside the lower skin, without crossing the outer skin.
            float lift=Mathf.Min(lastContact+.008f,roof-.010f);
            return lift<firstContact ? (0,0,float.PositiveInfinity) : (covered,lift,Mathf.Max(0,lastContact-lift));
        }

        private static Vector3[] ReadPoints(BinaryReader file,int count)
        {
            if (count<3 || count>1024) throw new InvalidDataException("Invalid native carrier flange sample.");
            var points=new Vector3[count];
            for (int i=0;i<count;i++) points[i]=ReadVector(file);
            return points;
        }

        private static Vector3 ReadVector(BinaryReader file) => new Vector3(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());

        private bool Surface(float x,float z,out float lower,out float upper)
        {
            lower=float.PositiveInfinity;
            upper=float.NegativeInfinity;
            foreach (var (a,b,c) in skin)
            {
                float dx=b.x-a.x,dz=b.z-a.z,ex=c.x-a.x,ez=c.z-a.z;
                float det=dx*ez-dz*ex;
                if (Mathf.Abs(det)<1e-7f) continue;
                float u=((x-a.x)*ez-(z-a.z)*ex)/det;
                float v=(dx*(z-a.z)-dz*(x-a.x))/det;
                if (u<-.0001f || v<-.0001f || u+v>1.0001f) continue;
                float y=a.y+u*(b.y-a.y)+v*(c.y-a.y);
                lower=Mathf.Min(lower,y);
                upper=Mathf.Max(upper,y);
            }
            return upper-lower>.018f;
        }
    }
}
