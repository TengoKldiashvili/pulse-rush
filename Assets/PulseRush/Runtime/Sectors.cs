using System;
using UnityEngine;

namespace PulseRush
{
    public enum Sector { Endless, Relay, Flux, Dockyard, Foundry, Switchyard, Overpass, Crosswind, Terminus }

    public static class Sectors
    {
        public const int Count = 9;
        public static readonly Sector[] BrowseOrder={Sector.Endless,Sector.Dockyard,Sector.Foundry,Sector.Switchyard,Sector.Overpass,Sector.Crosswind,Sector.Terminus,Sector.Relay,Sector.Flux};
        static readonly string[] names = { "ENDLESS", "RELAY", "FLUX", "DOCKYARD", "FOUNDRY", "SWITCHYARD", "OVERPASS", "CROSSWIND", "TERMINUS" };
        static readonly int[] costs = { 0, 40, 100, 0, 80, 140, 180, 220, 300 };
        static readonly int[] targets = { 0, 1200, 1400, 1600, 1800, 1900, 2100, 2200, 2400 };
        static readonly int[] cleanGoals = { 0, 4, 4, 4, 5, 5, 6, 6, 8 };
        static readonly string[] details = { "A new road every run.", "Linked gates. One repeatable route.", "Retracting barriers. One repeatable route.",
            "Wide turns. Find your line.", "Concrete chicanes. Read two moves ahead.", "Choose which gate opens next.",
            "Long approaches. Precise exits.", "Moving carriers. Commit to your route.", "Everything connects. Own the road." };
        public static bool Valid(Sector s) => (int)s >= 0 && (int)s < Count;
        public static bool Authored(Sector s) => s >= Sector.Dockyard && Valid(s);
        public static string Title(Sector s) => Valid(s) ? names[(int)s] : names[0];
        public static int Cost(Sector s) => Valid(s) ? costs[(int)s] : int.MaxValue;
        public static int Seed(Sector s) => s == Sector.Relay ? 77103 : s == Sector.Flux ? 92147 : 50900 + (int)s * 719;
        public static double Target(Sector s) => Valid(s) ? targets[(int)s] : 0;
        public static int CleanGoal(Sector s) => Valid(s) ? cleanGoals[(int)s] : 0;
        public static int ChoiceGoal(Sector s) => s == Sector.Switchyard || s == Sector.Terminus ? 2 : s == Sector.Crosswind ? 1 : 0;
        public static float SpeedLimit(Sector s) => s == Sector.Dockyard ? 3.6f : s == Sector.Relay || s == Sector.Flux || s == Sector.Foundry ? 3.8f : 4;
        public static string Description(Sector s) => Valid(s) ? details[(int)s] : "";
        public static bool Allows(Sector s, BarrierKind kind) => s == Sector.Endless || Authored(s) || kind == BarrierKind.Choke || kind == BarrierKind.WaveTunnel ||
            (s == Sector.Relay ? kind == BarrierKind.DoubleLock || kind == BarrierKind.SlantedFins || kind == BarrierKind.AlternatingTeeth :
            kind == BarrierKind.SlidingGap || kind == BarrierKind.BreathingWalls || kind == BarrierKind.EnergyFront || kind == BarrierKind.CompressionWave);
        public static bool Unlocked(SaveData p, Sector s) => Valid(s) && ((p.unlockedSectors | 9) & (1 << (int)s)) != 0;
        public static bool TryUnlock(SaveData p, Sector s)
        {
            if (!Valid(s) || Unlocked(p, s) || p.energyBalance < Cost(s)) return false;
            p.energyBalance -= Cost(s); p.unlockedSectors |= 1 << (int)s; return true;
        }
        public static int Stars(SaveData p, Sector s) => s == Sector.Relay ? p.relayStars : s == Sector.Flux ? p.fluxStars :
            Authored(s) && p.roadStars != null && p.roadStars.Length == 6 ? p.roadStars[(int)s - 3] : 0;
        public static int BestClean(SaveData p, Sector s) => s == Sector.Relay ? p.relayBestClean : s == Sector.Flux ? p.fluxBestClean :
            Authored(s) && p.roadBestClean != null && p.roadBestClean.Length == 6 ? p.roadBestClean[(int)s - 3] : 0;
        public static int ClearStars(int clean, int total) => clean >= Math.Max(6, (int)Math.Ceiling(total * .9)) ? 3 : clean >= Math.Max(5, (int)Math.Ceiling(total * .65)) ? 2 : 1;
        public static int Complete(SaveData p, Sector s, int clean, int total, float seconds, int choices = 0)
        {
            if (!Valid(s) || s == Sector.Endless || clean < CleanGoal(s) || choices < ChoiceGoal(s) || seconds <= 0 || float.IsNaN(seconds) || float.IsInfinity(seconds)) return 0;
            int stars = ClearStars(clean, total); bool first = Stars(p, s) == 0;
            if (s == Sector.Relay) { p.relayStars = Math.Max(p.relayStars, stars); p.relayBestClean = Math.Max(p.relayBestClean, clean); }
            else if (s == Sector.Flux) { p.fluxStars = Math.Max(p.fluxStars, stars); p.fluxBestClean = Math.Max(p.fluxBestClean, clean); }
            else
            {
                if (p.roadStars == null || p.roadStars.Length != 6) p.roadStars = new int[6];
                if (p.roadBestClean == null || p.roadBestClean.Length != 6) p.roadBestClean = new int[6];
                int i = (int)s - 3; p.roadStars[i] = Math.Max(p.roadStars[i], stars); p.roadBestClean[i] = Math.Max(p.roadBestClean[i], clean);
            }
            int bonus = first ? s == Sector.Relay ? 10 : s == Sector.Flux ? 20 : 20 + ((int)s - 3) * 5 : 0;
            p.energyBalance += Math.Min(bonus, long.MaxValue - p.energyBalance); return bonus;
        }
    }

    public static class RoadRewards
    {
        public static string Name(int style) => style == 1 ? "VECTOR" : style == 2 ? "APEX" : "SERIES 01";
        public static bool Owned(SaveData p, int style)
        {
            if (style == 0) return true;
            int cleared = 0, mastered = 0;
            for (int i = 3; i < Sectors.Count; i++) { int stars = Sectors.Stars(p, (Sector)i); if (stars > 0) cleared++; if (stars == 3) mastered++; }
            return style == 1 ? cleared >= 1 : style == 2 && mastered >= 3;
        }
        public static string Requirement(int style) => style == 0 ? "Your original road dart." : style == 1 ? "Clear any new road sector." : "Master 3 road sectors at 3 / 3.";
    }

    public sealed class RunMastery
    {
        public int Contacts { get; private set; }
        public int Clean { get; private set; }
        public int Linked { get; private set; }
        public int Risk { get; private set; }
        public int Choices { get; private set; }
        public void Reset() { Contacts = Clean = Linked = Risk = Choices = 0; }
        public void Add(SignalContact c) { Contacts++; if (c.Clean) Clean++; if (c.Linked) Linked++; if (c.Risk) Risk++; }
        public void Choose() => Choices++;
        public string Grade => Contacts < 3 ? "—" : Clean >= Contacts * .9f ? "S" : Clean >= Contacts * .75f ? "A" : Clean >= Contacts * .5f ? "B" : Clean > 0 ? "C" : "D";
    }
}
