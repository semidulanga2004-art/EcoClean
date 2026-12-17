using System;

namespace EcoClean.Victory
{
    /// <summary>
    /// Plain data holder for the results screen.
    /// percentage is 0-100 (e.g. 90 means 90%).
    /// </summary>
    [Serializable]
    public struct VictoryResultsData
    {
        public int finalScore;
        public int totalPenalties;
        public int cleanedCount;
        public int totalCount;
        public float percentage;
        public int parkScore;
        public int beachScore;
        public bool hasLevelScores;

        public VictoryResultsData(int finalScore, int cleanedCount, int totalCount, float percentage, int totalPenalties = 0)
        {
            this.finalScore = finalScore;
            this.totalPenalties = totalPenalties;
            this.cleanedCount = cleanedCount;
            this.totalCount = totalCount;
            this.percentage = percentage;
            parkScore = 0;
            beachScore = 0;
            hasLevelScores = false;
        }

        public VictoryResultsData(int parkScore, int beachScore, int finalScore, int cleanedCount, int totalCount, float percentage, int overtime = 0)
            : this(finalScore, cleanedCount, totalCount, percentage, overtime)
        {
            this.parkScore = parkScore;
            this.beachScore = beachScore;
            hasLevelScores = true;
        }
    }

    /// <summary>
    /// Optional hand-off between scenes. The project lead calls Set(...) in the
    /// Gameplay scene, then loads the Victory scene. VictoryResultsDisplay reads
    /// the values automatically when the Victory scene starts.
    /// </summary>
    public static class VictoryResultsHandoff
    {
        public static bool HasPending { get; private set; }
        public static VictoryResultsData Pending { get; private set; }

        public static void Set(int finalScore, int cleanedCount, int totalCount, float percentage, int totalPenalties = 0)
        {
            Pending = new VictoryResultsData(finalScore, cleanedCount, totalCount, percentage, totalPenalties);
            HasPending = true;
        }

        public static void SetFinal(int parkScore, int beachScore, int finalScore, int cleanedCount, int totalCount, float percentage, int overtime = 0)
        {
            Pending = new VictoryResultsData(parkScore, beachScore, finalScore, cleanedCount, totalCount, percentage, overtime);
            HasPending = true;
        }

        public static void Clear() { HasPending = false; }
    }
}
