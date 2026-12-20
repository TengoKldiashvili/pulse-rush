using UnityEngine;
using UnityEngine.UI;

namespace PulseRush
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FlowBloomGraphic:MaskableGraphic
    {
        public Color Accent=MachineVisual.Blue;
        public float Fill=1;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();float scale=Mathf.Min(rectTransform.rect.width,rectTransform.rect.height)*.5f;
            for(int i=0;i<12;i++)
            {float a=i*Mathf.PI/6;Color c=i<Mathf.RoundToInt(Fill*12)?Accent:new Color(.12f,.25f,.30f,1);Ellipse(vh,new Vector2(Mathf.Cos(a),Mathf.Sin(a))*scale*.64f,scale*.15f,scale*.34f,a-Mathf.PI*.5f+.16f,c);}
            Ellipse(vh,Vector2.zero,scale*.28f,scale*.28f,0,Fill>0?Accent:new Color(.12f,.25f,.30f,1));
        }
        internal static void Ellipse(VertexHelper vh,Vector2 center,float x,float y,float angle,Color c)
        {
            int start=vh.currentVertCount;vh.AddVert(center,c,Vector2.zero);
            float ca=Mathf.Cos(angle),sa=Mathf.Sin(angle);var clear=c;clear.a=0;
            for(int i=0;i<=24;i++)
            {
                float a=i*Mathf.PI/12;
                var inner=new Vector2(Mathf.Cos(a)*Mathf.Max(.01f,x-.65f),Mathf.Sin(a)*Mathf.Max(.01f,y-.65f));
                var outer=new Vector2(Mathf.Cos(a)*x,Mathf.Sin(a)*y);
                inner=new Vector2(inner.x*ca-inner.y*sa,inner.x*sa+inner.y*ca);outer=new Vector2(outer.x*ca-outer.y*sa,outer.x*sa+outer.y*ca);
                vh.AddVert(center+inner,c,Vector2.zero);vh.AddVert(center+outer,clear,Vector2.zero);
                if(i>0){int k=start+1+i*2;vh.AddTriangle(start,k-2,k);vh.AddTriangle(k-2,k-1,k+1);vh.AddTriangle(k-2,k+1,k);}
            }
        }
    }
}
