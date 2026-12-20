#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using Unity.Profiling;

namespace PulseRush.Tests
{
    public sealed class RunFlowTests
    {
        [UnityTest]
        public IEnumerator OfflineRunsContactsSectorsAndRestartFollowRunRules()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PULSE_RUSH_QA_CAPTURE")))
            {
                UnityEditor.PlayModeWindow.SetViewType(UnityEditor.PlayModeWindow.PlayModeViewTypes.GameView);
                UnityEditor.PlayModeWindow.SetCustomRenderingResolution(540, 960, "Pulse Rush QA Portrait");
                for (int frame = 0; frame < 5; frame++) yield return null;
            }
            string folder = Path.Combine(Path.GetTempPath(), "pulse-flow-" + Guid.NewGuid().ToString("N"));
            var root = new GameObject("Isolated Pulse Rush");
            root.SetActive(false);
            var pilot = new GameObject("Pilot");
            pilot.transform.SetParent(root.transform, false);
            var player = pilot.AddComponent<PlayerController>();
            pilot.AddComponent<LightningVisual>();
            var manager = root.AddComponent<GameManager>();
            var network = root.AddComponent<NetworkManager>();
            var ads = root.AddComponent<AdManager>();
            var score = root.AddComponent<ScoreManager>();
            var save = root.AddComponent<SaveManager>();
            root.AddComponent<DifficultyManager>();
            root.AddComponent<ObstacleSpawner>();
            var ui = root.AddComponent<UIManager>();
            root.AddComponent<AudioManager>();
            SetField(save, "editorSaveDirectory", folder);
            SetField(network, "editorProbe", NetworkManager.ProbeMode.SimulateOffline);
            SetField(ads, "editorReward", MockReward.Unavailable);
            root.SetActive(true);
            try
            {
                var uiRoot = ((Canvas)Field(ui, "canvas").GetValue(ui)).gameObject;
                yield return Wait(() => manager.State == RunState.MainMenu);
                Assert.That(ui.ModalOpen, Is.False, "A name must not block the first run.");
                manager.OpenName();
                manager.ChooseName("PILOT 01");
                yield return Wait(() => !ui.ModalOpen);
                yield return null;
                Assert.That(IsBannerVisible(uiRoot), Is.True);
                AssertBannerClearance(uiRoot, "START RUN");
                yield return null;Canvas.ForceUpdateCanvases();
                var emblem=uiRoot.GetComponentsInChildren<ArrowBadgeGraphic>().Single();
                var emblemMesh=emblem.canvasRenderer.GetMesh();
                Assert.That(emblemMesh,Is.Not.Null);
                Assert.That(emblemMesh.vertexCount,Is.GreaterThan(8),"Menu dart emblem is empty.");
                yield return Capture("01-menu");

                manager.OpenSettings();
                Assert.That(ui.ModalOpen, Is.True);
                Assert.That(IsBannerVisible(uiRoot), Is.False);
                var controlSensitivity = uiRoot.GetComponentsInChildren<Slider>().Single();
                controlSensitivity.value = 1.25f;
                Assert.That(save.Profile.sensitivity, Is.EqualTo(1.25f));
                controlSensitivity.value = 1;
                yield return Capture("01b-settings");
                manager.CloseSettings();
                yield return Wait(() => !ui.ModalOpen);
                yield return null;
                Assert.That(IsBannerVisible(uiRoot), Is.True);

                manager.NewRun();
                yield return Wait(() => manager.State == RunState.Playing);
                Assert.That(IsBannerVisible(uiRoot), Is.False);
                SetField(network, "editorProbe", NetworkManager.ProbeMode.SimulateOffline);
                Assert.That(save.Profile.movementLessonComplete, Is.False);
                Assert.That(root.GetComponentsInChildren<ObstacleController>(), Is.Empty);
                yield return Capture("02-movement");
                player.Place(player.X, 1.6f);
                yield return Wait(() => (int)Field(manager, "lessonStep").GetValue(manager) == 2);
                Assert.That(save.Profile.movementLessonComplete, Is.False);
                player.Place(player.X, -1.6f);
                yield return Wait(() => manager.TutorialStep == 3);
                Assert.That(save.Profile.pulseLessonComplete, Is.False);
                var lesson = NextChain(root, player);
                yield return Capture("03-collection-lesson");
                for (int index = 0; index < 3; index++)
                {
                    player.Place(player.X, lesson.NodeY(index));
                    int expectedPickups = index + 1;
                    if (index < 2) yield return Wait(() => lesson.ChainCount == expectedPickups);
                    else yield return Wait(() => manager.TutorialStep == 0);
                }
                Assert.That(score.Score, Is.Zero);
                Assert.That(new SaveStore(folder).Load().pulseLessonComplete, Is.True);
                Assert.That(new SaveStore(folder).Load().autoPulseLessonComplete, Is.True);
                Assert.That(new SaveStore(folder).Load().verticalFlightLessonComplete, Is.True);

                manager.SendMessage("OnApplicationPause", true);
                Assert.That(manager.State, Is.EqualTo(RunState.Paused));
                manager.SendMessage("OnApplicationPause", false);
                manager.Resume();
                Assert.That(manager.State, Is.EqualTo(RunState.Paused));
                Assert.That(manager.ResumePreparing, Is.True);
                yield return Wait(() => manager.State == RunState.Playing);

                var first = NextChain(root, player);
                for (int index = 0; index < ObstacleController.NodeCount; index++)
                {
                    player.Place(player.X, first.NodeY(index));
                    int expected = index + 1;
                    yield return Wait(() => score.Score == expected);
                }

                manager.enabled = false;
                var hud = uiRoot.GetComponentsInChildren<RectTransform>(true).Single(rect => rect.name == "Playing Content");
                Assert.That(hud.GetComponentsInChildren<Text>().Any(text => text.text == "SCORE" || text.text.Contains("CHAIN")), Is.False);
                Assert.That(hud.GetComponentsInChildren<Image>().Count(image => image.rectTransform.sizeDelta == new Vector2(6, 6)), Is.Zero);
                yield return Capture("04-playing");
                ui.SetProgress(999999, 999999, int.MaxValue, long.MaxValue);
                ui.Tick(.3f, false);
                Canvas.ForceUpdateCanvases();
                var scorePanel = hud.GetComponentsInChildren<RectTransform>().Single(rect => rect.name == "Distance HUD");
                var pauseBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(hud, ui.PauseControl);
                var scoreBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(hud, scorePanel);
                Assert.That(scoreBounds.max.x + 16, Is.LessThan(pauseBounds.min.x), "Large scores overlap the pause target.");
                Assert.That(scoreBounds.center.y, Is.EqualTo(pauseBounds.center.y).Within(.1f));
                yield return Capture("04b-score-large");
                ui.SetProgress(manager.Distance, save.Profile.bestDistance, score.Score, save.Profile.energyBalance);
                manager.enabled = true;
                Assert.That(uiRoot.GetComponentsInChildren<RadialChargeGraphic>(true), Is.Empty);
                var pause = uiRoot.GetComponentsInChildren<Button>(true).Single(button => button.name == "Pause");
                Assert.That(pause.GetComponentsInChildren<Text>().Any(text => text.text == "Pause"), Is.False);
                Assert.That(pause.GetComponentsInChildren<Image>().Count(image => image.name.StartsWith("Pause bar")), Is.EqualTo(2));
                ClickControl(pause, new Vector2(29, 0));
                Assert.That(manager.State, Is.EqualTo(RunState.Paused));
                float pausedTime = (float)Field(manager, "elapsed").GetValue(manager);
                float pausedX = first.X, pausedY = player.Y;
                double pausedDistance = manager.Distance;
                long pausedBank = save.Profile.energyBalance;
                int pausedScore = score.Score;
                yield return Capture("05-paused");
                yield return new WaitForSecondsRealtime(.25f);
                Assert.That((float)Field(manager, "elapsed").GetValue(manager), Is.EqualTo(pausedTime));
                Assert.That(first.X, Is.EqualTo(pausedX));
                Assert.That(player.Y, Is.EqualTo(pausedY));
                Assert.That(score.Score, Is.EqualTo(pausedScore));
                Assert.That(manager.Distance, Is.EqualTo(pausedDistance));
                Assert.That(save.Profile.energyBalance, Is.EqualTo(pausedBank));
                Assert.That(IsBannerVisible(uiRoot), Is.False);
                manager.SendMessage("OnApplicationPause", true);
                manager.Resume();
                Assert.That(manager.State, Is.EqualTo(RunState.Paused));
                manager.SendMessage("OnApplicationPause", false);
                var resume = uiRoot.GetComponentsInChildren<Button>(true).Single(button => button.name == "RESUME");
                ClickControl(resume);
                Assert.That(manager.State, Is.EqualTo(RunState.Paused));
                Assert.That(manager.ResumePreparing, Is.True);
                yield return Capture("05b-resume-ready");
                yield return new WaitForSecondsRealtime(.15f);
                Assert.That(first.X, Is.EqualTo(pausedX));
                manager.SendMessage("OnApplicationPause", true);
                Assert.That(manager.ResumePreparing, Is.False);
                manager.SendMessage("OnApplicationPause", false);
                ClickControl(resume);
                yield return Wait(() => manager.State == RunState.Playing);
                var pausedContent = uiRoot.GetComponentsInChildren<RectTransform>(true).Single(rect => rect.name == "Paused Content");
                Assert.That(pausedContent.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
                yield return Wait(() => !pausedContent.gameObject.activeSelf);
                yield return HitWall(player);
                yield return Wait(() => manager.State == RunState.GameOver);
                int runScore = score.Score;
                double runDistance = manager.Distance;
                Assert.That(save.Profile.energyBalance, Is.EqualTo((long)runScore));
                Assert.That(manager.Distance, Is.EqualTo(root.GetComponent<ObstacleSpawner>().DistanceMeters).Within(.00001));
                Assert.That(runScore, Is.GreaterThanOrEqualTo(3));
                Assert.That(IsBannerVisible(uiRoot), Is.True);
                AssertBannerClearance(uiRoot, "RESTART");
                yield return Capture("06-game-over");
                manager.ContinueRun();
                Assert.That(manager.State, Is.EqualTo(RunState.GameOver));

                SetField(ads, "editorReward", MockReward.Failed);
                manager.ContinueRun();
                yield return Wait(() => manager.State == RunState.GameOver);
                Assert.That(score.Score, Is.EqualTo(runScore));

                SetField(ads, "editorReward", MockReward.Available);
                yield return null;
                manager.ContinueRun();
                Assert.That(manager.State, Is.EqualTo(RunState.ShowingAd));
                Assert.That(IsBannerVisible(uiRoot), Is.False);
                yield return Wait(() => manager.State == RunState.Playing);
                Assert.That(score.Score, Is.EqualTo(runScore));
                yield return HitWall(player);
                yield return Wait(() => manager.State == RunState.GameOver);
                manager.ContinueRun();
                Assert.That(manager.State, Is.EqualTo(RunState.GameOver));
                Assert.That(score.Best, Is.GreaterThanOrEqualTo(runScore));
                Assert.That(save.Profile.energyBalance, Is.EqualTo((long)score.Score), "Continue must not credit earlier pickups twice.");
                Assert.That(manager.Distance, Is.GreaterThanOrEqualTo(runDistance), "Continue must preserve the traveled distance.");
                runScore = score.Score;
                long bankBeforeRestart = save.Profile.energyBalance;

                double pureBeforeRestart = save.Profile.roadBestDistance;
                Assert.That(pureBeforeRestart, Is.LessThan(manager.Distance), "Assisted distance must not inflate the pure record.");
                manager.NewRun();
                yield return Wait(() => manager.State == RunState.Playing);
                Assert.That(score.Score, Is.Zero);
                Assert.That(save.Profile.energyBalance, Is.EqualTo(bankBeforeRestart));
                Assert.That(new SaveStore(folder).Load().bestDistance, Is.GreaterThan(0));
                Assert.That(new SaveStore(folder).Load().energyBalance, Is.EqualTo(save.Profile.energyBalance));
                Assert.That(manager.TutorialStep, Is.Zero);

                manager.PauseRun();
                yield return null;
                SetField(network, "editorProbe", NetworkManager.ProbeMode.SimulateOffline);
                var restartPaused = uiRoot.GetComponentsInChildren<Button>(true).Single(button => button.name == "Restart paused");
                ClickControl(restartPaused);
                yield return Wait(() => manager.State == RunState.Playing);
                Assert.That(score.Score, Is.Zero);
                manager.PauseRun();
                yield return null;
                var pauseHome = uiRoot.GetComponentsInChildren<Button>(true).Single(button => button.name == "Pause home");
                ClickControl(pauseHome);
                Assert.That(manager.State, Is.EqualTo(RunState.MainMenu));
                Assert.That(root.GetComponentsInChildren<ObstacleController>(), Is.Empty);
                save.Profile.legacyRelayBestScore = 58;
                save.Commit();
                ui.SetLegacyBest(58);
                yield return Capture("01c-historical-record");
                manager.OpenSettings();
                yield return null;
                var sound = uiRoot.GetComponentsInChildren<Toggle>().Single(toggle => toggle.name == "Sound effects");
                bool originalSound = save.Profile.sound;
                ClickControl(sound);
                Assert.That(save.Profile.sound, Is.EqualTo(!originalSound));
                ClickControl(sound);
                Assert.That(save.Profile.sound, Is.EqualTo(originalSound));
                yield return Capture("01d-settings-history");
                manager.enabled = false;
                ui.Settings(originalSound, save.Profile.vibration, true);
                yield return Capture("01e-settings-privacy");
                manager.enabled = true;
                manager.CloseSettings();
                yield return Wait(() => !ui.ModalOpen);
                yield return null;
                save.Profile.energyBalance = 200;
                manager.OpenSectors();
                yield return Capture("09-sectors");
                yield return VerifyRoadListGesture(uiRoot);
                var selectRelay = uiRoot.GetComponentsInChildren<Button>(true).Single(button => button.name == "Select sector 1");
                var relayScroll=uiRoot.GetComponentsInChildren<ScrollRect>(true).Single();
                relayScroll.verticalNormalizedPosition=1-Mathf.Clamp01(Array.IndexOf(Sectors.BrowseOrder,Sector.Relay)*158f/(Sectors.Count*158-12-470));
                yield return null;ClickControl(selectRelay);
                Assert.That(save.Profile.energyBalance, Is.EqualTo(160));
                Assert.That(manager.SelectedSector, Is.EqualTo(Sector.Relay));
                manager.SelectSector(1);
                Assert.That(save.Profile.energyBalance, Is.EqualTo(160), "An unlocked sector cannot be charged again.");
                yield return Capture("09b-relay-selected");
                manager.CloseSettings(); yield return Wait(() => !ui.ModalOpen);
                yield return null;
                manager.NewRun(); yield return Wait(() => manager.State == RunState.Playing);
                manager.enabled = false;
                var step = (Action)Delegate.CreateDelegate(typeof(Action), manager, FieldMethod(manager, "StepRun"));
                int steps = 0;
                while (manager.State == RunState.Playing && steps++ < 10000)
                {
                    var section = root.GetComponentsInChildren<ObstacleController>().Where(c => c.X <= player.X + .002f && c.End >= player.X - .002f).OrderByDescending(c => c.X).FirstOrDefault();
                    Assert.That(section, Is.Not.Null, "A fixed course has a gap larger than numerical tolerance.");
                    float atSeconds = (float)Field(manager, "elapsed").GetValue(manager) + 1f / 120;
                    player.Place(player.X, section.RouteSafeY(player.X - section.X, atSeconds));
                    step();
                }
                Assert.That(manager.State, Is.EqualTo(RunState.GameOver));
                Assert.That((bool)Field(manager, "sectorSuccess").GetValue(manager), Is.True, "The fixed Relay route must be completable without a shield.");
                Assert.That(save.Profile.relayStars, Is.GreaterThanOrEqualTo(1));
                Assert.That(uiRoot.GetComponentsInChildren<Text>().Any(t => t.text == "SECTOR CLEARED"), Is.True);
                manager.ContinueRun(); Assert.That(manager.State, Is.EqualTo(RunState.GameOver));
                Assert.That(save.Profile.relayStars, Is.EqualTo(3));
                ui.Tick(.4f, false);
                yield return Capture("10-relay-cleared");
                manager.enabled = true;
                manager.Home(); manager.OpenSectors(); manager.SelectSector(2);
                yield return Capture("11-flux-selected");
                manager.CloseSettings(); yield return Wait(() => !ui.ModalOpen); yield return null;
                manager.NewRun(); yield return Wait(() => manager.State == RunState.Playing);
                manager.enabled = false; steps = 0;
                while (manager.State == RunState.Playing && steps++ < 10000)
                {
                    var section = root.GetComponentsInChildren<ObstacleController>().Where(c => c.X <= player.X + .002f && c.End >= player.X - .002f).OrderByDescending(c => c.X).FirstOrDefault();
                    Assert.That(section, Is.Not.Null, "A fixed course has a gap larger than numerical tolerance.");
                    float atSeconds = (float)Field(manager, "elapsed").GetValue(manager) + 1f / 120;
                    player.Place(player.X, section.RouteSafeY(player.X - section.X, atSeconds)); step();
                }
                Assert.That((bool)Field(manager, "sectorSuccess").GetValue(manager), Is.True, "The fixed Flux route must be completable without a shield.");
                Assert.That(save.Profile.fluxStars, Is.EqualTo(3));
                ui.Tick(.4f, false); yield return Capture("12-flux-cleared");
                manager.enabled = true; manager.Home(); manager.OpenSectors();
                yield return Capture("13-sector-progress");
                manager.CloseSettings(); yield return Wait(()=>!ui.ModalOpen); yield return null;
                save.Profile.energyBalance+=3000;
                var pool=root.GetComponentsInChildren<ObstacleController>(true);
                var targetField=Field(player,"target");
                int capturedRoutes=0;
                for(int id=3;id<Sectors.Count;id++)
                {
                    manager.OpenSectors();
                    var scroll=uiRoot.GetComponentsInChildren<ScrollRect>(true).Single();
                    scroll.verticalNormalizedPosition=1-Mathf.Clamp01(Array.IndexOf(Sectors.BrowseOrder,(Sector)id)*158f/(Sectors.Count*158-12-470));
                    yield return null;
                    ClickControl(uiRoot.GetComponentsInChildren<Button>(true).Single(b=>b.name=="Select sector "+id));
                    yield return Capture("road-selected-"+(Sector)id);
                    manager.CloseSettings();yield return Wait(()=>!ui.ModalOpen);yield return null;
                    manager.NewRun();yield return Wait(()=>manager.State==RunState.Playing);
                    manager.enabled=false;steps=0;
                    while(manager.State==RunState.Playing&&steps++<15000)
                    {
                        var section=pool.Where(c=>c.isActiveAndEnabled&&c.X<=player.X+.002f&&c.End>=player.X-.002f).OrderByDescending(c=>c.X).FirstOrDefault();
                        Assert.That(section,Is.Not.Null,"Missing road section in "+(Sector)id);
                        float offset=player.X-section.X,seconds=(float)Field(manager,"elapsed").GetValue(manager)+1f/120;
                        float desired=section.RouteSafeY(offset+4*.10f,seconds+.10f);
                        if(section.Kind==BarrierKind.RouteSwitch&&offset<section.Plan.Length*.25f&&offset>section.Plan.Length*.04f)desired=section.Plan.Side*1.45f;
                        targetField.SetValue(player,Mathf.MoveTowards(player.Y,desired,player.Speed*.70f/120));
                        step();
                        if(id==(int)Sector.Switchyard&&section.Kind==BarrierKind.RouteSwitch&&section.SelectedRoute!=0&&offset>section.Plan.Length*RouteRules.Selector+2)
                        {
                            int bit=section.SelectedRoute>0?1:2;
                            if((capturedRoutes&bit)==0)
                            {capturedRoutes|=bit;ui.Tick(.3f,false);yield return Capture(section.SelectedRoute>0?"road-choice-left":"road-choice-right");}
                        }
                    }
                    if(manager.State==RunState.Crashing){yield return Wait(()=>manager.State==RunState.GameOver);}
                    ui.Tick(.4f,false);
                    yield return Capture("road-report-"+(Sector)id);
                    Assert.That((bool)Field(manager,"sectorSuccess").GetValue(manager),Is.True,"Authored course failed: "+(Sector)id+" at "+manager.Distance);
                    Assert.That(Sectors.Stars(save.Profile,(Sector)id),Is.EqualTo(3),"A finite-speed clean line should master "+(Sector)id);
                    Debug.Log("Road course complete "+(Sector)id+": "+manager.Distance+" m, "+Field(manager,"elapsed").GetValue(manager)+" seconds.");
                    manager.enabled=true;manager.Home();
                }
                Assert.That(RoadRewards.Owned(save.Profile,2),Is.True);
                manager.OpenGarage();yield return Capture("road-garage");
                ClickControl(uiRoot.GetComponentsInChildren<Button>(true).Single(b=>b.name=="Equip style 2"));
                Assert.That(save.Profile.equippedStyle,Is.EqualTo(2));
                var reopened=new SaveStore(folder).Load();
                Assert.That(reopened.equippedStyle,Is.EqualTo(2));Assert.That(reopened.roadStars.All(n=>n==3),Is.True);
                var soundEngine=root.GetComponent<AudioManager>();soundEngine.ResetRunMusic();
                for(int n=0;n<6;n++)soundEngine.ContactQuality(true);
                soundEngine.Tick(2,true,false);
                Assert.That(((AudioSource)Field(soundEngine,"resonanceSource").GetValue(soundEngine)).volume,Is.GreaterThan(.1f));
                soundEngine.Music=false;soundEngine.Tick(2,true,false);
                Assert.That(((AudioSource)Field(soundEngine,"resonanceSource").GetValue(soundEngine)).volume,Is.Zero);
                soundEngine.Music=save.Profile.music;soundEngine.ResetRunMusic();
                Assert.That(player.GetComponent<LightningVisual>().Style,Is.EqualTo(2));
                yield return Capture("road-apex-equipped");
                ClickControl(uiRoot.GetComponentsInChildren<Button>(true).Single(b=>b.name=="ROAD MEDALS"));
                yield return Capture("road-medals");
                manager.CloseSettings();yield return Wait(()=>!ui.ModalOpen);yield return null;
                manager.OpenSectors();
                manager.SelectSector(0); manager.CloseSettings();
                yield return Wait(() => !ui.ModalOpen); yield return null;
                manager.NewRun();
                yield return Wait(() => manager.State == RunState.Playing);
                player.Place(player.X, 0);
                player.BeginDrag(-2, 0, false);
                player.DragPointer(-2, -Screen.width * .50f, Screen.width, -4.75f, 4.75f);
                yield return Wait(() => manager.State == RunState.Crashing);
                Assert.That(player.Y, Is.InRange(3.40f,3.43f), "Crash should stop at the first wall contact, not at the end of a swipe.");
                Assert.That(Vector2.Distance(root.GetComponent<ObstacleSpawner>().ImpactPoint,
                    new Vector2(player.X, player.Y)), Is.LessThan(.001f));
                yield return Capture("07-first-contact");
                yield return Wait(() => manager.State == RunState.GameOver);
                manager.NewRun();
                yield return Wait(() => manager.State == RunState.Playing);
                if (Environment.GetEnvironmentVariable("PULSE_RUSH_PROFILE") == "1")
                {
                    SetField(manager, "shield", 999f);
                    player.Place(player.X, 0);
                    using var simulation = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "PulseRush.Simulation", 16);
                    using var feedback = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "PulseRush.Feedback", 16);
                    long simulationPeak = 0, feedbackPeak = 0;
                    for (int frame = 0; frame < 180; frame++)
                    {
                        yield return null;
                        simulationPeak = Math.Max(simulationPeak, simulation.LastValue);
                        feedbackPeak = Math.Max(feedbackPeak, feedback.LastValue);
                    }
                    Assert.That(simulation.Valid && feedback.Valid, Is.True);
                    Debug.Log("Pulse Rush Editor CPU marker peaks in nanoseconds. Simulation " +
                        simulationPeak + ", feedback " + feedbackPeak + ".");
                }
                if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PULSE_RUSH_QA_CAPTURE")))
                {
                    manager.enabled = false;
                    var spawner = root.GetComponent<ObstacleSpawner>();
                    spawner.Clear();
                    var preview = root.GetComponentsInChildren<ObstacleController>(true).First();
                    var visual = player.GetComponent<LightningVisual>();
                    ui.SetProgress(842, 1250, 29, 482);
                    ui.Feedback("");
                    root.GetComponentInChildren<FeedbackEffects>().Tick(2);
                    foreach (var definition in Resources.LoadAll<PatternDefinition>("Patterns"))
                    {
                        var library = new[] { definition };
                        var measure = new PatternPlanner(library, 41, 0).Next(0, 120, 5, player.Speed, .34f, 2);
                        float previewOffset = definition.kind == BarrierKind.EnergyFront ? .38f :
                            definition.kind >= BarrierKind.EnergyIsland ? .36f : .28f;
                        float origin = player.X - measure.Length * previewOffset;
                        var plan = new PatternPlanner(library, 41, 0).Next(origin, 120, 5, player.Speed, .34f, 2);
                        preview.Spawn(plan, 0, 120, player.X, 3.4f, Camera.main.orthographicSize);
                        player.Place(player.X, plan.SafeY(player.X - origin, 120));
                        visual.ResetTrail(player.Y);
                        Assert.That(preview.Clearance(player.X, player.Y), Is.GreaterThan(.5f));
                        yield return Capture("passage-" + definition.kind);
                        if (definition.kind == BarrierKind.EnergyFront)
                        {
                            float old = player.Y;
                            player.Place(player.X, plan.Side * .9f);
                            preview.Step(1.4f, 120.4f, new Vector2(player.X, old), new Vector2(player.X, player.Y),
                                true, false, Vector2.zero, Vector2.zero, _ => { }, out _);
                            visual.ResetTrail(player.Y);
                            Assert.That(preview.GetComponentInChildren<PassageFeatures>().FrontLive, Is.True);
                            yield return Capture("passage-EnergyFront-Live");
                        }
                        preview.gameObject.SetActive(false);
                    }
                    ui.PickupPoints(new Vector2(player.X + .8f, player.Y), 2, Camera.main);
                    ui.Tick(.15f, false);
                    yield return Capture("08-bonus-points");
                    var wave = Resources.LoadAll<PatternDefinition>("Patterns").Single(item => item.kind == BarrierKind.WaveTunnel);
                    foreach (var size in new[] { new Vector2Int(540, 1200), new Vector2Int(768, 1024), new Vector2Int(360, 640) })
                    {
                        UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)size.x, (uint)size.y, "Vertical Flight QA");
                        for (int frame = 0; frame < 5; frame++) yield return null;
                        manager.SendMessage("Layout");
                        Rect pixels = Camera.main.pixelRect;
                        Debug.Log("Pulse viewport QA " + size + ": screen " + Screen.width + "x" + Screen.height + " safe " + Screen.safeArea + " camera " + Camera.main.rect + " pixels " + pixels);
                        Assert.That(pixels.width / pixels.height, Is.EqualTo(FlightView.ReferenceAspect).Within(.001f));
                        float pilotX = -Camera.main.orthographicSize * .4f;
                        var library = new[] { wave };
                        var measure = new PatternPlanner(library, 41, 0).Next(0, 120, 5, player.Speed, .34f, 2);
                        float origin = pilotX - measure.Length * .28f;
                        var plan = new PatternPlanner(library, 41, 0).Next(origin, 120, 5, player.Speed, .34f, 2);
                        preview.Spawn(plan, 0, 120, pilotX, 3.4f, Camera.main.orthographicSize);
                        player.Place(pilotX, plan.SafeY(pilotX - origin, 120));
                        visual.ResetTrail(player.Y);
                        Assert.That(Camera.main.WorldToViewportPoint(player.transform.position).y, Is.EqualTo(.3f).Within(.001f));
                        Assert.That(preview.Clearance(player.X, player.Y), Is.GreaterThan(.5f));
                        ui.SetProgress(842, 1250, 29, 482);
                        yield return Capture("viewport-" + size.x + "x" + size.y);
                        preview.gameObject.SetActive(false);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.Destroy(root);
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        static MethodInfo FieldMethod(object instance, string name) => instance.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);

