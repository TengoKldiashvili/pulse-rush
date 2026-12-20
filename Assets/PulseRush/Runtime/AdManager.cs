using System;
using UnityEngine;

namespace PulseRush
{
    public enum AdAudience { General, Teen, ChildDirected }
    public enum MockReward { Available, Unavailable, ClosedEarly, Failed }
    public enum AdKind { Rewarded, Interstitial }
    public enum AdResult { Failed, Closed, Rewarded }
    public enum AdMode { DeviceAdMob, Disabled }

    public interface IAdAdapter : IDisposable
    {
        bool Ready(AdKind kind);
        bool PrivacyRequired { get; }
        bool PrivacyBusy { get; }
        void Initialize();
        void Tick(bool canPresentPrivacy);
        void Banner(bool visible, Rect safeArea, float maxPixels, Action<float> height);
        void Show(AdKind kind, Action<AdResult> finished);
        void ShowPrivacy();
    }

    [Serializable]
    public sealed class AdUnits
    {
        public string rewarded;
        public string interstitial;
        public string banner;
    }

    public sealed class AdManager : MonoBehaviour
    {
        [SerializeField, Min(3)] int runsBetweenInterstitials = 3;
        [SerializeField, Min(180)] float secondsBetweenFullscreenAds = 180;
        [SerializeField] MockReward editorReward = MockReward.Available;
        [SerializeField] bool editorInterstitialReady = true;
        [SerializeField] AdMode mobileAds = AdMode.DeviceAdMob;
        [SerializeField] bool useGoogleTestUnits = true;
        [SerializeField] AdAudience audience = AdAudience.General;
        [SerializeField] AdUnits androidUnits = new AdUnits();
        [SerializeField] AdUnits iosUnits = new AdUnits();
        IAdAdapter adapter;
        AdPacing pacing;
        bool initialized, showing;
        uint ticket;

        public bool PrivacyRequired => adapter != null && adapter.PrivacyRequired;
        public bool Busy => showing || (adapter != null && adapter.PrivacyBusy);
        public bool RewardReady => initialized && !Busy && pacing.CanReward(Time.realtimeSinceStartupAsDouble)
            && adapter.Ready(AdKind.Rewarded);
        public bool ShouldInterrupt => initialized && !Busy && pacing.CanInterrupt(Time.realtimeSinceStartupAsDouble)
            && adapter.Ready(AdKind.Interstitial);

        public void Setup()
        {
            pacing = new AdPacing(runsBetweenInterstitials, secondsBetweenFullscreenAds, Time.realtimeSinceStartupAsDouble);
#if UNITY_EDITOR
            adapter = new MockAdAdapter(() => editorReward, () => editorInterstitialReady);
#elif PULSE_ADMOB && (UNITY_ANDROID || UNITY_IOS)
            if (mobileAds == AdMode.DeviceAdMob && audience != AdAudience.ChildDirected)
            {
#if UNITY_ANDROID
                var units = useGoogleTestUnits ? GoogleAdAdapter.AndroidTestUnits() : androidUnits;
#else
                var units = useGoogleTestUnits ? GoogleAdAdapter.IosTestUnits() : iosUnits;
#endif
                adapter = new GoogleAdAdapter(units, audience,
                    () => pacing.EndedFullscreen(false, Time.realtimeSinceStartupAsDouble));
            }
            else adapter = new DisabledAdAdapter();
#else
            adapter = new DisabledAdAdapter();
#endif
        }

        public void Initialize()
        {
            if (initialized) return;
            initialized = true;
            try { adapter.Initialize(); }
            catch (Exception error)
            {
                Debug.LogWarning("Pulse Rush advertising is unavailable. " + error.GetType().Name);
                adapter.Dispose();
                adapter = new DisabledAdAdapter();
            }
        }

        public void Tick(bool canPresentPrivacy)
        {
            if (initialized) adapter.Tick(canPresentPrivacy && !showing);
        }

        public void Banner(bool visible, Rect area, float maxPixels, Action<float> height)
        {
            if (initialized) adapter.Banner(visible && !Busy, area, maxPixels, height);
            else height(0);
        }

        public void CompletedRun() => pacing.CompletedRun();

        public void Show(AdKind kind, Action<AdResult> done)
        {
            if (!(kind == AdKind.Rewarded ? RewardReady : ShouldInterrupt))
            {
                done(AdResult.Failed);
                return;
            }

            showing = true;
            uint id = ++ticket;
            adapter.Banner(false, default, 0, _ => { });
            adapter.Show(kind, result =>
            {
                if (!showing || id != ticket) return;
                showing = false;
                if (result != AdResult.Failed)
                    pacing.EndedFullscreen(kind == AdKind.Interstitial, Time.realtimeSinceStartupAsDouble);
                done(result);
            });
        }

        public void Privacy()
        {
            if (!PrivacyRequired || Busy) return;
            adapter.Banner(false, default, 0, _ => { });
            adapter.ShowPrivacy();
        }

        void OnDestroy()
        {
            ticket++;
            adapter?.Dispose();
        }
    }
}
