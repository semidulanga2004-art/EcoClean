using EcoClean.Victory;

/// <summary>Session results and the latest completed levels saved for Victory.</summary>
public static class GameRunProgress
{
    public static int ParkScore { get; private set; }
    public static int BeachScore { get; private set; }
    public static int ParkCleaned { get; private set; }
    public static int ParkTotal { get; private set; }
    public static int BeachCleaned { get; private set; }
    public static int BeachTotal { get; private set; }
    public static int CityScore { get; private set; }
    public static int CityCleaned { get; private set; }
    public static int CityTotal { get; private set; }
    public static bool ParkComplete { get; private set; }

    public static int Coins => EcoProgressSave.EcoCoins;

    public static void Reset()
    {
        // A new attempt clears the session, never the last completed levels or unlocks.
        ParkScore = BeachScore = ParkCleaned = ParkTotal = BeachCleaned = BeachTotal = 0;
        CityScore = CityCleaned = CityTotal = 0;
        ParkComplete = false;
        VictoryResultsHandoff.Clear();
    }

    public static void RestorePersistentProgress()
    {
        ParkScore = EcoProgressSave.ParkScore;
        ParkCleaned = EcoProgressSave.ParkCleaned;
        ParkTotal = EcoProgressSave.ParkTotal;
        BeachScore = EcoProgressSave.BeachScore;
        BeachCleaned = EcoProgressSave.BeachCleaned;
        BeachTotal = EcoProgressSave.BeachTotal;
        CityScore = EcoProgressSave.CityScore;
        CityCleaned = EcoProgressSave.CityCleaned;
        CityTotal = EcoProgressSave.CityTotal;
        ParkComplete = EcoProgressSave.ParkComplete;
        VictoryResultsHandoff.Clear();
        int cleaned = ParkCleaned + BeachCleaned + CityCleaned;
        int total = ParkTotal + BeachTotal + CityTotal;
        if (total == 0 || (BeachTotal == 0 && CityTotal == 0)) return;

        int score = ParkScore + BeachScore + CityScore;
        float percentage = cleaned * 100f / total;
        int overtime = EcoProgressSave.ParkOvertime + EcoProgressSave.BeachOvertime;
        if (CityTotal > 0)
            VictoryResultsHandoff.Set(score, cleaned, total, percentage, overtime);
        else
            VictoryResultsHandoff.SetFinal(ParkScore, BeachScore, score, cleaned, total, percentage, overtime);
    }

    public static int CompletePark(int score, int cleaned, int total, int overtime = 0)
    {
        int coinsBefore = EcoProgressSave.EcoCoins;
        ParkScore = score;
        ParkCleaned = cleaned;
        ParkTotal = total;
        ParkComplete = true;
        EcoProgressSave.CompletePark(score, cleaned, total, overtime);
        return EcoProgressSave.EcoCoins - coinsBefore;
    }

    public static void CompleteBeach(int score, int cleaned, int total, int overtime = 0)
    {
        EcoProgressSave.CompleteBeach(score, cleaned, total, overtime);
        RestorePersistentProgress();
    }

    public static void CompleteCity(int score, int cleaned, int total)
    {
        EcoProgressSave.CompleteCity(score, cleaned, total);
        RestorePersistentProgress();
    }
}
