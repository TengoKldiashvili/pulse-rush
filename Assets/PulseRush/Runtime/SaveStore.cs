using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace PulseRush
{
    [Serializable] public sealed class FlowRecord
    {
        public string key;
        public int score,delivered,perfect,attempts;
        public bool bonus;
    }
    [Serializable]
    public sealed class SaveData
    {
        public int version;
        public string nickname;
        public int bestScore;
        public int relayBestScore; // Historical chain-scoring record.
        public int energyBestScore;
        public int legacyRelayBestScore;
        public int scoreRulesVersion;
        public double bestDistance;
        public double circuitBestDistance;
        public bool circuitLessonComplete;
        public bool verticalFlightLessonComplete;
        public long energyBalance;
        public bool movementLessonComplete;
        public bool pulseLessonComplete;
        public bool autoPulseLessonComplete;
        public bool reducedEffects;
        public bool sound;
        public bool vibration;
        public bool music;
        public float sensitivity;
        public int unlockedSectors;
        public int relayStars, fluxStars;
        public int relayBestClean, fluxBestClean;
        public double pureBestDistance;
        public long lifetimeClean;
        public bool cleanContactLearned;
        public int[] roadStars, roadBestClean;
        public int equippedStyle;
        public double roadBestDistance;
        public bool roadSensorsLearned, routeChoiceLearned;
        public int[] machineStars, machineBest;
        public int machineFinish, machineRuns;
        public bool machineLessonComplete;
        public int[] flowBestScores;
        public FlowRecord[] flowRecords;
        public int ownedLooks,lastGarden;
        public bool afterlightGuideLearned;
    }

    public sealed class SaveStore
    {
        [Serializable]
        sealed class Envelope
        {
            public long sequence;
            public string payload;
            public string digest;
        }

        [Serializable]
        sealed class LegacyData
        {
            public string name;
            public int record;
            public bool muted;
            public bool noHaptics;
        }

        public const int CurrentVersion = 12;
        public const int CurrentScoreRules = 1;
        public const int NicknameLimit = 16;
        const int MaximumBytes = 16 * 1024;
        readonly string folder;
        long sequence;
        int currentSlot = -1;
        public bool ReadOnly { get; private set; }

        public SaveStore(string directory) => folder = directory;

        public SaveData Load()
        {
            ReadOnly = false;
            sequence = 0;
            currentSlot = -1;
            SaveData best = null;
            for (int slot = 0; slot < 2; slot++)
            {
                var envelope = ReadEnvelope(Slot(slot));
                if (envelope == null) continue;
                try
                {
                    var data = JsonUtility.FromJson<SaveData>(envelope.payload);
                    if (data == null || data.version < 0) continue;
                    if (data.version > CurrentVersion || data.scoreRulesVersion > CurrentScoreRules)
                    {
                        ReadOnly = true;
                        continue;
                    }
                    if (data.version == 0)
                    {
                        var older = JsonUtility.FromJson<LegacyData>(envelope.payload);
                        if (older == null || older.name == null || older.record < 0) continue;
                        data = new SaveData {
                            version = CurrentVersion, nickname = older.name, bestScore = older.record,
                            sound = !older.muted, vibration = !older.noHaptics, scoreRulesVersion = CurrentScoreRules,
                            music = !older.muted, sensitivity = 1, unlockedSectors = 1
                        };
                    }
                    if (data.nickname == null || data.bestScore < 0 || data.relayBestScore < 0 ||
                        data.energyBestScore < 0 || data.legacyRelayBestScore < 0 || data.scoreRulesVersion < 0 ||
                        data.energyBalance < 0 || data.bestDistance < 0 || double.IsNaN(data.bestDistance) || double.IsInfinity(data.bestDistance) ||
                        data.circuitBestDistance < 0 || double.IsNaN(data.circuitBestDistance) || double.IsInfinity(data.circuitBestDistance) ||
                        envelope.sequence <= sequence) continue;
                    if (data.version < 5 || data.scoreRulesVersion == 0)
                    {
                        data.legacyRelayBestScore = Math.Max(data.legacyRelayBestScore,
                            Math.Max(data.relayBestScore, data.energyBestScore));
                        data.energyBestScore = 0;
                        data.scoreRulesVersion = CurrentScoreRules;
                    }
                    if (data.version < 9)
                    {
                        data.music = data.sound;
                        data.sensitivity = 1;
                        data.unlockedSectors = 1;
                    }
                    if (data.pureBestDistance < 0 || double.IsNaN(data.pureBestDistance) || double.IsInfinity(data.pureBestDistance) ||
                        data.lifetimeClean < 0 || float.IsNaN(data.sensitivity) || float.IsInfinity(data.sensitivity) ||
                        data.relayBestClean < 0 || data.fluxBestClean < 0) continue;
                    data.sensitivity = Mathf.Clamp(data.sensitivity <= 0 ? 1 : data.sensitivity, .65f, 1.5f);
                    data.unlockedSectors = (data.unlockedSectors & 511) | 9;
                    if (data.roadStars == null || data.roadStars.Length != 6) data.roadStars = new int[6];
                    if (data.roadBestClean == null || data.roadBestClean.Length != 6) data.roadBestClean = new int[6];
                    for (int i = 0; i < 6; i++) { data.roadStars[i] = Mathf.Clamp(data.roadStars[i], 0, 3); data.roadBestClean[i] = Math.Max(0, data.roadBestClean[i]); }
                    if (data.roadBestDistance < 0 || double.IsNaN(data.roadBestDistance) || double.IsInfinity(data.roadBestDistance)) continue;
                    data.equippedStyle = Mathf.Clamp(data.equippedStyle, 0, 2);
                    data.relayStars = Mathf.Clamp(data.relayStars, 0, 3); data.fluxStars = Mathf.Clamp(data.fluxStars, 0, 3);
                    if(data.machineStars==null||data.machineStars.Length!=12)data.machineStars=new int[12];
                    if(data.machineBest==null||data.machineBest.Length!=12)data.machineBest=new int[12];
                    for(int i=0;i<12;i++){data.machineStars[i]=Mathf.Clamp(data.machineStars[i],0,3);data.machineBest[i]=Mathf.Clamp(data.machineBest[i],0,1000);}
                    if(data.version<12){data.afterlightGuideLearned=data.machineLessonComplete;data.ownedLooks|=1<<Mathf.Clamp(data.machineFinish,0,2);}
                    if(data.flowBestScores==null||data.flowBestScores.Length!=12)data.flowBestScores=new int[12];
                    for(int i=0;i<12;i++)data.flowBestScores[i]=Math.Max(0,data.flowBestScores[i]);
                    var records=new List<FlowRecord>();var keys=new HashSet<string>();
                    if(data.flowRecords!=null)foreach(var item in data.flowRecords)
                    {
                        if(item==null||item.key==null||item.key.Length<3||item.key.Length>40||!keys.Add(item.key))continue;
                        bool bad=false;foreach(char ch in item.key)if(char.IsControl(ch))bad=true;if(bad)continue;
                        item.score=Math.Max(0,item.score);item.delivered=Mathf.Clamp(item.delivered,0,1000);item.perfect=Mathf.Clamp(item.perfect,0,item.delivered);item.attempts=Math.Max(0,item.attempts);records.Add(item);
                        if(records.Count>24)records.RemoveAt(0);
                    }
                    data.flowRecords=records.ToArray();data.ownedLooks=(data.ownedLooks&31)|1;data.lastGarden=Mathf.Clamp(data.lastGarden,0,11);
                    data.machineFinish=Mathf.Clamp(data.machineFinish,0,4);data.machineRuns=Math.Max(0,data.machineRuns);
                    data.version = CurrentVersion;
                    data.nickname = CleanName(data.nickname);
                    best = data;
                    sequence = envelope.sequence;
                    currentSlot = slot;
                }
                catch (ArgumentException) { }
            }

            return best ?? new SaveData { version = CurrentVersion, scoreRulesVersion = CurrentScoreRules,
                nickname = "", sound = true, vibration = true, music = true, sensitivity = 1, unlockedSectors = 9, roadStars = new int[6], roadBestClean = new int[6], machineStars=new int[12], machineBest=new int[12], flowBestScores=new int[12], flowRecords=new FlowRecord[0], ownedLooks=1 };
        }

        public void Write(SaveData data)
        {
            if (ReadOnly) return;
            Directory.CreateDirectory(folder);
            int nextSlot = currentSlot == 0 ? 1 : 0;
            string target = Slot(nextSlot);
            string temp = target + ".tmp";
            long nextSequence = checked(sequence + 1);
            string payload = JsonUtility.ToJson(data);
            var record = new Envelope { sequence = nextSequence, payload = payload, digest = Digest(nextSequence, payload) };
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(record));
                using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    PlatformSupport.ProtectSave(temp);
                    output.Write(bytes, 0, bytes.Length);
                    output.Flush(true);
                }

                if (File.Exists(target)) File.Replace(temp, target, null);
                else File.Move(temp, target);
                sequence = nextSequence;
                currentSlot = nextSlot;
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        Envelope ReadEnvelope(string file)
        {
            try
            {
                var info = new FileInfo(file);
                if (!info.Exists || info.Length < 2 || info.Length > MaximumBytes) return null;
                var record = JsonUtility.FromJson<Envelope>(File.ReadAllText(file));
                return record != null && record.sequence > 0 && record.payload != null &&
                    record.digest == Digest(record.sequence, record.payload) ? record : null;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (ArgumentException) { return null; }
        }

        string Slot(int slot) => Path.Combine(folder, "profile-" + slot + ".json");

        static string Digest(long sequence, string payload)
        {
            using (var sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(
                    sequence.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n" + payload)));
        }

        public static string CleanName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            var builder = new StringBuilder(NicknameLimit);
            var elements = System.Globalization.StringInfo.GetTextElementEnumerator(name.Trim());
            while (elements.MoveNext() && builder.Length < NicknameLimit)
            {
                string element = elements.GetTextElement();
                if (builder.Length + element.Length > NicknameLimit) break;
                if (!char.IsControl(element, 0)) builder.Append(element);
            }
            return builder.ToString().Trim();
        }
    }
}
