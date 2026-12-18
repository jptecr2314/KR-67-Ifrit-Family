using System;
using System.Collections.Generic;
using UnityEngine;

namespace Japensou.NuclearOption.Kr67Family
{
    // All dimensions in the KB01 airframe. Both views share one closed sweep,
    // with a narrow outer band and a deeper bevel on the cabin side.
    internal sealed class Kr67TandemTrim
    {
        internal readonly List<Vector3> Points = new List<Vector3>();
        internal readonly List<Vector3> Normals = new List<Vector3>();
        internal readonly List<Vector2> UV = new List<Vector2>();
        internal readonly List<int> Shell = new List<int>(), Seal = new List<int>();

        private void Sweep(List<Vector3[]> stations, int sealStart, int sealEnd)
        {
            int width = stations[0].Length;
            // Share the longitudinal shading of each strip, retaining crisp bevels.
            for (int j = 0; j < width; j++)
            {
                int next = (j + 1) % width;
                var triangles = j >= sealStart && j < sealEnd ? Seal : Shell;
                float length = 0;
                for (int i = 0; i < stations.Count; i++)
                {
                    var a = stations[i][j];
                    var b = stations[i][next];
                    var prev = stations[Math.Max(0, i - 1)];
                    var after = stations[Math.Min(stations.Count - 1, i + 1)];
                    var n = Vector3.Cross(b - a, (after[j] - prev[j]) + (after[next] - prev[next])).normalized;
                    int k = Points.Count;
                    if (i > 0)
                    {
                        length += (a - prev[j]).magnitude;
                        triangles.AddRange(new[] { k-2,k-1,k+1, k-2,k+1,k });
                    }
                    Points.Add(a); Points.Add(b);
                    Normals.Add(n); Normals.Add(n);
                    UV.Add(new Vector2(0,length)); UV.Add(new Vector2(1,length));
                }
            }
            foreach (bool start in new[] {true,false})
            {
                var ring = stations[start ? 0 : stations.Count - 1];
                var mid = Vector3.zero;
                foreach (var p in ring) mid += p / width;
                for (int j = 0; j < width; j++)
                {
                    var a = ring[j];
                    var b = ring[(j + 1) % width];
                    if (start) (a,b) = (b,a);
                    int k = Points.Count;
                    var n = Vector3.Cross(a-mid,b-mid).normalized;
                    Points.Add(mid); Points.Add(a); Points.Add(b);
                    Normals.Add(n); Normals.Add(n); Normals.Add(n);
                    UV.Add(Vector2.zero); UV.Add(Vector2.right); UV.Add(Vector2.up);
                    Shell.AddRange(new[] { k,k+1,k+2 });
                }
            }
        }

        internal void Bow()
        {
            // Paired points on the inner and outer panes at z=5.670.
            // The last row is a tapered foot, seated in the sill reveal.
            var section = new (float x,float y,float outerX,float outerY)[] {
                (0,1.4579f,0,1.4779f),(.0732f,1.4502f,.0776f,1.4697f),
                (.1434f,1.4288f,.1517f,1.4472f),(.2069f,1.3968f,.2185f,1.4136f),
                (.2598f,1.3567f,.2745f,1.3714f),(.2997f,1.3101f,.3171f,1.3221f),
                (.3294f,1.2564f,.3486f,1.2655f),(.3521f,1.1942f,.3722f,1.2010f),
                (.3707f,1.1230f,.3913f,1.1285f),(.3878f,1.0440f,.4085f,1.0487f),
                (.4033f,.9623f,.4241f,.9665f),(.4181f,.8765f,.4389f,.8807f),
                (.4243f,.8442f,.4451f,.8484f),(.4265f,.826f,.4375f,.828f)
            };
            var path = new List<Vector3[]>();
            for (int i = 1-section.Length; i < section.Length; i++)
            {
                int index = Math.Abs(i);
                var s = section[index];
                float sign = i < 0 ? -1 : 1;
                var inside = new Vector3(sign*s.x,s.y,5.670f);
                var outside = new Vector3(sign*s.outerX,s.outerY,5.670f);
                var normal = (outside-inside).normalized;
                // The glass falls forwards and gets slightly wider at the sill.
                var tangent = new Vector3(sign*(index < 8 ? .002f : -.006f),
                    index >= 12 ? -.15f : -.080f,1);
                var a = outside + normal * (index >= 12 ? -.001f : .0025f);
                var b = inside - normal * (index >= 12 ? .007f : .013f);
                path.Add(new[] {
                    a - tangent*.019f, a + tangent*.019f,
                    a + tangent*.025f - normal*.004f,
                    inside + tangent*.027f, b + tangent*.021f,
                    b - tangent*.021f, inside - tangent*.027f,
                    a - tangent*.025f - normal*.004f
                });
            }
            var rounded = new List<Vector3[]>();
            for (int i = 0; i < path.Count; i++)
            {
                rounded.Add(path[i]);
                if (i < 2 || i >= path.Count - 3) continue;
                var mid = new Vector3[path[i].Length];
                for (int j = 0; j < mid.Length; j++)
                    mid[j] = (9f*(path[i][j]+path[i+1][j])-path[i-1][j]-path[i+2][j])/16f;
                rounded.Add(mid);
            }
            Sweep(rounded,3,6);
        }

