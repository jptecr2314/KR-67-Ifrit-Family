using System.Collections;
using HarmonyLib;
using UnityEngine;

namespace Japensou.NuclearOption.Kr67Family
{
    internal static class Kr67Shutdown
    {
        static bool quitting;

        internal static void Install(Harmony harmony)
        {
            Application.quitting += () => quitting = true;
            harmony.Patch(AccessTools.Method(typeof(Airbase), "ShowSlectionObjects"),
                prefix: new HarmonyMethod(typeof(Kr67Shutdown), nameof(HideSurvivors)));
            harmony.Patch(AccessTools.Method(typeof(RadarWarning), "OnDestroy"),
                prefix: new HarmonyMethod(typeof(Kr67Shutdown), nameof(HasRadarOwner)));
        }

        // During shutdown the airbase may have lost some renderers before
        // AircraftSelectionMenu destroys its preview. Leave the menu teardown intact.
        static bool HideSurvivors(bool __0, GameObject[] ___selectionObjects)
        {
            if (!quitting || __0) return true;
            if (___selectionObjects == null) return false;
            foreach (var item in ___selectionObjects)
            {
                if (item) continue;
                foreach (var remaining in ___selectionObjects)
                    if (remaining) remaining.SetActive(false);
                Debug.Log("[KR-67] Closed selector after airbase objects were unloaded.");
                return false;
            }
            return true;
        }

        // Start subscribes to three aircraft events. A HUD destroyed before Start
        // has neither an owner nor subscriptions. A destroyed Unity object with a
        // managed reference must still be unsubscribed by the game.
        static bool HasRadarOwner(RadarWarning __instance, Aircraft ___aircraft)
        {
            if (!quitting || !ReferenceEquals(___aircraft, null)) return true;
            var state = Traverse.Create(__instance);
            foreach (var name in new[]{"radarWarningIcons", "jammingIcons"})
            {
                var icons = state.Field(name).GetValue<IList>();
                if (icons == null) continue;
                foreach (var icon in icons)
                    if (icon != null) Traverse.Create(icon).Method("Remove").GetValue();
            }
            Debug.Log("[KR-67] Released unbound radar display during shutdown.");
            return false;
        }
    }
}
