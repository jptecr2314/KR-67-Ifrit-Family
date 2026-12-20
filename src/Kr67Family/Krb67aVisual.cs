using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Japensou.NuclearOption.Kr67Family
{
    internal static class Krb67aVisual
    {
        private static readonly AccessTools.FieldRef<UnitPart, DamageMaterial> Damage =
            AccessTools.FieldRefAccess<UnitPart, DamageMaterial>("damageMaterial");

        internal static Krb67aPaint Assemble(Aircraft aircraft, BinaryReader file, string directory, List<Object> resources, float loadLimit,
            Krb67aPaint sharedPaint = null)
        {
            if (file.ReadUInt32() != 0x3230414b) throw new InvalidDataException("Unknown KRB-67A mesh format.");
            var count = ReadCount(file, 400);
            var root = aircraft.transform;
            var parts = aircraft.GetComponentsInChildren<AeroPart>(true).ToDictionary(p => p.name);
            var native = aircraft.GetComponentsInChildren<MeshRenderer>(true);
            var stock = native.GroupBy(r => r.name).ToDictionary(g => g.Key, g => g.First());
            var nativeMaterials = native.SelectMany(r => r.sharedMaterials).Where(m => m)
                .GroupBy(m => m.name).ToDictionary(g => g.Key, g => g.First());
            var paint = sharedPaint ?? new Krb67aPaint(directory, nativeMaterials["Multirole1_skin"], resources);
            var structure = nativeMaterials["aircraft_structure"];
            var edge = new Material(nativeMaterials["Matte_black"]) { name="KRB-67A | wing edge finish" };
            edge.SetColor("_BaseColor",new Color(.063f,.073f,.082f,1));
            edge.SetFloat("_Smoothness",.28f);
            resources.Add(edge);
            var mountMaterial = stock["pylon_L1"].sharedMaterial;
            var tipMaterial = Encyclopedia.WeaponLookup["AAM2_single"].prefab.GetComponentsInChildren<MeshRenderer>(true)
                .First(r => r.name.StartsWith("pylon", StringComparison.OrdinalIgnoreCase)).sharedMaterial;
            Material Resolve(string slot) => slot == "wing" ? paint.Skin : slot == "pylon" ? mountMaterial :
                slot == "rail" ? tipMaterial : slot == "edge" ? edge :
                nativeMaterials.TryGetValue(slot, out var material) ? material : structure;

            var changed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var added = Enumerable.Range(0, 3).Select(_ => new List<Renderer>()).ToArray();
            var painted = new Dictionary<AeroPart, List<(Renderer renderer, byte slot)>>();
            var stations = new List<(string name, AeroPart owner, Renderer renderer, Vector3 datum)>();
            var pylonFit = new Krb67aPylonFit();
            var mainWheels = aircraft.GetComponentsInChildren<LandingGear>(true).Where(g =>
                g.name == "gear_L_sprung" || g.name == "gear_R_sprung").ToDictionary(g => g.name);
            var actuators = new[] { "L", "R" }.ToDictionary(side=>side,side=>Krb67aWingActuator.Bind(
                aircraft,parts["flap_"+side].GetComponent<ControlSurface>(),parts["aileron_"+side].GetComponent<ControlSurface>(),
                mainWheels["gear_"+side+"_sprung"],side=="R"?1f:-1f));
            for (int index = 0; index < count; index++)
            {
                string name = ReadString(file), ownerName = ReadString(file), replace = ReadString(file);
                int lod = file.ReadByte(), kind = file.ReadByte(), poseCount = file.ReadByte();
                if (lod > 2 || kind > 3 || (poseCount != 0 && poseCount != 5)) throw new InvalidDataException("Invalid KRB-67A renderer header.");
                Vector3 pivot = ReadVector(file), datum = ReadVector(file);
                var shifts = new Vector3[poseCount];
                var poses = new Quaternion[poseCount];
                for (int j = 0; j < poseCount; j++)
                {
                    shifts[j] = ReadVector(file);
                    poses[j] = new Quaternion(file.ReadSingle(), file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
                }
                bool reused = replace.Length != 0;
                Renderer renderer = reused ? stock[replace] : null;
                var owner = reused ? renderer.GetComponentInParent<AeroPart>(true) : parts[ownerName];
                var rest = reused ? renderer.transform : owner.transform;
                Vector3 offset = poseCount != 0 ? pivot : Vector3.zero;
                var local = reused ? rest.worldToLocalMatrix * root.localToWorldMatrix : Matrix4x4.Translate(-offset);
                Mesh mesh = null;
                Material[] materials;
                int paintIndex = -1;
                long start = file.BaseStream.Position;
                if (kind == 2)
                {
                    if (file.ReadInt32()!=0) throw new InvalidDataException("Expected native carrier");
                    materials = new[] { mountMaterial };
                }
                else if (sharedPaint != null && paint.Parts.TryGetValue(index, out var item) &&
                         item.geometry && item.geometry.name == name && item.frame == local)
                {
                    file.BaseStream.Position = start + item.size;
                    mesh = item.geometry;
                    materials = Array.ConvertAll(item.slots, Resolve);
                    paintIndex = item.paint;
                }
                else
                {
                    var labels = new List<string>();
                    mesh = ReadMesh(file, name, local, label => { labels.Add(label); return Resolve(label); },
                        out materials, out paintIndex);
                    resources.Add(mesh);
                    if (sharedPaint == null)
                        paint.Parts.Add(index,(mesh,labels.ToArray(),paintIndex,file.BaseStream.Position-start,local));
                }
                if (reused)
                {
                    changed.Add(replace);
                    renderer.GetComponent<MeshFilter>().sharedMesh = mesh;
                }
                else
                {
                    var node = new GameObject(name + " | LOD" + lod) { layer = owner.gameObject.layer };
                    node.transform.SetParent(owner.transform, false);
                    node.transform.SetPositionAndRotation(root.TransformPoint(offset), root.rotation);
                    if (kind != 2 && mesh.blendShapeCount != 0)
                    {
                        var skin = node.AddComponent<SkinnedMeshRenderer>();
                        skin.sharedMesh = mesh;
                        skin.rootBone = node.transform;
                        var sweptBounds = mesh.bounds;
                        sweptBounds.Expand(.35f);
                        skin.localBounds = sweptBounds;
                        renderer = skin;
                    }
                    else
                    {
                        var filter = node.AddComponent<MeshFilter>();
                        if (kind!=2) filter.sharedMesh = mesh;
                        renderer = node.AddComponent<MeshRenderer>();
                    }
                    if (poseCount != 0)
                    {
                        var moving = node.AddComponent<Krb67aMotion>();
                        string side=owner.name.Substring(owner.name.Length-1);
                        moving.Configure(owner,parts["wing1_"+side].GetComponent<HighLiftDevice>(),actuators[side],shifts,poses,renderer as SkinnedMeshRenderer);
                    }
                }
                renderer.sharedMaterials = materials;
                if (reused || kind >= 2) foreach (var level in added) level.Add(renderer);
                else added[lod].Add(renderer);
                if (kind >= 2)
                {
                    renderer.enabled = false;
                    stations.Add((name, owner, renderer, datum));
                    if (kind==2)
                    {
                        if (!painted.TryGetValue(owner,out var pylonSlots)) painted[owner]=pylonSlots=new List<(Renderer,byte)>();
                        pylonSlots.Add((renderer,0));
                    }
                }
                if (paintIndex >= 0 && !reused)
                {
                    renderer.gameObject.AddComponent<Krb67aPaintSlot>().Configure(renderer, paintIndex);
                    if (!painted.TryGetValue(owner, out var slots)) painted[owner] = slots = new List<(Renderer, byte)>();
                    slots.Add((renderer, checked((byte)paintIndex)));
                }
            }

            int hulls = ReadCount(file, 24);
            for (int i = 0; i < hulls; i++)
            {
                var owner = parts[ReadString(file)];
                var collider = owner.GetComponent<MeshCollider>();
                if (!collider || !collider.convex) throw new InvalidDataException("KRB-67A: nonconvex donor collider on " + owner.name);
                var local = owner.transform.worldToLocalMatrix * root.localToWorldMatrix;
                var vertices = new Vector3[ReadCount(file, 128)];
                var triangles = new int[ReadCount(file, 255 * 3)];
                for (int j = 0; j < vertices.Length; j++) vertices[j] = local.MultiplyPoint3x4(ReadVector(file));
                for (int j = 0; j < triangles.Length; j++) triangles[j] = ReadIndex(file, vertices.Length);
                var hull = new Mesh { name = "KRB-67A collision | " + owner.name, vertices = vertices, triangles = triangles };
                hull.RecalculateBounds();
                collider.sharedMesh = hull;
                resources.Add(hull);
            }
            if (file.BaseStream.Position != file.BaseStream.Length) throw new InvalidDataException("Trailing KRB-67A mesh data.");

            var lamps = Krb67aTipEffects.Fit(aircraft, parts, added[0]);
            var removed = new HashSet<Renderer>();
            foreach (var renderer in native)
            {
                var owner = renderer.GetComponentInParent<AeroPart>(true);
                bool oldWing = owner && new[] { "wing1_", "wing2_", "wingtip_", "aileron_", "flap_" }
                    .Any(prefix => owner.name.StartsWith(prefix, StringComparison.Ordinal));
                bool oldLod = renderer.name.EndsWith("_LOD1", StringComparison.Ordinal) && changed.Contains(renderer.name.Substring(0, renderer.name.Length - 5));
                if ((oldWing && !lamps.Contains(renderer)) || oldLod)
                {
                    renderer.enabled = false;
                    removed.Add(renderer);
                }
            }

            var group = aircraft.GetComponentInChildren<LODGroup>(true);
            var lods = group.GetLODs();
            if (lods.Length != 3) throw new InvalidOperationException("KRB-67A expects three native Ifrit LOD entries.");
            var previousLodRenderers = lods.SelectMany(level=>level.renderers).Where(renderer=>renderer).Distinct().ToArray();
            // The stock reduced fuselage uses baked vertex colors. Retain its
            // intact, livery-aware shell while reducing the authored wing.
            var nativeClose = lods[0].renderers;
            for (int lod = 0; lod < lods.Length; lod++)
                lods[lod].renderers = nativeClose.Where(r => r && !removed.Contains(r))
                    .Concat(added[lod]).Concat(lamps).Distinct().ToArray();
            var retainedLodRenderers = new HashSet<Renderer>(lods.SelectMany(level=>level.renderers));
            foreach (var retired in previousLodRenderers)
                if (!retainedLodRenderers.Contains(retired)) retired.enabled=false;
            group.SetLODs(lods);
            group.RecalculateBounds();

            foreach (var part in parts.Values)
            {
                var source = Damage(part);
                var retained = new List<(Renderer renderer, byte slot)>();
                if (source?.renderers != null)
                    for (int i = 0; i < source.renderers.Count; i++)
                        if (source.renderers[i] && !removed.Contains(source.renderers[i]))
                            retained.Add((source.renderers[i], source.indices != null && i < source.indices.Length ? source.indices[i] : (byte)0));
                if (painted.TryGetValue(part, out var members)) retained.AddRange(members);
                Damage(part) = new DamageMaterial { renderers = retained.Select(row => row.renderer).ToList(), indices = retained.Select(row => row.slot).ToArray() };
            }
            var stockStations = Krb67aStores.Configure(aircraft, stations, pylonFit);
            Krb67aStructure.Configure(aircraft,stockStations,loadLimit);
            return paint;
        }

        internal static IEnumerable<Krb67aPaintSlot> PaintSlots(Aircraft aircraft) =>
            aircraft.GetAllParts().Where(part => part && !part.IsDetached())
                .SelectMany(part => (IEnumerable<Renderer>)Damage(part)?.renderers ?? Enumerable.Empty<Renderer>())
                .Where(renderer => renderer).Distinct()
                .Select(renderer => renderer.GetComponent<Krb67aPaintSlot>()).Where(slot => slot);

        private static Mesh ReadMesh(BinaryReader file, string name, Matrix4x4 local, Func<string, Material> resolve,
            out Material[] materials, out int paintSlot)
        {
            int count = ReadCount(file, 120000);
            var points = new Vector3[count];
            var normals = new Vector3[count];
            var texels = new Vector2[count];
            var displacement = new Vector3[count];
            bool deforms = false;
            var normalMatrix = local.inverse.transpose;
            for (int i = 0; i < count; i++)
            {
                points[i] = local.MultiplyPoint3x4(ReadVector(file));
                normals[i] = normalMatrix.MultiplyVector(ReadVector(file)).normalized;
                texels[i] = new Vector2(file.ReadSingle(), file.ReadSingle());
                displacement[i] = local.MultiplyVector(ReadVector(file));
                deforms |= displacement[i].sqrMagnitude > 1e-12f;
            }
            var mesh = new Mesh { name = name, indexFormat = count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16,
                vertices = points, normals = normals, uv = texels };
            materials = new Material[file.ReadUInt16()];
            if (materials.Length == 0 || materials.Length > 24) throw new InvalidDataException("Invalid KRB-67A materials.");
            mesh.subMeshCount = materials.Length;
            paintSlot = -1;
            for (int i = 0; i < materials.Length; i++)
            {
                var slot = ReadString(file);
                if (slot == "wing") paintSlot = i;
                materials[i] = resolve(slot);
                var triangles = new int[ReadCount(file, 500000)];
                for (int j = 0; j < triangles.Length; j++) triangles[j] = ReadIndex(file, count);
                mesh.SetTriangles(triangles, i, false);
            }
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            if (deforms) mesh.AddBlendShapeFrame("Slat deployment", 100, displacement, null, null);
            return mesh;
        }

        private static int ReadCount(BinaryReader file, int max)
        {
            int count = file.ReadInt32();
            if (count < 1 || count > max) throw new InvalidDataException("Invalid KRB-67A record count: " + count);
            return count;
        }

        private static int ReadIndex(BinaryReader file, int count)
        {
            int index = file.ReadInt32();
            if (index < 0 || index >= count) throw new InvalidDataException("Invalid KRB-67A triangle index.");
            return index;
        }

        private static string ReadString(BinaryReader reader) => Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadUInt16()));
        private static Vector3 ReadVector(BinaryReader reader) => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
    }

    public sealed class Krb67aMotion : MonoBehaviour
    {
        private static readonly AccessTools.FieldRef<HighLiftDevice, float> Deployment =
            AccessTools.FieldRefAccess<HighLiftDevice, float>("position");
        [SerializeField] private AeroPart owner;
        [SerializeField] private HighLiftDevice leading;
        [SerializeField] private Krb67aWingActuator actuator;
        [SerializeField] private bool inner;
        [SerializeField] private bool tipFlap;
        [SerializeField] private Vector3 localRest;
        [SerializeField] private Quaternion localRotation;
        [SerializeField] private Vector3[] shifts;
        [SerializeField] private Quaternion[] poses;
        [SerializeField] private SkinnedMeshRenderer slatMesh;
        private readonly float[] commands = new float[5];

        internal void Configure(AeroPart part, HighLiftDevice device, Krb67aWingActuator servo, Vector3[] displacements, Quaternion[] rotations,
            SkinnedMeshRenderer deforming)
        {
            owner = part;
            leading = device;
            actuator = servo;
            inner = owner.name.StartsWith("flap_",StringComparison.Ordinal);
            tipFlap = owner.name.StartsWith("wingtip_",StringComparison.Ordinal) && !deforming;
            localRest = transform.localPosition;
            localRotation = transform.localRotation;
            shifts = displacements;
            poses = rotations;
            slatMesh = deforming;
        }

        private void LateUpdate()
        {
            if (!actuator || !owner || owner.IsDetached()) return;
            var slats = leading ? Mathf.Clamp01(Deployment(leading)) : 0f;
            Apply(actuator.FlapPosition, actuator.Roll(inner), actuator.Pitch, actuator.Split, slats);
        }

        public void Apply(float flap, float roll, float pitch, float brake, float slat)
        {
            commands[0] = Mathf.Clamp01(flap);
            commands[1] = Mathf.Clamp(roll, -1, 1);
            commands[2] = Mathf.Clamp(pitch, -1, 1);
            // Shared hinge travel keeps the flap leaves inside their authored sweep.
            commands[3] = Mathf.Clamp01(brake);
            if (tipFlap) commands[3] = Mathf.Min(commands[3],1f-(24f/28f)*commands[0]);
            commands[4] = Mathf.Clamp01(slat);
            if (slatMesh) slatMesh.SetBlendShapeWeight(0, commands[4] * 100f);
            var offset = Vector3.zero;
            var rotation = Quaternion.identity;
            for (int i = 0; i < commands.Length; i++)
            {
                float amount = commands[i];
                offset += shifts[i] * amount;
                rotation *= Quaternion.Slerp(Quaternion.identity, amount < 0 ? Quaternion.Inverse(poses[i]) : poses[i], Mathf.Abs(amount));
            }
            transform.localPosition = localRest + localRotation * offset;
            transform.localRotation = localRotation * rotation;
        }
    }
}
