#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
namespace PulseRush.Tests
{
 public sealed class MachineFlowTests
 {
  [UnityTest] public IEnumerator CompleteMachineFlowDragPauseMasteryReplaySettingsAndLayouts()
  {
   UnityEditor.PlayModeWindow.SetViewType(UnityEditor.PlayModeWindow.PlayModeViewTypes.GameView);
   UnityEditor.PlayModeWindow.SetCustomRenderingResolution(600,1066,"Machine portrait");
   for(int f=0;f<5;f++)yield return null;
   string clipboardBefore=GUIUtility.systemCopyBuffer;
   string folder=Path.Combine(Path.GetTempPath(),"pulse-machine-flow-"+Guid.NewGuid());
   var root=new GameObject("Isolated living machine");root.SetActive(false);
   var save=root.AddComponent<SaveManager>();typeof(SaveManager).GetField("editorSaveDirectory",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(save,folder);
   var game=root.AddComponent<MachineGame>();root.SetActive(true);yield return null;
   game.enabled=false;
   try
   {
    Assert.That(game.State,Is.EqualTo(MachineState.Gallery));Assert.That(game.Camera.orthographic,Is.True);
    yield return Capture(game,"01-gallery");
    Click(game,"Start machine");Assert.That(game.State,Is.EqualTo(MachineState.Playing));yield return Capture(game,"01b-first-touch");Canvas.ForceUpdateCanvases();Assert.That(game.UI.Canvas.GetComponentInChildren<FlowGestureGraphic>().canvasRenderer.GetMesh().vertexCount,Is.GreaterThan(20));
    var hits=new System.Collections.Generic.List<RaycastResult>();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=game.Camera.WorldToScreenPoint(new Vector3(0,-2.72f,0))},hits);Assert.That(hits,Is.Empty,"The handle must receive drags without an invisible UI shield.");
    game.BeginDrag(200);game.DragTo(260);float expected=60f/Screen.width*3.5f;
    Assert.That(game.Position,Is.EqualTo(expected).Within(.0001f),"Pointer delta must be reflected immediately.");
    game.EndDrag();game.BeginDrag(400);Assert.That(game.Position,Is.EqualTo(expected).Within(.0001f),"Re-grab must not teleport the handle.");
    game.DragTo(200);game.EndDrag();
    Click(game,"Pause");Assert.That(game.State,Is.EqualTo(MachineState.Paused));float paused=game.Session.Time;
    game.Advance(.5f);Assert.That(game.Session.Time,Is.EqualTo(paused));
    yield return Capture(game,"02-pause");
    game.SendMessage("OnApplicationFocus",false);game.SendMessage("OnApplicationPause",true);game.SendMessage("OnApplicationPause",false);game.Resume();Assert.That(game.ResumeSeconds,Is.Zero,"Focus loss must still block resume after the OS unpauses.");game.SendMessage("OnApplicationFocus",true);
    Click(game,"Pause settings");Click(game,"Sound");Assert.That(game.Profile.music,Is.True);Assert.That(game.Profile.sound,Is.False);Click(game,"Sound");Click(game,"More sensitivity");Assert.That(game.Profile.sensitivity,Is.EqualTo(1.1f).Within(.001f));Click(game,"Less sensitivity");Click(game,"Reduced effects");Assert.That(game.Profile.reducedEffects,Is.True);
    yield return Capture(game,"03-settings");Click(game,"Done settings");Click(game,"Resume");Assert.That(game.ResumeSeconds,Is.GreaterThan(0));
    game.enabled=true;for(int f=0;f<300&&game.State!=MachineState.Playing;f++)yield return null;game.enabled=false;
    Assert.That(game.State,Is.EqualTo(MachineState.Playing));Assert.That(Screen.sleepTimeout,Is.EqualTo(SleepTimeout.NeverSleep));
    game.BeginSelected();
    // Drive the actual drag controller with finite-speed pointer changes and visible packets only.
    game.BeginDrag(300);float pointer=300;int loops=0;bool captured=false;
    while(game.State==MachineState.Playing&&loops++<15000)
    {
     int next=game.NextBeat();
     if(next>=0&&game.Course.beats[next].time-game.Session.Time<=MachineCourses.PreviewSeconds)
     {float desired=PreviewPose(game,next);float target=Mathf.MoveTowards(game.Position,desired,1f/120);pointer+=(target-game.Position)*Screen.width/3.5f/game.Profile.sensitivity;game.DragTo(pointer);}
     game.Advance(1f/120);
     if(!captured&&game.Session.Delivered>=6){yield return Capture(game,"04-playing");captured=true;}
    }
    Assert.That(game.State,Is.EqualTo(MachineState.Complete));Assert.That(game.Session.Delivered,Is.EqualTo(game.Course.Total));Assert.That(game.Profile.machineStars[0],Is.EqualTo(3));Assert.That(game.Profile.machineLessonComplete,Is.True);Assert.That(game.Profile.afterlightGuideLearned,Is.True);
    Assert.That(new SaveStore(folder).Load().machineStars[0],Is.EqualTo(3));long bank=game.Profile.energyBalance;int runs=game.Profile.machineRuns;int recordedScore=game.Session.Score;
    yield return Capture(game,"05-complete");Click(game,"Settings");Click(game,"Done settings");Click(game,"Replay");Assert.That(game.State,Is.EqualTo(MachineState.Replay));
    loops=0;while(game.State==MachineState.Replay&&loops++<15000)game.Advance(1f/120);
    Assert.That(game.Session.Delivered,Is.EqualTo(game.Course.Total));Assert.That(game.Session.Score,Is.EqualTo(recordedScore));Assert.That(game.Profile.energyBalance,Is.EqualTo(bank));Assert.That(game.Profile.machineRuns,Is.EqualTo(runs));
    game.Gallery();Click(game,"Collection");yield return Capture(game,"06-collection");Click(game,"Machine 2");Assert.That(game.Course.index,Is.EqualTo(1));
    game.UI.OpenChallenge();GUIUtility.systemCopyBuffer=MachineCourses.Code(8,1299);Click(game,"Paste code");Assert.That(game.Course.index,Is.EqualTo(8));Assert.That(game.Course.seed,Is.EqualTo(1299));
    // A hard sequence passes through the same physical controller; paused re-grab remains safe.
    game.BeginDrag(300);pointer=300;loops=0;captured=false;
    while(game.State==MachineState.Playing&&loops++<15000)
    {int next=game.NextBeat();if(next>=0){float target=Mathf.MoveTowards(game.Position,PreviewPose(game,next),1f/120);pointer+=(target-game.Position)*Screen.width/3.5f;game.DragTo(pointer);}game.Advance(1f/120);if(!captured&&game.Session.Time>20){yield return Capture(game,"07-chamber");captured=true;}}
    Assert.That(game.Session.Delivered,Is.EqualTo(game.Course.Total));Assert.That(game.Context,Is.EqualTo(FlowContext.Shared));Assert.That(game.Profile.machineStars[8],Is.Zero,"A shared challenge must not advance the campaign.");
    game.Select(1);game.BeginSelected();game.BeginDrag(300);pointer=300;loops=0;
    while(game.State==MachineState.Playing&&loops++<15000){int next=game.NextBeat();if(next>=0){float target=Mathf.MoveTowards(game.Position,PreviewPose(game,next),1f/120);pointer+=(target-game.Position)*Screen.width/3.5f;game.DragTo(pointer);}game.Advance(1f/120);}
    Assert.That(game.Profile.machineStars[1],Is.EqualTo(3));game.Select(2);game.BeginSelected();game.BeginDrag(300);pointer=300;loops=0;
    while(game.State==MachineState.Playing&&loops++<15000){int next=game.NextBeat();if(next>=0){float target=Mathf.MoveTowards(game.Position,PreviewPose(game,next),1f/120);pointer+=(target-game.Position)*Screen.width/3.5f;game.DragTo(pointer);}game.Advance(1f/120);}
    Assert.That(MachineCourses.TotalStars(game.Profile),Is.GreaterThanOrEqualTo(9));
    game.Gallery();game.UI.OpenCollection();Click(game,"Looks");Click(game,"Finish 1");Assert.That(game.Profile.machineFinish,Is.EqualTo(1));save.Flush();Assert.That(new SaveStore(folder).Load().machineFinish,Is.EqualTo(1));yield return Capture(game,"06b-finish-unlocked");game.UI.Close();
    // A daily result is persistent and does not create campaign mastery.
    game.StartDaily(new DateTime(2026,11,20,12,0,0,DateTimeKind.Utc));game.BeginDrag(300);pointer=300;loops=0;
    while(game.State==MachineState.Playing&&loops++<15000){int next=game.NextBeat();if(next>=0){float target=Mathf.MoveTowards(game.Position,PreviewPose(game,next),1f/120);pointer+=(target-game.Position)*Screen.width/3.5f;game.DragTo(pointer);}game.Advance(1f/120);}
    Assert.That(game.Context,Is.EqualTo(FlowContext.Daily));Assert.That(game.Profile.machineStars[FlowProgress.DailyGarden],Is.Zero);Assert.That(FlowProgress.Best(new SaveStore(folder).Load(),game.Course,game.Context,game.DayKey),Is.EqualTo(game.Session.Score));yield return Capture(game,"10-daily-record");
    game.Select(11,314);game.BeginSelected();game.BeginDrag(300);pointer=300;loops=0;captured=false;
    while(game.State==MachineState.Playing&&loops++<15000){int next=game.NextBeat();if(next>=0){float target=Mathf.MoveTowards(game.Position,PreviewPose(game,next),1f/120);pointer+=(target-game.Position)*Screen.width/3.5f;game.DragTo(pointer);}game.Advance(1f/120);if(!captured&&game.Session.Time>20){yield return Capture(game,"12-aurora");captured=true;}}
    Assert.That(game.Session.Delivered,Is.EqualTo(game.Course.Total),"The last garden must remain reachable through the actual finite-speed drag controller.");
    yield return Capture(game,"12b-aurora-complete");
    game.Gallery();game.UI.OpenLooks();game.Profile.energyBalance=500;Click(game,"Finish 3");Assert.That(game.Profile.machineFinish,Is.EqualTo(3));Assert.That(game.Profile.energyBalance,Is.EqualTo(260));Click(game,"Finish 3");Assert.That(game.Profile.energyBalance,Is.EqualTo(260));yield return Capture(game,"11-looks");foreach(var icon in game.UI.Canvas.GetComponentsInChildren<FlowBloomGraphic>())Assert.That(icon.canvasRenderer.GetMesh().vertexCount,Is.GreaterThan(100));game.UI.Close();
    // All travelling lights share at most two actual meshes for the chosen colour.
    var world=game.GetComponentInChildren<MachineVisual>();var lights=world.GetComponentsInChildren<MeshFilter>(true).Where(m=>m.transform.parent.name=="Travelling light"&&m.sharedMesh!=null).ToArray();Assert.That(lights.Length,Is.GreaterThan(12));Assert.That(lights.Select(m=>m.sharedMesh).Distinct().Count(),Is.LessThanOrEqualTo(2));
    int uniqueVertices=lights.Select(m=>m.sharedMesh).Distinct().Sum(m=>m.vertexCount);int referencedVertices=lights.Sum(m=>m.sharedMesh.vertexCount);
    Debug.Log("Afterlight shared geometry: "+lights.Length+" light objects, "+lights.Select(m=>m.sharedMesh).Distinct().Count()+" unique meshes, "+uniqueVertices+" unique vertices versus "+referencedVertices+" vertex references.");
    Assert.That(referencedVertices,Is.GreaterThan(uniqueVertices*5));
    var notes=(AudioClip[])typeof(AudioManager).GetField("flowNotes",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(root.GetComponent<AudioManager>());Assert.That(notes.Length,Is.EqualTo(5));
    foreach(var note in notes){var samples=new float[note.samples];note.GetData(samples,0);Assert.That(samples.All(n=>!float.IsNaN(n)&&!float.IsInfinity(n)&&Mathf.Abs(n)<.5f),Is.True);}
    int countBefore=lights.Length;world.Load(game.Course);Assert.That(world.GetComponentsInChildren<MeshFilter>(true).Count(m=>m.transform.parent.name=="Travelling light"&&m.sharedMesh!=null),Is.EqualTo(countBefore));
    game.Select(2);game.BeginSelected();loops=0;while(game.State==MachineState.Playing&&loops++<15000)game.Advance(1f/120);
    Assert.That(game.Session.Missed,Is.GreaterThan(0));Assert.That(game.Session.Time,Is.LessThan(game.Course.Duration));yield return Capture(game,"09-retry");
    game.Gallery();
    foreach(var size in new[]{new Vector2Int(360,640),new Vector2Int(540,1200),new Vector2Int(768,1024)})
    {
     UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)size.x,(uint)size.y,"Machine layout");for(int f=0;f<5;f++)yield return null;
     game.SendMessage("Layout");game.UI.Refresh();Canvas.ForceUpdateCanvases();
     Assert.That(game.Camera.WorldToViewportPoint(new Vector3(2.8f,0,0)).x,Is.LessThan(1));Assert.That(game.Camera.WorldToViewportPoint(new Vector3(-2.8f,0,0)).x,Is.GreaterThan(0));
     yield return Capture(game,"08-layout-"+size.x+"x"+size.y);
    }
    game.BeginSelected();game.SendMessage("OnApplicationFocus",false);Assert.That(game.State,Is.EqualTo(MachineState.Paused));game.Resume();Assert.That(game.ResumeSeconds,Is.Zero);game.SendMessage("OnApplicationFocus",true);game.Resume();Assert.That(game.ResumeSeconds,Is.GreaterThan(0));game.SendMessage("OnApplicationFocus",false);Assert.That(game.ResumeSeconds,Is.Zero,"Losing focus during READY must cancel resuming.");Assert.That(game.State,Is.EqualTo(MachineState.Paused));game.SendMessage("OnApplicationFocus",true);Click(game,"Close dialog");Assert.That(game.ResumeSeconds,Is.GreaterThan(0),"Closing the pause card should resume through READY.");yield return Capture(game,"02b-ready");
   }
   finally {GUIUtility.systemCopyBuffer=clipboardBefore;UnityEngine.Object.Destroy(root);}
   yield return null;if(Directory.Exists(folder))Directory.Delete(folder,true);
  }
  static float PreviewPose(MachineGame game,int next)
  {int mask=game.Course.beats[next].ports;if(game.Course.beats[next].Count==1&&next+1<game.Course.beats.Length&&game.Course.beats[next+1].time-game.Session.Time<=MachineCourses.PreviewSeconds){int pair=game.Course.beats[next+1].ports;if((pair&mask)==mask)return MachineCourses.PoseFor(pair);}return MachineCourses.PoseFor(mask);}
  static void Click(MachineGame game,string name)
  {var button=game.UI.Canvas.GetComponentsInChildren<Button>().Single(b=>b.name==name);Assert.That(button.interactable,Is.True,name);ExecuteEvents.Execute(button.gameObject,new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left},ExecuteEvents.pointerClickHandler);}
  static IEnumerator Capture(MachineGame game,string name)
  {
   game.GetComponentInChildren<MachineVisual>().Show(game.Session,game.Position,0,game.State==MachineState.Complete&&MachineCourses.Stars(game.Course,game.Session.Delivered)>0,game.Profile.reducedEffects);game.UI.Refresh();Canvas.ForceUpdateCanvases();yield return null;
   if(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PULSE_RUSH_QA_CAPTURE")))yield break;
   string directory=Environment.GetEnvironmentVariable("PULSE_RUSH_QA_CAPTURE");Directory.CreateDirectory(directory);
   var camera=game.Camera;var canvas=game.UI.Canvas;var previous=camera.targetTexture;var active=RenderTexture.active;
   int width=Screen.width,height=Screen.height;
   var scene=RenderTexture.GetTemporary(new RenderTextureDescriptor(width,height,RenderTextureFormat.ARGB32,24){msaaSamples=4});
   var target=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
   var texture=new Texture2D(width,height,TextureFormat.RGB24,false);
   var uiObject=new GameObject("QA UI camera",typeof(Camera));var ui=uiObject.GetComponent<Camera>();ui.enabled=false;ui.clearFlags=CameraClearFlags.Nothing;ui.cullingMask=1<<5;ui.targetTexture=target;
   var children=canvas.GetComponentsInChildren<Transform>(true);var layers=children.Select(c=>c.gameObject.layer).ToArray();
   try
   {
    camera.targetTexture=scene;camera.Render();Graphics.Blit(scene,target);
    foreach(var child in children)child.gameObject.layer=5;
    canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=ui;canvas.planeDistance=1;Canvas.ForceUpdateCanvases();ui.Render();
    RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,width,height),0,0);texture.Apply();File.WriteAllBytes(Path.Combine(directory,name+".png"),texture.EncodeToPNG());
   }
   finally
   {
    for(int i=0;i<children.Length;i++)if(children[i])children[i].gameObject.layer=layers[i];
    canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.worldCamera=null;camera.targetTexture=previous;RenderTexture.active=active;
    RenderTexture.ReleaseTemporary(scene);RenderTexture.ReleaseTemporary(target);UnityEngine.Object.Destroy(texture);UnityEngine.Object.Destroy(uiObject);Canvas.ForceUpdateCanvases();
   }

  }
 }
}
#endif
