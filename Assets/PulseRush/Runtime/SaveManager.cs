using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace PulseRush
{
    public sealed class SaveManager : MonoBehaviour
    {
        SaveStore store;
#if UNITY_EDITOR
        internal string editorSaveDirectory;
#endif
        bool dirty, reported;
        float pendingSeconds;
        Task write;
        public SaveData Profile { get; private set; }
        public string DirectoryPath { get; private set; }

        public void Setup()
        {
            string directory = PlatformSupport.SaveDirectory();
#if UNITY_EDITOR
            directory = editorSaveDirectory ?? directory;
#endif
            store = new SaveStore(directory);
            DirectoryPath = directory;
            Profile = store.Load();
            if (store.ReadOnly) Debug.LogWarning("Pulse Rush found a newer profile. The save will be left intact.");
        }

        public void Commit()
        {
            dirty = true;
            Flush();
        }

        public void MarkDirty() => dirty = true;

        void Update()
        {
            FinishWrite(false);
            if (!dirty) return;
            pendingSeconds += Mathf.Min(Time.unscaledDeltaTime, .1f);
            if (pendingSeconds >= .75f && write == null)
            {
                // Snapshot on Unity's thread. Durable filesystem work never runs inside active input/rendering.
                var snapshot = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(Profile));
                dirty = false; pendingSeconds = 0;
                write = Task.Run(() => store.Write(snapshot));
            }
        }

        public void Flush()
        {
            FinishWrite(true);
            if (!dirty) return;
            pendingSeconds = 0;
            try
            {
                store.Write(Profile);
                dirty = false;
                reported = false;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                if (reported) return;
                Debug.LogWarning("Pulse Rush could not write the profile and will retry. " + error.GetType().Name);
                reported = true;
            }
        }

        void FinishWrite(bool wait)
        {
            if (write == null || (!wait && !write.IsCompleted)) return;
            try { write.GetAwaiter().GetResult(); reported = false; }
            catch (Exception error)
            {
                dirty = true;
                if (!reported) Debug.LogWarning("Pulse Rush will retry its background save. " + error.GetType().Name);
                reported = true;
            }
            finally { write = null; }
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) Flush();
        }

        void OnApplicationQuit() => Flush();
        void OnDestroy() { if (store != null) Flush(); }
    }
}
