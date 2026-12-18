using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Japensou.NuclearOption.Kr67Family
{
    internal sealed class Krb67aPaint
    {
        private readonly string directory;
        private readonly int width, height;
        private readonly ushort[] coordinates;
        private readonly Dictionary<Texture, Texture2D> projected = new Dictionary<Texture, Texture2D>();
        private readonly Dictionary<string, Texture2D> authored = new Dictionary<string, Texture2D>();
        internal readonly Material Skin;
        internal readonly Krb67aLiveries Liveries;

        internal Krb67aPaint(string directory, Material donor, List<Object> resources)
        {
            this.directory = directory;
            using (var file = new BinaryReader(File.OpenRead(Path.Combine(directory, "ifrit-uv.bin"))))
            {
                width = file.ReadInt32();
                height = file.ReadInt32();
                if (width < 2 || height < 2 || width > 4096 || height > 8192 || file.BaseStream.Length != 8L + width * height * 4L)
                    throw new InvalidDataException("KRB-67A: invalid livery projection chart.");
                coordinates = new ushort[width * height * 2];
                for (int i = 0; i < coordinates.Length; i++) coordinates[i] = file.ReadUInt16();
            }
            Liveries = new Krb67aLiveries(directory, Load, resources);
            Skin = new Material(donor) { name = "KRB-67A | Delta wing skin" };
            resources.Add(Skin);
            Skin.SetTexture("_Basecolor", Liveries.DefaultWing);
            Skin.SetTexture("_Livery", Liveries.DefaultWing);
            foreach (string name in new[] { "_AO", "_BasecolorDmg", "_NormalDmg" })
            {
                var map = Reproject(donor.GetTexture(name), name != "_BasecolorDmg");
                resources.Add(map);
                Skin.SetTexture(name, map);
            }
            var normal = Load("normal", true);
            var surface = Load("surface", true);
            resources.Add(normal);
            resources.Add(surface);
            Skin.SetTexture("_Normal", normal);
            Skin.SetTexture("_Metallic", surface);
        }

        internal Texture Select(LiveryData livery, ulong workshopId)
        {
            var paint = livery.Texture;
            if (!paint) return Liveries.DefaultWing;
            if (Liveries.TryGetWing(paint, out var wing)) return wing;
            switch (paint.name)
            {
                case "multirole1_skin_b":
                case "multirole1_livery_BDF_gray_b": return Authored("bdf");
                case "multirole1_livery_PALA_black_b": return Authored("pala");
            }
            if (workshopId == 3813124939UL || livery.name.IndexOf("Scarlet Elegance", StringComparison.OrdinalIgnoreCase) >= 0 ||
                paint.name.IndexOf("Scarlet Elegance", StringComparison.OrdinalIgnoreCase) >= 0 ||
                paint.name.IndexOf("3813124939", StringComparison.Ordinal) >= 0) return Authored("scarlet");
            if (!projected.TryGetValue(paint, out var result))
            {
                result = Reproject(paint, false);
                projected.Add(paint, result);
            }
            return result;
        }

        private Texture2D Authored(string key)
        {
            if (!authored.TryGetValue(key, out var texture))
            {
                texture = Load(key, false);
                authored.Add(key, texture);
            }
            return texture;
        }

        private Texture2D Load(string key, bool linear, bool keepReadable = false)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear)
            {
                name = "KRB-67A " + key, wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear, anisoLevel = 8
            };
            if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(Path.Combine(directory, key + ".png")), !keepReadable))
            {
                Object.Destroy(texture);
                throw new InvalidDataException("KRB-67A: unreadable " + key + " texture.");
            }
            return texture;
        }

        private Texture2D Reproject(Texture source, bool linear)
        {
            if (!source) throw new InvalidDataException("KRB-67A: missing stock texture for wing projection.");
            var sw = source.width;
            var sh = source.height;
            var target = RenderTexture.GetTemporary(sw, sh, 0, RenderTextureFormat.ARGB32,
                linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            var readback = new Texture2D(sw, sh, TextureFormat.RGBA32, false, linear);
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, sw, sh), 0, 0, false);
                var sourcePixels = readback.GetPixels32();
                var warped = new Color32[width * height];
                for (int i = 0; i < warped.Length; i++)
                {
                    int x = coordinates[i * 2] * (sw - 1) / 65535;
                    int y = coordinates[i * 2 + 1] * (sh - 1) / 65535;
                    warped[i] = sourcePixels[x + y * sw];
                }
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, true, linear)
                {
                    name = "KRB-67A | " + source.name, wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Trilinear, anisoLevel = 8
                };
                texture.SetPixels32(warped);
                texture.Apply(true, true);
                return texture;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(readback);
            }
        }
    }

    public sealed class Krb67aPaintSlot : MonoBehaviour
    {
        [SerializeField] private Renderer surface;
        [SerializeField] private int index;

        internal void Configure(Renderer renderer, int slot)
        {
            surface = renderer;
            index = slot;
        }

        internal void Paint(Texture texture, float glossiness, MaterialPropertyBlock block)
        {
            if (!surface) return;
            surface.GetPropertyBlock(block, index);
            block.SetTexture("_Livery", texture);
            block.SetFloat("_Glossiness", glossiness);
            surface.SetPropertyBlock(block, index);
        }
    }
}
