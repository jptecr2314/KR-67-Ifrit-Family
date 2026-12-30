using System.Collections.Generic;
using UnityEngine;

namespace JpT.NuclearOption.Kr67Family
{
    // All coordinates are in the Ifrit's authored airframe, independent of world origin and camera zoom.
    internal sealed class Kr67WsoPointer
    {
        private readonly Transform cockpit;
        private readonly Matrix4x4 toAirframe;
        private readonly Kr67WsoMfdNavigation navigation;
        private readonly Bank[] banks = new Bank[2];
        private readonly float[] angles = { 0, 0 };
        private int hover = -1, pressed = -1;
        private float releaseAt;
        private bool active, visible;
        private CursorLockMode priorLock;
        private Vector2 mouse;
        private Camera view;
        private static readonly string[] Hints = {
            "Upper / Flight", "Upper / Tactical", "Upper / Stores", "Upper / Systems",
            "Lower / Flight", "Lower / Tactical", "Lower / Stores", "Lower / Systems",
            "Upper display", "Lower display", "Previous tab", "Next tab", "Open tab",
            "Previous tab", "Next tab", "Back", "Open tab", "Flares", "Toggle jammer",
            "Upper page  ·  Scroll", "Lower page  ·  Scroll"
        };
        private static readonly Vector3 Eye = new Vector3(0,1.34f,4.68f);
        private static readonly Vector3 DeckNormal = new Vector3(0,1,.098f).normalized;

        internal Kr67WsoPointer(Transform tub, Vector3 eye, Quaternion orientation, Kr67WsoMfdNavigation nav)
        {
            cockpit = tub;
            navigation = nav;
            toAirframe = Matrix4x4.Translate(Eye) * Matrix4x4.TRS(eye,orientation,Vector3.one).inverse;
            foreach (var filter in tub.GetComponentsInChildren<MeshFilter>(true))
            {
                int index = filter.name == Kr67WsoDisplay.PanelName ? 0 :
                    filter.name == Kr67WsoDisplay.FixedTrimName ? 1 : -1;
                if (index < 0 || !filter.sharedMesh || !filter.sharedMesh.isReadable) continue;
                var relative = Matrix4x4.identity;
                var t = filter.transform;
                while (t && t != tub)
                {
                    relative = Matrix4x4.TRS(t.localPosition,t.localRotation,t.localScale) * relative;
                    t = t.parent;
                }
                banks[index] = new Bank(filter, toAirframe * relative, index == 0);
            }
        }

        internal bool Update(Camera camera, bool available)
        {
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            return Sample(camera, available && Application.isFocused && alt, Input.mousePosition,
                Input.GetMouseButtonDown(0), Input.GetMouseButtonDown(1), Input.mouseScrollDelta.y);
        }

        private bool Sample(Camera camera, bool enabled, Vector2 position, bool left, bool right, float wheel)
        {
            if (!enabled || !camera || !cockpit)
            {
                Release();
                return false;
            }
            if (!active)
            {
                priorLock = Cursor.lockState;
                visible = Cursor.visible;
                active = true;
            }
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;
            view = camera;
            mouse = position;
            // Use the rendered eye orientation, avoiding subtraction of large world positions.
            var dir = camera.ScreenPointToRay(mouse).direction;
            var local = toAirframe.MultiplyVector(cockpit.InverseTransformDirection(dir));
            Process(local, left, right, wheel);
            return true;
        }

        private void Process(Vector3 direction, bool left, bool right, float scroll)
        {
            hover = Hit(direction);
            if (pressed >= 0 && Time.unscaledTime >= releaseAt) Animate(-1);
            if (right) { navigation.Handle(Kr67WsoMfdKey.Back); return; }
            for (int i = 0; i < 2; ++i)
            {
                if (!ScreenHit(i, direction, out Vector2 uv)) continue;
                if (scroll != 0) { navigation.Step(i, scroll < 0 ? -1 : 1); return; }
                if (left)
                {
                    int page = Kr67WsoDisplay.PageAt(uv);
                    if (page >= 0) navigation.Select(i, page);
                    else navigation.Activate(i, uv.x, uv.y);
                    return;
                }
                break;
            }
            if (hover < 0 || (!left && scroll == 0)) return;
            if (hover >= 19)
            {
                int dial = hover - 19;
                int page = navigation.Step(dial, scroll < 0 ? -1 : 1);
                angles[dial] = (page - 1.5f) * 32f;
            }
            else if (scroll != 0)
            {
                if (hover < 8) navigation.Step(hover / 4, scroll < 0 ? -1 : 1);
                else navigation.Handle(scroll > 0 ? Kr67WsoMfdKey.Up : Kr67WsoMfdKey.Down);
                return;
            }
            else if (hover < 8) navigation.Select(hover / 4, hover % 4);
            else if (hover == 17 || hover == 18) 
            {
                var crew = Kr67Multicrew.Instance;
                if (!crew) return;
                if (hover == 17) crew.RequestAction(Kr67WsoAction.Flare);
                else crew.ToggleJammer();
            }
            else navigation.Handle(hover switch {
                8 => Kr67WsoMfdKey.Left, 9 => Kr67WsoMfdKey.Right,
                10 or 13 => Kr67WsoMfdKey.Up, 11 or 14 => Kr67WsoMfdKey.Down,
                15 => Kr67WsoMfdKey.Back, _ => Kr67WsoMfdKey.Open });
            Animate(hover);
            releaseAt = Time.unscaledTime + .13f;
        }

