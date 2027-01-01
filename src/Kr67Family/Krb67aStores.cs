using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;
using UnityEngine.UI;

namespace JpT.NuclearOption.Kr67Family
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
                prefix: new HarmonyMethod(typeof(Krb67aStores), nameof(BeforeShowHardpoints)),
                postfix: new HarmonyMethod(typeof(Krb67aStores), nameof(ArrangeWingRows)));
            // SetInteractable restores the native label after every loadout change.
            harmony.Patch(AccessTools.Method(typeof(LoadoutSelector), "UpdateWeapons"),
                postfix: new HarmonyMethod(typeof(Krb67aStores), nameof(ArrangeWingRows)));
            harmony.Patch(AccessTools.Method(typeof(WeaponChecker), nameof(WeaponChecker.VetLoadout)),
                prefix: new HarmonyMethod(typeof(Krb67aStores), nameof(BeforeVetLoadout)));
        }

        private const string CenterGroup = "Center Wing Pylons";

        // The forward-swept station sits inboard of the EKT break at 5.56 m.
        // On X2 it belongs to the fixed pocket, outboard of the 3.76 m seam.
        internal static void AddCenterPair(Aircraft aircraft, bool x2, Dictionary<string,AeroPart> parts, List<Renderer> added)
        {
            var manager = aircraft.weaponManager;
            var sets = manager.hardpointSets;
            var outer = sets.Single(set => set.name == DonorWingGroups[1]);
            var center = new HardpointSet {
                name = CenterGroup, precludingHardpointSets = new List<byte>(),
                weaponOptions = new List<WeaponMount>(outer.weaponOptions)
            };
            int index = sets.SelectMany(s => s.hardpoints).Max(h => h.HardpointIndex) + 1;
            foreach (string side in new[]{"L","R"})
            {
                var template = outer.hardpoints.Single(p => p.Pylon && p.Pylon.name == "pylon_"+side+"2");
                var owner = parts[(x2 ? "wing2_" : "wing1_")+side];
                var source = template.Pylon.transform;
                if (template.transform.parent != source)
                    throw new InvalidOperationException("Unexpected wing anchor on "+source.name);
                var support = new GameObject("pylon_"+side+"C") { layer = source.gameObject.layer };
                support.transform.SetParent(owner.transform,false);
                support.transform.rotation = source.rotation;
                support.transform.localScale = source.localScale;
                support.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
                var carrier = support.AddComponent<MeshRenderer>();
                carrier.sharedMaterials = template.Pylon.sharedMaterials;
                carrier.enabled = false;
                added.Add(carrier);

                var anchor = new GameObject("hardpoint_"+support.name).transform;
                anchor.SetParent(support.transform,false);
                anchor.localPosition = template.transform.localPosition;
                anchor.localRotation = template.transform.localRotation;
                anchor.localScale = template.transform.localScale;
                var target = x2 ? new Vector3(4.22f,-.387f,-2.42f) : new Vector3(5.32f,-.307f,-.46f);
                if (side=="L") target.x = -target.x;
                support.transform.position += aircraft.transform.TransformPoint(target)-anchor.position;
                var point = new Hardpoint {
                    transform=anchor, part=owner, Pylon=carrier, HardpointIndex=index++,
                    bayDoors=Array.Empty<BayDoor>(), BuiltInWeapons=Array.Empty<Weapon>(), BuiltInTurrets=Array.Empty<Turret>()
                };
                BindCarrier(point,carrier);
                center.hardpoints.Add(point);
            }
            // Append to preserve old bay, gun and outer station indices.
            manager.hardpointSets = sets.Append(center).ToArray();
        }

        private static void BindCarrier(Hardpoint point, Renderer carrier)
        {
            var options = Array.CreateInstance(OptionType, 1);
            var option = Activator.CreateInstance(OptionType, true);
            OptionRenderer.SetValue(option, carrier);
            options.SetValue(option, 0);
            PylonOptions.SetValue(point, options);
        }

        private static bool HasCenterPair(HardpointSet[] sets) =>
            sets != null && sets.Length > 0 && sets[sets.Length-1].name == CenterGroup &&
            sets[sets.Length-1].hardpoints.Count == 2 && sets[sets.Length-1].hardpoints[0].Pylon &&
            sets[sets.Length-1].hardpoints[0].Pylon.name == "pylon_LC";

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
                BindCarrier(point,station.renderer);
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
            if (HasCenterPair(sets) && loadout?.mounts != null)
            {
                var center = sets[sets.Length-1];
                AppendAvailable(center,sets.FirstOrDefault(set=>set.name==DonorWingGroups[1]));
                while (loadout.mounts.Count < sets.Length) loadout.mounts.Add(Loadout.Mount.Empty);
                if (!center.weaponOptions.Contains(loadout.mounts[sets.Length-1].WeaponMount))
                    loadout.mounts[sets.Length-1] = Loadout.Mount.Empty;
                return;
            }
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

        private static readonly System.Reflection.FieldInfo CardLabel = AccessTools.Field(typeof(WeaponSelector), "hardpointName");
        private static readonly System.Reflection.PropertyInfo LabelText = AccessTools.Property(CardLabel.FieldType, "text");

        // Keep the native selector list in save/RPC order. Only the sibling order
        // controls the layout, and the station names remain the game's lookup keys.
        private static void ArrangeWingRows(Aircraft ___aircraft, List<WeaponSelector> ___weaponSelectors)
        {
            if (!___aircraft || !___aircraft.definition || !___aircraft.weaponManager) return;
            switch (___aircraft.definition.jsonKey)
            {
                case "JP_KR67_X2": case "JP_KR67_EKT": case "JP_KR67_NGAD":
                case "JP_KR67_U": case "JP_KR67_Z": case "JP_KR67_B": case "JP_KR67_E":
                case "JP_KRB67_A": case "JP_KRB67_B": break;
                default: return;
            }
            var sets = ___aircraft.weaponManager.hardpointSets;
            if (sets == null || sets.Length != ___weaponSelectors.Count) return;
            var rows = new SortedDictionary<int,WeaponSelector>();
            for (int i=0; i<sets.Length; i++)
            {
                int order;
                string label;
                switch (sets[i].name)
                {
                    case "Intake Pylons": order=0; label="Intake Pylons"; break;
                    case "Forward Ventral Pylons": order=1; label="Ventral - Fwd"; break;
                    case "Aft Ventral Pylons": order=2; label="Ventral - Aft"; break;
                    case "Inner Wing Pylons": case "Wing Pylons 1 (Inner)":
                        order=3; label="Inner Wing Pylons"; break;
                    case CenterGroup: case "Middle Wing Pylons":
                        order=4; label="Middle Wing Pylons"; break;
                    case "Outer Wing Pylons":
                        order=5; label="Outer Wing Pylons"; break;
                    case "Wing Pylons 2": order=4; label="Inner Mid Pylons"; break;
                    case "Wing Pylons 3": order=5; label="Outer Mid Pylons"; break;
                    case "Wing Pylons 4 (Outer)": order=6; label="Outer Wing Pylons"; break;
                    case "Wingtip Rails": order=7; label="Wingtip Rails"; break;
                    default: continue;
                }
                var card = ___weaponSelectors[i];
                if (!card || rows.ContainsKey(order)) return;
                rows.Add(order,card);
                var text = CardLabel.GetValue(card);
                if (label != sets[i].name && text != null && (string)LabelText.GetValue(text) == sets[i].name)
                    LabelText.SetValue(text,label);
            }
            if (rows.Count == 0) return;
            int first = rows.Values.Min(card => card.transform.GetSiblingIndex());
            foreach (var card in rows.Values)
            {
                if (card.transform.GetSiblingIndex() != first) card.transform.SetSiblingIndex(first);
                first++;
            }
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
            if (HasCenterPair(sets))
            {
                AppendAvailable(sets[sets.Length-1],sets.FirstOrDefault(set=>set.name==DonorWingGroups[1]));
                return -1;
            }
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
            if (!aircraft || !aircraft.definition) return;
            var sets = aircraft.weaponManager.hardpointSets;
            bool center = HasCenterPair(sets);
            if (!center && !Krb67aPlugin.IsDelta(aircraft.definition)) return;
            var original = (Array)Indicators.GetValue(__instance);
            var wing = center ? new[]{sets[sets.Length-1]} : sets.Where(set=>ExtraGroups.Contains(set.name)).ToArray();
            if (original == null || original.Length != 9 || (!center && wing.Length != ExtraGroups.Length)) return;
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
                    if (center)
                        marker.rectTransform.anchoredPosition = inner.rectTransform.anchoredPosition + span*.5f;
                    else if (group < wing.Length)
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
