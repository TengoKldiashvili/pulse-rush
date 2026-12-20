using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PulseRush
{
    public sealed class UIManager : MonoBehaviour
    {
        static readonly Color Surface = PulseArt.Ink;
        static readonly Color Panel = PulseArt.Wall;
        static readonly Color Line = Color.Lerp(PulseArt.Wall, PulseArt.Hot, .15f);
        static readonly Color White = PulseArt.Hot;
        static readonly Color Muted = new Color32(156, 174, 186, 255);
        static readonly Color Coral = PulseArt.Danger;
        static readonly Color Cyan = PulseArt.Cyan;
        readonly RectTransform[] screens = new RectTransform[Enum.GetValues(typeof(RunState)).Length];
        readonly RectTransform[] contents = new RectTransform[Enum.GetValues(typeof(RunState)).Length];
        Canvas canvas;
        RectTransform safe, menuStage, overStage, banner, modal, settings, namePanel;
        RectTransform sectorsPanel, controlsRow, callsignRow;
        readonly Button[] sectorButtons = new Button[Sectors.Count];
        readonly Text[] sectorStatus = new Text[Sectors.Count], sectorActions = new Text[Sectors.Count];
        RectTransform garagePanel, dartPanel, medalPanel;
        ScrollRect sectorScroll;
        readonly Text[] styleActions=new Text[3], styleStates=new Text[3], medals=new Text[6];
        readonly Button[] styleButtons=new Button[3];
        ArrowBadgeGraphic menuDart;
        readonly RoadMedalGraphic[] medalArt=new RoadMedalGraphic[6];
        Text controlLabel, sectorWallet, runTip;
        Slider sensitivity;
        RectTransform tutorial;
        Text tutorialStep, tutorialDirection, tutorialDetail, feedback;
        RectTransform pauseControl, scorePanel, pauseCard, resumeReady, settingsCard, privacyRow, menuProfile;
        Text legacyMenuNote, legacySettingsNote, settingsTitle, overTime, overGoal;
        readonly Text[] pickupLabels = new Text[6];
        readonly float[] pickupLife = new float[6];
        readonly Vector2[] pickupStarts = new Vector2[6];
        int pickupCursor, legacyBest;
        double historicalDistance,previousPure;
        string legacyEnergyText;
        Text menuRecordCaption;
        bool preparingResume, customRewardNote;
        float readyFade;
        sealed class SettingSwitch { public Toggle toggle; public RectTransform rect, thumb; public Image track; }
        SettingSwitch soundSwitch, vibrationSwitch, effectsSwitch, musicSwitch;
        CanvasGroup screenFade;
        CanvasGroup modalFade, lessonFade, exitFade, exitBackdrop;
        RectTransform screenContent;
        int exitingScreen = -1;
        float exitProgress, exitContentAlpha, exitBackgroundAlpha, modalProgress, lessonEntrance = 1;
        bool modalClosing;
        float feedbackTime, entrance, recordClock;
        double shownDistance = -1, shownBest = -1;
        int shownEnergy = -1;
        long shownBank = -1;
        bool reducedEffects;
        Text menuBest, nickname, score, finalScore, overBest, overTitle, transitionText, notice, waitText;
        Text runEnergy, menuWallet, overEnergy;
        Text bannerLabel, nameNote, adTitle, rewardLabel, overNote;
        Button reward, privacy, retry, back, cosmeticReward;
        InputField nameInput;
        Font bodyFont, displayFont;
        RunState state;
        Rect geometry;
        Vector2Int screenSize;
        float bannerHeight;
        public bool ModalOpen => modal.gameObject.activeSelf;
        public RectTransform PauseControl => pauseControl;

        public void Setup(GameManager game)
        {
            bodyFont = Resources.Load<Font>("Barlow-Medium");
            displayFont = Resources.Load<Font>("BarlowCondensed-Bold");
            if (!bodyFont) bodyFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!displayFont) displayFont = bodyFont;
            var root = new GameObject("Pulse Rush Interface", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            SceneManager.MoveGameObjectToScene(root, gameObject.scene);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;
            var events = new GameObject("Event System", typeof(EventSystem), typeof(StandaloneInputModule));
            events.transform.SetParent(transform, false);
            var layer = root.GetComponent<RectTransform>();
            foreach (RunState item in Enum.GetValues(typeof(RunState)))
            {
                var panel = Frame(layer, item.ToString());
                Stretch(panel);
                screens[(int)item] = panel;
                if (item != RunState.Playing)
                    AddImage(panel, item == RunState.GameOver ? new Color32(11, 19, 43, 234) :
                        item == RunState.Paused ? new Color32(11, 19, 43, 200) : PulseArt.Ink, true);
            }

            safe = Frame(layer, "Safe area");
            Stretch(safe);
            for (int i = 0; i < screens.Length; i++)
            {
                contents[i] = Frame(safe, ((RunState)i) + " Content");
                Stretch(contents[i]);
            }

            var menu = Content(RunState.MainMenu);
            ButtonAt(menu, "SETTINGS", new Vector2(-77, -39), new Vector2(130, 50), Panel,
                game.OpenSettings, out _, new Vector2(1, 1));
            menuStage = Frame(menu, "Menu stage");
            Fixed(menuStage, Vector2.one * .5f, Vector2.zero, new Vector2(382, 600));
            Label(menuStage, "ONE TOUCH. OWN THE ROAD.", 15, Muted, new Vector2(0, 246), new Vector2(360, 26));
            Label(menuStage, "PULSE", 92, White, new Vector2(0, 187), new Vector2(375, 105), true);
            Label(menuStage, "RUSH", 92, Cyan, new Vector2(0, 109), new Vector2(375, 105), true);
            HeroWave(menuStage, new Vector2(0, 18));
            menuProfile = Tile(menuStage, Panel, new Vector2(0, -65), new Vector2(354, 86));
            Label(menuStage, "SECTOR", 13, Muted, new Vector2(-85, -47), new Vector2(143, 22));
            nickname = Label(menuStage, "ENDLESS", 22, White, new Vector2(-85, -76), new Vector2(145, 28));
            nickname.resizeTextForBestFit = true;
            nickname.resizeTextMinSize = 12;
            nickname.resizeTextMaxSize = 22;
            nickname.horizontalOverflow = HorizontalWrapMode.Wrap;
            Tile(menuStage, Line, new Vector2(0, -65), new Vector2(1, 41));
            menuRecordCaption = Label(menuStage, "PURE DISTANCE", 13, Muted, new Vector2(85, -47), new Vector2(150, 22));
            menuBest = Label(menuStage, "0", 27, White, new Vector2(85, -76), new Vector2(150, 35), true);
            menuBest.resizeTextForBestFit = true;
            menuBest.resizeTextMinSize = 12;
            menuBest.resizeTextMaxSize = 27;
            menuBest.horizontalOverflow = HorizontalWrapMode.Wrap;
            legacyMenuNote = Label(menuStage, "", 14, Muted, new Vector2(0, -124), new Vector2(350, 24));
            ButtonAt(menuStage, "START RUN", new Vector2(0, -177), new Vector2(354, 66), Cyan, game.NewRun, out _);
            ButtonAt(menuStage, "SECTORS", new Vector2(-91, -241), new Vector2(172, 48), Panel, game.OpenSectors, out _);
            ButtonAt(menuStage, "GARAGE", new Vector2(91, -241), new Vector2(172, 48), Panel, game.OpenGarage, out _);
            menuWallet = Label(menuStage, "ENERGY BANK  0", 18, Cyan,
                new Vector2(0, -282), new Vector2(355, 30));
            menuWallet.resizeTextForBestFit = true;
            menuWallet.resizeTextMinSize = 12;
            menuWallet.resizeTextMaxSize = 18;
            menuWallet.horizontalOverflow = HorizontalWrapMode.Wrap;

            var hud = Content(RunState.Playing);
            scorePanel = Tile(hud, new Color32(11, 19, 43, 218), new Vector2(0, -35), new Vector2(158, 46), new Vector2(.5f, 1));
            scorePanel.name = "Distance HUD";
            score = Label(scorePanel, "0 m", 32, White, Vector2.zero, new Vector2(142, 44), true);
            score.name = "Distance value";
            score.resizeTextForBestFit = true;
            score.resizeTextMinSize = 18;
            score.resizeTextMaxSize = 32;
            score.horizontalOverflow = HorizontalWrapMode.Wrap;
            var energyPanel = Tile(hud, new Color32(11, 19, 43, 218), new Vector2(58, -35), new Vector2(100, 46), new Vector2(0, 1));
            runEnergy = Label(energyPanel, "ENERGY  0", 15, Cyan, Vector2.zero, new Vector2(92, 40));
            runEnergy.name = "Run energy";
            runEnergy.resizeTextForBestFit = true;
            runEnergy.resizeTextMinSize = 10;
            runEnergy.resizeTextMaxSize = 15;
            runEnergy.horizontalOverflow = HorizontalWrapMode.Wrap;
            notice = Label(hud, "", 15, Cyan, new Vector2(0, -80), new Vector2(340, 25), anchor: new Vector2(.5f, 1));

            feedback = Label(hud, "", 16, Cyan, new Vector2(0, -107), new Vector2(370, 24), anchor: new Vector2(.5f, 1));
            var pause = ButtonAt(hud, "Pause", new Vector2(-36, -35), new Vector2(64, 56), Color.clear,
                game.PauseRun, out var pauseLabel, new Vector2(1, 1));
            pauseLabel.gameObject.SetActive(false);
            var pausePlate = Tile((RectTransform)pause.transform, Panel, Vector2.zero, new Vector2(46, 46));
            NeonStyle.Round(pausePlate.GetComponent<Image>(), 14);
            for (int side = -1; side <= 1; side += 2)
            {
                var bar = Tile(pausePlate, White, new Vector2(side * 4.5f, 0), new Vector2(3, 17));
                bar.name = "Pause bar " + side;
            }
            pauseControl = (RectTransform)pause.transform;


            for (int i = 0; i < pickupLabels.Length; i++)
            {
                pickupLabels[i] = Label(hud, "+2", 18, Cyan, Vector2.zero, new Vector2(70, 30), true);
                pickupLabels[i].name = "Pickup points " + i;
                pickupLabels[i].gameObject.SetActive(false);
            }

            tutorial = Tile(hud, new Color32(11, 19, 43, 243), new Vector2(-32, 155), new Vector2(304, 130), new Vector2(.5f, 0));
            tutorialStep = Label(tutorial, "", 15, Cyan, new Vector2(0, 43), new Vector2(284, 22));
            tutorialDirection = Label(tutorial, "", 40, White, new Vector2(0, 3), new Vector2(284, 50), true);
            tutorialDetail = Label(tutorial, "", 17, Muted, new Vector2(0, -42), new Vector2(284, 27));
            lessonFade = tutorial.gameObject.AddComponent<CanvasGroup>();
            Lesson(0);

            var over = Content(RunState.GameOver);
            Header(over, "PULSE RUSH    /    RUN REPORT", Coral);
            ButtonAt(over, "HOME", new Vector2(-60, -39), new Vector2(96, 50), Panel,
                game.Home, out _, new Vector2(1, 1));
            overStage = Frame(over, "Run report");
            Fixed(overStage, Vector2.one * .5f, Vector2.zero, new Vector2(382, 520));
            overTitle = Label(overStage, "RUN ENDED", 46, White, new Vector2(0, 174), new Vector2(365, 64), true);
            finalScore = Label(overStage, "0", 100, Cyan, new Vector2(0, 88), new Vector2(350, 118), true);
            finalScore.resizeTextForBestFit = true;
            finalScore.resizeTextMinSize = 38;
            finalScore.resizeTextMaxSize = 100;
            finalScore.horizontalOverflow = HorizontalWrapMode.Wrap;
            overBest = Label(overStage, "BEST  0", 18, White, new Vector2(-87, -5), new Vector2(170, 28));
            overTime = Label(overStage, "TIME  00:00", 18, White, new Vector2(87, -5), new Vector2(170, 28));
            overEnergy = Label(overStage, "ENERGY COLLECTED  0", 18, Cyan, new Vector2(0, -40), new Vector2(340, 26));
            overGoal = Label(overStage, "NEXT TARGET  100 m", 15, Muted, new Vector2(0, -69), new Vector2(340, 22));
            ButtonAt(overStage, "RESTART", new Vector2(0, -124), new Vector2(354, 62), Cyan, game.NewRun, out _);
            reward = ButtonAt(overStage, "CONTINUE WITH VIDEO", new Vector2(0, -189), new Vector2(354, 48),
                Panel, game.ContinueRun, out rewardLabel);
            overNote = Label(overStage, "Video currently unavailable", 14, Muted, new Vector2(0, -175), new Vector2(350, 34));
            cosmeticReward=ButtonAt(overStage,"VIEW REWARD",new Vector2(0,-189),new Vector2(354,48),Panel,game.ViewReward,out _);
            cosmeticReward.gameObject.SetActive(false);
            runTip = Label(overStage, "", 15, Muted, new Vector2(0, -275), new Vector2(354, 40));

            Status(RunState.Startup, "PULSE RUSH", "Checking connection…");
            waitText = Status(RunState.WaitingForConnection, "CONNECTION REQUIRED", "Reconnect to the internet to play.");
            retry = ButtonAt(Content(RunState.WaitingForConnection), "RETRY", new Vector2(0, -85),
                new Vector2(280, 64), Cyan, game.Retry, out _);
            back = ButtonAt(Content(RunState.WaitingForConnection), "BACK", new Vector2(0, -153), new Vector2(220, 49), Panel, game.CancelCheck, out _);
            transitionText = Status(RunState.ShowingAd, "AD BREAK", "The next run starts after the ad.");
            Status(RunState.Restarting, "GET READY", "Checking connection…");
            Status(RunState.Reviving, "SIGNAL RESTORED", "Returning to your run…");
            pauseCard = Tile(Content(RunState.Paused), Panel, Vector2.zero, new Vector2(350, 316));
            Label(pauseCard, "PAUSED", 48, White, new Vector2(0, 96), new Vector2(310, 65), true);
            Label(pauseCard, "Pick up where you left off.", 16, Muted, new Vector2(0, 42), new Vector2(310, 28));
            ButtonAt(pauseCard, "RESUME", new Vector2(0, -20), new Vector2(302, 60), Cyan,
                game.Resume, out _);
            var restartPaused = ButtonAt(pauseCard, "RESTART", new Vector2(-79, -92), new Vector2(144, 44), Surface,
                game.RestartPaused, out _);
            restartPaused.name = "Restart paused";
            var homePaused = ButtonAt(pauseCard, "HOME", new Vector2(79, -92), new Vector2(144, 44), Surface,
                game.Home, out _);
            homePaused.name = "Pause home";
            resumeReady = Frame(Content(RunState.Paused), "Resume preparation");
            Fixed(resumeReady, Vector2.one * .5f, Vector2.zero, new Vector2(350, 140));
            Label(resumeReady, "READY", 48, Cyan, new Vector2(0, 16), new Vector2(310, 65), true);
            Label(resumeReady, "Find your position.", 17, White, new Vector2(0, -33), new Vector2(310, 28));
            Group(resumeReady);
            resumeReady.gameObject.SetActive(false);

            banner = Frame(safe, "Reserved ad area");
            Fixed(banner, new Vector2(.5f, 0), new Vector2(0, 39), new Vector2(400, 78));
            AddImage(banner, Surface, false);
            bannerLabel = Label(banner, "ADVERTISEMENT", 12, Muted, Vector2.zero, new Vector2(280, 24));

            modal = Frame(safe, "Modal");
            Stretch(modal);
            AddImage(modal, Surface, true);
            modalFade = modal.gameObject.AddComponent<CanvasGroup>();
            settings = Frame(modal, "Settings");
            Stretch(settings);
            settingsCard = Tile(settings, Panel, Vector2.zero, new Vector2(382, 354));
            settingsTitle = Label(settings, "SETTINGS", 42, White, new Vector2(0, 137), new Vector2(350, 65), true);
            soundSwitch = SwitchAt(settings, "Sound effects", game.ToggleSound);
            vibrationSwitch = SwitchAt(settings, "Vibration", game.ToggleVibration);
            effectsSwitch = SwitchAt(settings, "Reduced effects", game.ToggleEffects);
            musicSwitch = SwitchAt(settings, "Music", game.ToggleMusic);
            controlsRow = Frame(settings, "Control sensitivity");
            Fixed(controlsRow, Vector2.one * .5f, Vector2.zero, new Vector2(354, 76));
            controlLabel = Label(controlsRow, "CONTROL  1.00x", 16, White, new Vector2(0, 23), new Vector2(330, 24));
            var sliderRect = Frame(controlsRow, "Sensitivity slider");
            Fixed(sliderRect, Vector2.one * .5f, new Vector2(0, -12), new Vector2(328, 44));
            AddImage(sliderRect, Color.clear, true);
            Tile(sliderRect, Line, Vector2.zero, new Vector2(310, 6));
            var handleArea = Frame(sliderRect, "Handle area");
            Fixed(handleArea, Vector2.one * .5f, Vector2.zero, new Vector2(310, 26));
            var handle = Tile(handleArea, Cyan, Vector2.zero, new Vector2(24, 24));
            handle.GetComponent<Image>().sprite = Resources.Load<Sprite>("Art/Disc");
            handle.GetComponent<Image>().raycastTarget = true;
            sensitivity = sliderRect.gameObject.AddComponent<Slider>();
            sensitivity.handleRect = handle; sensitivity.targetGraphic = handle.GetComponent<Image>();
            handle.sizeDelta = new Vector2(24, 0);
            sensitivity.minValue = .65f; sensitivity.maxValue = 1.5f;
            sensitivity.navigation = new Navigation { mode = Navigation.Mode.None };
            sensitivity.onValueChanged.AddListener(game.Sensitivity);
            callsignRow = (RectTransform)ButtonAt(settings, "CALLSIGN  /  OPTIONAL", Vector2.zero, new Vector2(354, 44), Surface,
                game.OpenName, out _).transform;
            privacy = ButtonAt(settings, "AD PRIVACY OPTIONS", Vector2.zero, new Vector2(354, 50),
                Surface, game.Privacy, out _);
            privacyRow = (RectTransform)privacy.transform;
            legacySettingsNote = Label(settings, "", 14, Muted, Vector2.zero, new Vector2(354, 30));
            var done = ButtonAt(settings, "DONE", new Vector2(0, -128), new Vector2(354, 62), Cyan, game.CloseSettings, out _);
            done.name = "Settings done";

            namePanel = Frame(modal, "Nickname");
            Stretch(namePanel);
            Tile(namePanel, Panel, Vector2.zero, new Vector2(382, 352));
            Label(namePanel, "CHOOSE A CALLSIGN", 48, White, new Vector2(0, 129), new Vector2(373, 74), true);
            Label(namePanel, "Give your pilot a nickname.", 19, Muted, new Vector2(0, 71), new Vector2(360, 33));
            nameInput = MakeInput(namePanel);
            nameNote = Label(namePanel, "", 16, Coral, new Vector2(0, -51), new Vector2(350, 28));
            ButtonAt(namePanel, "SAVE NICKNAME", new Vector2(0, -111), new Vector2(354, 64), Cyan,
                () => game.ChooseName(nameInput.text), out _);
            ButtonAt(namePanel, "BACK", new Vector2(0, -196), new Vector2(250, 44), Panel, game.CloseSettings, out _);

            sectorsPanel = Frame(modal, "Sectors");
            Stretch(sectorsPanel);
            Label(sectorsPanel, "CHOOSE YOUR ROAD", 40, White, new Vector2(0, 296), new Vector2(382, 58), true);
            Label(sectorsPanel, "6 NEW SECTORS  /  SWIPE TO EXPLORE", 16, Muted, new Vector2(0, 252), new Vector2(380, 28));
            var viewport=Frame(sectorsPanel,"Road list viewport");
            Fixed(viewport,Vector2.one*.5f,new Vector2(0,-5),new Vector2(398,470));
            viewport.gameObject.AddComponent<RectMask2D>();AddImage(viewport,Color.clear,true);
            var list=Frame(viewport,"Road list");
            list.anchorMin=new Vector2(.5f,1);list.anchorMax=new Vector2(.5f,1);list.pivot=new Vector2(.5f,1);
            list.sizeDelta=new Vector2(390,Sectors.Count*158-12);list.anchoredPosition=Vector2.zero;
            sectorScroll=viewport.gameObject.AddComponent<ScrollRect>();sectorScroll.viewport=viewport;sectorScroll.content=list;
            sectorScroll.horizontal=false;sectorScroll.vertical=true;sectorScroll.movementType=ScrollRect.MovementType.Clamped;
            sectorScroll.scrollSensitivity=28;sectorScroll.decelerationRate=.08f;
            for (int row = 0; row < Sectors.Count; row++)
            {
                var item=Sectors.BrowseOrder[row];int i=(int)item;
                var card=Tile(list,Panel,new Vector2(0,-73-row*158),new Vector2(382,146),new Vector2(.5f,1));
                Label(card,Sectors.Title(item),29,Cyan,new Vector2(0,43),new Vector2(350,36),true);
                Label(card,Sectors.Description(item),15,White,new Vector2(0,12),new Vector2(360,24));
                string goal=i==0?"Pure distance record / Optional precision":DistanceText(Sectors.Target(item))+" / "+Sectors.CleanGoal(item)+" clean"+
                    (Sectors.ChoiceGoal(item)>0?" / "+Sectors.ChoiceGoal(item)+" routes":"");
                Label(card,goal,14,Muted,new Vector2(0,-13),new Vector2(360,22));
                sectorStatus[i]=Label(card,"",15,White,new Vector2(-72,-46),new Vector2(210,24));
                int value=i;
                sectorButtons[i]=ButtonAt(card,"SELECT",new Vector2(109,-46),new Vector2(132,48),Surface,()=>game.SelectSector(value),out sectorActions[i]);
                sectorButtons[i].name="Select sector "+i;
            }
            sectorWallet = Label(sectorsPanel, "", 16, Cyan, new Vector2(0, -266), new Vector2(370, 24));
            ButtonAt(sectorsPanel, "DONE", new Vector2(0, -310), new Vector2(354, 50), Cyan, game.CloseSettings, out _);
            garagePanel=Frame(modal,"Garage");Stretch(garagePanel);
            Label(garagePanel,"GARAGE",42,White,new Vector2(0,296),new Vector2(382,58),true);
            Label(garagePanel,"Earn your finish. Keep your control.",17,Muted,new Vector2(0,254),new Vector2(380,26));
            dartPanel=Frame(garagePanel,"Road darts");Stretch(dartPanel);
            medalPanel=Frame(garagePanel,"Road medals");Stretch(medalPanel);
            ButtonAt(garagePanel,"DARTS",new Vector2(-92,211),new Vector2(174,44),Panel,()=>{dartPanel.gameObject.SetActive(true);medalPanel.gameObject.SetActive(false);},out _);
            ButtonAt(garagePanel,"ROAD MEDALS",new Vector2(92,211),new Vector2(174,44),Panel,()=>{dartPanel.gameObject.SetActive(false);medalPanel.gameObject.SetActive(true);},out _);
            for(int i=0;i<3;i++)
            {
                var card=Tile(dartPanel,Panel,new Vector2(0,112-i*146),new Vector2(382,134));
                var art=Frame(card,"Dart preview "+i);Fixed(art,Vector2.one*.5f,new Vector2(-135,3),new Vector2(60,82));
                var graphic=art.gameObject.AddComponent<ArrowBadgeGraphic>();graphic.Style=i;graphic.raycastTarget=false;
                Label(card,RoadRewards.Name(i),30,Cyan,new Vector2(25,39),new Vector2(248,38),true);
                Label(card,RoadRewards.Requirement(i),14,White,new Vector2(25,7),new Vector2(260,26));
                styleStates[i]=Label(card,"",14,Muted,new Vector2(-20,-33),new Vector2(170,24));
                int style=i;styleButtons[i]=ButtonAt(card,"EQUIP",new Vector2(112,-35),new Vector2(128,46),Surface,()=>game.EquipStyle(style),out styleActions[i]);
                styleButtons[i].name="Equip style "+i;
            }
            for(int i=0;i<6;i++)
            {
                var card=Tile(medalPanel,Panel,new Vector2(i%2==0?-99:99,105-(i/2)*128),new Vector2(188,116));
                Label(card,Sectors.Title((Sector)(i+3)),22,Cyan,new Vector2(0,30),new Vector2(176,30),true);
                var badge=Frame(card,"Sector medal "+i);Fixed(badge,Vector2.one*.5f,new Vector2(0,-5),new Vector2(52,52));
                medalArt[i]=badge.gameObject.AddComponent<RoadMedalGraphic>();medalArt[i].Symbol=i;medalArt[i].raycastTarget=false;
                medals[i]=Label(card,"",14,White,new Vector2(0,-43),new Vector2(176,24));
            }
            Label(garagePanel,"Cosmetic finishes unlock through sector mastery.",15,Muted,new Vector2(0,-267),new Vector2(380,26));
            ButtonAt(garagePanel,"DONE",new Vector2(0,-310),new Vector2(354,50),Cyan,game.CloseSettings,out _);
            modal.gameObject.SetActive(false);
            UpdateGeometry();
        }

        public static float SafeScale(Rect area) => Mathf.Max(.05f, Mathf.Min(area.width / 420f, area.height / 720f));

        public void UpdateGeometry()
        {
            Rect rect = Screen.safeArea;
            var size = new Vector2Int(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
            if (rect.width <= 0 || rect.height <= 0) rect = new Rect(0, 0, size.x, size.y);
            if (geometry == rect && screenSize == size) return;
            geometry = rect;
            screenSize = size;
            canvas.scaleFactor = SafeScale(rect);
            safe.anchorMin = new Vector2(rect.xMin / size.x, rect.yMin / size.y);
            safe.anchorMax = new Vector2(rect.xMax / size.x, rect.yMax / size.y);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            float currentHeight = bannerHeight;
            bannerHeight = -1;
            SetBannerHeight(Mathf.Max(0, currentHeight));
        }

        public void SetBannerHeight(float pixels)
        {
            if (Mathf.Approximately(bannerHeight, pixels)) return;
            bannerHeight = pixels;
            float height = Mathf.Max(58, pixels / canvas.scaleFactor);
            // On very short usable areas the provider suppresses an oversized ad.
            Fixed(banner, new Vector2(.5f, 0), new Vector2(0, height * .5f), new Vector2(404, height));
            menuStage.anchoredPosition = new Vector2(0, height * .5f - 16);
            overStage.anchoredPosition = new Vector2(0, height * .5f - 14);
#if UNITY_EDITOR
            bannerLabel.text = pixels > 0 ? "TEST BANNER    /    EDITOR PREVIEW" : "ADVERTISEMENT";
#else
            bannerLabel.enabled = pixels <= 0;
#endif
            RefreshBanner();
        }

        public void Show(RunState current, int points, int best, string pilot, bool record, bool canContinue, bool usedContinue)
        {
            cosmeticReward.gameObject.SetActive(false);
            if (current == RunState.Paused) PrepareResume(false);
            if (current != RunState.Playing)
                for (int i = 0; i < pickupLabels.Length; i++) { pickupLife[i] = 0; pickupLabels[i].gameObject.SetActive(false); }
            RunState previous = state;
            FinishScreenExit();
            if (previous == RunState.Paused && current == RunState.Playing)
            {
                exitingScreen = (int)RunState.Paused;
                exitProgress = 0;
                exitFade = Group(contents[exitingScreen]);
                exitBackdrop = Group(screens[exitingScreen]);
                exitContentAlpha = exitFade.alpha;
                exitBackgroundAlpha = exitBackdrop.alpha;
                exitFade.blocksRaycasts = exitBackdrop.blocksRaycasts = false;
            }
            state = current;
            RunState visibleState = current == RunState.Crashing ? RunState.Playing : current;
            entrance = current == RunState.Playing || current == RunState.Crashing ? 1 : 0;
            screenContent = contents[(int)visibleState];
            screenFade = Group(screenContent);
            screenFade.blocksRaycasts = true;
            Group(screens[(int)visibleState]).blocksRaycasts = true;
            Group(screens[(int)visibleState]).alpha = visibleState == RunState.Paused ? 0 : 1;
            screenFade.alpha = entrance;
            screenContent.anchoredPosition = new Vector2(0, entrance == 1 ? 0 : 10);
            recordClock = current == RunState.GameOver && record ? 1.25f : 0;
            for (int i = 0; i < screens.Length; i++)
            {
                bool visible = i == (int)visibleState || i == exitingScreen;
                screens[i].gameObject.SetActive(visible);
                contents[i].gameObject.SetActive(visible);
            }
            SetScore(points);
            overTitle.text = record ? "NEW BEST" : "RUN ENDED";
            customRewardNote = false;
            overNote.text = "Video currently unavailable";
            SetReward(canContinue, usedContinue);
            RefreshBanner();
        }

        public void SetScore(int points)
        {
            if (shownEnergy == points) return;
            shownEnergy = points;
            runEnergy.text = "ENERGY  " + (points < 10000 ? points.ToString() :
                points < 1000000 ? (points / 1000d).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "k" :
                points < 1000000000 ? (points / 1000000d).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "M" :
                (points / 1000000000d).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "B");
            overEnergy.text = "ENERGY EARNED  " + points;
        }

        public static string DistanceText(double meters)
        {
            double whole = System.Math.Floor(System.Math.Max(0, meters));
            return whole < 1000000 ? whole.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " m" :
                (whole / 1000).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " km";
        }

        public void SetProgress(double meters, double best, int energy, long bank)
        {
            double whole = System.Math.Floor(meters), record = System.Math.Floor(best);
            if (whole != shownDistance) { shownDistance = whole; score.text = finalScore.text = DistanceText(whole); }
            if (record != shownBest)
            {
                shownBest = record;
                menuBest.text = DistanceText(record);
                overBest.text = "BEST  " + DistanceText(record);
            }
            if (bank != shownBank)
            {
                shownBank = bank;
                menuWallet.text = "ENERGY BANK  " + bank.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            }
            SetScore(energy);
        }
        public void Feedback(string message)
        {
            feedback.text = message;
            feedback.color = Cyan;
            feedbackTime = string.IsNullOrEmpty(message) ? 0 : 1.8f;
        }

        public void Tick(float dt, bool reduced)
        {
            reducedEffects = reduced;
            NeonStyle.Reduced = reduced;
            entrance = Mathf.Min(1, entrance + dt / NeonStyle.InterfaceSeconds);
            float ease = NeonStyle.EaseOut(entrance);
            if (screenFade) screenFade.alpha = ease;
            if (screenContent) screenContent.anchoredPosition = new Vector2(0, reduced ? 0 : (1 - ease) * 10);
            if (state == RunState.Paused)
            {
                readyFade = Mathf.MoveTowards(readyFade, preparingResume ? 1 : 0, dt / NeonStyle.InterfaceSeconds);
                Group(screens[(int)RunState.Paused]).alpha = ease * Mathf.Lerp(1, .40f, readyFade);
                Group(resumeReady).alpha = readyFade;
            }
            if (exitingScreen >= 0)
            {
                exitProgress = Mathf.Min(1, exitProgress + dt / .12f);
                float exit = NeonStyle.EaseOut(exitProgress);
                exitFade.alpha = exitContentAlpha * (1 - exit);
                exitBackdrop.alpha = exitBackgroundAlpha * (1 - exit);
                contents[exitingScreen].anchoredPosition = new Vector2(0, reduced ? 0 : exit * 8);
                if (exitProgress == 1) FinishScreenExit();
            }
            if (modal.gameObject.activeSelf)
            {
                modalProgress = Mathf.MoveTowards(modalProgress, modalClosing ? 0 : 1, dt / NeonStyle.InterfaceSeconds);
                float modalEase = NeonStyle.EaseOut(modalProgress);
                modalFade.alpha = modalEase;
                settings.anchoredPosition = namePanel.anchoredPosition = new Vector2(0, reduced ? 0 : (1 - modalEase) * 12);
                if (modalClosing && modalProgress == 0)
                {
                    modal.gameObject.SetActive(false);
                    modalClosing = false;
                    RefreshBanner();
                }
            }
            lessonEntrance = Mathf.Min(1, lessonEntrance + dt / NeonStyle.InterfaceSeconds);
            lessonFade.alpha = NeonStyle.EaseOut(lessonEntrance);
            tutorial.anchoredPosition = new Vector2(0, 140 - (reduced ? 0 : 8 * (1 - lessonFade.alpha)));
            if (state == RunState.Paused) return;
            for (int i = 0; i < pickupLabels.Length; i++)
            {
                if (pickupLife[i] <= 0) continue;
                pickupLife[i] = Mathf.Max(0, pickupLife[i] - dt);
                float progress = 1 - pickupLife[i] / .65f;
                pickupLabels[i].rectTransform.anchoredPosition = pickupStarts[i] + Vector2.up * (reduced ? 0 : 18 * NeonStyle.EaseOut(progress));
                pickupLabels[i].color = new Color(Cyan.r, Cyan.g, Cyan.b, Mathf.Clamp01(pickupLife[i] / .22f));
                if (pickupLife[i] == 0) pickupLabels[i].gameObject.SetActive(false);
            }
            if (feedbackTime > 0)
            {
                feedbackTime = Mathf.Max(0, feedbackTime - dt);
                float alpha = Mathf.SmoothStep(0, 1, (1.8f - feedbackTime) / .10f) * Mathf.Clamp01(feedbackTime / .30f);
                feedback.color = new Color(Cyan.r, Cyan.g, Cyan.b, alpha);
                feedback.rectTransform.anchoredPosition = new Vector2(0, -107 + (reduced ? 0 : 4 * NeonStyle.EaseOut(1 - feedbackTime / 1.8f)));
            }
            if (recordClock > 0)
            {
                recordClock = Mathf.Max(0, recordClock - dt);
                overTitle.transform.localScale = Vector3.one * (1 + (reduced ? .01f : .035f) * Mathf.Sin((1 - recordClock / 1.25f) * Mathf.PI));
            }
        }

        public void Lesson(int step)
        {
            tutorial.gameObject.SetActive(step > 0);
            lessonEntrance = 0;
            lessonFade.alpha = 0;
            if (step == 0) return;
            Fixed(tutorial, new Vector2(.5f, 0), new Vector2(0, 140), new Vector2(370, 130));
            tutorialDirection.rectTransform.sizeDelta = new Vector2(340, 50);
            tutorialDirection.fontSize = 40;
            tutorialDetail.fontSize = 17;
            tutorialDetail.rectTransform.sizeDelta = new Vector2(340, 42);
            int stage = step <= 2 ? 1 : 2;
            tutorialStep.text = $"QUICK START   /   {stage} OF 2";
            tutorialDirection.text = step == 1 ? "MOVE LEFT" : step == 2 ? "MOVE RIGHT" : "COLLECT ENERGY";
            tutorialDetail.text = step <= 2 ? "Drag left or right toward the marker." : "Normal +1    ·    Large +2";
        }

        public void Shield(bool enabled) => notice.text = enabled ? "REVIVAL SHIELD ACTIVE" : "";
        public void AdMessage(string title, string message) { adTitle.text = title; transitionText.text = message; }
        public void RewardMessage(string message) { customRewardNote = true; overNote.text = message; }
        public void CheckCanCancel(bool canCancel) => back.gameObject.SetActive(canCancel);
        public void SetReward(bool ready, bool used)
        {
            bool available = ready && !used;
            reward.gameObject.SetActive(available);
            reward.interactable = available;
            rewardLabel.text = "CONTINUE WITH VIDEO";
            overNote.rectTransform.anchoredPosition = new Vector2(0, available ? -236 : -189);
            if (!customRewardNote) overNote.text = used ? "ASSISTED RUN  /  Pure record kept separately" :
                available ? "Optional continue  /  Becomes an assisted run" : "";
        }

        public void RetryStatus(bool busy)
        {
            waitText.text = busy ? "Checking connection…" : "Reconnect to the internet to play.";
            retry.interactable = !busy;
            back.interactable = !busy;
        }

        public void EffectsSetting(bool reduced) => SetSwitch(effectsSwitch, reduced);
        public void MusicSetting(bool enabled) => SetSwitch(musicSwitch, enabled);
        public void ControlSetting(float value)
        {
            sensitivity.SetValueWithoutNotify(value);
            string text = "CONTROL  " + value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "x";
            if (controlLabel.text != text) controlLabel.text = text;
        }

        public void Settings(bool sound, bool vibration, bool hasPrivacy)
        {
            SetSwitch(soundSwitch, sound);
            SetSwitch(vibrationSwitch, vibration);
            privacy.gameObject.SetActive(hasPrivacy);
            LayoutSettings(hasPrivacy);
        }

        void LayoutSettings(bool hasPrivacy)
        {
            bool history = legacyBest > 0 || historicalDistance > 0;
            float height = 554 + (hasPrivacy ? 52 : 0) + (history ? 56 : 0);
            settingsCard.sizeDelta = new Vector2(382, height);
            settingsTitle.rectTransform.anchoredPosition = new Vector2(0, height * .5f - 40);
            float first = height * .5f - 106;
            soundSwitch.rect.anchoredPosition = new Vector2(0, first);
            musicSwitch.rect.anchoredPosition = new Vector2(0, first - 54);
            vibrationSwitch.rect.anchoredPosition = new Vector2(0, first - 108);
            effectsSwitch.rect.anchoredPosition = new Vector2(0, first - 162);
            controlsRow.anchoredPosition = new Vector2(0, first - 232);
            callsignRow.anchoredPosition = new Vector2(0, first - 298);
            privacyRow.anchoredPosition = new Vector2(0, first - 350);
            legacySettingsNote.rectTransform.anchoredPosition = new Vector2(0, first - 350 - (hasPrivacy ? 52 : 0));
            legacySettingsNote.gameObject.SetActive(history);
            settings.Find("Settings done").GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -height * .5f + 49);
        }

        public void SetLegacyBest(int value, int previousEnergy = 0)
        {
            legacyBest = System.Math.Max(value, previousEnergy);
            legacyEnergyText = previousEnergy > 0 ? "Previous energy best  " + previousEnergy + (value > 0 ? "\nEarlier rules best  " + value : "") : value > 0 ? "Earlier rules best  " + value : "";
            RefreshHistory();
        }

        void RefreshHistory()
        {
            legacySettingsNote.text = legacyEnergyText + (historicalDistance > 0 ?
                (string.IsNullOrEmpty(legacyEnergyText) ? "" : "\n") + "ALL-RUN BEST  " + DistanceText(historicalDistance) : "");
            legacySettingsNote.text+=(previousPure>0?"\nPREVIOUS PURE BEST  "+DistanceText(previousPure):"");
            legacySettingsNote.fontSize = 12;
            legacySettingsNote.rectTransform.sizeDelta = new Vector2(354, 64);
        }

        public void ReportStats(float seconds, double best)
        {
            int duration = Mathf.Max(0, Mathf.FloorToInt(seconds));
            overTime.text = "TIME  " + (duration / 60).ToString("00") + ":" + (duration % 60).ToString("00");
            double step = best < 1000 ? 100 : 500;
            double target = (System.Math.Floor(best / step) + 1) * step;
            overGoal.text = "NEXT TARGET  " + DistanceText(target);
        }

        public void ProductContext(Sector selected, SaveData profile)
        {
            nickname.text = Sectors.Title(selected);
            menuRecordCaption.text = selected == Sector.Endless ? "PURE DISTANCE" : "MASTERY";
            historicalDistance = profile.bestDistance; previousPure=profile.pureBestDistance; RefreshHistory();
            menuDart.Style=profile.equippedStyle;menuDart.SetVerticesDirty();
            legacyMenuNote.text = selected == Sector.Endless ? "Find your line. Make clean connections." :
                DistanceText(Sectors.Target(selected)) + "  /  " + Sectors.CleanGoal(selected) + " clean"+(Sectors.ChoiceGoal(selected)>0?" / "+Sectors.ChoiceGoal(selected)+" routes":"");
            if (selected != Sector.Endless)
            {
                int stars = Sectors.Stars(profile, selected);
                menuBest.text = stars == 0 ? "UNCLEARED" : stars + " / 3";
            }
            else menuBest.text = DistanceText(profile.roadBestDistance);
            MusicSetting(profile.music); ControlSetting(profile.sensitivity);
        }

        public void MasteryReport(Sector selected, RunMastery mastery, bool assisted, bool finished, bool success, BarrierKind impact)
        {
            string clean = "CLEAN  " + mastery.Clean + "/" + mastery.Contacts;
            overGoal.text = mastery.Contacts < 3 ? clean + "  /  LINKED  " + mastery.Linked : "CONTROL  " + mastery.Grade + "  /  " + clean + "  /  LINKED  " + mastery.Linked;
            if (selected != Sector.Endless)
            {
                overTitle.text = finished ? success ? "SECTOR CLEARED" : "TARGET REACHED" : "RUN ENDED";
                overBest.text = Sectors.Title(selected);
            }
            if (assisted) overTitle.text = "ASSISTED RUN";
            if(Sectors.ChoiceGoal(selected)>0)overGoal.text+=" / ROUTES "+mastery.Choices;
            int stars = Sectors.ClearStars(mastery.Clean, mastery.Contacts);
            runTip.text = finished ? success ? stars == 3 ? "3 / 3 MASTERY  /  SECTOR MASTERED" :
                stars + " / 3 MASTERY  /  Improve clean accuracy for 3 / 3." :
                "Reach the target with " + Sectors.CleanGoal(selected) + " clean contacts"+(Sectors.ChoiceGoal(selected)>0?" and "+Sectors.ChoiceGoal(selected)+" route choices.":".") :
                mastery.Contacts == 0 ? "Drag anywhere. The trail is safe; protect the arrow." :
                impact == BarrierKind.DoubleLock ? "Set up the second turn before the first gate passes." :
                impact == BarrierKind.SlidingGap || impact == BarrierKind.CompressionWave ? "Read the next opening. Use small corrections." :
                "Sensor pads reward precision. Follow the open road.";
        }

        public void CosmeticReward(string name)
        {
            cosmeticReward.gameObject.SetActive(true);
            runTip.text=name+" FINISH UNLOCKED  /  EQUIP IN GARAGE";
        }

        public void PrepareResume(bool preparing, bool restoreCard = true)
        {
            preparingResume = preparing;
            readyFade = 0;
            if (pauseCard)
            {
                var card = Group(pauseCard);
                card.alpha = !preparing && restoreCard ? 1 : 0;
                card.blocksRaycasts = card.interactable = !preparing && restoreCard;
            }
            if (resumeReady) { resumeReady.gameObject.SetActive(preparing); Group(resumeReady).alpha = 0; }
        }

        public void PickupPoints(Vector2 world, int points, Camera camera)
        {
            if (state != RunState.Playing) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Content(RunState.Playing),
                camera.WorldToScreenPoint(world), null, out Vector2 at)) return;
            int i = pickupCursor++ % pickupLabels.Length;
            pickupStarts[i] = at + Vector2.up * 12;
            pickupLife[i] = .65f;
            pickupLabels[i].text = "+" + points;
            pickupLabels[i].color = Cyan;
            pickupLabels[i].rectTransform.anchoredPosition = pickupStarts[i];
            pickupLabels[i].gameObject.SetActive(true);
        }

        public void OpenSettings(bool sound, bool vibration, bool hasPrivacy)
        {
            BeginModal();
            modal.gameObject.SetActive(true);
            settings.gameObject.SetActive(true);
            namePanel.gameObject.SetActive(false);
            sectorsPanel.gameObject.SetActive(false);
            garagePanel.gameObject.SetActive(false);
            Settings(sound, vibration, hasPrivacy);
            RefreshBanner();
        }

        public void OpenName()
        {
            BeginModal();
            modal.gameObject.SetActive(true);
            settings.gameObject.SetActive(false);
            namePanel.gameObject.SetActive(true);
            sectorsPanel.gameObject.SetActive(false);
            garagePanel.gameObject.SetActive(false);
            nameNote.text = "";
            RefreshBanner();
        }

        public void NameError() => nameNote.text = "Enter a nickname to continue.";
        public void OpenSectors(Sector selected, SaveData profile)
        {
            if (!modal.gameObject.activeSelf || !sectorsPanel.gameObject.activeSelf) BeginModal();
            modal.gameObject.SetActive(true); settings.gameObject.SetActive(false); namePanel.gameObject.SetActive(false);
            sectorsPanel.gameObject.SetActive(true);garagePanel.gameObject.SetActive(false);
            for (int i = 0; i < Sectors.Count; i++)
            {
                var item = (Sector)i; bool unlocked = Sectors.Unlocked(profile, item);
                sectorButtons[i].interactable = unlocked ? item != selected : profile.energyBalance >= Sectors.Cost(item);
                sectorActions[i].text = unlocked ? item == selected ? "SELECTED" : "SELECT" : "UNLOCK " + Sectors.Cost(item);
                int stars = Sectors.Stars(profile, item);
                sectorStatus[i].text = !unlocked ? profile.energyBalance >= Sectors.Cost(item) ? "READY TO UNLOCK" : "Earn " + (Sectors.Cost(item) - profile.energyBalance) + " more energy" :
                    item == Sector.Endless ? "BEST  " + DistanceText(profile.roadBestDistance) : stars == 0 ? "NOT CLEARED" :
                    stars + " / 3   ·   CLEAN " + Sectors.BestClean(profile, item);
            }
            sectorWallet.text = "ENERGY BANK  " + profile.energyBalance.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            RefreshBanner();
        }
        public void OpenGarage(SaveData profile)
        {
            if(!modal.gameObject.activeSelf||!garagePanel.gameObject.activeSelf)BeginModal();
            modal.gameObject.SetActive(true);settings.gameObject.SetActive(false);namePanel.gameObject.SetActive(false);sectorsPanel.gameObject.SetActive(false);
            garagePanel.gameObject.SetActive(true);dartPanel.gameObject.SetActive(true);medalPanel.gameObject.SetActive(false);
            for(int i=0;i<3;i++)
            {
                bool owned=RoadRewards.Owned(profile,i),equipped=profile.equippedStyle==i;
                styleButtons[i].interactable=owned&&!equipped;styleActions[i].text=equipped?"EQUIPPED":owned?"EQUIP":"LOCKED";
                styleStates[i].text=owned?"OWNED":"MASTERY REWARD";
            }
            for(int i=0;i<6;i++)
            {
                var sector=(Sector)(i+3);int stars=Sectors.Stars(profile,sector);
                medals[i].text=stars==0?"NOT CLEARED":stars+" / 3 MASTERY";
                medalArt[i].Level=stars;medalArt[i].SetVerticesDirty();
            }
            RefreshBanner();
        }
        public void CloseModal() { modalClosing = true; }

        void BeginModal()
        {
            modalClosing = false;
            modalProgress = 0;
            modalFade.alpha = 0;
        }

        static CanvasGroup Group(RectTransform rect)
        {
            var group = rect.GetComponent<CanvasGroup>();
            return group ? group : rect.gameObject.AddComponent<CanvasGroup>();
        }

        void FinishScreenExit()
        {
            if (exitingScreen < 0) return;
            exitFade.alpha = exitBackdrop.alpha = 1;
            exitFade.blocksRaycasts = exitBackdrop.blocksRaycasts = true;
            contents[exitingScreen].anchoredPosition = Vector2.zero;
            contents[exitingScreen].gameObject.SetActive(false);
            screens[exitingScreen].gameObject.SetActive(false);
            exitingScreen = -1;
        }
        void RefreshBanner() => banner.gameObject.SetActive(bannerHeight > 0 && !ModalOpen && (state == RunState.MainMenu || state == RunState.GameOver));

        RectTransform Content(RunState item) => contents[(int)item];

        void Header(RectTransform parent, string text, Color accent)
        {
            Tile(parent, accent, new Vector2(24, -39), new Vector2(6, 20), new Vector2(0, 1));
            var header = Label(parent, text, 14, Muted, new Vector2(135, -39), new Vector2(202, 30), anchor: new Vector2(0, 1));
            header.alignment = TextAnchor.MiddleLeft;
        }

        Text Status(RunState screen, string title, string subtitle)
        {
            var parent = Content(screen);
            Tile(parent, Panel, Vector2.zero, new Vector2(390, screen == RunState.WaitingForConnection ? 400 : 286));
            Label(parent, "PULSE RUSH    /    PASSAGES", 15, Cyan, new Vector2(0, 112), new Vector2(365, 27));
            var heading = Label(parent, title, 43, White, new Vector2(0, 52), new Vector2(396, 67), true);
            if (screen == RunState.ShowingAd) adTitle = heading;
            return Label(parent, subtitle, 19, Muted, new Vector2(0, -8), new Vector2(370, 42));
        }

        void HeroWave(RectTransform parent,Vector2 center)
        {
            var art=Frame(parent,"Road dart emblem");Fixed(art,Vector2.one*.5f,center,new Vector2(70,68));
            menuDart=art.gameObject.AddComponent<ArrowBadgeGraphic>();menuDart.raycastTarget=false;
        }

        InputField MakeInput(RectTransform parent)
        {
            var field = Tile(parent, Surface, new Vector2(0, 8), new Vector2(354, 60));
            field.GetComponent<Image>().raycastTarget = true;
            var input = field.gameObject.AddComponent<InputField>();
            input.targetGraphic = field.GetComponent<Image>();
            input.characterLimit = SaveStore.NicknameLimit;
            input.lineType = InputField.LineType.SingleLine;
            input.textComponent = Label(field, "", 23, White, Vector2.zero, new Vector2(322, 53));
            input.textComponent.supportRichText = false;
            input.placeholder = Label(field, "Nickname", 21, Muted, Vector2.zero, new Vector2(322, 53));
            input.textComponent.alignment = TextAnchor.MiddleLeft;
            ((Text)input.placeholder).alignment = TextAnchor.MiddleLeft;
            return input;
        }

        SettingSwitch SwitchAt(RectTransform parent, string caption, Action action)
        {
            var row = Tile(parent, Surface, Vector2.zero, new Vector2(354, 50));
            row.name = caption;
            var text = Label(row, caption, 18, White, new Vector2(-32, 0), new Vector2(244, 30));
            text.alignment = TextAnchor.MiddleLeft;
            var track = Tile(row, Line, new Vector2(132, 0), new Vector2(44, 25));
            NeonStyle.Round(track.GetComponent<Image>(), 12);
            var thumb = Tile(track, White, new Vector2(-9, 0), new Vector2(19, 19));
            thumb.GetComponent<Image>().sprite = Resources.Load<Sprite>("Art/Disc");
            var toggle = row.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = row.GetComponent<Image>();
            toggle.navigation = new Navigation { mode = Navigation.Mode.None };
            toggle.transition = Selectable.Transition.None;
            row.GetComponent<Image>().raycastTarget = true;
            var control = new SettingSwitch { toggle = toggle, rect = row, thumb = thumb, track = track.GetComponent<Image>() };
            toggle.onValueChanged.AddListener(value => { SetSwitch(control, value); action(); });
            return control;
        }

        static void SetSwitch(SettingSwitch control, bool on)
        {
            control.toggle.SetIsOnWithoutNotify(on);
            control.thumb.anchoredPosition = new Vector2(on ? 9 : -9, 0);
            control.track.color = on ? Cyan : Line;
        }

        Button ButtonAt(RectTransform parent, string caption, Vector2 at, Vector2 size, Color fill,
            Action action, out Text label, Vector2? anchor = null)
        {
            var rect = Tile(parent, fill, at, size, anchor);
            rect.name = caption;
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            rect.gameObject.AddComponent<ButtonMotion>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.colors = new ColorBlock {
                normalColor = Color.white, highlightedColor = Color.white,
                pressedColor = new Color(.88f, .96f, 1), selectedColor = Color.white,
                disabledColor = new Color(1, 1, 1, .42f), colorMultiplier = 1, fadeDuration = .10f
            };
            if (fill == Cyan)
            {
                var shadow = rect.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(Cyan.r, Cyan.g, Cyan.b, .14f);
                shadow.effectDistance = new Vector2(0, -2);
            }
            button.onClick.AddListener(() => action());
            label = Label(rect, caption, size.x <= 130 ? 15 : 22, fill == Cyan ? PulseArt.Ink : White,
                Vector2.zero, size - new Vector2(10, 4), true);
            return button;
        }

        Text Label(RectTransform parent, string value, int size, Color color, Vector2 at, Vector2 bounds,
            bool display = false, Vector2? anchor = null)
        {
            var rect = Frame(parent, value.Length == 0 ? "Label" : value);
            Fixed(rect, anchor ?? Vector2.one * .5f, at, bounds);
            var label = rect.gameObject.AddComponent<Text>();
            label.text = value;
            label.font = display ? displayFont : bodyFont;
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = color;
            label.supportRichText = false;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }

        static RectTransform Tile(RectTransform parent, Color color, Vector2 at, Vector2 size, Vector2? anchor = null)
        {
            var rect = Frame(parent, "Panel");
            Fixed(rect, anchor ?? Vector2.one * .5f, at, size);
            var image = AddImage(rect, color, false);
            if (size.x >= 56 && size.y >= 36)
                NeonStyle.Round(image, size.x < 150 ? size.y >= 70 ? 18 : 12 : size.y < 70 ? 16 : 20);
            return rect;
        }

        static Image AddImage(RectTransform rect, Color color, bool raycast)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        static RectTransform Frame(Transform parent, string title)
        {
            var rect = new GameObject(title, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        void OnDestroy()
        {
            if (canvas) Destroy(canvas.gameObject);
        }

        static void Fixed(RectTransform rect, Vector2 anchor, Vector2 at, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = at;
            rect.sizeDelta = size;
        }
    }
}
