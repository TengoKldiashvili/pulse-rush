using System.Collections.Generic;
using UnityEngine;

namespace PulseRush
{
    // Smooth editable geometry. Light is fixed; moving the control never moves the camera or scenery.
    public sealed class MachineMesh
    {
        readonly List<Vector3> vertices=new List<Vector3>(),normals=new List<Vector3>();
        readonly List<Color> colors=new List<Color>();
        readonly List<Vector2> uv=new List<Vector2>();
        readonly List<int> triangles=new List<int>();
        public readonly Transform Transform;
        readonly Mesh mesh;
        public MachineMesh(Transform parent,string name,Material material)
        {
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer),typeof(MachineMeshOwner));
            Transform=go.transform;Transform.SetParent(parent,false);
            mesh=new Mesh{name=name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            go.GetComponent<MachineMeshOwner>().owned=mesh;go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
        }
        void Vertex(Vector3 point,Vector3 normal,Color color,float emission)
        {vertices.Add(point);normals.Add(normal);colors.Add(color);uv.Add(new Vector2(.5f,emission));}
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 na,Vector3 nb,Vector3 nc,Vector3 nd,Color color,float emission=0)
        {
            int i=vertices.Count;Vertex(a,na,color,emission);Vertex(b,nb,color,emission);Vertex(c,nc,color,emission);Vertex(d,nd,color,emission);
            triangles.Add(i);triangles.Add(i+1);triangles.Add(i+2);triangles.Add(i);triangles.Add(i+2);triangles.Add(i+3);
        }
        public void Ellipsoid(Vector3 center,Vector3 size,Color color,float emission=0)
        {
            const int rings=16,slices=40;
            for(int i=0;i<rings;i++)for(int j=0;j<slices;j++)
            {
                var a=Sphere(i,j,rings,slices);var b=Sphere(i+1,j,rings,slices);var c=Sphere(i+1,j+1,rings,slices);var d=Sphere(i,j+1,rings,slices);
                Quad(center+Vector3.Scale(a,size),center+Vector3.Scale(b,size),center+Vector3.Scale(c,size),center+Vector3.Scale(d,size),
                    Normal(a,size),Normal(b,size),Normal(c,size),Normal(d,size),color,emission);
            }
        }
        static Vector3 Sphere(int i,int j,int rings,int slices)
        {float a=-Mathf.PI*.5f+Mathf.PI*i/rings,b=2*Mathf.PI*j/slices;return new Vector3(Mathf.Cos(a)*Mathf.Cos(b),Mathf.Sin(a),Mathf.Cos(a)*Mathf.Sin(b));}
        static Vector3 Normal(Vector3 n,Vector3 scale)=>new Vector3(n.x/scale.x,n.y/scale.y,n.z/scale.z).normalized;
        public void Petal(float length,float width,float depth,Color color)
        {
            const int along=22,across=12;
            for(int i=0;i<along;i++)for(int j=0;j<across;j++)
            {
                float t0=i/(float)along,t1=(i+1)/(float)along,u0=j/(float)across*2-1,u1=(j+1)/(float)across*2-1;
                Color shade=Color.Lerp(color*.45f,color,Mathf.Sin(Mathf.PI*(t0+t1)*.5f)*.75f+.25f);
                Quad(Leaf(t0,u0,length,width,depth),Leaf(t1,u0,length,width,depth),Leaf(t1,u1,length,width,depth),Leaf(t0,u1,length,width,depth),
                    LeafNormal(t0,u0,length,width,depth),LeafNormal(t1,u0,length,width,depth),LeafNormal(t1,u1,length,width,depth),LeafNormal(t0,u1,length,width,depth),shade);
            }
        }
        static Vector3 Leaf(float t,float u,float length,float width,float depth)
        {float shape=Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*Mathf.PI)),.72f);return new Vector3(u*width*.5f*shape,(t-.5f)*length,-depth*shape*Mathf.Sqrt(Mathf.Max(0,1-u*u)));}
        static Vector3 LeafNormal(float t,float u,float length,float width,float depth)
        {
            var dx=Leaf(t,Mathf.Min(1,u+.01f),length,width,depth)-Leaf(t,Mathf.Max(-1,u-.01f),length,width,depth);
            var dy=Leaf(Mathf.Min(1,t+.005f),u,length,width,depth)-Leaf(Mathf.Max(0,t-.005f),u,length,width,depth);
            var n=Vector3.Cross(dy,dx).normalized;return n.sqrMagnitude>.01f?n:Vector3.back;
        }
        public void Tube(Vector2[] points,float radius,float z,Color color)
        {
            const int sides=12;
            for(int i=0;i<points.Length-1;i++)for(int j=0;j<sides;j++)
            {
                var tangent=(points[Mathf.Min(i+1,points.Length-1)]-points[Mathf.Max(0,i-1)]).normalized;
                var next=(points[Mathf.Min(i+2,points.Length-1)]-points[i]).normalized;
                var sa=new Vector3(-tangent.y,tangent.x,0);var sb=new Vector3(-next.y,next.x,0);
                float a=j*2*Mathf.PI/sides,b=(j+1)*2*Mathf.PI/sides;
                var na=sa*Mathf.Cos(a)+Vector3.forward*Mathf.Sin(a);var nb=sb*Mathf.Cos(a)+Vector3.forward*Mathf.Sin(a);
                var nc=sb*Mathf.Cos(b)+Vector3.forward*Mathf.Sin(b);var nd=sa*Mathf.Cos(b)+Vector3.forward*Mathf.Sin(b);
                var p=new Vector3(points[i].x,points[i].y,z);var q=new Vector3(points[i+1].x,points[i+1].y,z);
                float r=radius*(.8f+.2f*Mathf.Sin(i*Mathf.PI/(points.Length-1)));
                Quad(p+na*r,q+nb*r,q+nc*r,p+nd*r,na,nb,nc,nd,color);
            }
        }
        public void Glow(Vector2 center,float radius,Color color)
        {
            const int rings=10,slices=48;
            for(int i=0;i<rings;i++)for(int j=0;j<slices;j++)
            {
                int k=vertices.Count;float r0=radius*i/rings,r1=radius*(i+1)/rings,a=j*2*Mathf.PI/slices,b=(j+1)*2*Mathf.PI/slices;
                var inner=color;inner.a*=Mathf.Pow(1-i/(float)rings,2);var outer=color;outer.a*=Mathf.Pow(1-(i+1)/(float)rings,2);
                Vertex(new Vector3(center.x+Mathf.Cos(a)*r0,center.y+Mathf.Sin(a)*r0,.12f),Vector3.back,inner,1);
                Vertex(new Vector3(center.x+Mathf.Cos(a)*r1,center.y+Mathf.Sin(a)*r1,.12f),Vector3.back,outer,1);
                Vertex(new Vector3(center.x+Mathf.Cos(b)*r1,center.y+Mathf.Sin(b)*r1,.12f),Vector3.back,outer,1);
                Vertex(new Vector3(center.x+Mathf.Cos(b)*r0,center.y+Mathf.Sin(b)*r0,.12f),Vector3.back,inner,1);
                triangles.Add(k);triangles.Add(k+1);triangles.Add(k+2);triangles.Add(k);triangles.Add(k+2);triangles.Add(k+3);
            }
        }
        public void Apply(){mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetColors(colors);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();}
    }
    public sealed class MachineMeshOwner:MonoBehaviour
    {public Mesh owned;void OnDestroy(){if(owned)Destroy(owned);}}

    public sealed class MachineVisual:MonoBehaviour
    {
        public static readonly Color Ink=new Color32(7,18,28,255),Blue=new Color32(107,224,221,255),Hot=new Color32(222,247,242,255),Red=new Color32(255,108,139,255);
        static readonly Color Deep=new Color32(17,51,65,255),Dusk=new Color32(47,84,99,255);
        Material material,glowMaterial;
        Transform garden,orbsRoot,handle,handleGlow,flower,templateRoot;
        readonly Dictionary<int,Mesh> lightMeshes=new Dictionary<int,Mesh>();
        readonly GameObject[] upcomingMarks=new GameObject[3],deliveryHalos=new GameObject[3];
        readonly Renderer[] haloRenderers=new Renderer[3];
        MaterialPropertyBlock haloBlock;
        int activePackets;
        readonly Transform[,] leaves=new Transform[3,2];
        readonly GameObject[] openLights=new GameObject[3],warnings=new GameObject[3],petals=new GameObject[12];
        readonly Transform[] dormantPetals=new Transform[12];
        readonly List<Transform> packets=new List<Transform>();
        readonly List<int> packetBeat=new List<int>(),packetPort=new List<int>();
        GameObject liveFlow;
        int assembly=-1,currentFinish;float finishTime;
        Color accent=Blue;
        public void Setup(int finish=0)
        {
            material=new Material(Resources.Load<Shader>("MachineSurface")){name="Afterlight / smooth organic surfaces"};
            haloBlock=new MaterialPropertyBlock();
            templateRoot=new GameObject("Shared light geometry").transform;templateRoot.SetParent(transform,false);templateRoot.gameObject.SetActive(false);
            glowMaterial=new Material(Resources.Load<Shader>("BloomGlow")){name="Afterlight / soft local light"};currentFinish=finish;
        }
        MachineMesh Mesh(Transform parent,string name)=>new MachineMesh(parent,name,material);
        MachineMesh Light(Transform parent,string name)=>new MachineMesh(parent,name,glowMaterial);
        static Color Alpha(Color color,float alpha){color.a=alpha;return color;}
        static Vector2[] Curve(int port)
        {var points=new Vector2[73];for(int i=0;i<points.Length;i++)points[i]=Path(port,i/(float)(points.Length-1));return points;}
        public static Vector2 Path(int port,float t)
        {
            float x=(port-1)*1.65f;
            if(t<=.48f)return new Vector2(x,Mathf.Lerp(-1.85f,.5f,t/.48f));
            float s=(t-.48f)/.52f;var a=new Vector2(x,.5f);var b=new Vector2(x+(port-1)*.65f,1.85f);
            var c=new Vector2((port-1)*.82f,2.15f);var d=new Vector2(0,2.15f);
            return (1-s)*(1-s)*(1-s)*a+3*s*(1-s)*(1-s)*b+3*s*s*(1-s)*c+s*s*s*d;
        }
        public static Color LookColor(int finish)
        {return finish==1?new Color32(175,164,245,255):finish==2?new Color32(245,177,145,255):finish==3?new Color32(199,229,246,255):finish==4?new Color32(244,160,201,255):Blue;}
        public void Build(int finish)
        {
            currentFinish=finish;accent=LookColor(finish);
            if(garden)Destroy(garden.gameObject);garden=new GameObject("Afterlight / floating garden").transform;garden.SetParent(transform,false);
            int biome=Mathf.Max(0,assembly)/4;
            var atmosphere=Light(garden,"Quiet depth and light");
            atmosphere.Glow(new Vector2(-.55f,1.45f),3.7f,Alpha((biome==1?new Color(.22f,.16f,.39f):biome==2?new Color(.25f,.20f,.30f):new Color(.09f,.36f,.47f)),.30f));
            atmosphere.Glow(new Vector2(1.7f,-1.0f),2.8f,Alpha(new Color(.13f,.24f,.42f),.17f));
            // These lights are stationary, with no flashes, drift or parallax.
            for(int i=0;i<22;i++)
            {float x=Mathf.Sin(i*2.39996f)*(2.35f+.28f*Mathf.Cos(i));float y=-3.0f+(i*1.37f%6.4f);atmosphere.Glow(new Vector2(x,y),.045f+(i%3)*.025f,Alpha(Hot,.08f+(i%4)*.025f));}
            atmosphere.Apply();
            var branches=Mesh(garden,"Three living branches");
            var veins=Mesh(garden,"Light carried inside the branches");
            for(int p=0;p<3;p++)
            {
                var points=Curve(p);branches.Tube(points,.095f,.02f,Deep);
                veins.Tube(points,.022f,-.078f,Color.Lerp(Deep,accent,.42f));
                float x=(p-1)*1.65f;
                branches.Ellipsoid(new Vector3(x,-1.9f,.04f),new Vector3(.40f,.22f,.13f),Deep);
                branches.Ellipsoid(new Vector3(x,-1.86f,-.07f),new Vector3(.27f,.11f,.07f),Dusk);
                veins.Ellipsoid(new Vector3(x,-1.86f,-.15f),new Vector3(.17f,.038f,.025f),accent,.5f);
                if(assembly>=2)
                {
                    var chamber=Mesh(garden,"Holding pool "+p);chamber.Ellipsoid(new Vector3(x,-1.14f,.03f),new Vector3(.28f,.31f,.11f),Deep);
                    chamber.Ellipsoid(new Vector3(x,-1.14f,-.08f),new Vector3(.19f,.24f,.08f),Color.Lerp(Deep,accent,.13f));chamber.Apply();
                }
                var halo=Light(garden,"Open path halo "+p);halo.Glow(new Vector2(x,-.28f),.69f,Alpha(accent,.20f));halo.Apply();openLights[p]=halo.Transform.gameObject;
                var warn=Light(garden,"Lost light / "+p);warn.Glow(new Vector2(x,-.28f),.65f,Alpha(Red,.42f));warn.Apply();warnings[p]=warn.Transform.gameObject;warnings[p].SetActive(false);
                var marker=Mesh(garden,"Incoming path "+p);
                marker.Ellipsoid(new Vector3(x,.53f,-.12f),new Vector3(.045f,.12f,.025f),Hot,.5f);marker.Apply();upcomingMarks[p]=marker.Transform.gameObject;
                var delivered=Light(garden,"Delivered light / "+p);delivered.Glow(new Vector2(x,-.28f),.84f,Alpha(Hot,.20f));delivered.Apply();deliveryHalos[p]=delivered.Transform.gameObject;haloRenderers[p]=delivered.Transform.GetComponent<Renderer>();deliveryHalos[p].SetActive(false);
                for(int side=0;side<2;side++)
                {
                    var leaf=Mesh(garden,"Opening petal "+p+" / "+side);leaf.Petal(.96f,.38f,.16f,Color.Lerp(Dusk,accent,.43f));leaf.Apply();leaves[p,side]=leaf.Transform;
                }
            }
            branches.Apply();veins.Apply();
            var restored=Mesh(garden,"Restored light flowing through the garden");for(int p=0;p<3;p++)restored.Tube(Curve(p),.041f,-.1f,accent);restored.Apply();liveFlow=restored.Transform.gameObject;liveFlow.SetActive(false);
            flower=new GameObject("Bloom of twelve lights").transform;flower.SetParent(garden,false);flower.localPosition=new Vector3(0,2.15f,0);
            var corona=Light(flower,"Core aura");corona.Glow(Vector2.zero,1.8f,Alpha(accent,.29f));corona.Apply();
            var seed=Mesh(flower,"Living heart");
            seed.Ellipsoid(new Vector3(0,0,-.12f),new Vector3(.55f,.55f,.28f),Deep);
            seed.Ellipsoid(new Vector3(0,0,-.30f),new Vector3(.31f,.31f,.18f),accent);
            seed.Ellipsoid(new Vector3(-.055f,.065f,-.45f),new Vector3(.10f,.13f,.025f),Hot,.75f);seed.Apply();
            float petalLength=biome==1?.72f:biome==2?.92f:.83f,petalWidth=biome==1?.43f:biome==2?.25f:.32f;
            for(int i=0;i<12;i++)
            {
                float angle=i*30*Mathf.Deg2Rad;
                var petal=Mesh(flower,"Dormant bloom "+i);petal.Petal(petalLength,petalWidth,.12f,Color.Lerp(Deep,Dusk,.60f));petal.Apply();
                petal.Transform.localPosition=new Vector3(Mathf.Cos(angle)*.70f,Mathf.Sin(angle)*.70f,-.11f);
                petal.Transform.localRotation=Quaternion.Euler(0,0,i*30-76+biome*11);dormantPetals[i]=petal.Transform;
                var lit=Mesh(petal.Transform,"Awakened bloom "+i);lit.Petal(petalLength,petalWidth,.12f,accent);lit.Apply();lit.Transform.localPosition=new Vector3(0,0,-.012f);petals[i]=lit.Transform.gameObject;petals[i].SetActive(false);
            }
            if(assembly>=4)
            {
                var buds=Mesh(garden,"Distant quiet blooms");
                for(int side=-1;side<=1;side+=2)
                {buds.Ellipsoid(new Vector3(side*2.17f,2.65f,.16f),new Vector3(.15f,.26f,.11f),Dusk);buds.Ellipsoid(new Vector3(side*2.14f,2.75f,.06f),new Vector3(.063f,.12f,.06f),Color.Lerp(Dusk,accent,.5f));}
                buds.Apply();
            }
            var guide=Mesh(garden,"A quiet gesture guide");var arc=new Vector2[49];for(int i=0;i<arc.Length;i++){float x=-2.08f+4.16f*i/(arc.Length-1);arc[i]=new Vector2(x,-2.90f+.075f*x*x);}guide.Tube(arc,.011f,.12f,Deep);guide.Apply();
            var grip=Mesh(garden,"Touch / floating light");
            grip.Ellipsoid(new Vector3(0,0,-.15f),new Vector3(.45f,.34f,.19f),Deep);
            grip.Ellipsoid(new Vector3(0,.012f,-.24f),new Vector3(.34f,.25f,.16f),accent);
            grip.Ellipsoid(new Vector3(-.07f,.075f,-.39f),new Vector3(.11f,.066f,.022f),Hot,.4f);grip.Apply();handle=grip.Transform;
            var glow=Light(garden,"Touch / soft halo");glow.Glow(Vector2.zero,.95f,Alpha(accent,.30f));glow.Apply();handleGlow=glow.Transform;
            finishTime=0;UpdatePose(0);
        }
        Mesh LightMesh(bool held)
        {
            int key=currentFinish*2+(held?1:0);Mesh cached;
            if(lightMeshes.TryGetValue(key,out cached))return cached;
            var orb=Mesh(templateRoot,"Light template / "+key);
            orb.Ellipsoid(new Vector3(0,0,-.31f),new Vector3(.155f,.17f,.10f),accent,.25f);
            orb.Ellipsoid(new Vector3(-.022f,.04f,-.405f),new Vector3(.057f,.07f,.018f),Hot,.8f);
            if(held)orb.Ellipsoid(new Vector3(0,-.18f,-.25f),new Vector3(.058f,.075f,.025f),Hot,.2f);
            orb.Apply();cached=orb.Transform.GetComponent<MeshFilter>().sharedMesh;lightMeshes.Add(key,cached);return cached;
        }
        public void Load(MachineCourse course)
        {
            if(assembly!=course.index){assembly=course.index;Build(currentFinish);}
            packetBeat.Clear();packetPort.Clear();activePackets=0;
            if(!orbsRoot){orbsRoot=new GameObject("Travelling light").transform;orbsRoot.SetParent(transform,false);}
            for(int i=0;i<course.beats.Length;i++)for(int p=0;p<3;p++)if((course.beats[i].ports&(1<<p))!=0)
            {
                Transform orb;
                if(activePackets<packets.Count)orb=packets[activePackets];
                else
                {
                    var go=new GameObject("Pooled light",typeof(MeshFilter),typeof(MeshRenderer));orb=go.transform;orb.SetParent(orbsRoot,false);
                    var renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;packets.Add(orb);
                }
                orb.GetComponent<MeshFilter>().sharedMesh=LightMesh(course.beats[i].lockSeconds>0);
                orb.gameObject.name="Light "+i+" / "+p;orb.localScale=Vector3.one;orb.gameObject.SetActive(false);packetBeat.Add(i);packetPort.Add(p);activePackets++;
            }
            for(int i=activePackets;i<packets.Count;i++){packets[i].gameObject.SetActive(false);packets[i].GetComponent<MeshFilter>().sharedMesh=null;}
        }
        public void UpdatePose(float position)
        {
            if(!handle)return;handle.localPosition=new Vector3(position*1.65f,-2.72f,0);handleGlow.localPosition=handle.localPosition;
            for(int p=0;p<3;p++)
            {
                float gap=MachineCourses.Aperture(p,position);
                for(int side=0;side<2;side++)leaves[p,side].localPosition=new Vector3((p-1)*1.65f+(side==0?-1:1)*(gap*.5f+.19f),-.28f,-.17f);
                openLights[p].SetActive(gap>=MachineCourses.Clearance);
            }
        }
        public void Show(MachineSession session,float position,float dt,bool completed,bool reduced)
        {
            UpdatePose(position);
            int arrived=0,next=-1;if(session!=null)for(int i=0;i<session.status.Length;i++)if(session.status[i]==0){next=i;break;}
            for(int p=0;p<3;p++)
            {
                bool lost=false;
                if(session!=null)for(int i=0;i<session.status.Length;i++)if(session.status[i]<0&&(session.Course.beats[i].ports&(1<<p))!=0&&session.Time-session.resolved[i]<.85f)lost=true;
                warnings[p].SetActive(lost);if(lost)openLights[p].SetActive(false);
                upcomingMarks[p].SetActive(next>=0&&(session.Course.beats[next].ports&(1<<p))!=0&&session.Course.beats[next].time+session.Course.beats[next].lockSeconds-session.Time<=MachineCourses.PreviewSeconds);
                float age=10;
                if(session!=null)for(int i=0;i<session.status.Length;i++)if(session.status[i]>0&&(session.Course.beats[i].ports&(1<<p))!=0)age=Mathf.Min(age,session.Time-session.resolved[i]);
                bool show=age>=0&&age<.48f;deliveryHalos[p].SetActive(show);
                if(show){haloBlock.SetFloat("_Gain",reduced?.32f:Mathf.Sin(age/.48f*Mathf.PI));haloRenderers[p].SetPropertyBlock(haloBlock);}
            }
            if(session!=null)for(int i=0;i<session.status.Length;i++)if(session.status[i]>0&&session.Time>=session.resolved[i]+1.1f)arrived+=session.Course.beats[i].Count;
            int count=session==null?0:Mathf.Clamp(Mathf.FloorToInt(arrived/(float)session.Course.Target*12),0,12);
            for(int i=0;i<12;i++)petals[i].SetActive(i<count);
            if(session!=null)for(int k=0;k<activePackets;k++)
            {
                int i=packetBeat[k],port=packetPort[k];var beat=session.Course.beats[i];float age=session.Time-beat.time;
                bool visible=age>=-1.4f;float travel=Mathf.Clamp01(1+age/1.4f)*.145f;
                if(session.status[i]!=0)
                {float since=session.Time-session.resolved[i];visible=since<1.1f;if(session.status[i]>0)travel=Mathf.Lerp(.145f,1,Mathf.Clamp01(since/1.1f));else visible=since<.18f;}
                var orb=packets[k];orb.gameObject.SetActive(visible);
                if(visible){var at=Path(port,travel);orb.localPosition=new Vector3(at.x,at.y,0);orb.localScale=Vector3.one*(session.status[i]<0?Mathf.Max(.1f,1-(session.Time-session.resolved[i])/.18f):1);}
            }
            liveFlow.SetActive(completed);finishTime=completed?finishTime+dt:0;
            float open=completed&&!reduced?Mathf.SmoothStep(0,1,Mathf.Clamp01(finishTime/1.4f)):0;
            for(int i=0;i<12;i++)dormantPetals[i].localScale=new Vector3(1+open*.12f,1+open*.18f,1);
        }
        void OnDestroy(){if(material)Destroy(material);if(glowMaterial)Destroy(glowMaterial);}
    }
}
