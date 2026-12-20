using System;
using System.Collections.Generic;
using UnityEngine;

namespace Japensou.NuclearOption.Kr67Family
{
    internal sealed class Krb67aPylonFit
    {
        // Local installation offsets for the authored delta, measured with
        // the four stock carriers. No flange point cloud or seat search at startup.
        static readonly Dictionary<string,float> LiftMm = new Dictionary<string,float>
        {
            ["01 L"]=42.6f, ["01 R"]=42.6f, ["02 L"]=17.3f, ["02 R"]=17.4f,
            ["03 L"]=20.7f, ["03 R"]=20.8f, ["04 L"]=-.8f, ["04 R"]=-.8f
        };

        internal Vector3 Seat(Transform root,Hardpoint donor,Renderer carrier,Vector3 datum,out Quaternion tilt)
        {
            var original = donor.Pylon;
            var originalTransform = original.transform;
            var shared = original.GetComponent<MeshFilter>().sharedMesh;
            if (!shared) throw new InvalidOperationException("Missing Ifrit carrier or KRB-67A wing seat.");

            // The stock carrier and its weapon anchor move as one rigid assembly.
            var originalDatum = root.InverseTransformPoint(donor.transform.position);
            string station = carrier.name.Substring(0,4);
            bool outer = station.StartsWith("04", StringComparison.Ordinal);
            tilt = outer ? Quaternion.AngleAxis(1f,Vector3.right) : Quaternion.identity;
            var adjustment = new Vector3(0,LiftMm[station]*.001f,outer ? .2f : 0f);
            carrier.GetComponent<MeshFilter>().sharedMesh=shared;
            carrier.sharedMaterials=original.sharedMaterials;
            var position=datum+adjustment+tilt*(root.InverseTransformPoint(originalTransform.position)-originalDatum);
            var rotation=root.rotation*tilt*Quaternion.Inverse(root.rotation)*originalTransform.rotation;
            carrier.transform.SetPositionAndRotation(root.TransformPoint(position),rotation);
            var scale=originalTransform.lossyScale;
            var parent=carrier.transform.parent.lossyScale;
            carrier.transform.localScale=new Vector3(scale.x/parent.x,scale.y/parent.y,scale.z/parent.z);
            return datum+adjustment;
        }
    }
}
