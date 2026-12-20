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
    [BepInPlugin("jp.kr67ifritfamily.krb67a", "KRB-67", "0.1.28")]
    [BepInDependency("com.nikkorap.blueprinter")]
    public sealed class Krb67aPlugin : BaseUnityPlugin
    {
        internal const string Key = "JP_KRB67_A";
        internal const string TandemKey = "JP_KRB67_B";
        internal const string DonorKey = "Multirole1";
        private const int PrefabHash = 0x67670007;
        private const int TandemPrefabHash = 0x67670008;
        private const float PurchasePrice = 145f;
        private const float MaxTakeoffMass = 36000f;
        private static Krb67aPlugin plugin;
        private AircraftDefinition donor, variant, tandem, x2, ekt;
        private Krb67aLiveries x2Paint, ektPaint;
        private Krb67aPaint paint;
        private MaterialPropertyBlock block;
        private static readonly AccessTools.FieldRef<Hangar, AircraftDefinition[]> Allowed =
            AccessTools.FieldRefAccess<Hangar, AircraftDefinition[]>("availableAircraft");

        internal static void RunPaintLoad(System.Collections.IEnumerator job) => plugin.StartCoroutine(job);
        private float nextCollection;
        private readonly HashSet<Texture> visible = new HashSet<Texture>();
        private void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (now < nextCollection) return;
            nextCollection = now + 1f;
            Krb67aPaintSlot.CollectUsers(visible);
            paint?.Collect(now,visible);
            x2Paint?.Collect(now,visible);
            ektPaint?.Collect(now,visible);
            visible.Clear();
        }

        private void Awake()
        {
            plugin = this;
            block = new MaterialPropertyBlock();
            var harmony = new Harmony(Info.Metadata.GUID);
            Krb67aStores.Install(harmony);
            Krb67aWingActuator.Install(harmony);
            Kr67X2.Install(harmony);
            Kr67Ekt.Install(harmony);
            Kr67BStores.Install(harmony, TandemKey, patchNormalization: false);
            Krb67aDamageDisplay.Install(harmony);
            var registration = AccessTools.Method(AccessTools.TypeByName("Blueprinter.PatchRunner"), "ApplyAllOps");
            harmony.Patch(registration, postfix: Hook(nameof(Register), Priority.Last));
            harmony.Patch(AccessTools.Method(typeof(Hangar), "Awake"), postfix: Hook(nameof(AddToHangar)));
            harmony.Patch(AccessTools.Method(typeof(LiveryMetaData), nameof(LiveryMetaData.CheckAircraft)), postfix: Hook(nameof(CheckLivery)));
            harmony.Patch(AccessTools.Method(typeof(LiveryBehaviour), "SetLivery"), postfix: Hook(nameof(SetLivery), Priority.Last));
            harmony.Patch(AccessTools.Method(typeof(WeaponManager), nameof(WeaponManager.InitializeWeaponManager)), prefix: Hook(nameof(BeforeWeapons)));
            harmony.Patch(AccessTools.Method(typeof(WeaponManager), nameof(WeaponManager.SpawnWeapons)), prefix: Hook(nameof(BeforeWeapons)));
            harmony.Patch(AccessTools.Method(typeof(Spawner), nameof(Spawner.SpawnAircraft)), prefix: Hook(nameof(BeforeSpawn)));
            harmony.Patch(AccessTools.PropertySetter(typeof(Aircraft), nameof(Aircraft.Networkloadout)), prefix: Hook(nameof(BeforeNetworkLoadout)));
            harmony.Patch(AccessTools.Method(typeof(WeaponManager), nameof(WeaponManager.SelectAIAircraftWeapons)),
                prefix: Hook(nameof(BeforeAiLoadout)), postfix: Hook(nameof(AfterAiLoadout)));
            harmony.Patch(AccessTools.Method(typeof(SavedLoadout), nameof(SavedLoadout.CreateLoadout), new[] { typeof(WeaponManager) }),
                postfix: Hook(nameof(AfterSavedLoadout)));
            Kr67Multicrew.Install(this, Config, Logger);
        }

        private static HarmonyMethod Hook(string name, int priority = Priority.Normal) =>
            new HarmonyMethod(typeof(Krb67aPlugin), name) { priority = priority };

        private BinaryReader delta, cabin;
        private static void Register(Encyclopedia __0)
        {
            // Only the two successive registrations need the same decoded stream.
            try { RegisterAll(__0); }
            finally
            {
                plugin.delta?.Dispose();
                plugin.cabin?.Dispose();
                plugin.delta = plugin.cabin = null;
            }
        }

        private static void RegisterAll(Encyclopedia __0)
        {
            try
            {
                if (!plugin.variant) plugin.variant = plugin.RegisterVariant(__0, false);
                if (!plugin.tandem && File.Exists(Path.Combine(IfritRecipe.Cabin(Path.GetDirectoryName(plugin.Info.Location)), "tandem.parts")))
                    plugin.tandem = plugin.RegisterVariant(__0, true);
            }
            catch (Exception error) { plugin.Logger.LogError(error); }
            try
            {
                var path = Path.Combine(Path.GetDirectoryName(plugin.Info.Location), "X2", "x2.wing");
                if (!plugin.x2 && File.Exists(path))
                    plugin.x2 = plugin.RegisterVariant(__0, true, true);
            }
            catch (Exception error) { plugin.Logger.LogError(error); }
            try
            {
                var path = Path.Combine(Path.GetDirectoryName(plugin.Info.Location), "EKT", "ekt.wing");
                if (!plugin.ekt && File.Exists(path))
                    plugin.ekt = plugin.RegisterVariant(__0, false, ektVersion: true);
            }
            catch (Exception error) { plugin.Logger.LogError(error); }
            foreach (var hangar in Resources.FindObjectsOfTypeAll<Hangar>()) AddToHangar(hangar);
        }

        internal static bool IsDelta(AircraftDefinition definition) => definition &&
            (definition.jsonKey == Key || definition.jsonKey == TandemKey);

        private AircraftDefinition RegisterVariant(Encyclopedia catalog, bool twoSeats, bool experimental = false, bool ektVersion = false)
        {
            donor = catalog.aircraft.Single(definition => definition && definition.jsonKey == DonorKey);
            string key = ektVersion ? Kr67Ekt.Key : experimental ? Kr67X2.Key : twoSeats ? TandemKey : Key;
            string code = ektVersion ? "KR-67EKT" : experimental ? "KR-67-X2" : twoSeats ? "KRB-67B" : "KRB-67A";
            int prefabHash = ektVersion ? 0x67670103 : experimental ? 0x67670102 : twoSeats ? TandemPrefabHash : PrefabHash;
            if (Encyclopedia.Lookup.ContainsKey(key) || catalog.IndexLookup.OfType<UnitDefinition>().Any(definition =>
                definition && definition.unitPrefab && definition.unitPrefab.TryGetComponent<NetworkIdentity>(out var id) && id.PrefabHash == prefabHash))
                throw new InvalidOperationException(code + " key or identity is already registered.");

            var holder = new GameObject(code + " template");
            holder.SetActive(false);
            DontDestroyOnLoad(holder);
            var copy = Instantiate(donor);
            var parameters = Instantiate(donor.aircraftParameters);
            var resources = new List<Object>();
            try
            {
                var prefab = Instantiate(donor.unitPrefab, holder.transform, false);
                var aircraft = prefab.GetComponent<Aircraft>();
                var directory = Path.GetDirectoryName(Info.Location);
                Hardpoint[] tandemPoints = null;
                if (twoSeats)
                {
                    string cabinDir = IfritRecipe.Cabin(directory);
                    cabin ??= IfritRecipe.Open(cabinDir, "tandem");
                    cabin.BaseStream.Position = 0;
                    tandemPoints = Kr67BVisual.Assemble(aircraft, cabin, resources, cabinDir, deltaWing: true);
                }
                Krb67aPaint activePaint = null;
                if (ektVersion)
                    ektPaint = Kr67Ekt.Assemble(aircraft,Path.Combine(directory,"EKT"),resources,parameters);
                else if (experimental)
                {
                    foreach (var point in tandemPoints) if (point.Pylon) Destroy(point.Pylon.gameObject);
                    x2Paint = Kr67X2.Assemble(aircraft,Path.Combine(directory,"X2"),resources,parameters);
                }
                else
                {
                    delta ??= IfritRecipe.Open(directory, "krb67a");
                    delta.BaseStream.Position = 0;
                    activePaint = Krb67aVisual.Assemble(aircraft, delta, directory, resources, parameters.aircraftGLimit, twoSeats ? paint : null);
                    if (twoSeats) Kr67BStores.Add(aircraft, tandemPoints);
                    Kr67Loadouts.Adapt(parameters, preset => Krb67aStores.Normalize(aircraft.weaponManager, preset));
                }
                copy.name = copy.jsonKey = prefab.name = key;
                copy.code = copy.unitName = code;
                copy.description = ektVersion ? "Forward-swept single-seat Ifrit with active canards at the cockpit chine." : experimental ? "Tandem experimental Ifrit with retracting outer wings, active foreplanes and a rear crew station." : twoSeats ? "Tandem-seat delta-wing Ifrit with extra intake and ventral stations, and interlocked side bays." :
                    "Single-seat Ifrit with a new delta wing, split control surfaces and additional wing stations.";
                copy.value = ektVersion ? donor.value : twoSeats ? PurchasePrice + 5f : PurchasePrice;
                copy.mass = aircraft.GetComponentsInChildren<UnitPart>(true).Sum(part=>part.GetMass());
                var nativeInfo = donor.aircraftInfo;
                copy.aircraftInfo = new AircraftInfo
                {
                    emptyWeight = copy.mass,
                    maxWeight = experimental || ektVersion ? nativeInfo.maxWeight : MaxTakeoffMass,
                    maxSpeed = nativeInfo.maxSpeed,
                    stallSpeed = nativeInfo.stallSpeed,
                    maneuverability = nativeInfo.maneuverability
                };
                copy.aircraftParameters = parameters;
                parameters.aircraftName = copy.unitName;
                copy.unitPrefab = prefab;
                ((Unit)aircraft).definition = copy;
                if (!experimental && !ektVersion)
                {
                    // Match the delta's slower pitch response with the native
                    // controller. Retain the donor's limits and assist switch.
                    var fbw = aircraft.GetControlsFilter().GetFlyByWire();
                    var gain = AccessTools.Field(typeof(ControlsFilter.FlyByWire), "pFactorFast");
                    gain.SetValue(fbw, (float)gain.GetValue(fbw) * 2f);
                    Krb67aDamageDisplay.Bind(aircraft, code, resources);
                    if (twoSeats) parameters.liveries = variant.aircraftParameters.liveries.ToList();
                    else activePaint.Liveries.Configure(parameters);
                }
                prefab.GetComponent<NetworkIdentity>().PrefabHash = prefabHash;
                prefab.SetActive(true);
                ((INetworkDefinition)copy).LookupIndex = catalog.IndexLookup.Count;
                catalog.IndexLookup.Add(copy);
                Encyclopedia.Lookup.Add(key, copy);
                catalog.aircraft.Add(copy);
                if (!twoSeats && !ektVersion) paint = activePaint;
            }
            catch
            {
                if (Encyclopedia.Lookup.TryGetValue(key, out var registered) && registered == copy) Encyclopedia.Lookup.Remove(key);
                catalog.IndexLookup.Remove(copy);
                catalog.aircraft.Remove(copy);
                Destroy(holder);
                Destroy(copy);
                Destroy(parameters);
                foreach (var resource in resources) Destroy(resource);
                throw;
            }
            Logger.LogInfo($"Registered {copy.unitName} with native Ifrit damage groups and three LODs.");
            return copy;
        }

        private static void AddToHangar(Hangar __instance)
        {
            var allowed = Allowed(__instance);
            if (allowed == null || !allowed.Contains(plugin.donor)) return;
            foreach (var definition in new[] { plugin.variant, plugin.tandem, plugin.x2, plugin.ekt })
                if (definition && !allowed.Contains(definition)) allowed = allowed.Append(definition).ToArray();
            Allowed(__instance) = allowed;
        }

        private static void CheckLivery(LiveryMetaData __instance, AircraftDefinition __0, ref bool __result)
        {
            if (!__result && IsDelta(__0))
                __result = __instance.CheckAircraft(plugin.donor);
        }

        private static void SetLivery(Aircraft ___aircraft, LiveryData __0)
        {
            if (!__0 || !___aircraft) return;
            var schemes = plugin.x2 && ___aircraft.definition == plugin.x2 ? plugin.x2Paint :
                plugin.ekt && ___aircraft.definition == plugin.ekt ? plugin.ektPaint : null;
            if (schemes != null)
            {
                if (schemes.TryGetWing(__0.Texture, out var atlas))
                    foreach (var slot in Krb67aVisual.PaintSlots(___aircraft))
                        slot.Paint(atlas, __0.Glossiness, plugin.block);
                return;
            }
            if (plugin.paint == null || !IsDelta(___aircraft.definition)) return;
            try
            {
                var texture = plugin.paint.Select(__0, ___aircraft.NetworkLiveryKey.Id);
                foreach (var slot in Krb67aVisual.PaintSlots(___aircraft)) slot.Paint(texture, __0.Glossiness, plugin.block);
            }
            catch (Exception error) { plugin.Logger.LogError(error); }
        }

        private static void BeforeWeapons(WeaponManager __instance, Aircraft ___aircraft)
        {
            if (___aircraft) Krb67aStores.Normalize(__instance, ___aircraft.loadout);
        }

        private static void BeforeSpawn(GameObject __1, Loadout __2)
        {
            if (__1 && __1.TryGetComponent<Aircraft>(out var aircraft)) Krb67aStores.Normalize(aircraft.weaponManager, __2);
        }

        private static void BeforeNetworkLoadout(Aircraft __instance, Loadout __0) => Krb67aStores.Normalize(__instance.weaponManager, __0);
        private static void BeforeAiLoadout(WeaponManager __instance) => Krb67aStores.RefreshWingOptions(__instance);
        private static void AfterAiLoadout(WeaponManager __instance, Loadout __result) => Krb67aStores.Normalize(__instance, __result);
        private static void AfterSavedLoadout(WeaponManager __0, Loadout __result) => Krb67aStores.Normalize(__0, __result);
    }
}
