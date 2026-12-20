using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
namespace PulseRush.Tests
{
 public sealed class FlowProgressTests
 {
  static MachineSession Finished(MachineCourse c)
  {
   var s=new MachineSession(c);float x=0;
   while(!s.Finished)
   {int next=Array.FindIndex(s.status,n=>n==0);if(next>=0){int mask=c.beats[next].ports;if(c.beats[next].Count==1&&next+1<c.beats.Length&&(c.beats[next+1].ports&mask)==mask)mask=c.beats[next+1].ports;x=Mathf.MoveTowards(x,MachineCourses.PoseFor(mask),1f/120);}s.Tick(1f/120,x);}
   return s;
  }
  static SaveData Fresh()=>new SaveStore(Path.Combine(Path.GetTempPath(),"flow-unused-"+Guid.NewGuid())).Load();
  [Test] public void LateOpeningCannotBorrowTimeBeyondTheDeadline()
  {
   var c=new MachineCourse{beats=new[]{new MachineBeat(.1f,3,.15f)}};var s=new MachineSession(c);
   s.Tick(.20f,0);s.Tick(.20f,-.85f);
   Assert.That(s.Delivered,Is.Zero);Assert.That(s.Missed,Is.EqualTo(2));
  }
  [Test] public void PrecisionAndFlowRewardPreparationWithoutChangingClearanceOrMastery()
  {
   var c=new MachineCourse{beats=new[]{new MachineBeat(1,3,1)}};var early=new MachineSession(c);var late=new MachineSession(c);
   for(int i=0;i<300;i++){early.Tick(1f/120,-.85f);late.Tick(1f/120,late.Time<1.5f?0:-.85f);}
   Assert.That(early.Delivered,Is.EqualTo(2));Assert.That(late.Delivered,Is.EqualTo(2));Assert.That(early.Perfect,Is.EqualTo(2));Assert.That(late.Perfect,Is.Zero);Assert.That(early.Score,Is.GreaterThan(late.Score));
   Assert.That(MachineCourses.Stars(c,early.Delivered),Is.EqualTo(MachineCourses.Stars(c,late.Delivered)));
  }
  [Test] public void ConstantInputScoresMatchAcrossSimulationRates()
  {
   var c=new MachineCourse{beats=new[]{new MachineBeat(.3f,3,.7f),new MachineBeat(1.6f,3,.7f)}};var a=new MachineSession(c);var b=new MachineSession(c);
   while(!a.Finished)a.Tick(1f/30,-.85f);while(!b.Finished)b.Tick(1f/120,-.85f);
   Assert.That(a.Score,Is.EqualTo(b.Score));Assert.That(a.Perfect,Is.EqualTo(b.Perfect));Assert.That(a.BestChain,Is.EqualTo(4));
  }
  [Test] public void DailyAndSharedRecordsNeverUnlockCampaignGardens()
  {
   var p=Fresh();var c=MachineCourses.Create(FlowProgress.DailyGarden,1742);var s=Finished(c);
   var first=FlowProgress.Seal(p,s,FlowContext.Daily,"20261120");var again=FlowProgress.Seal(p,s,FlowContext.Daily,"20261120");
   Assert.That(s.Delivered,Is.EqualTo(c.Total));Assert.That(first.reward-again.reward,Is.EqualTo(30));Assert.That(first.personalBest,Is.True);Assert.That(again.personalBest,Is.False);Assert.That(p.machineStars.All(n=>n==0),Is.True);
   Assert.That(FlowProgress.Best(p,c,FlowContext.Daily,"20261120"),Is.EqualTo(s.Score));Assert.That(FlowProgress.Best(p,c,FlowContext.Daily,"20261121"),Is.Zero);
   FlowProgress.Seal(p,s,FlowContext.Shared,"");Assert.That(p.machineStars.All(n=>n==0),Is.True);
   FlowProgress.Seal(p,s,FlowContext.Campaign,"");Assert.That(p.machineStars[c.index],Is.EqualTo(3));Assert.That(p.flowBestScores[c.index],Is.EqualTo(s.Score));
  }
  [Test] public void SharedScoreTextRoundTripsThroughTheSameChallenge()
  {
   var s=Finished(MachineCourses.Create(5,1299));int stage,seed;
   Assert.That(FlowProgress.ReadChallenge(FlowProgress.Share(s),out stage,out seed),Is.True);Assert.That(stage,Is.EqualTo(5));Assert.That(seed,Is.EqualTo(1299));
   Assert.That(FlowProgress.ReadChallenge(MachineCourses.Code(1,1)+" "+MachineCourses.Code(2,2),out stage,out seed),Is.False);
  }
  [Test] public void CosmeticPurchaseIsPermanentAndCannotDoubleCharge()
  {
   var p=Fresh();p.energyBalance=239;Assert.That(FlowProgress.EquipOrBuy(p,3),Is.False);Assert.That(p.energyBalance,Is.EqualTo(239));
   p.energyBalance=500;Assert.That(FlowProgress.EquipOrBuy(p,3),Is.True);Assert.That(p.energyBalance,Is.EqualTo(260));Assert.That(FlowProgress.EquipOrBuy(p,3),Is.True);Assert.That(p.energyBalance,Is.EqualTo(260));Assert.That(p.machineFinish,Is.EqualTo(3));
   Assert.That(FlowProgress.EquipOrBuy(p,1),Is.False);p.machineStars[0]=p.machineStars[1]=p.machineStars[2]=3;Assert.That(FlowProgress.EquipOrBuy(p,1),Is.True);
  }
  [Test] public void SchemaElevenMigrationAndChallengePurchaseRecordsSurviveReload()
  {
   var folder=Path.Combine(Path.GetTempPath(),"flow-save-"+Guid.NewGuid());
   try
   {
    var store=new SaveStore(folder);var p=store.Load();p.version=11;p.energyBalance=1000;p.machineFinish=2;p.machineLessonComplete=true;p.machineStars[3]=3;p.flowRecords=null;p.flowBestScores=null;store.Write(p);
    var migrated=new SaveStore(folder).Load();Assert.That(migrated.version,Is.EqualTo(12));Assert.That(migrated.afterlightGuideLearned,Is.True);Assert.That(FlowProgress.Owns(migrated,2),Is.True);Assert.That(migrated.energyBalance,Is.EqualTo(1000));Assert.That(migrated.machineStars[3],Is.EqualTo(3));
    var session=Finished(MachineCourses.Create(4,987));FlowProgress.Seal(migrated,session,FlowContext.Daily,"20261120");FlowProgress.EquipOrBuy(migrated,4);new SaveStore(folder).Write(migrated);
    var reopened=new SaveStore(folder).Load();Assert.That(reopened.machineFinish,Is.EqualTo(4));Assert.That(FlowProgress.Owns(reopened,4),Is.True);Assert.That(FlowProgress.Best(reopened,session.Course,FlowContext.Daily,"20261120"),Is.EqualTo(session.Score));
   }finally{if(Directory.Exists(folder))Directory.Delete(folder,true);}
  }
  [Test] public void ChallengeHistoryIsBoundedAndDailySeedUsesUtc()
  {
   var p=Fresh();var s=Finished(MachineCourses.Create(0));for(int i=0;i<30;i++)FlowProgress.Seal(p,s,FlowContext.Daily,"day"+i);
   Assert.That(p.flowRecords.Length,Is.EqualTo(24));Assert.That(FlowProgress.Find(p,FlowProgress.Key(s.Course,FlowContext.Daily,"day0")),Is.Null);
   var time=new DateTime(2026,11,20,3,0,0,DateTimeKind.Utc);Assert.That(FlowProgress.Day(time),Is.EqualTo("20261120"));Assert.That(FlowProgress.DailySeed(time),Is.EqualTo(FlowProgress.DailySeed(time.AddHours(10))));
  }
 }
}
