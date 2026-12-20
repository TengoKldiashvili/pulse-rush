using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace PulseRush
{
    public enum FlowContext { Campaign, Daily, Shared }
    public struct FlowOutcome
    {
        public int reward,previousBest;
        public bool personalBest;
    }
    public static class FlowProgress
    {
        public const int DailyGarden=4;
        public static string Day(DateTime utc)=>utc.ToUniversalTime().ToString("yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture);
        public static int DailySeed(DateTime utc)=>(int)(utc.ToUniversalTime().Date.Ticks/TimeSpan.TicksPerDay%99999);
        public static string Key(MachineCourse c,FlowContext context,string day)=>context==FlowContext.Daily?"D:"+day+":"+MachineCourses.Code(c.index,c.seed):"S:"+MachineCourses.Code(c.index,c.seed);
        public static FlowRecord Find(SaveData p,string key)
        {if(p.flowRecords!=null)foreach(var r in p.flowRecords)if(r!=null&&r.key==key)return r;return null;}
        public static int Best(SaveData p,MachineCourse c,FlowContext context,string day)
        {if(context==FlowContext.Campaign)return p.flowBestScores[c.index];var r=Find(p,Key(c,context,day));return r==null?0:r.score;}
        public static FlowOutcome Seal(SaveData p,MachineSession s,FlowContext context,string day)
        {
            var c=s.Course;int previous=Best(p,c,context,day),reward;
            bool clear=MachineCourses.Stars(c,s.Delivered)>0;
            if(context==FlowContext.Campaign)
            {
                reward=MachineCourses.Reward(p,c,s.Delivered);
                p.flowBestScores[c.index]=Math.Max(previous,s.Score);p.lastGarden=c.index;
            }
            else
            {
                string key=Key(c,context,day);var record=Find(p,key);
                if(record==null)
                {
                    record=new FlowRecord{key=key};var records=new List<FlowRecord>(p.flowRecords??new FlowRecord[0]);
                    if(records.Count>=24)records.RemoveAt(0);records.Add(record);p.flowRecords=records.ToArray();
                }
                reward=s.Delivered;
                if(clear&&!record.bonus&&context==FlowContext.Daily){reward+=30;record.bonus=true;}
                record.score=Math.Max(record.score,s.Score);record.delivered=Math.Max(record.delivered,s.Delivered);
                record.perfect=Math.Max(record.perfect,s.Perfect);record.attempts=Math.Min(int.MaxValue-1,record.attempts)+1;
                p.energyBalance=Math.Min(long.MaxValue-reward,p.energyBalance)+reward;
                p.machineRuns=Math.Min(int.MaxValue-1,p.machineRuns)+1;
            }
            return new FlowOutcome{reward=reward,previousBest=previous,personalBest=s.Score>previous};
        }
        public static string Share(MachineSession s)
        {return "Pulse Rush / Afterlight\n"+s.Score+" points · "+s.Delivered+"/"+s.Course.Total+" light · "+s.Perfect+" perfect\n"+MachineCourses.Code(s.Course.index,s.Course.seed)+"\nCan you restore every light?";}
        public static bool ReadChallenge(string text,out int stage,out int seed)
        {
            stage=seed=0;if(string.IsNullOrEmpty(text)||text.Length>1024)return false;
            var matches=Regex.Matches(text.ToUpperInvariant(),@"P6-\d{7}-\d{2}");
            return matches.Count==1&&MachineCourses.TryCode(matches[0].Value,out stage,out seed);
        }
        public static readonly string[] LookNames={"Lagoon","Iris","Ember","Moonstone","Rosewater"};
        public static int Price(int look)=>look==3?240:look==4?420:0;
        public static bool Owns(SaveData p,int look)
        {return look>=0&&look<5&&(look==0||(p.ownedLooks&(1<<look))!=0||(look<3&&MachineCourses.TotalStars(p)>=look*9));}
        public static bool EquipOrBuy(SaveData p,int look)
        {
            if(look<0||look>=5)return false;
            if(!Owns(p,look))
            {int price=Price(look);if(price<=0||p.energyBalance<price)return false;p.energyBalance-=price;p.ownedLooks|=1<<look;}
            p.machineFinish=look;return true;
        }
    }
}
