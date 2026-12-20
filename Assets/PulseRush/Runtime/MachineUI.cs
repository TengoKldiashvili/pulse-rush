using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace PulseRush
{
    public sealed class MachineUI:MonoBehaviour
    {
        MachineGame game;
        Canvas canvas;RectTransform safe,main,overlay,hud,bottom,header;
        Font body,display;
        Text energy,title,subtitle,progress,hint,toast,queue,loss;
        Text resumeLabel,flowScore,flowChain;bool pauseDialog;
        RectTransform cueRow,gesture;
        readonly Text[] cuePorts=new Text[3],cueTimers=new Text[3];
        readonly Image[] cueBars=new Image[3],cuePanels=new Image[3];
        Text[] portNames=new Text[3];
        GameObject menu;
        float toastUntil;
        public bool ModalOpen { get {if(!overlay)return false;for(int i=0;i<overlay.childCount;i++)if(overlay.GetChild(i).gameObject.activeSelf)return true;return false;} }
        public Canvas Canvas=>canvas;
        public void Setup(MachineGame owner)
        {
            game=owner;body=Resources.Load<Font>("Barlow-Medium");display=Resources.Load<Font>("Barlow-Medium");
            if(!body)body=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");if(!display)display=body;
            var go=new GameObject("Machine Interface",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));go.transform.SetParent(transform,false);
            canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=20;
            var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(600,1066);scaler.matchWidthOrHeight=.5f;
            safe=Full(go.transform,"Safe area");main=Full(safe,"Main interface");overlay=Full(safe,"Modal layer");
            if(!EventSystem.current){var ev=new GameObject("Machine Event System",typeof(EventSystem),typeof(StandaloneInputModule));ev.transform.SetParent(transform,false);}
            header=Frame(main,"Header",new Vector2(0,-50),new Vector2(540,70),new Vector2(.5f,1));
            title=Label(header,"PULSE",32,MachineVisual.Hot,new Vector2(-178,9),new Vector2(180,42),true);title.alignment=TextAnchor.MiddleLeft;
            subtitle=Label(header,"AFTERLIGHT",13,Muted,new Vector2(-168,-20),new Vector2(200,26));subtitle.alignment=TextAnchor.MiddleLeft;
            energy=Label(header,"",18,MachineVisual.Hot,new Vector2(137,0),new Vector2(120,44));
            Button(header,"Settings",new Vector2(238,0),new Vector2(60,60),Panel,()=>OpenSettings(),"=",30);
            hud=Frame(main,"Playing HUD",new Vector2(0,-54),new Vector2(540,82),new Vector2(.5f,1));
            progress=Label(hud,"",27,MachineVisual.Hot,new Vector2(-180,10),new Vector2(180,45),true);progress.alignment=TextAnchor.MiddleLeft;
            Label(hud,"LIGHT / GOAL",12,Muted,new Vector2(-181,-20),new Vector2(180,24)).alignment=TextAnchor.MiddleLeft;
            var pauseButton=Button(hud,"Pause",new Vector2(238,0),new Vector2(60,60),Panel,game.Pause,"",22);
            for(int i=0;i<2;i++)Tile((RectTransform)pauseButton.transform,new Vector2(i==0?-6:6,0),new Vector2(4,21),MachineVisual.Hot,1);
            loss=Label(hud,"",16,Muted,Vector2.zero,new Vector2(230,40));loss.gameObject.SetActive(false);
            flowScore=Label(hud,"0",27,MachineVisual.Hot,new Vector2(10,11),new Vector2(210,38),true);
            flowChain=Label(hud,"FLOW",12,Muted,new Vector2(10,-20),new Vector2(210,24));
            bottom=Frame(main,"Caption",new Vector2(0,56),new Vector2(530,58),new Vector2(.5f,0));
            hint=Label(bottom,"",19,MachineVisual.Hot,Vector2.zero,new Vector2(520,54));
            queue=Label(main,"",17,Muted,new Vector2(0,-124),new Vector2(540,40),false,new Vector2(.5f,1));
            cueRow=Frame(main,"Upcoming patterns",new Vector2(0,-130),new Vector2(500,64),new Vector2(.5f,1));
            for(int i=0;i<3;i++)
            {
                var card=Tile(cueRow,new Vector2((i-1)*166,0),new Vector2(154,62),Panel,16);cuePanels[i]=card.GetComponent<Image>();
                cuePorts[i]=Label(card,"",19,MachineVisual.Hot,new Vector2(0,9),new Vector2(145,27));
                cueTimers[i]=Label(card,"",12,Muted,new Vector2(0,-14),new Vector2(145,22));
                cueBars[i]=Tile(card,new Vector2(0,-27),new Vector2(134,2),MachineVisual.Blue,1).GetComponent<Image>();
            }
            gesture=Frame(main,"First-touch gesture",Vector2.zero,new Vector2(190,48));gesture.gameObject.AddComponent<FlowGestureGraphic>().raycastTarget=false;
            for(int p=0;p<3;p++)portNames[p]=Label(main,((char)('A'+p)).ToString(),17,Muted,Vector2.zero,new Vector2(60,26),true);
            menu=Frame(main,"Gallery actions",new Vector2(0,118),new Vector2(540,150),new Vector2(.5f,0)).gameObject;
            Button((RectTransform)menu.transform,"Start machine",new Vector2(0,35),new Vector2(360,70),MachineVisual.Blue,()=>game.BeginSelected(),"Begin flow",23);
            Button((RectTransform)menu.transform,"Collection",new Vector2(-102,-45),new Vector2(190,54),Panel,OpenCollection,"Collection",17);
            Button((RectTransform)menu.transform,"Challenge",new Vector2(102,-45),new Vector2(190,54),Panel,OpenChallenge,"Challenge",17);
            toast=Label(safe,"",18,MachineVisual.Hot,new Vector2(0,24),new Vector2(540,42),false,new Vector2(.5f,0));
            StateChanged();
        }
        static Color Panel=>new Color32(19,42,54,215);
        static Color Muted=>new Color32(128,165,177,255);
        void ClearOverlay(){pauseDialog=false;resumeLabel=null;for(int i=overlay.childCount-1;i>=0;i--){var go=overlay.GetChild(i).gameObject;go.SetActive(false);Destroy(go);}}
        public void StateChanged()
        {
            ClearOverlay();bool playing=game.State==MachineState.Playing||game.State==MachineState.Replay;
            header.gameObject.SetActive(!playing&&game.State!=MachineState.Paused);
            hud.gameObject.SetActive(playing||game.State==MachineState.Paused);
            menu.SetActive(game.State==MachineState.Gallery);
            queue.gameObject.SetActive(game.State==MachineState.Gallery);
            cueRow.gameObject.SetActive(playing||game.State==MachineState.Paused);
            bottom.gameObject.SetActive(playing);
            if(game.State==MachineState.Paused){if(game.ResumeSeconds>0)ShowReady();else ShowPause();}
            if(game.State==MachineState.Complete)ShowResult();
        }
        public void Refresh()
        {
            Rect area=Screen.safeArea;
            safe.anchorMin=new Vector2(area.xMin/Screen.width,area.yMin/Screen.height);safe.anchorMax=new Vector2(area.xMax/Screen.width,area.yMax/Screen.height);
            energy.text=Compact(game.Profile.energyBalance)+" light";
            bool gallery=game.State==MachineState.Gallery;
            title.text=gallery?"PULSE":"PULSE / "+(game.Course.index+1).ToString("D2");
            subtitle.text="AFTERLIGHT";
            progress.text=game.Session==null?"0 / 0":game.Session.Delivered+" / "+game.Course.Target;
            flowScore.text=game.Session==null?"0":game.Session.Score.ToString("N0");
            flowChain.text=game.Session==null?"FLOW":(game.Context==FlowContext.Daily?"DAILY / ":game.Context==FlowContext.Shared?"SHARED / ":"")+"FLOW "+game.Session.Chain+" / BEST "+game.Session.BestChain;
            gesture.gameObject.SetActive(game.AwaitingLessonMove&&game.State==MachineState.Playing&&game.ResumeSeconds<=0);
            if(gesture.gameObject.activeSelf)
            {Vector2 local;RectTransformUtility.ScreenPointToLocalPointInRectangle(main,game.Camera.WorldToScreenPoint(new Vector3(0,-2.72f,0)),null,out local);gesture.anchoredPosition=local+new Vector2(-40,60);float firstPose=MachineCourses.PoseFor(game.Course.beats[0].ports);gesture.GetComponent<FlowGestureGraphic>().Direction=Math.Sign(firstPose);gesture.localScale=new Vector3(firstPose>0?-1:1,1,1);}
            if(Time.unscaledTime>toastUntil)toast.text="";
            if(game.State==MachineState.Playing||game.State==MachineState.Replay)
            {
                int next=game.NextBeat();
                if(next>=0)
                {
                    var beat=game.Course.beats[next];float until=beat.time+beat.lockSeconds-game.Session.Time;
                    string ports=PortText(beat.ports);
                    hint.text=game.Lesson?ports+"  /  "+(MachineCourses.PoseFor(beat.ports)<-.3f?"Move left":MachineCourses.PoseFor(beat.ports)>.3f?"Move right":"Stay centred"):
                        until<=0?ports+"  /  "+(game.Session.Time<beat.time+beat.lockSeconds?"Light is waiting":"Open the path"):beat.lockSeconds>0&&game.Session.Time>=beat.time?"Light is waiting · prepare the paths":"One touch · three living paths";
                    if(!game.Lesson&&beat.Count==1&&game.Course.index>=4)hint.text="One open path can prepare the next pair";
                    if(game.AwaitingLessonMove){float pose=MachineCourses.PoseFor(beat.ports);hint.text=ports+" · "+(pose<-.3f?"Slide left":pose>.3f?"Slide right":"Stay in the centre");}
                    if(game.FeedbackVisible)hint.text=game.Feedback;
                    int shown=0;
                    for(int i=next;i<game.Course.beats.Length&&shown<3;i++)if(game.Session.status[i]==0)
                    {
                        var beatCue=game.Course.beats[i];float seconds=beatCue.time+beatCue.lockSeconds-game.Session.Time;
                        bool holding=game.Session.Time>=beatCue.time&&seconds>0&&beatCue.lockSeconds>0;
                        cuePorts[shown].text=PortText(beatCue.ports);
                        cueTimers[shown].text=seconds<=0?(beatCue.Count>1?"Open together":"Open path"):holding?"Holding":seconds.ToString("0.0")+"s";
                        cueBars[shown].rectTransform.sizeDelta=new Vector2(134*Mathf.Clamp01(1-seconds/MachineCourses.PreviewSeconds),2);
                        cuePanels[shown].color=shown==0?new Color(.09f,.23f,.28f,.92f):Panel;
                        cuePorts[shown].transform.parent.gameObject.SetActive(true);shown++;
                    }
                    for(int i=shown;i<3;i++)cuePorts[i].transform.parent.gameObject.SetActive(false);
                }
                else {hint.text="Light is reaching the bloom";for(int i=0;i<3;i++)cuePorts[i].transform.parent.gameObject.SetActive(false);}
            }
            else if(gallery){hint.text=game.Course.subtitle;queue.text=(game.Context==FlowContext.Daily?"Daily garden":game.Context==FlowContext.Shared?"Shared challenge":Chapter(game.Course.index))+"  /  "+(game.Course.index+1).ToString("D2")+"\nBest "+FlowProgress.Best(game.Profile,game.Course,game.Context,game.DayKey).ToString("N0");}
            if(game.ResumeSeconds>0){hint.text="READY  "+Mathf.CeilToInt(game.ResumeSeconds);if(resumeLabel)resumeLabel.text="READY\n"+Mathf.CeilToInt(game.ResumeSeconds);}
            if(game.Camera)for(int p=0;p<3;p++)
            {
                var screen=game.Camera.WorldToScreenPoint(new Vector3((p-1)*1.65f-.34f,.42f,0));Vector2 local;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(main,screen,null,out local);portNames[p].rectTransform.anchoredPosition=local;
                portNames[p].color=(MachineCourses.OpenPorts(game.Position)&(1<<p))!=0?MachineVisual.Hot:Muted;
            }
        }
        public static string PortText(int mask)
        {string s="";for(int i=0;i<3;i++)if((mask&(1<<i))!=0)s+=(s.Length==0?"":"+")+((char)('A'+i));return s;}
        RectTransform Dialog(string titleText,string detail,float height=710)
        {
            ClearOverlay();Tile(overlay,Vector2.zero,new Vector2(2000,3000),new Color(0.015f,.025f,.06f,.88f),0).GetComponent<Image>().raycastTarget=true;
            var panel=Tile(overlay,Vector2.zero,new Vector2(552,height),new Color32(12,29,41,250),26);
            panel.gameObject.AddComponent<MachinePanelMotion>();
            Label(panel,titleText,35,MachineVisual.Hot,new Vector2(-18,height*.5f-62),new Vector2(452,50),true);
            if(detail.Length>0)Label(panel,detail,18,Muted,new Vector2(0,height*.5f-112),new Vector2(490,52));
            Button(panel,"Close dialog",new Vector2(231,height*.5f-43),new Vector2(54,54),Panel,Close,"x",23);
            return panel;
        }
        public void Close(){if(game.State==MachineState.Paused){if(pauseDialog)game.Resume();else ShowPause();return;}if(game.State==MachineState.Complete){StateChanged();return;}ClearOverlay();}
        public void OpenCollection()
        {
            var panel=Dialog("Your constellations",MachineCourses.TotalStars(game.Profile)+" / 36 MASTERY  ·  "+game.Profile.machineRuns+" ATTEMPTS",840);
            for(int i=0;i<MachineCourses.Count;i++)
            {
                int index=i;var course=MachineCourses.Create(i);bool open=MachineCourses.Unlocked(game.Profile,i);
                Vector2 at=new Vector2((i%3-1)*172,194-(i/3)*119);
                var button=Button(panel,"Machine "+(i+1),at,new Vector2(158,107),open?Panel:new Color32(12,25,36,220),()=>{game.Select(index);ClearOverlay();},"",19);
                button.interactable=open;
                var badge=Frame(button.transform,"Garden miniature",new Vector2(-44,21),new Vector2(38,38));var bloom=badge.gameObject.AddComponent<FlowBloomGraphic>();bloom.raycastTarget=false;bloom.Fill=game.Profile.machineStars[i]/3f;bloom.Accent=MachineVisual.Blue;
                Label((RectTransform)button.transform,(i+1).ToString("D2"),24,open?MachineVisual.Hot:Muted,new Vector2(20,22),new Vector2(80,38),true);
                Label((RectTransform)button.transform,course.title,13,open?MachineVisual.Hot:Muted,new Vector2(0,-8),new Vector2(150,22));
                Label((RectTransform)button.transform,open?game.Profile.machineStars[i]+" / 3":"LOCKED",12,Muted,new Vector2(0,-33),new Vector2(130,24));
            }
            Label(panel,"Restore a garden to discover the next.\nGuide every light for perfect mastery.",17,Muted,new Vector2(0,-270),new Vector2(490,55));
            Button(panel,"Looks",new Vector2(0,-345),new Vector2(486,60),MachineVisual.Blue,OpenLooks,"Looks / "+game.Profile.energyBalance.ToString("N0")+" light",19);
        }
        public void OpenLooks()
        {
            var panel=Dialog("Make the light yours",game.Profile.energyBalance.ToString("N0")+" light · colours only",790);
            for(int i=0;i<5;i++)
            {
                int look=i;bool owned=FlowProgress.Owns(game.Profile,i);float x=i%2==0?-126:126,y=190-i/2*155;
                var button=Button(panel,"Finish "+i,new Vector2(x,y),new Vector2(238,140),Panel,()=>{game.Finish(look);OpenLooks();},"",18);
                var badge=Frame(button.transform,"Look preview",new Vector2(-69,0),new Vector2(63,63));var mark=badge.gameObject.AddComponent<FlowBloomGraphic>();mark.raycastTarget=false;mark.Accent=MachineVisual.LookColor(i);
                Label((RectTransform)button.transform,FlowProgress.LookNames[i],18,MachineVisual.Hot,new Vector2(40,22),new Vector2(140,32));
                string detail=game.Profile.machineFinish==i?"Equipped":owned?"Tap to equip":i<3?(i*9)+" mastery":"Buy / "+FlowProgress.Price(i)+" light";
                Label((RectTransform)button.transform,detail,13,Muted,new Vector2(40,-18),new Vector2(140,40));
            }
            Label(panel,"Earn light through play.\nEvery look plays by the same rules.",16,Muted,new Vector2(126,-130),new Vector2(226,100));
            Button(panel,"Looks back",new Vector2(0,-325),new Vector2(480,60),MachineVisual.Blue,OpenCollection,"Back to gardens",20);
        }
        void ShowPause()
        {
            var panel=Dialog("Take a breath","Your flow is safely paused.",510);
            Button(panel,"Resume",new Vector2(0,55),new Vector2(474,70),MachineVisual.Blue,game.Resume,"CONTINUE",24);
            Button(panel,"Pause settings",new Vector2(0,-30),new Vector2(474,62),Panel,OpenSettings,"SETTINGS",20);
            Button(panel,"Leave machine",new Vector2(0,-112),new Vector2(474,62),Panel,game.Gallery,"Collection",20);pauseDialog=true;
        }
        void ShowReady()
        {
            Tile(overlay,Vector2.zero,new Vector2(2000,3000),new Color(.015f,.025f,.06f,.75f),0).GetComponent<Image>().raycastTarget=true;
            var panel=Tile(overlay,Vector2.zero,new Vector2(340,220),Panel,24);
            resumeLabel=Label(panel,"READY",42,MachineVisual.Hot,Vector2.zero,new Vector2(300,150),true);
        }
        void ShowResult()
        {
            int stars=MachineCourses.Stars(game.Course,game.Session.Delivered);bool campaign=game.Context==FlowContext.Campaign;
            var panel=Frame(overlay,"Result actions",new Vector2(0,127),new Vector2(540,220),new Vector2(.5f,0));
            Label(overlay,stars>0?(game.Context==FlowContext.Daily?"Daily garden restored":game.Context==FlowContext.Shared?"Shared flow restored":"Garden restored"):"One more try",23,MachineVisual.Hot,new Vector2(0,-105),new Vector2(540,34),true,new Vector2(.5f,1));
            Label(overlay,game.Session.Score.ToString("N0"),38,MachineVisual.Blue,new Vector2(0,-143),new Vector2(500,48),true,new Vector2(.5f,1));
            Label(overlay,stars==0?game.Session.Delivered+" / "+game.Course.Target+" needed · "+game.Session.Missed+" lost":game.Session.Delivered+" / "+game.Course.Total+" guided  ·  "+game.Session.Perfect+" perfect"+(campaign?"  ·  "+stars+" / 3 mastery":""),14,Muted,new Vector2(0,-180),new Vector2(550,28),false,new Vector2(.5f,1));
            string record=game.WasReplay?"Replay · no rewards":(game.Outcome.personalBest?"New personal best":"Best "+game.RunBest.ToString("N0"))+"  ·  +"+game.LastReward+" light";
            Label(overlay,record,13,MachineVisual.Hot,new Vector2(0,-205),new Vector2(550,25),false,new Vector2(.5f,1));
            string primary=!campaign?"Beat your best":stars>0?(game.Course.index<11?"Next garden":"Collection"):"Try again";
            Button(panel,"Next machine",new Vector2(0,75),new Vector2(524,66),MachineVisual.Blue,()=>{if(campaign&&stars>0&&game.Course.index<11){game.Select(game.Course.index+1);game.BeginSelected();}else if(campaign&&stars>0)game.Gallery();else game.BeginSelected();},primary,23);
            Button(panel,"Retry",new Vector2(-136,0),new Vector2(252,58),Panel,game.BeginSelected,stars<3?"Perfect it":"Play again",19);
            Button(panel,"Replay",new Vector2(136,0),new Vector2(252,58),Panel,game.Replay,"Watch replay",19);
            Button(panel,"Result collection",new Vector2(-136,-68),new Vector2(252,58),Panel,game.Gallery,"Collection",19);
            Button(panel,"Share challenge",new Vector2(136,-68),new Vector2(252,58),Panel,()=>{GUIUtility.systemCopyBuffer=FlowProgress.Share(game.Session);Toast("Your result and challenge copied.");},"Copy result",18);
        }
        public void OpenSettings()
        {
            if(game.State==MachineState.Playing||game.State==MachineState.Replay)game.Pause();
            var panel=Dialog("Make it yours","Choose how your garden feels.",870);
            Setting(panel,"Sound",190,game.Profile.sound,()=>{game.Profile.sound=!game.Profile.sound;game.Preferences();OpenSettings();});
            Setting(panel,"Ambient music",110,game.Profile.music,()=>{game.Profile.music=!game.Profile.music;game.Preferences();OpenSettings();});
            Setting(panel,"Haptics",30,game.Profile.vibration,()=>{game.Profile.vibration=!game.Profile.vibration;game.Preferences();OpenSettings();});
            Setting(panel,"Reduced effects",-50,game.Profile.reducedEffects,()=>{game.Profile.reducedEffects=!game.Profile.reducedEffects;game.Preferences();OpenSettings();});
            Label(panel,"DRAG SENSITIVITY",16,Muted,new Vector2(0,-126),new Vector2(300,30));
            Button(panel,"Less sensitivity",new Vector2(-163,-176),new Vector2(94,60),Panel,()=>Sensitivity(-.1f),"-",28);
            Label(panel,game.Profile.sensitivity.ToString("0.00")+" x",23,MachineVisual.Hot,new Vector2(0,-176),new Vector2(180,45),true);
            Button(panel,"More sensitivity",new Vector2(163,-176),new Vector2(94,60),Panel,()=>Sensitivity(.1f),"+",28);
            Label(panel,"Direct movement. Lift and re-grab anywhere.\nA still camera. No flashing backgrounds.",17,Muted,new Vector2(0,-253),new Vector2(490,64));
            Button(panel,"Earlier records",new Vector2(0,-308),new Vector2(478,55),Panel,OpenHistory,"EARLIER RECORDS",18);
            Button(panel,"Done settings",new Vector2(0,-380),new Vector2(478,58),MachineVisual.Blue,Close,"DONE",21);
        }
        void OpenHistory()
        {
            var p=game.Profile;var panel=Dialog("YOUR EARLIER RECORDS","Previous journeys stay with your profile.",600);
            Label(panel,"ROAD  /  "+p.roadBestDistance.ToString("N0")+" m\nPURE  /  "+p.pureBestDistance.ToString("N0")+" m\nHISTORICAL DISTANCE  /  "+p.bestDistance.ToString("N0")+" m\nENERGY RECORD  /  "+p.energyBestScore+"\nLEGACY SCORE  /  "+Math.Max(p.bestScore,p.legacyRelayBestScore),23,MachineVisual.Hot,new Vector2(0,-15),new Vector2(490,250),true);
            Button(panel,"History back",new Vector2(0,-219),new Vector2(478,60),MachineVisual.Blue,OpenSettings,"BACK TO SETTINGS",20);
        }
        void Setting(RectTransform panel,string name,float y,bool value,Action action)
        {
            var button=Button(panel,name,new Vector2(0,y),new Vector2(486,66),Panel,action,"",20);
            Label((RectTransform)button.transform,name,21,MachineVisual.Hot,new Vector2(-65,0),new Vector2(300,44)).alignment=TextAnchor.MiddleLeft;
            Label((RectTransform)button.transform,value?"ON":"OFF",18,value?MachineVisual.Blue:Muted,new Vector2(170,0),new Vector2(80,40),true);
        }
        void Sensitivity(float delta){game.Profile.sensitivity=Mathf.Clamp(game.Profile.sensitivity+delta,.65f,1.5f);game.Preferences();OpenSettings();}
        public void OpenChallenge()
        {
            var today=DateTime.UtcNow;var daily=MachineCourses.Create(FlowProgress.DailyGarden,FlowProgress.DailySeed(today));
            int best=FlowProgress.Best(game.Profile,daily,FlowContext.Daily,FlowProgress.Day(today));
            var panel=Dialog("A fresh flow every day","Same garden. Same sequence. Your best result.",650);
            Label(panel,today.ToString("dd MMM",System.Globalization.CultureInfo.InvariantCulture)+" / UTC",18,MachineVisual.Hot,new Vector2(0,147),new Vector2(490,34));
            Label(panel,"Daily best / "+best.ToString("N0"),23,MachineVisual.Blue,new Vector2(0,108),new Vector2(490,38),true);
            Button(panel,"Daily challenge",new Vector2(0,44),new Vector2(486,64),MachineVisual.Blue,()=>game.StartDaily(DateTime.UtcNow),"Play daily garden",21);
            Button(panel,"Copy code",new Vector2(-126,-46),new Vector2(234,60),Panel,()=>{GUIUtility.systemCopyBuffer=MachineCourses.Code(game.Course.index,game.Course.seed);Toast("Challenge code copied.");},"Copy code",19);
            Button(panel,"Paste code",new Vector2(126,-46),new Vector2(234,60),Panel,()=>{int stage,seed;if(FlowProgress.ReadChallenge(GUIUtility.systemCopyBuffer,out stage,out seed)){ClearOverlay();game.StartShared(stage,seed);}else Toast("Copy one valid challenge code or result first.");},"Play copied code",19);
            Label(panel,MachineCourses.Code(game.Course.index,game.Course.seed),21,Muted,new Vector2(0,-116),new Vector2(490,40));
            Label(panel,"Shared challenges keep separate records.\nYour garden collection stays yours.",16,Muted,new Vector2(0,-198),new Vector2(490,65));
        }
        static string Chapter(int index)=>index<4?"Tidal garden":index<8?"Moonlit grove":"Aurora garden";
        static string Compact(long value)=>value<10000?value.ToString("N0"):value<1000000?(value/1000f).ToString("0.#")+"k":(value/1000000f).ToString("0.#")+"m";
        public void Toast(string message){toast.text=message;toastUntil=Time.unscaledTime+3.3f;toast.transform.SetAsLastSibling();}
        Button Button(RectTransform parent,string name,Vector2 at,Vector2 size,Color color,Action click,string caption,int fontSize)
        {
            var rect=Tile(parent,at,size,color,size.y<90?size.y*.5f:22);rect.name=name;var image=rect.GetComponent<Image>();image.raycastTarget=true;
            var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=image;button.navigation=new Navigation{mode=Navigation.Mode.None};
            var colors=button.colors;colors.highlightedColor=Color.white;colors.pressedColor=new Color(.80f,.88f,.94f);colors.fadeDuration=.12f;button.colors=colors;
            rect.gameObject.AddComponent<ButtonMotion>();button.onClick.AddListener(()=>{game.Click();click();});
            if(caption.Length>0)Label(rect,Friendly(caption),fontSize,color==MachineVisual.Blue?MachineVisual.Ink:MachineVisual.Hot,Vector2.zero,size-new Vector2(12,8),true);
            return button;
        }
        static string Friendly(string text)
        {
            if(text.Length==0)return text;
            return char.ToUpperInvariant(text[0])+text.Substring(1).ToLowerInvariant();
        }
        RectTransform Tile(RectTransform parent,Vector2 at,Vector2 size,Color color,float radius)
        {var rect=Frame(parent,"Surface",at,size);var image=rect.gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;if(radius>0)NeonStyle.Round(image,radius);return rect;}
        Text Label(RectTransform parent,string text,int size,Color color,Vector2 at,Vector2 bounds,bool condensed=false,Vector2? anchor=null)
        {var rect=Frame(parent,text.Length>0?text:"Label",at,bounds,anchor);var label=rect.gameObject.AddComponent<Text>();label.font=condensed?display:body;label.text=text;label.fontSize=size;label.color=color;label.alignment=TextAnchor.MiddleCenter;label.raycastTarget=false;label.supportRichText=false;label.horizontalOverflow=HorizontalWrapMode.Wrap;label.verticalOverflow=VerticalWrapMode.Overflow;return label;}
        static RectTransform Frame(Transform parent,string name,Vector2 at,Vector2 size,Vector2? anchor=null)
        {var go=new GameObject(name,typeof(RectTransform));var r=(RectTransform)go.transform;r.SetParent(parent,false);r.anchorMin=r.anchorMax=anchor??new Vector2(.5f,.5f);r.anchoredPosition=at;r.sizeDelta=size;return r;}
        static RectTransform Full(Transform parent,string name)
        {var rect=Frame(parent,name,Vector2.zero,Vector2.zero);rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;return rect;}
    }
}
