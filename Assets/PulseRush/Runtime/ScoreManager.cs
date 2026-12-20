using System;
using UnityEngine;

namespace PulseRush
{
    public sealed class ScoreManager : MonoBehaviour
    {
        public int Score { get; private set; }
        public int Best { get; private set; }
        public int BestAtStart { get; private set; }
        public bool NewBest => Score > BestAtStart;
        public event Action<int> BestChanged;

        public void Setup(int best) => Best = best;
        public void ResetRun()
        {
            Score = 0;
            BestAtStart = Best;
        }

        public void CollectEnergy(bool bonus) => AddPoints(bonus ? 2 : 1);

        public void AddPoints(int points)
        {
            Score += Math.Min(points, int.MaxValue - Score);
            if (Score <= Best) return;
            Best = Score;
            BestChanged?.Invoke(Best);
        }
    }
}
