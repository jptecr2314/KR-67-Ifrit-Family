using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Japensou.NuclearOption.Kr67Family
{
    // One short-lived snapshot per required donor part, in aircraft coordinates.
    // No global reference to the installed game's vertex buffers survives assembly.
    internal sealed class IfritSource
    {
        internal Vector3[] positions, normals;
        internal Vector2[] uv;
        internal int[] indices;
        internal int skinStart, skinCount;

        internal static IfritSource Read(string key)
        {
            bool rail = key.StartsWith("@", StringComparison.Ordinal);
            var root = rail ? Encyclopedia.WeaponLookup[key.Substring(1)].prefab.transform :
                ((AircraftDefinition)Encyclopedia.Lookup["Multirole1"]).unitPrefab.transform;
            var filter = root.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f =>
                rail ? f.name.StartsWith("pylon", StringComparison.OrdinalIgnoreCase) : f.name == key);
            if (!filter || !filter.sharedMesh) throw new InvalidDataException("Missing Ifrit part " + key);
            Mesh mesh = filter.sharedMesh;
            var data = new IfritSource();
            if (mesh.isReadable)
            {
                data.positions = mesh.vertices;
                data.normals = mesh.normals;
                data.uv = mesh.uv;
                data.indices = mesh.triangles;
            }
            else
            {
                int n = mesh.vertexCount;
                data.positions = new Vector3[n];
                data.normals = new Vector3[n];
                data.uv = new Vector2[n];
                var streams = new Dictionary<int, byte[]>();
                void ReadChannel(VertexAttribute attribute, int size, Action<int,byte[],int> read)
                {
                    if (!mesh.HasVertexAttribute(attribute)) {
                        if (attribute == VertexAttribute.TexCoord0) return;
                        throw new InvalidDataException("Missing " + key + " " + attribute);
                    }
                    if (mesh.GetVertexAttributeFormat(attribute) != VertexAttributeFormat.Float32 ||
                        mesh.GetVertexAttributeDimension(attribute) < size)
                        throw new InvalidDataException("Unexpected vertex format " + key + " " + attribute);
                    int stream = mesh.GetVertexAttributeStream(attribute);
                    if (!streams.TryGetValue(stream, out var bytes))
                    {
                        using (var buffer = mesh.GetVertexBuffer(stream)) bytes = ReadBytes(buffer);
                        streams.Add(stream, bytes);
                    }
                    int stride = mesh.GetVertexBufferStride(stream), offset = mesh.GetVertexAttributeOffset(attribute);
                    for (int i = 0; i < n; ++i) read(i,bytes,i*stride+offset);
                }
                ReadChannel(VertexAttribute.Position,3,(i,b,j)=>data.positions[i]=V(b,j));
                ReadChannel(VertexAttribute.Normal,3,(i,b,j)=>data.normals[i]=V(b,j));
                ReadChannel(VertexAttribute.TexCoord0,2,(i,b,j)=>data.uv[i]=new Vector2(BitConverter.ToSingle(b,j),BitConverter.ToSingle(b,j+4)));
                byte[] faces;
                using (var buffer = mesh.GetIndexBuffer()) faces = ReadBytes(buffer);
                bool wide = mesh.indexFormat == IndexFormat.UInt32;
                data.indices = new int[Enumerable.Range(0,mesh.subMeshCount).Sum(i=>mesh.GetSubMesh(i).indexCount)];
                int dst = 0;
                for(int i=0;i<mesh.subMeshCount;i++){
                    var sub=mesh.GetSubMesh(i);
                    for(int j=0;j<sub.indexCount;j++){
                        int at=sub.indexStart+j;
                        data.indices[dst++]=sub.baseVertex+(wide?BitConverter.ToInt32(faces,at*4):BitConverter.ToUInt16(faces,at*2));
                    }
                }
            }
            if (data.uv.Length==0) data.uv=new Vector2[data.positions.Length];
            var materials=filter.GetComponent<Renderer>().sharedMaterials;
            for(int i=0;i<mesh.subMeshCount;i++){
                if(i<materials.Length && materials[i] && materials[i].name=="Multirole1_skin"){
                    data.skinCount=mesh.GetSubMesh(i).indexCount; break;
                }
                data.skinStart+=mesh.GetSubMesh(i).indexCount;
            }
            var mat=root.worldToLocalMatrix*filter.transform.localToWorldMatrix;
            var normal=mat.inverse.transpose;
            for(int i=0;i<data.positions.Length;i++){
                data.positions[i]=mat.MultiplyPoint3x4(data.positions[i]);
                data.normals[i]=normal.MultiplyVector(data.normals[i]).normalized;
            }
            return data;
        }
        static Vector3 V(byte[] b,int j)=>new Vector3(BitConverter.ToSingle(b,j),BitConverter.ToSingle(b,j+4),BitConverter.ToSingle(b,j+8));
        static byte[] ReadBytes(GraphicsBuffer buffer)
        {
            if(!SystemInfo.supportsAsyncGPUReadback) throw new NotSupportedException("Ifrit assembly requires GPU readback.");
            var r=AsyncGPUReadback.Request(buffer);
            r.WaitForCompletion();
            if(r.hasError) throw new InvalidOperationException("Ifrit mesh readback failed");
            return r.GetData<byte>().ToArray();
        }
    }
}
