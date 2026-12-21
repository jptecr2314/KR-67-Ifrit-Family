using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace Japensou.NuclearOption.Kr67Family
{
    // The record stream is transient. Only authored parts, anchors on the
    // installed aircraft and edits to those anchors come from the package.
    internal static class IfritRecipe
    {
        // Resource names are relative to the plugin, independent of the install layout.
        // Read the shared cabin from the loaded B plugin once per request. Texture
        // tasks use their own assembly only and never touch Unity on a worker.
        internal const string Cabin = "Kr67B";

        internal static Stream Resource(string path)
        {
            string key = path.Replace('\\','/');
            var source = typeof(IfritRecipe).Assembly;
            if (key.StartsWith(Cabin + "/", StringComparison.Ordinal) && source.GetName().Name != Cabin)
            {
                if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("jp.kr67ifritfamily.tandem", out var b) || !b.Instance)
                    throw new InvalidDataException("Missing KR-67B cabin. Install all four Ifrit Family DLLs together.");
                source = b.Instance.GetType().Assembly;
            }
            return source.GetManifestResourceStream("Ifrit/" + key)
                ?? throw new InvalidDataException("Missing Ifrit resource " + key + ". Check for mismatched plugin versions.");
        }

        internal static byte[] Bytes(string path)
        {
            using (var stream = Resource(path))
            using (var reader = new BinaryReader(stream))
            {
                var data = reader.ReadBytes(checked((int)stream.Length));
                if (data.Length != stream.Length) throw new EndOfStreamException(path);
                return data;
            }
        }

        internal static IEnumerable<string> Lines(string path)
        {
            using (var reader = new StreamReader(Resource(path)))
            {
                string line;
                while ((line = reader.ReadLine()) != null) yield return line;
            }
        }

        internal static BinaryReader Open(string folder, string name)
        {
            using (var r = new BinaryReader(Resource(Path.Combine(folder, name + ".parts"))))
            {
                if (r.ReadInt32() != 0x3150524b) throw new InvalidDataException(name);
                int kind = r.ReadByte();
                var sources = new Dictionary<string, IfritSource>();
                int capacity = r.ReadInt32();
                if (capacity<=0 || capacity>32*1024*1024) throw new InvalidDataException(name);
                var result = new MemoryStream(capacity);
                using (var w = new BinaryWriter(result, System.Text.Encoding.UTF8, true))
                {
                    var buffer = new byte[65536];
                    for (;;)
                    {
                        int op = r.ReadByte();
                        if (op == 255) break;
                        if (op == 0)
                        {
                            int length = r.ReadInt32();
                            if (length < 0 || length > r.BaseStream.Length-r.BaseStream.Position)
                                throw new InvalidDataException(name);
                            while (length > 0)
                            {
                                int n = r.Read(buffer, 0, Math.Min(length,buffer.Length));
                                if (n == 0) throw new EndOfStreamException();
                                w.Write(buffer,0,n);
                                length -= n;
                            }
                        }
                        else if (op == 2) w.Write(0); // Built by the trim or pylon factory.
                        else if (op == 1)
                        {
                            string key = r.ReadString();
                            if (!sources.TryGetValue(key, out var source))
                                sources.Add(key,source=IfritSource.Read(key));
                            Apply(r,w,kind,source,key);
                        }
                        else throw new InvalidDataException(name);
                        if (result.Length > 32*1024*1024) throw new InvalidDataException(name);
                    }
                    if (r.BaseStream.Position != r.BaseStream.Length || result.Length!=capacity) throw new InvalidDataException(name);
                }
                result.Position = 0;
                return new BinaryReader(result);
            }
        }

        // Authored X2 and EKT surfaces share triangle layouts across
        // repeated ribs and opposite panels. No fuselage is accepted here.
        internal static BinaryReader Wing(string folder, string name)
        {
            using (var r = new BinaryReader(Resource(Path.Combine(folder,name+".wing"))))
            {
                if (r.ReadInt32()!=0x3157524b) throw new InvalidDataException(name);
                int layouts=r.ReadInt32();
                if (layouts<1 || layouts>500) throw new InvalidDataException(name);
                var indices=new byte[layouts][];
                byte[] ReadBlock()
                {
                    int n=r.ReadInt32();
                    if (n<=0 || n>4000000 || n>r.BaseStream.Length-r.BaseStream.Position)
                        throw new InvalidDataException(name);
                    return r.ReadBytes(n);
                }
                for (int i=0;i<layouts;i++) indices[i]=ReadBlock();
                uint schema=r.ReadUInt32();
                int parts=r.ReadInt32();
                if (parts<1 || parts>500) throw new InvalidDataException(name);
                var temp=new MemoryStream();
                using (var w=new BinaryWriter(temp,System.Text.Encoding.UTF8,true))
                {
                    w.Write(schema);
                    w.Write(parts);
                    for(int i=0;i<parts;i++)
                    {
                        w.Write(ReadBlock());
                        w.Write(indices[r.ReadUInt16()]);
                        if(temp.Length>4000000) throw new InvalidDataException(name);
                    }
                }
                if(r.BaseStream.Position!=r.BaseStream.Length) throw new InvalidDataException(name);
                temp.Position=0;
                return new BinaryReader(temp);
            }
        }


        static void Apply(BinaryReader r,BinaryWriter w,int kind,IfritSource source,string key)
        {
            if (r.ReadInt32()!=source.positions.Length || r.ReadInt32()!=source.indices.Length)
                throw new InvalidDataException("Incompatible installed Ifrit geometry for " + key);
            var remap = new int[source.positions.Length];
            int n = r.ReadInt32();
            if (n < 3 || n > 200000) throw new InvalidDataException(key);
            w.Write(n);
            for (int i=0; i<n; i++)
            {
                int id=r.ReadUInt16(), edits=r.ReadByte();
                if (remap[id]==0) remap[id]=i+1;
                var p=source.positions[id];
                var normal=source.normals[id];
                var uv=source.uv[id];
                if ((edits&1)!=0) p+=Vector(r);
                if ((edits&2)!=0) normal+=Vector(r);
                if ((edits&4)!=0) uv+=Pair(r);
                Write(w,p);
                Write(w,normal);
                w.Write(uv.x);
                w.Write(uv.y);
                if (kind=='A') Write(w,(edits&8)!=0 ? Vector(r) : Vector3.zero);
                if (kind=='N')
                {
                    w.Write((edits&16)!=0 ? r.ReadSingle() : 0f);
                    if ((edits&32)!=0) uv+=Pair(r);
                    w.Write(uv.x);
                    w.Write(uv.y);
                }
            }
            int slots=r.ReadInt32();
            if (slots<1 || slots>24) throw new InvalidDataException(key);
            if (kind=='N') w.Write(slots);
            else w.Write((ushort)slots);
            for (int j=0; j<slots; j++)
            {
                ushort length=r.ReadUInt16();
                w.Write(length);
                w.Write(r.ReadBytes(length));
                int count=r.ReadInt32();
                if (count<0 || count>500000 || count%3!=0) throw new InvalidDataException(key);
                w.Write(count);
                for(int k=0;k<count;k+=3)
                {
                    int at=r.ReadInt32();
                    if (at>=0)
                    {
                        w.Write(at);
                        w.Write(r.ReadInt32());
                        w.Write(r.ReadInt32());
                        continue;
                    }
                    int face=~at, first=face-face%3;
                    for (int c=0;c<3;c++)
                    {
                        int index=remap[source.indices[first+(face+c)%3]]-1;
                        if (index<0) throw new InvalidDataException(key);
                        w.Write(index);
                    }
                }
            }
        }
        static Vector3 Vector(BinaryReader r) => new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        static Vector2 Pair(BinaryReader r) => new Vector2(r.ReadSingle(),r.ReadSingle());
        static void Write(BinaryWriter w, Vector3 p) { w.Write(p.x); w.Write(p.y); w.Write(p.z); }
    }
}
