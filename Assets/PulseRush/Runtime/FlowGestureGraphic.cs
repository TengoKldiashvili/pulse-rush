using UnityEngine;
using UnityEngine.UI;

namespace PulseRush
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FlowGestureGraphic:MaskableGraphic
    {
        float phase;public int Direction=-1;
        void Update(){phase=NeonStyle.Reduced?.75f:Time.unscaledTime*.65f%1;SetVerticesDirty();}
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var c=MachineVisual.Hot;c.a=.42f;
            if(Direction==0){c.a=.20f;FlowBloomGraphic.Ellipse(vh,Vector2.zero,15,15,0,c);c.a=.7f;FlowBloomGraphic.Ellipse(vh,Vector2.zero,6,6,0,c);return;}
            Line(vh,new Vector2(72,0),new Vector2(-72,0),1.5f,c);Line(vh,new Vector2(-72,0),new Vector2(-58,10),1.5f,c);Line(vh,new Vector2(-72,0),new Vector2(-58,-10),1.5f,c);
            c=MachineVisual.Blue;c.a=.65f;FlowBloomGraphic.Ellipse(vh,new Vector2(Mathf.Lerp(68,-65,phase),0),8,8,0,c);
        }
        static void Line(VertexHelper vh,Vector2 a,Vector2 b,float width,Color c)
        {var d=(b-a).normalized;var n=new Vector2(-d.y,d.x)*width*.5f;int i=vh.currentVertCount;vh.AddVert(a+n,c,Vector2.zero);vh.AddVert(a-n,c,Vector2.zero);vh.AddVert(b-n,c,Vector2.zero);vh.AddVert(b+n,c,Vector2.zero);vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);}
    }
}
