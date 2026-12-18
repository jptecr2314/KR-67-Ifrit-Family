// Surface integration and density field adapted from Fs20VaporVolume.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.Rendering;
using UnityEngine;

namespace Japensou.NuclearOption.Kr67Family
{
    internal sealed class Kr67VaporVolume
    {
        private readonly MaterialPropertyBlock properties=new MaterialPropertyBlock();
        private readonly Vector4[] pressureVectors=new Vector4[4];
        private static Texture3D volumeNoise;
        private static readonly int[] BoxTriangles={0,2,1,1,2,3,4,5,6,5,7,6,0,1,4,1,5,4,2,6,3,3,6,7,0,4,2,2,4,6,1,3,5,3,7,5};

        internal static Texture3D VolumeNoise {
            get {
                if(volumeNoise!=null)return volumeNoise;
                const int n=32;var pixels=new byte[n*n*n];
                float Hash(int x,int y,int z,int period){
                    uint h=unchecked((uint)((x%period)*73856093^(y%period)*19349663^(z%period)*83492791));
                    h^=h>>13;h=unchecked(h*1274126177u);return (h&65535u)/65535f;
                }
                float Noise(float x,float y,float z,int period){
                    int ix=(int)x,iy=(int)y,iz=(int)z;float a=x-ix,b=y-iy,c=z-iz;
                    a=a*a*(3-2*a);b=b*b*(3-2*b);c=c*c*(3-2*c);
                    float low=Mathf.Lerp(Mathf.Lerp(Hash(ix,iy,iz,period),Hash(ix+1,iy,iz,period),a),Mathf.Lerp(Hash(ix,iy+1,iz,period),Hash(ix+1,iy+1,iz,period),a),b);
                    float high=Mathf.Lerp(Mathf.Lerp(Hash(ix,iy,iz+1,period),Hash(ix+1,iy,iz+1,period),a),Mathf.Lerp(Hash(ix,iy+1,iz+1,period),Hash(ix+1,iy+1,iz+1,period),a),b);
                    return Mathf.Lerp(low,high,c);
                }
                for(int z=0;z<n;z++)for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                    float u=x/(float)n,v=y/(float)n,w=z/(float)n;
                    float value=.58f*Noise(u*4,v*4,w*4,4)+.28f*Noise(u*8,v*8,w*8,8)+.14f*Noise(u*16,v*16,w*16,16);
                    pixels[(z*n+y)*n+x]=(byte)Mathf.RoundToInt(value*255f);
                }
                volumeNoise=new Texture3D(n,n,n,TextureFormat.R8,false){name="Ifrit spatial mist density",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear};
                volumeNoise.SetPixelData(pixels,0);volumeNoise.Apply(false,true);return volumeNoise;
            }
        }

