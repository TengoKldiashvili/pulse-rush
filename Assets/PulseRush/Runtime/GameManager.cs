using System.Collections;
using UnityEngine;
using Unity.Profiling;

namespace PulseRush
{
    public sealed class GameManager : MonoBehaviour
    {
        static readonly ProfilerMarker SimulationMarker = new ProfilerMarker("PulseRush.Simulation");
        const float HalfHeight = 6;
        const float PhysicsStep = 1f / 120;
        const float ProtectionSeconds = 2;
        const float LessonTargetY = 1.5f;
        readonly Continuation continuation = new Continuation();
        readonly RunProgress progress = new RunProgress();
        readonly RunMastery mastery = new RunMastery();
        Sector sector;
        bool sectorFinished, sectorSuccess, contactHintShown, routeHintShown;
        float nextHud;
        int runSeed, runFrames, slowFrames;
        float frameSeconds, largestFrame;
        bool journalWritten;
        public Sector SelectedSector => sector;
        public SaveData Profile => save.Profile;
        public double Distance => progress.Distance;
        PlayerController player;
        LightningVisual lightning;
        ObstacleSpawner spawner;
        DifficultyManager difficulty;
        ScoreManager score;
        AdManager ads;
        SaveManager save;
        UIManager ui;
        AudioManager audioManager;
        Camera camera2D;
        Backdrop backdrop;
        FeedbackEffects effects;
        Transform lessonMarker;
        Rect safeArea;
        Vector2Int layoutSize;
        float left, right, bottom, top, playerX;
        float elapsed, accumulator, shield, feedbackSeconds, resumeSeconds;
        public bool ResumePreparing => resumeSeconds > 0;
        int lessonStep, lessonPickups;
        bool background, initialized, sealPending, tutorialFinishedPending;
        bool recordAnnounced;
        int seed;
        System.Action collectNode;
        System.Action<float> updateBannerHeight;
        public int TutorialStep => lessonStep;
        public RunState State { get; private set; } = RunState.Startup;

        void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.antiAliasing = 2;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            Input.simulateMouseWithTouches = true;
#if !UNITY_EDITOR
            Screen.orientation = ScreenOrientation.Portrait;
#endif
            player = GetComponentInChildren<PlayerController>();
            lightning = player.GetComponent<LightningVisual>();
            spawner = GetComponent<ObstacleSpawner>();
            difficulty = GetComponent<DifficultyManager>();
            score = GetComponent<ScoreManager>();
            ads = GetComponent<AdManager>();
            save = GetComponent<SaveManager>();
            ui = GetComponent<UIManager>();
            audioManager = GetComponent<AudioManager>();
            camera2D = CreateCamera();
            backdrop = new GameObject("Ambient field").AddComponent<Backdrop>();
            backdrop.transform.SetParent(transform, false);
            backdrop.Setup();
            effects = new GameObject("Feedback effects").AddComponent<FeedbackEffects>();
            effects.transform.SetParent(transform, false);
            effects.Setup();
            save.Setup();
            score.Setup(save.Profile.energyBestScore);
            progress.Setup(save.Profile.roadBestDistance);
            audioManager.Setup();
            ApplyPreferences();
            PlatformSupport.AmbientAudio();
            lightning.Setup();
            lightning.SetStyle(RoadRewards.Owned(save.Profile,save.Profile.equippedStyle)?save.Profile.equippedStyle:0);
            spawner.Setup(difficulty, player);
            spawner.Pickup += PickupFeedback;
            spawner.Contact += ContactFeedback;
            spawner.RouteChoice += RouteFeedback;
            lessonMarker = CreateLessonMarker();
            ads.Setup();
            ui.Setup(this);
            ui.SetLegacyBest(save.Profile.legacyRelayBestScore, save.Profile.energyBestScore);
            collectNode = CollectNode;
            updateBannerHeight = ui.SetBannerHeight;
            SetState(RunState.Startup);
            initialized = true;
        }

        void Start()
        {
            // Connectivity and ad availability never block the game.
            ads.Initialize();
            SetState(RunState.MainMenu);
        }

