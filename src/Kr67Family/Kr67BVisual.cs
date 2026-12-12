using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Japensou.NuclearOption.Kr67Family
{
    internal static class Kr67BVisual
    {
        private static readonly AccessTools.FieldRef<Canopy, Collider> EjectionCollider =
            AccessTools.FieldRefAccess<Canopy, Collider>("ejectionCollider");
        private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> CockpitRenderers =
            AccessTools.FieldRefAccess<Aircraft, Renderer[]>("cockpitRenderers");
        private static readonly AccessTools.FieldRef<Aircraft, Renderer[]> ExteriorRenderers =
            AccessTools.FieldRefAccess<Aircraft, Renderer[]>("exteriorRenderers");

        internal static Hardpoint[] Assemble(Aircraft aircraft, BinaryReader reader, List<Object> resources, string directory,
            bool deltaWing = false)
        {
            if (reader.ReadUInt32() != 0x3130424b) throw new InvalidDataException("Unknown KR-67B mesh format.");
            int count = ReadCount(reader, 64);
            Vector3 hingePoint = ReadVector(reader);
            Vector3 seatOffset = ReadVector(reader);
            var root = aircraft.transform;
            var native = root.GetComponentsInChildren<MeshRenderer>(true).ToDictionaryUnique(x => x.name);
            var materials = native.Values.SelectMany(r => r.sharedMaterials).Where(m => m)
                .GroupBy(m => m.name).ToDictionary(g => g.Key, g => g.First());
            var canopy = native["canopyFrame_R"];
            var hinge = canopy.transform.parent;
            var airframe = native["cockpit"];
            var insideGlass = native["canopy_R_int"];
            var displacedFrame = native["canopyFrame_R_int"];
            Renderer tandemInnerFrame = null;
            var exteriorCockpit = native["cockpit_int_simple"];
            var skinForLods = new List<Renderer>
            {
                native["canopyFrame_F"], native["canopy_F"], native["canopyFrame_F_int_simple"], exteriorCockpit
            };
            var interior = new List<Renderer>();
            var rails = new Dictionary<string, Renderer>();
            bool authoredInnerGlass = false;
            bool moldedConsole = false;
            MeshRenderer authoredCarrier = null, authoredSeat = null;
            var cabinMaterials = new Dictionary<string, Material>();
            Texture2D cabinAtlas = null;
            bool newCabin = File.Exists(Path.Combine(directory, "wso-cabin-albedo.png"));

            // Keep the rest position and native canopy/ejection component.
            Vector3 canopyRest = canopy.transform.position;
            hinge.position = root.TransformPoint(hingePoint);
            canopy.transform.position = canopyRest;
            var canopyControl = canopy.GetComponent<Canopy>();
            var hingesField = AccessTools.Field(typeof(Canopy), "canopyHinges");
            var hinges = (Array)hingesField.GetValue(canopyControl);
            if (hinges.Length != 1) throw new InvalidOperationException("Expected one stock Ifrit canopy hinge.");
            var hingeSettings = hinges.GetValue(0);
            AccessTools.Field(hingeSettings.GetType(), "hingeAngle").SetValue(hingeSettings, -44f);
            hinges.SetValue(hingeSettings, 0);

            var intakeTemplate = MountMaterial("AGM1_single");
            var tipTemplate = MountMaterial("AAM2_single");
            var shell = Finish(materials["Matte_black"], "Tandem charcoal", new Color(.038f, .048f, .052f), .38f, resources);
            var padding = Finish(materials["Matte_black"], "Tandem padding", new Color(.065f, .070f, .061f), .17f, resources);
            var screen = Finish(materials["Matte_black"], "Tandem bezel glass", new Color(.018f, .068f, .077f), .76f, resources);
            Material wsoFinish = null;

            for (int i = 0; i < count; i++)
            {
                string name = ReadString(reader);
                bool rail = name.StartsWith("Pylon nativo |", StringComparison.Ordinal) || name.StartsWith("Trilho nativo |", StringComparison.Ordinal);
                bool bow = name == "Canopy | centre bow";
                if (name == "WSO | console return L") moldedConsole = true;
                bool replaces = native.TryGetValue(name, out var renderer);
                if (!replaces)
                {
                    Transform parent = bow ? canopy.transform : airframe.transform;
                    var node = new GameObject(name) { layer = parent.gameObject.layer };
                    node.transform.SetParent(parent, false);
                    node.AddComponent<MeshFilter>();
                    renderer = node.AddComponent<MeshRenderer>();
                }
                var original = replaces && !bow ? renderer.sharedMaterials : Array.Empty<Material>();
                Material Resolve(string slot)
                {
                    switch (slot)
                    {
                        case "Canopy | warm smoke":
                        case "Canopy | inner glass": return original.Single();
                        case "Tandem | lançador nativo": return name.StartsWith("Trilho", StringComparison.Ordinal) ? tipTemplate : intakeTemplate;
                        case "Rear station | charcoal coating": return shell;
                        case "Rear station | padded edging": return padding;
                        case "Rear station | display glass": return screen;
                        case "WSO | molded graphite": return wsoFinish ??= WsoFinish(directory, materials, resources);
                        default:
                            if (!slot.StartsWith("WSO new | ", StringComparison.Ordinal)) return materials[slot];
                            if (!cabinMaterials.TryGetValue(slot, out var finish))
                            {
                                cabinAtlas ??= LoadCabinAtlas(directory, resources);
                                cabinMaterials.Add(slot, finish = CabinFinish(materials["Matte_black"], slot, cabinAtlas, resources));
                            }
                            return finish;
                    }
                }

                Matrix4x4 local = rail ? Matrix4x4.identity : renderer.transform.worldToLocalMatrix * root.localToWorldMatrix;
                var mesh = ReadMesh(reader, name, local, original, Resolve, newCabin, out var slots);
                resources.Add(mesh);
                renderer.GetComponent<MeshFilter>().sharedMesh = mesh;
                renderer.sharedMaterials = slots;
                if (name == "canopyFrame_R_int_simple") tandemInnerFrame = renderer;
                if (deltaWing && name.StartsWith("Trilho nativo |", StringComparison.Ordinal))
                {
                    renderer.enabled = false;
                    Object.Destroy(renderer.gameObject);
                }
                else if (rail)
                {
                    renderer.enabled = false;
                    rails.Add(name, renderer);
                }
                else if (name == "canopy_R")
                {
                    skinForLods.Add(renderer);
                }
                else if (name == "canopy_R_int")
                {
                    authoredInnerGlass = true;
                    interior.Add(renderer);
                }
                else if (bow || name == "fuselage_F" || name == "cockpit" || name == "canopyFrame_R")
                {
                    skinForLods.Add(renderer);
                    if (bow) interior.Add(renderer);
                }
                else if (name == "WSO new | instrument carrier") authoredCarrier = renderer;
                else if (name == "WSO new | seat shell") authoredSeat = renderer;
                else if (!Kr67WsoDisplay.Replaces(name))
                    interior.Add(renderer);
            }
            if (!authoredInnerGlass) FitLegacyInsideGlass(native["canopy_R"], insideGlass, resources);
            displacedFrame.enabled = false;
            if (tandemInnerFrame)
            {
                // The fitted frame closes the window sill in either view. The stock
                // exterior toggle would otherwise disable it after the cockpit toggle.
                CockpitRenderers(aircraft) = CockpitRenderers(aircraft)
                    .Where(renderer => renderer != displacedFrame && renderer != tandemInnerFrame).ToArray();
                ExteriorRenderers(aircraft) = ExteriorRenderers(aircraft)
                    .Where(renderer => renderer != displacedFrame && renderer != tandemInnerFrame).ToArray();
                tandemInnerFrame.enabled = true;
            }
            FitCanopyCollider(canopyControl, new[] { canopy, native["canopy_R"] });
            if (deltaWing)
            {
                // The native exterior cockpit includes the glareshield. Keep it
                // on its stock camera layer when retaining the close body at all distances.
                exteriorCockpit.enabled = true;
                interior.Add(exteriorCockpit);
            }

            // Use the stock pilot and ejection seat at both stations. The stock
            // network protocol already numbers the crew and ejects each pilot.
            var front = aircraft.pilots.Single();
            var rear = Object.Instantiate(front, front.transform.parent, false);
            rear.name = "Rear crew";
            rear.transform.position = front.transform.position + root.TransformVector(seatOffset);
            rear.aircraft = aircraft;
            aircraft.pilots = new[] { front, rear };
            if (authoredSeat)
            {
                var seat = rear.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name == "EjectionSeat");
                var mesh = authoredSeat.GetComponent<MeshFilter>().sharedMesh;
                var placement = seat.transform.worldToLocalMatrix * authoredSeat.transform.localToWorldMatrix;
                var normals = placement.inverse.transpose;
                mesh.vertices = mesh.vertices.Select(placement.MultiplyPoint3x4).ToArray();
                mesh.normals = mesh.normals.Select(n => normals.MultiplyVector(n).normalized).ToArray();
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                seat.GetComponent<MeshFilter>().sharedMesh = mesh;
                seat.sharedMaterials = authoredSeat.sharedMaterials;
                authoredSeat.enabled = false;
                Object.Destroy(authoredSeat.gameObject);
            }

            int stations = ReadCount(reader, 8);
            var points = new List<Hardpoint>(stations);
            var owners = root.GetComponentsInChildren<AeroPart>(true).ToDictionary(p => p.name);
            for (int i = 0; i < stations; i++)
            {
                string railKey = ReadString(reader), ownerKey = ReadString(reader);
                var pos = ReadVector(reader);
                var rotation = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                if (deltaWing && railKey.StartsWith("Trilho nativo |", StringComparison.Ordinal)) continue;
                var rail = rails[railKey];
                var owner = owners[ownerKey];
                var anchor = new GameObject("KR-67B station " + (i + 1)).transform;
                anchor.SetParent(owner.transform, false);
                anchor.SetPositionAndRotation(root.TransformPoint(pos), root.rotation * rotation);
                rail.transform.SetParent(owner.transform, false);
                rail.transform.SetPositionAndRotation(root.position, root.rotation);
                rail.gameObject.layer = owner.gameObject.layer;
                points.Add(new Hardpoint
                {
                    transform = anchor, part = owner, Pylon = rail,
                    bayDoors = Array.Empty<BayDoor>(), BuiltInWeapons = Array.Empty<Weapon>(), BuiltInTurrets = Array.Empty<Turret>()
                });
            }
            if (reader.BaseStream.Position != reader.BaseStream.Length) throw new InvalidDataException("Trailing KR-67B mesh data.");
            var fitted = points.ToArray();
            if (!deltaWing) Kr67BStores.Add(aircraft, fitted);
            interior.AddRange(Kr67WsoDisplay.InstallModel(aircraft, resources, moldedConsole, authoredCarrier));
            ConfigureLods(root.GetComponent<LODGroup>(), skinForLods, interior, fitted.Select(p => p.Pylon));
            return fitted;
        }

        private static void FitLegacyInsideGlass(MeshRenderer outer, MeshRenderer inner, List<Object> resources)
        {
            var mesh = Object.Instantiate(outer.GetComponent<MeshFilter>().sharedMesh);
            mesh.name = "canopy_R inside for legacy tandem mesh";
            mesh.normals = mesh.normals.Select(normal => -normal).ToArray();
            for (int slot = 0; slot < mesh.subMeshCount; slot++)
                mesh.SetTriangles(mesh.GetTriangles(slot).Reverse().ToArray(), slot, false);
            mesh.RecalculateTangents();
            inner.transform.SetPositionAndRotation(outer.transform.position, outer.transform.rotation);
            inner.GetComponent<MeshFilter>().sharedMesh = mesh;
            resources.Add(mesh);
        }

        private static void ConfigureLods(LODGroup group, List<Renderer> skin, List<Renderer> interior, IEnumerable<Renderer> pylons)
        {
            var levels = group.GetLODs();
            if (levels.Length != 3) throw new InvalidOperationException("Unexpected Ifrit LOD count.");
            var nativeRenderers = levels.SelectMany(level => level.renderers).Where(r => r).Distinct().ToArray();
            levels[0].renderers = levels[0].renderers.Where(r => r && r.name != "canopyFrame_R_int")
                .Concat(interior).Concat(pylons).Distinct().ToArray();
            // The old cockpit LOD covers the single-seat opening. Use the
            // installed skin with its native livery at the reduced distance.
            levels[1].renderers = levels[1].renderers.Where(r => r && r.name != "cockpit_LOD1")
                .Concat(skin).Concat(pylons).Distinct().ToArray();
            levels[2].renderers = levels[1].renderers;
            var retained = new HashSet<Renderer>(levels.SelectMany(level => level.renderers));
            foreach (var retired in nativeRenderers)
                if (!retained.Contains(retired)) retired.enabled = false;
            group.SetLODs(levels);
            group.RecalculateBounds();
        }

        private static void FitCanopyCollider(Canopy canopy, IEnumerable<Renderer> moving)
        {
            if (!(EjectionCollider(canopy) is BoxCollider box)) return;
            var points = moving.SelectMany(r => r.GetComponent<MeshFilter>().sharedMesh.vertices
                .Select(v => box.transform.InverseTransformPoint(r.transform.TransformPoint(v))));
            var bounds = new Bounds();
            bool first = true;
            foreach (var point in points)
            {
                if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                else bounds.Encapsulate(point);
            }
            if (first) throw new InvalidOperationException("The tandem canopy has no collider bounds.");
            box.center = bounds.center;
            box.size = bounds.size;
        }

        private static Material MountMaterial(string key) =>
            Encyclopedia.WeaponLookup[key].prefab.GetComponentsInChildren<MeshRenderer>(true)
                .First(r => r.name.StartsWith("pylon", StringComparison.OrdinalIgnoreCase)).sharedMaterial;

        private static Material Finish(Material source, string name, Color color, float smoothness, List<Object> resources)
        {
            var material = new Material(source) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            resources.Add(material);
            return material;
        }

        private static Material WsoFinish(string directory, Dictionary<string, Material> materials, List<Object> resources)
        {
            var maps = new[] { ("BaseColor", "_BaseMap", false), ("Normal", "_BumpMap", true),
                ("MetallicSmoothness", "_MetallicGlossMap", true), ("Occlusion", "_OcclusionMap", true) };
            string MapPath(string name) => Path.Combine(directory, "wso-atlas", $"KR67_Interior_{name}.png");
            if (maps.Any(map => !File.Exists(MapPath(map.Item1))))
                return Finish(materials["Matte_black"], "WSO molded graphite", new Color(.079f, .084f, .088f), .42f, resources);

            var finish = Finish(materials["Multirole1_cockpit_interior"], "WSO Ifrit trim atlas", Color.white, 1f, resources);
            foreach (var (name, property, linear) in maps)
            {
                if (!finish.HasProperty(property)) continue;
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear) { name = "WSO " + name };
                resources.Add(texture);
                if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(MapPath(name)), true))
                    throw new InvalidDataException("Invalid WSO cockpit atlas map: " + name);
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.anisoLevel = 4;
                finish.SetTexture(property, texture);
                finish.SetTextureScale(property, Vector2.one);
                finish.SetTextureOffset(property, Vector2.zero);
            }
            finish.EnableKeyword("_NORMALMAP");
            finish.EnableKeyword("_METALLICSPECGLOSSMAP");
            finish.SetFloat("_BumpScale", .48f);
            return finish;
        }

        private static Texture2D LoadCabinAtlas(string directory, List<Object> resources)
        {
            var atlas = new Texture2D(2, 2, TextureFormat.RGBA32, true)
            { name = "WSO rear cabin albedo", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            resources.Add(atlas);
            string path = Path.Combine(directory, "wso-cabin-albedo.png");
            if (!ImageConversion.LoadImage(atlas, File.ReadAllBytes(path), true))
                throw new InvalidDataException("Invalid authored WSO cabin atlas.");
            return atlas;
        }

        private static Material CabinFinish(Material template, string name, Texture2D atlas, List<Object> resources)
        {
            var (smoothness, usesAtlas) = name.Substring("WSO new | ".Length) switch
            {
                "metal" or "panel" => (.48f, true),
                "rubber" => (.21f, true),
                "fabric" => (.13f, true),
                "fastener" => (.60f, true),
                "key" => (.37f, true),
                "mark" => (.35f, true),
                "warning" => (.44f, true),
                "PFD" or "MFD" or "status" => (.72f, false),
                _ => throw new InvalidDataException("Unknown WSO cabin finish: " + name),
            };
            var material = Finish(template, name, usesAtlas ? Color.white : Color.black, smoothness, resources);
            foreach (var map in new[] { "_BaseMap", "_MainTex", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_EmissionMap" })
                if (material.HasProperty(map)) material.SetTexture(map, null);
            material.SetFloat("_Metallic", 0f);
            material.DisableKeyword("_NORMALMAP");
            material.DisableKeyword("_METALLICSPECGLOSSMAP");
            material.DisableKeyword("_EMISSION");
            if (usesAtlas)
            {
                const string property = "_BaseMap";
                material.SetTexture(property, atlas);
                material.SetTextureScale(property, Vector2.one);
                material.SetTextureOffset(property, Vector2.zero);
            }
            return material;
        }

        // Cross sections of the tandem inner glass and lower rail, in aircraft space.
        // Keep the reveal on the moving frame so it leaves with the canopy.
        private static void FinishCanopySill(Matrix4x4 local, Material coating, Material rubber,
            Dictionary<Material,int[]> groups, ref Vector3[] vertices, ref Vector3[] normals, ref Vector2[] uv)
        {
            var glass = new[] {
                new Vector3(.3740f,1.1788f,4.2954f), new Vector3(.3918f,1.1126f,4.3324f),
                new Vector3(.3990f,1.0838f,4.3494f), new Vector3(.3999f,1.0805f,4.3599f),
                new Vector3(.4079f,1.0402f,4.5235f), new Vector3(.4144f,.9945f,4.7439f),
                new Vector3(.4193f,.9444f,5.0242f), new Vector3(.4228f,.8902f,5.3620f),
                new Vector3(.4246f,.8348f,5.7333f), new Vector3(.4254f,.7815f,6.1011f),
                new Vector3(.4243f,.7401f,6.3678f), new Vector3(.4236f,.7211f,6.4761f),
                new Vector3(.4223f,.6924f,6.6141f), new Vector3(.4223f,.6789f,6.6668f)
            };
            var rail = new[] {
                new Vector3(.416f,1.018f,4.19f), new Vector3(.443f,.969f,4.41f),
                new Vector3(.456f,.911f,4.73f), new Vector3(.462f,.866f,5.08f),
                new Vector3(.462f,.804f,5.40f), new Vector3(.459f,.749f,5.71f),
                new Vector3(.438f,.698f,6.01f), new Vector3(.393f,.662f,6.33f),
                new Vector3(.390f,.622f,6.67f)
            };
            var points = vertices.ToList();
            var shading = normals.ToList();
            var coords = uv.ToList();
            var edges = new List<int>();
            var faces = new List<int>();
            Vector3 At(Vector3[] curve,float z)
            {
                int i=1;
                while (i<curve.Length-1 && z>curve[i].z) i++;
                return Vector3.Lerp(curve[i-1],curve[i],Mathf.InverseLerp(curve[i-1].z,curve[i].z,z));
            }
            var stations = glass.Select(p=>p.z).Concat(rail.Select(p=>p.z)
                .Where(z=>z>glass[0].z && z<glass[glass.Length-1].z)).OrderBy(z=>z).ToArray();
            foreach (float side in new[]{-1f,1f})
            {
                Vector3[] previous=null;
                foreach (float z in stations)
                {
                    var lip=At(glass,z);
                    var foot=At(rail,z);
                    Vector3 P(float x,float y) => local.MultiplyPoint3x4(new Vector3(x*side,y,z));
                    var section = new[] {
                        P(lip.x+.010f,lip.y+.004f), P(lip.x-.003f,lip.y+.004f),
                        P(lip.x-.007f,lip.y), P(lip.x-.005f,lip.y-.010f),
                        P(lip.x+.001f,lip.y-.015f), P(foot.x-.017f,foot.y+.005f),
                        P(foot.x-.014f,foot.y-.005f), P(foot.x,foot.y-.017f)
                    };
                    if (previous != null)
                    {
                        for (int i=0;i<section.Length-1;i++)
                        {
                            var tris=i<4 ? edges : faces;
                            int start=points.Count;
                            var a=previous[i]; var b=previous[i+1];
                            var c=section[i+1]; var d=section[i];
                            var n=Vector3.Cross(b-a,d-a).normalized*side;
                            points.AddRange(new[]{a,b,c,d});
                            shading.AddRange(new[]{n,n,n,n});
                            coords.AddRange(new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});
                            foreach (int offset in side>0 ? new[]{0,1,2,0,2,3} : new[]{0,2,1,0,3,2})
                                tris.Add(start+offset);
                        }
                    }
                    previous=section;
                }
            }
            void Append(Material finish,List<int> extra)
            {
                if (groups.TryGetValue(finish,out var prior)) extra.InsertRange(0,prior);
                groups[finish]=extra.ToArray();
            }
            Append(coating,faces);
            Append(rubber,edges);
            vertices=points.ToArray(); normals=shading.ToArray(); uv=coords.ToArray();
        }


        private static Mesh ReadMesh(BinaryReader reader, string name, Matrix4x4 local, Material[] original,
            Func<string, Material> resolve, bool newCabin, out Material[] slots)
        {
            int count = ReadCount(reader, 120000);
            var vertices = new Vector3[count];
            var normals = new Vector3[count];
            var uv = new Vector2[count];
            var normalMatrix = local.inverse.transpose;
            for (int i = 0; i < count; i++)
            {
                vertices[i] = local.MultiplyPoint3x4(ReadVector(reader));
                normals[i] = normalMatrix.MultiplyVector(ReadVector(reader)).normalized;
                uv[i] = new Vector2(ReadFloat(reader), ReadFloat(reader));
            }
            var groups = new Dictionary<Material, int[]>();
            int submeshes = reader.ReadUInt16();
            if (submeshes == 0 || submeshes > 16) throw new InvalidDataException("Invalid KR-67B material count.");
            for (int group = 0; group < submeshes; group++)
            {
                var material = resolve(ReadString(reader));
                int size = ReadCount(reader, 400000);
                if (size % 3 != 0) throw new InvalidDataException("Invalid KR-67B triangle list.");
                var triangles = new int[size];
                for (int i = 0; i < triangles.Length; i++)
                {
                    triangles[i] = reader.ReadInt32();
                    if ((uint)triangles[i] >= (uint)count) throw new InvalidDataException("Invalid KR-67B vertex index.");
                }
                groups.Add(material, triangles);
            }
            if (name == "cockpit")
            {
                var mechanical = groups.Keys.SingleOrDefault(material => material && material.name == "jet_mechanical");
                if (mechanical) RecessRearFootwellBrace(vertices, normals, groups[mechanical], local, newCabin);
                if (newCabin)
                {
                    var structure = groups.Keys.Single(material => material && material.name == "aircraft_structure");
                    RecessRearFootwellRibs(vertices, groups[structure], local);
                }
            }
            if (newCabin && name == "canopyFrame_R_int_simple")
                FinishCanopySill(local, resolve("Rear station | charcoal coating"), resolve("Rear station | padded edging"),
                    groups, ref vertices, ref normals, ref uv);
            slots = original.Concat(groups.Keys.Where(material => !original.Contains(material))).ToArray();
            var mesh = new Mesh { name = "KR-67B " + name, indexFormat = vertices.Length > 65535 ?
                UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.subMeshCount = slots.Length;
            for (int i = 0; i < slots.Length; i++)
                mesh.SetTriangles(slots[i] && groups.TryGetValue(slots[i], out var triangles) ? triangles : Array.Empty<int>(), i, false);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        private static void RecessRearFootwellRibs(Vector3[] vertices, int[] structure, Matrix4x4 local)
        {
            var aircraftSpace = local.inverse;
            foreach (int index in structure.Distinct())
            {
                var point = aircraftSpace.MultiplyPoint3x4(vertices[index]);
                float lateral = Mathf.Abs(point.x);
                if (lateral < .100f || lateral > .175f || point.z < 5.235f || point.z > 5.722f ||
                    point.y < -.052f || point.y > .073f) continue;
                // These two short stock ribs sit under the separate rear tub liner.
                vertices[index] = local.MultiplyPoint3x4(point - Vector3.up * .132f);
            }
        }

        private static void RecessRearFootwellBrace(Vector3[] vertices, Vector3[] normals, int[] mechanical, Matrix4x4 local,
            bool newCabin)
        {
            var aircraftSpace = local.inverse;
            float flat = newCabin ? .255f : .153f;
            float end = newCabin ? .390f : .295f;
            foreach (int index in mechanical.Distinct())
            {
                var point = aircraftSpace.MultiplyPoint3x4(vertices[index]);
                if (point.z < 5.545f || point.z > 5.654f) continue;
                if (newCabin ? point.y < -.121f || point.y > .185f :
                    Mathf.Min(Mathf.Abs(point.y - .131f), Mathf.Abs(point.y - .181f)) > .0015f) continue;
                float edge = Mathf.InverseLerp(flat, end, Mathf.Abs(point.x));
                if (edge >= 1f) continue;

                // Keep both lips of the stock crossmember and lower its middle underneath the rear floor.
                float blend = 1f - edge * edge * (3f - 2f * edge);
                float recess = newCabin ? point.y - (-.113f + (point.y + .12f) * .1f) : .078f;
                point.y -= recess * blend;
                vertices[index] = local.MultiplyPoint3x4(point);
                float slope = recess * 6f * edge * (1f - edge) / (end - flat) * Mathf.Sign(point.x);
                var normal = local.transpose.MultiplyVector(normals[index]);
                if (newCabin) normal.y /= 1f - .90f * blend;
                normal.x -= slope * normal.y;
                normals[index] = aircraftSpace.transpose.MultiplyVector(normal).normalized;
            }
        }

        private static Dictionary<string, T> ToDictionaryUnique<T>(this IEnumerable<T> items, Func<T, string> key) =>
            items.GroupBy(key).ToDictionary(g => g.Key, g => g.First());

        private static int ReadCount(BinaryReader r, int max)
        {
            int count = r.ReadInt32();
            if (count <= 0 || count > max) throw new InvalidDataException("Invalid KR-67B mesh count.");
            return count;
        }

        private static float ReadFloat(BinaryReader r)
        {
            float value = r.ReadSingle();
            if (float.IsNaN(value) || float.IsInfinity(value)) throw new InvalidDataException("Non-finite KR-67B mesh value.");
            return value;
        }

        private static Vector3 ReadVector(BinaryReader r) => new Vector3(ReadFloat(r), ReadFloat(r), ReadFloat(r));
        private static string ReadString(BinaryReader r) => Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));
    }
}

