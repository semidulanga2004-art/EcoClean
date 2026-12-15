using UnityEngine;

/// <summary>Persistent EcoClean progression and economy stored in Unity PlayerPrefs.</summary>
public static class EcoProgressSave
{
    private const string ParkUnlockedKey = "EcoClean.ParkUnlocked";
    private const string ParkCompleteKey = "EcoClean.ParkComplete";
    private const string BeachCompleteKey = "EcoClean.BeachComplete";
    private const string ParkScoreKey = "EcoClean.ParkScore";
    private const string ParkCleanedKey = "EcoClean.ParkCleaned";
    private const string ParkTotalKey = "EcoClean.ParkTotal";
    private const string BeachScoreKey = "EcoClean.BeachScore";
    private const string BeachCleanedKey = "EcoClean.BeachCleaned";
    private const string BeachTotalKey = "EcoClean.BeachTotal";
    private const string CoinsKey = "EcoClean.EcoCoins";
    private const string WorkersKey = "EcoClean.RecruitedWorkers";

    public static bool ParkComplete => PlayerPrefs.GetInt(ParkCompleteKey, 0) != 0;
    public static bool BeachUnlocked => ParkComplete || PlayerPrefs.GetInt(ParkUnlockedKey, 0) != 0;
    public static bool BeachComplete => PlayerPrefs.GetInt(BeachCompleteKey, 0) != 0;
    public static int ParkScore => PlayerPrefs.GetInt(ParkScoreKey, 0);
    public static int ParkCleaned => PlayerPrefs.GetInt(ParkCleanedKey, 0);
    public static int ParkTotal => PlayerPrefs.GetInt(ParkTotalKey, 0);
    public static int BeachScore => PlayerPrefs.GetInt(BeachScoreKey, 0);
    public static int BeachCleaned => PlayerPrefs.GetInt(BeachCleanedKey, 0);
    public static int BeachTotal => PlayerPrefs.GetInt(BeachTotalKey, 0);
    public static int EcoCoins => PlayerPrefs.GetInt(CoinsKey, 0);
    public static int RecruitedWorkers => PlayerPrefs.GetInt(WorkersKey, 0);

    public static void CompletePark(int score, int cleaned, int total)
    {
        bool firstCompletion = !BeachUnlocked;
        PlayerPrefs.SetInt(ParkUnlockedKey, 1);
        PlayerPrefs.SetInt(ParkCompleteKey, 1);
        PlayerPrefs.SetInt(ParkScoreKey, score);
        PlayerPrefs.SetInt(ParkCleanedKey, cleaned);
        PlayerPrefs.SetInt(ParkTotalKey, total);
        if (firstCompletion) AwardCoins(100);
        PlayerPrefs.Save();
    }

    public static bool CompleteZone(int zoneIndex)
    {
        string key = "EcoClean.BeachZone." + zoneIndex + ".Restored";
        if (PlayerPrefs.GetInt(key, 0) != 0) return false;
        PlayerPrefs.SetInt(key, 1);
        AwardCoins(25);
        PlayerPrefs.Save();
        return true;
    }

    public static bool IsZoneRestored(int zoneIndex)
    {
        return PlayerPrefs.GetInt("EcoClean.BeachZone." + zoneIndex + ".Restored", 0) != 0;
    }

    public static bool TryRecruitWorker(int cost)
    {
        if (EcoCoins < cost) return false;
        PlayerPrefs.SetInt(CoinsKey, EcoCoins - cost);
        PlayerPrefs.SetInt(WorkersKey, RecruitedWorkers + 1);
        PlayerPrefs.Save();
        return true;
    }

    public static void CompleteBeach(int score, int cleaned, int total)
    {
        PlayerPrefs.SetInt(BeachCompleteKey, 1);
        PlayerPrefs.SetInt(BeachScoreKey, score);
        PlayerPrefs.SetInt(BeachCleanedKey, cleaned);
        PlayerPrefs.SetInt(BeachTotalKey, total);
        PlayerPrefs.Save();
    }

    public static void ResetRunResults()
    {
        PlayerPrefs.SetInt(ParkCompleteKey, 0);
        PlayerPrefs.SetInt(BeachCompleteKey, 0);
        PlayerPrefs.SetInt(ParkScoreKey, 0);
        PlayerPrefs.SetInt(ParkCleanedKey, 0);
        PlayerPrefs.SetInt(ParkTotalKey, 0);
        PlayerPrefs.SetInt(BeachScoreKey, 0);
        PlayerPrefs.SetInt(BeachCleanedKey, 0);
        PlayerPrefs.SetInt(BeachTotalKey, 0);
        PlayerPrefs.Save();
    }

    private static void AwardCoins(int amount)
    {
        PlayerPrefs.SetInt(CoinsKey, EcoCoins + amount);
    }
}
