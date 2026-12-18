using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;
using UnityEngine.UI;

namespace Japensou.NuclearOption.Kr67Family
{
    internal static class Krb67aStores
    {
        private static readonly string[] ExtraGroups = { "Wing Pylons 3", "Wing Pylons 4 (Outer)", "Wingtip Rails" };
        private static readonly string[] DonorWingGroups = { "Inner Wing Pylons", "Outer Wing Pylons" };
        private static readonly string[] Rails = { "AAM1_single", "AAM2_single", "AAM3_single", "AAM4_single" };
        private static readonly System.Reflection.FieldInfo PylonOptions = AccessTools.Field(typeof(Hardpoint), "pylonOptions");
        private static readonly Type OptionType = PylonOptions.FieldType.GetElementType();
        private static readonly System.Reflection.FieldInfo OptionRenderer = AccessTools.Field(OptionType, "renderer");
        private static readonly AccessTools.FieldRef<Hardpoint, GameObject> SpawnedPrefab =
            AccessTools.FieldRefAccess<Hardpoint, GameObject>("spawnedPrefab");
        private static readonly System.Reflection.FieldInfo Indicators = AccessTools.Field(typeof(PylonIndicator), "pylonElementSets");
        private static readonly Type IndicatorType = Indicators.FieldType.GetElementType();
        private static readonly System.Reflection.FieldInfo Images = AccessTools.Field(IndicatorType, "pylonImages");
        private static readonly System.Reflection.FieldInfo Texts = AccessTools.Field(IndicatorType, "pylonTexts");

