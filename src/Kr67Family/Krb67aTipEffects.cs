using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Japensou.NuclearOption.Kr67Family
{
    internal static class Krb67aTipEffects
    {
        private static readonly System.Reflection.FieldInfo Lights = AccessTools.Field(typeof(NavLights), "navLights");
        private static readonly System.Reflection.FieldInfo Emitters = AccessTools.Field(typeof(VaporEffect), "emitters");

        internal static HashSet<Renderer> Fit(Aircraft aircraft, IReadOnlyDictionary<string, AeroPart> parts,
            List<Renderer> close)
        {
            var root = aircraft.transform;
            var nav = aircraft.GetComponentInChildren<NavLights>(true);
            var vapor = aircraft.GetComponent<VaporEffect>();
            if (!nav || !vapor) throw new InvalidOperationException("The Ifrit's wingtip lights or vapor system are missing.");
            var lamps = (Array)Lights.GetValue(nav);
            var vortices = (VaporEmitter[])Emitters.GetValue(vapor);
            var retained = new HashSet<Renderer>();

            foreach (string side in new[] { "L", "R" })
            {
                string ownerName = "wingtip_" + side;
                float sign = side == "R" ? 1f : -1f;
                var owner = parts[ownerName];
                var fixedTip = close.Single(r => r.name.Contains(" | Asa fixa " + side + " | " + ownerName));
                var flap = close.Single(r => r.name.Contains(" | Flap da ponta " + side + " | Superior"));
                var skin = Points(root, fixedTip, out var triangles);
                float span = skin.Max(point => point.x * sign);
                float front = skin.Where(point => point.x * sign > span - .04f).Max(point => point.z);
                float lampX = sign * (span - .11f);
                float lampZ = front - .20f;
                float lampY = UpperSurface(skin, triangles, lampX, lampZ);
                var lamp = root.TransformPoint(new Vector3(lampX, lampY + .003f, lampZ));
                retained.Add(FitLamp(lamps, side, owner, lamp, root.up));

                var trailing = Points(root, flap, out _).Where(p => p.x * sign > span - .05f)
                    .OrderBy(p => p.z).ThenByDescending(p => p.y).First();
                var trail = root.TransformPoint(trailing + new Vector3(sign * .015f, .022f, -.025f));
                var emitter = vortices.Single(e => e.particles && string.Equals(e.particles.name, "wingtipvortex_" + side, StringComparison.OrdinalIgnoreCase));
                var source = emitter.particles.transform;
                var origins = emitter.emitTransforms;
                if (origins == null || origins.Length == 0) throw new InvalidOperationException("Missing native wingtip vortex origins: " + side);
                source.SetParent(owner.transform, true);
                source.position = trail;
                for (int i = 0; i < origins.Length; i++)
                {
                    var reference = origins[i];
                    var anchor = new GameObject("KRB-67 vortex " + side).transform;
                    anchor.SetParent(flap.transform, false);
                    anchor.SetPositionAndRotation(trail, reference ? reference.rotation : root.rotation);
                    origins[i] = anchor;
                }
            }
            return retained;
        }

        internal static Renderer FitLamp(Array lamps, string side, AeroPart owner, Vector3 tip, Vector3 up, Transform carrier = null)
        {
            for (int i = 0; i < lamps.Length; i++)
            {
                var entry = lamps.GetValue(i);
                var type = entry.GetType();
                var renderer = (Renderer)AccessTools.Field(type, "renderer").GetValue(entry);
                if (!renderer || !string.Equals(renderer.name, "navlight_" + side, StringComparison.OrdinalIgnoreCase)) continue;
                var filter = renderer.GetComponent<MeshFilter>();
                if (!filter || !filter.sharedMesh) throw new InvalidOperationException("Missing navigation lens: " + side);
                var bounds = filter.sharedMesh.bounds;
                var center = renderer.transform.TransformPoint(bounds.center);
                var extent = bounds.extents;
                var frame = renderer.transform;
                float lensHalfHeight = Mathf.Abs(Vector3.Dot(frame.TransformVector(Vector3.right * extent.x), up)) +
                    Mathf.Abs(Vector3.Dot(frame.TransformVector(Vector3.up * extent.y), up)) +
                    Mathf.Abs(Vector3.Dot(frame.TransformVector(Vector3.forward * extent.z), up));
                Vector3 shift = tip + up * lensHalfHeight * .35f - center;
                var effects = ((GameObject[])AccessTools.Field(type, "objects").GetValue(entry) ?? Array.Empty<GameObject>())
                    .Where(effect => effect && !effect.transform.IsChildOf(renderer.transform)).Select(effect => effect.transform).ToArray();
                foreach (var effect in effects.Where(effect => !effects.Any(parent => parent != effect && effect.IsChildOf(parent))))
                {
                    effect.SetParent(carrier ? carrier : owner.transform, true);
                    effect.position += shift;
                }
                renderer.transform.SetParent(carrier ? carrier : owner.transform, true);
                renderer.transform.position += shift;
                AccessTools.Field(type, "part").SetValue(entry, owner);
                lamps.SetValue(entry, i);
                return renderer;
            }
            throw new InvalidOperationException("Missing native wingtip light entry: " + side);
        }

        private static Vector3[] Points(Transform root, Renderer renderer, out int[] triangles)
        {
            var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
            var world = root.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            triangles = mesh.triangles;
            return mesh.vertices.Select(world.MultiplyPoint3x4).ToArray();
        }

        private static float UpperSurface(Vector3[] points, int[] triangles, float x, float z)
        {
            float top = float.NegativeInfinity;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var a = points[triangles[i]];
                var b = points[triangles[i + 1]] - a;
                var c = points[triangles[i + 2]] - a;
                float det = b.x * c.z - b.z * c.x;
                if (Mathf.Abs(det) < 1e-8f) continue;
                float u = ((x - a.x) * c.z - (z - a.z) * c.x) / det;
                float v = (b.x * (z - a.z) - b.z * (x - a.x)) / det;
                if (u >= 0f && v >= 0f && u + v <= 1f) top = Mathf.Max(top, a.y + b.y * u + c.y * v);
            }
            if (float.IsNegativeInfinity(top)) throw new InvalidOperationException("No native wing skin under the navigation lens.");
            return top;
        }
    }
}