        // Surface positions measured on the two clipped display quads, in canvas coordinates.
        internal static bool ScreenHit(int i, Vector3 d, out Vector2 point, float margin = 0)
        {
            point = default;
            if (d.z <= 0) return false;
            bool upper = i == 0, status = i == 2;
            float bottom = status ? 1.192f - .045f * .983f : upper ? .9011f : .6081f;
            float height = status ? .090f * .983f : upper ? .2075f : .2705f;
            float slope = status ? .184f/.983f : (upper ? .0479f : .1691f) / height;
            float depth = status ? 5.741f - .045f * .184f : upper ? 5.6419f : 5.3977f;
            float denom = d.z - slope*d.y;
            if (denom <= 0) return false;
            var p = Eye + d * ((depth - Eye.z + slope*(Eye.y-bottom)) / denom);
            float width = status ? .448f : upper ? .638f : .686f;
            point = new Vector2((p.x/width + .5f)*600, 330*(1-(p.y-bottom)/height));
            return Mathf.Abs(p.x) <= width*.5f + margin && p.y >= bottom-margin && p.y <= bottom+height+margin;
        }

        private static int Hit(Vector3 d)
        {
            if (d.z <= 0) return -1;
            for (int i=0; i<2; i++)
            {
                if (!ScreenHit(i, d, out Vector2 uv)) continue;
                int page = Kr67WsoDisplay.PageAt(uv);
                // Don't pass the ray through a blank patch of glass to the physical keys.
                return page < 0 ? -1 : i * 4 + page;
            }
            if (d.y >= 0) return -1;
            for (int i=0;i<8;i++)
            {
                var p = Center(i);
                var delta = Eye + d*((p.y-Eye.y)/d.y) - p;
                if (Mathf.Abs(delta.x)<.05f && Mathf.Abs(delta.z)<(i<4?.034f:.022f)) return i;
            }
            // Markings are printed on the sloping base below the raised thumb cap.
            // Give their footprints priority over the enlarged cap hit area.
            for (int i=8;i<=11;i++)
            {
                var mark = Center(i);
                var delta = Eye + d*((mark.y-Eye.y)/d.y) - mark;
                if (Mathf.Abs(delta.x)<.008f && Mathf.Abs(delta.z)<.008f) return i;
            }
            for (int i=12;i<=20;i++)
            {
                var p = Center(i);
                var delta = Eye + d*((p.y-Eye.y)/d.y) - p;
                if (i==12 && Mathf.Abs(delta.x)<.037f && Mathf.Abs(delta.z)<.037f)
                {
                    if (Mathf.Max(Mathf.Abs(delta.x),Mathf.Abs(delta.z))<.017f) return 12;
                    return Mathf.Abs(delta.x)>Mathf.Abs(delta.z) ? (delta.x<0?8:9) : (delta.z>0?10:11);
                }
                if (i>12 && Mathf.Abs(delta.x)<.031f && Mathf.Abs(delta.z)<(i>=19?.034f:.019f)) return i;
            }
            return -1;
        }

        private static Vector3 Center(int id)
        {
            if (id<4) return new Vector3((id-1.5f)*.15f,.899f,5.600f);
            if (id<8) return new Vector3((id-5.5f)*.1612f,.605f,5.376f);
            if (id==8) return new Vector3(-.446f,.72649f,5.070f);
            if (id==9) return new Vector3(-.394f,.72649f,5.070f);
            if (id==10) return new Vector3(-.420f,.72394f,5.096f);
            if (id==11) return new Vector3(-.420f,.72904f,5.044f);
            if (id==12) return new Vector3(-.42f,.74f,5.07f);
            if (id<=14) return new Vector3(-.42f,id==13?.72f:.716f,id==13?5.133f:5.174f);
            if (id<=18) return new Vector3(id<17?-.414f:.414f,id%2==1?.71f:.706f,id%2==1?5.229f:5.268f);
            return new Vector3(.42f,id==19?.75f:.741f,id==19?5.05f:5.145f);
        }

