using System;
using System.Collections.Generic;
using UnityEngine;

public enum PuzzleObjectiveKind
{
    CollectWaste,
    ReachScore
}

[Serializable]
public sealed class PuzzleChallengeDefinition
{
    public string id;
    public string title;
    public WasteTileKind[] availableTiles;
    public PuzzleObjectiveKind objective;
    public WasteTileKind targetWaste;
    public int targetCount;
    public int moves;
    public int twoStarScore;
    public int threeStarScore;

    public PuzzleChallengeDefinition(string id, string title, WasteTileKind[] types,
        PuzzleObjectiveKind objective, WasteTileKind targetWaste, int targetCount, int moves,
        int twoStarScore, int threeStarScore)
    {
        this.id = id;
        this.title = title;
        availableTiles = types;
        this.objective = objective;
        this.targetWaste = targetWaste;
        this.targetCount = targetCount;
        this.moves = moves;
        this.twoStarScore = twoStarScore;
        this.threeStarScore = threeStarScore;
    }
}

public sealed class PuzzleLevelDefinition
{
    public string id;
    public string displayName;
    public string clueArea;
    public string clueText;
    public string hiddenWasteAnchor;
    public Vector3 hiddenWasteOffset;
    public float searchAreaRadius;
    public string workerId;
    public string workerName;
    public string recruitmentAnchor;
    public List<PuzzleChallengeDefinition> challenges;

    public PuzzleLevelDefinition(string id, string displayName, string clueArea, string clueText,
        string hiddenWasteAnchor, Vector3 hiddenWasteOffset, float searchAreaRadius,
        string workerId, string workerName, string recruitmentAnchor, List<PuzzleChallengeDefinition> challenges)
    {
        this.id = id;
        this.displayName = displayName;
        this.clueArea = clueArea;
        this.clueText = clueText;
        this.hiddenWasteAnchor = hiddenWasteAnchor;
        this.hiddenWasteOffset = hiddenWasteOffset;
        this.searchAreaRadius = Mathf.Max(2f, searchAreaRadius);
        this.workerId = workerId;
        this.workerName = workerName;
        this.recruitmentAnchor = recruitmentAnchor;
        this.challenges = challenges ?? new List<PuzzleChallengeDefinition>();
    }
}

/// <summary>Level registration point for reusable normal puzzle and recruitment content.</summary>
public static class PuzzleChallengeCatalog
{
    public const string ParkLevel = "Level1.Park";
    public const string BeachLevel = "Level2.Beach";
    public const string CityLevel = "Level3.City";
    public const string FutureLevel3 = "Level3.Future";

    private static readonly Dictionary<string, PuzzleLevelDefinition> levels = new Dictionary<string, PuzzleLevelDefinition>();

