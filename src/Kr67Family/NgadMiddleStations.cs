using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace Japensou.NuclearOption.Kr67Family
{
    internal static class NgadMiddleStations
    {
        internal const string GroupName = "Middle Wing Pylons";
        private static readonly string[] CompactMounts = { "AAM1_single", "AAM2_single", "bomb_500_single" };
        private static readonly System.Reflection.FieldInfo PylonOptions = AccessTools.Field(typeof(Hardpoint), "pylonOptions");
        private static readonly Type PylonOption = PylonOptions.FieldType.GetElementType();
        private static readonly System.Reflection.FieldInfo OptionRenderer = AccessTools.Field(PylonOption, "renderer");

        internal static void Install(Harmony harmony)
        {
            var normalize = new HarmonyMethod(typeof(NgadMiddleStations), nameof(BeforeWeapons));
            harmony.Patch(AccessTools.Method(typeof(WeaponManager), nameof(WeaponManager.InitializeWeaponManager)), prefix: normalize);
            harmony.Patch(AccessTools.Method(typeof(WeaponManager), nameof(WeaponManager.SpawnWeapons)), prefix: normalize);
            harmony.Patch(AccessTools.Method(typeof(Spawner), nameof(Spawner.SpawnAircraft)),
                prefix: new HarmonyMethod(typeof(NgadMiddleStations), nameof(BeforeSpawn)));
            harmony.Patch(AccessTools.PropertySetter(typeof(Aircraft), nameof(Aircraft.Networkloadout)),
                prefix: new HarmonyMethod(typeof(NgadMiddleStations), nameof(BeforeLoadout)));
            harmony.Patch(AccessTools.Method(typeof(SavedLoadout), nameof(SavedLoadout.CreateLoadout), new[] { typeof(WeaponManager) }),
                postfix: new HarmonyMethod(typeof(NgadMiddleStations), nameof(AfterSavedLoadout)));
        }

        internal static Renderer[] Add(Aircraft aircraft, Dictionary<string, AeroPart> parts)
        {
            var manager = aircraft.weaponManager;
            var sets = manager.hardpointSets;
            var inner = sets.Single(set => set.name == "Inner Wing Pylons");
            var outer = sets.Single(set => set.name == "Outer Wing Pylons");
            var middle = new HardpointSet
            {
                name = GroupName,
                precludingHardpointSets = new List<byte>(),
                weaponOptions = new List<WeaponMount> { null }
            };
            middle.weaponOptions.AddRange(outer.weaponOptions.Where(mount =>
                mount && mount.ammo == 1 && CompactMounts.Contains(mount.jsonKey)));
            if (middle.weaponOptions.Count != CompactMounts.Length + 1)
                throw new InvalidOperationException("NGAD middle pylon mount definitions are incomplete.");

            int index = sets.SelectMany(set => set.hardpoints).Max(point => point.HardpointIndex) + 1;
            var renderers = new List<Renderer>(2);
            foreach (string side in new[] { "L", "R" })
            {
                var template = outer.hardpoints.Single(point => point.Pylon && point.Pylon.name == "pylon_" + side + "2");
                var inboard = inner.hardpoints.Single(point => point.Pylon && point.Pylon.name == "pylon_" + side + "1");
                var owner = parts["wing2_" + side];
                var source = template.Pylon.transform;
                if (source.parent != owner.transform || template.transform.parent != source)
                    throw new InvalidOperationException("Unexpected NGAD outer pylon layout.");

                // Center the mounting point in plan view. The vertical offset
                // seats the native carrier against the NG wing's underside.
                var offset = aircraft.transform.InverseTransformVector((inboard.transform.position - template.transform.position) * .5f);
                offset.y = -.065f;
                var support = new GameObject("pylon_" + side + "M") { layer = source.gameObject.layer };
                support.transform.SetParent(owner.transform, false);
                support.transform.SetPositionAndRotation(source.position + aircraft.transform.TransformVector(offset), source.rotation);
                support.transform.localScale = source.localScale;
                support.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
                var renderer = support.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = template.Pylon.sharedMaterials;
                renderer.enabled = false;
                renderers.Add(renderer);

                var anchor = new GameObject("hardpoint_pylon_" + side + "M").transform;
                anchor.SetParent(support.transform, false);
                anchor.localPosition = template.transform.localPosition;
                anchor.localRotation = template.transform.localRotation;
                anchor.localScale = template.transform.localScale;
                var point = new Hardpoint
                {
                    transform = anchor,
                    part = owner,
                    Pylon = renderer,
                    HardpointIndex = index++,
                    bayDoors = Array.Empty<BayDoor>(),
                    BuiltInWeapons = Array.Empty<Weapon>(),
                    BuiltInTurrets = Array.Empty<Turret>()
                };
                var options = Array.CreateInstance(PylonOption, 1);
                var option = Activator.CreateInstance(PylonOption, true);
                OptionRenderer.SetValue(option, renderer);
                options.SetValue(option, 0);
                PylonOptions.SetValue(point, options);
                middle.hardpoints.Add(point);
            }

            // A trailing group preserves the positions used by older saved
            // loadouts and the existing hardpoint indices.
            manager.hardpointSets = sets.Append(middle).ToArray();
            return renderers.ToArray();
        }

        private static void BeforeWeapons(WeaponManager __instance, Aircraft ___aircraft)
        {
            if (___aircraft) Normalize(__instance, ___aircraft.loadout);
        }

        internal static void FitPresets(AircraftParameters parameters, WeaponManager manager)
        {
            parameters.loadouts = parameters.loadouts.Select(original =>
            {
                var preset = new Loadout { weapons = new List<WeaponMount>(original.weapons) };
                Normalize(manager, preset);
                return preset;
            }).ToList();
        }

        private static void BeforeSpawn(GameObject __1, Loadout __2)
        {
            if (__1 && __1.TryGetComponent<Aircraft>(out var aircraft))
                Normalize(aircraft.weaponManager, __2);
        }

        private static void BeforeLoadout(Aircraft __instance, Loadout __0) => Normalize(__instance.weaponManager, __0);

        private static void AfterSavedLoadout(WeaponManager __0, Loadout __result) => Normalize(__0, __result);

        private static void Normalize(WeaponManager manager, Loadout loadout)
        {
            if (!manager || loadout == null) return;
            var sets = manager.hardpointSets;
            if (sets == null || sets.Length == 0 || sets[sets.Length - 1].name != GroupName ||
                !manager.GetComponentInParent<Aircraft>(true)?.GetComponent<NgadFlightControls>()) return;
            int index = sets.Length - 1;
            if (loadout.weapons.Count == index)
                loadout.weapons.Add(null);
            if (loadout.weapons.Count > index && !sets[index].weaponOptions.Contains(loadout.weapons[index]))
                loadout.weapons[index] = null;
        }
    }
}
