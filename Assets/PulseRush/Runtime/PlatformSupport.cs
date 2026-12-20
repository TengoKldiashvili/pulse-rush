using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace PulseRush
{
    internal static class PlatformSupport
    {
        public static string SaveDirectory()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var files = activity.Call<AndroidJavaObject>("getFilesDir"))
                return Path.Combine(files.Call<string>("getAbsolutePath"), "pulse");
#elif UNITY_IOS && !UNITY_EDITOR
            return Path.Combine(Path.GetDirectoryName(Application.persistentDataPath), "Library", "Application Support", "PulseRush");
#else
            return Path.Combine(Application.persistentDataPath, "pulse");
#endif
        }

        public static void ProtectSave(string file)
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (!PulseProtectFile(file)) throw new IOException("Could not apply iOS Data Protection.");
#endif
        }

        public static void AmbientAudio()
        {
#if UNITY_IOS && !UNITY_EDITOR
            PulseAmbientAudio();
#endif
        }

        public static void Haptic()
        {
#if UNITY_IOS && !UNITY_EDITOR
            PulseHaptic();
#elif UNITY_ANDROID && !UNITY_EDITOR
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    using (var uiPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var uiActivity = uiPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                    using (var window = uiActivity.Call<AndroidJavaObject>("getWindow"))
                    using (var decor = window.Call<AndroidJavaObject>("getDecorView"))
                        decor.Call<bool>("performHapticFeedback", 4); // CLOCK_TICK, respecting system settings.
                }));
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] [return: MarshalAs(UnmanagedType.I1)]
        static extern bool PulseProtectFile(string path);
        [DllImport("__Internal")] static extern void PulseAmbientAudio();
        [DllImport("__Internal")] static extern void PulseHaptic();
#endif
    }
}
