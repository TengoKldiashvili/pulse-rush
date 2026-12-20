using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace PulseRush.Tests
{
    public sealed class RoadRulesTests
    {
        [Test]
        public void CloserRoadAndLargerDartRetainThreeSecondsOfNominalLookAhead()
        {
            Assert.That(FlightView.LateralSpan,Is.LessThan(12));
            Assert.That(7.6f/FlightView.LateralSpan,Is.GreaterThan(.75f));
            Assert.That(PlayerBody.VisualHalfLength*2*540/FlightView.LateralSpan,Is.GreaterThan(50));
            Assert.That(FlightView.ForwardHalfSpan(540,960)*1.4f/Sectors.SpeedLimit(Sector.Endless),Is.GreaterThanOrEqualTo(3));
        }
        [Test]
        public void SixRoadsHaveDistinctAuthoredPhrasesAndReachableChoiceGoals()
        {
            var all=PatternCatalog.CreateDefaults();
            try
            {
                var signatures=new System.Collections.Generic.HashSet<string>();
                for(int id=3;id<Sectors.Count;id++)
                {
                    var sector=(Sector)id;var beats=RoadCourses.Beats(sector);Assert.That(beats.Length,Is.GreaterThanOrEqualTo(10));
                    signatures.Add(string.Join(",",beats.Select(b=>b.Kind+":"+b.Side)));
                    float origin=8;int choices=0,contacts=0;
                    for(int i=0;i<beats.Length;i++)
                    {
                        var p=RoadCourses.Plan(sector,i,all,origin,0,Sectors.SpeedLimit(sector));
                        Assert.That(p.HalfGap,Is.EqualTo(3.65f));Assert.That(p.TightHalfGap,Is.GreaterThanOrEqualTo(1.45f));
                        if((origin+p.Length*.78f)*10<Sectors.Target(sector))
                        {if(p.Kind==BarrierKind.RouteSwitch)choices++;contacts+=p.Kind==BarrierKind.DoubleLock||p.Kind==BarrierKind.SlantedFins?2:1;}
                        origin+=p.Length;
                    }
                    Assert.That(contacts,Is.GreaterThanOrEqualTo(6));Assert.That(choices,Is.GreaterThanOrEqualTo(Sectors.ChoiceGoal(sector)));
                }
                Assert.That(signatures.Count,Is.EqualTo(6));
            }
            finally{foreach(var p in all)UnityEngine.Object.DestroyImmediate(p);}
        }
        [TestCase(1)] [TestCase(-1)]
        public void RouteChoiceChangesARealFutureGateWithAReadyNeutralFallback(int side)
        {
            var all=PatternCatalog.CreateDefaults();var root=new GameObject("Physical route gate");
            try
            {
                var d=all.Single(p=>p.kind==BarrierKind.RouteSwitch);
                var p=new PatternPlan(d,1,0,0,0,Vector3.zero,0,0,23,6,1,3.65f,1.55f,startSeconds:120);
                var obstacle=root.AddComponent<ObstacleController>();obstacle.Prepare();obstacle.Spawn(p,0,120,0,4);
                float gate=23*RouteRules.Gate,selector=23*RouteRules.Selector;
                Assert.That(obstacle.Clearance(gate,0),Is.GreaterThan(1.5f));
                int choices=0;obstacle.RouteChoice+=choice=>{Assert.That(choice.Side,Is.EqualTo(side));choices++;};
                obstacle.Step(0,120.02f,new Vector2(selector-.05f,side*1.45f),new Vector2(selector+.05f,side*1.45f),false,false,Vector2.zero,Vector2.zero,_=>{},out _);
                obstacle.Step(0,120.6f,new Vector2(selector+.05f,side*1.45f),new Vector2(selector+.05f,side*1.45f),false,false,Vector2.zero,Vector2.zero,_=>{},out _);
                Assert.That(choices,Is.EqualTo(1));Assert.That(obstacle.SelectedRoute,Is.EqualTo(side));
                Assert.That(obstacle.Clearance(gate,side*1.45f),Is.GreaterThan(1));
                Assert.That(obstacle.Clearance(gate,-side*1.45f),Is.LessThan(0));
                float ready=(gate-selector)/4-RouteRules.ActuatorSeconds;
                Assert.That(ready,Is.GreaterThanOrEqualTo(RouteRules.MinimumReadySeconds));
                Assert.That(gate-selector,Is.LessThan(FlightView.ForwardHalfSpan(540,960)*1.4f-.8f));
                obstacle.Spawn(p,0,130,0,4);
                Assert.That(obstacle.SelectedRoute,Is.Zero);Assert.That(obstacle.Clearance(gate,0),Is.GreaterThan(1.5f));
            }
            finally{UnityEngine.Object.DestroyImmediate(root);foreach(var d in all)UnityEngine.Object.DestroyImmediate(d);}
        }
        [Test]
        public void VersionNineMigrationRetainsAllEarlierProgressAndSeparatesTheRoadRecord()
        {
            string folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"pulse-road-"+Guid.NewGuid().ToString("N"));
            try
            {
                var store=new SaveStore(folder);var p=store.Load();p.version=9;p.energyBalance=621;
                p.pureBestDistance=1720.5;p.bestDistance=2630.25;p.relayStars=3;p.fluxStars=2;
                p.music=false;p.sensitivity=1.25f;p.unlockedSectors=7;p.roadStars=null;p.roadBestClean=null;
                store.Write(p);var migrated=new SaveStore(folder).Load();
                Assert.That(migrated.version,Is.EqualTo(SaveStore.CurrentVersion));Assert.That(migrated.energyBalance,Is.EqualTo(621));
                Assert.That(migrated.pureBestDistance,Is.EqualTo(1720.5));Assert.That(migrated.bestDistance,Is.EqualTo(2630.25));
                Assert.That(migrated.relayStars,Is.EqualTo(3));Assert.That(migrated.fluxStars,Is.EqualTo(2));
                Assert.That(migrated.music,Is.False);Assert.That(migrated.sensitivity,Is.EqualTo(1.25f));
                Assert.That(migrated.unlockedSectors,Is.EqualTo(15));Assert.That(migrated.roadStars.Length,Is.EqualTo(6));
                Assert.That(migrated.roadBestDistance,Is.Zero);
            }
            finally{if(System.IO.Directory.Exists(folder))System.IO.Directory.Delete(folder,true);}
        }

        [Test]
        public void RoadMasteryUnlocksCosmeticsWithoutBuyingHandlingPower()
        {
            var p=new SaveData{unlockedSectors=511,roadStars=new int[6],roadBestClean=new int[6]};
            Assert.That(RoadRewards.Owned(p,1),Is.False);Assert.That(RoadRewards.Owned(p,2),Is.False);
            Sectors.Complete(p,Sector.Dockyard,12,12,55);
            Assert.That(RoadRewards.Owned(p,1),Is.True);Assert.That(RoadRewards.Owned(p,2),Is.False);
            long balance=p.energyBalance;Assert.That(Sectors.Complete(p,Sector.Dockyard,12,12,55),Is.Zero);Assert.That(p.energyBalance,Is.EqualTo(balance));
            Sectors.Complete(p,Sector.Foundry,12,12,60);
            Assert.That(Sectors.Complete(p,Sector.Switchyard,12,12,60,1),Is.Zero);
            Sectors.Complete(p,Sector.Switchyard,12,12,60,2);
            Assert.That(RoadRewards.Owned(p,2),Is.True);
            Assert.That(PlayerBody.HalfLength,Is.EqualTo(PlayerController.HalfWidth));
        }
    }
}