        private void FrontSeal()
        {
            // The replacement sills also replace the donor's forward lining.
            // Follow the leading ring of canopy_R_int up to the fixed windscreen.
            var rim = new (float x,float y,float z)[] {
                (0,1.28405f,6.85836f),(.04674f,1.28121f,6.85733f),
                (.09268f,1.27259f,6.85478f),(.13687f,1.25840f,6.85076f),
                (.17897f,1.23887f,6.84487f),(.21833f,1.21409f,6.83729f),
                (.25369f,1.18489f,6.82805f),(.28429f,1.15206f,6.81752f),
                (.31011f,1.11576f,6.80598f),(.32927f,1.07629f,6.79327f),
                (.34632f,1.02467f,6.77680f),(.35731f,.98208f,6.76326f),
                (.37132f,.91712f,6.74292f),(.38401f,.85829f,6.72467f),
                (.39673f,.79931f,6.70657f),(.42233f,.67888f,6.66680f)
            };
            var path = new List<Vector3[]>();
            for (int i = 1-rim.Length; i < rim.Length; i++)
            {
                int k = Math.Abs(i);
                var s = rim[k];
                var lo = rim[Math.Max(0,k-1)];
                var hi = rim[Math.Min(rim.Length-1,k+1)];
                var p = new Vector3(Math.Sign(i)*s.x,s.y,s.z);
                var n = new Vector3(Math.Sign(i)*(lo.y-hi.y),hi.x-lo.x,0).normalized;
                var t = new Vector3(0,-.33f*n.y,1);
                path.Add(new[] {
                    p+n*.009f-t*.002f, p+n*.009f+t*.054f,
                    p+t*.058f, p-n*.008f+t*.053f,
                    p-n*.008f+t*.004f, p-n*.004f-t*.003f,
                    p-t*.004f
                });
            }
            Sweep(path,3,6);
        }

