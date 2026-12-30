using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine.UI;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JpT.NuclearOption.Kr67Family
{
    /// <summary>Owns the local operator's instruments for the duration of one seat assignment.</summary>
    internal sealed partial class Kr67WsoDisplay : IDisposable
    {
        private const float KnotsPerMetrePerSecond = 1.9438445f;
        private const float FeetPerMetre = 3.28084f;
        internal const string PanelName = "KR-67 | WSO displays";
        internal const string FixedTrimName = "KR-67 | WSO fixed console trim";
        private static readonly string[] TabNames = { "FLT", "TAC", "STRS", "SYS" };
        private static readonly AccessTools.FieldRef<TacScreen, TextMeshProUGUI> TacticalClock =
            AccessTools.FieldRefAccess<TacScreen, TextMeshProUGUI>("timeDisplay");
        private readonly Aircraft aircraft;
        private readonly List<Object> resources = new List<Object>();
        internal const int UpperDefault = 0, LowerDefault = 3;
        private readonly int[] pages = { UpperDefault, LowerDefault };
        // Both main displays share the operator's scope.
        private static readonly int[] RangeKm = { 10, 20, 40, 80, 160 };
        private static readonly int[] RangeNm = { 5, 10, 20, 40, 80 };
        private static readonly RectInt RangePlus = new RectInt(14, 202, 72, 40);
        private static readonly RectInt RangeMinus = new RectInt(14, 277, 72, 40);
        private int rangeIndex = 2;
        private GameObject panel;
        private RearMfdCanvas canvas;
        private MeshFilter panelMesh;
        private MeshRenderer panelRenderer;
        private Mesh normalMesh, faultMesh;
        private Material[] normalMaterials, faultMaterials, offMaterials;
        private UnitPart nose;
        private DisplayState shown;
        private float nextDraw;
        private int focusedScreen = -1, highlightedPage;
        private bool pageOpen;
        private bool disposed;
        private bool released;
        private Kr67RearEjection ejection;

        private enum DisplayState { Live, Fault, Off }

        private Kr67WsoDisplay(Aircraft aircraft) => this.aircraft = aircraft;

        internal static bool Replaces(string name) => name == "Rear station | instrument shroud" ||
            name == "Rear station | centre stick" || name.StartsWith("Rear station | MFD", StringComparison.Ordinal) ||
            name.StartsWith("Rear station | console key", StringComparison.Ordinal);

        internal static Renderer[] InstallModel(Aircraft aircraft, List<Object> aircraftResources, bool moldedConsole,
            MeshRenderer authoredCarrier)
        {
            var model = new Kr67WsoDisplay(aircraft);
            try { return model.BuildModel(moldedConsole, authoredCarrier); }
            finally { aircraftResources.AddRange(model.resources); }
        }

        internal static Kr67WsoDisplay Create(Aircraft aircraft, bool live = true)
        {
            var ejection = Kr67RearEjection.For(aircraft);
            if (ejection.ModuleReleased) return null;
            var display = new Kr67WsoDisplay(aircraft);
            display.ejection = ejection;
            try
            {
                display.Load(live);
                if (live)
                {
                    ejection.Display = display;
                    display.Update();
                }
                return display;
            }
            catch (Exception error)
            {
                display.Dispose();
                Debug.LogWarning("KR-67 WSO display could not open: " + error.Message);
                return null;
            }
        }

        private void Load(bool live)
        {
            // Read the native damage owner from partLookup, which retains detached parts.
            nose = aircraft.GetAllParts().FirstOrDefault(part => part && part.name == "nose");
            panelRenderer = aircraft.cockpit.GetComponentsInChildren<MeshRenderer>(true)
                .Single(renderer => renderer.name == PanelName);
            panel = panelRenderer.gameObject;
            panelMesh = panel.GetComponent<MeshFilter>();
            normalMesh = panelMesh.sharedMesh;
            offMaterials = panelRenderer.sharedMaterials;
            if (!live) return;
            navLights = aircraft.GetComponentInChildren<NavLights>(true);

            var tacticalScreen = aircraft.GetComponentInChildren<TacScreen>(true);
            if (!tacticalScreen && GameAssets.i && GameAssets.i.tacScreen)
                tacticalScreen = GameAssets.i.tacScreen.GetComponentInChildren<TacScreen>(true);
            var clock = tacticalScreen ? TacticalClock(tacticalScreen) : null;
            var font = clock && clock.font ? clock.font : TMP_Settings.defaultFontAsset;
            if (!font) throw new InvalidOperationException("The native instrument font is missing.");
            canvas = new RearMfdCanvas(font);
            var liveScreen = ScreenMaterial(offMaterials[Kr67WsoCockpitGeometry.UpperScreen], canvas.Texture);
            normalMaterials = ReplaceScreenMaterials(liveScreen);
            SetScreens(DisplayState.Live, normalMaterials, normalMesh);
        }

        private Renderer[] BuildModel(bool moldedConsole, MeshRenderer authoredCarrier)
        {
            var original = aircraft.cockpit.GetComponentsInChildren<MeshRenderer>(true);
            // The stock display already carries a shader and variants included in the player build.
            var screen = original.Where(renderer => renderer.name == "tacScreen")
                .SelectMany(renderer => renderer.sharedMaterials).FirstOrDefault(HasScreenMaps);
            if (!screen)
                screen = original.SelectMany(renderer => renderer.sharedMaterials)
                    .FirstOrDefault(material => HasScreenMaps(material) &&
                        material.name.StartsWith("Touchscreen_off", StringComparison.OrdinalIgnoreCase));
            if (!screen) throw new InvalidOperationException("The stock Ifrit display material is missing.");
            var off = PoweredOffMaterial(screen);
            if (authoredCarrier)
            {
                var meshFilter = authoredCarrier.GetComponent<MeshFilter>();
                var authoredMesh = meshFilter.sharedMesh;
                var materials = authoredCarrier.sharedMaterials;
                string[] order = { "panel", "rubber", "fastener", "PFD", "MFD", "key", "status" };
                var indices = order.Select(name => Array.FindIndex(materials, m => m && m.name == "WSO new | " + name)).ToArray();
                if (indices.Any(index => index < 0) || authoredMesh.subMeshCount != order.Length)
                    throw new InvalidOperationException("The authored WSO carrier has an unexpected set of material slots.");
                var triangles = indices.Select(index => authoredMesh.GetTriangles(index)).ToArray();
                for (int slot = 0; slot < triangles.Length; slot++) authoredMesh.SetTriangles(triangles[slot], slot, false);
                // Blender exports the old packed UVs. Normalize each pane
                // independently before assigning the live atlas, once per model.
                var uv = authoredMesh.uv;
                for (int pane = 0; pane < Kr67WsoCockpitGeometry.ScreenSlots.Length; pane++)
                {
                    var ids = triangles[Kr67WsoCockpitGeometry.ScreenSlots[pane]].Distinct().ToArray();
                    float left = ids.Min(i => uv[i].x), right = ids.Max(i => uv[i].x);
                    float bottom = ids.Min(i => uv[i].y), top = ids.Max(i => uv[i].y);
                    if (right <= left || top <= bottom) throw new InvalidOperationException("Missing WSO panel UVs.");
                    foreach (int i in ids)
                        uv[i] = WindowUv(pane, new Vector2((uv[i].x - left) / (right - left), (uv[i].y - bottom) / (top - bottom)));
                }
                authoredMesh.uv = uv;
                authoredCarrier.sharedMaterials = new[] { materials[indices[0]], materials[indices[1]], materials[indices[2]],
                    off, off, materials[indices[5]], off };
                authoredCarrier.name = PanelName;
                return new Renderer[] { authoredCarrier };
            }

            var shroud = original.SingleOrDefault(renderer => renderer.name == "Rear station | instrument shroud");
            if (!shroud) throw new InvalidOperationException("The original rear station shroud is missing.");
            var donor = shroud.sharedMaterials.FirstOrDefault(material => material);
            if (!donor) throw new InvalidOperationException("The original rear station material is missing.");

            var consoleDonor = original.FirstOrDefault(renderer => renderer.name == "cockpit_int");
            var mesh = Kr67WsoCockpitGeometry.Create(out var consoleMesh, aircraft, consoleDonor, moldedConsole, out var consoleMaterial);
            resources.Add(mesh);
            if (consoleMesh) resources.Add(consoleMesh);
            var shell = consoleDonor ? consoleDonor.sharedMaterials.FirstOrDefault(Kr67WsoCockpitGeometry.IsStockFinish) : null;
            if (shell)
            {
                shell = new Material(shell) { name = "KR-67 WSO charcoal fascia" };
                resources.Add(shell);
                Color tint = shell.GetColor("_BaseColor");
                float multiplier = moldedConsole ? .88f : .76f;
                shell.SetColor("_BaseColor", new Color(tint.r * multiplier, tint.g * multiplier, tint.b * multiplier, tint.a));
            }
            else shell = PanelMaterial(donor, "housing", new Color(.048f, .054f, .056f), .29f);
            var frame = PanelMaterial(donor, "bezel", new Color(.024f, .030f, .033f), .32f);
            var screws = PanelMaterial(donor, "fasteners", new Color(.118f, .123f, .124f), .43f);
            var keys = PanelMaterial(donor, "console keys", new Color(.081f, .085f, .079f), .25f);

            panel = new GameObject(PanelName) { layer = shroud.gameObject.layer };
            panel.transform.SetParent(shroud.transform.parent, false);
            panel.transform.SetPositionAndRotation(aircraft.transform.position, aircraft.transform.rotation);
            panelMesh = panel.AddComponent<MeshFilter>();
            normalMesh = mesh;
            panelMesh.sharedMesh = normalMesh;
            panelRenderer = panel.AddComponent<MeshRenderer>();
            panelRenderer.sharedMaterials = new[] { shell, frame, screws, off, off, keys, off };
            var installed = new List<Renderer> { panelRenderer };
            if (consoleMesh)
            {
                var fixedTrim = new GameObject(FixedTrimName) { layer = panel.layer };
                fixedTrim.transform.SetParent(panel.transform.parent, false);
                fixedTrim.transform.SetPositionAndRotation(panel.transform.position, panel.transform.rotation);
                fixedTrim.AddComponent<MeshFilter>().sharedMesh = consoleMesh;
                var trimRenderer = fixedTrim.AddComponent<MeshRenderer>();
                trimRenderer.sharedMaterials = new[] { shell, frame, screws, null, null, keys, consoleMaterial };
                installed.Add(trimRenderer);
            }

            foreach (var renderer in original.Where(renderer => Replaces(renderer.name)))
                renderer.enabled = false;
            return installed.ToArray();
        }

        private Material PoweredOffMaterial(Material screen)
        {
            var off = new Material(screen) { name = "KR-67 rear display powered off" };
            resources.Add(off);
            foreach (string property in new[] { "_BaseMap", "_MainTex", "_EmissionMap" })
                if (off.HasProperty(property)) off.SetTexture(property, null);
            foreach (string property in new[] { "_BaseColor", "_Color", "_EmissionColor" })
                if (off.HasProperty(property)) off.SetColor(property, Color.black);
            off.DisableKeyword("_EMISSION");
            return off;
        }

        private Material PanelMaterial(Material donor, string name, Color color, float smoothness)
        {
            var material = new Material(donor) { name = "KR-67 rear " + name };
            resources.Add(material);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        private static bool HasScreenMaps(Material material) =>
            material && (material.HasProperty("_BaseMap") || material.HasProperty("_MainTex"));

        private Material ScreenMaterial(Material source, Texture texture)
        {
            var material = new Material(source) { name = "KR-67 rear instrument screen" };
            resources.Add(material);
            SetScreenMap(material.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex");
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_EmissionMap"))
            {
                SetScreenMap("_EmissionMap");
                material.SetColor("_EmissionColor", new Color(.74f, .74f, .74f));
                material.EnableKeyword("_EMISSION");
            }
            return material;

            void SetScreenMap(string property)
            {
                material.SetTexture(property, texture);
                material.SetTextureScale(property, Vector2.one);
                material.SetTextureOffset(property, Vector2.zero);
            }
        }

        internal static Vector2 WindowUv(int screen, Vector2 uv) => RearMfdCanvas.WindowUv(screen, uv);

        internal void Update()
        {
            if (disposed || !aircraft || !panel) return;
            if (shown == DisplayState.Off) return;
            if (aircraft.pilots.Length > 1 && aircraft.pilots[1] && aircraft.pilots[1].ejected)
            {
                PowerOff();
                return;
            }
            if (!nose || nose.IsDetached())
            {
                ShowNoseFault();
                return;
            }
            if (shown != DisplayState.Live)
            {
                SetScreens(DisplayState.Live, normalMaterials, normalMesh);
                nextDraw = 0f;
            }
            float now = Time.unscaledTime;
            if (now < nextDraw) return;
            nextDraw = now + .1f;
            UpdateScope();
            canvas.Begin();
            for (int screen = 0; screen < pages.Length; screen++)
                DrawPage(screen, pages[screen]);
            DrawStatus();
            canvas.Commit();
        }

        private Material[] ReplaceScreenMaterials(Material glass)
        {
            var materials = (Material[])offMaterials.Clone();
            foreach (int slot in Kr67WsoCockpitGeometry.ScreenSlots) materials[slot] = glass;
            return materials;
        }

        private void ShowNoseFault()
        {
            if (shown == DisplayState.Fault || !GameAssets.i || !GameAssets.i.BSOD) return;
            if (!faultMesh)
            {
                // The live UVs address separate windows of an atlas. Each
                // screen needs full-range UVs for the stock fault material.
                faultMesh = Object.Instantiate(normalMesh);
                resources.Add(faultMesh);
                var uv = faultMesh.uv;
                for (int screen = 0; screen < Kr67WsoCockpitGeometry.ScreenSlots.Length; screen++)
                {
                    Vector2 origin = WindowUv(screen, Vector2.zero);
                    Vector2 extent = WindowUv(screen, Vector2.one) - origin;
                    int submesh = Kr67WsoCockpitGeometry.ScreenSlots[screen];
                    foreach (int index in faultMesh.GetTriangles(submesh).Distinct())
                    {
                        Vector2 point = uv[index] - origin;
                        uv[index] = new Vector2(point.x / extent.x, point.y / extent.y);
                    }
                }
                faultMesh.uv = uv;
                faultMaterials = ReplaceScreenMaterials(GameAssets.i.BSOD);
            }
            SetScreens(DisplayState.Fault, faultMaterials, faultMesh);
        }

        internal void PowerOff()
        {
            if (!disposed && panel && shown != DisplayState.Off)
                SetScreens(DisplayState.Off, offMaterials, normalMesh);
        }

        internal Rigidbody Release()
        {
            if (!panel || released) return null;
            PowerOff();
            var body = aircraft.rb;
            Vector3 launch = aircraft.transform.TransformDirection(new Vector3(0f, 19f, .8f));
            Vector3 position = aircraft.transform.TransformPoint(new Vector3(0f, .72f, 5.54f));
            panel.name = "KR-67 | Jettisoned WSO displays";
            panel.transform.SetParent(null, true);
            var group = aircraft.cockpit ? aircraft.cockpit.GetComponent<LODGroup>() : null;
            if (group)
            {
                var levels = group.GetLODs();
                for (int index = 0; index < levels.Length; index++)
                    levels[index].renderers = levels[index].renderers.Where(renderer => renderer && renderer != panelRenderer).ToArray();
                group.SetLODs(levels);
            }
            var debrisCollider = panel.AddComponent<BoxCollider>();
            debrisCollider.center = normalMesh.bounds.center;
            debrisCollider.size = normalMesh.bounds.size;
            debrisCollider.excludeLayers = ~(int)(PhysicsLayers.StaticsMask | PhysicsLayers.ShipsMask);
            var physics = panel.AddComponent<Rigidbody>();
            physics.mass = 32f;
            physics.centerOfMass = panel.transform.InverseTransformPoint(position);
            physics.velocity = (body ? body.GetPointVelocity(position) : Vector3.zero) + launch;
            physics.angularVelocity = body ? body.angularVelocity : Vector3.zero;
            physics.interpolation = RigidbodyInterpolation.Interpolate;
            // The detached carrier still uses the aircraft definition's shared mesh and dark screen material.
            Object.Destroy(panel, 8f);
            released = true;
            return physics;
        }

        private void SetScreens(DisplayState state, Material[] materials, Mesh mesh)
        {
            panelMesh.sharedMesh = mesh;
            panelRenderer.sharedMaterials = materials;
            shown = state;
        }

        internal bool Interactive => !disposed && !released && panel && shown == DisplayState.Live &&
            normalMesh && normalMesh.subMeshCount == 7 && normalMesh.GetIndexCount(6) > 0;

        internal void SetPage(int screen, int page)
        {
            if ((uint)screen >= pages.Length || (uint)page >= TabNames.Length || pages[screen] == page) return;
            pages[screen] = page;
            nextDraw = 0f;
        }

        internal void SetNavigation(int screen, int page, bool open)
        {
            if (focusedScreen == screen && highlightedPage == page && pageOpen == open) return;
            focusedScreen = screen;
            highlightedPage = page;
            pageOpen = open;
            nextDraw = 0f;
        }

        // One definition for painted keys, the pointer and the keyboard cursor.
        private static RectInt PageKey(int n) => new RectInt(12, 14 + 46*n, 76, 38);
        private static readonly RectInt ReleaseKey = new RectInt(419, 14, 166, 55);
        internal static int PageAt(Vector2 uv)
        {
            var p = Vector2Int.FloorToInt(uv);
            for (int i=0; i<TabNames.Length; i++) if (PageKey(i).Contains(p)) return i;
            return -1;
        }
        private static readonly Color32 Edge = new Color32(157, 172, 186, 255);
        private static readonly Color32 Grid = new Color32(66, 90, 106, 255);
        private static readonly Color32 KeyInk = new Color32(232, 223, 139, 255);
        private static readonly Color32 FuelInk = new Color32(249, 232, 93, 255);
        private string GearText() => aircraft.gearState == LandingGear.GearState.LockedRetracted ? "UP" :
            aircraft.gearState == LandingGear.GearState.LockedExtended ? "DOWN" : "TRANSIT";
        private void DrawStatus()
        {
            // Narrow repeater. Keep the defence selection and actual transmitter state
            // independent of the two switchable pages.
            canvas.Screen(2);
            canvas.Line(166,12,166,132,Edge);
            canvas.Line(427,12,427,132,Edge);
            var radar=RadarState();
            var gear=GearText();
            canvas.Text(13,10,143,35,"RDR  "+radar,22,radar=="FAIL"?canvas.Red:canvas.Green,Center);
            canvas.Text(13,50,143,34,"GEAR "+gear,17,gear=="TRANSIT"?canvas.Amber:canvas.Green,Center);
            var cm=aircraft.countermeasureManager;
            canvas.Text(13,90,143,39,"FLR "+(cm!=null&&cm.TryGetFlareEjector(out var bank)&&bank?
                bank.GetAmmo().ToString(CultureInfo.InvariantCulture):"--"),22,canvas.Green,Center);
            var current=aircraft.weaponManager?aircraft.weaponManager.currentWeaponStation:null;
            canvas.Text(177,10,239,29,current?.WeaponInfo?current.WeaponInfo.weaponName.ToUpperInvariant():"NIL",19,KeyInk,Center);
            canvas.Text(177,44,239,42,current!=null?current.GetAmmoReadout():"--",30,canvas.Green,Center);
            bool tx=aircraft.GetECMIntensity()>.001f;
            if(tx)canvas.Fill(178,92,237,37,canvas.Green);
            canvas.Text(180,91,233,39,"["+Kr67WsoView.DefenseName+"]  ECM "+(tx?"TX":Kr67WsoControls.CanUseCountermeasure(aircraft,Kr67WsoAction.JammerOn)?"STBY":"--"),22,tx?RearMfdCanvas.Black:canvas.Green,Center);
            var power=aircraft.GetPowerSupply();
            canvas.Text(436,7,152,32,"FUEL   KG",19,Edge,Center);
            canvas.Text(436,40,152,48,Number(aircraft.GetFuelQuantity()),31,FuelInk,Center);
            canvas.Text(432,92,158,37,"PWR "+(power?Percent(power.GetCharge()):"--"),20,canvas.Green,Center);
        }

        private void DrawPage(int screen,int page)
        {
            canvas.Screen(screen);
            for(int i=0;i<TabNames.Length;i++)
            {
                var key=PageKey(i);
                bool focus=screen==focusedScreen;
                bool cursor=focus && !pageOpen && i==highlightedPage;
                bool active=i==page;
                if(cursor) canvas.Fill(key.x,key.y,key.width,key.height,KeyInk);
                else if(active) canvas.Fill(key.x,key.y,key.width,key.height,RearMfdCanvas.Rail);
                Frame(key,active?canvas.Green:Edge);
                canvas.Text(key.x+2,key.y+1,key.width-4,key.height-2,TabNames[i],18,
                    cursor?RearMfdCanvas.Black:active?canvas.Green:KeyInk,Center);
                if(active)canvas.Fill(6,key.y+3,focus&&pageOpen?5:3,key.height-6,canvas.Green);
            }
            if(page!=1){
                canvas.Line(12,205,88,205,Grid);
                canvas.Text(10,214,80,24,"RDR",16,Edge,Center);
                var mode=RadarState();
                canvas.Text(8,239,84,28,mode,18,mode=="FAIL"?canvas.Red:canvas.Green,Center);
                canvas.Text(9,284,82,28,page==0?GearText():Bearing(heading)+"°",18,KeyInk,Center);
            }
            switch(page){
              case 0: DrawFlight(screen); break;
              case 1: DrawTactical(screen); break;
              case 2: DrawStores(); break;
              case 3: DrawSystems(); break;
            }
        }

        private void Row(int x,int y,int width,string name,string reading,Color32 ink,int label=60)
        {
            canvas.Text(x,y,label,28,name,16,canvas.Dim);
            canvas.Text(x+label,y,width-label,28,reading,19,ink,Right);
        }

        private void Bar(int x,int y,int width,int height,float value,Color32 color)
        {
            canvas.Box(x,y,width,height,Edge);
            if(!float.IsFinite(value))return;
            int n=Mathf.RoundToInt((height-4)*Mathf.Clamp01(value));
            if(n>0)canvas.Fill(x+2,y+height-2-n,width-4,n,color);
            for(int i=1;i<4;i++)canvas.Line(x-4,y+height*i/4,x+2,y+height*i/4,Edge);
        }

        private void DrawFlight(int screen)
        {
            bool metric=PlayerSettings.unitSystem==PlayerSettings.UnitSystem.Metric;
            var rb=aircraft.CockpitRB();
            float alt=metric?1:FeetPerMetre;
            var velocity=rb?rb.linearVelocity:Vector3.zero;
            var local=aircraft.transform.InverseTransformDirection(velocity-aircraft.GetWindVelocity());
            float vsi=velocity.y*(metric?1:FeetPerMetre*60f);
            float aoa=local.sqrMagnitude>25 ? Mathf.Atan2(-local.y,local.z)*Mathf.Rad2Deg:float.NaN;
            var attitude=aircraft.transform.eulerAngles;
            float pitch=-Mathf.DeltaAngle(0,attitude.x);
            float roll=Mathf.DeltaAngle(0,attitude.z);
            // Two circular segments share a chord, just like the front ADI.
            // No texture swaps, no camera or canvas borrowed from the pilot.
            var center=new Vector2(254,163);
            const float radius=100;
            float span=Mathf.Acos(Mathf.Clamp(pitch/50f,-1,1))*Mathf.Rad2Deg;
            float ground=180+roll;
            canvas.Segment(center,radius,ground-span,ground+span,new Color32(124,56,29,255));
            canvas.Segment(center,radius,ground+span,ground+360-span,new Color32(19,77,160,255));
            canvas.Arc(center.x,center.y,radius,0,360,Edge,1.7f);
            canvas.Line(Radial(center,ground-span,radius),Radial(center,ground+span,radius),RearMfdCanvas.White,2);
            for(int n=-60;n<=60;n+=30)
                canvas.Line(Radial(center,n,94),Radial(center,n,100),RearMfdCanvas.White,2);
            foreach(int side in Sides){
                canvas.Line(center,center+new Vector2(7*side,9),KeyInk,2.8f);
                canvas.Line(center+new Vector2(7*side,9),center+new Vector2(14*side,-4),KeyInk,2.8f);
                canvas.Line(center+new Vector2(14*side,-4),center+new Vector2(39*side,-4),KeyInk,2.8f);
                int x=254+side*119;
                canvas.Text(x-30,14,60,29,side<0?"AOA":"VSI",18,canvas.Green,Center);
                canvas.Line(x,61,x,265,canvas.Green,2);
                for(int t=-2;t<=2;t++)canvas.Line(x,163+t*51,x+side*(t==0?11:6),163+t*51,canvas.Green,1.8f);
                float value=side<0?aoa/30f:velocity.y/100f;
                if(!float.IsFinite(value))continue;
                float y=163-99*Mathf.Clamp(value,-1,1);
                canvas.Line(x+side*19,y-7,x+side*4,y,RearMfdCanvas.White,3);
                canvas.Line(x+side*19,y+7,x+side*4,y,RearMfdCanvas.White,3);
            }
            canvas.Text(172,10,165,44,Bearing(heading)+"°",28,canvas.Green,Center);
            canvas.Text(108,275,89,32,Number(aoa,"0.0")+"°",17,canvas.Green,Center);
            canvas.Text(206,275,194,32,rb?Number(vsi,"+0;-0;0")+(metric?" M/S":" FT/MIN"):"--",19,canvas.Green,Right);
            canvas.Line(416,9,416,321,Edge,1.8f);
            canvas.Text(428,13,160,25,metric?"KM/H":"KT",17,Edge,Center);
            canvas.Text(425,41,165,50,Number(aircraft.speed*(metric?3.6f:KnotsPerMetrePerSecond)),34,canvas.Green,Center);
            canvas.Line(425,101,588,101,Grid);
            canvas.Text(428,113,160,25,metric?"ALT   M":"ALT   FT",17,Edge,Center);
            canvas.Text(425,142,165,47,Number((float)aircraft.GlobalPosition().y*alt),30,canvas.Green,Center);
            canvas.Line(425,207,588,207,Grid);
            canvas.Text(428,222,160,25,metric?"RA   M":"RA   FT",17,Edge,Center);
            canvas.Text(425,251,165,46,Number(aircraft.radarAlt*alt),29,canvas.Green,Center);
        }
        private void Frame(RectInt bounds,Color32 ink)
        {
            int x=bounds.x,y=bounds.y,r=bounds.xMax-1,b=bounds.yMax-1;
            canvas.Line(x,y,r,y,ink,2);
            canvas.Line(x,b,r,b,ink,2);
            canvas.Line(x,y,x,b,ink,1.8f);
            canvas.Line(r,y,r,b,ink,1.8f);
        }

        private void DrawRangeKey(RectInt key, bool plus, bool available)
        {
            var ink = available ? canvas.Green : canvas.Rule;
            canvas.Fill(key.x, key.y, key.width, key.height, RearMfdCanvas.Rail);
            Frame(key,available?Edge:Grid);
            var c = key.center;
            canvas.Line(c.x - 10, c.y, c.x + 10, c.y, ink, 3f);
            if (plus) canvas.Line(c.x, c.y - 8, c.x, c.y + 8, ink, 3f);
        }


        internal void Activate(int screen, float x, float y)
        {
            if (!Interactive || !aircraft || (uint)screen >= pages.Length) return;
            if (pages[screen] == 1)
            {
                var point = Vector2Int.FloorToInt(new Vector2(x, y));
                if (RangePlus.Contains(point) && rangeIndex < RangeKm.Length - 1) rangeIndex++;
                else if (RangeMinus.Contains(point) && rangeIndex > 0) rangeIndex--;
                else return;
                nextDraw = 0f;
                return;
            }
            if (pages[screen] != 2) return;
            if (ReleaseKey.Contains(Vector2Int.FloorToInt(new Vector2(x,y))))
            {
                Kr67WsoView.ReleaseStore(aircraft);
                return;
            }
            int count = Mathf.Min(aircraft.weaponStations?.Count ?? 0, 16);
            for (int i = 0; i < count; i++)
                if (StoreCell(count, i).Contains(new Vector2Int((int)x, (int)y)))
                {
                    Kr67WsoView.SelectStore(aircraft.weaponStations[i]);
                    return;
                }
        }

        // Sparse loads read as a native weapon list. Denser loads keep up to
        // sixteen clickable stations without overlapping the independent trigger.
        private static RectInt StoreCell(int count, int i)
        {
            int cols=count<=6?1:count<=12?2:4;
            int w=486/cols, h=count<=12?39:56;
            return new RectInt(101+i%cols*w,83+i/cols*h,w-4,h-4);
        }

        private void DrawStores()
        {
            var current=aircraft.weaponManager?aircraft.weaponManager.currentWeaponStation:null;
            bool safe=current==null || current.SafetyIsOn(aircraft);
            bool ready=Kr67WsoView.CanRelease(aircraft,current);
            var release=ReleaseKey;
            canvas.Text(102,11,304,23,"WPN    /    "+(safe?"SAFE":"ARM"),17,safe?KeyInk:canvas.Green);
            canvas.Text(101,35,305,33,current?.WeaponInfo?current.WeaponInfo.weaponName.ToUpperInvariant():"NIL",24,canvas.Green);
            Frame(release,ready?KeyInk:Grid);
            canvas.Text(release.x+2,release.y+2,release.width-4,release.height-4,
                !Kr67WsoControls.CanSelectStation(current)?"PILOT":safe?"SAFE":ready?"RELEASE":"WAIT",
                21,ready?KeyInk:Edge,Center);
            canvas.Line(101,76,586,76,Edge);
            var stations=aircraft.weaponStations;
            int count=Mathf.Min(stations?.Count??0,16);
            if(count==0)canvas.Text(104,150,470,40,"NO STORES",24,Edge,Center);
            for(int i=0;i<count;i++){
                var station=stations[i];
                if(station==null)continue;
                var cell=StoreCell(count,i);
                int x=cell.x,y=cell.y,w=cell.width,h=cell.height;
                bool active=station==current,compact=count>12;
                Color32 ink=active?RearMfdCanvas.Black:canvas.Green;
                if(active)canvas.Fill(x,y,w,h,canvas.Green);
                else canvas.Line(x,y+h,x+w,y+h,Grid);
                int top=compact?23:h;
                canvas.Text(x+3,y,35,top,station.Number.ToString("00"),16,active?ink:KeyInk,Center);
                canvas.Text(x+w-61,y,54,top,station.GetAmmoReadout(),18,
                    active?ink:station.Ammo>0?canvas.Green:canvas.Amber,Right);
                string name=station.WeaponInfo?station.WeaponInfo.weaponName.ToUpperInvariant():"EMPTY";
                canvas.Text(x+(compact?4:45),y+(compact?24:0),w-(compact?8:110),compact?25:h,
                    name,count<=6?22:16,ink);
            }
            if(count>0&&count<=4){
                int y=269;
                canvas.Line(102,y,586,y,Edge);
                canvas.Text(103,y+6,478,35,Kr67WsoControls.DefenseReadout(aircraft),20,canvas.Green,Center);
            }
        }

        private void DrawSystems()
        {
            float fuel=aircraft.GetFuelLevel();
            var inputs=aircraft.GetInputs();
            float throttle=inputs==null?float.NaN:inputs.throttle;
            float mass=aircraft.GetMass();
            // Read the same sources as the front StatusGauges without sharing a renderer.
            var ir=aircraft.GetIRSource();
            float heat=ir!=null?Mathf.Clamp(ir.intensity,0,12):float.NaN;
            canvas.Line(329,10,329,320,Edge,1.7f);
            canvas.Text(100,10,78,28,"FUEL",17,canvas.Green,Center);
            canvas.Text(209,10,116,28,"THROTTLE",17,canvas.Green,Right);
            Bar(120,53,22,123,fuel,FuelInk);
            Bar(285,53,22,123,throttle,canvas.Green);
            canvas.Text(97,182,75,28,Percent(fuel),17,FuelInk,Center);
            canvas.Text(259,182,65,28,Percent(throttle),17,canvas.Green,Center);
            Gauge(214,116,58,heat/12f,Number(heat,"0.0"),"HEAT",FuelInk);
            canvas.Line(101,221,318,221,Grid);
            Row(103,226,215,"MASS",UnitConverter.WeightReading(mass),canvas.Green,60);
            Row(103,257,215,"TWR",aircraft.GetMaxThrust(out float thrust)&&mass>0?Number(thrust/(9.81f*mass),"0.00"):"--",canvas.Green);
            Row(103,288,215,"FCS",aircraft.flightAssist?"ASSIST":"MAN",canvas.Green);

            var engines=aircraft.engineStates!=null&&aircraft.engineStates.Count>0?aircraft.engineStates:aircraft.engines;
            for(int i=0;i<2;i++){
                var motor=engines!=null&&i<engines.Count?engines[i]:null;
                var jet=motor as Turbojet;
                bool fire=jet&&jet.engineFire;
                var ink=fire?canvas.Red:canvas.Green;
                int y=10+i*157;
                canvas.Text(340,y,156,26,i==0?"ENGINE LEFT":"ENGINE RIGHT",16,ink);
                float force=motor!=null?motor.GetThrust():float.NaN;
                float max=motor!=null?motor.GetMaxThrust():float.NaN;
                canvas.Text(493,y,95,26,fire?"FIRE":motor==null?"--":Number(force*.001f,"0.0")+" KN",15,ink,Right);
                float rpm=motor!=null?motor.GetRPMRatio():float.NaN;
                Gauge(401,y+75,40,max>0?force/max:float.NaN,max>0?Percent(force/max):"--","THRUST",ink);
                Gauge(526,y+75,40,rpm,Percent(rpm),"RPM",ink);
                if(i==0)canvas.Line(339,162,590,162,Edge,1.6f);
            }
        }

        private void Gauge(int x,int y,int radius,float ratio,string reading,string caption,Color32 ink)
        {
            var center=new Vector2(x,y);
            // Leave a clear numeric well under the needle even at idle and maximum RPM.
            const float stop=110f;
            canvas.Arc(x,y,radius,-stop,stop,Grid,3.5f);
            if(float.IsFinite(ratio)){
                float end=Mathf.Lerp(-stop,stop,Mathf.Clamp01(ratio));
                canvas.Arc(x,y,radius,-stop,end,ink,3.5f);
                canvas.Line(center,Radial(center,end,radius-5),RearMfdCanvas.White,2.6f);
            }
            canvas.Text(x-48,y+radius*.61f-11,96,22,reading,16,canvas.Green,Center);
            canvas.Text(x-51,y+radius+3,102,23,caption,15,canvas.Green,Center);
        }
        private string RadarState() => Kr67WsoControls.RadarLabel(aircraft);

        private static string Bearing(float angle) =>
            (Mathf.RoundToInt(Mathf.Repeat(angle, 360f)) % 360).ToString("000", CultureInfo.InvariantCulture);

        private static string Percent(float ratio) => float.IsFinite(ratio) ? Number(ratio * 100f) + "%" : "--";

        private static string Number(float value, string format = "0") =>
            float.IsFinite(value) ? value.ToString(format, CultureInfo.InvariantCulture) : "--";

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            BindRadar(null);
            if (ejection && ejection.Display == this) ejection.Display = null;
            if (panel && !released && offMaterials != null) SetScreens(DisplayState.Off, offMaterials, normalMesh);
            canvas?.Dispose();
            foreach (var resource in resources)
                if (resource) Object.Destroy(resource);
            resources.Clear();
        }
    }

    // Adapted from the FS-20E's retained, clipped uGUI instrument compositor.
    internal sealed class RearMfdCanvas : IDisposable
    {
        // Keep page coordinates and hit regions stable. Pack the three apertures
        // at their Blender glass aspects (638:213, 686:319, 428:83).
        private const int Width = 600, Height = 640, PageHeight = 330,
            LowerTop = 220, StatusTop = 515, StatusHeight = 144, Layer = 5; // Unity UI. Cold Front URP excludes layer 30, even for camera.Render().
        private const float UpperHeight = 641 / 3.2f, LowerHeight = 893 / 3.2f, RepeaterHeight = 372 / 3.2f;
        internal float UnitX { get; private set; }
        internal static readonly Color32 Black = new Color32(2, 7, 4, 255);
        internal static readonly Color32 Rail = new Color32(8, 22, 12, 255);
        internal static readonly Color32 White = new Color32(221, 238, 217, 255);
        internal readonly Color32 Green, Dim, Rule, Amber, Red;
        internal RenderTexture Texture { get; }
        private static int slot;
        private readonly GameObject rig;
        private readonly Camera camera;
        private readonly TMP_FontAsset font;
        private readonly RectTransform[] windows = new RectTransform[3];
        private readonly Dictionary<(int, RectInt), Group> groups = new Dictionary<(int, RectInt), Group>();
        private Group group;

        internal enum Align { Left, Center, Right }

        private sealed class Group
        {
            internal RectInt Bounds;
            internal RectTransform Fills, Strokes, Texts;
            internal readonly List<Image> Images = new List<Image>();
            internal readonly List<RearMfdStroke> Lines = new List<RearMfdStroke>();
            internal readonly List<TextMeshProUGUI> Labels = new List<TextMeshProUGUI>();
            internal int ImageCount, LineCount, LabelCount;

            internal void Begin() => ImageCount = LineCount = LabelCount = 0;

            internal void End()
            {
                HideUnused(Images, ImageCount);
                HideUnused(Lines, LineCount);
                HideUnused(Labels, LabelCount);
            }

            private static void HideUnused<T>(List<T> widgets, int active) where T : Component
            {
                for (int i = active; i < widgets.Count; i++) widgets[i].gameObject.SetActive(false);
            }
        }

        internal RearMfdCanvas(TMP_FontAsset nativeFont)
        {
            font = nativeFont;
            var theme = global::NuclearOption.UIStyleSystem.ThemeManager.Active?.ColorTheme;
            Green = theme != null ? Tint(theme.AllClear, new Color32(140, 255, 89, 255)) : new Color32(140, 255, 89, 255);
            Amber = theme != null ? Tint(theme.Warning, new Color32(255, 183, 48, 255)) : new Color32(255, 183, 48, 255);
            Red = theme != null ? Tint(theme.Alert, new Color32(255, 75, 40, 255)) : new Color32(255, 75, 40, 255);
            Dim = Color32.Lerp(Black, Green, .77f);
            Rule = Color32.Lerp(Black, Green, .38f);

            rig = new GameObject("KR-67 WSO instrument compositor");
            var root = Rect("Rear instrument windows", rig.transform);
            root.sizeDelta = new Vector2(Width, Height);
            root.position = new Vector3(-20000, -20000, 40000 + 20 * (slot++ % 2048));
            var sheet = root.gameObject.AddComponent<Canvas>();
            sheet.renderMode = RenderMode.WorldSpace;
            windows[0] = Rect("Upper MFD", root);
            windows[1] = Rect("Lower MFD", root);
            windows[2] = Rect("Status repeater", root);
            foreach (var window in windows) window.sizeDelta = new Vector2(Width, PageHeight);
            windows[2].sizeDelta = new Vector2(Width, StatusHeight);
            for (int i = 0; i < windows.Length; i++)
            {
                var (top, height) = Aperture(i);
                windows[i].anchoredPosition = new Vector2(0, -top);
                windows[i].localScale = new Vector3(1f, height / windows[i].sizeDelta.y, 1f);
            }

            int scale = AtlasScale();
            Texture = new RenderTexture(15 * scale, 16 * scale, 24, RenderTextureFormat.ARGB32)
            {
                name = "KR-67 rear MFDs / native SDF",
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
                mipMapBias = .10f,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = true,
                autoGenerateMips = false
            };
            Texture.Create();
            var eye = new GameObject("KR-67 private instrument camera");
            eye.transform.SetParent(rig.transform, false);
            eye.transform.position = root.position + new Vector3(Width * .5f, -Height * .5f, -5f);
            camera = eye.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = Height * .5f;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 10f;
            camera.cullingMask = 1 << Layer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Black;
            camera.targetTexture = Texture;
            camera.aspect = (float)Texture.width / Texture.height;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.enabled = false;
            sheet.worldCamera = camera;
        }

        private static Color32 Tint(Color color, Color32 fallback) => color.r + color.g + color.b < .05f ? fallback :
            (Color32)new Color(color.r, color.g, color.b, 1f);

        private static (float top, float height) Aperture(int screen) => screen switch
            {
                0 => (0f, (float)UpperHeight),
                1 => ((float)LowerTop, LowerHeight),
                _ => ((float)StatusTop, RepeaterHeight)
            };

        internal static Vector2 WindowUv(int screen, Vector2 uv)
        {
            var (top, height) = Aperture(screen);
            return new Vector2(uv.x, 1f - (top + (1f - uv.y) * height) / Height);
        }

        internal void Begin()
        {
            foreach (var entry in groups.Values) entry.Begin();
        }

        internal void Screen(int screen, RectInt? clip = null)
        {
            UnitX = windows[screen].localScale.y;
            var bounds = clip ?? new RectInt(0, 0, Width, screen == 2 ? StatusHeight : PageHeight);
            if (groups.TryGetValue((screen, bounds), out group)) return;
            var root = Rect("Instrument aperture", windows[screen]);
            root.anchoredPosition = new Vector2(bounds.x, -bounds.y);
            root.sizeDelta = new Vector2(bounds.width, bounds.height);
            root.gameObject.AddComponent<RectMask2D>();
            group = new Group { Bounds = bounds, Fills = Rect("Fills", root), Strokes = Rect("Strokes", root), Texts = Rect("Readouts", root) };
            groups.Add((screen, bounds), group);
        }

        // Cold Front shares render targets with the main camera. An oversized
        // auxiliary pass can break the sky pass for the rest of the session.
        // Keep the native 15:16 atlas and all three UV windows unchanged.
        private static int AtlasScale() => Mathf.Clamp(Mathf.Min(
            UnityEngine.Screen.width / 15, UnityEngine.Screen.height / 16), 1, 128);

        internal void Commit()
        {
            foreach (var entry in groups.Values) entry.End();
            int scale = AtlasScale();
            if (Texture.height != 16 * scale)
            {
                // Keep the same texture instance referenced by the screen materials.
                camera.targetTexture = null;
                Texture.Release();
                Texture.width = 15 * scale;
                Texture.height = 16 * scale;
                Texture.Create();
                camera.targetTexture = Texture;
            }
            Canvas.ForceUpdateCanvases();
            camera.Render();
            // URP may leave the lower levels stale for a manually rendered
            // world-space UI camera. Filter the completed frame once per update.
            Texture.GenerateMips();
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var child = new GameObject(name, typeof(RectTransform)) { layer = Layer };
            child.transform.SetParent(parent, false);
            var rect = (RectTransform)child.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            return rect;
        }

        private static T Widget<T>(List<T> cache, int index, string name, RectTransform owner) where T : Graphic
        {
            if (index < cache.Count) return cache[index];
            var rect = Rect(name, owner);
            rect.gameObject.AddComponent<CanvasRenderer>();
            var widget = rect.gameObject.AddComponent<T>();
            widget.raycastTarget = false;
            cache.Add(widget);
            return widget;
        }

        private void Place(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchoredPosition = new Vector2(x - group.Bounds.x, group.Bounds.y - y);
            rect.sizeDelta = new Vector2(w, h);
            if (!rect.gameObject.activeSelf) rect.gameObject.SetActive(true);
        }

        internal void Text(float x, float y, float w, float h, string value, float size, Color32 color, Align align = Align.Left)
        {
            bool initialize = group.LabelCount == group.Labels.Count;
            var label = Widget(group.Labels, group.LabelCount++, "Native instrument label", group.Texts);
            if (initialize)
            {
                label.font = font;
                label.enableWordWrapping = false;
                label.enableAutoSizing = true;
                label.enableKerning = false;
                label.richText = false;
                label.overflowMode = TextOverflowModes.Ellipsis;
            }
            // Restore square glyph metrics inside each scaled layout. Expand
            // in local space so TMP still fits text to the exact same cell.
            label.rectTransform.localScale = new Vector3(UnitX, 1f, 1f);
            Place(label.rectTransform, x, y - 1f, w / UnitX, h + 2f);
            size = Mathf.Min(h + 1, size * (UnitX < .75f ? 1.58f : 1.33f));
            label.fontSizeMin = .65f * size;
            label.fontSizeMax = size;
            label.fontSize = size;
            label.color = color;
            label.alignment = align == Align.Center ? TextAlignmentOptions.Midline :
                align == Align.Right ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
            if (label.text != value) label.text = value;
        }

        internal void Fill(int x, int y, int w, int h, Color32 color)
        {
            if (w <= 0 || h <= 0) return;
            var image = Widget(group.Images, group.ImageCount++, "Instrument fill", group.Fills);
            Place(image.rectTransform, x, y, w, h);
            image.color = color;
        }

        internal void Box(int x, int y, int w, int h, Color32 color)
        {
            Fill(x, y, w, 1, color);
            Fill(x, y + h - 1, w, 1, color);
            Fill(x, y, 1, h, color);
            Fill(x + w - 1, y, 1, h, color);
        }

        private RearMfdStroke Stroke(Color32 color, float thickness)
        {
            var stroke = Widget(group.Lines, group.LineCount++, "Instrument vector", group.Strokes);
            var bounds = group.Bounds;
            Place(stroke.rectTransform, bounds.x, bounds.y, bounds.width, bounds.height);
            stroke.color = color;
            stroke.Origin = bounds.position;
            stroke.UnitX = UnitX;
            stroke.Thickness = thickness;
            return stroke;
        }

        internal void Line(Vector2 a, Vector2 b, Color32 color, float thickness = 1.25f) => Stroke(color, thickness).Line(a, b);

        internal void Line(float x, float y, float u, float v, Color32 color, float thickness = 1.25f) =>
            Line(new Vector2(x, y), new Vector2(u, v), color, thickness);

        internal void Arc(float x, float y, float radius, float from, float to, Color32 color, float thickness = 1.25f) =>
            Stroke(color, thickness).Arc(new Vector2(x, y), radius, from, to);

        internal void Segment(Vector2 center,float radius,float start,float end,Color32 color)
        {
            if(end-start>.01f)Stroke(color,0).Arc(center,radius,start,end,RearMfdStroke.Shape.Segment);
        }

        internal void Sector(Vector2 center, float radius, float from, float to, Color32 color) =>
            Stroke(color, 0).Arc(center, radius, from, to, RearMfdStroke.Shape.Sector);

        internal void Ticks(Vector2 center, float radius, Color32 color) =>
            Stroke(color, 1.5f).Arc(center, radius, 0, 360, RearMfdStroke.Shape.Ticks);

        public void Dispose()
        {
            if (camera) camera.targetTexture = null;
            if (rig) { rig.SetActive(false); Object.Destroy(rig); }
            if (Texture) { Texture.Release(); Object.Destroy(Texture); }
        }
    }

    internal sealed class RearMfdStroke : MaskableGraphic
    {
        internal Vector2 Origin;
        internal float UnitX;
        internal float Thickness;
        private Vector2 start, end;
        private float radius, fromAngle, toAngle;
        internal enum Shape { Line, Arc, Sector, Segment, Ticks }
        private Shape shape;

        internal void Line(Vector2 a, Vector2 b)
        {
            start = a;
            end = b;
            shape = Shape.Line;
            SetVerticesDirty();
        }

        internal void Arc(Vector2 center, float r, float from, float to, Shape mode = Shape.Arc)
        {
            start = center;
            radius = r;
            fromAngle = from;
            toAngle = to;
            shape = mode;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            bool curved = shape != Shape.Line;
            int count = curved ? Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(toAngle - fromAngle) / 3f)) : 1;
            Vector2 previous = curved ? Polar(fromAngle) : start;
            var solid = (Color32)color;
            var clear = solid;
            clear.a = 0;
            float half = Thickness * .5f;
            if (shape == Shape.Ticks)
            {
                // One retained graphic for the whole azimuth scale.
                for (int i = 0; i < 72; i++)
                {
                    bool major = i % 6 == 0;
                    var a = Polar(i * 5);
                    var b = start + (a - start) * (1 + (major ? 5f : i % 2 == 0 ? 4f : 2f) / radius);
                    var dir = (b - a).normalized;
                    var normal = new Vector2(-dir.y, dir.x);
                    float h = major ? 1.25f : half;
                    Strip(mesh, a, b, normal, -h, h, solid, solid);
                }
                return;
            }
            if (shape == Shape.Segment)
            {
                for (int i = 0; i <= count; i++)
                {
                    mesh.AddVert(Point(Polar(Mathf.Lerp(fromAngle,toAngle,(float)i/count))),solid,Vector2.zero);
                    if (i >= 2) mesh.AddTriangle(0,i-1,i);
                }
                return;
            }
            if (shape == Shape.Sector)
            {
                mesh.AddVert(Point(start), solid, Vector2.zero);
                for (int i = 0; i <= count; i++)
                {
                    mesh.AddVert(Point(Polar(Mathf.Lerp(fromAngle, toAngle, (float)i / count))), clear, Vector2.zero);
                    if (i > 0) mesh.AddTriangle(0, i, i + 1);
                }
                return;
            }
            for (int i = 1; i <= count; i++)
            {
                Vector2 next = curved ? Polar(Mathf.Lerp(fromAngle, toAngle, (float)i / count)) : end;
                Vector2 direction = (next - previous).normalized;
                var normal = new Vector2(-direction.y, direction.x);
                Strip(mesh, previous, next, normal, -half, half, solid, solid);
                Strip(mesh, previous, next, normal, half, half + .75f, solid, clear);
                Strip(mesh, previous, next, normal, -half - .75f, -half, clear, solid);
                previous = next;
            }
        }

        private Vector2 Polar(float angle)
        {
            float radians = angle * Mathf.Deg2Rad;
            return start + new Vector2(Mathf.Sin(radians) * UnitX, -Mathf.Cos(radians)) * radius;
        }

        private Vector2 Point(Vector2 position) => new Vector2(position.x - Origin.x, Origin.y - position.y);

        private void Strip(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 normal, float inner, float outer,
            Color32 first, Color32 last)
        {
            int index = mesh.currentVertCount;
            mesh.AddVert(Point(a + normal * inner), first, Vector2.zero);
            mesh.AddVert(Point(b + normal * inner), first, Vector2.zero);
            mesh.AddVert(Point(b + normal * outer), last, Vector2.zero);
            mesh.AddVert(Point(a + normal * outer), last, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index + 2, index + 3, index);
        }
    }
}

