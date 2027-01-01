using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace JpT.NuclearOption.Kr67Family
{
    // The tanker owns the radio, probe, fuel accounting and network authority.
    // Only add receiver eligibility and fit its hardware to the Ifrit cheek.
    internal static class Kr67Refueling
    {
        private static readonly HashSet<string> Keys = new HashSet<string> {
            "Multirole1", "JP_KR67_B", "JP_KR67_E", "JP_KRB67_A", "JP_KRB67_B", "JP_KR67_NGAD",
            "JP_KR67_EKT", "JP_KR67_X2", "JP_KR67_U", "JP_KR67_Z"
        };

        private sealed class Port
        {
            internal Type Receiver, Well;
            internal FieldInfo Owner, Normal, Point;
        }

        private static readonly Dictionary<Type, Port> Ports = new Dictionary<Type, Port>();
        private static readonly ConditionalWeakTable<object,Kr67ProbeBay> Bays = new ConditionalWeakTable<object,Kr67ProbeBay>();
        private static HashSet<string> vortex;
        private static string[] additions;

        internal static void Install(Harmony harmony, ManualLogSource log)
        {
            Bind(harmony, log, "fs20vortexfamily", "Vortex.Buddy.", "Vortex.Buddy.BuddyPlugin", true);
            Bind(harmony, log, "jp.nuclearoption.mercatorvtol", "JP.MercatorVtol.Receiver.", "JP.MercatorVtol.KC75", false);
        }

        private static void Bind(Harmony harmony, ManualLogSource log, string id, string ns, string registry, bool buddy)
        {
            if (!Chainloader.PluginInfos.TryGetValue(id, out var plugin) || !plugin.Instance) return;
            try
            {
                var assembly = plugin.Instance.GetType().Assembly;
                var api = assembly.GetType(registry, true);
                var receiver = assembly.GetType(ns + "BuddyReceiver", true);
                var well = assembly.GetType(ns + "BuddyPortWell", true);
                var family = AccessTools.Field(api, "Family")?.GetValue(null) as HashSet<string>;
                var build = AccessTools.Method(well, "Build", new[] { typeof(Transform), typeof(bool) });
                var fit = AccessTools.Method(receiver, "Fit", new[] { typeof(Aircraft) });
                var pose = AccessTools.Method(receiver, "Pose", new[]{typeof(float)});
                var open = AccessTools.Method(well, "Pose", new[]{typeof(float)});
                var release = AccessTools.Method(well, "Release", Type.EmptyTypes);
                var register = buddy ? AccessTools.Method(api, "Register", new[] { typeof(Encyclopedia) }) : null;
                var port = new Port {
                    Receiver = receiver, Well = well, Owner = AccessTools.Field(receiver, "craft"),
                    Normal = AccessTools.Field(receiver, "normal"), Point = AccessTools.Field(receiver, "basePoint")
                };
                if (family == null || build?.ReturnType != well || !build.IsStatic ||
                    pose == null || open == null || release == null ||
                    AccessTools.Method(well, "Read", new[]{typeof(Mesh)}) == null ||
                    AccessTools.Field(receiver,"tube")?.FieldType != typeof(Transform) ||
                    fit == null || fit.IsStatic || port.Owner?.FieldType != typeof(Aircraft) ||
                    port.Normal?.FieldType != typeof(Vector3) || port.Point?.FieldType != typeof(Vector3) ||
                    AccessTools.Constructor(well) == null || (buddy && register == null))
                    throw new MissingMemberException("Unsupported receiver interface");
                Ports[well] = Ports[receiver] = port;
                HarmonyMethod Hook(string method) => new HarmonyMethod(typeof(Kr67Refueling), method);
                harmony.Patch(pose, postfix: Hook(nameof(Swing)));
                harmony.Patch(open, postfix: Hook(nameof(Open)));
                harmony.Patch(release, postfix: Hook(nameof(Release)));
                harmony.Patch(build, prefix: Hook(nameof(UseIfritMount)));
                harmony.Patch(fit, postfix: Hook(nameof(Align)));
                if (buddy)
                {
                    // BuddyPlugin uses the same set to find donor hardpoints during registration.
                    // Keep those passes restricted to its own aircraft, including on reload.
                    vortex = family;
                    additions = new List<string>(Keys).FindAll(k => !family.Contains(k)).ToArray();
                    harmony.Patch(register, prefix: Hook(nameof(BeforeStores)), postfix: Hook(nameof(AfterStores)));
                    AfterStores();
                }
                else family.UnionWith(Keys);
                log.LogInfo("Ifrit receiver enabled for " + id + " " + plugin.Metadata.Version);
            }
            catch (Exception e)
            {
                log.LogWarning("Ifrit refueling unavailable for " + id + ": " + e);
            }
        }

        private static void BeforeStores() => vortex.ExceptWith(additions);
        private static void AfterStores() => vortex.UnionWith(additions);
        private static bool IsIfrit(Aircraft plane) => plane && plane.definition && Keys.Contains(plane.definition.jsonKey);

        // Keep the tanker flight, timing and network code. Substitute only the
        // Ifrit's port-side mesh, pivot and outward swing on both peers.
        private static bool UseIfritMount(Transform __0, MethodBase __originalMethod, ref object __result)
        {
            var port = Ports[__originalMethod.DeclaringType];
            var component = __0.GetComponent(port.Receiver);
            if (!component || !IsIfrit(port.Owner.GetValue(component) as Aircraft)) return true;
            var bay = new Kr67ProbeBay();
            try
            {
                bay.Fit(component,port.Well);
                __result = Activator.CreateInstance(port.Well, true);
                Bays.Add(component,bay);
                Bays.Add(__result,bay);
            }
            catch(Exception e)
            {
                bay.Release();
                __result = null;
                Debug.LogWarning("[KR-67] Cannot fit port refueling hatch: " + e);
            }
            return false;
        }

        private static void Open(object __instance, float __0)
        {
            if(Bays.TryGetValue(__instance,out var bay))bay.Open(__0);
        }

        private static void Swing(object __instance, float __0)
        {
            if(Bays.TryGetValue(__instance,out var bay))bay.Swing((Component)__instance,__0);
        }

        private static void Release(object __instance)
        {
            if(Bays.TryGetValue(__instance,out var bay))bay.Release();
            Bays.Remove(__instance);
        }

        private static void Align(object __instance, Aircraft __0)
        {
            if (!IsIfrit(__0) || !Bays.TryGetValue(__instance,out _)) return;
            var port = Ports[__instance.GetType()];
            port.Normal.SetValue(__instance, Kr67ProbeBay.Normal);
            port.Point.SetValue(__instance, Kr67ProbeBay.Root - Kr67ProbeBay.Normal*.011f);
        }
    }
}
