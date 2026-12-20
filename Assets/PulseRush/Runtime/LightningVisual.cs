using UnityEngine;

namespace PulseRush
{
    // The component GUID remains compatible with existing scenes. The player is now a solid road dart.
    public sealed class LightningVisual : MonoBehaviour
    {
        RoadMesh body;
        Mesh exhaust;
        Material exhaustMaterial;
        readonly Vector3[] trail = new Vector3[6];
        readonly Color32[] trailColors=new Color32[6];
        public float Opacity { get; set; }=1;
        public bool ReducedEffects { get; set; }
        public int Style { get; private set; }
        public void Setup()
        {
            body=new RoadMesh(transform,"Bevelled sapphire road dart");
            var go=new GameObject("Short engine plume",typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(transform,false);
            exhaust=new Mesh{name="Sapphire engine exhaust"};exhaust.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh=exhaust;
            exhaustMaterial=new Material(Resources.Load<Shader>("PulseRibbon"));go.GetComponent<MeshRenderer>().sharedMaterial=exhaustMaterial;
            go.GetComponent<MeshRenderer>().sortingOrder=7;
            exhaust.vertices=trail;exhaust.triangles=new[]{0,1,2,3,4,5};
            SetStyle(0);
        }
        public void SetStyle(int style)
        {
            Style=Mathf.Clamp(style,0,2); if(body==null)return;
            body.Clear();
            float l=PlayerBody.VisualHalfLength,w=PlayerBody.VisualHalfBreadth;
            Vector3 a=new Vector3(-l,-w,-.16f),b=new Vector3(l,0,-.16f),c=new Vector3(-l,w,-.16f);
            body.Triangle(a+new Vector3(-.09f,-.09f,.14f),b+new Vector3(-.09f,-.09f,.14f),c+new Vector3(-.09f,-.09f,.14f),RoadArt.Shadow);
            Vector3 aa=new Vector3(-l+.045f,-w+.045f,-.45f),bb=new Vector3(l-.045f,0,-.45f),cc=new Vector3(-l+.045f,w-.045f,-.45f);
            body.Quad(a,aa,bb,b,PulseArt.Cyan*.65f,0);body.Quad(b,bb,cc,c,PulseArt.Cyan*.8f,0);body.Quad(c,cc,aa,a,PulseArt.Cyan*.55f,0);
            var keel=new Vector3(-.04f,0,-.51f);
            body.Triangle(aa,bb,keel,PulseArt.Cyan*.82f);
            body.Triangle(bb,cc,keel,PulseArt.Cyan);
            body.Triangle(cc,aa,keel,PulseArt.Cyan*.65f);
            body.Triangle(new Vector3(-.25f,-.065f,-.515f),new Vector3(.10f,0,-.515f),new Vector3(-.25f,.065f,-.515f),PulseArt.Cyan*.4f);
            if(Style>=1)
            {
                body.Triangle(new Vector3(-.28f,-.13f,-.455f),new Vector3(.25f,0,-.455f),new Vector3(-.28f,.13f,-.455f),PulseArt.Cyan*.55f);
                body.Triangle(new Vector3(-.23f,-.055f,-.46f),new Vector3(.18f,0,-.46f),new Vector3(-.23f,.055f,-.46f),PulseArt.Cyan);
            }
            if(Style==2)
                for(int side=-1;side<=1;side+=2) body.Box(-.28f,side*.15f,.15f,.055f,.47f,PulseArt.Cyan*.8f);
            body.Apply();
        }
        public void ResetTrail(float y){Opacity=1;Paint(0,y,0,false);}
        public void Paint(float dt,float y,float speed,bool shield)
        {
            if(exhaust==null)return;
            for(int i=0;i<2;i++)
            {
                float side=Style==0?0:(i==0?-1:1)*.10f;
                int at=i*3;float length=ReducedEffects?.22f:.43f;
                trail[at]=new Vector3(-.45f,side-.045f,-.18f);trail[at+1]=new Vector3(-.45f,side+.045f,-.18f);trail[at+2]=new Vector3(-.45f-length,side,-.18f);
                var bright=new Color32(0,191,255,(byte)(Opacity*(shield?120:170)));trailColors[at]=trailColors[at+1]=bright;bright.a=0;trailColors[at+2]=bright;
                if(Style==0&&i==1)trailColors[at]=trailColors[at+1]=trailColors[at+2]=new Color32(0,191,255,0);
            }
            exhaust.vertices=trail;exhaust.colors32=trailColors;exhaust.RecalculateBounds();
        }
        void OnDestroy(){body?.Dispose();Destroy(exhaust);Destroy(exhaustMaterial);}
    }
}
