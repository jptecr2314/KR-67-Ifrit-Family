using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;
using UnityEngine.UI;

namespace JpT.NuclearOption.Kr67Family
{
    // Keep every definition registered for missions, inventory, network IDs and
    // aircraft already flying. The base A is the permanent entry point.
    internal static class IfritVariants
    {
        internal static readonly string[] Keys = {
            "JP_KR67_B", "JP_KR67_NGAD", "JP_KRB67_A", "JP_KRB67_B",
            "JP_KR67_U", "JP_KR67_X2", "JP_KR67_Z", "JP_KR67_EKT"
        };
        internal static readonly string[] Labels = {
            "KR-67B", "KR-67NG", "KRB-67A", "KRB-67B", "KR-67U", "KR-67-X2", "KR-67Z", "KR-67EKT"
        };
        internal static readonly ConfigEntry<bool>[] Options = new ConfigEntry<bool>[Keys.Length];
        internal static int Revision { get; private set; }

        internal static void Invalidate() => ++Revision;

        internal static void Install(Kr67NgadPlugin plugin, Harmony harmony)
        {
            for (int i = 0; i < Keys.Length; ++i)
            {
                Options[i] = plugin.Config.Bind("Variants", Labels[i], true,
                    "Show in your KR-67A selector and allow automatic AI deployment when playing solo or hosting. Existing and mission-placed aircraft stay in the game. Other players keep their own display preferences.");
                Options[i].SettingChanged += (_, __) => ++Revision;
            }
            IfritStock.Install(plugin);
            plugin.gameObject.AddComponent<IfritOptionsPanel>();
            harmony.Patch(AccessTools.Method(typeof(FactionHQ), "DeployAIAircraft"),
                transpiler: new HarmonyMethod(typeof(IfritVariants), nameof(FilterDeployment)));
        }

        internal static bool Visible(AircraftDefinition model)
        {
            int i = model == null ? -1 : Array.IndexOf(Keys, model.jsonKey);
            return i < 0 || Options[i].Value;
        }

        // This method runs in the native deployer's process (the host in MP).
        // Never edit the shared encyclopedia or another family's filtered list.
        internal static List<AircraftDefinition> ForAI(List<AircraftDefinition> candidates)
        {
            if (candidates == null) return null;
            foreach (var entry in candidates)
                if (!Visible(entry)) return candidates.Where(Visible).ToList();
            return candidates;
        }