        Camera CreateCamera()
        {
            var backgroundCamera = new GameObject("Static display surround", typeof(Camera));
            backgroundCamera.transform.SetParent(transform, false);
            var surround = backgroundCamera.GetComponent<Camera>();
            surround.depth = -10; surround.cullingMask = 0;
            surround.clearFlags = CameraClearFlags.SolidColor; surround.backgroundColor = PulseArt.Ink;
            var go = new GameObject("Portrait Camera", typeof(Camera), typeof(AudioListener));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0, 0, -12);
            go.tag = "MainCamera";
            var cam = go.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = FlightView.ForwardHalfSpan(Screen.width, Screen.height);
            go.transform.localRotation = FlightView.CameraRotation;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = PulseArt.Ink;
            cam.allowHDR = false;
            cam.renderingPath = RenderingPath.Forward;
            cam.allowMSAA = true;
            return cam;
        }

        Transform CreateLessonMarker()
        {
            var marker = new GameObject("Movement target").transform;
            marker.SetParent(transform, false);
            for (int side = -1; side <= 1; side += 2)
            {
                var stroke = PulseArt.Tile(marker, PulseArt.Cyan, 5);
                PulseArt.Box(stroke, side * .11f, 0, .30f, .052f);
                stroke.transform.localRotation = Quaternion.Euler(0, 0, -side * 38);
            }
            return marker;
        }

        void Layout()
        {
            var size = new Vector2Int(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
            var area = Screen.safeArea;
            if (area.width <= 0 || area.height <= 0) area = new Rect(0, 0, size.x, size.y);
            if (layoutSize == size && safeArea == area) return;
            layoutSize = size;
            safeArea = area;
            float width = size.x, height = size.y;
            right = FlightView.ForwardHalfSpan(width, height);
            left = -right;
            playerX = Mathf.Lerp(left, right, .3f);
            // The rotated view maps model +Y to screen left; retain the original lateral course and its collision dimensions.
            bottom = -4.2f; top = 4.2f;
            camera2D.rect = FlightView.Viewport(safeArea, width, height);
            camera2D.aspect = FlightView.ReferenceAspect;
            camera2D.orthographicSize = right;
            player.CancelInput();
            player.ConfigureInput(camera2D.pixelWidth, save.Profile.sensitivity);
            ui.UpdateGeometry();
        }

        void Update()
        {
            Layout();
            bool atMenu = State == RunState.MainMenu || State == RunState.GameOver;
            ads.Tick(atMenu && !background && !ui.ModalOpen);
            if (atMenu)
            {
                ui.SetReward(sector == Sector.Endless && sealPending && ads.RewardReady, continuation.Used);
                if (ui.ModalOpen) RefreshSettings();
            }
            RefreshBanner();
            float uiDt = background ? 0 : Mathf.Min(Time.unscaledDeltaTime, .1f);
            audioManager.Tick(uiDt, State == RunState.Playing, background || State == RunState.Paused || State == RunState.ShowingAd);
            ui.Tick(uiDt, save.Profile.reducedEffects);
            if (!background && State != RunState.Paused) effects.Tick(uiDt);
            if (resumeSeconds > 0 && !background && State == RunState.Paused)
            {
                player.ReadInput(safeArea, bottom, top, null);
                resumeSeconds = Mathf.Max(0, resumeSeconds - uiDt);
                if (resumeSeconds == 0)
                {
                    accumulator = 0;
                    SetState(RunState.Playing, true);
                }
            }

            if (!background && Input.GetKeyDown(KeyCode.Escape))
            {
                if (ui.ModalOpen) CloseSettings();
                else if (State == RunState.Playing) PauseRun();
                else if (State == RunState.Paused) Resume();
                else if (State == RunState.GameOver) Home();
                return;
            }

            if (background || State != RunState.Playing) return;
            if (lessonStep == 0)
            {
                float frame = Time.unscaledDeltaTime;
                runFrames++; frameSeconds += frame; largestFrame = Mathf.Max(largestFrame, frame);
                if (frame > 1f / 30) slowFrames++;
            }
            player.SetX(playerX);
            player.ReadInput(safeArea, bottom, top, ui.PauseControl);
            float dt = Mathf.Min(Time.unscaledDeltaTime, .10f);
            float before = player.Y;
            accumulator += dt;
            while (accumulator >= PhysicsStep && State == RunState.Playing)
            {
                accumulator -= PhysicsStep;
                StepRun();
            }

            if (State != RunState.Playing) return;
            lightning.Paint(dt, player.Y, lessonStep == 0 ? difficulty.Speed((float)progress.Distance) : 0, shield > 0);
            backdrop.Draw(left, right, 0);
            if (lessonStep > 0)
                lessonMarker.localPosition = new Vector3(playerX + .56f, LessonTargetY * (lessonStep == 1 ? 1 : -1));
            if (feedbackSeconds > 0)
            {
                feedbackSeconds -= dt;
                if (feedbackSeconds <= 0) ui.Feedback("");
            }
            audioManager.Movement(player.Y - before);
        }

        void StepRun()
        {
            using var sample = SimulationMarker.Auto();
            float before = player.Y;
            player.Step(PhysicsStep, bottom, top);
            if (lessonStep > 0)
            {
                if (lessonStep <= 2) StepLesson();
                else
                {
                    spawner.Step(PhysicsStep, 0, left, right, before, true, collectNode);
                    if (tutorialFinishedPending) CompleteTutorial();
                }
                return;
            }

            elapsed += PhysicsStep;
            if (shield > 0)
            {
                shield = Mathf.Max(0, shield - PhysicsStep);
                if (shield == 0) ui.Shield(false);
            }
            bool hit = spawner.Step(PhysicsStep, elapsed, left, right, before, shield > 0, collectNode);
            progress.Advance(spawner.LastTravel);
            if (sector == Sector.Endless && progress.Distance > save.Profile.bestDistance)
            {
                save.Profile.bestDistance = progress.Distance;
                save.MarkDirty();
            }
            if (sector == Sector.Endless && !continuation.Used && progress.Distance > save.Profile.roadBestDistance)
            {
                save.Profile.roadBestDistance = progress.Distance;
                save.MarkDirty();
            }
            if (elapsed >= nextHud) { nextHud = elapsed + .15f; UpdateHud(); }
            if (!contactHintShown && !save.Profile.roadSensorsLearned && progress.Distance >= 65)
            { contactHintShown = true; ShowFeedback("PASS OVER A SENSOR  /  CLEAN +2"); }
            if(!routeHintShown&&!save.Profile.routeChoiceLearned&&spawner.NextChoiceDistance<9&&spawner.NextChoiceDistance>0)
            {routeHintShown=true;ShowFeedback("LEFT / RIGHT PAD CHOOSES THE GATE");}
            if (hit)
            {
                elapsed -= PhysicsStep * (1 - spawner.ImpactTime);
                player.Place(player.X, spawner.ImpactPoint.y);
                save.Flush();
                StartCoroutine(CrashTransition());
            }
            else if (sector != Sector.Endless && progress.Distance >= Sectors.Target(sector)) FinishSector();
        }

        void StepLesson()
        {
            if (lessonStep == 1 && player.Y >= LessonTargetY - .10f)
            {
                ShowLesson(2);
                audioManager.Pass();
            }
            else if (lessonStep == 2 && player.Y <= -LessonTargetY + .10f)
            {
                save.Profile.movementLessonComplete = true;
                save.Commit();
                BeginCollectionLesson();
            }
        }

        void BeginCollectionLesson()
        {
            lessonPickups = 0;
            spawner.BeginLesson(left, right);
            ShowLesson(3);
            audioManager.Pass();
        }

        void CompleteTutorial()
        {
            tutorialFinishedPending = false;
            save.Profile.movementLessonComplete = save.Profile.pulseLessonComplete = true;
            save.Profile.autoPulseLessonComplete = true;
            save.Profile.verticalFlightLessonComplete = true;
            save.Commit();
            ShowLesson(0);
            StartCourse(1.3f);
            ShowFeedback("SIGNAL ONLINE");
        }

        void ShowLesson(int step)
        {
            lessonStep = step;
            lessonMarker.gameObject.SetActive(step == 1 || step == 2);
            lessonMarker.localRotation = Quaternion.Euler(0, 0, step == 2 ? 180 : 0);
            ui.Lesson(step);
        }

        void PickupFeedback(Vector2 at)
        {
            effects.Collect(at);
            if (spawner.BonusPickup) ui.PickupPoints(at, 2, camera2D);
        }

        void CollectNode()
        {
            if (lessonStep == 0)
            {
                int amount = spawner.BonusPickup ? 2 : 1;
                GrantEnergy(amount);
            }
            if (lessonStep == 3 && ++lessonPickups >= 3) tutorialFinishedPending = true;
            audioManager.Pass();
        }

        void GrantEnergy(int amount)
        {
            score.AddPoints(amount);
            save.Profile.energyBalance += System.Math.Min(amount, long.MaxValue - save.Profile.energyBalance);
            save.MarkDirty();
            ui.SetScore(score.Score);
        }

        void ContactFeedback(SignalContact contact)
        {
            if (lessonStep > 0) return;
            mastery.Add(contact);
            audioManager.ContactQuality(contact.Clean);
            if (!contact.Clean) return;
            GrantEnergy(contact.Energy);
            save.Profile.lifetimeClean += System.Math.Min(1, long.MaxValue - save.Profile.lifetimeClean);
            save.Profile.cleanContactLearned = true;save.Profile.roadSensorsLearned=true;
            save.MarkDirty();
            effects.Collect(contact.Position);
            ui.PickupPoints(contact.Position, contact.Energy, camera2D);
            audioManager.Clean(contact.Linked);
            ShowFeedback(contact.Linked ? "LINK COMPLETE  +5" : contact.Risk ? "RISK CONTACT  +3" : "CLEAN CONTACT  +2");
        }

        void RouteFeedback(RouteSelection selection)
        {
            if(lessonStep>0)return;
            mastery.Choose();save.Profile.routeChoiceLearned=true;save.MarkDirty();
            audioManager.Button();
            ShowFeedback((selection.Side>0?"LEFT GATE":"RIGHT GATE")+(selection.Risk?" / PRECISION +3":" / WIDE PASSAGE"));
        }

        void FinishSector()
        {
            bool vectorOwned=RoadRewards.Owned(save.Profile,1),apexOwned=RoadRewards.Owned(save.Profile,2);
            sectorFinished = true;
            sectorSuccess = mastery.Clean >= Sectors.CleanGoal(sector) && mastery.Choices >= Sectors.ChoiceGoal(sector);
            int bonus = sectorSuccess ? Sectors.Complete(save.Profile, sector, mastery.Clean, mastery.Contacts, elapsed, mastery.Choices) : 0;
            if (bonus > 0) score.AddPoints(bonus);
            save.MarkDirty(); save.Flush();
            if (sectorSuccess) audioManager.Record();
            SetState(RunState.GameOver);
            if(!apexOwned&&RoadRewards.Owned(save.Profile,2))ui.CosmeticReward("APEX");
            else if(!vectorOwned&&RoadRewards.Owned(save.Profile,1))ui.CosmeticReward("VECTOR");
        }

        void UpdateHud() => ui.SetProgress(progress.Distance, save.Profile.roadBestDistance, score.Score, save.Profile.energyBalance);

        void ShowFeedback(string message)
        {
            feedbackSeconds = 1.8f;
            ui.Feedback(message);
        }

        IEnumerator CrashTransition()
        {
            SetState(RunState.Crashing);
            audioManager.Crash();
            effects.Crash(new Vector2(player.X, player.Y));
            float time = 0;
            while (time < .43f)
            {
                yield return null;
                if (background) continue;
                time += Mathf.Min(Time.unscaledDeltaTime, .05f);
                camera2D.transform.localPosition = new Vector3(0, 0, -12);
                lightning.Opacity = Mathf.Clamp01(1 - time * 1.5f);
                lightning.Paint(time < .075f ? 0 : .01f, player.Y, 0, false);
            }
            camera2D.transform.localPosition = new Vector3(0, 0, -12);
            if (sector == Sector.Endless && !continuation.Used && progress.NewBest && !recordAnnounced)
            {
                recordAnnounced = true;
                audioManager.Record();
            }
            SetState(RunState.GameOver);
        }

        void SetState(RunState target, bool preserveInput = false)
        {
            if (target != RunState.Paused) CancelResume(false, !preserveInput);
            State = target;
            if (preserveInput) player.ReanchorInput(); else player.CancelInput();
            lessonMarker.gameObject.SetActive(target == RunState.Playing && lessonStep > 0 && lessonStep <= 2);
            player.gameObject.SetActive(target == RunState.Playing || target == RunState.GameOver || target == RunState.Paused || target == RunState.Crashing);
            Screen.sleepTimeout = target == RunState.Playing ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
            ui.Show(State, score.Score, score.Best, save.Profile.nickname, sector == Sector.Endless && !continuation.Used && progress.NewBest,
                sector == Sector.Endless && sealPending && ads.RewardReady, continuation.Used);
            UpdateHud();
            ui.ReportStats(elapsed, save.Profile.roadBestDistance);
            ui.ProductContext(sector, save.Profile);
            ui.MasteryReport(sector, mastery, continuation.Used, sectorFinished, sectorSuccess, spawner.ImpactKind);
            RefreshBanner();
        }

        public void Retry()
        {
            if (State == RunState.WaitingForConnection && !background) BeginRun();
        }
        public void CancelCheck()
        {
            if (State == RunState.WaitingForConnection && !background) SetState(RunState.MainMenu);
        }

        public void NewRun()
        {
            if (background || ads.Busy || ui.ModalOpen ||
                (State != RunState.MainMenu && State != RunState.GameOver)) return;
            audioManager.Button();
            bool interrupt = State == RunState.GameOver;
            SealRun();
            if (interrupt && ads.ShouldInterrupt) StartCoroutine(Interstitial());
            else BeginRun();
        }

        IEnumerator Interstitial()
        {
            ui.AdMessage("AD BREAK", "The next run starts after the ad.");
            SetState(RunState.ShowingAd);
            float notice = .90f;
            while (notice > 0)
            {
                yield return null;
                if (!background) notice -= Mathf.Min(.1f, Time.unscaledDeltaTime);
            }

            bool done = false;
            if (ads.ShouldInterrupt) ads.Show(AdKind.Interstitial, _ => done = true);
            else done = true;
            while (!done || background) yield return null;
            BeginRun();
        }

        void BeginRun()
        {
            Layout();
            RoadArt.SetSector(sector);
            elapsed = accumulator = shield = 0;
            score.ResetRun();
            progress.Setup(sector == Sector.Endless ? save.Profile.roadBestDistance : 0);
            mastery.Reset();
            audioManager.ResetRunMusic();
            sectorFinished = sectorSuccess = contactHintShown = routeHintShown = false;
            nextHud = 0;
            runFrames = slowFrames = 0; frameSeconds = largestFrame = 0; journalWritten = false;
            recordAnnounced = false;
            continuation.Reset();
            sealPending = true;
            feedbackSeconds = 0;
            player.Place(playerX, 0);
            lightning.ResetTrail(player.Y);
            ui.Feedback("");
            ui.Shield(false);
            spawner.Clear();
            if (save.Profile.verticalFlightLessonComplete)
            {
                ShowLesson(0);
                StartCourse(1.05f);
            }
            else ShowLesson(1);
            PlatformSupport.AmbientAudio();
            SetState(RunState.Playing);
        }

        void StartCourse(float leadSeconds)
        {
            accumulator = 0;
            runSeed = sector == Sector.Endless ? unchecked(System.Environment.TickCount + ++seed) : Sectors.Seed(sector);
            spawner.ResetCourse(right, elapsed, leadSeconds, runSeed, progress.Distance, sector);
        }

        public void ContinueRun()
        {
            if (sector != Sector.Endless || State != RunState.GameOver || background || ui.ModalOpen || !ads.RewardReady || continuation.Used || !sealPending) return;
            audioManager.Button();
            ui.AdMessage("CONTINUE RUN", "Watch to restore your signal.");
            SetState(RunState.ShowingAd);
            ads.Show(AdKind.Rewarded, result => StartCoroutine(AfterReward(result)));
        }

        IEnumerator AfterReward(AdResult result)
        {
            while (background) yield return null;
            if (!continuation.TryGrant(result == AdResult.Rewarded))
            {
                SetState(RunState.GameOver);
                ui.RewardMessage(result == AdResult.Failed ? "Ad playback failed. You can restart." : "Watch the full ad to earn a continue.");
                yield break;
            }

            SetState(RunState.Reviving);
            float delay = .42f;
            while (delay > 0)
            {
                yield return null;
                if (!background) delay -= Mathf.Min(.1f, Time.unscaledDeltaTime);
            }
            Layout();
            player.Place(playerX, 0);
            lightning.ResetTrail(player.Y);
            StartCourse(ProtectionSeconds + .72f);
            shield = ProtectionSeconds;
            feedbackSeconds = 0;
            ui.Feedback("");
            ui.Shield(true);
            PlatformSupport.AmbientAudio();
            SetState(RunState.Playing);
        }

        public void Home()
        {
            if ((State != RunState.GameOver && State != RunState.Paused) || ads.Busy || background) return;
            audioManager.Button();
            SealRun();
            spawner.Clear();
            save.Flush();
            SetState(RunState.MainMenu);
        }

        void SealRun()
        {
            if (!sealPending) return;
            WriteJournal();
            sealPending = false;
            save.Flush();
            ads.CompletedRun();
        }

        void WriteJournal()
        {
            if (journalWritten || !sealPending || progress.Distance < 1) return;
            journalWritten = true;
            RunJournal.Append(save.DirectoryPath, new RunJournal.Entry {
                version = Application.version, sector = Sectors.Title(sector), seed = runSeed,
                end = sectorFinished ? sectorSuccess ? "clear" : "target-without-clean-goal" : State == RunState.GameOver ? spawner.ImpactKind.ToString() : "left-run",
                contacts = mastery.Contacts, clean = mastery.Clean, linked = mastery.Linked, energy = score.Score,
                meters = progress.Distance, seconds = elapsed, assisted = continuation.Used,
                frames = runFrames, slowFrames = slowFrames, averageFrameMs = runFrames > 0 ? frameSeconds * 1000 / runFrames : 0,
                largestFrameMs = largestFrame * 1000 });
        }

        public void Resume()
        {
            if (State != RunState.Paused || background || resumeSeconds > 0) return;
            audioManager.Button();
            player.CancelInput();
            resumeSeconds = .65f;
            ui.PrepareResume(true);
        }

        void CancelResume(bool restoreCard = true, bool clearInput = true)
        {
            resumeSeconds = 0;
            if (clearInput) player.CancelInput();
            ui.PrepareResume(false, restoreCard);
        }

        public void RestartPaused()
        {
            if (State != RunState.Paused || background || ads.Busy) return;
            audioManager.Button();
            SealRun(); BeginRun();
        }

        public void PauseRun()
        {
            if (State != RunState.Playing || background) return;
            accumulator = 0;
            audioManager.Suspend();
            save.Flush();
            audioManager.Button();
            SetState(RunState.Paused);
        }

        public void ChooseName(string value)
        {
            if (State != RunState.MainMenu || !ui.ModalOpen || background) return;
            string clean = SaveStore.CleanName(value);
            audioManager.Button();
            save.Profile.nickname = clean;
            save.Commit();
            ui.CloseModal();
            SetState(RunState.MainMenu);
        }

        public void OpenSettings()
        {
            if (State != RunState.MainMenu || ads.Busy || ui.ModalOpen || background) return;
            audioManager.Button();
            ui.OpenSettings(save.Profile.sound, save.Profile.vibration, ads.PrivacyRequired);
            ui.EffectsSetting(save.Profile.reducedEffects);
            RefreshBanner();
        }

        public void OpenName() { if (State == RunState.MainMenu && !background && !ads.Busy) ui.OpenName(); }
        public void OpenSectors()
        {
            if (State != RunState.MainMenu || ui.ModalOpen || background || ads.Busy) return;
            audioManager.Button(); ui.OpenSectors(sector, save.Profile); RefreshBanner();
        }
        public void SelectSector(int value)
        {
            if (State != RunState.MainMenu || !ui.ModalOpen || background || ads.Busy || value < 0 || value >= Sectors.Count) return;
            var selected = (Sector)value;
            if (!Sectors.Unlocked(save.Profile, selected))
            {
                if (!Sectors.TryUnlock(save.Profile, selected)) return;
                save.Commit();
            }
            sector = selected;
            audioManager.Button();
            UpdateHud(); ui.ProductContext(sector, save.Profile); ui.OpenSectors(sector, save.Profile);
        }
        public void OpenGarage()
        {
            if(State!=RunState.MainMenu||ui.ModalOpen||background||ads.Busy)return;
            audioManager.Button();ui.OpenGarage(save.Profile);RefreshBanner();
        }
        public void ViewReward()
        {
            if(State!=RunState.GameOver||background||ads.Busy)return;
            Home();OpenGarage();
        }
        public void EquipStyle(int style)
        {
            if(State!=RunState.MainMenu||!ui.ModalOpen||background||ads.Busy||!RoadRewards.Owned(save.Profile,style))return;
            save.Profile.equippedStyle=style;save.Commit();lightning.SetStyle(style);
            audioManager.Button();ui.OpenGarage(save.Profile);
        }

        public void Sensitivity(float value)
        {
            if (background || ads.Busy) return;
            save.Profile.sensitivity = Mathf.Clamp(value, .65f, 1.5f);
            player.ConfigureInput(camera2D.pixelWidth, save.Profile.sensitivity);
            save.MarkDirty(); ui.ControlSetting(save.Profile.sensitivity);
        }
        public void ToggleMusic()
        {
            if (background || ads.Busy) return;
            save.Profile.music = !save.Profile.music;
            ApplyPreferences(); save.Commit(); RefreshSettings();
        }

        public void CloseSettings()
        {
            if (ads.Busy || background || !ui.ModalOpen) return;
            audioManager.Button();
            ui.CloseModal();
            RefreshBanner();
        }

        public void ToggleSound()
        {
            if (ads.Busy || background) return;
            save.Profile.sound = !save.Profile.sound;
            ApplyPreferences();
            audioManager.Button();
            save.Commit();
            RefreshSettings();
        }

        public void ToggleVibration()
        {
            if (ads.Busy || background) return;
            audioManager.Button();
            save.Profile.vibration = !save.Profile.vibration;
            ApplyPreferences();
            save.Commit();
            RefreshSettings();
        }

        public void ToggleEffects()
        {
            if (ads.Busy || background) return;
            save.Profile.reducedEffects = !save.Profile.reducedEffects;
            ApplyPreferences();
            save.Commit();
            ui.EffectsSetting(save.Profile.reducedEffects);
        }

        void ApplyPreferences()
        {
            effects.Reduced = save.Profile.reducedEffects;
            if (lightning) lightning.ReducedEffects = save.Profile.reducedEffects;
            audioManager.Sound = save.Profile.sound;
            audioManager.Vibration = save.Profile.vibration;
            audioManager.Music = save.Profile.music;
            if (!audioManager.Sound) audioManager.MuteEffects();
        }

        public void Privacy() { if (!background) ads.Privacy(); }
        void RefreshSettings()
        {
            ui.Settings(save.Profile.sound, save.Profile.vibration, ads.PrivacyRequired);
            ui.EffectsSetting(save.Profile.reducedEffects);
            ui.MusicSetting(save.Profile.music);
            ui.ControlSetting(save.Profile.sensitivity);
        }

        void RefreshBanner()
        {
            bool display = !background && !ui.ModalOpen && (State == RunState.MainMenu || State == RunState.GameOver);
            ads.Banner(display, safeArea, UIManager.SafeScale(safeArea) * 112, updateBannerHeight);
        }

        void OnApplicationPause(bool paused)
        {
            if (!initialized) return;
            background = paused;
            if (paused)
            {
                CancelResume();
                audioManager.Suspend();
                save.Flush();
                if (State == RunState.Playing) SetState(RunState.Paused);
            }
            else PlatformSupport.AmbientAudio();
            RefreshBanner();
        }

        void OnApplicationFocus(bool focused)
        {
#if !UNITY_EDITOR
            if (initialized && !focused && State == RunState.Playing) PauseRun();
#endif
        }
        void OnApplicationQuit() { if (initialized) WriteJournal(); }
        void OnDestroy() { if (initialized) WriteJournal(); }
    }
}
