using System;
using System.Linq;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using Japensou.NuclearOption.Kr67Family.Unmanned;
using Mirage;
using UnityEngine;

namespace Japensou.NuclearOption.Kr67Family
{
    [BepInPlugin("jp.kr67ifritfamily.unmanned", "KR-67U Ifrit", "0.1.1")]
    [BepInDependency("com.nikkorap.blueprinter")]
    [BepInDependency(Family, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(IfritFcs, BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Kr67UPlugin : BaseUnityPlugin
    {
        public const string Key = "JP_KR67_U";
        private const string Family = "fs20vortexfamily";
        private const string IfritFcs = "Ifrit_KR67.FCS";
        private const string DonorKey = "Multirole1";
        private const int PrefabHash = 0x67670006;
        private static readonly AccessTools.FieldRef<Hangar, AircraftDefinition[]> Allowed =
            AccessTools.FieldRefAccess<Hangar, AircraftDefinition[]>("availableAircraft");
        private static Kr67UPlugin instance;
        private AircraftDefinition donor, variant;

        private void Awake()
        {
            instance = this;
            var harmony = new Harmony(Info.Metadata.GUID);
            Kr67UFlightControl.Install(harmony);
            var apply = AccessTools.Method(AccessTools.TypeByName("Blueprinter.PatchRunner"), "ApplyAllOps");
            harmony.Patch(apply, postfix: new HarmonyMethod(typeof(Kr67UPlugin), nameof(RegisterAfterFamily))
                { priority = Priority.Last, after = new[] { Family } });
            harmony.Patch(AccessTools.Method(typeof(Hangar), "Awake"),
                postfix: new HarmonyMethod(typeof(Kr67UPlugin), nameof(ExtendHangar)));
            harmony.Patch(AccessTools.Method(typeof(LiveryMetaData), nameof(LiveryMetaData.CheckAircraft)),
                postfix: new HarmonyMethod(typeof(Kr67UPlugin), nameof(AllowDonorLiveries)));

            if (Chainloader.PluginInfos.TryGetValue(IfritFcs, out var plugin) && plugin.Instance)
            {
                var registry = plugin.Instance.GetType().Assembly.GetType("Ifrit_KR67.FCS.Registry");
                var match = registry == null ? null : AccessTools.Method(registry, "IsF22", new[] { typeof(Aircraft) });
                if (match == null || !match.IsStatic || match.ReturnType != typeof(bool))
                    Logger.LogWarning("The installed Ifrit FCS matcher has changed. Its compatibility with KR-67U needs verification.");
                else
                    harmony.Patch(match, prefix: new HarmonyMethod(typeof(Kr67UPlugin), nameof(ExcludeUFromMannedFcs)));
            }
        }

        private static bool ExcludeUFromMannedFcs(Aircraft __0, ref bool __result)
        {
            if (!__0 || !__0.definition || __0.definition.jsonKey != Key) return true;
            __result = false;
            return false;
        }

        private static void RegisterAfterFamily(Encyclopedia __0)
        {
            if (instance.variant) return;
            try { instance.Register(__0); }
            catch (Exception error) { instance.Logger.LogError(error); }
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
                throw new InvalidOperationException("The KR-67U definition or prefab hash is already registered.");

            var holder = new GameObject("KR-67U template");
            holder.SetActive(false);
            DontDestroyOnLoad(holder);
            var parameters = Instantiate(donor.aircraftParameters);
            var definition = Instantiate(donor);
            try
            {
                var prefab = Instantiate(donor.unitPrefab, holder.transform, false);
                var aircraft = prefab.GetComponent<Aircraft>();
                var pilot = aircraft.pilots.Single();
                var seat = pilot.transform.Find("EjectionSeat");
                var cockpit = pilot.GetUnitPart();
                if (!seat || !cockpit || !seat.IsChildOf(cockpit.transform))
                    throw new InvalidOperationException("The Ifrit seat must be attached to the native cockpit damage part.");
                prefab.AddComponent<Kr67UUnmanned>();
                prefab.AddComponent<Kr67UJamming>();
                Kr67UFlightControl.HideOccupant(pilot);
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    Kr67UCamera.Install(aircraft, seat, cockpit);

                definition.name = definition.jsonKey = prefab.name = Key;
                definition.code = "KR-67U";
                definition.unitName = "KR-67U Ifrit";
                definition.description = "Remotely piloted Ifrit with a seat-mounted camera and the FQ-20A control link. " +
                    "Onboard AI keeps flying during jamming and hands control back when the signal recovers.";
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
                Destroy(definition);
                Destroy(parameters);
                throw;
            }
            variant = definition;
            foreach (var hangar in Resources.FindObjectsOfTypeAll<Hangar>()) ExtendHangar(hangar);
            Logger.LogInfo($"Registered {variant.unitName} at {variant.value} million using the embedded unmanned runtime.");
        }
    }
}
