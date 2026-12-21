using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Linq;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityEngine.ResourceManagement.ResourceProviders;
using Object = UnityEngine.Object;

namespace Japensou.NuclearOption.Kr67Family
{
    internal sealed class Krb67aLiveries
    {
        private const string ProviderId = "KRB67A.Liveries";
        private readonly Dictionary<Texture, Texture2D> wings = new Dictionary<Texture, Texture2D>();
        private readonly ResourceLocationMap locations = new ResourceLocationMap(ProviderId, 4);
        private sealed class Scheme
        {
            internal AircraftParameters.Livery livery;
            internal string coalition, key;
            internal Sprite insignia;
            internal int references;
            internal float lastUsed;
            internal Texture2D wing;
            internal LiveryData data;
            internal Krb67aLiveries owner;
        }
        private readonly List<Scheme> schemes = new List<Scheme>();
        private readonly string insigniaPath, directory, prefix;
        internal Texture2D DefaultWing { get; }

        internal Krb67aLiveries(string directory, Func<string, bool, bool, Texture2D> load, List<Object> resources, bool x2 = false, string model = null)
        {
            this.directory = directory;
            prefix = model=="EKT" ? "EKT " : x2 ? "X2 " : "KRB-67A ";
            insigniaPath = Path.Combine(directory, "liveries", "insignia.bin");
            if (model == "EKT")
            {
                Add("bdf-fjord", "BDF | Fjord", "Boscali", "b1dc4de8cd1941ce814e674feec13003", .39f, new Color32(106,139,160,255));
                Add("pala-corvo", "PALA | Corvo", "Primeva", "b1dc4de8cd1941ce814e674feec13004", .35f, new Color32(39,45,55,255));
            }
            else if (x2)
            {
                Add("bdf-maralto", "BDF | Mar Alto", "Boscali", "8e4c1e9f75f24624a923fc66f9a2bb01", .39f, new Color32(153,177,191,255));
                Add("pala-eclipse", "PALA | Eclipse", "Primeva", "8e4c1e9f75f24624a923fc66f9a2bb02", .33f, new Color32(54,55,64,255));
            }
            else
            {
                Add("bdf-quebra-mar", "BDF | Quebra-Mar", "Boscali", "a92ac6aba9f345718b68a41067aabc01", .44f, new Color32(149, 156, 161, 255));
                Add("pala-brasa-fria", "PALA | Brasa Fria", "Primeva", "a92ac6aba9f345718b68a41067aabc02", .33f, new Color32(49, 48, 51, 255));
                Add("bdf-vigia", "BDF | Vigia", "Boscali", "a92ac6aba9f345718b68a41067aabc03", .44f, new Color32(166, 177, 181, 255));
                Add("pala-estepe", "PALA | Estepe", "Primeva", "a92ac6aba9f345718b68a41067aabc04", .35f, new Color32(105, 112, 78, 255));
            }
            DefaultWing = load("liveries/" + schemes[0].key + "-wing", false, true);
            resources.Add(DefaultWing);
            schemes[0].wing = DefaultWing;
            resources.Add(Resolve(schemes[0]).Texture);

            void Add(string key, string label, string coalition, string guid, float glossiness, Color32 color)
            {
                var livery = ScriptableObject.CreateInstance<LiveryData>();
                resources.Add(livery);
                livery.name = (model != null ? "KR-67" + model + " | " : x2 ? "KR-67-X2 | " : "KRB-67A | ") + label;
                livery.Glossiness = glossiness;
                livery.Colors = new[] { new LiveryData.TextureColor { Color = color, Count = 1 } };
                var scheme = new Scheme {key = key, coalition = coalition, data = livery, owner = this,
                    livery = new AircraftParameters.Livery { name = label, assetReference = new AssetReferenceLiveryData(guid) }};
                locations.Add(guid, new ResourceLocationBase(guid, guid, ProviderId, typeof(LiveryData)) { Data = scheme });
                schemes.Add(scheme);
            }
        }

