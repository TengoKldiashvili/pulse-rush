using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PulseRush
{
    // A bounded on-device diagnostic. No identifiers, raw input, or network transmission.
    public static class RunJournal
    {
        [Serializable] public sealed class Entry
        {
            public string version, sector, end;
            public int seed, contacts, clean, linked, energy, frames, slowFrames;
            public double meters;
            public float seconds, averageFrameMs, largestFrameMs;
            public bool assisted;
        }
        [Serializable] sealed class Entries { public List<Entry> runs = new List<Entry>(); }
        public static void Append(string folder, Entry entry)
        {
            try
            {
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "run-journal.json"), temp = path + ".tmp";
                var records = File.Exists(path) && new FileInfo(path).Length < 128 * 1024 ?
                    JsonUtility.FromJson<Entries>(File.ReadAllText(path)) : new Entries();
                if (records == null || records.runs == null) records = new Entries();
                records.runs.Add(entry);
                while (records.runs.Count > 40) records.runs.RemoveAt(0);
                File.WriteAllText(temp, JsonUtility.ToJson(records)); PlatformSupport.ProtectSave(temp);
                if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            { Debug.LogWarning("Pulse Rush could not update its local run journal. Gameplay is unaffected."); }
        }
    }
}