        private static void BuildVolumeSkin(Shape shape,Vector3[] vertices,int[] indices)
        {
            var bounds=new Bounds(vertices[0],Vector3.zero);foreach(var p in vertices)bounds.Encapsulate(p);
            var low=bounds.min-new Vector3(.24f,.05f,.24f);var high=bounds.max+new Vector3(.24f,1.1f,.24f);
            int width=Mathf.Clamp(Mathf.CeilToInt((high.x-low.x)/.045f),24,128),height=Mathf.Clamp(Mathf.CeilToInt((high.z-low.z)/.045f),24,256);
            float sx=(high.x-low.x)/width,sz=(high.z-low.z)/height;
            var valid=new bool[width*height];var heights=new float[valid.Length];for(int i=0;i<heights.Length;i++)heights[i]=float.NegativeInfinity;
            for(int tri=0;tri<indices.Length;tri+=3){
                var a=vertices[indices[tri]];var b=vertices[indices[tri+1]];var c=vertices[indices[tri+2]];
                float det=(b.z-c.z)*(a.x-c.x)+(c.x-b.x)*(a.z-c.z);if(Mathf.Abs(det)<1e-8f)continue;
                int x0=Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(a.x,Mathf.Min(b.x,c.x))-low.x)/sx),0,width-1),x1=Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(a.x,Mathf.Max(b.x,c.x))-low.x)/sx),0,width-1);
                int z0=Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(a.z,Mathf.Min(b.z,c.z))-low.z)/sz),0,height-1),z1=Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(a.z,Mathf.Max(b.z,c.z))-low.z)/sz),0,height-1);
                for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){
                    float px=low.x+(x+.5f)*sx,pz=low.z+(z+.5f)*sz;
                    float u=((b.z-c.z)*(px-c.x)+(c.x-b.x)*(pz-c.z))/det,v=((c.z-a.z)*(px-c.x)+(a.x-c.x)*(pz-c.z))/det;
                    if(u<-.00001f||v<-.00001f||u+v>1.00001f)continue;
                    int i=z*width+x;float y=u*a.y+v*b.y+(1-u-v)*c.y;
                    if(y>heights[i]){heights[i]=y;valid[i]=true;}
                }
            }
            int[] Nearest(bool inside){
                var nearest=new int[valid.Length];for(int i=0;i<nearest.Length;i++)nearest[i]=valid[i]==inside?i:-1;
                float Distance(int x,int z,int i){float dx=(x-i%width)*sx,dz=(z-i/width)*sz;return dx*dx+dz*dz;}
                void Try(int x,int z,int xx,int zz){
                    if(xx<0||zz<0||xx>=width||zz>=height)return;int i=z*width+x,other=nearest[zz*width+xx];
                    if(other>=0&&(nearest[i]<0||Distance(x,z,other)<Distance(x,z,nearest[i])))nearest[i]=other;
                }
                for(int z=0;z<height;z++)for(int x=0;x<width;x++){Try(x,z,x-1,z);Try(x,z,x,z-1);Try(x,z,x-1,z-1);Try(x,z,x+1,z-1);}
                for(int z=height-1;z>=0;z--)for(int x=width-1;x>=0;x--){Try(x,z,x+1,z);Try(x,z,x,z+1);Try(x,z,x+1,z+1);Try(x,z,x-1,z+1);}
                return nearest;
            }
            // A swept delta has different leading/trailing edges at every span station.
            var front=new int[width];var rear=Enumerable.Repeat(height,width).ToArray();
            for(int z=0;z<height;z++)for(int x=0;x<width;x++)if(valid[z*width+x]){
                front[x]=z;rear[x]=Math.Min(rear[x],z);
            }
            var filled=Nearest(true);var empty=Nearest(false);var pixels=new Color[valid.Length];
            for(int z=0;z<height;z++)for(int x=0;x<width;x++){
                int i=z*width+x,source=filled[i],opposite=valid[i]?empty[i]:filled[i];
                float distance=-10f;if(opposite>=0){float dx=(x-opposite%width)*sx,dz=(z-opposite/width)*sz;distance=Mathf.Sqrt(dx*dx+dz*dz)*(valid[i]?1f:-1f);}
                int column=Math.Max(source,0)%width;
                float chord=Mathf.InverseLerp(front[column],rear[column],z);
                pixels[i]=new Color(source<0?0f:heights[source],0f,chord,distance);
            }
            shape.VolumeSkin=new Texture2D(width,height,TextureFormat.RGBAHalf,false,true){name="Ifrit cached upper skin",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            shape.VolumeSkin.SetPixels(pixels);shape.VolumeSkin.Apply(false,true);
            shape.VolumeMin=low;shape.VolumeMax=high;
        }

        internal static Mesh ReadableCopy(Mesh source)
        {
            if (source.isReadable)
                return UnityEngine.Object.Instantiate(source);
            var copy = new Mesh
            {
                name = source.name + "_readable"
            };
            copy.SetVertexBufferParams(source.vertexCount, source.GetVertexAttributes());
            for (int stream = 0; stream < source.vertexBufferCount; stream++)
            {
                using (var buffer = source.GetVertexBuffer(stream))
                {
                    var data = new byte[buffer.count * buffer.stride];
                    buffer.GetData(data);
                    copy.SetVertexBufferData(data, 0, 0, data.Length, stream);
                }
            }

            using (var buffer = source.GetIndexBuffer())
            {
                copy.SetIndexBufferParams(buffer.count, source.indexFormat);
                if (source.indexFormat == IndexFormat.UInt16)
                {
                    var indices = new ushort[buffer.count];
                    buffer.GetData(indices);
                    copy.SetIndexBufferData(indices, 0, 0, indices.Length);
                }
                else
                {
                    var indices = new uint[buffer.count];
                    buffer.GetData(indices);
                    copy.SetIndexBufferData(indices, 0, 0, indices.Length);
                }
            }

            copy.subMeshCount = source.subMeshCount;
            for (int i = 0; i < source.subMeshCount; i++)
                copy.SetSubMesh(i, source.GetSubMesh(i));
            copy.bounds = source.bounds;
            return copy;
        }
        private sealed class Shape
        {
            internal Texture2D VolumeSkin;
            internal Vector3 VolumeMin, VolumeMax, Tip;
            internal Mesh Box;
        }

        private static Material material;
        private static readonly Dictionary<string, Shape> intact = new Dictionary<string, Shape>();
        private readonly MeshRenderer renderer;
        private readonly Transform root, template;
        private Shape shape;
        private bool personal;

        private static Material Mist()
        {
            if (material) return material;
            const string asset = "Assets/FS20Validation/Fs20SurfaceMist.shader";
            Shader shader = Shader.Find("FS20/Surface Mist");
            if (!shader)
                foreach (var bundle in AssetBundle.GetAllLoadedAssetBundles())
                    if (bundle.Contains(asset)) { shader = bundle.LoadAsset<Shader>(asset); break; }
            if (!shader)
            {
                using (var stream = typeof(Kr67VaporVolume).Assembly.GetManifestResourceStream("Fs20Vapor.bundle"))
                {
                    var bundle = AssetBundle.LoadFromStream(stream);
                    if (!bundle) throw new InvalidOperationException("Missing Ifrit vapor bundle.");
                    try { shader = bundle.LoadAsset<Shader>(asset); }
                    finally { bundle.Unload(false); }
                }
            }
            if (!shader || !shader.isSupported) throw new InvalidOperationException("Unsupported Ifrit vapor shader.");
            material = new Material(shader) { name = "Ifrit surface mist", renderQueue = 3000 };
            material.SetTexture("_NoiseTex", VolumeNoise);
            return material;
        }

        internal Kr67VaporVolume(Transform template, Transform anchor, Transform live, int layer, string side)
        {
            this.template = template;
            var shared = Mist();
            var go = new GameObject("Ifrit mist " + side, typeof(MeshFilter), typeof(MeshRenderer)) { layer = layer };
            root = go.transform;
            root.SetParent(live, false);
            root.localRotation = Quaternion.Inverse(anchor.rotation) * template.rotation;
            root.localPosition = anchor.InverseTransformPoint(template.position);
            renderer = go.GetComponent<MeshRenderer>();
            renderer.enabled = false;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = shared;
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
        }

        // The camera can render between physics interpolation and LateUpdate.
        // Submit the matrices with the actual pose used to draw the bounds.
        private void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!renderer || !renderer.enabled || !root) return;
            properties.SetMatrix("_GridFromWorld", root.worldToLocalMatrix);
            properties.SetMatrix("_NoiseFromWorld", root.worldToLocalMatrix);
            renderer.SetPropertyBlock(properties);
        }

        internal Vector3 Tip => shape.Tip;
        internal Vector3 WorldTip => root.TransformPoint(Tip + new Vector3(0,.02f,-.025f));
        internal void Fit(string key, IEnumerable<MeshFilter> surfaces, bool damaged)
        {
            Release();
            personal = damaged;
            if (damaged || !intact.TryGetValue(key, out shape) || !shape.VolumeSkin || !shape.Box)
            {
                var points = new List<Vector3>();
                var triangles = new List<int>();
                foreach (var filter in surfaces)
                {
                    var original = filter.sharedMesh;
                    var m = original.isReadable ? original : ReadableCopy(original);
                    try
                    {
                        var matrix = template.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                        int offset = points.Count;
                        foreach (int index in m.triangles) triangles.Add(offset + index);
                        foreach (var p in m.vertices) points.Add(matrix.MultiplyPoint3x4(p));
                    }
                    finally { if (m != original) UnityEngine.Object.Destroy(m); }
                }
                if (points.Count == 0) throw new InvalidOperationException("Empty Ifrit wing.");
                shape = new Shape();
                BuildVolumeSkin(shape, points.ToArray(), triangles.ToArray());
                float span = points.Max(p => Mathf.Abs(p.x));
                shape.Tip = points.Where(p => Mathf.Abs(p.x) >= span - .035f).OrderBy(p => p.z).First();
                var positions = new Vector3[8];
                var lo = shape.VolumeMin; var hi = shape.VolumeMax;
                for (int i = 0; i < 8; ++i)
                    positions[i] = new Vector3((i & 1) == 0 ? lo.x : hi.x, (i & 2) == 0 ? lo.y : hi.y, (i & 4) == 0 ? lo.z : hi.z);
                shape.Box = new Mesh { name = "Ifrit mist bounds", vertices = positions, triangles = BoxTriangles };
                if (!personal) intact[key] = shape;
            }
            renderer.GetComponent<MeshFilter>().sharedMesh = shape.Box;
            properties.SetTexture("_SkinMap", shape.VolumeSkin);
            properties.SetVector("_GridMin", shape.VolumeMin);
            properties.SetVector("_GridMax", shape.VolumeMax);
        }

        internal void Hide() { if (renderer) renderer.enabled = false; }
        internal void Draw(float[] profile, Vector3 flow, float visibility, Vector3 transport)
        {
            float peak = 0f;
            for (int i = 0; i < 16; ++i)
            {
                float opacity = profile[i] * visibility;
                pressureVectors[i / 4][i % 4] = opacity;
                peak = Mathf.Max(peak, opacity);
            }
            if (peak < .002f) { Hide(); return; }
            properties.SetVectorArray("_Profiles", pressureVectors);
            properties.SetVector("_Transport", transport);
            properties.SetVector("_Envelope", new Vector4(peak, Mathf.Clamp01(-flow.normalized.y), personal ? 1 : 0, 0));
            properties.SetVector("_Flow", flow.normalized);
            renderer.enabled = true;
        }

        private void Release()
        {
            Hide();
            if (personal && shape != null)
            {
                UnityEngine.Object.Destroy(shape.Box);
                UnityEngine.Object.Destroy(shape.VolumeSkin);
            }
            shape = null;
        }
        internal void Dispose() { RenderPipelineManager.beginCameraRendering -= BeforeCamera; Release(); if (renderer) UnityEngine.Object.Destroy(renderer.gameObject); }
    }
}