        private void Animate(int next)
        {
            int previous = pressed;
            pressed = next;
            if (previous>=0 && (previous<8)!=(next<8) && next>=0)
                banks[previous<8?0:1]?.Apply(-1, angles);
            int id = next>=0 ? next : previous;
            if (id>=0) banks[id<8?0:1]?.Apply(next,angles);
        }

        internal void Draw()
        {
            if (!active || hover<0 || !view || !cockpit || Event.current.type!=EventType.Repaint) return;
            float x = Mathf.Clamp(mouse.x+16,0,Screen.width-180);
            float y = Mathf.Clamp(Screen.height-mouse.y+16,0,Screen.height-28);
            var old = GUI.color;
            GUI.color = new Color(.035f,.065f,.08f,.96f);
            GUI.DrawTexture(new Rect(x,y,176,25),Texture2D.whiteTexture);
            GUI.color = pressed==hover ? Color.white : new Color(.5f,1f,.84f);
            GUI.DrawTexture(new Rect(x,y,3,25),Texture2D.whiteTexture);
            GUI.Label(new Rect(x+10,y+2,165,22),Hints[hover]);
            var tip = Center(hover);
            var offset = cockpit.TransformDirection(toAirframe.inverse.MultiplyVector(tip-Eye));
            var pixel = view.WorldToScreenPoint(view.transform.position + offset);
            if (pixel.z>0)
            {
                float width = hover<8 ? 14 : 7;
                float yIndex = Screen.height - pixel.y;
                GUI.DrawTexture(new Rect(pixel.x-width*.5f,yIndex-1,width,2),Texture2D.whiteTexture);
                GUI.color = new Color(.25f,1f,.75f,pressed==hover?.42f:.18f);
                GUI.DrawTexture(new Rect(pixel.x-width*.5f-2,yIndex-3,width+4,6),Texture2D.whiteTexture);
            }
            GUI.color = old;
        }

        internal void Release()
        {
            if (pressed>=0) Animate(-1);
            if (!active) return;
            active = false;
            view = null;
            hover = -1;
            Cursor.lockState = priorLock;
            Cursor.visible = visible;
        }

        internal void Dispose()
        {
            Release();
            foreach (var bank in banks) bank?.Dispose();
        }

        // A private working mesh keeps animation local to the seated player. Only key and marking
        // vertices move. Never put the live mesh back over a failed or released panel.
        private sealed class Bank
        {
            private readonly MeshFilter filter;
            private readonly Mesh original;
            private Mesh copy;
            private readonly Matrix4x4 forward, inverse;
            private readonly Vector3[] rest, vertices;
            private readonly List<(int index,int id)> moving = new List<(int,int)>();

            internal Bank(MeshFilter filter, Matrix4x4 transform, bool panel)
            {
                this.filter = filter;
                original = filter.sharedMesh;
                forward = transform;
                inverse = transform.inverse;
                rest = original.vertices;
                vertices = (Vector3[])rest.Clone();
                var used = new HashSet<int>();
                foreach (int slot in panel ? new[]{5} : new[]{3,5})
                {
                    if (slot>=original.subMeshCount) continue;
                    foreach (int index in original.GetTriangles(slot))
                    {
                        if (!used.Add(index)) continue;
                        var p = forward.MultiplyPoint3x4(rest[index]);
                        for (int id=panel?0:12; id<(panel?8:21); id++)
                        {
                            var v=p-Center(id);
                            if (Mathf.Abs(v.x)>(panel?.045f:id==12?.017f:.027f) ||
                                Mathf.Abs(v.z)>(panel?.02f:id>=19?.024f:id==12?.017f:.016f) ||
                                Mathf.Abs(v.y)>(id>=19?.027f:.018f)) continue;
                            moving.Add((index,id));
                            break;
                        }
                    }
                }
            }

            internal void Apply(int key, float[] angles)
            {
                if (!filter || moving.Count==0 || (filter.sharedMesh!=original && filter.sharedMesh!=copy)) return;
                if (!copy)
                {
                    copy = Object.Instantiate(original);
                    copy.MarkDynamic();
                }
                for (int i=0;i<moving.Count;i++)
                {
                    var (index,id) = moving[i];
                    var p = forward.MultiplyPoint3x4(rest[index]);
                    if (id>=19)
                    {
                        var c = Center(id);
                        p = c + Quaternion.AngleAxis(angles[id-19],DeckNormal)*(p-c);
                    }
                    if (id==key || (id==12 && key>=8 && key<=11))
                        p -= (id<4 ? Vector3.up : id<8 ? new Vector3(0,.53f,-.848f) : DeckNormal)*.003f;
                    vertices[index] = inverse.MultiplyPoint3x4(p);
                }
                copy.vertices = vertices;
                filter.sharedMesh = copy;
            }

            internal void Dispose()
            {
                if (!copy) return;
                if (filter && filter.sharedMesh==copy) filter.sharedMesh=original;
                Object.Destroy(copy);
            }
        }
    }
}

