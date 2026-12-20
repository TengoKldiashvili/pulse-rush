using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PulseRush
{
    public sealed class MachineGame:MonoBehaviour
    {
        public MachineState State {get;private set;}=MachineState.Gallery;
        public MachineCourse Course {get;private set;}
        public MachineSession Session {get;private set;}
        public FlowContext Context {get;private set;}=FlowContext.Campaign;
        public string DayKey {get;private set;}="";
        public FlowOutcome Outcome {get;private set;}
        public int RunBest {get;private set;}
        public SaveData Profile=>save.Profile;
        public Camera Camera {get;private set;}
        public MachineUI UI {get;private set;}
        public float Position {get;private set;}
        public float ResumeSeconds {get;private set;}
        public int LastReward {get;private set;}
        public bool FeedbackVisible=>Time.unscaledTime<feedbackUntil;
        public bool WasReplay {get;private set;}
        public bool AwaitingLessonMove=>Lesson&&!lessonActivated;
        public bool Lesson=>!Profile.afterlightGuideLearned&&!replaying;
        const float StepSeconds=1f/120;
        SaveManager save;AudioManager audioManager;MachineVisual visual;
        float accumulator,lastPointer,feedbackUntil;
        public string Feedback {get;private set;}bool dragging,initialized,replaying,lessonActivated;
        bool appFocused=true,appPaused;
        bool background=>appPaused||!appFocused;
        int finger=-1,observedDelivered,observedMissed,observedPerfect,replayIndex;
        MachineState pausedFrom;
        MachineCourse replayCourse;FlowContext replayContext;string replayDay;
        struct Sample {public float time,position;public Sample(float t,float x){time=t;position=x;}}
        readonly List<Sample> recording=new List<Sample>(1800),lastRecording=new List<Sample>(1800);
        void Awake()
        {
            Application.targetFrameRate=60;QualitySettings.antiAliasing=4;
            Screen.sleepTimeout=SleepTimeout.SystemSetting;
#if !UNITY_EDITOR
            Screen.orientation=ScreenOrientation.Portrait;
#endif
            save=GetComponent<SaveManager>();if(!save)save=gameObject.AddComponent<SaveManager>();save.Setup();
            audioManager=GetComponent<AudioManager>();if(!audioManager)audioManager=gameObject.AddComponent<AudioManager>();audioManager.Setup();
            PlatformSupport.AmbientAudio();Preferences();
            var cameraObject=new GameObject("Fixed overhead camera",typeof(Camera),typeof(AudioListener));cameraObject.transform.SetParent(transform,false);
            Camera=cameraObject.GetComponent<Camera>();cameraObject.transform.localPosition=new Vector3(0,0,-15);Camera.orthographic=true;Camera.nearClipPlane=.1f;Camera.farClipPlane=30;
            cameraObject.transform.localPosition=new Vector3(0,-2.0876f,-14.854f);cameraObject.transform.localRotation=Quaternion.Euler(-8,0,0);Camera.allowMSAA=true;
            Camera.backgroundColor=MachineVisual.Ink;Camera.clearFlags=CameraClearFlags.SolidColor;Camera.allowHDR=false;Camera.tag="MainCamera";
            visual=new GameObject("Afterlight garden").AddComponent<MachineVisual>();visual.transform.SetParent(transform,false);visual.Setup(Profile.machineFinish);
            UI=new GameObject("Machine UI").AddComponent<MachineUI>();UI.transform.SetParent(transform,false);
            int selected=MachineCourses.Unlocked(Profile,Profile.lastGarden)?Profile.lastGarden:0;
            Course=MachineCourses.Create(selected);Session=new MachineSession(Course);visual.Load(Course);
            UI.Setup(this);initialized=true;Layout();
        }
        void Layout()
        {float aspect=Screen.width/(float)Mathf.Max(1,Screen.height);Camera.orthographicSize=Mathf.Max(5.8f,3.25f/aspect);}
        void Update()
        {
            if(!initialized)return;Layout();float dt=Mathf.Min(Time.unscaledDeltaTime,.05f);
            if(Input.GetKeyDown(KeyCode.Escape))
            {if(State==MachineState.Playing||State==MachineState.Replay)Pause();else if(State==MachineState.Paused)Resume();else if(UI.ModalOpen)UI.Close();}
            if(ResumeSeconds>0)
            {ResumeSeconds=Mathf.Max(0,ResumeSeconds-dt);if(ResumeSeconds==0){State=pausedFrom;Screen.sleepTimeout=SleepTimeout.NeverSleep;UI.StateChanged();}UI.Refresh();return;}
            if(State==MachineState.Playing||State==MachineState.Replay)
            {
                ReadInput();accumulator+=dt;
                while(accumulator>=StepSeconds&&(State==MachineState.Playing||State==MachineState.Replay))
                {Advance(StepSeconds);accumulator-=StepSeconds;}
            }
            visual.Show(Session,Position,dt,State==MachineState.Complete&&MachineCourses.Stars(Course,Session.Delivered)>0,Profile.reducedEffects);
            audioManager.Tick(dt,State==MachineState.Playing||State==MachineState.Replay,State==MachineState.Paused||background);
            UI.Refresh();
        }
        void ReadInput()
        {
            if(replaying||UI.ModalOpen)return;
            if(Input.touchCount>0)
            {
                for(int i=0;i<Input.touchCount;i++)
                {
                    var touch=Input.GetTouch(i);
                    if(touch.phase==TouchPhase.Began&&!dragging&&!(EventSystem.current&&EventSystem.current.IsPointerOverGameObject(touch.fingerId)))
                    {finger=touch.fingerId;BeginDrag(touch.position.x);}
                    else if(touch.fingerId==finger)
                    {if(touch.phase==TouchPhase.Ended||touch.phase==TouchPhase.Canceled)EndDrag();else if(dragging)DragTo(touch.position.x);}
                }
            }
            else
            {
                if(Input.GetMouseButtonDown(0)&&!(EventSystem.current&&EventSystem.current.IsPointerOverGameObject())){finger=-1;BeginDrag(Input.mousePosition.x);}
                if(Input.GetMouseButton(0)&&dragging)DragTo(Input.mousePosition.x);
                if(Input.GetMouseButtonUp(0))EndDrag();
                if(!dragging){float arrow=(Input.GetKey(KeyCode.RightArrow)?1:0)-(Input.GetKey(KeyCode.LeftArrow)?1:0);if(arrow!=0)Position=Mathf.Clamp(Position+arrow*Time.unscaledDeltaTime*2.6f,-1,1);}
            }
        }
        public void BeginDrag(float screenX)
        {if(State!=MachineState.Playing||ResumeSeconds>0||UI.ModalOpen)return;dragging=true;lastPointer=screenX;}
        public void DragTo(float screenX)
        {
            if(!dragging||State!=MachineState.Playing)return;
            float next=Mathf.Clamp(Position+(screenX-lastPointer)/Mathf.Max(1,Screen.width)*3.5f*Profile.sensitivity,-1,1);
            audioManager.Movement(next-Position);Position=next;lastPointer=screenX;
            visual.UpdatePose(Position);
        }
        public void EndDrag(){dragging=false;finger=-1;}
        // Called by fixed-step gameplay and by the deterministic QA/replay harness.
        public void Advance(float dt)
        {
            if((State!=MachineState.Playing&&State!=MachineState.Replay)||ResumeSeconds>0)return;
            if(!lessonActivated&&!replaying){if((MachineCourses.OpenPorts(Position)&Course.beats[0].ports)!=Course.beats[0].ports)return;lessonActivated=true;}
            if(replaying)
            {while(replayIndex<lastRecording.Count&&lastRecording[replayIndex].time<=Session.Time+.0001f){Position=lastRecording[replayIndex].position;replayIndex++;}}
            else if(recording.Count==0||Mathf.Abs(recording[recording.Count-1].position-Position)>.0001f)
            {if(recording.Count<12000)recording.Add(new Sample(Session.Time,Position));}
            Session.Tick(dt,Position);
            if(Session.Delivered>observedDelivered)
            {audioManager.FlowLight(Session.Chain);audioManager.ContactQuality(true);observedDelivered=Session.Delivered;
                if(Session.Perfect>observedPerfect){Feedback="Perfect · flow "+Session.Chain;feedbackUntil=Time.unscaledTime+.85f;observedPerfect=Session.Perfect;}
                if(!replaying&&Lesson&&Session.Delivered>=6){Profile.afterlightGuideLearned=true;save.MarkDirty();}}
            if(Session.Missed>observedMissed)
            {audioManager.Destroyed();audioManager.ContactQuality(false);observedMissed=Session.Missed;Feedback=MachineUI.PortText(Session.LastLostPorts)+((Session.LastLostPorts&~Session.LastLostOpen)!=0?(Session.LastLostPorts==1||Session.LastLostPorts==2||Session.LastLostPorts==4?" must stay open":" must open together"):" need a brief steady hold");feedbackUntil=Time.unscaledTime+1.2f;}
            if(Session.Finished)Complete();
        }
        public int NextBeat()
        {if(Session==null)return -1;for(int i=0;i<Session.status.Length;i++)if(Session.status[i]==0)return i;return -1;}
        public void Select(int index,int seed=0)
        {
            Context=seed==0?FlowContext.Campaign:FlowContext.Shared;DayKey="";
            Course=MachineCourses.Create(index,seed);Session=new MachineSession(Course);Position=0;visual.Load(Course);
            if(Context==FlowContext.Campaign){Profile.lastGarden=Course.index;save.MarkDirty();}
            visual.Show(Session,Position,0,false,Profile.reducedEffects);UI.Refresh();
        }
        public void StartShared(int stage,int seed)
        {Select(stage,seed);Context=FlowContext.Shared;BeginSelected();}
        public void StartDaily(DateTime utc)
        {Select(FlowProgress.DailyGarden,FlowProgress.DailySeed(utc));Context=FlowContext.Daily;DayKey=FlowProgress.Day(utc);BeginSelected();}
        public void BeginSelected()
        {StartSession(false);}
        void StartSession(bool replay)
        {
            EndDrag();ResumeSeconds=0;accumulator=0;Position=0;observedDelivered=observedMissed=observedPerfect=0;LastReward=0;
            feedbackUntil=0;WasReplay=replay;replaying=replay;lessonActivated=replay||!Lesson;replayIndex=0;Session=new MachineSession(Course);RunBest=FlowProgress.Best(Profile,Course,Context,DayKey);visual.Load(Course);recording.Clear();
            audioManager.ResetRunMusic();audioManager.Ready();State=replay?MachineState.Replay:MachineState.Playing;UI.StateChanged();
            Screen.sleepTimeout=SleepTimeout.NeverSleep;
        }
        void Complete()
        {
            EndDrag();WasReplay=replaying;State=MachineState.Complete;
            if(!replaying)
            {
                Outcome=FlowProgress.Seal(Profile,Session,Context,DayKey);LastReward=Outcome.reward;
                if(Context==FlowContext.Campaign&&MachineCourses.Stars(Course,Session.Delivered)>0)
                {if(Course.index==0)Profile.machineLessonComplete=true;Profile.lastGarden=Math.Min(11,Course.index+1);}
                replayCourse=Course;replayContext=Context;replayDay=DayKey;lastRecording.Clear();lastRecording.AddRange(recording);save.Commit();
            }
            if(MachineCourses.Stars(Course,Session.Delivered)>0)audioManager.Record();else audioManager.Crash();
            Screen.sleepTimeout=SleepTimeout.SystemSetting;UI.StateChanged();
        }
        public void Replay()
        {if(lastRecording.Count==0){UI.Toast("Finish a machine to create a replay.");return;}Course=replayCourse;Context=replayContext;DayKey=replayDay;StartSession(true);}
        public void Pause()
        {
            if(State==MachineState.Paused){if(ResumeSeconds>0){ResumeSeconds=0;UI.StateChanged();}return;}
            if(State!=MachineState.Playing&&State!=MachineState.Replay)return;
            pausedFrom=State;State=MachineState.Paused;EndDrag();ResumeSeconds=0;accumulator=0;audioManager.Suspend();save.Flush();
            Screen.sleepTimeout=SleepTimeout.SystemSetting;UI.StateChanged();
        }
        public void Resume()
        {
            if(State!=MachineState.Paused||background||ResumeSeconds>0)return;
            EndDrag();ResumeSeconds=1.5f;UI.StateChanged();audioManager.Ready();
        }
        public void Gallery()
        {EndDrag();ResumeSeconds=0;replaying=false;State=MachineState.Gallery;Screen.sleepTimeout=SleepTimeout.SystemSetting;Session=new MachineSession(Course);Position=0;visual.Load(Course);UI.StateChanged();}
        public void Finish(int finish)
        {if(!FlowProgress.EquipOrBuy(Profile,finish)){UI.Toast(finish<3?"Earn more mastery to unlock this look.":"You need "+FlowProgress.Price(finish)+" light for this look.");return;}save.Commit();visual.Build(finish);visual.Load(Course);visual.Show(Session,Position,0,false,Profile.reducedEffects);}
        public void Preferences()
        {audioManager.Sound=Profile.sound;audioManager.Music=Profile.music;audioManager.Vibration=Profile.vibration;NeonStyle.Reduced=Profile.reducedEffects;save.MarkDirty();}
        public void Click()=>audioManager.Button();
        void OnApplicationPause(bool paused)
        {if(!initialized)return;appPaused=paused;if(paused){Pause();save.Flush();}}
        void OnApplicationFocus(bool focused)
        {if(!initialized)return;appFocused=focused;if(!focused)Pause();}
        void OnDestroy(){Screen.sleepTimeout=SleepTimeout.SystemSetting;}
    }
}