        // One immutable pair per requested scheme. Resolve on the Unity thread
        // because this also paints the installed coalition sprite into the wing.
        private LiveryData Resolve(Scheme scheme, byte[][] files = null)
        {
            if (scheme.data.Texture && scheme.wing) return scheme.data;
            Texture2D body = null, wing = null;
            try
            {
                body = IfritTexture.Load(directory, "liveries/" + scheme.key + "-body", prefix, false, false, files?[0]);
                if (!scheme.wing)
                {
                    wing = IfritTexture.Load(directory, "liveries/" + scheme.key + "-wing", prefix, false, true, files?[1]);
                    PaintInsignia(wing, ReadInsignia(scheme.insignia), scheme.insignia.name);
                    scheme.wing = wing;
                }
                wings.Add(body,scheme.wing);
                scheme.data.Texture = body;
                return scheme.data;
            }
            catch
            {
                if (body) Object.Destroy(body);
                if (wing) { scheme.wing = null; Object.Destroy(wing); }
                throw;
            }
        }

        internal void Configure(AircraftParameters parameters)
        {
            foreach (var group in schemes.GroupBy(scheme => scheme.coalition))
            {
                var faction = FindCoalition(group.Key);
                var sprite = faction.factionColorLogo;
                if (!sprite) throw new InvalidDataException("A KRB-67A coalition has no native color insignia: " + group.Key);
                foreach (var scheme in group)
                {
                    scheme.livery.faction = faction;
                    scheme.insignia = sprite;
                    if (scheme.wing) PaintInsignia(scheme.wing, ReadInsignia(sprite), sprite.name);
                }
            }

            var providers = Addressables.ResourceManager.ResourceProviders;
            if (!providers.Any(provider => provider.ProviderId == ProviderId))
                providers.Add(new PaintProvider());
            Addressables.AddResourceLocator(locations);
            parameters.liveries = schemes.Select(scheme => scheme.livery).ToList();

            Faction FindCoalition(string name) => parameters.liveries
                .Select(livery => livery.faction)
                .FirstOrDefault(faction => faction && string.Equals(faction.factionName, name, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException("Missing Ifrit livery faction: " + name);
        }

        internal bool TryGetWing(Texture body, out Texture2D wing) => wings.TryGetValue(body, out wing);

        private void PaintInsignia(Texture2D wing, Color[] ink, string insigniaName)
        {
            using (var map = new BinaryReader(IfritRecipe.Resource(insigniaPath)))
            {
                int width = map.ReadInt32(), height = map.ReadInt32(), count = map.ReadInt32();
                if (width != wing.width || height != wing.height || count <= 0 || count > width * height ||
                    map.BaseStream.Length != 12L + 6L * count)
                    throw new InvalidDataException("Invalid KRB-67A insignia projection.");

                int painted = 0;
                for (int i = 0; i < count; i++)
                {
                    int pixel = map.ReadInt32();
                    var color = ink[map.ReadByte() + 256 * map.ReadByte()];
                    if (pixel < 0 || pixel >= width * height)
                        throw new InvalidDataException("KRB-67A insignia projection lies outside the atlas.");
                    if (color.a < .01f) continue;
                    int x = pixel % width, y = pixel / width;
                    wing.SetPixel(x, y, Color.Lerp(wing.GetPixel(x, y), color, color.a * .93f));
                    painted++;
                }
                if (painted < count / 30) throw new InvalidDataException("Native KRB-67A insignia is empty: " + insigniaName);
            }
            wing.Apply(true, true);
        }

        private static Color[] ReadInsignia(Sprite sprite)
        {
            var source = sprite.texture;
            var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0, false);
                var result = new Color[256 * 256];
                var points = sprite.vertices;
                var triangles = sprite.triangles;
                var uv = sprite.uv;
                float size = Mathf.Max(sprite.rect.width, sprite.rect.height);
                var origin = (sprite.pivot - sprite.rect.size * .5f) / size + Vector2.one * .5f;
                for (int i = 0; i < points.Length; i++)
                    points[i] = (points[i] * (sprite.pixelsPerUnit / size) + origin) * 255f;

                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    var ab = points[b] - points[a];
                    var ac = points[c] - points[a];
                    float det = ab.x * ac.y - ab.y * ac.x;
                    if (Mathf.Abs(det) < .001f) continue;
                    var min = Vector2.Min(points[a], Vector2.Min(points[b], points[c]));
                    var max = Vector2.Max(points[a], Vector2.Max(points[b], points[c]));
                    for (int y = Mathf.Max(0, Mathf.CeilToInt(min.y)); y <= Mathf.Min(255, Mathf.FloorToInt(max.y)); y++)
                    for (int x = Mathf.Max(0, Mathf.CeilToInt(min.x)); x <= Mathf.Min(255, Mathf.FloorToInt(max.x)); x++)
                    {
                        var d = new Vector2(x, y) - points[a];
                        float s = (d.x * ac.y - d.y * ac.x) / det;
                        float t = (ab.x * d.y - ab.y * d.x) / det;
                        if (s < 0 || t < 0 || s + t > 1f) continue;
                        var sample = uv[a] * (1f - s - t) + uv[b] * s + uv[c] * t;
                        result[x + 256 * y] = copy.GetPixelBilinear(sample.x, sample.y);
                    }
                }
                return result;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(copy);
            }
        }

