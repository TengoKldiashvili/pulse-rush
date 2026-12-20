using UnityEngine;

namespace PulseRush
{
    public sealed class Backdrop : MonoBehaviour
    {
        RoadMesh mesh;
        float lastTravel = float.NaN, lastLeft; Sector lastTheme;
        public void Setup() { mesh=new RoadMesh(transform,"Industrial roadside deck and service cabinets"); }
        public void Draw(float left,float right,float dt)
        {
            float travel=RoadArt.Travel;
            if(Mathf.Abs(travel-lastTravel)<.02f && left==lastLeft && lastTheme==RoadArt.Theme) return;
            lastTravel=travel;lastLeft=left;lastTheme=RoadArt.Theme;mesh.Clear();
            mesh.Flat(left-2,right+2,-6.5f,6.5f,-6.5f,6.5f,.12f,new Color32(24,32,41,255),.45f);
            mesh.Flat(left-2,right+2,-3.8f,3.8f,-3.8f,3.8f,.06f,RoadArt.Asphalt,.75f);
            int first=Mathf.FloorToInt((travel+left-3)/5.8f);
            for(int i=first;i<first+8;i++)
            {
                float x=i*5.8f-travel;
                for(int side=-1;side<=1;side+=2)
                {
                    float y=side*4.42f;
                    if(RoadArt.Theme==Sector.Dockyard||RoadArt.Theme==Sector.Terminus)
                    {
                        mesh.Box(x,y,2.0f,.72f,.40f,RoadArt.Steel*.8f);
                        for(int rib=-2;rib<=2;rib++)mesh.Box(x+rib*.30f,y,.055f,.64f,.43f,RoadArt.Steel);
                        if(RoadArt.Theme==Sector.Terminus)mesh.Box(x+.2f,y,1.1f,.55f,.62f,RoadArt.Steel*.75f);
                    }
                    else if(RoadArt.Theme==Sector.Foundry)
                    {
                        mesh.Cylinder(x-.4f,y,.31f,.45f,RoadArt.Concrete*.72f);
                        mesh.Cylinder(x+.4f,y,.31f,.45f,RoadArt.Steel);
                        mesh.Box(x,y,.30f,.12f,.28f,RoadArt.Steel);
                    }
                    else if(RoadArt.Theme==Sector.Overpass)
                    {
                        mesh.Box(x,y,1.4f,.78f,.25f,RoadArt.Concrete*.66f);
                        mesh.Box(x,y,.54f,.56f,.65f,RoadArt.Concrete*.84f);
                    }
                    else mesh.Box(x,y,1.35f,.65f,.35f,RoadArt.Steel*.67f);
                    mesh.Box(x-.32f,y,.32f,.48f,.39f,RoadArt.Steel);
                    mesh.Box(x+.35f,y,.16f,.39f,.41f,PulseArt.Hot*.5f);
                    mesh.Box(x+2.6f,side*4.03f,.25f,.22f,.43f,RoadArt.Concrete*.75f);
                }
            }
            mesh.Apply();
        }
        void OnDestroy(){mesh?.Dispose();}
    }
}