        internal void Sills()
        {
            FrontSeal();
            // Inner pane edge and base of the lining. Keep the old rubber
            // extrusion out of the painted exterior, including at the bow.
            var edge = new (float x,float y,float z,float footX,float footY)[] {
                (.3740f,1.1788f,4.2954f,.428f,.996f),(.3918f,1.1126f,4.3324f,.433f,.985f),
                (.3990f,1.0838f,4.3494f,.435f,.979f),(.3999f,1.0805f,4.3599f,.436f,.974f),
                (.4063f,1.0485f,4.4900f,.449f,.891f),(.4079f,1.0402f,4.5235f,.450f,.884f),
                (.4116f,1.0140f,4.6500f,.451f,.859f),(.4144f,.9945f,4.7439f,.452f,.844f),
                (.4184f,.9541f,4.9700f,.453f,.814f),(.4193f,.9444f,5.0242f,.453f,.806f),
                (.4209f,.9194f,5.1800f,.453f,.782f),(.4228f,.8902f,5.3620f,.453f,.745f),
                (.4234f,.8726f,5.4800f,.452f,.723f),(.4240f,.8547f,5.6000f,.451f,.702f),
                (.4244f,.8427f,5.6800f,.450f,.682f),(.4246f,.8348f,5.7333f,.450f,.681f),
                (.4254f,.7815f,6.1011f,.445f,.673f),
                (.4243f,.7401f,6.3678f,.440f,.635f),(.4236f,.7211f,6.4761f,.438f,.618f),
                (.4223f,.6924f,6.6141f,.434f,.603f),(.4223f,.6789f,6.6668f,.431f,.596f)
            };
            foreach (int side in new[]{-1,1})
            {
                var path = new List<Vector3[]>();
                foreach (var s in edge)
                {
                    Vector3 P(float x,float y) => new Vector3(x*side,y,s.z);
                    path.Add(new[] {
                        P(s.x+.017f,s.y+.002f), P(s.x-.002f,s.y+.003f),
                        P(s.x-.008f,s.y-.003f), P(s.x-.008f,s.y-.014f),
                        P(s.footX-.014f,s.footY+.006f), P(s.footX-.010f,s.footY-.004f),
                        P(s.footX+.008f,s.footY-.004f), P(s.footX+.010f,s.footY+.008f)
                    });
                }
                if (side<0) path.Reverse();
                Sweep(path,0,3);
            }
            // Turn the lining up around the aft glass, staying on the moving lid.
            var rear = new (float x,float y,float z)[] {
                (0,1.4983f,4.1345f),(.0502f,1.4959f,4.1357f),(.0991f,1.488f,4.1397f),
                (.1466f,1.4735f,4.1469f),(.1917f,1.4511f,4.1578f),(.2335f,1.4199f,4.1727f),
                (.2716f,1.3807f,4.1917f),(.3052f,1.3351f,4.2137f),(.3327f,1.2869f,4.2383f),
                (.3548f,1.2364f,4.2645f),(.374f,1.1788f,4.2954f),(.392f,1.10f,4.31f),
                (.422f,1.003f,4.321f)
            };
            var rim = new List<Vector3[]>();
            for (int i = 1-rear.Length; i < rear.Length; i++)
            {
                var r = rear[Math.Abs(i)];
                var lip = new Vector3(Math.Sign(i)*r.x,r.y,r.z);
                var normal = new Vector3(lip.x,lip.y-.96f,0).normalized;
                Vector3 P(float d,float z) => lip + normal*d + Vector3.forward*z;
                float depth = Mathf.Lerp(.108f,.048f,Mathf.Clamp01((Math.Abs(lip.x)-.22f)/.20f));
                rim.Add(new[] { P(-.014f,-.068f),P(.009f,-.033f),P(.009f,.001f),
                    P(-.005f,.001f),P(-depth+.010f,-.010f),P(-depth,-.024f),
                    P(-depth,-.036f) });
            }
            Sweep(rim,2,4);
        }

        internal void HeadrestReturn()
        {
            // Continue the fixed aft pressure wall up behind the rear seat.
            // The rolled shoulder stays with the aircraft when the lid leaves.
            var profile = new (float x,float height,float back,float ledge)[] {
                (0,1.415f,3.854f,1.255f),(.080f,1.407f,3.854f,1.255f),
                (.151f,1.382f,3.854f,1.255f),(.222f,1.334f,3.854f,1.249f),
                (.279f,1.262f,3.891f,1.201f),(.326f,1.171f,3.935f,1.126f),
                (.365f,1.080f,4.030f,1.056f),(.392f,1.007f,4.110f,.994f)
            };
            var sections = new List<Vector3[]>();
            for (int i = 1-profile.Length; i < profile.Length; i++)
            {
                var p = profile[Math.Abs(i)];
                Vector3 P(float y,float z) => new Vector3(Math.Sign(i)*p.x,y,z-(y-.97f)*.34f);
                float x = Math.Sign(i)*p.x;
                float baseY = .992f - Math.Max(0f,p.x-.341f);
                sections.Add(new[] { new Vector3(x,p.ledge,p.back),P(p.height-.012f,4.138f),
                    P(p.height,4.151f),P(p.height,4.180f),P(p.height-.013f,4.193f),
                    P(baseY,4.193f),P(baseY,4.138f),new Vector3(x,p.ledge-.025f,p.back) });
            }
            Sweep(sections,1,4);
        }

        // Only the native distant pilot tub has the obsolete high rear shoulders.
        // Fade them down to the new window line, leaving the forward hood alone.
        internal static Vector3 PilotTub(Vector3 p)
        {
            float t = Mathf.Clamp01((6.56f-p.z)/.46f);
            float lip = .794f - .150f*(p.z-5.82f);
            if (t > 0 && p.y > lip-.115f)
                p.y -= t * .72f * (p.y-lip+.115f);
            // Tuck the upper outboard corners behind the fixed side consoles.
            float corner = Mathf.Clamp01((p.y-.56f)/.10f) * Mathf.Clamp01((6.85f-p.z)/.16f);
            p.x -= Math.Sign(p.x) * Math.Max(0f,Math.Abs(p.x)-.382f) * corner * .44f;
            return p;
        }
    }
}