        internal void Collect(float now, HashSet<Texture> visible)
        {
            foreach (var s in schemes)
            {
                if (!s.wing || s.wing == DefaultWing) continue;
                if (s.references > 0 || visible.Contains(s.wing)) { s.lastUsed = now; continue; }
                if (now - s.lastUsed < 15f) continue;
                wings.Remove(s.data.Texture);
                Object.Destroy(s.data.Texture);
                Object.Destroy(s.wing);
                s.wing = null;
                s.data.Texture = null;
            }
        }

        private sealed class PaintProvider : ResourceProviderBase
        {
            public override string ProviderId => Krb67aLiveries.ProviderId;
            public override Type GetDefaultType(IResourceLocation location) => typeof(LiveryData);

            public override void Provide(ProvideHandle handle)
            {
                var scheme = (Scheme)handle.Location.Data;
                scheme.references++;
                Task<byte[][]> pending = null;
                bool complete = false;
                bool Finish()
                {
                    if (complete) return true;
                    complete = true;
                    LiveryData data;
                    try
                    {
                        var files = pending == null ? null : pending.GetAwaiter().GetResult();
                        data = scheme.owner.Resolve(scheme, files);
                    }
                    catch (Exception error)
                    {
                        scheme.references--;
                        Debug.LogException(error);
                        handle.Complete<LiveryData>(null, false, error);
                        return true;
                    }
                    handle.Complete(data, true, null);
                    return true;
                }
                if (scheme.data.Texture && scheme.wing) { Finish(); return; }

                // File I/O can run off-thread. Unity texture uploads and the
                // faction sprite stamp must stay on the calling Unity thread.
                string path = Path.Combine(scheme.owner.directory,"liveries",scheme.key);
                pending = Task.Run(() => new[] {IfritTexture.ReadMap(path+"-body.bc7"), IfritRecipe.Bytes(path+"-wing.png")});
                handle.SetWaitForCompletionCallback(Finish);
                Krb67aPlugin.RunPaintLoad(Wait());
                System.Collections.IEnumerator Wait()
                {
                    while (!complete && !pending.IsCompleted) yield return null;
                    if (!complete) Finish();
                }
            }
            public override void Release(IResourceLocation location, object asset)
            {
                var scheme = (Scheme)location.Data;
                if (scheme.references <= 0) return;
                scheme.references--;
                scheme.lastUsed = Time.realtimeSinceStartup;
            }
        }
    }
}
