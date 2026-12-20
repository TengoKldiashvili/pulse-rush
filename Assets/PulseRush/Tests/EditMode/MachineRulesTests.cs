using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
namespace PulseRush.Tests
{
 public sealed class MachineRulesTests
 {
  [Test] public void EveryPositionHasMatchingPhysicalClearanceAndNeverOpensAllThree()
  {
   for(int i=-1000;i<=1000;i++)
   {float x=i/1000f;int mask=MachineCourses.OpenPorts(x);Assert.That(mask,Is.Not.EqualTo(7));for(int p=0;p<3;p++)Assert.That((mask&(1<<p))!=0,Is.EqualTo(MachineCourses.Aperture(p,x)>=MachineCourses.Clearance));}
   Assert.That(MachineCourses.OpenPorts(-.85f),Is.EqualTo(3));Assert.That(MachineCourses.OpenPorts(0),Is.EqualTo(6));Assert.That(MachineCourses.OpenPorts(.85f),Is.EqualTo(5));
  }
  [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
  [TestCase(6)] [TestCase(7)] [TestCase(8)] [TestCase(9)] [TestCase(10)] [TestCase(11)]
  public void VisibleOnlyControllerAtFiniteSpeedClearsAuthoredAndSharedSequences(int stage)
  {
   foreach(int seed in new[]{0,17,1299,43567,99999})
   {
    var course=MachineCourses.Create(stage,seed);foreach(var b in course.beats)Assert.That(b.ports,Is.InRange(1,6));var session=new MachineSession(course);float x=0,reaction=0;int last=-1;
    while(!session.Finished)
    {
     int next=Array.FindIndex(session.status,s=>s==0);
     if(next>=0&&course.beats[next].time-session.Time<=MachineCourses.PreviewSeconds)
     {if(next!=last){reaction=.30f;last=next;}if(reaction>0)reaction-=1f/120;else x=Mathf.MoveTowards(x,PreviewPose(session,next),1f/120);}
     session.Tick(1f/120,x);
    }
    Assert.That(session.Delivered,Is.EqualTo(course.Total),"Stage "+stage+" seed "+seed+" must be possible with 300 ms reaction and 2 seconds for full travel.");
    Assert.That(course.Duration,Is.InRange(35,85));
   }
  }
  [Test] public void PreparingASharedPathMattersAtMasteryPace()
  {
   int imperfect=0;
   foreach(int seed in new[]{0,17,1299,43567,99999})
   {var c=MachineCourses.Create(11,seed);var s=new MachineSession(c);float x=0,wait=0;int last=-1;
    while(!s.Finished){int next=Array.FindIndex(s.status,n=>n==0);if(next>=0){if(last!=next){last=next;wait=.3f;}if(wait>0)wait-=1f/120;else x=Mathf.MoveTowards(x,MachineCourses.PoseFor(c.beats[next].ports),1f/120);}s.Tick(1f/120,x);}
    if(s.Delivered<c.Total)imperfect++;
   }
   Assert.That(imperfect,Is.GreaterThan(0),"Looking ahead should add real value beyond choosing a fixed side for every single.");
  }
  static float PreviewPose(MachineSession s,int next)
  {
   int mask=s.Course.beats[next].ports;
   if(s.Course.beats[next].Count==1&&next+1<s.status.Length&&s.Course.beats[next+1].time-s.Time<=MachineCourses.PreviewSeconds)
   {int pair=s.Course.beats[next+1].ports;if((pair&mask)==mask)return MachineCourses.PoseFor(pair);}
   return MachineCourses.PoseFor(mask);
  }
  [Test] public void HoldingOnePositionCannotClearAnyMachine()
  {
   for(int stage=0;stage<12;stage++)for(int n=-10;n<=10;n++)
   {var c=MachineCourses.Create(stage);var s=new MachineSession(c);while(!s.Finished)s.Tick(1f/60,n/10f);Assert.That(s.Delivered,Is.LessThan(c.Target),"Idle solved stage "+stage+" at "+n);}
  }
  [Test] public void ChamberWaitsAndPairsRequireSimultaneousSustainedClearance()
  {
   var c=new MachineCourse{beats=new[]{new MachineBeat(1,5,.8f,.7f)}};var s=new MachineSession(c);
   for(int i=0;i<180;i++)s.Tick(1f/120,.85f);Assert.That(s.Delivered,Is.Zero);
   for(int i=0;i<60;i++)s.Tick(1f/120,.85f);Assert.That(s.Delivered,Is.EqualTo(2));
   var missed=new MachineSession(c);for(int i=0;i<500;i++)missed.Tick(1f/120,i%2==0?-.85f:0);
   Assert.That(missed.Delivered,Is.Zero);Assert.That(missed.Missed,Is.EqualTo(2));
  }
  [Test] public void ChallengeCodesRoundTripAndRejectDamageAndOutOfRangeValues()
  {
   for(int stage=0;stage<12;stage++)foreach(int seed in new[]{0,1,99999})
   {int a,b;Assert.That(MachineCourses.TryCode(MachineCourses.Code(stage,seed),out a,out b),Is.True);Assert.That(a,Is.EqualTo(stage));Assert.That(b,Is.EqualTo(seed));}
   foreach(string code in new[]{null,"","P6-9999999-00","P6-0000001-00","P7-0000000-43","P6-1-60"}){int a,b;Assert.That(MachineCourses.TryCode(code,out a,out b),Is.False);}
  }
  [Test] public void VersionTenMigratesWithoutLosingBankHistoryPreferencesOrRoadMastery()
  {
   string dir=Path.Combine(Path.GetTempPath(),"machine-save-"+Guid.NewGuid());
   try
   {
    var store=new SaveStore(dir);var p=store.Load();p.version=10;p.machineStars=null;p.machineBest=null;p.energyBalance=1234;p.roadStars[4]=3;p.roadBestDistance=812;p.bestDistance=2025;p.sensitivity=1.3f;p.sound=false;p.reducedEffects=true;p.nickname="Pilot";store.Write(p);
    var read=new SaveStore(dir).Load();Assert.That(read.version,Is.EqualTo(SaveStore.CurrentVersion));Assert.That(read.machineStars.Length,Is.EqualTo(12));Assert.That(read.energyBalance,Is.EqualTo(1234));Assert.That(read.roadStars[4],Is.EqualTo(3));Assert.That(read.bestDistance,Is.EqualTo(2025));Assert.That(read.roadBestDistance,Is.EqualTo(812));Assert.That(read.sound,Is.False);Assert.That(read.reducedEffects,Is.True);Assert.That(read.sensitivity,Is.EqualTo(1.3f));Assert.That(read.nickname,Is.EqualTo("Pilot"));
    var c=MachineCourses.Create(0);int first=MachineCourses.Reward(read,c,c.Total);int second=MachineCourses.Reward(read,c,c.Total);Assert.That(first-second,Is.EqualTo(45));Assert.That(read.machineStars[0],Is.EqualTo(3));Assert.That(MachineCourses.Unlocked(read,1),Is.True);Assert.That(MachineCourses.Unlocked(read,2),Is.False);read.machineStars[8]=3;Assert.That(MachineCourses.Unlocked(read,8),Is.True);Assert.That(MachineCourses.Unlocked(read,9),Is.True);
   }finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
  }
 }
}
