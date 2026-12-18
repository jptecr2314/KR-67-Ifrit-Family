using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Japensou.NuclearOption.Kr67Family
{
    internal static class NgadPylonIndicator
    {
        private static readonly System.Reflection.FieldInfo Sets = AccessTools.Field(typeof(PylonIndicator), "pylonElementSets");
        private static readonly Type Element = Sets.FieldType.GetElementType();
        private static readonly System.Reflection.FieldInfo Images = AccessTools.Field(Element, "pylonImages");
        private static readonly System.Reflection.FieldInfo Texts = AccessTools.Field(Element, "pylonTexts");

        internal static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(PylonIndicator), nameof(PylonIndicator.Start)),
                prefix: new HarmonyMethod(typeof(NgadPylonIndicator), nameof(BeforeStart)));
        }

        private static void BeforeStart(PylonIndicator __instance)
        {
            GameManager.GetLocalAircraft(out var aircraft);
            if (!aircraft || !aircraft.definition || aircraft.definition.jsonKey != Kr67NgadPlugin.Key)
                return;
            var middle = aircraft.weaponManager.hardpointSets.SingleOrDefault(group => group.name == NgadMiddleStations.GroupName);
            if (middle == null || !(Sets.GetValue(__instance) is Array original) || original.Length != 9)
                return;

            var entries = Array.CreateInstance(Element, original.Length + middle.hardpoints.Count);
            original.CopyTo(entries, 0);
            foreach (var point in middle.hardpoints)
            {
                // The front-view markers are independent of the weapon text boxes.
                // Keep the native layout and add a marker between each wing pair.
                bool left = point.Pylon.name == "pylon_LM";
                var inner = ((Image[])Images.GetValue(original.GetValue(left ? 6 : 2)))[0];
                var outer = ((Image[])Images.GetValue(original.GetValue(left ? 7 : 1)))[0];
                var marker = Object.Instantiate(inner, inner.transform.parent, false);
                marker.name = "hardpoint" + point.HardpointIndex;
                marker.rectTransform.anchoredPosition = Vector2.Lerp(inner.rectTransform.anchoredPosition,
                    outer.rectTransform.anchoredPosition, .5f);
                var entry = Activator.CreateInstance(Element, true);
                Images.SetValue(entry, new[] { marker });
                Texts.SetValue(entry, Array.CreateInstance(Texts.FieldType.GetElementType(), 0));
                entries.SetValue(entry, point.HardpointIndex);
            }
            Sets.SetValue(__instance, entries);
        }
    }
}
