using UnityEngine;

/// <summary>Persistent EcoClean progression and economy stored in Unity PlayerPrefs.</summary>
public static class EcoProgressSave
{
    private const string ParkUnlockedKey = "EcoClean.ParkUnlocked";
    private const string ParkCompleteKey = "EcoClean.ParkComplete";
    private const string BeachCompleteKey = "EcoClean.BeachComplete";
    private const string CityCompleteKey = "EcoClean.CityComplete";
    private const string CityScoreKey = "EcoClean.CityScore";
    private const string CityCleanedKey = "EcoClean.CityCleaned";
    private const string CityTotalKey = "EcoClean.CityTotal";
    private const string ParkScoreKey = "EcoClean.ParkScore";
    private const string ParkCleanedKey = "EcoClean.ParkCleaned";
    private const string ParkTotalKey = "EcoClean.ParkTotal";
    private const string BeachCheckpointScoreKey = "EcoClean.BeachCheckpointScore";
    private const string BeachScoreKey = "EcoClean.BeachScore";
    private const string BeachCleanedKey = "EcoClean.BeachCleaned";
    private const string BeachTotalKey = "EcoClean.BeachTotal";
    private const string CoinsKey = "EcoClean.EcoCoins";
    private const string WorkersKey = "EcoClean.RecruitedWorkers";
    private const string PuzzleStarsKey = "EcoClean.PuzzleStars";

    public static bool ParkComplete => PlayerPrefs.GetInt(ParkCompleteKey, 0) != 0;
    public static bool BeachUnlocked => ParkComplete || PlayerPrefs.GetInt(ParkUnlockedKey, 0) != 0;
    public static bool BeachComplete => PlayerPrefs.GetInt(BeachCompleteKey, 0) != 0;
    // Older versions cleared level results on navigation but kept zone achievements.
    public static bool BeachRestored => BeachComplete || AllBeachZonesRestored;
    public static bool CityUnlocked => CityComplete || BeachRestored;
    private static bool AllBeachZonesRestored
    {
        get
        {
            for (int zone = 0; zone < BeachLevelBootstrap.ZoneCount; zone++)
                if (!IsZoneRestored(zone)) return false;
            return true;
        }
    }
    public static bool CityComplete => PlayerPrefs.GetInt(CityCompleteKey, 0) != 0;
    public static int ParkScore => PlayerPrefs.GetInt(ParkScoreKey, 0);
    public static int ParkCleaned => PlayerPrefs.GetInt(ParkCleanedKey, 0);
    public static int ParkTotal => PlayerPrefs.GetInt(ParkTotalKey, 0);
    public static int BeachScore => PlayerPrefs.GetInt(BeachScoreKey, 0);
    public static int BeachCleaned => PlayerPrefs.GetInt(BeachCleanedKey, 0);
    public static int BeachTotal => PlayerPrefs.GetInt(BeachTotalKey, 0);
    public static int CityScore => PlayerPrefs.GetInt(CityScoreKey, 0);
    public static int CityCleaned => PlayerPrefs.GetInt(CityCleanedKey, 0);
    public static int CityTotal => PlayerPrefs.GetInt(CityTotalKey, 0);
    public static int EcoCoins => PlayerPrefs.GetInt(CoinsKey, 0);
    public static int RecruitedWorkers => PlayerPrefs.GetInt(WorkersKey, 0);
    public static int PuzzleStars => PlayerPrefs.GetInt(PuzzleStarsKey, 0);

    public static int GetPuzzleBestStars(string challengeId) =>
        PlayerPrefs.GetInt("EcoClean.Puzzle.BestStars." + SafeId(challengeId), 0);

    public static bool IsPuzzleChallengeCompleted(string challengeId) => GetPuzzleBestStars(challengeId) > 0;

    /// <returns>New stars added to the permanent balance.</returns>
    public static int RecordPuzzleResult(string challengeId, int stars)
    {
        if (string.IsNullOrWhiteSpace(challengeId)) return 0;
        stars = Mathf.Clamp(stars, 0, 3);
        string key = "EcoClean.Puzzle.BestStars." + SafeId(challengeId);
        int previous = PlayerPrefs.GetInt(key, 0);
        if (stars <= previous) return 0;

        int awarded = stars - previous;
        PlayerPrefs.SetInt(key, stars);
        PlayerPrefs.SetInt(PuzzleStarsKey, PuzzleStars + awarded);
        PlayerPrefs.Save();
        return awarded;
    }

    public static int NextPuzzleSeed(string challengeId)
    {
        string key = "EcoClean.Puzzle.Seed." + SafeId(challengeId);
        int seed = PlayerPrefs.GetInt(key, 0) + 1;
        PlayerPrefs.SetInt(key, seed);
        PlayerPrefs.Save();
        return seed;
    }

