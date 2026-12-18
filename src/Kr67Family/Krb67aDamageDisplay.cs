using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Japensou.NuclearOption.Kr67Family
{
    internal sealed class Krb67aDamageDisplay : MonoBehaviour
    {
        private const int Size = 192;
        private const int Samples = Size * 2;
        [SerializeField] private Sprite outline;
        [SerializeField] private string[] partNames;
        [SerializeField] private Sprite[] fills;

        internal static void Install(Harmony harmony) => harmony.Patch(
            AccessTools.Method(typeof(StatusDisplay), nameof(StatusDisplay.Initialize)),
            prefix: new HarmonyMethod(typeof(Krb67aDamageDisplay), nameof(PrepareStatusDisplay)));

        internal static void Bind(Aircraft aircraft, string label, List<Object> resources)
        {
            var root = aircraft.transform;
            var surfaces = new List<(UnitPart owner, Vector3[] points, int[] triangles, bool canopy)>();
            foreach (var renderer in aircraft.GetComponentInChildren<LODGroup>(true).GetLODs()[0].renderers)
            {
                if (!renderer || !renderer.enabled || !IsOuterSkin(renderer)) continue;
                var owner = renderer.GetComponentInParent<UnitPart>(true);
                if (!owner) continue;
                Mesh mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh : renderer.GetComponent<MeshFilter>()?.sharedMesh;
                if (!mesh) continue;
                var local = root.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                var readable = mesh.isReadable ? mesh : ReadMeshBuffers(mesh);
                try
                {
                    surfaces.Add((owner, readable.vertices.Select(local.MultiplyPoint3x4).ToArray(), readable.triangles,
                        renderer.name == "canopy_F" || renderer.name == "canopy_R"));
                }
                finally { if (readable != mesh) Object.Destroy(readable); }
            }

            var points = surfaces.SelectMany(surface => surface.points).ToArray();
            if (points.Length == 0) throw new InvalidOperationException("Missing delta-wing skin for " + label);
            float x0 = points.Min(p => p.x), x1 = points.Max(p => p.x);
            float z0 = points.Min(p => p.z), z1 = points.Max(p => p.z);
            float scale = (Samples - 20) / Mathf.Max(x1 - x0, z1 - z0);
            var origin = new Vector2((x0 + x1) * .5f, (z0 + z1) * .5f);
            var owners = surfaces.Select(surface => surface.owner.name).Distinct().ToArray();
            var indices = Enumerable.Repeat(-1, Samples * Samples).ToArray();
            var depths = Enumerable.Repeat(float.NegativeInfinity, indices.Length).ToArray();
            var canopy = new bool[indices.Length];
            foreach (var surface in surfaces)
            {
                int part = Array.IndexOf(owners, surface.owner.name);
                var projected = surface.points.Select(p => new Vector3((p.x - origin.x) * scale + Samples * .5f,
                    (p.z - origin.y) * scale + Samples * .5f, p.y)).ToArray();
                var triangles = surface.triangles;
                for (int i = 0; i < triangles.Length; i += 3)
                    Draw(projected[triangles[i]], projected[triangles[i + 1]], projected[triangles[i + 2]], part, surface.canopy,
                        indices, depths, canopy);
            }

            var display = aircraft.gameObject.AddComponent<Krb67aDamageDisplay>();
            var visible = indices.Where(index => index >= 0).Distinct().OrderBy(index => index).ToArray();
            display.partNames = visible.Select(index => owners[index]).ToArray();
            display.outline = MakeSprite(label + " HUD outline", pixel =>
            {
                int part = indices[pixel];
                if (part < 0) return false;
                return indices[pixel - 1] != part || indices[pixel + 1] != part || indices[pixel - Samples] != part ||
                    indices[pixel + Samples] != part || (canopy[pixel] &&
                    (!canopy[pixel - 1] || !canopy[pixel + 1] || !canopy[pixel - Samples] || !canopy[pixel + Samples]));
            }, resources);
            display.fills = visible.Select(index => MakeSprite(owners[index], pixel => indices[pixel] == index, resources)).ToArray();
        }

        private static Mesh ReadMeshBuffers(Mesh source)
        {
            var copy = new Mesh { name = source.name + " HUD projection" };
            try
            {
                copy.SetVertexBufferParams(source.vertexCount, source.GetVertexAttributes());
                for (int stream = 0; stream < source.vertexBufferCount; stream++)
                {
                    using var buffer = source.GetVertexBuffer(stream);
                    var bytes = new byte[buffer.count * buffer.stride];
                    buffer.GetData(bytes);
                    copy.SetVertexBufferData(bytes, 0, 0, bytes.Length, stream);
                }
                using (var buffer = source.GetIndexBuffer())
                {
                    copy.SetIndexBufferParams(buffer.count, source.indexFormat);
                    if (source.indexFormat == IndexFormat.UInt16)
                    {
                        var indices = new ushort[buffer.count];
                        buffer.GetData(indices);
                        copy.SetIndexBufferData(indices, 0, 0, indices.Length);
                    }
                    else
                    {
                        var indices = new uint[buffer.count];
                        buffer.GetData(indices);
                        copy.SetIndexBufferData(indices, 0, 0, indices.Length);
                    }
                }
                copy.subMeshCount = source.subMeshCount;
                for (int i = 0; i < copy.subMeshCount; i++) copy.SetSubMesh(i, source.GetSubMesh(i));
                return copy;
            }
            catch
            {
                Object.Destroy(copy);
                throw;
            }
        }

        private static bool IsOuterSkin(Renderer renderer)
        {
            if (renderer.GetComponent<Krb67aPaintSlot>()) return true;
            string name = renderer.name;
            return name == "nose" || name == "cockpit" || name == "fuselage_F" || name == "fuselage_R" ||
                name == "canopy_F" || name == "canopy_R" || name.StartsWith("wingRoot_", StringComparison.Ordinal) ||
                name.StartsWith("intake_", StringComparison.Ordinal) || name.StartsWith("gearbay_", StringComparison.Ordinal) ||
                name.StartsWith("engine_", StringComparison.Ordinal) || name.StartsWith("tail_", StringComparison.Ordinal) ||
                name.StartsWith("nozzle_", StringComparison.Ordinal) || name.EndsWith("_visible", StringComparison.Ordinal) &&
                name.StartsWith("elevator_", StringComparison.Ordinal);
        }

        private static void Draw(Vector3 a, Vector3 b, Vector3 c, int part, bool glass, int[] owners, float[] depths, bool[] canopy)
        {
            float ux = b.x - a.x, uy = b.y - a.y, vx = c.x - a.x, vy = c.y - a.y;
            float area = ux * vy - uy * vx;
            if (Mathf.Abs(area) < .0001f) return;
            int left = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.x, b.x, c.x)), 1, Samples - 2);
            int right = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.x, b.x, c.x)), 1, Samples - 2);
            int bottom = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.y, b.y, c.y)), 1, Samples - 2);
            int top = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.y, b.y, c.y)), 1, Samples - 2);
            for (int y = bottom; y <= top; y++)
            for (int x = left; x <= right; x++)
            {
                float px = x + .5f - a.x, py = y + .5f - a.y;
                float u = (px * vy - py * vx) / area, v = (ux * py - uy * px) / area;
                if (u < 0f || v < 0f || u + v > 1f) continue;
                float depth = a.z + (b.z - a.z) * u + (c.z - a.z) * v;
                int pixel = y * Samples + x;
                if (depth <= depths[pixel]) continue;
                depths[pixel] = depth;
                owners[pixel] = part;
                canopy[pixel] = glass;
            }
        }

        private static Sprite MakeSprite(string name, Func<int, bool> contains, List<Object> resources)
        {
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int corner = 2 * (y * Samples + x);
                int coverage = (contains(corner) ? 1 : 0) + (contains(corner + 1) ? 1 : 0) +
                    (contains(corner + Samples) ? 1 : 0) + (contains(corner + Samples + 1) ? 1 : 0);
                pixels[y * Size + x] = new Color32(255, 255, 255, (byte)(coverage * 255 / 4));
            }
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
                { name = name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, Size, Size), Vector2.one * .5f, 100f, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            resources.Add(texture);
            resources.Add(sprite);
            return sprite;
        }

        private static void PrepareStatusDisplay(Aircraft __0, Image ___aircraftBackground, ref List<PartStatusDisplay> ___statusDisplays)
        {
            if (!__0 || !___aircraftBackground || !__0.TryGetComponent<Krb67aDamageDisplay>(out var diagram) ||
                ___aircraftBackground.sprite == diagram.outline) return;

            var background = ___aircraftBackground;
            background.sprite = diagram.outline;
            background.type = Image.Type.Simple;
            background.preserveAspect = true;
            var existing = ___statusDisplays.Where(entry => entry.partImage).GroupBy(entry => entry.partImage.name)
                .ToDictionary(group => group.Key, group => group.First().redStatusThreshold);
            foreach (var entry in ___statusDisplays)
                if (entry.partImage) entry.partImage.enabled = false;
            var parts = new List<PartStatusDisplay>(diagram.partNames.Length);
            for (int i = 0; i < diagram.partNames.Length; i++)
            {
                string name = diagram.partNames[i];
                var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                var rect = image.rectTransform;
                rect.SetParent(background.rectTransform, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                image.sprite = diagram.fills[i];
                image.preserveAspect = true;
                image.raycastTarget = false;
                image.color = new Color(1f, 1f, 0f, 0f);
                parts.Add(new PartStatusDisplay { partImage = image, displayCondition = 1f,
                    redStatusThreshold = existing.TryGetValue(name, out var threshold) ? threshold : 40f });
            }
            ___statusDisplays = parts;
        }
    }
}
