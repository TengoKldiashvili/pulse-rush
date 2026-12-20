using UnityEngine;
using UnityEngine.UI;

namespace PulseRush
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RoadMedalGraphic:MaskableGraphic
    {
        public int Level,Symbol;
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();float r=Mathf.Min(rectTransform.rect.width,rectTransform.rect.height)*.46f;
            Polygon(v,r,new Color32(22,31,43,255));Polygon(v,r*.88f,Level>0?RoadArt.Concrete:RoadArt.Steel);
            Polygon(v,r*.72f,Level>0?PulseArt.Cyan*.55f:PulseArt.Ink);
            Color c=Level>0?PulseArt.Hot:RoadArt.Steel;
            for(int i=0;i<3;i++)
            {
                float x=(i-1)*r*.25f,y=(Symbol%2==0?i-1:1-i)*r*.10f;
                Rect(v,new Vector2(x,y),new Vector2(r*.13f,r*(.40f+(Symbol%3)*.07f)),c);
            }
        }
        static void Polygon(VertexHelper v,float r,Color c)
        {
            for(int i=0;i<6;i++)
            {
                float a=(i*60+30)*Mathf.Deg2Rad,b=((i+1)*60+30)*Mathf.Deg2Rad;int at=v.currentVertCount;
                v.AddVert(Vector3.zero,c,Vector2.zero);v.AddVert(new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r,c,Vector2.zero);v.AddVert(new Vector2(Mathf.Cos(b),Mathf.Sin(b))*r,c,Vector2.zero);v.AddTriangle(at,at+1,at+2);
            }
        }
        static void Rect(VertexHelper v,Vector2 at,Vector2 size,Color c)
        {
            int i=v.currentVertCount;v.AddVert(at-size*.5f,c,Vector2.zero);v.AddVert(at+new Vector2(-size.x,size.y)*.5f,c,Vector2.zero);
            v.AddVert(at+size*.5f,c,Vector2.zero);v.AddVert(at+new Vector2(size.x,-size.y)*.5f,c,Vector2.zero);v.AddTriangle(i,i+1,i+2);v.AddTriangle(i,i+2,i+3);
        }
    }
}
