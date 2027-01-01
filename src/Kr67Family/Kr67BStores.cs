using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace JpT.NuclearOption.Kr67Family
{
    internal static class Kr67BStores
    {
        private const string SideBays = "Side Weapon Bays";
        private const string ForwardVentral = "Forward Ventral Pylons";
        private const string AftVentral = "Aft Ventral Pylons";
        private static readonly string[] Names = { "Intake Pylons", ForwardVentral, AftVentral, "Wingtip Rails" };
        private static readonly string[][] Mounts =
        {
            new[] { "AAM3_single", "AGM1_single", "AGM1_double_line", "bomb_125_single", "bomb_250_single", "bomb_glide1_single", "bomb_500_single", "Rocket2_4Pod" },
            new[] { "AAM3_single", "AAM1_single", "AAM2_single", "AAM4_single", "AGM1_single", "AGM1_double", "AGM1_double_line", "AGM_heavy_single",
                "bomb_125_single", "bomb_250_single", "bomb_glide1_single", "bomb_500_single", "Rocket2_4Pod" },
            new[] { "AAM3_single", "AAM2_single", "AAM4_single", "AGM1_single", "AGM1_double_line", "AGM_heavy_single",
                "bomb_125_single", "bomb_250_single", "bomb_glide1_single", "bomb_500_single", "Rocket2_4Pod" },
            new[] { "AAM3_single", "AAM1_single", "AAM2_single", "AAM4_single" }
        };
        private static readonly System.Reflection.FieldInfo PylonOptions = AccessTools.Field(typeof(Hardpoint), "pylonOptions");
        private static readonly Type PylonOption = PylonOptions.FieldType.GetElementType();
        private static readonly System.Reflection.FieldInfo PylonRenderer = AccessTools.Field(PylonOption, "renderer");
        private static readonly AccessTools.FieldRef<Hardpoint, GameObject> SpawnedPrefab =
            AccessTools.FieldRefAccess<Hardpoint, GameObject>("spawnedPrefab");
        private static readonly AccessTools.FieldRef<BayDoor, float> OpenTimer = AccessTools.FieldRefAccess<BayDoor, float>("openTimer");
        private static readonly AccessTools.FieldRef<WeaponManager, Dictionary<int, List<Weapon>>> Mounted =
            AccessTools.FieldRefAccess<WeaponManager, Dictionary<int, List<Weapon>>>("HardpointsIndexes");
        private static string aircraftKey;

        internal static void Install(Harmony harmony, string key, bool patchNormalization = true)
        {
            aircraftKey = key;
            var beforeWeapons = patchNormalization ? new HarmonyMethod(typeof(Kr67BStores), nameof(BeforeWeapons)) : null;
            harmony.Patch(AccessTools.Method(typeof(WeaponManager), nameof(WeaponManager.SpawnWeapons)),
                prefix: beforeWeapons, postfix: new HarmonyMethod(typeof(Kr67BStores), nameof(AfterWeapons)));
            harmony.Patch(AccessTools.Method(typeof(BayDoor), nameof(BayDoor.OpenDoor)),
                prefix: new HarmonyMethod(typeof(Kr67BStores), nameof(BeforeOpenSideBay)));
            if (!patchNormalization) return;
            harmony.Patch(AccessTools.Method(typeof(WeaponManager), nameof(WeaponManager.InitializeWeaponManager)), prefix: beforeWeapons);
            harmony.Patch(AccessTools.PropertySetter(typeof(Aircraft), nameof(Aircraft.Networkloadout)),
                prefix: new HarmonyMethod(typeof(Kr67BStores), nameof(BeforeNetworkLoadout)));
            harmony.Patch(AccessTools.Method(typeof(Spawner), nameof(Spawner.SpawnAircraft)),
                prefix: new HarmonyMethod(typeof(Kr67BStores), nameof(BeforeSpawn)));
            harmony.Patch(AccessTools.Method(typeof(WeaponManager), nameof(WeaponManager.SelectAIAircraftWeapons)),
                postfix: new HarmonyMethod(typeof(Kr67BStores), nameof(AfterAiLoadout)));
        }

        internal static void Add(Aircraft aircraft, Hardpoint[] stations)
        {
            var manager = aircraft.weaponManager;
            var original = manager.hardpointSets;
            int pairs = original.Any(set => set.name == "Wingtip Rails") ? 3 : 4;
            if (stations.Length != pairs * 2) throw new ArgumentException("Unexpected number of tandem stations.", nameof(stations));
            var side = original.Single(set => set.name == SideBays);
            side.precludingHardpointSets = new List<byte>(side.precludingHardpointSets)
                { checked((byte)(original.Length + 1)), checked((byte)(original.Length + 2)) };
            foreach (var door in side.hardpoints.SelectMany(point => point.bayDoors).Distinct())
                if (door) door.gameObject.AddComponent<Kr67BHeaterInterlock>().Aircraft = aircraft;
            int index = original.SelectMany(set => set.hardpoints).Max(point => point.HardpointIndex) + 1;
            var groups = new List<HardpointSet>(pairs);
            for (int i = 0; i < pairs; i++)
            {
                var group = new HardpointSet { name = Names[i], precludingHardpointSets = new List<byte>(), weaponOptions = new List<WeaponMount> { null } };
                foreach (string key in Mounts[i])
                {
                    var mount = Encyclopedia.WeaponLookup[key];
                    if (!mount || !mount.prefab || !((INetworkDefinition)mount).LookupIndex.HasValue)
                        throw new InvalidOperationException("The native mount is missing from the network catalog: " + key);
                    group.weaponOptions.Add(mount);
                }
                for (int j = 0; j < 2; j++)
                {
                    var point = stations[i * 2 + j];
                    point.HardpointIndex = index++;
                    var options = Array.CreateInstance(PylonOption, 1);
                    var option = Activator.CreateInstance(PylonOption, true);
                    PylonRenderer.SetValue(option, point.Pylon);
                    options.SetValue(option, 0);
                    PylonOptions.SetValue(point, options);
                    group.hardpoints.Add(point);
                }
                groups.Add(group);
            }
            manager.hardpointSets = original.Concat(groups).ToArray();
        }

        internal static void Normalize(Aircraft aircraft, Loadout loadout) => Normalize(aircraft.weaponManager, loadout);

        internal static void Normalize(WeaponManager manager, Loadout loadout)
        {
            if (!manager || loadout?.mounts == null) return;
            var sets = manager.hardpointSets;
            int start = FirstStation(sets);
            if (start < 0) return;
            while (loadout.mounts.Count < sets.Length) loadout.mounts.Add(Loadout.Mount.Empty);
            if (loadout.mounts.Count > sets.Length)
                loadout.mounts.RemoveRange(sets.Length, loadout.mounts.Count - sets.Length);
            for (int i = start; i < sets.Length; i++)
                if (!sets[i].weaponOptions.Contains(loadout.mounts[i].WeaponMount)) loadout.mounts[i] = Loadout.Mount.Empty;
            int side = Array.FindIndex(sets, set => set.name == SideBays);
            if (sets[side].BlockedByOtherHardpoint(loadout))
                loadout.mounts[side] = Loadout.Mount.Empty;
        }

        internal static int FirstStation(HardpointSet[] sets)
        {
            if (sets == null) return -1;
            int index = Array.FindIndex(sets, set => set.name == Names[0]);
            return index >= 0 && sets.Length >= index + 3 && sets[index + 1].name == ForwardVentral &&
                sets[index + 2].name == AftVentral ? index : -1;
        }

        private static bool HasVentralStores(Aircraft aircraft)
        {
            var manager = aircraft.weaponManager;
            var mounted = Mounted(manager);
            if (mounted == null) return false;
            var sets = manager.hardpointSets;
            int start = FirstStation(sets);
            if (start < 0) return false;
            for (int i = start + 1; i <= start + 2; i++)
                foreach (var point in sets[i].hardpoints)
                    if (point.part && !point.part.IsDetached() && mounted.TryGetValue(point.HardpointIndex, out var stores) &&
                        stores.Any(weapon => weapon && weapon.ammo > 0))
                        return true;
            return false;
        }

        private static bool BeforeOpenSideBay(BayDoor __instance)
        {
            if (!__instance.name.StartsWith("sideBayDoor_", StringComparison.Ordinal)) return true;
            var interlock = __instance.GetComponent<Kr67BHeaterInterlock>();
            return !interlock || !interlock.Aircraft || !HasVentralStores(interlock.Aircraft);
        }

        private static void BeforeWeapons(WeaponManager __instance, Aircraft ___aircraft) =>
            NormalizeOwned(___aircraft, ___aircraft ? __instance.GetCurrentLoadout() : null);

        private static void BeforeNetworkLoadout(Aircraft __instance, Loadout __0) => NormalizeOwned(__instance, __0);

        private static void AfterAiLoadout(Aircraft ___aircraft, Loadout __result) => NormalizeOwned(___aircraft, __result);

        private static void BeforeSpawn(GameObject __1, Loadout __2)
        {
            if (__1 && __1.TryGetComponent<Aircraft>(out var aircraft)) NormalizeOwned(aircraft, __2);
        }

        private static bool Owns(Aircraft aircraft) => aircraft && aircraft.definition && aircraft.definition.jsonKey == aircraftKey;

        private static void NormalizeOwned(Aircraft aircraft, Loadout loadout)
        {
            if (Owns(aircraft)) Normalize(aircraft, loadout);
            // Older B presets appended four sets after the seven original groups.
            else if (aircraftKey == "JP_KR67_E" && aircraft && aircraft.definition &&
                aircraft.definition.jsonKey == "JP_KR67_B" && loadout?.mounts != null)
            {
                int limit = aircraft.weaponManager.hardpointSets.Length;
                if (loadout.mounts.Count > limit) loadout.mounts.RemoveRange(limit, loadout.mounts.Count - limit);
            }
        }

        private static void AfterWeapons(WeaponManager __instance, Aircraft ___aircraft)
        {
            if (!Owns(___aircraft)) return;
            var sets = __instance.hardpointSets;
            int start = FirstStation(sets);
            if (start < 0) return;
            if (HasVentralStores(___aircraft))
                foreach (var point in sets.Single(set => set.name == SideBays).hardpoints)
                    foreach (var door in point.bayDoors)
                        if (door) OpenTimer(door) = 0f;
            for (int i = start; i < sets.Length; i++)
                foreach (var point in sets[i].hardpoints)
                {
                    var rack = SpawnedPrefab(point);
                    if (!rack) continue;
                    // The station carries the fitted rail. Remove only the donor mount's top-level rail.
                    foreach (Transform child in rack.transform)
                        if (child.name == "pylon" || child.name.StartsWith("pylon (", StringComparison.Ordinal))
                            if (child.TryGetComponent<Renderer>(out var duplicate)) duplicate.enabled = false;
                }
        }
    }

    internal sealed class Kr67BHeaterInterlock : MonoBehaviour
    {
        [SerializeField] internal Aircraft Aircraft;
    }
}
