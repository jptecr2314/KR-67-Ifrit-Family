using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Japensou.NuclearOption.Kr67Family
{
    internal static class Kr67BPylonIndicator
    {
        private static readonly System.Reflection.FieldInfo Sets = AccessTools.Field(typeof(PylonIndicator), "pylonElementSets");
        private static readonly Type Element = Sets.FieldType.GetElementType();
        private static readonly System.Reflection.FieldInfo Images = AccessTools.Field(Element, "pylonImages");
        private static readonly System.Reflection.FieldInfo Texts = AccessTools.Field(Element, "pylonTexts");

        internal static void Install(Harmony harmony) =>
            harmony.Patch(AccessTools.Method(typeof(PylonIndicator), nameof(PylonIndicator.Start)),
                prefix: new HarmonyMethod(typeof(Kr67BPylonIndicator), nameof(BeforeStart)));

        private static void BeforeStart(PylonIndicator __instance)
        {
            GameManager.GetLocalAircraft(out var aircraft);
            if (!aircraft || !aircraft.definition || aircraft.definition.jsonKey != Kr67BPlugin.Key) return;
            var original = (Array)Sets.GetValue(__instance);
            if (original.Length != 9) return;
            var groups = aircraft.weaponManager.hardpointSets;
            var additions = groups.Skip(groups.Length - 4).ToArray();
            var expanded = Array.CreateInstance(Element, additions.SelectMany(g => g.hardpoints).Max(p => p.HardpointIndex) + 1);
            original.CopyTo(expanded, 0);
            for (int group = 0; group < additions.Length; group++)
                foreach (var station in additions[group].hardpoints)
                {
                    bool port = aircraft.transform.InverseTransformPoint(station.transform.position).x < 0;
                    var inner = ((Image[])Images.GetValue(original.GetValue(port ? 6 : 2)))[0];
                    var outer = ((Image[])Images.GetValue(original.GetValue(port ? 7 : 1)))[0];
                    var marker = Object.Instantiate(inner, inner.transform.parent, false);
                    marker.name = "KR-67B hardpoint " + station.HardpointIndex;
                    Vector2 step = (outer.rectTransform.anchoredPosition - inner.rectTransform.anchoredPosition);
                    float separation = Mathf.Max(step.magnitude, inner.rectTransform.rect.height);
                    float lateral = group == 3 ? 2f : group == 0 ? -.3f : -.8f;
                    float below = group == 3 ? 0 : group == 2 ? -1.2f : -.65f;
                    marker.rectTransform.anchoredPosition = inner.rectTransform.anchoredPosition +
                        step * lateral + Vector2.up * (separation * below);
                    marker.rectTransform.sizeDelta *= .72f;

                    var entry = Activator.CreateInstance(Element, true);
                    Images.SetValue(entry, new[] { marker });
                    Texts.SetValue(entry, Array.CreateInstance(Texts.FieldType.GetElementType(), 0));
                    expanded.SetValue(entry, station.HardpointIndex);
                }
            for (int i = original.Length; i < expanded.Length; i++)
                if (expanded.GetValue(i) == null)
                {
                    var entry = Activator.CreateInstance(Element, true);
                    Images.SetValue(entry, Array.Empty<Image>());
                    Texts.SetValue(entry, Array.CreateInstance(Texts.FieldType.GetElementType(), 0));
                    expanded.SetValue(entry, i);
                }
            Sets.SetValue(__instance, expanded);
        }
    }
}