    static PuzzleChallengeCatalog()
    {
        WasteTileKind[] plastic = { WasteTileKind.PlasticBottle, WasteTileKind.PlasticBag, WasteTileKind.PlasticCup,
            WasteTileKind.PlasticWrapper, WasteTileKind.PlasticContainer, WasteTileKind.PlasticStraw };
        WasteTileKind[] intermediate = { WasteTileKind.PlasticBottle, WasteTileKind.PlasticBag,
            WasteTileKind.PlasticCup, WasteTileKind.Newspaper, WasteTileKind.Cardboard, WasteTileKind.PaperPackaging };
        WasteTileKind[] mixed = { WasteTileKind.PlasticWrapper, WasteTileKind.PlasticContainer,
            WasteTileKind.PaperSheet, WasteTileKind.PaperCarton, WasteTileKind.BananaPeel, WasteTileKind.FoodWaste };
        WasteTileKind[] advanced = { WasteTileKind.PlasticStraw, WasteTileKind.PlasticCup,
            WasteTileKind.Newspaper, WasteTileKind.PaperPackaging, WasteTileKind.OrangePeel, WasteTileKind.VegetableScraps };

        RegisterLevel(ParkLevel, new PuzzleLevelDefinition(ParkLevel, "PARK PUZZLE CENTRE",
            "Area 2 collection shelter", "Search the collection shelter garden and nearby pond path.",
            "E2_Deco_Collection shelter roof", new Vector3(4.8f, -2.6f, -3.6f), 8f,
            "Worker.Park.SortingHelper", "Park Sorting Helper", "E2_Deco_Collection shelter roof",
            new List<PuzzleChallengeDefinition>
            {
                Challenge("P1-01", "Bottle Round", plastic, WasteTileKind.PlasticBottle, 8, 20, 120, 220),
                Challenge("P1-02", "Paper Sweep", intermediate, WasteTileKind.Newspaper, 9, 19, 150, 260),
                Challenge("P1-03", "Picnic Cleanup", mixed, WasteTileKind.FoodWaste, 8, 18, 180, 290),
                Challenge("P1-04", "Sorting Sprint", advanced, PuzzleObjectiveKind.ReachScore, WasteTileKind.PlasticBottle, 300, 18, 300, 430),
                Challenge("P1-05", "Park Finale", intermediate, WasteTileKind.Cardboard, 10, 17, 220, 350)
            }));

        RegisterLevel(BeachLevel, new PuzzleLevelDefinition(BeachLevel, "BEACH PUZZLE CENTRE",
            "Kottu Kade shoreline", "Search the sand and seating area around Kottu Kade.",
            "BeachKiosk", new Vector3(-3.4f, 0f, 4.6f), 8f,
            "Worker.Beach.CoastalHelper", "Coastal Sorting Helper", "BeachKiosk",
            new List<PuzzleChallengeDefinition>
            {
                Challenge("B2-01", "Shoreline Bottles", plastic, WasteTileKind.PlasticBottle, 9, 20, 140, 240),
                Challenge("B2-02", "Pier Paper Trail", intermediate, WasteTileKind.PaperPackaging, 10, 19, 180, 290),
                Challenge("B2-03", "Food Stall Scraps", mixed, WasteTileKind.FoodWaste, 9, 18, 210, 330),
                Challenge("B2-04", "Coastal Score Run", advanced, PuzzleObjectiveKind.ReachScore, WasteTileKind.PlasticCup, 330, 17, 330, 470),
                Challenge("B2-05", "Final Beach Sweep", mixed, WasteTileKind.PlasticWrapper, 10, 17, 250, 390)
            }));

        RegisterLevel(CityLevel, new PuzzleLevelDefinition(CityLevel, "CITY PUZZLE CENTRE",
            "City park", "Search the green space inside the City park.",
            "CityBlock_Park", new Vector3(2f, 0f, 2f), 9f,
            "Worker.City.SortingHelper", "City Sorting Helper", "CityBlock_Plaza",
            new List<PuzzleChallengeDefinition>
            {
                Challenge("C3-01", "City Bottle Sweep", plastic, WasteTileKind.PlasticBottle, 9, 20, 140, 240),
                Challenge("C3-02", "Plaza Paper Run", intermediate, WasteTileKind.Cardboard, 10, 19, 180, 290),
                Challenge("C3-03", "Park Picnic Cleanup", mixed, WasteTileKind.FoodWaste, 9, 18, 210, 330),
                Challenge("C3-04", "City Score Sprint", advanced, PuzzleObjectiveKind.ReachScore, WasteTileKind.PlasticCup, 330, 17, 330, 470)
            }));
    }

    public static void RegisterLevel(string levelId, PuzzleLevelDefinition definition)
    {
        if (string.IsNullOrWhiteSpace(levelId) || definition == null) return;
        definition.id = levelId;
        levels[levelId] = definition;
    }

    public static bool TryGetLevel(string levelId, out PuzzleLevelDefinition definition) => levels.TryGetValue(levelId, out definition);

    public static PuzzleLevelDefinition GetLevel(string levelId) => TryGetLevel(levelId, out PuzzleLevelDefinition definition) ? definition : null;

    public static PuzzleChallengeDefinition GetChallenge(string challengeId)
    {
        foreach (PuzzleLevelDefinition level in levels.Values)
            foreach (PuzzleChallengeDefinition challenge in level.challenges)
                if (challenge.id == challengeId) return challenge;
        return null;
    }

    public static bool IsChallengeUnlocked(PuzzleLevelDefinition level, int index)
    {
        return level != null && index >= 0 && index < level.challenges.Count &&
            (index == 0 || EcoProgressSave.IsPuzzleChallengeCompleted(level.challenges[index - 1].id));
    }

    private static PuzzleChallengeDefinition Challenge(string id, string title, WasteTileKind[] types,
        WasteTileKind target, int targetCount, int moves, int twoStars, int threeStars) =>
        Challenge(id, title, types, PuzzleObjectiveKind.CollectWaste, target, targetCount, moves, twoStars, threeStars);

    private static PuzzleChallengeDefinition Challenge(string id, string title, WasteTileKind[] types,
        PuzzleObjectiveKind objective, WasteTileKind target, int targetCount, int moves, int twoStars, int threeStars) =>
        new PuzzleChallengeDefinition(id, title, types, objective, target, targetCount, moves, twoStars, threeStars);

}
