using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace PulseRush
{
    public sealed class NetworkManager : MonoBehaviour
    {
        public enum ProbeMode { Real, SimulateOnline, SimulateOffline }
        [SerializeField] ProbeMode editorProbe = ProbeMode.Real;
        [SerializeField, Range(2, 8)] int timeoutSeconds = 4;
        const string PrimaryProbe = "https://connectivitycheck.gstatic.com/generate_204";
        const string SecondaryProbe = "https://cp.cloudflare.com/generate_204";

        public IEnumerator Probe(Action<bool> result)
        {
#if UNITY_EDITOR
            if (editorProbe != ProbeMode.Real)
            {
                yield return null;
                result(editorProbe == ProbeMode.SimulateOnline);
                yield break;
            }
#endif
            int timeout = Mathf.Clamp(timeoutSeconds, 2, 8);
            double end = Time.realtimeSinceStartupAsDouble + timeout + .25;
            using (var first = Create(PrimaryProbe, timeout))
            using (var second = Create(SecondaryProbe, timeout))
            {
                var a = first.SendWebRequest();
                var b = second.SendWebRequest();
                bool online = false;
                while (Time.realtimeSinceStartupAsDouble < end)
                {
                    online = IsInternet(first) || IsInternet(second);
                    if (online || (a.isDone && b.isDone)) break;
                    yield return null;
                }
                online |= IsInternet(first) || IsInternet(second);
                if (!a.isDone) first.Abort();
                if (!b.isDone) second.Abort();
                result(online);
            }
        }

        static UnityWebRequest Create(string url, int timeout)
        {
            var request = UnityWebRequest.Head(url);
            request.redirectLimit = 0;
            request.timeout = timeout;
            request.SetRequestHeader("Cache-Control", "no-cache");
            return request;
        }

        static bool IsInternet(UnityWebRequest request) =>
            request.isDone && request.result == UnityWebRequest.Result.Success && request.responseCode == 204;
    }
}
