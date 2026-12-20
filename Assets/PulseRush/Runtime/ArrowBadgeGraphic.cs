using UnityEngine;
using UnityEngine.UI;

namespace PulseRush
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ArrowBadgeGraphic:MaskableGraphic
    {
        public int Style;
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();float scale=Mathf.Min(rectTransform.rect.width/54,rectTransform.rect.height/70);
            Add(v,new Vector2(-22,-27)*scale,new Vector2(0,31)*scale,new Vector2(22,-27)*scale,RoadArt.Shadow);
            Add(v,new Vector2(-19,-24)*scale,new Vector2(0,29)*scale,new Vector2(19,-24)*scale,PulseArt.Cyan*.55f);
            Add(v,new Vector2(-15,-20)*scale,new Vector2(0,23)*scale,new Vector2(15,-20)*scale,PulseArt.Cyan);
            if(Style>0)Add(v,new Vector2(-9,-15)*scale,new Vector2(0,15)*scale,new Vector2(9,-15)*scale,PulseArt.Cyan*.55f);
            if(Style==2)Add(v,new Vector2(-3,-10)*scale,new Vector2(0,10)*scale,new Vector2(3,-10)*scale,PulseArt.Cyan);
        }
        static void Add(VertexHelper v,Vector2 a,Vector2 b,Vector2 c,Color color)
        {
            int i=v.currentVertCount;v.AddVert(a,color,Vector2.zero);v.AddVert(b,color,Vector2.zero);v.AddVert(c,color,Vector2.zero);v.AddTriangle(i,i+1,i+2);
        }
    }
}
