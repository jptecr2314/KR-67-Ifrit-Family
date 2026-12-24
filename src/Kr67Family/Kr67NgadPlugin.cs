using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using Mirage;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Japensou.NuclearOption.Kr67Family
{
    // Stock raises its deployment event before the ejector consumes the round.
    // Bind once per display and sample the actual remaining count after physics.
    internal sealed class IfritFlareDisplay : MonoBehaviour
    {
        private static readonly Action<WeaponCMStatus> Refresh =
            AccessTools.MethodDelegate<Action<WeaponCMStatus>>(AccessTools.Method(typeof(WeaponCMStatus), "RefreshFlares"));
        private Aircraft aircraft;
        private WeaponCMStatus status;
        private int previous;
        private float next;

        internal static void Bind(WeaponCMStatus __instance, Aircraft __0)
        {
            var binding = __instance.GetComponent<IfritFlareDisplay>();
            var key = __0 && __0.definition ? __0.definition.jsonKey : null;
            switch (key)
            {
                case "Multirole1":
                case "JP_KR67_B": case "JP_KR67_NGAD": case "JP_KR67_U":
                case "JP_KRB67_A": case "JP_KRB67_B": case "JP_KR67_X2":
                case "JP_KR67_Z": case "JP_KR67_EKT":
                    if (!binding) binding = __instance.gameObject.AddComponent<IfritFlareDisplay>();
                    binding.status = __instance;
                    binding.aircraft = __0;
                    binding.previous = -1;
                    binding.next = 0f;
                    binding.enabled = true;
                    break;
                default:
                    if (binding) binding.enabled = false;
                    break;
            }
        }

        private void LateUpdate()
        {
            if (!status || !aircraft || !status.isActiveAndEnabled || Time.unscaledTime < next) return;
            next = Time.unscaledTime + .08f;
            var manager = aircraft.countermeasureManager;
            if (manager == null || !manager.TryGetFlareEjector(out var ejector) || !ejector) return;
            int remaining = ejector.GetAmmo();
            if (previous == remaining) return;
            Refresh(status);
            previous = remaining;
        }
    }
    [BepInPlugin("jp.kr67ifritfamily.ngad", "KR-67 Ifrit Family", "0.2.25")]
    [BepInDependency("com.nikkorap.blueprinter")]
    [BepInDependency("fs20vortexfamily", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("jp.nuclearoption.mercatorvtol", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(IfritFcs, BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Kr67NgadPlugin : BaseUnityPlugin
    {
        public const string Key = "JP_KR67_NGAD";
        internal const string DonorKey = "Multirole1";
        private const string IfritFcs = "Ifrit_KR67.FCS";
        private const int PrefabHash = 0x67670004;
        private static readonly FieldInfo HangarTypes = AccessTools.Field(typeof(Hangar), "availableAircraft");
        private static readonly FieldInfo Damage = AccessTools.Field(typeof(UnitPart), "damageMaterial");
        private static Kr67NgadPlugin instance;
        private AircraftDefinition donor;
        private AircraftDefinition variant;
        private const string DirectoryPath = "Kr67Ngad";

        private void Awake()
        {
            var apply = AccessTools.Method(AccessTools.TypeByName("Blueprinter.PatchRunner"), "ApplyAllOps");
            var hangar = AccessTools.Method(typeof(Hangar), "Awake");
            var livery = AccessTools.Method(typeof(LiveryBehaviour), "SetLivery");
            if (apply == null || hangar == null || livery == null || HangarTypes == null || Damage == null)
            {
                Logger.LogError("The NGAD requires the supported Ifrit and Blueprinter contracts.");
                return;
            }
            instance = this;
            var harmony = new Harmony(Info.Metadata.GUID);
            harmony.Patch(AccessTools.Method(typeof(WeaponCMStatus), "Initialize", new[] { typeof(Aircraft) }),
                postfix: new HarmonyMethod(typeof(IfritFlareDisplay), nameof(IfritFlareDisplay.Bind)));
            Kr67Refueling.Install(harmony, Logger);
            NgadFlightControls.Install(harmony);
#if KR67Z_LAB
            Kr67ZAssist.Install(harmony);
#endif
            NgadFlightModel.Install(harmony);
            NgadMiddleStations.Install(harmony);
            NgadPylonIndicator.Install(harmony);
            ExcludeFromIfritFcs(harmony);
            Kr67VariantMenu.Install(harmony);
            harmony.Patch(AccessTools.Method(typeof(BootHandler), "ProcessBootTitle"),
                postfix: new HarmonyMethod(typeof(Kr67NgadPlugin), nameof(SetMfdTitle)));
            Kr67Vapor.Install(harmony);
            harmony.Patch(apply, postfix: new HarmonyMethod(typeof(Kr67NgadPlugin), nameof(AfterBlueprinter)) { priority = Priority.Last });
            harmony.Patch(hangar, postfix: new HarmonyMethod(typeof(Kr67NgadPlugin), nameof(ExtendHangar)));
            harmony.Patch(AccessTools.Method(typeof(LiveryMetaData), nameof(LiveryMetaData.CheckAircraft)),
                postfix: new HarmonyMethod(typeof(Kr67NgadPlugin), nameof(IncludeIfritLiveries)));
            harmony.Patch(livery, postfix: new HarmonyMethod(typeof(Kr67NgadPlugin), nameof(AfterLivery)));
            IfritVariants.Install(this, harmony);
        }

        // Change the pilot's resolved MFD title only. The Ifrit prefab and shared boot asset stay native.
        private static void SetMfdTitle(Aircraft ___aircraft, ref string ___processedBootTitle)
        {
            if (!___aircraft || ___processedBootTitle == null || !___processedBootTitle.Contains("KRMKA_OS")) return;
            switch (___aircraft.definition?.jsonKey)
            {
                case Key:
                case "JP_KR67_Z":
                case "JP_KR67_B":
                case "JP_KR67_U":
                case "JP_KRB67_A":
                case "JP_KRB67_B":
                case "JP_KR67_EKT":
                case "JP_KR67_X2":
                    ___processedBootTitle = ___processedBootTitle.Replace("KRMKA_OS", "JPTSA_OS")
                        .Replace(".kprfl", ".jprfl").Replace(".kprf1", ".jprf1");
                    break;
            }
        }

        private void ExcludeFromIfritFcs(Harmony harmony)
        {
            if (!Chainloader.PluginInfos.TryGetValue(IfritFcs, out var plugin) || !plugin.Instance)
                return;
            var registry = plugin.Instance.GetType().Assembly.GetType("Ifrit_KR67.FCS.Registry");
            var match = registry == null ? null : AccessTools.Method(registry, "IsF22", new[] { typeof(Aircraft) });
            if (match == null || !match.IsStatic || match.ReturnType != typeof(bool))
            {
                Logger.LogWarning("Could not scope the installed Ifrit FCS to exclude the NGAD.");
                return;
            }
            harmony.Patch(match, prefix: new HarmonyMethod(typeof(Kr67NgadPlugin), nameof(IfritFcsMatch)));
            Logger.LogInfo("The NGAD uses its own flight controls alongside the separate Ifrit FCS.");
        }

        private static bool IfritFcsMatch(Aircraft __0, ref bool __result)
        {
            if (!__0 || !__0.definition || __0.definition.jsonKey != Key)
                return true;
            __result = false;
            return false;
        }

        private static void AfterBlueprinter(Encyclopedia __0)
        {
            if (instance.variant) return;
            try { instance.Register(__0); }
            catch (Exception error) { instance.Logger.LogError(error); }
#if KR67Z_LAB
            if (instance.variant)
            {
                try { Kr67Z.Register(__0, instance.donor); }
                catch (Exception error) { instance.Logger.LogError(error); }
            }
#endif
        }

        private static void IncludeIfritLiveries(LiveryMetaData __instance, AircraftDefinition __0, ref bool __result)
        {
            if (!__result && instance.variant && __0 == instance.variant)
                __result = __instance.CheckAircraft(instance.donor);
#if KR67Z_LAB
            if (!__result && __0 && __0 == Kr67Z.Variant)
                __result = __instance.CheckAircraft(instance.donor);
#endif
        }

        private static void AfterLivery(LiveryBehaviour __instance, LiveryData __0)
        {
            var binding = __instance.GetComponent<NgadWingPalette>();
            if (binding && __0) binding.Apply(__0);
        }

        private void Register(Encyclopedia catalog)
        {
            donor = catalog.aircraft.Single(d => d && d.jsonKey == DonorKey);
            if (Encyclopedia.Lookup.ContainsKey(Key) || catalog.IndexLookup.OfType<UnitDefinition>().Any(d =>
                    d && d.unitPrefab && d.unitPrefab.TryGetComponent<NetworkIdentity>(out var id) && id.PrefabHash == PrefabHash))
                throw new InvalidOperationException("The NGAD key or prefab hash is already in use.");

            var holder = new GameObject("KR-67 NGAD template");
            holder.SetActive(false);
            Object.DontDestroyOnLoad(holder);
            var copy = Object.Instantiate(donor);
            var parameters = Object.Instantiate(donor.aircraftParameters);
            var resources = new List<Object>();
            try
            {
                var prefab = Object.Instantiate(donor.unitPrefab, holder.transform, false);
                var aircraft = prefab.GetComponent<Aircraft>();
                var lodGroup = prefab.GetComponentInChildren<LODGroup>(true);
                if (!aircraft || !lodGroup)
                    throw new InvalidOperationException("The Ifrit prefab has no aircraft or LOD group.");
                Assemble(aircraft, lodGroup, resources);
                NgadMiddleStations.FitPresets(parameters, aircraft.weaponManager);
                copy.name = copy.jsonKey = prefab.name = Key;
                copy.unitName = "KR-67NG Ifrit";
                copy.code = "KR-67NG";
                copy.description = "Experimental tailless Ifrit with split elevons, roll spoilers and thrust vectoring.";
                copy.value = 200f;
                copy.aircraftParameters = parameters;
                parameters.aircraftName = copy.unitName;
                copy.unitPrefab = prefab;
                ((Unit)aircraft).definition = copy;
                prefab.GetComponent<NetworkIdentity>().PrefabHash = PrefabHash;
                prefab.SetActive(true);

                ((INetworkDefinition)copy).LookupIndex = catalog.IndexLookup.Count;
                catalog.IndexLookup.Add(copy);
                Encyclopedia.Lookup.Add(Key, copy);
                catalog.aircraft.Add(copy);
            }
            catch
            {
                if (Encyclopedia.Lookup.TryGetValue(Key, out var registered) && registered == copy)
                    Encyclopedia.Lookup.Remove(Key);
                catalog.IndexLookup.Remove(copy);
                catalog.aircraft.Remove(copy);
                Object.Destroy(holder);
                Object.Destroy(copy);
                Object.Destroy(parameters);
                foreach (var resource in resources) Object.Destroy(resource);
                throw;
            }
            variant = copy;
            foreach (var hangar in Resources.FindObjectsOfTypeAll<Hangar>()) ExtendHangar(hangar);
            Logger.LogInfo("Registered KR-67 NGAD with three visual LODs.");
        }

        private static void ExtendHangar(Hangar __instance)
        {
#if KR67Z_LAB
            if (instance && instance.donor) Kr67Z.Extend(__instance, instance.donor, HangarTypes);
#endif
            if (!instance || !instance.variant || !(HangarTypes.GetValue(__instance) is AircraftDefinition[] allowed) ||
                !allowed.Contains(instance.donor) || allowed.Contains(instance.variant)) return;
            HangarTypes.SetValue(__instance, allowed.Append(instance.variant).ToArray());
        }

        private void Assemble(Aircraft aircraft, LODGroup lodGroup, List<Object> resources)
        {
            var root = aircraft.transform;
            var lods = lodGroup.GetLODs();
            if (lods.Length < 2) throw new InvalidOperationException("The Ifrit has no reduced visual LOD.");
            var parts = aircraft.GetComponentsInChildren<AeroPart>(true).ToDictionary(p => p.name);
            NgadFlightControls.Configure(aircraft);
            NgadFlightModel.Apply(aircraft, parts, DirectoryPath);
            var nozzleVectoring = new[] { "L", "R" }.ToDictionary(side => side,
                side => parts["engine_" + side].GetComponent<NgadNativeVector>());
            FitWingStations(aircraft);
            var sourceRenderers = aircraft.GetComponentsInChildren<MeshRenderer>(true);
            var nativeMaterials = sourceRenderers.SelectMany(r => r.sharedMaterials).Where(m => m)
                .GroupBy(m => m.name).ToDictionary(g => g.Key, g => g.First());
            var removed = new HashSet<Renderer>();
            var replacedNames = new HashSet<string>();
            var added = Enumerable.Range(0, 3).Select(_ => new List<Renderer>()).ToArray();
            var drives = new List<NgadSurface>();
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("The game's URP Lit shader is unavailable.");

            Material Finish(string name, Color tint, float smoothness, float metal = 0)
            {
                var result = new Material(shader) { name = name };
                resources.Add(result);
                result.SetColor("_BaseColor", tint);
                result.SetFloat("_Smoothness", smoothness);
                result.SetFloat("_Metallic", metal);
                return result;
            }

            var interior = Finish("NGAD interior", new Color32(38, 39, 42, 255), .33f);
            var alloy = new Material(nativeMaterials["Multirole1_skin"]) { name = "NGAD nozzle alloy" };
            resources.Add(alloy);
            alloy.SetTexture("_Livery", alloy.GetTexture("_Basecolor"));
            var lenses = new Dictionary<string, Mesh>();

            Material Resolve(string slot)
            {
                switch (slot)
                {
                    case "wingNative": return nativeMaterials["Multirole1_skin"];
                    case "wingInterior": return interior;
                    case "alloy": return alloy;
                    case "navRed":
                    case "navGreen": return null; // Bound to the native switchable lamp below.
                    // The donor LOD shader reads vertex paint. The exported
                    // parts keep their native UVs and use the skin instead.
                    case "nativeSkin": return nativeMaterials["Multirole1_skin"];
                    default: return nativeMaterials[slot];
                }
            }

            using (var file = IfritRecipe.Open(DirectoryPath, "ngad"))
            {
                if (file.ReadUInt32() != 0x32304e4b) throw new InvalidDataException("Unknown NGAD mesh format.");
                var count = file.ReadInt32();
                if (count < 1 || count > 300) throw new InvalidDataException("Invalid NGAD mesh count.");
                for (int i = 0; i < count; i++)
                {
                    var name = ReadString(file);
                    int lod = file.ReadByte();
                    int mode = file.ReadByte();
                    var pivot = ReadVector(file);
                    var drive = ReadVector(file);
                    var amount = file.ReadSingle();
                    var extra = new Vector4(file.ReadSingle(), file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
                    string side = Side(name);
                    var owner = parts[OwnerName(name, side, parts)];
                    var parent = owner.transform;
                    if (name.StartsWith("nozzle_upper_", StringComparison.Ordinal) || name.StartsWith("nozzle_lower_", StringComparison.Ordinal))
                    {
                        parent = parent.Find(name);
                        if (!parent) throw new InvalidOperationException("No native nozzle hinge for " + name);
                    }
                    else if (name.StartsWith("Bocal | aleta lateral ", StringComparison.Ordinal))
                    {
                        parent = nozzleVectoring[side].LateralLeafGuide;
                    }
                    else if (name.StartsWith("Bocal | mancal lateral ", StringComparison.Ordinal))
                    {
                        parent = nozzleVectoring[side].LateralCarrier;
                    }
                    // The legacy guide boxes have no matching motion in the reduced LODs.
                    bool lamp = name == "navlight_L" || name == "navlight_R";
                    bool skip = (lamp && lod != 0) ||
                        (name.StartsWith("NGAD leading slat ", StringComparison.Ordinal) && name.Contains(" | guide "));
                    int vertices = file.ReadInt32();
                    if (vertices < 3 || vertices > 200000) throw new InvalidDataException("Invalid vertex count in " + name);
                    var points = new Vector3[vertices];
                    var normals = new Vector3[vertices];
                    var uv = new Vector2[vertices];
                    var markedUv = new Vector2[vertices];
                    bool hasAlternate = false;
                    var weights = mode == 1 ? new BoneWeight[vertices] : null;
                    for (int v = 0; v < vertices; v++)
                    {
                        points[v] = ReadVector(file);
                        normals[v] = ReadVector(file);
                        uv[v] = new Vector2(file.ReadSingle(), file.ReadSingle());
                        float fixedWeight = Mathf.Clamp01(file.ReadSingle());
                        markedUv[v] = new Vector2(file.ReadSingle(), file.ReadSingle());
                        hasAlternate |= markedUv[v] != uv[v];
                        if (weights != null) weights[v] = new BoneWeight
                            { boneIndex0 = 0, boneIndex1 = 1, weight0 = fixedWeight, weight1 = 1f - fixedWeight };
                    }
                    if (skip)
                    {
                        int slots = file.ReadInt32();
                        for (int j = 0; j < slots; j++)
                        {
                            ReadString(file);
                            int indices = file.ReadInt32();
                            if (indices < 0) throw new InvalidDataException(name);
                            file.BaseStream.Seek(4L * indices, SeekOrigin.Current);
                        }
                        continue;
                    }
                    var mesh = new Mesh { name = "NGAD | " + name + " | LOD" + lod };
                    resources.Add(mesh);
                    mesh.indexFormat = vertices > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                    mesh.vertices = points;
                    mesh.normals = normals;
                    var materials = new Material[file.ReadInt32()];
                    mesh.subMeshCount = materials.Length;
                    int wingSlot = -1;
                    for (int slot = 0; slot < materials.Length; slot++)
                    {
                        string material = ReadString(file);
                        materials[slot] = Resolve(material);
                        if (material == "wingNative") wingSlot = slot;
                        var triangles = new int[file.ReadInt32()];
                        for (int j = 0; j < triangles.Length; j++) triangles[j] = file.ReadInt32();
                        mesh.SetTriangles(triangles, slot, false);
                    }
                    mesh.uv = uv;
                    mesh.RecalculateBounds();
                    mesh.RecalculateTangents();
                    if (lamp)
                    {
                        lenses.Add(name, mesh);
                        replacedNames.Add(name);
                        continue;
                    }

                    var node = new GameObject(mesh.name);
                    node.layer = owner.gameObject.layer;
                    node.transform.SetParent(parent, false);
                    node.transform.SetPositionAndRotation(root.position, root.rotation);
                    Renderer renderer;
                    var animated = node.transform;
                    if (mode == 2)
                    {
                        BindSlat(mesh, points, normals);
                        var skin = node.AddComponent<SkinnedMeshRenderer>();
                        skin.sharedMesh = mesh;
                        skin.rootBone = node.transform;
                        var bounds = mesh.bounds;
                        bounds.Expand(.35f);
                        skin.localBounds = bounds;
                        renderer = skin;
                    }
                    else if (mode == 1)
                    {
                        animated = new GameObject("Panel pivot").transform;
                        animated.SetParent(node.transform, false);
                        animated.localPosition = pivot;
                        mesh.bindposes = new[] { Matrix4x4.identity, Matrix4x4.Translate(-pivot) };
                        mesh.boneWeights = weights;
                        var skinned = node.AddComponent<SkinnedMeshRenderer>();
                        skinned.sharedMesh = mesh;
                        skinned.bones = new[] { node.transform, animated };
                        skinned.rootBone = node.transform;
                        var sweptBounds = mesh.bounds;
                        sweptBounds.Expand(2f);
                        skinned.localBounds = sweptBounds;
                        renderer = skinned;
                    }
                    else
                    {
                        node.AddComponent<MeshFilter>().sharedMesh = mesh;
                        renderer = node.AddComponent<MeshRenderer>();
                    }
                    renderer.sharedMaterials = materials;
                    added[lod].Add(renderer);
                    if (wingSlot >= 0)
                    {
                        // The four shipped liveries mark opposite wings above and below.
                        // Keep the author's independent left/right UVs for external skins.
                        Mesh markedMesh = mesh;
                        if (hasAlternate)
                        {
                            markedMesh = Object.Instantiate(mesh);
                            resources.Add(markedMesh);
                            markedMesh.uv = markedUv;
                            markedMesh.RecalculateTangents();
                        }
                        var palette = aircraft.GetComponent<NgadWingPalette>() ?? aircraft.gameObject.AddComponent<NgadWingPalette>();
                        var binding = node.AddComponent<NgadWingPaint>();
                        binding.SetUp(renderer, wingSlot, mesh, markedMesh);
                        palette.Add(binding);
                    }
                    if (mode != 0)
                    {
                        var surface = node.AddComponent<NgadSurface>();
                        surface.SetUp(animated, mode, name, side, pivot, drive, amount, extra);
                        drives.Add(surface);
                    }
                    if (parts.ContainsKey(name) || name.StartsWith("nozzle_", StringComparison.Ordinal))
                        replacedNames.Add(name);
                }
                if (file.BaseStream.Position != file.BaseStream.Length) throw new InvalidDataException("Trailing NGAD mesh data.");
            }

            foreach (var renderer in sourceRenderers)
            {
                var owner = renderer.GetComponentInParent<AeroPart>(true);
                string name = renderer.name;
                if (replacedNames.Contains(name) ||
                    (owner && replacedNames.Contains(owner.name) && name.EndsWith("_LOD1", StringComparison.Ordinal)) ||
                    (owner && IsOldWing(owner.name) && !name.StartsWith("pylon_", StringComparison.Ordinal)))
                {
                    renderer.enabled = false;
                    removed.Add(renderer);
                }
            }

            BindNavLights(aircraft, lenses, added);
            var newLevels = new LOD[3];
            var middlePylons = NgadMiddleStations.Add(aircraft, parts);
            for (int i = 0; i < newLevels.Length; i++)
            {
                added[i].AddRange(middlePylons);
                var stock = lods[Math.Min(i, 1)];
                float close = lods[0].screenRelativeTransitionHeight;
                float far = Mathf.Min(lods[1].screenRelativeTransitionHeight, close * .5f);
                float height = i == 0 ? close : i == 1 ? (close + far) * .5f : far;
                newLevels[i] = new LOD(height, stock.renderers.Where(r => r && !removed.Contains(r)).Concat(added[i]).ToArray());
            }
            lodGroup.SetLODs(newLevels);
            lodGroup.RecalculateBounds();
            var bindings = aircraft.gameObject.AddComponent<NgadAnimation>();
            bindings.SetUp(aircraft, drives.ToArray(),
                new[] { parts["wing1_L"].GetComponent<HighLiftDevice>(), parts["wing1_R"].GetComponent<HighLiftDevice>() },
                new[] { parts["flap_L"].GetComponent<ControlSurface>(), parts["flap_R"].GetComponent<ControlSurface>(),
                    parts["aileron_L"].GetComponent<ControlSurface>(), parts["aileron_R"].GetComponent<ControlSurface>() },
                new[] { parts["engine_L"].GetComponent<Turbojet>(), parts["engine_R"].GetComponent<Turbojet>() },
                new[] { parts["wing2_L"].GetComponent<NgadWingSpoiler>(), parts["wing2_R"].GetComponent<NgadWingSpoiler>() });

            foreach (var group in added.SelectMany(renderers => renderers).GroupBy(r => r.GetComponentInParent<AeroPart>(true)))
            {
                var owner = group.Key;
                var old = (DamageMaterial)Damage.GetValue(owner) ?? new DamageMaterial();
                // DamageMaterial belongs to the prefab. Give each clone a separate renderer list.
                var members = old.renderers ?? new List<Renderer>();
                var kept = members.Select((r, idx) => new { r, idx }).Where(x => x.r && !removed.Contains(x.r)).ToArray();
                var newRenderers = group.Distinct().Where(r => r.sharedMaterials.Any(m => m == nativeMaterials["Multirole1_skin"] || m == nativeMaterials["LOD"])).ToArray();
                var value = new DamageMaterial
                {
                    renderers = kept.Select(x => x.r).Concat(newRenderers).ToList(),
                    indices = kept.Select(x => old.indices != null && old.indices.Length > x.idx ? old.indices[x.idx] : (byte)0)
                        .Concat(newRenderers.Select(r => (byte)Array.FindIndex(r.sharedMaterials, m => m == nativeMaterials["Multirole1_skin"] || m == nativeMaterials["LOD"]))).ToArray()
                };
                Damage.SetValue(owner, value);
            }
            Logger.LogInfo($"NGAD template: {string.Join("/", added.Select(l => l.Count))} authored renderers, {removed.Count} donor renderers replaced.");
        }

        private static void FitWingStations(Aircraft aircraft)
        {
            // Offsets in aircraft coordinates, measured against the underside
            // of the fixed wing at all three LODs. Move the native carrier
            // with its mount, collision geometry and damage attachment.
            var inner = new Vector3(-.383f, -.016f, -.55f);
            var outer = new Vector3(.164f, .05f, -2.17f);
            var root = aircraft.transform;
            var mounts = aircraft.weaponManager.hardpointSets.SelectMany(set => set.hardpoints).ToArray();
            foreach (string side in new[] { "L", "R" })
            {
                float mirror = side == "L" ? -1f : 1f;
                for (int i = 1; i <= 2; i++)
                {
                    var mount = mounts.Single(point => point.Pylon && point.Pylon.name == "pylon_" + side + i);
                    var pylon = mount.Pylon.transform;
                    if (!mount.transform || !mount.transform.IsChildOf(pylon))
                        throw new InvalidOperationException("Unexpected hardpoint hierarchy for " + pylon.name);
                    Vector3 offset = i == 1 ? inner : outer;
                    offset.x *= mirror;
                    Vector3 move = root.TransformVector(offset);
                    pylon.position += move;
                    if (mount.Plug && !mount.Plug.transform.IsChildOf(pylon))
                        mount.Plug.transform.position += move;
                }
            }
        }

        // All three meshes share the same swept seam, but the legacy export stores
        // a root-relative translation in LOD0 and no slat animation in LOD1/2.
        private static void BindSlat(Mesh mesh, Vector3[] points, Vector3[] normals)
        {
            Vector3 Seam(float x)
            {
                float rear = points.Where(p => Mathf.Abs(p.x - x) < .0001f).Min(p => p.z);
                return new Vector3(x, 0f, rear);
            }
            var pivot = Seam(mesh.bounds.min.x);
            var axis = Seam(mesh.bounds.max.x) - pivot;
            if (axis.x < .001f) throw new InvalidDataException("Missing NG slat span.");
            // Shear normal to the swept seam. Both rear lips stay seated and
            // the thin end-cap triangles stay planar throughout deployment.
            var slope = Vector3.Cross(axis, Vector3.up).normalized * Mathf.Sin(12.7f * Mathf.Deg2Rad);
            var delta = new Vector3[points.Length];
            var normalDelta = new Vector3[points.Length];
            var tangentDelta = new Vector3[points.Length];
            var tangents = mesh.tangents;
            for (int i = 0; i < points.Length; i++)
            {
                delta[i] = Vector3.down * Vector3.Dot(slope, points[i] - pivot);
                // Inverse transpose for normals, direct transform for tangents.
                normalDelta[i] = slope * normals[i].y;
                tangentDelta[i] = Vector3.down * Vector3.Dot(slope, tangents[i]);
            }
            mesh.AddBlendShapeFrame("Slat deployment", 100f, delta, normalDelta, tangentDelta);
        }

        private static void BindNavLights(Aircraft aircraft, Dictionary<string, Mesh> lenses, List<Renderer>[] levels)
        {
            var nav = aircraft.GetComponentInChildren<NavLights>(true);
            var entries = (Array)AccessTools.Field(typeof(NavLights), "navLights").GetValue(nav);
            foreach (var entry in entries)
            {
                var type = entry.GetType();
                var lamp = (Renderer)AccessTools.Field(type, "renderer").GetValue(entry);
                if (!lamp || !lenses.TryGetValue(lamp.name, out var lens)) continue;
                // Reuse the native renderer, material, part ownership and light switch.
                // Only the NG mesh is recentered. Never edit the shared Ifrit mesh.
                var center = lens.bounds.center;
                lens.vertices = lens.vertices.Select(v => v - center).ToArray();
                lens.RecalculateBounds();
                var frame = lamp.transform;
                frame.SetPositionAndRotation(aircraft.transform.TransformPoint(center), aircraft.transform.rotation);
                frame.localScale = Vector3.one;
                lamp.GetComponent<MeshFilter>().sharedMesh = lens;
                foreach (var effect in (GameObject[])AccessTools.Field(type, "objects").GetValue(entry) ?? Array.Empty<GameObject>())
                    if (effect) effect.transform.position = frame.position;
                lamp.enabled = true;
                foreach (var level in levels) level.Add(lamp);
                lenses.Remove(lamp.name);
            }
            if (lenses.Count != 0) throw new InvalidOperationException("Missing Ifrit navigation light binding.");
        }

        private static bool IsOldWing(string name)
        {
            return new[] { "wing1_", "wing2_", "wingtip_", "aileron_", "flap_", "elevator_" }
                .Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal));
        }

        private static string Side(string name)
        {
            if (name.StartsWith("NGAD L ", StringComparison.Ordinal) || name.StartsWith("NGAD leading slat L-", StringComparison.Ordinal) ||
                name.EndsWith("L", StringComparison.Ordinal)) return "L";
            return "R";
        }

        private static string OwnerName(string name, string side, Dictionary<string, AeroPart> parts)
        {
            if (parts.ContainsKey(name)) return name;
            if (name.StartsWith("nozzle_", StringComparison.Ordinal) || name.StartsWith("Bocal | ", StringComparison.Ordinal))
                return "nozzle_" + side;
            if (name.StartsWith("navlight_", StringComparison.Ordinal)) return "wingtip_" + side;
            if (name.StartsWith("NGAD " + side + " inner", StringComparison.Ordinal)) return "flap_" + side;
            if (name.StartsWith("NGAD " + side + " outer", StringComparison.Ordinal)) return "aileron_" + side;
            if (name == "NGAD " + side + " spoiler") return "wing2_" + side;
            return "wing1_" + side;
        }

        private static string ReadString(BinaryReader reader) => Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadUInt16()));
        private static Vector3 ReadVector(BinaryReader reader) => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
    }

    public sealed class NgadWingPalette : MonoBehaviour
    {
        [SerializeField] private NgadWingPaint[] targets = Array.Empty<NgadWingPaint>();

        internal void Add(NgadWingPaint target) => targets = targets.Append(target).ToArray();

        internal void Apply(LiveryData paint)
        {
            bool bilateral = paint.Texture && StockTextures.Contains(paint.Texture.name)
                && GetComponent<Aircraft>().NetworkLiveryKey.Type == LiveryKey.KeyType.Builtin;
            foreach (var target in targets) if (target) target.Select(bilateral, paint);
        }

        private static readonly HashSet<string> StockTextures = new HashSet<string>
        {
            "multirole1_livery_BDF_gray_b", "multirole1_livery_BDF_navy_b",
            "multirole1_livery_PALA_black_b", "multirole1_livery_PALA_navy_b"
        };
    }

    public sealed class NgadWingPaint : MonoBehaviour
    {
        [SerializeField] private MeshFilter filter;
        [SerializeField] private SkinnedMeshRenderer skinned;
        [SerializeField] private Mesh original, bilateral;

        [SerializeField] private Renderer surface;
        [SerializeField] private int slot;
        private MaterialPropertyBlock block;

        internal void SetUp(Renderer renderer, int paintSlot, Mesh nativeUv, Mesh markedUv)
        {
            surface = renderer;
            slot = paintSlot;
            original = nativeUv;
            bilateral = markedUv;
            skinned = renderer as SkinnedMeshRenderer;
            filter = renderer.GetComponent<MeshFilter>();
        }

        internal void Select(bool stock, LiveryData paint)
        {
            block = block ?? new MaterialPropertyBlock();
            surface.GetPropertyBlock(block, slot);
            block.SetTexture("_Livery", paint.Texture);
            block.SetFloat("_Glossiness", paint.Glossiness);
            surface.SetPropertyBlock(block, slot);
            var mesh = stock ? bilateral : original;
            if (skinned) skinned.sharedMesh = mesh;
            else if (filter) filter.sharedMesh = mesh;
        }
    }

    public sealed class NgadAnimation : MonoBehaviour
    {
        private static readonly FieldInfo SlatPosition = AccessTools.Field(typeof(HighLiftDevice), "position");
        [SerializeField] private Aircraft aircraft;
        [SerializeField] private NgadSurface[] surfaces;
        [SerializeField] private HighLiftDevice[] slats;
        [SerializeField] private ControlSurface[] flaps;
        [SerializeField] private Turbojet[] jets;
        [SerializeField] private NgadWingSpoiler[] spoilers;
        private readonly float[] slat = new float[2];
        [SerializeField] private NgadTrailingControl[] trailing;
        private readonly float[] split = new float[4];
        private readonly float[] common = new float[4];

        internal void SetUp(Aircraft target, NgadSurface[] moving, HighLiftDevice[] leading,
            ControlSurface[] trailing, Turbojet[] engines, NgadWingSpoiler[] wingSpoilers)
        {
            aircraft = target;
            surfaces = moving;
            slats = leading;
            flaps = trailing;
            this.trailing = trailing.Select(panel => panel.GetComponent<NgadTrailingControl>()).ToArray();
            jets = engines;
            spoilers = wingSpoilers;
            if (spoilers.Any(panel => !panel) || moving.Count(panel => panel.IsSpoiler) != 6)
                throw new InvalidDataException("Both NGAD foil spoilers must be bound to a wing.");
        }

        private void LateUpdate()
        {
            if (!aircraft || aircraft.GetInputs() == null) return;
            for (int i = 0; i < slat.Length; i++)
                slat[i] = SlatPosition != null && slats[i] ? Mathf.Clamp01((float)SlatPosition.GetValue(slats[i])) : 0f;
            for (int i = 0; i < split.Length; i++)
            {
                split[i] = flaps[i] ? NgadTrailingControl.Opening(flaps[i]) : 0f;
                common[i] = trailing[i] ? trailing[i].CommonAngle : 0f;
            }
            foreach (var surface in surfaces)
            {
                if (!surface || !surface.isActiveAndEnabled) continue;
                int side = surface.Side;
                float yaw = jets[side] ? -NgadNativeVector.Angles(jets[side]).y / NgadNativeVector.MaxYaw : 0f;
                surface.SetPose(common[surface.SplitIndex], split[surface.SplitIndex], slat[side], yaw, spoilers[side].Opening);
            }
        }
    }

    public sealed class NgadSurface : MonoBehaviour
    {
        [SerializeField] private Transform animated;
        [SerializeField] private SkinnedMeshRenderer slatSkin;
        [SerializeField] private int mode, side;
        [SerializeField] private bool outer, upper;
        [SerializeField] private Vector3 neutral, pivot, drive;
        [SerializeField] private Quaternion neutralRotation;
        [SerializeField] private float amount;
        [SerializeField] private Vector4 extra;
        public int Side => side;
        public int SplitIndex => side + (outer ? 2 : 0);
        internal bool IsSpoiler => mode == 4;

        internal void SetUp(Transform target, int motion, string name, string wingSide, Vector3 hinge, Vector3 control, float degrees, Vector4 data)
        {
            animated = target;
            mode = motion;
            if (mode == 2) slatSkin = target.GetComponent<SkinnedMeshRenderer>();
            side = wingSide == "L" ? 0 : 1;
            outer = name.Contains(" outer ");
            upper = name.EndsWith("upper", StringComparison.Ordinal);
            pivot = hinge;
            drive = control;
            amount = degrees;
            extra = data;
            neutral = target.localPosition;
            neutralRotation = target.localRotation;
        }

        public void SetPose(float common, float split, float slat, float yaw, float spoiler)
        {
            if (mode == 1)
            {
                float sign = side == 0 ? -1f : 1f;
                float travel = Mathf.Abs(common) + split;
                animated.localPosition = neutral - Vector3.forward * (.0029f * Mathf.Max(0, travel - 1f));
                animated.localRotation = Quaternion.AngleAxis(sign * (common + (upper ? -split : split)), drive);
                return;
            }

            if (mode == 2)
            {
                slatSkin.SetBlendShapeWeight(0, Mathf.Clamp01(slat) * 100f);
                return;
            }
            var rotation = Quaternion.AngleAxis(amount * (mode == 4 ? spoiler : Mathf.Clamp01(extra.x > .5f ? yaw : -yaw)), drive);
            animated.localPosition = neutral + neutralRotation * (pivot - rotation * pivot);
            animated.localRotation = neutralRotation * rotation;
        }
    }
}

