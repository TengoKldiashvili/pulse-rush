using System;
using UnityEngine;

namespace PulseRush
{
    internal sealed class MockAdAdapter : IAdAdapter
    {
        readonly Func<MockReward> reward;
        readonly Func<bool> interstitial;
        Action<AdResult> callback;
        AdResult outcome;
        double finishAt;

        public MockAdAdapter(Func<MockReward> reward, Func<bool> interstitial)
        {
            this.reward = reward;
            this.interstitial = interstitial;
        }

        public bool PrivacyRequired => false;
        public bool PrivacyBusy => false;
        public void Initialize() { }
        public bool Ready(AdKind kind) => callback == null &&
            (kind == AdKind.Rewarded ? reward() != MockReward.Unavailable : interstitial());

        public void Tick(bool canPresentPrivacy)
        {
            if (callback == null || Time.realtimeSinceStartupAsDouble < finishAt) return;
            var done = callback;
            callback = null;
            done(outcome);
        }

        public void Show(AdKind kind, Action<AdResult> finished)
        {
            outcome = AdResult.Closed;
            if (kind == AdKind.Rewarded)
            {
                if (reward() == MockReward.Available) outcome = AdResult.Rewarded;
                if (reward() == MockReward.Failed || reward() == MockReward.Unavailable) outcome = AdResult.Failed;
            }
            finishAt = Time.realtimeSinceStartupAsDouble + 1.15;
            callback = finished;
        }

        public void Banner(bool visible, Rect safeArea, float maxPixels, Action<float> height) =>
            height(visible ? Mathf.Min(68 * UIManager.SafeScale(safeArea), maxPixels) : 0);
        public void ShowPrivacy() { }
        public void Dispose() => callback = null;
    }

    internal sealed class DisabledAdAdapter : IAdAdapter
    {
        public bool PrivacyRequired => false;
        public bool PrivacyBusy => false;
        public bool Ready(AdKind kind) => false;
        public void Initialize() { }
        public void Tick(bool canPresentPrivacy) { }
        public void Banner(bool visible, Rect safeArea, float maxPixels, Action<float> height) => height(0);
        public void Show(AdKind kind, Action<AdResult> finished) => finished(AdResult.Failed);
        public void ShowPrivacy() { }
        public void Dispose() { }
    }
}
