using EcoClean.Victory;

/// <summary>Session results carried from the park through the beach to Victory.</summary>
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
        EcoProgressSave.ResetRunResults();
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
        if (EcoProgressSave.BeachComplete && ParkTotal + BeachTotal > 0)
        {
            int cleaned = ParkCleaned + BeachCleaned;
            int total = ParkTotal + BeachTotal;
            VictoryResultsHandoff.SetFinal(ParkScore, BeachScore, ParkScore + BeachScore,
                cleaned, total, cleaned * 100f / total);
        }
    }

    public static int CompletePark(int score, int cleaned, int total)
    {
        int coinsBefore = EcoProgressSave.EcoCoins;
        ParkScore = score;
        ParkCleaned = cleaned;
        ParkTotal = total;
        ParkComplete = true;
        EcoProgressSave.CompletePark(score, cleaned, total);
        return EcoProgressSave.EcoCoins - coinsBefore;
    }

    public static void CompleteBeach(int score, int cleaned, int total)
    {
        BeachScore = score;
        BeachCleaned = cleaned;
        BeachTotal = total;
        EcoProgressSave.CompleteBeach(score, cleaned, total);
        int allCleaned = ParkCleaned + BeachCleaned;
        int allTotal = ParkTotal + BeachTotal;
        VictoryResultsHandoff.SetFinal(ParkScore, BeachScore, ParkScore + BeachScore,
            allCleaned, allTotal, allTotal > 0 ? allCleaned * 100f / allTotal : 0f);
    }

    public static void CompleteCity(int score, int cleaned, int total)
    {
        CityScore = score;
        CityCleaned = cleaned;
        CityTotal = total;
        EcoProgressSave.CompleteCity(score, cleaned, total);
        int allCleaned = ParkCleaned + BeachCleaned + CityCleaned;
        int allTotal = ParkTotal + BeachTotal + CityTotal;
        VictoryResultsHandoff.Set(score, allCleaned, allTotal,
            allTotal > 0 ? allCleaned * 100f / allTotal : 0f);
    }
}
