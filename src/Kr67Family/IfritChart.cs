using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace Japensou.NuclearOption.Kr67Family
{
    // Reproject in columns. Only two depth strips and their texels are
    // needed at any time, independent of the size of the installed textures.
    internal static class IfritChart
    {
        const int W=400, H=768, Rows=1250, Columns=1190;
        static readonly double[,] outline = {
            {2.05,4.08,-6.73},{2.70,3.19,-6.91},{3.12,2.59,-7.05},{3.60,1.91,-6.89},
            {4.20,1.06,-6.69},{4.65,.42,-6.54},{4.67,.39,-6.53},{5.24,-.42,-6.34},
            {5.73,-1.12,-6.18},{5.94,-1.41,-6.11},{6.15,-1.71,-6.04},{6.38,-2.04,-6.195},
            {6.82,-2.66,-6.490},{7.08,-3.03,-6.665},{7.56,-3.71,-6.988},{7.98,-4.31,-7.270},{8.20,-4.73,-6.88}
        };
        static double Edge(double x,int side)
        {
            x=2.7+(x-2.7)*5.5/4.8;
            int i=1;
            while(i<16 && outline[i,0]<x) i++;
            double t=Clamp((x-outline[i-1,0])/(outline[i,0]-outline[i-1,0]),0,1);
            return outline[i-1,side]*(1-t)+outline[i,side]*t;
        }
        static double Clamp(double v,double lo,double hi)=>Math.Min(hi,Math.Max(lo,v));
        static ushort Pack(float x)=>(ushort)(Mathf.Clamp01(x)*65535f+.5f);
        struct Face
        {
            public Vector3 a,b,c;
            public Vector2 uv,s,t;
            public double scale;
            public int low,high;
        }
        static Vector3 Project(Vector3 p)=>new Vector3((Math.Abs(p.x)-2f)*220f,(p.z+4.1f)*220f,p.y);
        static List<Face>[] Index(string side)
        {
            var lists=new List<Face>[Columns];
            foreach(string pattern in new[]{"wing1_","wing2_","wingtip_","wingLeadingEdge_#1","wingLeadingEdge_#2",
                "aileron_#_visible","flap_upper_#_visible","flap_lower_#_visible"})
            {
                var key=pattern.Contains("#")?pattern.Replace("#",side):pattern+side;
                var d=IfritSource.Read(key);
                if(d.skinCount==0) throw new InvalidDataException("Missing Ifrit skin on "+key);
                for(int i=d.skinStart;i<d.skinStart+d.skinCount;i+=3)
                {
                    int ia=d.indices[i],ib=d.indices[i+1],ic=d.indices[i+2];
                    var a=Project(d.positions[ia]);var b=Project(d.positions[ib]);var c=Project(d.positions[ic]);
                    var min=Vector3.Min(a,Vector3.Min(b,c)); var max=Vector3.Max(a,Vector3.Max(b,c));
                    b-=a;c-=a;
                    double det=(double)b.x*c.y-(double)c.x*b.y;
                    if(Math.Abs(det)<1e-6)continue;
                    var face=new Face{a=a,b=b,c=c,scale=1/det,uv=d.uv[ia],s=d.uv[ib]-d.uv[ia],t=d.uv[ic]-d.uv[ia],
                        low=Math.Max(0,Mathf.CeilToInt(min.y)),high=Math.Min(Rows-1,Mathf.FloorToInt(max.y))};
                    for(int x=Math.Max(0,Mathf.CeilToInt(min.x));x<=max.x && x<Columns;x++)
                        (lists[x]??=new List<Face>()).Add(face);
                }
            }
            return lists;
        }
        internal static ushort[] Build()
        {
            var dest=new ushort[W*H*8];
            for(int side=0;side<2;side++) Fill(dest,side,Index(side==0?"L":"R"));
            return dest;
        }
        static void Fill(ushort[] dest,int side,List<Face>[] spans)
        {
            var top=new float[Rows];var bottom=new float[Rows];
            var up=new Vector2[Rows];var down=new Vector2[Rows];
            var valid=new int[Rows];
            int Strip(int x,bool measure)
            {
                int count=0;
                for(int y=0;y<Rows;y++){top[y]=float.NegativeInfinity;bottom[y]=float.PositiveInfinity;}
                foreach(var f in spans[x])
                {
                    double dx=x-f.a.x;
                    for(int y=f.low;y<=f.high;y++)
                    {
                        double dy=y-f.a.y;
                        double u=(dx*f.c.y-dy*f.c.x)*f.scale,v=(dy*f.b.x-dx*f.b.y)*f.scale;
                        if(u<0 || v<0 || u+v>1)continue;
                        if(measure){if(top[y]<0){top[y]=0;if(++count>5)return count;}continue;}
                        var z=(float)(f.a.z+u*f.b.z+v*f.c.z);
                        if(z<=top[y] && z>=bottom[y])continue;
                        var uv=new Vector2((float)(f.uv.x+u*f.s.x+v*f.t.x),(float)(f.uv.y+u*f.s.y+v*f.t.y));
                        if(z>top[y]){top[y]=z;up[y]=uv;}
                        if(z<bottom[y]){bottom[y]=z;down[y]=uv;}
                    }
                }
                for(int y=0;y<Rows;y++)if(!float.IsNegativeInfinity(top[y])) valid[count++]=y;
                return count;
            }
            var cols=new List<int>();
            for(int x=0;x<Columns;x++)if(spans[x]!=null && Strip(x,true)>5)cols.Add(x);
            if(cols.Count<2)throw new InvalidDataException("No Ifrit wing projection");
            int last=cols.Count-1;
            const double anchorX=2.03+.64*5.47;
            double anchor=.5*(Edge(anchorX,1)+Edge(anchorX,2));
            int n=Strip(cols[(int)Math.Round(.64*last)],false);
            double reference=.5*(valid[0]+valid[n-1]),scale=5.47*220/(cols[last]-cols[0]);
            for(int i=0;i<W;i++)
            {
                double x=1.25+(Math.Floor((i+.5)*1280/W)+.5)/1280*6.35;
                double u=Clamp((x-2.03)/5.47,0,1);
                n=Strip(cols[(int)Math.Round(u*last)],false);
                double low=valid[0],high=valid[n-1],mid=.5*(low+high),band=.23*(high-low);
                double fore=Edge(x,1),aft=Edge(x,2),span=fore-aft,center=aft+.5*span;
                center+=Clamp((.23-Math.Abs(u-.64))/.09,0,1)*(anchor+(mid-reference)*scale/220-center);
                center=Clamp(center,aft+.27*span,fore-.27*span);
                double half=Math.Min(Math.Min(.40*span,band*scale/220),.9*Math.Min(fore-center,center-aft));
                int near=0;
                for(int j=0;j<H;j++)
                {
                    double y=-7.6+(Math.Floor((j+.5)*1280/H)+.5)/1280*12.2;
                    double row=y<center-half?low+(mid-band-low)*(y-aft)/(center-half-aft):
                        y>center+half?high-(high-mid-band)*(fore-y)/(fore-center-half):mid+band*(y-center)/half;
                    while(near<n-1 && 2*row>=valid[near]+valid[near+1])near++;
                    int idx=2*(i+W*side+2*W*j),other=idx+4*W*H;
                    var a=up[valid[near]];var b=down[valid[near]];
                    dest[idx]=Pack(a.x);dest[idx+1]=Pack(a.y);dest[other]=Pack(b.x);dest[other+1]=Pack(b.y);
                }
            }
        }
    }
}
