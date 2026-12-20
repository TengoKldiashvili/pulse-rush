#if PULSE_ADMOB
using System;
using System.Collections.Concurrent;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

namespace PulseRush
{
    internal sealed class GoogleAdAdapter : IAdAdapter
    {
        const double RetrySeconds = 25;
        const double LifetimeSeconds = 55 * 60;
        readonly ConcurrentQueue<(Action run, Action discard)> callbacks = new ConcurrentQueue<(Action, Action)>();
        readonly object callbackLock = new object();
        readonly AdUnits units;
        readonly AdAudience audience;
        readonly Action bannerFullscreenClosed;
        bool initialFormPending, formOpen, initRequested, sdkReady;
        bool rewardLoading, interstitialLoading, bannerLoaded, bannerShown, bannerFullscreen;
        double rewardRetry, interstitialRetry, bannerRetry, rewardExpiry, interstitialExpiry;
        RewardedAd reward, activeReward;
        InterstitialAd interstitial, activeInterstitial;
        BannerView banner;
        Rect bannerArea;
        float bannerMaximum, bannerPixels;
        int consentRevision;
        bool disposed;
        bool RequestsAllowed => sdkReady && !formOpen && ConsentInformation.CanRequestAds();
        public bool PrivacyRequired => ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;
        public bool PrivacyBusy => formOpen || bannerFullscreen;

        public GoogleAdAdapter(AdUnits ids, AdAudience treatment, Action bannerFullscreenClosed)
        {
            units = ids;
            audience = treatment;
            this.bannerFullscreenClosed = bannerFullscreenClosed;
        }

        public void Initialize()
        {
            ConsentInformation.Update(new ConsentRequestParameters
            {
                TagForUnderAgeOfConsent = audience == AdAudience.Teen
            }, error => Queue(() =>
            {
                if (error == null) initialFormPending = true;
                else InitializeAdsIfAllowed();
            }));
        }

        public void Tick(bool canPresentPrivacy)
        {
            while (callbacks.TryDequeue(out var callback)) callback.run();

            if (initialFormPending && canPresentPrivacy && !PrivacyBusy)
            {
                initialFormPending = false;
                formOpen = true;
                SetBannerShown(false);
                try { ConsentForm.LoadAndShowConsentFormIfRequired(_ => Queue(ConsentFinished)); }
                catch (Exception error) { PrivacyFailed(error); }
            }

            if (!RequestsAllowed) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (reward != null && (now >= rewardExpiry || !reward.CanShowAd()))
            {
                reward.Destroy();
                reward = null;
            }
            if (interstitial != null && (now >= interstitialExpiry || !interstitial.CanShowAd()))
            {
                interstitial.Destroy();
                interstitial = null;
            }
            if (!rewardLoading && reward == null && ValidUnit(units.rewarded) && now >= rewardRetry)
                LoadReward();
            if (!interstitialLoading && interstitial == null && ValidUnit(units.interstitial) && now >= interstitialRetry)
                LoadInterstitial();
        }

        public void ShowPrivacy()
        {
            if (!PrivacyRequired || PrivacyBusy) return;
            formOpen = true;
            InvalidateInventory();
            try { ConsentForm.ShowPrivacyOptionsForm(_ => Queue(ConsentFinished)); }
            catch (Exception error) { PrivacyFailed(error); }
        }

        void PrivacyFailed(Exception error)
        {
            formOpen = false;
            Debug.LogWarning("Pulse Rush could not open the ad privacy form. " + error.GetType().Name);
        }

        void ConsentFinished()
        {
            formOpen = false;
            InitializeAdsIfAllowed();
        }

        void InitializeAdsIfAllowed()
        {
            if (initRequested || !ConsentInformation.CanRequestAds()) return;
            initRequested = true;
            try
            {
                MobileAds.SetRequestConfiguration(new RequestConfiguration
                {
                    AgeRestrictedTreatment = audience == AdAudience.Teen
                        ? AgeRestrictedTreatment.Teen : AgeRestrictedTreatment.Unspecified,
                    MaxAdContentRating = MaxAdContentRating.G,
                    PublisherPrivacyPersonalizationState = PublisherPrivacyPersonalizationState.Disabled,
                    PublisherFirstPartyIdEnabled = false
                });
                MobileAds.Initialize(_ => Queue(() => sdkReady = true));
            }
            catch (Exception error)
            {
                Debug.LogWarning("Pulse Rush could not initialize AdMob. " + error.GetType().Name);
            }
        }

