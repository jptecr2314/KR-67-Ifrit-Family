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

namespace JpT.NuclearOption.Kr67Family
{
    [BepInPlugin("jp.kr67ifritfamily.tandem", "KR-67B Ifrit", "0.1.24")]
    [BepInDependency("com.nikkorap.blueprinter")]
    public sealed class Kr67BPlugin : BaseUnityPlugin
    {
        public const string Key = "JP_KR67_B";
        internal const string Strit = "JP_KR67_E";
        private const string DonorKey = "Multirole1";
        private const int PrefabHash = 0x67670005;
        private static readonly AccessTools.FieldRef<Hangar, AircraftDefinition[]> Allowed =
            AccessTools.FieldRefAccess<Hangar, AircraftDefinition[]>("availableAircraft");
        private static Kr67BPlugin instance;
        private AircraftDefinition donor, variant, strit;

        private void Awake()
        {
            instance = this;
            var harmony = new Harmony(Info.Metadata.GUID);
            var apply = AccessTools.Method(AccessTools.TypeByName("Blueprinter.PatchRunner"), "ApplyAllOps");
            harmony.Patch(apply, postfix: new HarmonyMethod(typeof(Kr67BPlugin), nameof(RegisterAfterBlueprinter)) { priority = Priority.Last });
            harmony.Patch(AccessTools.Method(typeof(Hangar), "Awake"), postfix: new HarmonyMethod(typeof(Kr67BPlugin), nameof(ExtendHangar)));
            harmony.Patch(AccessTools.Method(typeof(LiveryMetaData), nameof(LiveryMetaData.CheckAircraft)),
                postfix: new HarmonyMethod(typeof(Kr67BPlugin), nameof(AllowDonorLiveries)));
            Kr67BStores.Install(harmony, Strit);
            Kr67BPylonIndicator.Install(harmony);
            Kr67Multicrew.Install(this, Config, Logger);
        }

        private static void RegisterAfterBlueprinter(Encyclopedia __0)
        {
            try
            {
                if (!instance.variant) instance.variant = instance.Register(__0, Key, PrefabHash, false);
                if (!instance.strit) instance.strit = instance.Register(__0, Strit, 0x67670104, true);
                foreach (var hangar in Resources.FindObjectsOfTypeAll<Hangar>()) ExtendHangar(hangar);
            }
            catch (Exception ex) { instance.Logger.LogError(ex); }
        }

        private static void AllowDonorLiveries(LiveryMetaData __instance, AircraftDefinition __0, ref bool __result)
        {
            if (!__result && __0 && (__0 == instance.variant || __0 == instance.strit))
                __result = __instance.CheckAircraft(instance.donor);
        }

        private static void ExtendHangar(Hangar __instance)
        {
            var definitions = Allowed(__instance);
            if (definitions == null || !definitions.Contains(instance.donor)) return;
            if (instance.variant && !definitions.Contains(instance.variant)) definitions = definitions.Append(instance.variant).ToArray();
            if (instance.strit && !definitions.Contains(instance.strit)) definitions = definitions.Append(instance.strit).ToArray();
            Allowed(__instance) = definitions;
        }

        private AircraftDefinition Register(Encyclopedia catalog, string key, int hash, bool expanded)
        {
            donor = catalog.aircraft.Single(x => x && x.jsonKey == DonorKey);
            if (Encyclopedia.Lookup.ContainsKey(key) || catalog.IndexLookup.OfType<UnitDefinition>().Any(x =>
                x && x.unitPrefab && x.unitPrefab.TryGetComponent<NetworkIdentity>(out var id) && id.PrefabHash == hash))
                throw new InvalidOperationException("The KR-67B definition or prefab hash is already registered.");

            var holder = new GameObject(key+" template");
            holder.SetActive(false);
            DontDestroyOnLoad(holder);
            var definition = Instantiate(donor);
            // Clean airframe only, relative to the stock Ifrit. See RADAR.md.
            definition.radarSize = (donor.radarSize / 0.0015f) * 0.0020f;
            var parameters = Instantiate(donor.aircraftParameters);
            var resources = new List<Object>();
            try
            {
                var prefab = Instantiate(donor.unitPrefab, holder.transform, false);
                var aircraft = prefab.GetComponent<Aircraft>();
                const string directory = IfritRecipe.Cabin;
                using (var input = IfritRecipe.Open(directory, "tandem"))
                    Kr67BVisual.Assemble(aircraft, input, resources, directory, vanilla: !expanded);

                TandemR4.Install(aircraft, resources, false, stock:true);
                Kr67Loadouts.Adapt(parameters, preset => { if (expanded) Kr67BStores.Normalize(aircraft, preset); });
                definition.mass = aircraft.GetComponentsInChildren<UnitPart>(true).Sum(part => part.GetMass());
                var info = donor.aircraftInfo;
                definition.aircraftInfo = new AircraftInfo { emptyWeight = definition.mass, maxWeight = info.maxWeight,
                    maxSpeed = info.maxSpeed, stallSpeed = info.stallSpeed, maneuverability = info.maneuverability };
                definition.name = definition.jsonKey = prefab.name = key;
                definition.code = expanded ? "KR-67E" : "KR-67B";
                definition.unitName = expanded ? "KR-67E Strit" : "KR-67B Ifrit";
                definition.description = !expanded ? "Tandem Ifrit with a WSO and the original KR-67A weapon stations and presets." : "Tandem-seat Ifrit with additional intake, ventral and wingtip stations. Ventral loads interlock the side weapon bays.";
                definition.value = donor.value + 5f;
                parameters.aircraftName = definition.unitName;
                definition.aircraftParameters = parameters;
                definition.unitPrefab = prefab;
                ((Unit)aircraft).definition = definition;
                prefab.GetComponent<NetworkIdentity>().PrefabHash = hash;
                prefab.SetActive(true);
                ((INetworkDefinition)definition).LookupIndex = catalog.IndexLookup.Count;
                catalog.IndexLookup.Add(definition);
                Encyclopedia.Lookup.Add(key, definition);
                catalog.aircraft.Add(definition);
            }
            catch
            {
                if (Encyclopedia.Lookup.TryGetValue(key, out var entry) && entry == definition)
                    Encyclopedia.Lookup.Remove(key);
                catalog.IndexLookup.Remove(definition);
                catalog.aircraft.Remove(definition);
                Destroy(holder);
                Destroy(parameters);
                Destroy(definition);
                foreach (var resource in resources) Destroy(resource);
                throw;
            }
            Logger.LogInfo($"Registered {definition.unitName}: {definition.value} million.");
            return definition;
        }
    }
}

