using System;
using UnityEngine;

namespace PulseRush
{
    public readonly struct SignalContact
    {
        public readonly Vector2 Position;
        public readonly bool Clean, Risk, Linked;
        public readonly float Time;
        public SignalContact(Vector2 position,bool clean,bool risk,bool linked,float time)
        {Position=position;Clean=clean;Risk=risk;Linked=linked;Time=time;}
        public int Energy=>!Clean?0:(Risk?3:2)+(Linked?3:0);
    }
    public static class RouteRules
    {
        public const float Selector=.22f,Gate=.68f,ActuatorSeconds=.4f,MinimumReadySeconds=2;
    }
    public readonly struct RouteSelection
    {
        public readonly int Side;
        public readonly bool Risk;
        public readonly float Time,Seconds;
        public RouteSelection(int side,bool risk,float time,float seconds){Side=side;Risk=risk;Time=time;Seconds=seconds;}
    }
    public sealed class ContactWindows
    {
        readonly bool[] crossed=new bool[2];
        readonly RoadMesh mesh;
        PatternPlan plan;
        int count,route;
        bool firstClean,selectorCrossed,dirty;
        float latestSeconds,routeAt;
        public event Action<RouteSelection> Route;
        public int SelectedRoute=>route;
        public ContactWindows(Transform parent)
        {
            var go=new GameObject("Road contact sensors");go.transform.SetParent(parent,false);
            mesh=new RoadMesh(go.transform,"Recessed gate sensors and route selectors");
            go.AddComponent<ContactWindowsView>().Owner=this;
        }
        public void Configure(PatternPlan value)
        {
            plan=value;count=!value.IsPassage||value.Opening?0:value.Kind==BarrierKind.DoubleLock||value.Kind==BarrierKind.SlantedFins?2:1;
            crossed[0]=crossed[1]=firstClean=selectorCrossed=false;route=0;routeAt=value.StartSeconds;Draw(value.StartSeconds);
        }
        public void Hide(){count=0;dirty=true;}
        public float Offset(int i)=>plan.Length*(plan.Kind==BarrierKind.RouteSwitch?RouteRules.Gate:count==2?(i==0?.34f:.62f):.52f);
        float Target(int i,bool risk,float seconds)
        {
            float offset=Offset(i);
            if(plan.Kind==BarrierKind.RouteSwitch)return route*1.45f*Mathf.SmoothStep(0,1,(seconds-routeAt)/RouteRules.ActuatorSeconds);
            if(plan.Kind==BarrierKind.SplitRoute)return plan.BranchY(offset,risk);
            if(plan.Kind==BarrierKind.DoubleLock)return plan.Side*plan.CorridorBend*(i==0?1:-1);
            return plan.SafeY(offset,seconds);
        }
        public void Draw(float seconds){latestSeconds=seconds;dirty=true;}
        public void Render()
        {
            if(!dirty)return;dirty=false;mesh.Clear();
            for(int i=0;i<count;i++)
            {
                if(crossed[i])continue;
                mesh.Pad(Offset(i),Target(i,false,latestSeconds),false,i==1&&firstClean);
                if(plan.Kind==BarrierKind.SplitRoute)mesh.Pad(Offset(i),Target(i,true,latestSeconds),true,false);
            }
            if(count>0&&plan.Kind==BarrierKind.RouteSwitch)
            {
                float at=plan.Length*RouteRules.Selector;
                for(int side=-1;side<=1;side+=2)
                {
                    mesh.Pad(at,side*1.45f,side==plan.Side,route==side,1.12f);
                    // Physical roadside switch housings are visible from spawn, including the neutral fallback.
                    mesh.Box(at+.60f,side*2.8f,.45f,.60f,.30f,RoadArt.Steel);
                    mesh.Box(at+.60f,side*2.8f,.24f,.34f,.34f,route==side?PulseArt.Cyan:PulseArt.Hot*.42f);
                }
            }
            mesh.Apply();
        }
        static bool Crossing(float at,float oldX,float x,Vector2 previous,Vector2 current,out float time)
        {
            float a=previous.x-oldX-at,b=current.x-x-at;
            time=b>a?Mathf.Clamp01(-a/(b-a)):1;
            return a<=0&&b>=0&&b>a;
        }
        public void Step(float oldX,float x,Vector2 previous,Vector2 current,float seconds,float dt,float impact,Action<SignalContact> callback)
        {
            if(count>0&&plan.Kind==BarrierKind.RouteSwitch&&!selectorCrossed&&Crossing(plan.Length*RouteRules.Selector,oldX,x,previous,current,out float selectedAt)&&selectedAt<impact)
            {
                selectorCrossed=true;float y=Mathf.Lerp(previous.y,current.y,selectedAt);
                route=Mathf.Abs(y-1.45f)<=.62f?1:Mathf.Abs(y+1.45f)<=.62f?-1:0;
                routeAt=seconds-dt*(1-selectedAt);
                if(route!=0)Route?.Invoke(new RouteSelection(route,route==plan.Side,selectedAt,routeAt));
            }
            for(int i=0;i<count;i++)
            {
                if(crossed[i]||!Crossing(Offset(i),oldX,x,previous,current,out float at)||at>=impact)continue;
                crossed[i]=true;float y=Mathf.Lerp(previous.y,current.y,at),time=seconds-dt*(1-at);
                bool clean=Mathf.Abs(y-Target(i,false,time))<=.55f;
                bool risk=plan.Kind==BarrierKind.SplitRoute&&Mathf.Abs(y-Target(i,true,time))<=.48f;
                if(plan.Kind==BarrierKind.RouteSwitch){clean&=route!=0;risk=clean&&route==plan.Side;}
                clean|=risk;bool linked=count==2&&i==1&&firstClean&&clean;
                if(i==0)firstClean=clean;
                callback?.Invoke(new SignalContact(new Vector2(current.x,y),clean,risk,linked,at));
            }
            Draw(seconds);
        }
        public void Dispose()=>mesh.Dispose();
    }
    public sealed class ContactWindowsView:MonoBehaviour
    {
        public ContactWindows Owner;
        void LateUpdate()=>Owner?.Render();
        void OnDestroy()=>Owner?.Dispose();
    }
}