        void InvalidateInventory()
        {
            consentRevision++;
            reward?.Destroy();
            reward = null;
            interstitial?.Destroy();
            interstitial = null;
            DestroyBanner();
        }

        void LoadReward()
        {
            rewardLoading = true;
            int revision = consentRevision;
            RewardedAd.Load(units.rewarded, new AdRequest(), (ad, error) => Queue(() =>
            {
                rewardLoading = false;
                if (error != null || ad == null || revision != consentRevision || !RequestsAllowed)
                {
                    ad?.Destroy();
                    rewardRetry = Time.realtimeSinceStartupAsDouble + RetrySeconds;
                    return;
                }
                reward = ad;
                rewardExpiry = Time.realtimeSinceStartupAsDouble + LifetimeSeconds;
            }, () => ad?.Destroy()));
        }

        void LoadInterstitial()
        {
            interstitialLoading = true;
            int revision = consentRevision;
            InterstitialAd.Load(units.interstitial, new AdRequest(), (ad, error) => Queue(() =>
            {
                interstitialLoading = false;
                if (error != null || ad == null || revision != consentRevision || !RequestsAllowed)
                {
                    ad?.Destroy();
                    interstitialRetry = Time.realtimeSinceStartupAsDouble + RetrySeconds;
                    return;
                }
                interstitial = ad;
                interstitialExpiry = Time.realtimeSinceStartupAsDouble + LifetimeSeconds;
            }, () => ad?.Destroy()));
        }

        public bool Ready(AdKind kind)
        {
            if (!RequestsAllowed || PrivacyBusy || activeReward != null || activeInterstitial != null) return false;
            return kind == AdKind.Rewarded ? reward != null && reward.CanShowAd() :
                interstitial != null && interstitial.CanShowAd();
        }

        public void Show(AdKind kind, Action<AdResult> finished)
        {
            if (!Ready(kind))
            {
                finished(AdResult.Failed);
                return;
            }

            SetBannerShown(false);
            if (kind == AdKind.Rewarded)
            {
                var ad = activeReward = reward;
                reward = null;
                bool granted = false, opened = false;
                ad.OnAdFullScreenContentOpened += () => Queue(() => opened = true);
                ad.OnAdFullScreenContentClosed += () => Queue(() => Finish(granted ? AdResult.Rewarded : AdResult.Closed));
                ad.OnAdFullScreenContentFailed += _ => Queue(() => Finish(opened ? AdResult.Closed : AdResult.Failed));
                try { ad.Show(_ => Queue(() => granted = true)); }
                catch (Exception error) { Debug.LogWarning("Rewarded ad could not open. " + error.GetType().Name); Finish(AdResult.Failed); }

                void Finish(AdResult result)
                {
                    if (activeReward != ad) return;
                    activeReward = null;
                    ad.Destroy();
                    finished(result);
                }
            }
            else
            {
                var ad = activeInterstitial = interstitial;
                interstitial = null;
                bool opened = false;
                ad.OnAdFullScreenContentOpened += () => Queue(() => opened = true);
                ad.OnAdFullScreenContentClosed += () => Queue(() => Finish(AdResult.Closed));
                ad.OnAdFullScreenContentFailed += _ => Queue(() => Finish(opened ? AdResult.Closed : AdResult.Failed));
                try { ad.Show(); }
                catch (Exception error) { Debug.LogWarning("Interstitial could not open. " + error.GetType().Name); Finish(AdResult.Failed); }

                void Finish(AdResult result)
                {
                    if (activeInterstitial != ad) return;
                    activeInterstitial = null;
                    ad.Destroy();
                    finished(result);
                }
            }
        }