        private static IEnumerable<CodeInstruction> FilterDeployment(IEnumerable<CodeInstruction> instructions)
        {
            var source = AccessTools.Field(typeof(Encyclopedia), "aircraft");
            int count = 0;
            foreach (var op in instructions)
            {
                yield return op;
                if (op.opcode != OpCodes.Ldfld || !Equals(op.operand, source)) continue;
                ++count;
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(IfritVariants), nameof(ForAI)));
            }
            if (count != 1) throw new InvalidOperationException("Unexpected Ifrit AI candidate list contract.");
        }
    }

    // Configuration Manager owns F1 when installed. The standalone panel uses
    // the very same BepInEx entries, without bundling another plugin.
    public sealed class IfritOptionsPanel : MonoBehaviour
    {
        private GameObject overlay;
        private readonly Text[] states = new Text[IfritVariants.Keys.Length];
        private Text pool;
        private Font font;
        private bool oldVisible;
        private CursorLockMode oldLock;
        private int revision = -1;
        private static readonly Color Teal = new Color(.29f,.91f,.75f);
        private static readonly Color Muted = new Color(.67f,.76f,.8f);
        private static readonly Color Surface = new Color(.095f,.15f,.18f);
        private static readonly string[] Roles = { "Tandem", "Tailless", "Delta", "Tandem delta",
            "Unmanned", "Variable sweep", "High altitude", "Forward sweep" };

        private void Start()
        {
            if (Chainloader.PluginInfos.ContainsKey("com.bepis.bepinex.configurationmanager"))
                external = true;
        }

        private bool external;
        private void Update()
        {
            IfritStock.Tick();
            if (external) return;
            if (Input.GetKeyDown(KeyCode.F1)) Toggle();
            if (!overlay || !overlay.activeSelf) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
            if (revision != IfritVariants.Revision) Refresh();
        }

        private void Toggle()
        {
            if (overlay && overlay.activeSelf) { Close(); return; }
            if (!overlay) Build();
            oldVisible = Cursor.visible;
            oldLock = Cursor.lockState;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            overlay.SetActive(true);
            Refresh();
        }

        private void Close()
        {
            if (!overlay || !overlay.activeSelf) return;
            overlay.SetActive(false);
            Cursor.lockState = oldLock;
            Cursor.visible = oldVisible;
        }
        private void OnDisable() => Close();
        private void OnDestroy() { if (overlay) Destroy(overlay); }

        private void Refresh()
        {
            for (int i = 0; i < states.Length; ++i)
            {
                bool on = IfritVariants.Options[i].Value;
                states[i].text = on ? "ON" : "OFF";
                states[i].color = on ? Teal : Muted;
            }
            pool.text=(IfritStock.Locked?"HOST  ":"")+(IfritStock.Enabled?"SHARED":"SEPARATE");
            pool.color=IfritStock.Enabled?Teal:Muted;
            revision = IfritVariants.Revision;
        }

        private static RectTransform Box(Transform parent, string label, float x, float y, float w, float h)
        {
            var r = new GameObject(label, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = Vector2.up;
            r.sizeDelta = new Vector2(w,h);
            r.anchoredPosition = new Vector2(x,-y);
            return r;
        }
        private Text Caption(RectTransform parent, string label, float x, float y, float width, int size, Color color)
        {
            var text = Box(parent,label,x,y,width,28).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleLeft;
            text.color = color;
            text.raycastTarget = false;
            text.text = label;
            return text;
        }
        private static void Click(RectTransform rect, Color color, UnityEngine.Events.UnityAction action)
        {
            var bg = rect.gameObject.AddComponent<Image>();
            bg.color = color;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.onClick.AddListener(action);
        }
        private void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            overlay = new GameObject("KR-67 variant preferences",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            DontDestroyOnLoad(overlay);
            overlay.SetActive(false);
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(800,720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var shade = Box(overlay.transform,"Dismiss",0,0,0,0);
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
            Click(shade,new Color(0,0,0,.54f),Close);
            var panel = Box(overlay.transform,"Variants",0,0,480,594);
            panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.one * .5f;
            panel.gameObject.AddComponent<Image>().color = new Color(.037f,.068f,.087f,.99f);
            Caption(panel,"KR-67   /   IFRIT FAMILY",24,17,320,21,Color.white);
            Caption(panel,"VARIANTS",24,53,220,14,Teal);
            Caption(panel,"KR-67A always available",240,53,225,14,Muted);
            for (int i=0; i<states.Length; ++i)
            {
                int index=i;
                var row = Box(panel,IfritVariants.Labels[i],24,90+i*43,432,39);
                Click(row, Surface, () => {
                    var entry=IfritVariants.Options[index];
                    entry.Value=!entry.Value;
                    Refresh();
                });
                Caption(row,IfritVariants.Labels[i],14,5,139,17,Color.white);
                Caption(row,Roles[i],157,5,192,15,Muted);
                states[i]=Caption(row,"State",370,5,59,15,Teal);
            }
            Caption(panel,"Affects your selector and AI when solo or hosting.",24,440,440,15,Muted);
            var stock=Box(panel,"Faction stock",24,478,432,39);
            Click(stock,Surface,()=>{
                if (!IfritStock.Locked) IfritStock.Shared.Value=!IfritStock.Shared.Value;
                Refresh();
            });
            Caption(stock,"Faction aircraft stock",14,5,259,17,Color.white);
            pool=Caption(stock,"Stock mode",282,5,147,15,Teal);
            var all = Box(panel,"Show all",24,532,132,40);
            Click(all,Surface,()=>SetAll(true));
            Caption(all,"Show all",30,6,100,16,Color.white);
            var none = Box(panel,"A only",165,532,132,40);
            Click(none,Surface,()=>SetAll(false));
            Caption(none,"A only",40,6,90,16,Color.white);
            var done = Box(panel,"Done",306,532,150,40);
            Click(done,new Color(.04f,.35f,.31f),Close);
            Caption(done,"Done   [F1]",31,6,114,16,Color.white);
        }

        private void SetAll(bool value)
        {
            foreach (var entry in IfritVariants.Options) entry.Value=value;
            Refresh();
        }
    }
}
