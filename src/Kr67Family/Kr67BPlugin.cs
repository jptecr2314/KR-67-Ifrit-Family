using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;
using Mirage;
using NuclearOption.SavedMission;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Japensou.NuclearOption.Kr67Family
{
    [BepInPlugin("jp.kr67ifritfamily.tandem", "KR-67B Ifrit", "0.1.17")]
    [BepInDependency("com.nikkorap.blueprinter")]
    public sealed class Kr67BPlugin : BaseUnityPlugin
    {
        public const string Key = "JP_KR67_B";
        private const string DonorKey = "Multirole1";
        private const int PrefabHash = 0x67670005;
        private static readonly AccessTools.FieldRef<Hangar, AircraftDefinition[]> Allowed =
            AccessTools.FieldRefAccess<Hangar, AircraftDefinition[]>("availableAircraft");
        private static Kr67BPlugin instance;
        private AircraftDefinition donor, variant;

        private void Awake()
        {
            instance = this;
            var harmony = new Harmony(Info.Metadata.GUID);
            var apply = AccessTools.Method(AccessTools.TypeByName("Blueprinter.PatchRunner"), "ApplyAllOps");
            harmony.Patch(apply, postfix: new HarmonyMethod(typeof(Kr67BPlugin), nameof(RegisterAfterBlueprinter)) { priority = Priority.Last });
            harmony.Patch(AccessTools.Method(typeof(Hangar), "Awake"), postfix: new HarmonyMethod(typeof(Kr67BPlugin), nameof(ExtendHangar)));
            harmony.Patch(AccessTools.Method(typeof(LiveryMetaData), nameof(LiveryMetaData.CheckAircraft)),
                postfix: new HarmonyMethod(typeof(Kr67BPlugin), nameof(AllowDonorLiveries)));
            Kr67BStores.Install(harmony, Key);
            Kr67BPylonIndicator.Install(harmony);
            Kr67Multicrew.Install(this, Config, Logger);
        }

        private static void RegisterAfterBlueprinter(Encyclopedia __0)
        {
            if (instance.variant) return;
            try { instance.Register(__0); }
            catch (Exception ex) { instance.Logger.LogError(ex); }
        }

        private static void AllowDonorLiveries(LiveryMetaData __instance, AircraftDefinition __0, ref bool __result)
        {
            if (!__result && instance.variant && __0 == instance.variant)
                __result = __instance.CheckAircraft(instance.donor);
        }

        private static void ExtendHangar(Hangar __instance)
        {
            var definitions = Allowed(__instance);
            if (instance.variant && definitions != null && definitions.Contains(instance.donor) && !definitions.Contains(instance.variant))
                Allowed(__instance) = definitions.Append(instance.variant).ToArray();
        }

        private void Register(Encyclopedia catalog)
        {
            donor = catalog.aircraft.Single(x => x && x.jsonKey == DonorKey);
            if (Encyclopedia.Lookup.ContainsKey(Key) || catalog.IndexLookup.OfType<UnitDefinition>().Any(x =>
                x && x.unitPrefab && x.unitPrefab.TryGetComponent<NetworkIdentity>(out var id) && id.PrefabHash == PrefabHash))
                throw new InvalidOperationException("The KR-67B definition or prefab hash is already registered.");

            var holder = new GameObject("KR-67B template");
            holder.SetActive(false);
            DontDestroyOnLoad(holder);
            var definition = Instantiate(donor);
            var parameters = Instantiate(donor.aircraftParameters);
            var resources = new List<Object>();
            try
            {
                var prefab = Instantiate(donor.unitPrefab, holder.transform, false);
                var aircraft = prefab.GetComponent<Aircraft>();
                var directory = Path.GetDirectoryName(Info.Location);
                using (var input = new BinaryReader(File.OpenRead(Path.Combine(directory, "tandem.mesh"))))
                    Kr67BVisual.Assemble(aircraft, input, resources, directory);

                parameters.loadouts = parameters.loadouts.Select(original =>
                {
                    var preset = new Loadout { weapons = new List<WeaponMount>(original.weapons) };
                    Kr67BStores.Normalize(aircraft, preset);
                    return preset;
                }).ToList();
                definition.name = definition.jsonKey = prefab.name = Key;
                definition.code = "KR-67B";
                definition.unitName = "KR-67B Ifrit";
                definition.description = "Tandem-seat Ifrit with additional intake, ventral and wingtip stations. Ventral loads interlock the side weapon bays.";
                definition.value = donor.value + 5f;
                parameters.aircraftName = definition.unitName;
                definition.aircraftParameters = parameters;
                definition.unitPrefab = prefab;
                ((Unit)aircraft).definition = definition;
                prefab.GetComponent<NetworkIdentity>().PrefabHash = PrefabHash;
                prefab.SetActive(true);
                ((INetworkDefinition)definition).LookupIndex = catalog.IndexLookup.Count;
                catalog.IndexLookup.Add(definition);
                Encyclopedia.Lookup.Add(Key, definition);
                catalog.aircraft.Add(definition);
            }
            catch
            {
                if (Encyclopedia.Lookup.TryGetValue(Key, out var entry) && entry == definition)
                    Encyclopedia.Lookup.Remove(Key);
                catalog.IndexLookup.Remove(definition);
                catalog.aircraft.Remove(definition);
                Destroy(holder);
                Destroy(parameters);
                Destroy(definition);
                foreach (var resource in resources) Destroy(resource);
                throw;
            }
            variant = definition;
            foreach (var hangar in Resources.FindObjectsOfTypeAll<Hangar>()) ExtendHangar(hangar);
            Logger.LogInfo($"Registered {variant.unitName}: {donor.value} -> {variant.value} million.");
        }
    }
}