    public static bool TryRememberPuzzleLayout(string challengeId, string layoutHash)
    {
        if (string.IsNullOrWhiteSpace(challengeId) || string.IsNullOrWhiteSpace(layoutHash)) return false;
        string key = "EcoClean.Puzzle.History." + SafeId(challengeId);
        string[] recent = PlayerPrefs.GetString(key, string.Empty).Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries);
        foreach (string oldHash in recent) if (oldHash == layoutHash) return false;
        var history = new System.Collections.Generic.List<string>(recent) { layoutHash };
        if (history.Count > 8) history.RemoveAt(0);
        PlayerPrefs.SetString(key, string.Join(",", history));
        PlayerPrefs.Save();
        return true;
    }

    public static bool HasHiddenWasteClue(string levelId) =>
        PlayerPrefs.GetInt("EcoClean.Clue.Revealed." + SafeId(levelId), 0) != 0;

    public static bool HasFoundHiddenWaste(string levelId) =>
        PlayerPrefs.GetInt("EcoClean.HiddenWaste.Found." + SafeId(levelId), 0) != 0;

    private const string NatureKey = "EcoClean.Nature.";
    public static int RecruitmentPoints => PlayerPrefs.GetInt(NatureKey + "RP", 0);
    public static bool NatureIntroSeen => PlayerPrefs.GetInt(NatureKey + "Intro", 0) == 1;
    public static void FinishNatureIntro()
    {
        PlayerPrefs.SetInt(NatureKey + "Intro", 1);
        PlayerPrefs.Save();
    }

    public static bool HasLandscape(int index) =>
        PlayerPrefs.GetInt(NatureKey + NatureCollection.Ids[index], 0) == 1;

    internal static int FinishLandscape(int index)
    {
        if (HasLandscape(index)) return 0;
        PlayerPrefs.SetInt(NatureKey + NatureCollection.Ids[index], 1);
        PlayerPrefs.SetInt(NatureKey + "RP", RecruitmentPoints + NatureCollection.Reward);
        PlayerPrefs.Save();
        return NatureCollection.Reward;
    }

    public static bool HasSpecialist(int zone) =>
        PlayerPrefs.GetInt(NatureKey + "Helper." + zone, 0) == 1;

    internal static bool SpecialistAreaUnlocked(int zone)
    {
        if (zone < 0 || zone >= BeachLevelBootstrap.ZoneCount) return false;
        // A Beach replay has its own restoration state. Elsewhere use permanent progress.
        var beach = Object.FindFirstObjectByType<BeachZoneManager>();
        if (beach)
        {
            int current = beach.GetNextZoneToRestore();
            return current < 0 || zone <= current;
        }
        for (int i = 0; i < zone; i++)
            if (!BeachComplete && !IsZoneRestored(i)) return false;
        return true;
    }

    internal static bool HireSpecialist(int zone)
    {
        var team = NatureCollection.Data.team;
        if (zone < 0 || zone >= team.Length || HasSpecialist(zone) || !SpecialistAreaUnlocked(zone)) return false;
        int price = team[zone].cost;
        if (price <= 0 || RecruitmentPoints < price) return false;
        PlayerPrefs.SetInt(NatureKey + "Helper." + zone, 1);
        PlayerPrefs.SetInt(NatureKey + "RP", RecruitmentPoints - price);
        PlayerPrefs.Save();
        return true;
    }

    internal static bool TrySpendRevealStar()
    {
        int balance = PuzzleStars;
        if (balance < 1) return false;
        PlayerPrefs.SetInt(PuzzleStarsKey, balance - 1);
        PlayerPrefs.Save();
        return true;
    }

    public static bool TryRevealHiddenWasteClue(string levelId)
    {
        if (string.IsNullOrWhiteSpace(levelId) || HasHiddenWasteClue(levelId) || HasFoundHiddenWaste(levelId) || PuzzleStars < 1)
            return false;
        PlayerPrefs.SetInt(PuzzleStarsKey, PuzzleStars - 1);
        PlayerPrefs.SetInt("EcoClean.Clue.Revealed." + SafeId(levelId), 1);
        PlayerPrefs.Save();
        return true;
    }

    public static bool MarkHiddenWasteFound(string levelId)
    {
        if (string.IsNullOrWhiteSpace(levelId) || HasFoundHiddenWaste(levelId)) return false;
        PlayerPrefs.SetInt("EcoClean.HiddenWaste.Found." + SafeId(levelId), 1);
        PlayerPrefs.Save();
        return true;
    }

    public static bool IsWorkerChallengeUnlocked(string workerId) =>
        PlayerPrefs.GetInt("EcoClean.Worker.Unlocked." + SafeId(workerId), 0) != 0;

    public static bool IsWorkerChallengeRecruited(string workerId) =>
        PlayerPrefs.GetInt("EcoClean.Worker.Recruited." + SafeId(workerId), 0) != 0;

    public static bool CompleteWorkerRecruitmentChallenge(string workerId)
    {
        if (string.IsNullOrWhiteSpace(workerId) || IsWorkerChallengeUnlocked(workerId)) return false;
        PlayerPrefs.SetInt("EcoClean.Worker.Unlocked." + SafeId(workerId), 1);
        string orderKey = "EcoClean.Worker.UnlockOrder";
        string order = PlayerPrefs.GetString(orderKey, string.Empty);
        if (System.Array.IndexOf(order.Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries), workerId) < 0)
            PlayerPrefs.SetString(orderKey, string.IsNullOrEmpty(order) ? workerId : order + "," + workerId);
        PlayerPrefs.Save();
        return true;
    }

    private const string ParkOvertimeKey = "EcoClean.ParkOvertime";
    private const string BeachOvertimeKey = "EcoClean.BeachOvertime";
    private const string CheckpointOvertimeKey = "EcoClean.CheckpointOvertime";
    public static int ParkOvertime => PlayerPrefs.GetInt(ParkOvertimeKey, 0);
    public static int BeachOvertime => PlayerPrefs.GetInt(BeachOvertimeKey, 0);
    public static int CheckpointOvertime => PlayerPrefs.GetInt(CheckpointOvertimeKey, 0);

    public static void CompletePark(int score, int cleaned, int total, int overtime = 0)
    {
        bool firstCompletion = !BeachUnlocked;
        PlayerPrefs.SetInt(ParkUnlockedKey, 1);
        PlayerPrefs.SetInt(ParkCompleteKey, 1);
        PlayerPrefs.SetInt(ParkScoreKey, score);
        PlayerPrefs.SetInt(ParkOvertimeKey, overtime);
        PlayerPrefs.SetInt(ParkCleanedKey, cleaned);
        PlayerPrefs.SetInt(ParkTotalKey, total);
        if (firstCompletion) AwardCoins(100);
        PlayerPrefs.Save();
    }

    public static bool CompleteZone(int zoneIndex, int score, int overtime = 0)
    {
        string key = "EcoClean.BeachZone." + zoneIndex + ".Restored";
        if (PlayerPrefs.GetInt(key, 0) != 0) return false;
        PlayerPrefs.SetInt(key, 1);
        PlayerPrefs.SetInt(BeachCheckpointScoreKey, score);
        PlayerPrefs.SetInt(CheckpointOvertimeKey, overtime);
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
        string workerId = FindNextUnlockedWorker();
        if (!string.IsNullOrEmpty(workerId))
            PlayerPrefs.SetInt("EcoClean.Worker.Recruited." + SafeId(workerId), 1);
        PlayerPrefs.Save();
        return true;
    }

    private static string FindNextUnlockedWorker()
    {
        string[] workerIds = PlayerPrefs.GetString("EcoClean.Worker.UnlockOrder", string.Empty)
            .Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries);
        foreach (string workerId in workerIds)
            if (IsWorkerChallengeUnlocked(workerId) && !IsWorkerChallengeRecruited(workerId)) return workerId;
        return string.Empty;
    }

    private static string SafeId(string id) => id.Replace("/", "_").Replace("\\", "_").Replace(",", "_");

    public static void CompleteBeach(int score, int cleaned, int total, int overtime = 0)
    {
        PlayerPrefs.SetInt(BeachCompleteKey, 1);
        PlayerPrefs.SetInt(BeachScoreKey, score);
        PlayerPrefs.SetInt(BeachOvertimeKey, overtime);
        PlayerPrefs.SetInt(BeachCleanedKey, cleaned);
        PlayerPrefs.SetInt(BeachTotalKey, total);
        PlayerPrefs.Save();
    }

    public static void CompleteCity(int score, int cleaned, int total)
    {
        bool firstCompletion = !CityComplete;
        PlayerPrefs.SetInt(CityCompleteKey, 1);
        PlayerPrefs.SetInt(CityScoreKey, score);
        PlayerPrefs.SetInt(CityCleanedKey, cleaned);
        PlayerPrefs.SetInt(CityTotalKey, total);
        if (firstCompletion) AwardCoins(100);
        PlayerPrefs.Save();
    }

    // Older partial saves have zone flags but no score. Never invent points or penalties.
    public static int BeachCheckpointScore => PlayerPrefs.GetInt(BeachCheckpointScoreKey, 0);

    private static void AwardCoins(int amount)
    {
        PlayerPrefs.SetInt(CoinsKey, EcoCoins + amount);
    }
}
