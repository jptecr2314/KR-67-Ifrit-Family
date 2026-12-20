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
        internal readonly Dictionary<int, (Mesh geometry, string[] slots, int paint, long size, Matrix4x4 frame)> Parts =
            new Dictionary<int, (Mesh, string[], int, long, Matrix4x4)>();
        internal readonly Material Skin;
        internal readonly Krb67aLiveries Liveries;

        internal Krb67aPaint(string directory, Material donor, List<Object> resources)
        {
            this.directory = directory;
            width = 800;
            height = 1536;
            coordinates = IfritChart.Build();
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

        private readonly Dictionary<Texture,float> used = new Dictionary<Texture,float>();
        private readonly List<Texture> expire = new List<Texture>();
        internal void Collect(float now, HashSet<Texture> visible)
        {
            Liveries.Collect(now,visible);
            foreach (var pair in projected)
            {
                if (visible.Contains(pair.Value)) used[pair.Key] = now;
                else if (now - used[pair.Key] >= 15f) expire.Add(pair.Key);
            }
            foreach (var key in expire)
            {
                Object.Destroy(projected[key]);
                projected.Remove(key);
                used.Remove(key);
            }
            expire.Clear();
        }

        internal Texture Select(LiveryData livery, ulong workshopId)
        {
            var paint = livery.Texture;
            if (!paint) return Liveries.DefaultWing;
            if (Liveries.TryGetWing(paint, out var wing)) return wing;
            if (!projected.TryGetValue(paint, out var result))
            {
                result = Reproject(paint, false);
                projected.Add(paint, result);
            }
            used[paint] = Time.realtimeSinceStartup;
            return result;
        }

        private Texture2D Load(string key, bool linear, bool keepReadable = false) =>
            IfritTexture.Load(directory, key, "KRB-67A ", linear, keepReadable);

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
                var sourcePixels = readback.GetRawTextureData<Color32>();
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

        // Hold the texture across LOD switches and damage. OnDisable is
        // deliberately not a release signal. Sweep never-enabled objects too.
        private static readonly List<Krb67aPaintSlot> active = new List<Krb67aPaintSlot>();
        [SerializeField] private Texture held;
        private bool tracked;
        private void Track()
        {
            if (tracked || !held) return;
            tracked = true;
            active.Add(this);
        }
        private void OnEnable() => Track();
        internal static void CollectUsers(HashSet<Texture> visible)
        {
            for (int i=active.Count-1;i>=0;i--)
            {
                var slot=active[i];
                if (!slot || !slot.surface)
                {
                    active[i] = active[active.Count-1];
                    active.RemoveAt(active.Count-1);
                }
                else if (slot.held) visible.Add(slot.held);
            }
        }

        internal void Configure(Renderer renderer, int slot)
        {
            surface = renderer;
            index = slot;
        }

        internal void Paint(Texture texture, float glossiness, MaterialPropertyBlock block)
        {
            if (!surface) return;
            held = texture;
            Track();
            surface.GetPropertyBlock(block, index);
            block.SetTexture("_Livery", texture);
            block.SetFloat("_Glossiness", glossiness);
            surface.SetPropertyBlock(block, index);
        }
    }
}
