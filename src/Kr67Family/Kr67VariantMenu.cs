using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using JpT.NuclearOption.VortexConventional;
using NuclearOption.MissionEditorScripts.Buttons;
using NuclearOption.Networking;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace JpT.NuclearOption.Kr67Family
{
    public sealed class Kr67VariantMenu : MonoBehaviour
    {
        // A late definition can miss the native Initialize snapshot. Refresh only updates
        // existing buttons. Recover this family's missing entries without re-initializing
        // the inventory (which also subscribes to reserve notifications).
        private sealed class LateRoster : MonoBehaviour
        {
            private static readonly string[] Keys = new[] { TandemKey, "JP_KR67_E", UnmannedKey, DeltaKey, DeltaTandemKey, Kr67NgadPlugin.Key, "JP_KR67_X2", "JP_KR67_EKT", Kr67Z.Key };
            private const string Donor = "Multirole1";
            private AircraftInventoryMenu owner;
            private Player pilot;
            private HoverText hover;
            private List<AircraftSelectionButton> buttons;
            private List<AircraftDefinition> snapshot;
            private GameObject prefab;
            private float next;
            private readonly List<string> missing = new List<string>();
            internal static void Bind(AircraftInventoryMenu menu, Player local, HoverText tip,
                List<AircraftSelectionButton> current)
            {
                var pending = menu.GetComponent<LateRoster>();
                if (pending) pending.enabled = false;
                if (!local || current == null || !current.Exists(b => b && b.definition?.jsonKey == Donor)) return;
                var original = (List<AircraftDefinition>)AccessTools.Field(typeof(AircraftInventoryMenu),"sortedAircraftList").GetValue(menu);
                foreach (string key in Keys)
                {
                    if (key == Donor || original.Exists(d => d && d.jsonKey == key) ||
                        current.Exists(b => b && b.definition?.jsonKey == key)) continue;
                    if (!pending) pending = menu.gameObject.AddComponent<LateRoster>();
                    if (!pending.enabled || !pending.owner)
                    {
                        pending.owner = menu;
                        pending.pilot = local;
                        pending.hover = tip;
                        pending.snapshot = original;
                        pending.buttons = current;
                        pending.prefab = (GameObject)AccessTools.Field(typeof(AircraftInventoryMenu),"buttonPrefab").GetValue(menu);
                        pending.missing.Clear();
                        pending.enabled = true;
                        pending.next = 0;
                    }
                    pending.missing.Add(key);
                }
            }

            private void LateUpdate()
            {
                if (Time.unscaledTime < next) return;
                next = Time.unscaledTime + .45f;
                if (!owner || !pilot || !prefab || !owner.buttonsContainer || !owner.isActiveAndEnabled ||
                    !owner.buttonsContainer.gameObject.activeInHierarchy || Encyclopedia.i == null ||
                    Encyclopedia.i.aircraft == null || Encyclopedia.Lookup == null) return;
                bool changed = false;
                for (int i = missing.Count - 1; i >= 0; i--)
                {
                    string key = missing[i];
                    if (!Encyclopedia.Lookup.TryGetValue(key, out var asset) ||
                        !(asset is AircraftDefinition def) || !def || !def.unitPrefab ||
                        !Encyclopedia.i.aircraft.Contains(def) || def.NotAllowed(MissionManager.AllowEventContent)) continue;
                    if (!buttons.Exists(b => b && b.definition?.jsonKey == key))
                    {
                        var tile = Instantiate(prefab, owner.buttonsContainer);
                        try
                        {
                            var button = tile.GetComponent<AircraftSelectionButton>();
                            button.definition = def;
                            button.Initialize(owner,pilot,hover);
                            buttons.Add(button);
                        }
                        catch
                        {
                            Destroy(tile);
                            enabled = false;
                            throw;
                        }
                    }
                    if (!snapshot.Contains(def)) snapshot.Add(def);
                    missing.RemoveAt(i);
                    changed = true;
                }
                if (missing.Count == 0) enabled = false;
                if (!changed) return;
                var selected = (AircraftDefinition)AccessTools.Field(typeof(AircraftInventoryMenu),"selectedType").GetValue(owner);
                AfterInitialize(owner,buttons,pilot,hover,selected);
                owner.Refresh();
                Debug.Log("[Kr67VariantMenu] Recovered late hangar entries. Pending: " + missing.Count);
            }
        }


        private const string BaseLabel = "KR-67A";
        private const string TandemKey = "JP_KR67_B";
        private const string UnmannedKey = "JP_KR67_U";
        private const string DeltaKey = "JP_KRB67_A";
        private const string DeltaTandemKey = "JP_KRB67_B";
        private const float TileGap = 6f;
        private static readonly AccessTools.FieldRef<AircraftSelectionButton, Text> Label =
            AccessTools.FieldRefAccess<AircraftSelectionButton, Text>("label");
        private static readonly AccessTools.FieldRef<AircraftInventoryMenu, AircraftSelectionMenu> Selection =
            AccessTools.FieldRefAccess<AircraftInventoryMenu, AircraftSelectionMenu>("selectionMenu");
        private AircraftInventoryMenu inventory;
        private AircraftSelectionButton launcher;
        private AircraftSelectionButton[] allRows, rows;
        private int revision = -1;
        private Player player;
        private RectTransform root, popup, panel;
        private GameObject previousFocus;
        private Canvas tooltipCanvas;
        private bool ownsTooltipCanvas, tooltipRaised;
        private (bool Override, int Layer, int Order) tooltipSorting;

        internal static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(AircraftSelectionButton),"UpdateOwned"),
                postfix: new HarmonyMethod(typeof(Kr67VariantMenu),nameof(AfterCount)));
            harmony.Patch(AccessTools.Method(typeof(AircraftInventoryMenu), nameof(AircraftInventoryMenu.Initialize)),
                postfix: new HarmonyMethod(typeof(Kr67VariantMenu), nameof(AfterInitialize)) { priority = Priority.Last });
            harmony.Patch(AccessTools.Method(typeof(AircraftInventoryMenu), nameof(AircraftInventoryMenu.Refresh)),
                postfix: new HarmonyMethod(typeof(Kr67VariantMenu), nameof(AfterRefresh)) { priority = Priority.Last });
        }

        private static void AfterInitialize(AircraftInventoryMenu __instance, List<AircraftSelectionButton> ___listAircraftButtons,
            Player ___localPlayer, HoverText ___hoverText, AircraftDefinition ___selectedType)
        {
            var menu = __instance.GetComponent<Kr67VariantMenu>();
            LateRoster.Bind(__instance,___localPlayer,___hoverText,___listAircraftButtons);
            if (menu)
            {
                // Preserve reused native tiles before their old parent is retired.
                if (menu.popup)
                    foreach (var tile in ___listAircraftButtons)
                        if (tile && tile.transform.IsChildOf(menu.popup))
                            tile.transform.SetParent(__instance.buttonsContainer,false);
                menu.ResetOverlay();
            }
            var standard = ___listAircraftButtons.Find(button => button.definition?.jsonKey == Kr67NgadPlugin.DonorKey);
            var tandem = ___listAircraftButtons.Find(button => button.definition?.jsonKey == TandemKey);
            var strit = ___listAircraftButtons.Find(button => button.definition?.jsonKey == "JP_KR67_E");
            var ng = ___listAircraftButtons.Find(button => button.definition?.jsonKey == Kr67NgadPlugin.Key);
            var delta = ___listAircraftButtons.Find(button => button.definition?.jsonKey == DeltaKey);
            var deltaTandem = ___listAircraftButtons.Find(button => button.definition?.jsonKey == DeltaTandemKey);
            var ekt = ___listAircraftButtons.Find(button => button.definition?.jsonKey == "JP_KR67_EKT");
            var x2 = ___listAircraftButtons.Find(button => button.definition?.jsonKey == "JP_KR67_X2");
            var unmanned = ___listAircraftButtons.Find(button => button.definition?.jsonKey == UnmannedKey);
            var canvas = __instance.GetComponentInParent<Canvas>(true);
            if (!standard || (!tandem && !strit && !ng && !delta && !deltaTandem && !unmanned && !x2 && !ekt) || !canvas) return;
            if (!menu) menu = __instance.gameObject.AddComponent<Kr67VariantMenu>();
#if KR67Z_LAB
            var z = ___listAircraftButtons.Find(button => button.definition?.jsonKey == Kr67Z.Key);
            menu.Build(__instance, canvas.rootCanvas, standard, ___localPlayer, ___hoverText, tandem, strit, ng, delta, deltaTandem, unmanned, x2, z, ekt);
#else
            menu.Build(__instance, canvas.rootCanvas, standard, ___localPlayer, ___hoverText, tandem, strit, ng, delta, deltaTandem, unmanned, x2, ekt);
#endif
            menu.Refresh(___selectedType);
        }

        private static void AfterRefresh(AircraftInventoryMenu __instance, AircraftDefinition ___selectedType)
        {
            __instance.GetComponent<Kr67VariantMenu>()?.Refresh(___selectedType);
        }

        private void Build(AircraftInventoryMenu menu, Canvas canvas, AircraftSelectionButton standard,
            Player localPlayer, HoverText hover, params AircraftSelectionButton[] variants)
        {
            inventory = menu;
            launcher = standard;
            player = localPlayer;
            root = (RectTransform)canvas.transform;
            popup = MakeRect("KR-67 variant overlay", root);
            popup.gameObject.SetActive(false);
            popup.anchorMin = Vector2.zero;
            popup.anchorMax = Vector2.one;
            popup.pivot = root.pivot;
            popup.offsetMin = popup.offsetMax = Vector2.zero;
            var overlay = popup.gameObject.AddComponent<Canvas>();
            overlay.overrideSorting = true;
            overlay.sortingLayerID = canvas.sortingLayerID;
            overlay.sortingOrder = canvas.sortingOrder + 50;
            overlay.worldCamera = canvas.worldCamera;
            popup.gameObject.AddComponent<GraphicRaycaster>();
            AddHitArea(popup, Color.clear).onClick.AddListener(Close);
            panel = MakeRect("KR-67 variant tiles", popup);
            panel.anchorMin = panel.anchorMax = root.pivot;
            panel.pivot = new Vector2(0f, 1f);
            AddHitArea(panel, Color.black);

            // Keep each native variant tile in the inventory list. The A tile
            // remains in the grid as the family launcher.
            var a = Instantiate(standard, panel, false);
            allRows = new[] { a }.Concat(variants.Where(variant => variant)).ToArray();
            foreach (var row in allRows)
            {
                row.transform.SetParent(panel, false);
                row.Initialize(menu, player, hover);
                var button = row.GetComponent<Button>();
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(() =>
                {
                    if (!IfritVariants.Visible(row.definition)) return;
                    inventory.OnAircraftButtonClick(row);
                    Close();
                });
                (row.GetComponent<Kr67VariantCancel>() ?? row.gameObject.AddComponent<Kr67VariantCancel>()).Owner = this;
            }
            Label(a).text = Label(launcher).text = BaseLabel;
            ApplyFilter();
            var toggle = launcher.GetComponent<Button>();
            toggle.onClick = new Button.ButtonClickedEvent();
            toggle.onClick.AddListener(() =>
            {
                if (popup.gameObject.activeSelf) Close();
                else Open(hover);
            });
            launcher.enabled = false;
        }

        private void ApplyFilter()
        {
            revision = IfritVariants.Revision;
            rows = allRows.Where(row => row && IfritVariants.Visible(row.definition)).ToArray();
            foreach (var row in allRows)
                if (row) row.gameObject.SetActive(IfritVariants.Visible(row.definition));
            for (int i = 0; i < rows.Length; i++)
            {
                var button = rows[i].GetComponent<Button>();
                var left = rows[(i + rows.Length - 1) % rows.Length].GetComponent<Button>();
                var right = rows[(i + 1) % rows.Length].GetComponent<Button>();
                button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = left, selectOnRight = right };
            }
        }

        private void UpdatePreferences()
        {
            if (!launcher || !popup || !player || !player.HQ || revision == IfritVariants.Revision) return;
            Close();
            ApplyFilter();
            var selection = Selection(inventory);
            if (!IfritVariants.Visible(selection.GetSelectedType()))
                inventory.OnAircraftButtonClick(rows[0]);
            Refresh(selection.GetSelectedType());
        }

        private void Refresh(AircraftDefinition selected)
        {
            if (!launcher || !player || !player.HQ) return;
            var selection = Selection(inventory);
            foreach (var row in rows)
            {
                row.Setup(player.OwnsAirframe(row.definition, true), selection.CanFlyAircraft(row.definition));
                row.SetActive(selected == row.definition);
            }
            ShowStock();
            launcher.SetActive(rows.Any(row => row.definition == selected));
            launcher.GetComponent<ShowHoverText>().SetText("KR-67A Ifrit\nSelect variant");
        }

        private static readonly AccessTools.FieldRef<AircraftSelectionButton,Text> Owned =
            AccessTools.FieldRefAccess<AircraftSelectionButton,Text>("ownedValue");
        private static readonly AccessTools.FieldRef<AircraftSelectionButton,Text> Supply =
            AccessTools.FieldRefAccess<AircraftSelectionButton,Text>("supplyValue");

        private static void AfterCount(AircraftSelectionButton __instance)
        {
            if (__instance.definition && __instance.definition.jsonKey==Kr67NgadPlugin.DonorKey)
            {
                var menu=__instance.GetComponentInParent<Kr67VariantMenu>(true);
                if(menu && menu.launcher==__instance) menu.ShowStock();
            }
        }

        private void ShowStock()
        {
            if(!launcher || !player || !player.HQ || !launcher.definition) return;
            int n=IfritStock.Enabled ? player.OwnedAirframes.Count(c=>IfritStock.Family(c.Definition)) :
                player.OwnedAirframeTypeCount(launcher.definition,true);
            SetCount(Owned(launcher),n);
            SetCount(Supply(launcher),player.HQ.GetUnitSupply(launcher.definition));
        }

        private static void SetCount(Text label,int count)
        {
            if (!label) return;
            label.text=count>0 ? count.ToString() : "0";
            label.enabled=count>0;
        }

        private void Open(HoverText hover)
        {
            UpdatePreferences();
            Vector3[] corners = new Vector3[4];
            ((RectTransform)launcher.transform).GetWorldCorners(corners);
            var local = corners.Select(root.InverseTransformPoint).ToArray();
            var bounds = root.rect;
            float left = local.Min(point => point.x), right = local.Max(point => point.x);
            float top = local.Max(point => point.y), bottom = local.Min(point => point.y);
            if (bounds.width < 180 || bounds.height < 180) return;
            var fit = Fs20VariantOverlayLayout.Fit(bounds.xMin, bounds.yMin, bounds.xMax, bounds.yMax,
                left, right, top, rows.Length, right - left, top - bottom);
            panel.anchoredPosition = new Vector2(fit.X, fit.Y);
            panel.sizeDelta = new Vector2(fit.Width, fit.Height);
            float width = (fit.Width - (rows.Length + 1) * TileGap) / rows.Length;
            for (int i = 0; i < rows.Length; i++)
            {
                var rect = (RectTransform)rows[i].transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
                rect.anchoredPosition = new Vector2(TileGap + i * (width + TileGap), -TileGap);
                rect.sizeDelta = new Vector2(width, fit.Height - 2f * TileGap);
            }
            previousFocus = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            popup.gameObject.SetActive(true);
            if (!tooltipCanvas && hover && AccessTools.Field(typeof(HoverText), "hover").GetValue(hover) is GameObject tooltip)
            {
                tooltipCanvas = tooltip.GetComponent<Canvas>();
                ownsTooltipCanvas = !tooltipCanvas;
                if (!tooltipCanvas) tooltipCanvas = tooltip.AddComponent<Canvas>();
            }
            if (tooltipCanvas)
            {
                tooltipSorting = (tooltipCanvas.overrideSorting, tooltipCanvas.sortingLayerID, tooltipCanvas.sortingOrder);
                var overlay = popup.GetComponent<Canvas>();
                tooltipCanvas.overrideSorting = true;
                tooltipCanvas.sortingLayerID = overlay.sortingLayerID;
                tooltipCanvas.sortingOrder = overlay.sortingOrder + 1;
                tooltipRaised = true;
            }
            rows[0].GetComponent<Button>().Select();
        }

        internal void Close()
        {
            if (tooltipRaised && tooltipCanvas)
            {
                tooltipCanvas.overrideSorting = tooltipSorting.Override;
                tooltipCanvas.sortingLayerID = tooltipSorting.Layer;
                tooltipCanvas.sortingOrder = tooltipSorting.Order;
            }
            tooltipRaised = false;
            if (popup) popup.gameObject.SetActive(false);
            if (previousFocus && previousFocus.activeInHierarchy && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(previousFocus);
            previousFocus = null;
        }

        private void LateUpdate()
        {
            UpdatePreferences();
            if (popup && popup.gameObject.activeSelf && (!launcher || !launcher.gameObject.activeInHierarchy))
                Close();
        }

        private void OnDisable() => Close();
        private void OnDestroy() => ResetOverlay();

        private void ResetOverlay()
        {
            Close();
            if (ownsTooltipCanvas && tooltipCanvas) Destroy(tooltipCanvas);
            tooltipCanvas = null;
            ownsTooltipCanvas = false;
            if (popup) Destroy(popup.gameObject);
            popup = null;
            launcher = null;
        }

        private static RectTransform MakeRect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.gameObject.layer = parent.gameObject.layer;
            return rect;
        }

        private static Button AddHitArea(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            return button;
        }
    }

    public sealed class Kr67VariantCancel : MonoBehaviour, ICancelHandler
    {
        internal Kr67VariantMenu Owner;
        public void OnCancel(BaseEventData eventData)
        {
            Owner.Close();
            eventData.Use();
        }
    }
}