        static void ClickControl(Selectable control, Vector2? offset = null)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)control.transform;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(offset ?? Vector2.zero));
            var pointer = new PointerEventData(EventSystem.current) { position = screen, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits.Count, Is.GreaterThan(0), control.name + " has no touch target.");
            Assert.That(hits[0].gameObject.GetComponentInParent<Selectable>(), Is.EqualTo(control), control.name + " is covered by: " + string.Join(", ", hits.Select(hit => hit.gameObject.name)));
            ExecuteEvents.Execute(control.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        static IEnumerator VerifyRoadListGesture(GameObject uiRoot)
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            var scroll=uiRoot.GetComponentsInChildren<ScrollRect>(true).Single();
            var point=RectTransformUtility.WorldToScreenPoint(null,scroll.viewport.TransformPoint(new Vector3(0,-100,0)));
            var pointer=new PointerEventData(EventSystem.current){position=point,button=PointerEventData.InputButton.Left};
            var hits=new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer,hits);
            Assert.That(hits.Count,Is.GreaterThan(0));
            var receiver=ExecuteEvents.GetEventHandler<IDragHandler>(hits[0].gameObject);
            Assert.That(receiver,Is.EqualTo(scroll.gameObject),"A finger on the card background must reach the road list, not a modal behind it. Hit: "+hits[0].gameObject.name);
            pointer.pointerPressRaycast=hits[0];pointer.pressPosition=point;
            ExecuteEvents.Execute(receiver,pointer,ExecuteEvents.initializePotentialDrag);
            ExecuteEvents.Execute(receiver,pointer,ExecuteEvents.beginDragHandler);
            pointer.position+=Vector2.up*(220*uiRoot.GetComponent<Canvas>().scaleFactor);
            ExecuteEvents.Execute(receiver,pointer,ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(receiver,pointer,ExecuteEvents.endDragHandler);
            scroll.StopMovement();
            Assert.That(scroll.verticalNormalizedPosition,Is.LessThan(.85f),"An upward drag must reveal more roads.");
            scroll.verticalNormalizedPosition=1;
            yield return null;
        }

        static IEnumerator Capture(string name)
        {
            string directory = Environment.GetEnvironmentVariable("PULSE_RUSH_QA_CAPTURE");
            if (string.IsNullOrEmpty(directory)) yield break;
            Directory.CreateDirectory(directory);
            yield return new WaitForSecondsRealtime(.30f);
            var camera = Camera.main;
            var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            int width = Screen.width, height = Screen.height;
            Rect viewport = camera.pixelRect;
            int gameWidth = Mathf.Max(1, Mathf.RoundToInt(viewport.width)), gameHeight = Mathf.Max(1, Mathf.RoundToInt(viewport.height));
            var gameTarget = RenderTexture.GetTemporary(gameWidth, gameHeight, 24, RenderTextureFormat.ARGB32);
            var fullTarget = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            var previousRect = camera.rect;
            var uiCameraObject = new GameObject("QA overlay camera", typeof(Camera));
            var uiCamera = uiCameraObject.GetComponent<Camera>();
            uiCamera.enabled = false; uiCamera.orthographic = true; uiCamera.orthographicSize = 5;
            uiCamera.clearFlags = CameraClearFlags.Nothing; uiCamera.cullingMask = 1 << 5;
            uiCamera.targetTexture = fullTarget;
            var layers = new Dictionary<GameObject, int>();
            try
            {
                camera.targetTexture = gameTarget; camera.rect = new Rect(0, 0, 1, 1);
                camera.Render();
                Graphics.SetRenderTarget(fullTarget); GL.Clear(true, true, PulseArt.Ink);
                Graphics.SetRenderTarget(null);
                Graphics.CopyTexture(gameTarget, 0, 0, 0, 0, gameWidth, gameHeight, fullTarget, 0, 0,
                    Mathf.RoundToInt(viewport.x), Mathf.RoundToInt(viewport.y));
                foreach (var canvas in canvases)
                {
                    foreach (var child in canvas.GetComponentsInChildren<Transform>(true))
                    { layers[child.gameObject] = child.gameObject.layer; child.gameObject.layer = 5; }
                    canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.sortingOrder = 1000;
                    canvas.worldCamera = uiCamera; canvas.planeDistance = 1;
                }
                Canvas.ForceUpdateCanvases(); uiCamera.Render();
                RenderTexture.active = fullTarget;
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0); texture.Apply();
                File.WriteAllBytes(Path.Combine(directory, name + ".png"), texture.EncodeToPNG());
            }
            finally
            {
                foreach (var canvas in canvases) { canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 0; canvas.worldCamera = null; }
                foreach (var item in layers) if (item.Key) item.Key.layer = item.Value;
                camera.targetTexture = previousTarget; camera.rect = previousRect;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(gameTarget); RenderTexture.ReleaseTemporary(fullTarget);
                UnityEngine.Object.Destroy(texture); UnityEngine.Object.Destroy(uiCameraObject);
                Canvas.ForceUpdateCanvases();
            }
        }

        static IEnumerator HitWall(PlayerController player)
        {
            player.Place(player.X, 4.5f);
            yield return null;
        }

        static ObstacleController NextChain(GameObject root, PlayerController player) => root.GetComponentsInChildren<ObstacleController>()
            .Where(chain => chain.NodeWorldX(2) > player.X).OrderBy(chain => chain.NodeWorldX(0)).First();

        static bool IsBannerVisible(GameObject root) => Banner(root).gameObject.activeInHierarchy;

        static RectTransform Banner(GameObject root) => root.GetComponentsInChildren<RectTransform>(true)
            .First(rect => rect.name == "Reserved ad area");

        static void AssertBannerClearance(GameObject root, string buttonName)
        {
            Canvas.ForceUpdateCanvases();
            var button = root.GetComponentsInChildren<Button>().Single(item => item.name == buttonName);
            var corners = new Vector3[4];
            Banner(root).GetWorldCorners(corners);
            float bannerTop = corners[1].y;
            ((RectTransform)button.transform).GetWorldCorners(corners);
            Assert.That(corners[0].y, Is.GreaterThan(bannerTop));
        }

        static IEnumerator Wait(Func<bool> condition)
        {
            float until = Time.realtimeSinceStartup + 12;
            while (!condition() && Time.realtimeSinceStartup < until) yield return null;
            Assert.That(condition(), Is.True, "Timed out waiting for the run flow.");
        }

        static FieldInfo Field(object target, string name) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);

        static void SetField<T>(object target, string name, T value) => Field(target, name).SetValue(target, value);
    }
}
#endif
