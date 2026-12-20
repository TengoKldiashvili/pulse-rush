using System;
using System.Collections.Generic;
using UnityEngine;

namespace PulseRush
{
    public enum MachineState { Gallery, Playing, Paused, Complete, Replay }
    [Serializable] public sealed class MachineBeat
    {
        public float time, hold, lockSeconds;
        public int ports;
        public MachineBeat(float time, int ports, float hold, float lockSeconds = 0)
        { this.time=time; this.ports=ports; this.hold=hold; this.lockSeconds=lockSeconds; }
        public int Count => (ports&1)+((ports>>1)&1)+((ports>>2)&1);
    }
    public sealed class MachineCourse
    {
        public int index, seed;
        public string title, subtitle;
        public MachineBeat[] beats;
        public int Total { get { int n=0;foreach(var b in beats)n+=b.Count;return n; } }
        public int Target => Mathf.CeilToInt(Total*.86f);
        public float Duration => beats[beats.Length-1].time+beats[beats.Length-1].lockSeconds+beats[beats.Length-1].hold+1.35f;
    }
    public static class MachineCourses
    {
        public const int Count=12;
        public const float PreviewSeconds=4.2f, PassSeconds=.14f, Clearance=.42f;
        static readonly string[] Titles={"FIRST LIGHT","LINKED","RESERVOIR","COUNTERPOINT","RELAY","AFTERGLOW","INTERLOCK","CASCADE","HARMONIC","POLARITY","CLOCKWORK","LIVING CORE"};
        static readonly string[] Subtitles={"One handle. Three gates.","One move opens two paths.","A chamber holds the next charge.","Read the next pair before it arrives.","One open path can prepare the next pair.","Hold. Release. Prepare.","Two paths must open together.","A short burst, then room to breathe.","Find a rhythm across all three paths.","A familiar machine. A new sequence.","Precision without haste.","Bring every part to life."};
        public static MachineCourse Create(int index, int seed=0)
        {
            index=Mathf.Clamp(index,0,Count-1);
            var random=new System.Random(unchecked(7319+index*1013+seed*31));
            var beats=new List<MachineBeat>();
            float time=index==0?1.8f:4.2f;
            int groups=12+index, previous=6;
            for(int i=0;i<groups;i++)
            {
                int pose;
                if(index==0) pose=i%3;
                else {pose=random.Next(3); if(i>0&&pose==previous)pose=(pose+1+random.Next(2))%3;}
                int mask=pose==0?3:pose==1?6:5;
                // Singles create a choice. Pairs remove ambiguity before the next change.
                if(i%3==0 && index<6&&!(index>=4&&i%5==2)&&!(index==0&&i==0))mask=1<<((pose==0)?i%2:pose==1?1+i%2:(i%2==0?0:2));
                float hold=Mathf.Lerp(1.25f,.70f,index/11f);
                float locked=index>=2&&i%4==2?.70f:0;
                bool prepare=index>=4&&i%5==2;
                if(prepare)
                {
                    int prior=previous==0?3:previous==1?6:5;
                    int shared=prior&mask;
                    // The shared single can pass in either pose. Reading the following pair lets the player prepare early.
                    beats.Add(new MachineBeat(time,shared,hold));
                    beats.Add(new MachineBeat(time+.82f,mask,hold));
                    locked=0;
                }
                else beats.Add(new MachineBeat(time,mask,hold,locked));
                previous=pose;
                // Constructive timing leaves a full switching reserve after a delayed release.
                float gap=Mathf.Lerp(3.05f,1.85f,index/11f)+locked;
                if(index>=7&&i%6==3)
                { beats.Add(new MachineBeat(time+.68f,mask,hold));gap+=.68f; }
                time+=gap+(prepare?.82f:0);
            }
            return new MachineCourse{index=index,seed=seed,title=Titles[index],subtitle=Subtitles[index],beats=beats.ToArray()};
        }
        public static float Aperture(int port,float position)
        {
            position=Mathf.Clamp(position,-1,1);
            float opening=port==0?(Mathf.Abs(position)-.40f)/.35f:port==1?(.65f-position)/.60f:(position+.65f)/.60f;
            return .86f*Mathf.Clamp01(opening);
        }
        public static int OpenPorts(float position)
        { int mask=0; for(int p=0;p<3;p++)if(Aperture(p,position)>=Clearance)mask|=1<<p;return mask; }
        public static float PoseFor(int mask)=>mask==3?-.85f:mask==5?.85f:mask==6?0:mask==1?-.85f:mask==2?0:.85f;
        public static string Code(int stage,int seed)
        {
            uint value=(uint)(Mathf.Clamp(stage,0,11)*100000+Mathf.Clamp(seed,0,99999));
            return "P6-"+value.ToString("D7")+"-"+((value*17+43)%97).ToString("D2");
        }
        public static bool TryCode(string text,out int stage,out int seed)
        {
            stage=seed=0;if(text==null)return false;
            var p=text.Trim().ToUpperInvariant().Split('-');uint value,check;
            if(p.Length!=3||p[0]!="P6"||p[1].Length!=7||p[2].Length!=2||!uint.TryParse(p[1],out value)||!uint.TryParse(p[2],out check)||value>=1200000||check!=(value*17+43)%97)return false;
            stage=(int)value/100000;seed=(int)value%100000;return true;
        }
        public static int Stars(MachineCourse course,int delivered)
        {return delivered<course.Target?0:delivered==course.Total?3:delivered>=Mathf.CeilToInt(course.Total*.95f)?2:1;}
        public static bool Unlocked(SaveData data,int index)
        {return index==0 || (index>0&&index<Count&&data.machineStars!=null&&(data.machineStars[index]>0||data.machineStars[index-1]>0));}
        public static int TotalStars(SaveData data)
        {int n=0;if(data.machineStars!=null)foreach(int star in data.machineStars)n+=star;return n;}
        public static int Reward(SaveData data,MachineCourse course,int delivered)
        {
            int stars=Stars(course,delivered),old=data.machineStars[course.index];
            data.machineStars[course.index]=Math.Max(old,stars);
            data.machineBest[course.index]=Math.Max(data.machineBest[course.index],delivered);
            data.machineRuns=Math.Min(int.MaxValue-1,data.machineRuns)+1;
            int reward=delivered+(old==0&&stars>0?25:0)+(stars==3&&old<3?20:0);
            data.energyBalance=Math.Min(long.MaxValue-reward,data.energyBalance)+reward;
            return reward;
        }
    }
    // Pure, fixed-step rules. The view and the replay use this exact simulation.
    public sealed class MachineSession
    {
        public readonly MachineCourse Course;
        public readonly int[] status; // 0 incoming, 1 delivered, -1 vented
        public readonly float[] resolved;
        public readonly bool[] precise;
        readonly float[] held;
        public float Time {get;private set;}
        public int Delivered {get;private set;}
        public int Missed {get;private set;}
        public int Score {get;private set;}
        public int Perfect {get;private set;}
        public int Chain {get;private set;}
        public int BestChain {get;private set;}
        public int LastLostPorts {get;private set;}
        public int LastLostOpen {get;private set;}
        public float HoldProgress(int index)=>index>=0&&index<held.Length?Mathf.Clamp01(held[index]/MachineCourses.PassSeconds):0;
        public bool Finished => Time>=Course.Duration||Course.Total-Missed<Course.Target;
        public MachineSession(MachineCourse course)
        {Course=course;status=new int[course.beats.Length];held=new float[status.Length];resolved=new float[status.Length];precise=new bool[status.Length];}
        public void Tick(float dt,float position)
        {
            if(Finished||dt<=0)return;
            float previous=Time;Time+=dt;int open=MachineCourses.OpenPorts(position);
            for(int i=0;i<status.Length;i++)
            {
                if(status[i]!=0)continue;var beat=Course.beats[i];
                float start=beat.time+beat.lockSeconds,deadline=start+beat.hold;
                if(Time<start)continue;
                float eligible=Mathf.Max(0,Mathf.Min(Time,deadline)-Mathf.Max(previous,start));
                float before=held[i];
                if((open&beat.ports)==beat.ports)held[i]+=eligible;else held[i]=0;
                if(held[i]+.00001f>=MachineCourses.PassSeconds)
                {
                    status[i]=1;resolved[i]=Mathf.Max(previous,start)+Mathf.Max(0,MachineCourses.PassSeconds-before);
                    Delivered+=beat.Count;Chain+=beat.Count;BestChain=Math.Max(BestChain,Chain);
                    precise[i]=resolved[i]-start<=.34f;
                    if(precise[i])Perfect+=beat.Count;
                    Score+=beat.Count*(100+(precise[i]?25:0)+Math.Min(Chain,20)*2);
                }
                else if(Time>deadline)
                {status[i]=-1;resolved[i]=deadline;Missed+=beat.Count;Chain=0;LastLostPorts=beat.ports;LastLostOpen=open;}
            }
        }
    }
}
