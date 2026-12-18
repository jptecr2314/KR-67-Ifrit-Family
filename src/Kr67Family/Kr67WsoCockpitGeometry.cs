using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Japensou.NuclearOption.Kr67Family
{
    internal sealed class Kr67WsoCockpitGeometry
    {
        private const int Housing = 0, Bezel = 1, Fasteners = 2, Controls = 5, NativeConsole = 6;
        internal const int UpperScreen = 3, LowerScreen = 4, StatusScreen = 6;
        internal static readonly int[] ScreenSlots = { UpperScreen, LowerScreen, StatusScreen };
        private static readonly float[] DisplayStations = { -1f, -.93f, -.80f, -.60f, -.40f, -.20f, 0f, .20f, .40f, .60f, .80f, .93f, 1f };
        private static readonly Fascia Status = new Fascia(new Vector3(0f, 1.192f, 5.741f),
            new Vector3(0f, .983f, .184f), .224f, .045f, .009f);
        private static readonly Fascia Upper = new Fascia(new Vector3(0f, 1.006f, 5.709f),
            new Vector3(0f, .964f, .266f), .334f, .117f, .018f);
        private static readonly Fascia Lower = new Fascia(new Vector3(0f, .735f, 5.496f),
            new Vector3(0f, .841f, .541f), .360f, .172f, .017f);

        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<int>[] triangles = Enumerable.Range(0, 7).Select(_ => new List<int>()).ToArray();
        private static Mesh lastDonorMesh;
        private static (Vector3[] Positions, Vector3[] Normals, Vector2[] Uv, int[] Indices) donorData;

        internal static Mesh Create(out Mesh fixedTrim, Aircraft aircraft, MeshRenderer donor, bool moldedConsole,
            out Material consoleMaterial)
        {
            var result = new Kr67WsoCockpitGeometry();
            result.AddInstrument(Upper, 0, .071f, 6);
            result.AddInstrument(Lower, 1, .084f, 6);
            result.AddInstrument(Status, 2, .052f, 0);
            result.JoinFascias(Status, Upper, .045f, .060f);
            result.JoinCockpit(moldedConsole);
            var trim = new Kr67WsoCockpitGeometry();
            consoleMaterial = trim.AddStockConsoles(aircraft, donor, moldedConsole);
            if (moldedConsole && consoleMaterial) trim.AddConsoleControlPanels();
            fixedTrim = consoleMaterial ? trim.Build("KR-67 WSO fixed console trim", 7) : null;
            return result.Build("KR-67 WSO detachable instrument carrier", 7);
        }

        private Mesh Build(string name, int submeshCount)
        {
            var mesh = new Mesh { name = name, subMeshCount = submeshCount };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            for (int i = 0; i < submeshCount; i++) mesh.SetTriangles(triangles[i], i, false);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void JoinCockpit(bool moldedConsole)
        {
            JoinFascias(Upper, Lower, .060f, .072f);

            for (int i = 1; i < DisplayStations.Length; i++)
            {
                float a = DisplayStations[i - 1], b = DisplayStations[i];
                var topA = Shelf(Lower, a, false);
                var topB = Shelf(Lower, b, false);
                if (moldedConsole)
                {
                    var kneeA = new Vector3(.304f * a, .519f + .012f * a * a, 5.443f - .035f * a * a);
                    var kneeB = new Vector3(.304f * b, .519f + .012f * b * b, 5.443f - .035f * b * b);
                    var footA = new Vector3(.246f * a, .454f + .014f * a * a, 5.435f);
                    var footB = new Vector3(.246f * b, .454f + .014f * b * b, 5.435f);
                    Quad(Housing, topA, topB, kneeB, kneeA, -Vector3.forward);
                    Quad(Housing, kneeA, kneeB, footB, footA, -Vector3.forward);
                    if (i == 1) CloseSkirtEdge(topA, kneeA, footA, -1f);
                    if (i == DisplayStations.Length - 1) CloseSkirtEdge(topB, kneeB, footB, 1f);
                    Quad(Housing, footA, footB, footB + .066f * Vector3.forward,
                        footA + .066f * Vector3.forward, Vector3.down);
                    var back = .066f * Vector3.forward;
                    Quad(Housing, topA + back, topB + back, kneeB + back, kneeA + back, Vector3.forward);
                    Quad(Housing, kneeA + back, kneeB + back, footB + back, footA + back, Vector3.forward);
                }
                else
                    Quad(Housing, topA, topB, new Vector3(.326f * b, .451f, 5.419f),
                        new Vector3(.326f * a, .451f, 5.419f), -Vector3.forward);
            }

            void CloseSkirtEdge(Vector3 top, Vector3 knee, Vector3 foot, float side)
            {
                var returnDepth = .066f * Vector3.forward;
                Quad(Housing, top, knee, knee + returnDepth, top + returnDepth, side * Vector3.right);
                Quad(Housing, knee, foot, foot + returnDepth, knee + returnDepth, side * Vector3.right);
            }

        }

        private void JoinFascias(Fascia upper, Fascia lower, float upperDepth, float lowerDepth)
        {
            var upperBack = upperDepth * Vector3.forward;
            var lowerBack = lowerDepth * Vector3.forward;
            for (int i = 1; i < DisplayStations.Length; i++)
            {
                float a = DisplayStations[i - 1], b = DisplayStations[i];
                var upperA = BridgeEdge(upper, a, false);
                var upperB = BridgeEdge(upper, b, false);
                var lowerA = BridgeEdge(lower, a, true);
                var lowerB = BridgeEdge(lower, b, true);
                Quad(Housing, upperA, upperB, lowerB, lowerA, -Vector3.forward);
                Quad(Housing, upperA + upperBack, upperB + upperBack, lowerB + lowerBack, lowerA + lowerBack, Vector3.forward);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                var upperLip = BridgeEdge(upper, side, false);
                var lowerLip = BridgeEdge(lower, side, true);
                Quad(Housing, upperLip, lowerLip, lowerLip + lowerBack, upperLip + upperBack, side * Vector3.right);
            }

            static Vector3 BridgeEdge(Fascia face, float station, bool top) =>
                face.Point(new Vector2(station * face.Width, (top ? 1f : -1f) * (face.Height + .013f)), .028f);
        }

        private static Vector3 Shelf(Fascia face, float station, bool top) =>
            face.Point(new Vector2(station * (face.Width + .020f), (top ? 1f : -1f) * (face.Height + .018f)), .014f);

        private void AddInstrument(Fascia face, int window, float depth, int keys)
        {
            int screen = ScreenSlots[window];
            float bottom = keys == 0 ? .017f : .028f;
            var shell = DisplayContour(face.Width + .022f, -face.Height - bottom, face.Height + .016f, .018f);
            var lip = DisplayContour(face.Width + .011f, -face.Height - .009f, face.Height + .008f, .014f);
            var glass = DisplayContour(face.Width, -face.Height, face.Height, .012f);
            var rear = DisplayContour(face.Width + .004f, -face.Height - .013f, face.Height - .001f, .020f);
            Ring(face, Housing, shell, .002f, rear, depth, Vector3.zero);
            Ring(face, Housing, shell, .002f, lip, -.005f, -face.Forward);
            Ring(face, Bezel, lip, -.005f, glass, .006f, -face.Forward);

            int stationCount = DisplayStations.Length;
            for (int i = 1; i < stationCount; i++)
            {
                Vector2 bottomLeft = glass[i - 1], bottomRight = glass[i];
                Vector2 topLeft = glass[glass.Length - i], topRight = glass[glass.Length - 1 - i];
                AddGlass(bottomLeft, topLeft, topRight);
                AddGlass(bottomLeft, topRight, bottomRight);

                Vector3 a = face.Point(rear[i - 1], depth), b = face.Point(rear[i], depth);
                Vector3 c = face.Point(rear[rear.Length - 1 - i], depth), d = face.Point(rear[rear.Length - i], depth);
                Quad(Housing, a, b, c, d, face.Forward);
            }

            void AddGlass(Vector2 a, Vector2 b, Vector2 c)
            {
                foreach (var point in new[] { a, b, c })
                    Vertex(screen, face.Point(point, .006f), face.GlassNormal(point.x),
                        Kr67WsoDisplay.WindowUv(window,
                            new Vector2(.5f + point.x / (2f * face.Width), .5f + point.y / (2f * face.Height))));
            }

            foreach (float side in new[] { -1f, 1f })
            {
                AddFastener(face, new Vector2(side * (face.Width + .014f), -.63f * face.Height));
                AddFastener(face, new Vector2(side * (face.Width + .014f), .63f * face.Height));
            }
            for (int i = 0; i < keys; i++)
            {
                float key = Mathf.Lerp(-.76f * face.Width, .76f * face.Width, i / (float)(keys - 1));
                CapAndWall(face, Controls, ChamferedRect(key - .013f, key + .013f,
                    -face.Height - .024f, -face.Height - .012f, .0025f), -.004f, .003f);
                CapAndWall(face, Fasteners, ChamferedRect(key - .005f, key + .005f,
                    -face.Height - .019f, -face.Height - .017f, .0005f), -.0045f, -.004f);
            }
        }

        private Material AddStockConsoles(Aircraft aircraft, MeshRenderer donor, bool moldedConsole)
        {
            if (!donor || !donor.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh)
                return null;
            var mesh = filter.sharedMesh;
            var materials = donor.sharedMaterials;
            int materialIndex = System.Array.FindIndex(materials, IsStockFinish);
            if (materialIndex < 0 || materialIndex >= mesh.subMeshCount) return null;

            if (mesh != lastDonorMesh)
            {
                lastDonorMesh = mesh;
                donorData = ReadDonor(mesh, materialIndex);
            }
            var (sourcePositions, sourceNormals, sourceUv, indices) = donorData;
            if (sourcePositions == null) return null;

            var toAircraft = aircraft.transform.worldToLocalMatrix * donor.transform.localToWorldMatrix;
            var normalMatrix = toAircraft.inverse.transpose;
            var positions = sourcePositions.Select(toAircraft.MultiplyPoint3x4).ToArray();
            if (sourceNormals.Length != positions.Length || sourceUv.Length != positions.Length) return null;

            bool reverseWinding = toAircraft.determinant < 0f;
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                Vector3 center = (positions[a] + positions[b] + positions[c]) / 3f;
                if (Mathf.Abs(center.x) < .242f || Mathf.Abs(center.x) > .425f ||
                    center.y < .51f || center.y > .78f || center.z < 6.28f || center.z > 6.80f) continue;
                if (reverseWinding) (b, c) = (c, b);
                var triangle = new[] { SeatVertex(a), SeatVertex(b), SeatVertex(c) };
                // The revised controls replace the entire stock console end, including its switch.
                bool clip = moldedConsole && triangle.Any(vertex => ConsoleCutDistance(vertex.point) > 0f);
                if (clip)
                {
                    var kept = new List<(Vector3 point, Vector3 normal, Vector2 texel)>(4);
                    for (int edge = 0; edge < triangle.Length; edge++)
                    {
                        var from = triangle[edge];
                        var to = triangle[(edge + 1) % triangle.Length];
                        float fromDistance = ConsoleCutDistance(from.point);
                        float toDistance = ConsoleCutDistance(to.point);
                        bool inside = fromDistance <= 0f;
                        if (inside) kept.Add(from);
                        if (inside == (toDistance <= 0f)) continue;
                        float fraction = fromDistance / (fromDistance - toDistance);
                        kept.Add((Vector3.Lerp(from.point, to.point, fraction),
                            Vector3.Lerp(from.normal, to.normal, fraction).normalized, Vector2.Lerp(from.texel, to.texel, fraction)));
                    }
                    for (int corner = 2; corner < kept.Count; corner++)
                    {
                        Append(kept[0]);
                        Append(kept[corner - 1]);
                        Append(kept[corner]);
                    }
                }
                else
                    foreach (var vertex in triangle) Append(vertex);
            }
            return triangles[NativeConsole].Count == 0 ? null : materials[materialIndex];

            (Vector3 point, Vector3 normal, Vector2 texel) SeatVertex(int index)
            {
                var point = positions[index];
                var normal = normalMatrix.MultiplyVector(sourceNormals[index]).normalized;
                // The rear tub already uses the 1.49 m tandem seat spacing. Retain the stock finish and UVs.
                point.z -= 1.49f;
                point.y += .037f;
                point.x *= .96f;
                if (!moldedConsole) FitConsoleEnd(ref point, ref normal);
                return (point, normal, sourceUv[index]);
            }

            void Append((Vector3 point, Vector3 normal, Vector2 texel) data) =>
                Vertex(NativeConsole, data.point, data.normal, data.texel);

            static float ConsoleCutDistance(Vector3 point) =>
                point.z - 5.153f + .35f * (Mathf.Abs(point.x) - .365f);
        }

        private void AddConsoleControlPanels()
        {
            foreach (float side in new[] { -1f, 1f })
            {
                // Carry the original sloping console and outer lip into the molded forward return.
                var rings = new[]
                {
                    ConsoleSection(5.141f, .359f, .635f, .366f, .679f, .383f, .717f, .398f, .726f, .405f, .727f),
                    ConsoleSection(5.184f, .363f, .634f, .368f, .684f, .391f, .706f, .409f, .711f, .421f, .713f),
                    ConsoleSection(5.243f, .346f, .631f, .353f, .669f, .386f, .689f, .405f, .700f, .425f, .702f),
                    ConsoleSection(5.296f, .292f, .627f, .309f, .665f, .387f, .690f, .404f, .697f, .415f, .691f)
                };
                for (int i = 1; i < rings.Length; i++)
                    for (int j = 0; j < rings[i].Length; j++)
                    {
                        int k = (j + 1) % rings[i].Length;
                        var a = rings[i - 1][j];
                        var b = rings[i - 1][k];
                        var c = rings[i][k];
                        var d = rings[i][j];
                        if (side > 0f) (b, d) = (d, b);
                        Quad(Housing, a, b, c, d);
                    }

                var face = new Fascia(new Vector3(side * .393f, .705f, 5.206f),
                    new Vector3(0f, -.21f, 1f), .032f, .060f, 0f, new Vector3(1f, .32f * side, 0f));
                var shoulder = ChamferedRect(-.031f, .031f, -.060f, .056f, .009f);
                var inset = ChamferedRect(-.026f, .026f, -.053f, .049f, .006f);
                Ring(face, Housing, shoulder, -.003f, shoulder, .023f, Vector3.zero);
                Ring(face, Housing, shoulder, -.003f, inset, .001f, Vector3.up);
                CapAndWall(face, Bezel, inset, .001f, .009f);

                foreach (float z in new[] { -.041f, .041f })
                    AddConsoleStud(face, new Vector2(side * .017f, z), .0034f, .001f, -.0006f, Fasteners);

                if (side < 0f)
                {
                    var dial = new Vector2(.002f, -.022f);
                    AddConsoleStud(face, dial, .020f, .001f, -.003f, Housing);
                    var grip = RoundContour(dial, .0175f, 16);
                    var crown = RoundContour(dial, .014f, 16);
                    Ring(face, Controls, grip, -.003f, crown, -.012f, Vector3.up);
                    CapAndWall(face, Controls, crown, -.012f, -.009f);
                    CapAndWall(face, Fasteners, ChamferedRect(0f, .004f, -.024f, -.011f, .001f), -.0125f, -.012f);
                }
                else
                    AddKey(-.022f);

                AddKey(.021f);

                void AddKey(float z)
                {
                    var socket = ChamferedRect(-.021f, .021f, z - .017f, z + .017f, .005f);
                    var foot = ChamferedRect(-.018f, .018f, z - .013f, z + .013f, .004f);
                    var crown = ChamferedRect(-.015f, .015f, z - .010f, z + .010f, .003f);
                    CapAndWall(face, Housing, socket, -.001f, .002f);
                    Ring(face, Controls, foot, -.001f, crown, -.007f, Vector3.up);
                    CapAndWall(face, Controls, crown, -.007f, -.005f);
                    CapAndWall(face, Fasteners, ChamferedRect(-.007f, .007f, z - .0016f, z + .0016f, .0008f), -.0075f, -.007f);
                }

                Vector3[] ConsoleSection(float z, float inner, float innerY, float bevel, float bevelY,
                    float deck, float deckY, float lip, float lipY, float outer, float outerY) =>
                    new[] { new Vector3(side * inner, innerY, z), new Vector3(side * bevel, bevelY, z),
                        new Vector3(side * deck, deckY, z), new Vector3(side * lip, lipY, z),
                        new Vector3(side * outer, outerY, z), new Vector3(side * outer, .614f, z),
                        new Vector3(side * inner, .610f, z) };
            }
        }

        private void AddConsoleStud(Fascia face, Vector2 center, float radius, float baseDepth, float topDepth, int slot)
        {
            var outer = RoundContour(center, radius, 16);
            var inner = RoundContour(center, .82f * radius, 16);
            Ring(face, slot, outer, baseDepth, inner, topDepth, Vector3.up);
            CapAndWall(face, slot, inner, topDepth, baseDepth);
        }

        private static void FitConsoleEnd(ref Vector3 point, ref Vector3 normal)
        {
            const float outerEdge = .405f, transitionStart = 5.15f, transitionEnd = 5.42f;
            float fraction = Mathf.InverseLerp(transitionStart, transitionEnd, point.z);
            if (fraction <= 0f || Mathf.Abs(point.x) >= outerEdge) return;
            float blend = fraction * fraction * (3f - 2f * fraction);
            float rate = 6f * fraction * (1f - fraction) / (transitionEnd - transitionStart);
            float side = Mathf.Sign(point.x);
            float distance = outerEdge - Mathf.Abs(point.x);
            const float crownEnd = 5.275f, crownDrop = .048f;
            float crown = Mathf.InverseLerp(transitionStart, crownEnd, point.z);
            float crownBlend = crown * crown * (3f - 2f * crown);
            const float wallBlendWidth = .025f;
            float edge = Mathf.Clamp01(distance / wallBlendWidth);
            float edgeBlend = edge * edge * (3f - 2f * edge);
            // Taper the shortened stock console into the outboard tub wall ahead of the controls.
            point.x += side * distance * .75f * blend;
            point.y -= distance * .50f * blend + crownDrop * crownBlend * edgeBlend;
            float verticalSlope = .50f * blend + crownDrop * crownBlend * 6f * edge * (1f - edge) / wallBlendWidth;
            normal.x = (normal.x - side * verticalSlope * normal.y) / (1f - .75f * blend);
            normal.z -= distance * rate * (side * .75f * normal.x - .50f * normal.y);
            normal.z += crownDrop * edgeBlend * 6f * crown * (1f - crown) / (crownEnd - transitionStart) * normal.y;
            normal = normal.normalized;
        }

        internal static bool IsStockFinish(Material material) => material &&
            material.name.StartsWith("Multirole1_cockpit_interior", System.StringComparison.OrdinalIgnoreCase);

        internal static (Vector3[], Vector3[], Vector2[], int[]) ReadDonor(Mesh mesh, int subMesh, bool needUV = true)
        {
            if (mesh.isReadable) return (mesh.vertices, mesh.normals, mesh.uv, mesh.GetTriangles(subMesh));
            if (!SystemInfo.supportsAsyncGPUReadback) return default;
            var attributes = needUV ? new[] { VertexAttribute.Position, VertexAttribute.Normal, VertexAttribute.TexCoord0 }
                : new[] { VertexAttribute.Position, VertexAttribute.Normal };
            if (attributes.Any(attribute => !mesh.HasVertexAttribute(attribute) ||
                mesh.GetVertexAttributeFormat(attribute) != VertexAttributeFormat.Float32)) return default;

            // The stock cockpit lives on the GPU. Read its current buffers once to relocate
            // its side-console faces and their original texture coordinates inside this cockpit.
            try
            {
                var streams = attributes.Select(mesh.GetVertexAttributeStream).Distinct().ToDictionary(stream => stream, stream =>
                {
                    using (var buffer = mesh.GetVertexBuffer(stream)) return ReadBuffer(buffer);
                });
                var positions = new Vector3[mesh.vertexCount];
                var normals = new Vector3[mesh.vertexCount];
                var texels = new Vector2[mesh.vertexCount];
                Read(VertexAttribute.Position, (i, offset, bytes) => positions[i] = Vector(bytes, offset));
                Read(VertexAttribute.Normal, (i, offset, bytes) => normals[i] = Vector(bytes, offset));
                if (needUV) Read(VertexAttribute.TexCoord0, (i, offset, bytes) => texels[i] = new Vector2(
                    System.BitConverter.ToSingle(bytes, offset), System.BitConverter.ToSingle(bytes, offset + 4)));

                var section = mesh.GetSubMesh(subMesh);
                if (section.topology != MeshTopology.Triangles) return default;
                byte[] bytes;
                using (var buffer = mesh.GetIndexBuffer()) bytes = ReadBuffer(buffer);
                var indices = new int[section.indexCount];
                bool wideIndices = mesh.indexFormat == IndexFormat.UInt32;
                for (int i = 0; i < indices.Length; i++)
                {
                    int index = section.indexStart + i;
                    indices[i] = section.baseVertex + (wideIndices ? System.BitConverter.ToInt32(bytes, index * 4) :
                        System.BitConverter.ToUInt16(bytes, index * 2));
                }
                if (indices.Any(i => (uint)i >= positions.Length)) return default;
                return (positions, normals, texels, indices);

                void Read(VertexAttribute attribute, System.Action<int, int, byte[]> component)
                {
                    int stream = mesh.GetVertexAttributeStream(attribute);
                    int stride = mesh.GetVertexBufferStride(stream);
                    int start = mesh.GetVertexAttributeOffset(attribute);
                    byte[] source = streams[stream];
                    for (int i = 0; i < mesh.vertexCount; i++) component(i, start + i * stride, source);
                }
            }
            catch (System.Exception error)
            {
                Debug.LogWarning("KR-67 WSO native side trim unavailable: " + error.Message);
                return default;
            }

            static Vector3 Vector(byte[] data, int offset) => new Vector3(System.BitConverter.ToSingle(data, offset),
                System.BitConverter.ToSingle(data, offset + 4), System.BitConverter.ToSingle(data, offset + 8));

            static byte[] ReadBuffer(GraphicsBuffer buffer)
            {
                var request = AsyncGPUReadback.Request(buffer);
                request.WaitForCompletion();
                if (request.hasError) throw new System.InvalidOperationException("Stock cockpit graphics readback failed.");
                return request.GetData<byte>().ToArray();
            }
        }

        private void AddFastener(Fascia face, Vector2 center)
            => CapAndWall(face, Fasteners, RoundContour(center, .0037f, 8), -.006f, .003f);

        private static Vector2[] RoundContour(Vector2 center, float radius, int sides)
        {
            var contour = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = i * (2f * Mathf.PI / sides);
                contour[i] = center + radius * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            return contour;
        }

        private void CapAndWall(Fascia face, int slot, Vector2[] contour, float front, float back)
        {
            var center = contour.Aggregate(Vector2.zero, (sum, value) => sum + value) / contour.Length;
            for (int i = 0; i < contour.Length; i++)
            {
                int j = (i + 1) % contour.Length;
                AddTriangle(slot, face.Point(center, front), face.Point(contour[j], front), face.Point(contour[i], front), -face.Forward);
                Quad(slot, face.Point(contour[i], front), face.Point(contour[j], front), face.Point(contour[j], back), face.Point(contour[i], back));
            }
        }

        private void Ring(Fascia face, int slot, Vector2[] outer, float outerDepth, Vector2[] inner, float innerDepth, Vector3 facing)
        {
            for (int i = 0; i < outer.Length; i++)
            {
                int j = (i + 1) % outer.Length;
                Quad(slot, face.Point(outer[i], outerDepth), face.Point(outer[j], outerDepth),
                    face.Point(inner[j], innerDepth), face.Point(inner[i], innerDepth), facing);
            }
        }

        private static Vector2[] DisplayContour(float width, float low, float high, float corner)
        {
            var contour = new Vector2[DisplayStations.Length * 2];
            for (int i = 0; i < DisplayStations.Length; i++)
            {
                float t = DisplayStations[i];
                float trim = corner * Mathf.InverseLerp(.88f, 1f, Mathf.Abs(t));
                contour[i] = new Vector2(t * width, low + trim);
                contour[contour.Length - 1 - i] = new Vector2(t * width, high - trim);
            }
            return contour;
        }

        private static Vector2[] ChamferedRect(float minX, float maxX, float minY, float maxY, float cut) => new[]
        {
            new Vector2(minX + cut, minY), new Vector2(maxX - cut, minY), new Vector2(maxX, minY + cut),
            new Vector2(maxX, maxY - cut), new Vector2(maxX - cut, maxY), new Vector2(minX + cut, maxY),
            new Vector2(minX, maxY - cut), new Vector2(minX, minY + cut)
        };

        private readonly struct Fascia
        {
            internal readonly float Width, Height;
            internal readonly Vector3 Forward;
            private readonly Vector3 origin, up, right;
            private readonly float wrap;

            internal Fascia(Vector3 origin, Vector3 up, float width, float height, float wrap, Vector3? across = null)
            {
                var right = across ?? Vector3.right;
                Vector3.OrthoNormalize(ref right, ref up);
                this.origin = origin;
                this.up = up;
                this.right = right;
                this.wrap = wrap;
                Width = width;
                Height = height;
                Forward = Vector3.Cross(right, up);
            }

            internal Vector3 Point(Vector2 point, float depth)
            {
                float span = point.x / Width;
                return origin + right * point.x + up * point.y + Forward * (depth - wrap * span * span);
            }

            internal Vector3 GlassNormal(float x) =>
                (-Forward - Vector3.right * (2f * wrap * x / (Width * Width))).normalized;
        }

        private void Quad(int slot, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing = default)
        {
            var crossing = Vector3.Cross(b - a, c - a);
            if (crossing.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(crossing, facing) < 0f) (b, d) = (d, b);
            var normal = Vector3.Cross(b - a, c - a).normalized;
            AddTriangle(slot, a, b, c, normal);
            if ((d - c).sqrMagnitude > 1e-12f) AddTriangle(slot, a, c, d, normal);
        }

        private void AddTriangle(int slot, Vector3 a, Vector3 b, Vector3 c, Vector3 normal,
            Vector2 u = default, Vector2 v = default, Vector2 w = default)
        {
            Vertex(slot, a, normal, u);
            Vertex(slot, b, normal, v);
            Vertex(slot, c, normal, w);
        }

        private void Vertex(int slot, Vector3 point, Vector3 normal, Vector2 texture)
        {
            triangles[slot].Add(vertices.Count);
            vertices.Add(point);
            normals.Add(normal);
            uv.Add(slot == Housing ? HousingTexel(point, normal) : texture);
        }

        private static Vector2 HousingTexel(Vector3 point, Vector3 normal)
        {
            // Stay on the clean graphite region of the native cockpit atlas.
            float across = Mathf.Abs(normal.x) > .65f ? (point.z - 5.45f) * 3.2f : point.x + .5f;
            float height = Mathf.Abs(normal.y) > .65f ? (point.z - 5.45f) * 3.2f : (point.y - .58f) * 2.1f;
            return new Vector2(Mathf.Lerp(.528f, .595f, across), Mathf.Lerp(.229f, .316f, height));
        }
    }
}