        public void Banner(bool visible, Rect safeArea, float maxPixels, Action<float> height)
        {
            visible &= RequestsAllowed && !PrivacyBusy && activeReward == null && activeInterstitial == null;
            if (!visible)
            {
                SetBannerShown(false);
                height(0);
                return;
            }

            if (safeArea != bannerArea || !Mathf.Approximately(maxPixels, bannerMaximum))
            {
                DestroyBanner();
                bannerRetry = 0;
                bannerArea = safeArea;
                bannerMaximum = maxPixels;
            }

            if (banner == null && ValidUnit(units.banner) && Time.realtimeSinceStartupAsDouble >= bannerRetry)
                LoadBanner(safeArea);
            height(bannerLoaded ? bannerPixels : 0);
            SetBannerShown(bannerLoaded);
        }

        void LoadBanner(Rect safeArea)
        {
            float scale = MobileAds.Utils.GetDeviceScale();
            if (scale <= 0 || bannerMaximum < 50 * scale)
            {
                bannerRetry = Time.realtimeSinceStartupAsDouble + RetrySeconds;
                return;
            }
            float panelWidth = Mathf.Min(safeArea.width, 404 * UIManager.SafeScale(safeArea));
            int width = Mathf.Min(MobileAds.Utils.GetDeviceSafeWidth(), Mathf.FloorToInt(panelWidth / scale));
            if (width < 200)
            {
                bannerRetry = Time.realtimeSinceStartupAsDouble + RetrySeconds;
                return;
            }

            var size = AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(width);
            var view = banner = new BannerView(units.banner, size, AdPosition.Bottom);
            view.Hide();
            view.OnBannerAdLoaded += () => Queue(() =>
            {
                if (banner != view) return;
                bannerPixels = view.GetHeightInPixels();
                if (bannerPixels <= 0 || bannerPixels > bannerMaximum)
                {
                    RejectBanner(view);
                    return;
                }
                bannerLoaded = true;
            });
            view.OnBannerAdLoadFailed += _ => Queue(() => RejectBanner(view));
            view.OnAdFullScreenContentOpened += () => Queue(() =>
            {
                if (banner != view) return;
                bannerFullscreen = true;
                SetBannerShown(false);
            });
            view.OnAdFullScreenContentClosed += () => Queue(() =>
            {
                if (banner != view || !bannerFullscreen) return;
                bannerFullscreen = false;
                bannerFullscreenClosed();
            });
            view.LoadAd(new AdRequest());
        }

        void RejectBanner(BannerView view)
        {
            if (banner != view) return;
            DestroyBanner();
            bannerRetry = Time.realtimeSinceStartupAsDouble + RetrySeconds;
        }

        void SetBannerShown(bool visible)
        {
            if (banner == null || bannerShown == visible) return;
            bannerShown = visible;
            if (visible) banner.Show();
            else banner.Hide();
        }

        void DestroyBanner()
        {
            banner?.Destroy();
            banner = null;
            bannerLoaded = bannerShown = bannerFullscreen = false;
            bannerPixels = 0;
        }

        void Queue(Action action, Action ifDisposed = null)
        {
            lock (callbackLock)
            {
                if (!disposed)
                {
                    callbacks.Enqueue((action, ifDisposed));
                    return;
                }
            }
            ifDisposed?.Invoke();
        }

        static bool ValidUnit(string id) => !string.IsNullOrWhiteSpace(id) && id.StartsWith("ca-app-pub-", StringComparison.Ordinal)
            && id.Contains("/");

        public void Dispose()
        {
            lock (callbackLock) disposed = true;
            DestroyBanner();
            reward?.Destroy();
            interstitial?.Destroy();
            activeReward?.Destroy();
            activeInterstitial?.Destroy();
            reward = activeReward = null;
            interstitial = activeInterstitial = null;
            while (callbacks.TryDequeue(out var callback)) callback.discard?.Invoke();
        }

        static AdUnits TestUnits(string reward, string interstitial, string banner)
        {
            const string publisher = "ca-app-pub-3940256099942544/";
            return new AdUnits
            {
                rewarded = publisher + reward,
                interstitial = publisher + interstitial,
                banner = publisher + banner
            };
        }

        public static AdUnits AndroidTestUnits() => TestUnits("5224354917", "1033173712", "9214589741");
        public static AdUnits IosTestUnits() => TestUnits("1712485313", "4411468910", "2435281174");
    }
}
#endif