        internal static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(PylonIndicator), nameof(PylonIndicator.Start)),
                prefix: new HarmonyMethod(typeof(Krb67aStores), nameof(AddIndicators)));
            harmony.Patch(AccessTools.Method(typeof(WeaponManager), nameof(WeaponManager.SpawnWeapons)),
                postfix: new HarmonyMethod(typeof(Krb67aStores), nameof(HideDuplicateTipRails)));
            harmony.Patch(AccessTools.Method(typeof(LoadoutSelector), nameof(LoadoutSelector.ShowHardpoints)),
                prefix: new HarmonyMethod(typeof(Krb67aStores), nameof(BeforeShowHardpoints)));
            harmony.Patch(AccessTools.Method(typeof(WeaponChecker), nameof(WeaponChecker.VetLoadout)),
                prefix: new HarmonyMethod(typeof(Krb67aStores), nameof(BeforeVetLoadout)));
        }

        internal static Hardpoint[] Configure(Aircraft aircraft, List<(string name, AeroPart owner, Renderer renderer, Vector3 datum)> stations,
            Krb67aPylonFit fit)
        {
            var manager = aircraft.weaponManager;
            var original = manager.hardpointSets;
            var inside = original.Single(s => s.name == "Inner Wing Pylons");
            var outside = original.Single(s => s.name == "Outer Wing Pylons");
            var innerPoints = inside.hardpoints.ToArray();
            var outerPoints = outside.hardpoints.ToArray();
            inside.name = "Wing Pylons 1 (Inner)";
            outside.name = "Wing Pylons 2";
            int index = original.SelectMany(s => s.hardpoints).Max(p => p.HardpointIndex) + 1;
            var extra = ExtraGroups.Select((name, i) => new HardpointSet
            {
                name = name, precludingHardpointSets = new List<byte>(),
                weaponOptions = new List<WeaponMount> { null }
            }).ToArray();
            var wingOptions = inside.weaponOptions.Concat(outside.weaponOptions).Where(mount=>mount).Distinct().ToArray();
            foreach (var group in extra.Take(2)) group.weaponOptions.AddRange(wingOptions);
            extra[2].weaponOptions.AddRange(Rails.Select(key => Encyclopedia.WeaponLookup[key]));
            var groups = new[] { inside, outside }.Concat(extra).ToArray();
            if (stations.Count != 10) throw new InvalidOperationException("KRB-67A expects four pairs of pylons and two wingtip rails.");
            foreach (var group in groups) group.hardpoints.Clear();
            foreach (var station in stations)
            {
                bool rail = station.name.StartsWith("KRB-67A | Trilho de ponta ", StringComparison.Ordinal);
                int group = rail ? 4 : int.Parse(station.name.Substring(0, 2), System.Globalization.CultureInfo.InvariantCulture) - 1;
                string side = rail ? station.name.Substring(station.name.Length - 1) : station.name.Substring(3, 1);
                var template = (group == 0 ? innerPoints : outerPoints).Single(p =>
                    p.Pylon && p.Pylon.name.StartsWith("pylon_" + side, StringComparison.Ordinal));
                var anchor = new GameObject($"KRB-67A mount {group + 1} {side}") { layer = station.owner.gameObject.layer };
                anchor.transform.SetParent(station.renderer.transform, false);
                var root = aircraft.transform;
                // These rails use the authored side-on datum. Their local up axis points into the wing.
                var rotation = rail ? Quaternion.LookRotation(Vector3.forward,side == "R" ? Vector3.left : Vector3.right) :
                    Quaternion.Inverse(root.rotation) * template.transform.rotation;
                var tilt = Quaternion.identity;
                var position = rail ? station.datum : fit.Seat(root,template,station.renderer,station.datum,out tilt);
                anchor.transform.SetPositionAndRotation(root.TransformPoint(position), root.rotation * tilt * rotation);
                var point = new Hardpoint
                {
                    transform = anchor.transform, part = station.owner, Pylon = station.renderer,
                    HardpointIndex = group < 2 ? template.HardpointIndex : index++,
                    bayDoors = Array.Empty<BayDoor>(), BuiltInWeapons = Array.Empty<Weapon>(), BuiltInTurrets = Array.Empty<Turret>()
                };
                var options = Array.CreateInstance(OptionType, 1);
                var option = Activator.CreateInstance(OptionType, true);
                OptionRenderer.SetValue(option, station.renderer);
                options.SetValue(option, 0);
                PylonOptions.SetValue(point, options);
                groups[group].hardpoints.Add(point);
            }
            int endOfStations = Array.IndexOf(original,outside)+1;
            manager.hardpointSets = original.Take(endOfStations).Concat(extra).Concat(original.Skip(endOfStations)).ToArray();
            return innerPoints.Concat(outerPoints).ToArray();
        }

        private static void HideDuplicateTipRails(WeaponManager __instance, Aircraft ___aircraft)
        {
            if (!___aircraft || !Krb67aPlugin.IsDelta(___aircraft.definition)) return;
            var rails = __instance.hardpointSets.SingleOrDefault(set=>set.name==ExtraGroups[2]);
            if (rails == null) return;
            foreach (var point in rails.hardpoints)
            {
                var rack = SpawnedPrefab(point);
                if (!rack) continue;
                foreach (Transform child in rack.transform)
                    if (child.name == "pylon" || child.name.StartsWith("pylon (",StringComparison.Ordinal))
                        if (child.TryGetComponent<Renderer>(out var duplicate)) duplicate.enabled=false;
            }
        }

        internal static void Normalize(WeaponManager manager, Loadout loadout)
        {
            var sets = manager ? manager.hardpointSets : null;
            int first = RefreshWingOptions(manager);
            if (first < 0 || loadout?.mounts == null) return;
            int tandemStart = Kr67BStores.FirstStation(sets);
            int originalCount = (tandemStart < 0 ? sets.Length : tandemStart) - ExtraGroups.Length;
            if (loadout.mounts.Count == originalCount)
                loadout.mounts.InsertRange(first,Enumerable.Repeat(Loadout.Mount.Empty,ExtraGroups.Length));
            while (loadout.mounts.Count < sets.Length) loadout.mounts.Add(Loadout.Mount.Empty);
            if (loadout.mounts.Count > sets.Length) loadout.mounts.RemoveRange(sets.Length, loadout.mounts.Count - sets.Length);
            for (int i = first; i < first+ExtraGroups.Length; i++)
                if (!sets[i].weaponOptions.Contains(loadout.mounts[i].WeaponMount)) loadout.mounts[i] = Loadout.Mount.Empty;
            if (tandemStart >= 0) Kr67BStores.Normalize(manager, loadout);
        }

        private static void BeforeShowHardpoints(Aircraft ___aircraft)
        {
            if (___aircraft) RefreshWingOptions(___aircraft.weaponManager);
        }

        private static void BeforeVetLoadout(AircraftDefinition definition)
        {
            if (Krb67aPlugin.IsDelta(definition) && definition.unitPrefab.TryGetComponent<Aircraft>(out var aircraft))
                RefreshWingOptions(aircraft.weaponManager);
        }

        internal static int RefreshWingOptions(WeaponManager manager)
        {
            var sets = manager ? manager.hardpointSets : null;
            if (sets == null) return -1;
            int first = Array.FindIndex(sets,set=>set.name==ExtraGroups[0]);
            if (first < 2 || !sets.Skip(first).Take(ExtraGroups.Length).Select(set=>set.name).SequenceEqual(ExtraGroups)) return -1;

            WeaponManager donor = CatalogManager(Krb67aPlugin.DonorKey);
            WeaponManager variant = CatalogManager(Krb67aPlugin.Key);
            WeaponManager tandem = CatalogManager(Krb67aPlugin.TandemKey);
            for (int pair=0;pair<DonorWingGroups.Length;pair++)
            {
                var original = sets[first-2+pair];
                // Some plugins register weapons after the variant was cloned.
                // Read both live definitions before the game reads the list.
                AppendAvailable(original, donor?.hardpointSets.FirstOrDefault(set=>set.name==DonorWingGroups[pair]));
                if (variant != manager)
                    AppendAvailable(original,variant?.hardpointSets.FirstOrDefault(set=>set.name==original.name));
                if (tandem != manager && Kr67BStores.FirstStation(sets) >= 0)
                    AppendAvailable(original,tandem?.hardpointSets.FirstOrDefault(set=>set.name==original.name));
            }
            var options = sets[first-2].weaponOptions.Concat(sets[first-1].weaponOptions)
                .Where(mount=>mount).Distinct().Prepend(null).ToArray();
            foreach (var pair in sets.Skip(first).Take(2))
            {
                if (pair.weaponOptions.SequenceEqual(options)) continue;
                pair.weaponOptions.Clear();
                pair.weaponOptions.AddRange(options);
            }
            return first;
        }

        private static WeaponManager CatalogManager(string key) =>
            Encyclopedia.Lookup != null && Encyclopedia.Lookup.TryGetValue(key,out var entry) && entry is AircraftDefinition definition
                && definition.unitPrefab.TryGetComponent<Aircraft>(out var aircraft) ? aircraft.weaponManager : null;

        private static void AppendAvailable(HardpointSet destination, HardpointSet source)
        {
            if (source == null || source == destination) return;
            foreach (var mount in source.weaponOptions)
                if (mount && !destination.weaponOptions.Contains(mount)) destination.weaponOptions.Add(mount);
        }

        private static void AddIndicators(PylonIndicator __instance)
        {
            GameManager.GetLocalAircraft(out var aircraft);
            if (!aircraft || !Krb67aPlugin.IsDelta(aircraft.definition)) return;
            var original = (Array)Indicators.GetValue(__instance);
            var sets = aircraft.weaponManager.hardpointSets;
            var wing = sets.Where(set=>ExtraGroups.Contains(set.name)).ToArray();
            if (original.Length != 9 || wing.Length != ExtraGroups.Length) return;
            int start = Kr67BStores.FirstStation(sets);
            var groups = start < 0 ? wing : wing.Concat(sets.Skip(start)).ToArray();
            int max = groups.SelectMany(g=>g.hardpoints).Max(p=>p.HardpointIndex);
            var expanded = Array.CreateInstance(IndicatorType,max+1);
            original.CopyTo(expanded,0);
            for (int group=0;group<groups.Length;group++)
                foreach (var point in groups[group].hardpoints)
                {
                    bool left = aircraft.transform.InverseTransformPoint(point.transform.position).x < 0f;
                    var inner = ((Image[])Images.GetValue(original.GetValue(left ? 6 : 2)))[0];
                    var outer = ((Image[])Images.GetValue(original.GetValue(left ? 7 : 1)))[0];
                    var marker = UnityEngine.Object.Instantiate(outer,outer.transform.parent,false);
                    marker.name = aircraft.definition.code + " hardpoint " + point.HardpointIndex;
                    Vector2 span = outer.rectTransform.anchoredPosition-inner.rectTransform.anchoredPosition;
                    if (group < wing.Length)
                        marker.rectTransform.anchoredPosition = outer.rectTransform.anchoredPosition + span*(group+1)*.65f;
                    else
                    {
                        int ventral = group-wing.Length;
                        float spacing = Mathf.Max(span.magnitude, inner.rectTransform.rect.height);
                        marker.rectTransform.anchoredPosition = inner.rectTransform.anchoredPosition +
                            span*(ventral == 0 ? -.3f : -.8f) - Vector2.up*spacing*(ventral == 2 ? 1.2f : .65f);
                        marker.rectTransform.sizeDelta *= .72f;
                    }
                    var entry = Activator.CreateInstance(IndicatorType,true);
                    Images.SetValue(entry,new[] { marker });
                    Texts.SetValue(entry,Array.CreateInstance(Texts.FieldType.GetElementType(),0));
                    expanded.SetValue(entry,point.HardpointIndex);
                }
            for (int i=original.Length;i<expanded.Length;i++)
                if (expanded.GetValue(i)==null)
                {
                    var entry=Activator.CreateInstance(IndicatorType,true);
                    Images.SetValue(entry,Array.Empty<Image>());
                    Texts.SetValue(entry,Array.CreateInstance(Texts.FieldType.GetElementType(),0));
                    expanded.SetValue(entry,i);
                }
            Indicators.SetValue(__instance,expanded);
        }
    }
}
