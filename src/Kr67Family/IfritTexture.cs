using System;
using System.IO;
using UnityEngine;

namespace Japensou.NuclearOption.Kr67Family
{
    internal static class IfritTexture
    {
        internal static byte[] ReadMap(string path)
        {
            using (var stream = IfritRecipe.Resource(path + ".deflate"))
            using (var header = new BinaryReader(stream))
            {
                int size = header.ReadInt32();
                if (size <= 0 || size > 32 * 1024 * 1024) throw new InvalidDataException(path);
                var data = new byte[size];
                using (var decoder = new System.IO.Compression.DeflateStream(stream, System.IO.Compression.CompressionMode.Decompress))
                {
                    int offset = 0;
                    while (offset < size)
                    {
                        int n = decoder.Read(data, offset, size - offset);
                        if (n == 0) throw new EndOfStreamException(path);
                        offset += n;
                    }
                    if (decoder.ReadByte() != -1) throw new InvalidDataException(path);
                }
                return data;
            }
        }

        // Prebuilt mip chains for the immutable maps. Wings stay editable
        // until the in-game faction sprite has been stamped onto them.
        internal static Texture2D Load(string folder, string key, string label, bool linear, bool editable, byte[] prepared = null)
        {
            var path = Path.Combine(folder,key);
            Texture2D tex = null;
            try
            {
                if (editable)
                {
                    tex = new Texture2D(2,2,TextureFormat.RGBA32,true,linear);
                    if (!ImageConversion.LoadImage(tex,prepared ?? IfritRecipe.Bytes(path+".png"),false))
                        throw new InvalidDataException(key);
                }
                else
                {
                    byte[] data = prepared ?? ReadMap(path+".bc7");
                    using (var reader = new BinaryReader(new MemoryStream(data)))
                    {
                        if (reader.ReadInt32()!=0x3743524b) throw new InvalidDataException(key);
                        int width = reader.ReadInt32(), height = reader.ReadInt32();
                        if (reader.ReadBoolean()!=linear || width<=0 || height<=0 || width>8192 || height>8192)
                            throw new InvalidDataException(key);
                        if (!SystemInfo.SupportsTextureFormat(TextureFormat.BC7))
                            throw new NotSupportedException("BC7 texture support required for "+key);
                        tex = new Texture2D(width,height,TextureFormat.BC7,true,linear);
                        var dest=tex.GetRawTextureData<byte>();
                        int offset=checked((int)reader.BaseStream.Position);
                        if (dest.Length!=data.Length-offset) throw new InvalidDataException("Wrong mip chain: "+key);
                        Unity.Collections.NativeArray<byte>.Copy(data,offset,dest,0,dest.Length);
                        tex.Apply(false,true);
                    }
                }
                tex.name = label+key;
                tex.wrapMode=TextureWrapMode.Clamp;
                tex.anisoLevel=8;
                tex.filterMode=FilterMode.Trilinear;
                return tex;
            }
            catch
            {
                if (tex) UnityEngine.Object.Destroy(tex);
                throw;
            }
        }
    }
}
