using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Japensou.NuclearOption.Kr67Family
{
    // A skin for the native gauge. Its app still owns placement, WING readout,
    // HUD visibility, input and fading. No player/global aircraft lookups.
    public sealed class Kr67X2Diagram : MaskableGraphic
    {
        static readonly AccessTools.FieldRef<WingAngleGauge,IWingAngleGauge> Source =
            AccessTools.FieldRefAccess<WingAngleGauge,IWingAngleGauge>("wingAngleInterface");
        [SerializeField] WingAngleGauge gauge;
        [SerializeField] Image ink;
        [SerializeField] TMPro.TextMeshProUGUI label, mode;
        float nextModeRefresh;
        SwingWingController source;
        Kr67X2Sweep rig;
        float sweep, target;
        static readonly Vector2 Hinge=new Vector2(Kr67X2.HingeX,Kr67X2.HingeZ);

        internal static void Attach(WingAngleGauge gauge)
        {
            var scaler=gauge.transform.Find("scaler");
            if(!scaler) return;
            var donor=scaler.Find("fuselage")?.GetComponent<Image>();
            if(!donor) return;
            // FadeIn can re-enable the Image components. Park their GameObjects
            // instead, retaining all native transform and colour references.
            foreach(Transform child in scaler) child.gameObject.SetActive(false);
            var label=gauge.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);

            var status=Instantiate(label,label.transform.parent,false);
            status.name="sweepMode";

            status.text="AUTO";
            var go=new GameObject("X2 wing",typeof(RectTransform),typeof(CanvasRenderer));
            go.transform.SetParent(scaler,false);
            var drawing=go.AddComponent<Kr67X2Diagram>();
            drawing.gauge=gauge;
            drawing.ink=donor;
            drawing.label=label;
            drawing.mode=status;
            drawing.raycastTarget=false;
            drawing.rectTransform.sizeDelta=new Vector2(118,140);
            drawing.rectTransform.anchoredPosition=new Vector2(-47,-4);

            // Parent both readouts to the drawing so HUD scale changes never
            // separate the text from its contrast strip.
            void Position(TMPro.TextMeshProUGUI text,float x,float width)
            {
                var rect=text.rectTransform;
                rect.SetParent(drawing.rectTransform,false);
                rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
                rect.anchoredPosition=new Vector2(x,62);
                rect.localScale=Vector3.one*.35f;
                rect.sizeDelta=new Vector2(width/.35f,32);
                text.alignment=TMPro.TextAlignmentOptions.Center;
                text.raycastTarget=false;
            }
            Position(drawing.label,-20,60);
            Position(status,31,38);
        }

        void LateUpdate()
        {
            if(!gauge || !ink) return;
            var controller=Source(gauge) as SwingWingController;
            if(source!=controller)
            {
                nextModeRefresh=0;
                source=controller;
                rig=source ? source.GetComponent<Kr67X2Sweep>() : null;
            }
            color=rig && ink.enabled && gauge.isActiveAndEnabled ? ink.color : Color.clear;
            bool visible=rig && label.enabled && color.a>0f;
            if(mode.enabled!=visible) mode.enabled=visible;
            if(!visible) { nextModeRefresh=0; return; }
            mode.color=label.color;
            if(Time.unscaledTime>=nextModeRefresh)
            {
                mode.text=rig.AutoSweep ? "AUTO" : "MAN";
                nextModeRefresh=Time.unscaledTime+.1f;
            }
            float pose=rig.WingPosition, cmd=rig.Command;
            if(pose==sweep && target==cmd) return;
            sweep=pose;target=cmd;
            SetVerticesDirty();
        }

        // Left wing only. X/Z stations from x2.mesh, in the extended frame.
        // Stop at the shoulder to leave room for the fully swept index.
        static readonly Vector2[] Root={
            new Vector2(1.82f,2.22f),new Vector2(2.59f,2.22f),new Vector2(5.30f,-2.46f),
            new Vector2(5.94f,-4.88f),new Vector2(3.53f,-5.99f),new Vector2(2.71f,-5.52f),
            new Vector2(1.99f,-4.40f)};
        static readonly Vector2[] Panel={
            new Vector2(4.73f,-4.26f),new Vector2(5,-3.41f),new Vector2(9.81f,-.77f),
            new Vector2(9.75f,-1.41f),new Vector2(9.20f,-2.02f),new Vector2(6.47f,-4.27f),
            new Vector2(5.85f,-4.67f),new Vector2(5.43f,-4.71f),new Vector2(5,-4.66f)};
        const int Intervals=48;
        const float ScaleRadius=8.08f;
        static readonly Vector2 Tip=(Panel[2]-Hinge).normalized;
        static Vector2 Rotate(Vector2 v,float fraction)
        {
            float a=Kr67X2.Travel*Mathf.Deg2Rad*fraction;
            return v*Mathf.Cos(a)+new Vector2(-v.y,v.x)*Mathf.Sin(a);
        }
        static Vector2[] ScaleArc()
        {
            var arc=new Vector2[Intervals+1];
            for(int i=0;i<=Intervals;i++)
                arc[i]=Hinge+Rotate(Tip,(float)i/Intervals)*ScaleRadius;
            return arc;
        }
        static readonly Vector2[] Arc=ScaleArc();
        readonly Vector2[] moving=new Vector2[Panel.Length];
        readonly Vector2[] segment=new Vector2[2];

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if(!rig || color.a<=0f) return;
            Color Tone(float opacity)=>new Color(color.r,color.g,color.b,opacity*color.a);
            Color Dark(float opacity)=>new Color(.003f,.022f,.032f,opacity*color.a);
            var primary=Tone(1);
            var secondary=Tone(.80f);
            var detail=Tone(.55f);
            var clear=Dark(0);
            void Vertex(Vector2 p,Color c)=>mesh.AddVert(new Vector2(6.93f-p.x,p.y+.98f)*9.65f,c,Vector2.zero);
            void Fill(Vector2 a,Vector2 b,Vector2 c,Color tint)
            {
                int n=mesh.currentVertCount;
                Vertex(a,tint);Vertex(b,tint);Vertex(c,tint);
                mesh.AddTriangle(n,n+1,n+2);
            }
            // A continuous strip keeps alpha and width constant at joins,
            // especially along the scale. Subtle keyline against bright sky.
            void Stroke(Vector2[] path,bool loop,float width,Color tint)
            {
                int count=path.Length, first=mesh.currentVertCount;
                float w=width*.5f;
                Color rim=Dark(width<.09f ? .58f : .82f);
                Vector2 Normal(Vector2 v)=>new Vector2(-v.y,v.x).normalized;
                for(int i=0;i<count;i++)
                {
                    var p=path[i];
                    var a=Normal(p-path[(i+count-1)%count]);
                    var b=Normal(path[(i+1)%count]-p);
                    if(!loop && i==0) a=b;
                    if(!loop && i==count-1) b=a;
                    var n=(a+b)/Mathf.Max(.65f,1f+Vector2.Dot(a,b));
                    Vertex(p-n*(w+.107f),clear);Vertex(p-n*(w+.036f),rim);
                    Vertex(p-n*w,tint);Vertex(p+n*w,tint);
                    Vertex(p+n*(w+.036f),rim);Vertex(p+n*(w+.107f),clear);
                    if(i==0) continue;
                    Join(first+(i-1)*6,first+i*6);
                }
                if(loop) Join(first+(count-1)*6,first);
            }
            void Join(int a,int b)
            {
                for(int i=0;i<5;i++)
                {
                    mesh.AddTriangle(a+i,b+i,a+i+1);
                    mesh.AddTriangle(b+i,b+i+1,a+i+1);
                }
            }
            void Line(Vector2 a,Vector2 b,float width,Color tint)
            {
                segment[0]=a;segment[1]=b;Stroke(segment,false,width,tint);
            }

            // Slim translucent backing, like the native mode annunciations.
            int start=mesh.currentVertCount;
            void Band(float x,float alpha)
            {
                mesh.AddVert(new Vector2(x,55),Dark(alpha),Vector2.zero);
                mesh.AddVert(new Vector2(x,69),Dark(alpha),Vector2.zero);
            }
            Band(-52,0);Band(-49,.86f);Band(49,.86f);Band(52,0);
            for(int n=start;n<start+6;n+=2)
            {
                mesh.AddTriangle(n,n+1,n+2);
                mesh.AddTriangle(n+1,n+3,n+2);
            }
            Line(new Vector2(5.54f,5.01f),new Vector2(5.54f,5.88f),.06f,detail);

            // Fixed shoulder, inner/outer seams and trailing-edge elevon.
            for(int i=2;i<Root.Length;i++) Fill(Root[0],Root[i-1],Root[i],Dark(.46f));
            Line(new Vector2(2.71f,2.01f),Root[5],.067f,detail);
            Line(new Vector2(3.76f,.20f),new Vector2(3.76f,-4.8f),.067f,detail);
            Line(new Vector2(2.71f,1.22f),new Vector2(5.10f,-2.91f),.07f,detail);
            Line(new Vector2(5.10f,-2.91f),new Vector2(5.59f,-4.8f),.07f,detail);
            Line(new Vector2(1.98f,-3.85f),new Vector2(2.71f,-4.55f),.07f,detail);
            Line(new Vector2(2.27f,-4.8f),new Vector2(5.90f,-4.8f),.09f,secondary);
            Line(new Vector2(5.16f,-4.8f),new Vector2(5.16f,-5.22f),.084f,secondary);
            Stroke(Root,true,.118f,Tone(.93f));
            if(sweep<0) return;

            // Tick marks every 1/8 of travel. The command triangle sits outside
            // the engraved scale. A short witness mark tracks the moving tip.
            Stroke(Arc,false,.078f,secondary);
            for(int i=0;i<=Intervals;i+=Intervals/8)
            {
                var u=(Arc[i]-Hinge)/ScaleRadius;
                bool major=i%(Intervals/4)==0;
                Line(Arc[i],Arc[i]-u*(major ? .48f : .25f),major ? .112f : .08f,major ? primary : secondary);
            }
            var dir=Rotate(Tip,target);
            var perp=new Vector2(-dir.y,dir.x);
            var mark=Hinge+dir*ScaleRadius;
            Fill(mark-dir*.16f,mark+dir*.77f+perp*.49f,mark+dir*.77f-perp*.49f,Dark(.87f));
            Fill(mark,mark+dir*.65f+perp*.37f,mark+dir*.65f-perp*.37f,primary);

            var axis=Rotate(Vector2.right,sweep);
            var normal=new Vector2(-axis.y,axis.x);
            Vector2 Pose(Vector2 p)=>Hinge+axis*(p.x-Hinge.x)+normal*(p.y-Hinge.y);
            var actual=axis*Tip.x+normal*Tip.y;
            Line(Hinge+actual*6.51f,Hinge+actual*7.29f,.14f,primary);
            for(int i=0;i<Panel.Length;i++) moving[i]=Pose(Panel[i]);
            for(int i=2;i<moving.Length;i++)
            {
                Fill(moving[0],moving[i-1],moving[i],Dark(.94f));
                Fill(moving[0],moving[i-1],moving[i],Tone(.35f));
            }
            // Slat strip, flaperon, aileron and the clipped tip.
            void Seam(float x,float z,float x2,float z2)=>
                Line(Pose(new Vector2(x,z)),Pose(new Vector2(x2,z2)),.069f,secondary);
            Seam(5.79f,-3.33f,8.81f,-1.50f);
            Seam(5.62f,-3.05f,6.47f,-4.27f);
            Seam(6.15f,-3.83f,9.01f,-1.78f);
            Seam(7.20f,-3.08f,7.47f,-3.45f);
            Seam(8.72f,-1.36f,9.20f,-2.02f);
            Stroke(moving,true,.145f,primary);

            // Two soft edges keep the stationary hub distinct from panel seams.
            void Disc(float radius,Color tint)
            {
                int center=mesh.currentVertCount;
                Vertex(Hinge,tint);
                for(int i=0;i<=24;i++)
                {
                    float a=i*(Mathf.PI/12);
                    var unit=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                    int n=mesh.currentVertCount;
                    Vertex(Hinge+unit*(radius-.04f),tint);
                    Vertex(Hinge+unit*(radius+.04f),new Color(tint.r,tint.g,tint.b,0));
                    if(i==0) continue;
                    mesh.AddTriangle(center,n-2,n);
                    mesh.AddTriangle(n-2,n-1,n);
                    mesh.AddTriangle(n-1,n+1,n);
                }
            }
            Disc(.38f,Dark(1));
            Disc(.19f,primary);
        }
    }
}
