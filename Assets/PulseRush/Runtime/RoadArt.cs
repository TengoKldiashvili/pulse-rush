using System.Collections.Generic;
using UnityEngine;

namespace PulseRush
{
    public static class RoadArt
    {
        static Material material;
        public static float Travel { get; private set; }
        public static Sector Theme {get;private set;}
        public static void SetSector(Sector sector)=>Theme=sector;
        public static readonly Color Asphalt = new Color32(55, 61, 67, 255);
        public static readonly Color Concrete = new Color32(118, 129, 134, 255);
        public static readonly Color Steel = new Color32(69, 89, 105, 255);
        public static readonly Color Shadow = new Color32(19, 25, 31, 255);
        public static Material Material
        {
            get
            {
                if (!material)
                {
                    material = new Material(Resources.Load<Shader>("RoadSurface")) { name = "Asphalt / concrete / machined metal" };
                    var texture = Resources.Load<Texture2D>("Road/Asphalt");
                    if (texture) { texture.wrapMode = TextureWrapMode.Repeat; texture.filterMode = FilterMode.Trilinear; material.mainTexture = texture; }
                }
                return material;
            }
        }
        public static void SetTravel(double distance)
        { Travel = (float)(distance / RunProgress.MetersPerUnit); Shader.SetGlobalFloat("_RoadTravel", Travel); }
    }

    public sealed class RoadMeshOwner : MonoBehaviour
    {
        public RoadMesh Mesh;
        void OnDestroy()=>Mesh?.Dispose();
    }

    // Baked vertex lighting on real bevelled meshes. No real-time lights or shadow maps on mobile.
    public sealed class RoadMesh
    {
        readonly List<Vector3> vertices = new List<Vector3>(8192), normals = new List<Vector3>(8192);
        readonly List<Color32> colors = new List<Color32>(8192);
        readonly List<Vector2> uv = new List<Vector2>(8192);
        readonly List<int> indices = new List<int>(12288);
        public Mesh Mesh { get; }
        public RoadMesh(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(parent, false);
            Mesh = new Mesh { name = name }; Mesh.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh = Mesh;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = RoadArt.Material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        }
        public void Clear() { vertices.Clear(); normals.Clear(); colors.Clear(); uv.Clear(); indices.Clear(); }
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, float grain = .25f)
        {
            int i = vertices.Count; var n = Vector3.Cross(b - a, c - a).normalized;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            for (int j = 0; j < 4; j++) { normals.Add(n); colors.Add(color); uv.Add(new Vector2(grain, 0)); }
            indices.Add(i); indices.Add(i+1); indices.Add(i+2); indices.Add(i+2); indices.Add(i+3); indices.Add(i);
        }
        public void Flat(float x0, float x1, float low0, float high0, float low1, float high1, float z, Color c, float grain = .25f) =>
            Quad(new Vector3(x0, low0, z), new Vector3(x0, high0, z), new Vector3(x1, high1, z), new Vector3(x1, low1, z), c, grain);
        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            int i = vertices.Count; var n = Vector3.Cross(b-a,c-a).normalized; if(n.z>0)n=-n;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            for (int j=0;j<3;j++) { normals.Add(n); colors.Add(color); uv.Add(Vector2.zero); indices.Add(i+j); }
        }
        public void Profile(float x0, float x1, float low0, float high0, float low1, float high1, float height, Color c)
        {
            if (Mathf.Max(high0-low0,high1-low1) < .008f) return;
            float b0 = Mathf.Min(.10f, (high0-low0)*.24f), b1 = Mathf.Min(.10f,(high1-low1)*.24f);
            Flat(x0+.04f,x1+.04f,low0-.09f,high0-.09f,low1-.09f,high1-.09f,-.012f,RoadArt.Shadow,.45f);
            Quad(new Vector3(x0,low0,-.02f),new Vector3(x0,low0+b0,-height),new Vector3(x1,low1+b1,-height),new Vector3(x1,low1,-.02f),c*.64f);
            Quad(new Vector3(x0,high0-b0,-height),new Vector3(x0,high0,-.02f),new Vector3(x1,high1,-.02f),new Vector3(x1,high1-b1,-height),c*.76f);
            Flat(x0,x1,low0+b0,high0-b0,low1+b1,high1-b1,-height,c,.65f);
        }
        public void Box(float x, float y, float length, float width, float height, Color c)
        {
            Profile(x-length*.5f,x+length*.5f,y-width*.5f,y+width*.5f,y-width*.5f,y+width*.5f,height,c);
            Quad(new Vector3(x-length*.5f,y-width*.5f,-.02f),new Vector3(x-length*.5f,y+width*.5f,-.02f),
                new Vector3(x-length*.5f,y+width*.5f,-height),new Vector3(x-length*.5f,y-width*.5f,-height),c*.5f);
            Quad(new Vector3(x+length*.5f,y-width*.5f,-height),new Vector3(x+length*.5f,y+width*.5f,-height),
                new Vector3(x+length*.5f,y+width*.5f,-.02f),new Vector3(x+length*.5f,y-width*.5f,-.02f),c*.65f);
        }
        public void Pad(float x, float y, bool risk, bool charged, float scale = 1)
        {
            Box(x,y,.58f*scale,1.26f*scale,.045f,RoadArt.Steel);
            Flat(x-.20f*scale,x+.20f*scale,y-.48f*scale,y+.48f*scale,y-.48f*scale,y+.48f*scale,-.055f,
                Color.Lerp(RoadArt.Asphalt,PulseArt.Cyan,charged ? .65f : .28f),0);
            for (int side=-1;side<=1;side+=2)
                Box(x,y+side*.54f*scale,.30f*scale,.065f*scale,.075f,charged?PulseArt.Cyan:PulseArt.Hot*.65f);
            Triangle(new Vector3(x+.12f,y,-.082f),new Vector3(x-.10f,y-.12f,-.082f),new Vector3(x-.10f,y+.12f,-.082f),risk?PulseArt.Cyan:PulseArt.Hot*.8f);
            if(risk)Triangle(new Vector3(x-.04f,y,-.083f),new Vector3(x-.20f,y-.10f,-.083f),new Vector3(x-.20f,y+.10f,-.083f),PulseArt.Cyan);
        }
        public void Cylinder(float x,float y,float radius,float height,Color c)
        {
            for(int i=0;i<12;i++)
            {
                float a=i*Mathf.PI/6,b=(i+1)*Mathf.PI/6;
                var p=new Vector3(x+Mathf.Cos(a)*radius,y+Mathf.Sin(a)*radius,-height);
                var q=new Vector3(x+Mathf.Cos(b)*radius,y+Mathf.Sin(b)*radius,-height);
                Triangle(new Vector3(x,y,-height),p,q,c);
                Quad(p,q,new Vector3(q.x,q.y,-.02f),new Vector3(p.x,p.y,-.02f),c*.65f);
            }
        }
        public void Apply()
        {
            Mesh.Clear(false); Mesh.SetVertices(vertices); Mesh.SetNormals(normals); Mesh.SetColors(colors); Mesh.SetUVs(0,uv); Mesh.SetTriangles(indices,0); Mesh.RecalculateBounds();
        }
        public void Dispose() { if (Application.isPlaying) Object.Destroy(Mesh); else Object.DestroyImmediate(Mesh); }
    }
}
