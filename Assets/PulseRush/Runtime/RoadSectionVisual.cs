using UnityEngine;

namespace PulseRush
{
    public sealed class RoadSectionVisual : MonoBehaviour
    {
        RoadMesh mesh;
        PatternPlan plan;
        float[] lower, upper; bool dirty;
        public void Setup(PatternPlan p) { plan=p; if(mesh==null) mesh=new RoadMesh(transform,"Asphalt road, concrete barriers and kerbs"); }
        public void Draw(float[] low, float[] high) { lower=low; upper=high; dirty=true; }
        void LateUpdate() { if(dirty) { dirty=false; Rebuild(lower,upper); } }
        void Rebuild(float[] low, float[] high)
        {
            mesh.Clear();
            mesh.Flat(0,plan.Length,-3.8f,3.8f,-3.8f,3.8f,0,RoadArt.Asphalt, .75f);
            for(int i=0;i<low.Length-1;i++)
            {
                float x0=plan.Length*i/(low.Length-1),x1=plan.Length*(i+1)/(low.Length-1);
                Color c=plan.Kind==BarrierKind.SlidingGap||plan.Kind==BarrierKind.BreathingWalls||plan.Kind==BarrierKind.CompressionWave ? RoadArt.Steel : RoadArt.Concrete;
                c*= i/7%2==0 ? 1 : .94f;
                mesh.Profile(x0,x1,-3.87f,low[i],-3.87f,low[i+1],.21f,c);
                mesh.Profile(x0,x1,high[i],3.87f,high[i+1],3.87f,.21f,c);
            }
            for(float x=.65f;x<plan.Length;x+=1.3f)
                for(int side=-1;side<=1;side+=2)
                {
                    mesh.Box(x,side*3.90f,1.20f,.22f,.25f,RoadArt.Concrete*.82f);
                    mesh.Box(x,side*3.90f,.035f,.22f,.265f,RoadArt.Steel*.55f);
                    int i=Mathf.Clamp(Mathf.RoundToInt(x/plan.Length*(low.Length-1)),0,low.Length-1);
                    float edge=side<0?low[i]:high[i];
                    if(Mathf.Abs(edge)<3.45f && Mathf.FloorToInt(x/1.3f)%3==0) mesh.Box(x,edge+side*.13f,.17f,.15f,.23f,PulseArt.Danger*.75f);
                }
            mesh.Apply();
        }
        void OnDestroy() { mesh?.Dispose(); }
    }
}
