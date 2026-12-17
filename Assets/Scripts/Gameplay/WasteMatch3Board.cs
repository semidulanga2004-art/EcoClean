using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public enum WasteTileKind
{
    PlasticBottle, PlasticBag, PlasticCup, PlasticWrapper, PlasticContainer, PlasticStraw,
    Newspaper, Cardboard, PaperSheet, PaperCarton, PaperPackaging,
    BananaPeel, AppleCore, OrangePeel, VegetableScraps, FoodWaste
}

/// <summary>Match-3 board rules, independent of any particular UI or reward mode.</summary>
public sealed class WasteMatch3Board
{
    public const int Width = 6;
    public const int Height = 6;
    private readonly WasteTileKind[,] cells = new WasteTileKind[Height, Width];
    private readonly WasteTileKind[] allowed;
    private readonly System.Random random;

    public WasteMatch3Board(WasteTileKind[] allowedTypes, int seed, string challengeId)
    {
        allowed = allowedTypes == null || allowedTypes.Length < 3
            ? new[] { WasteTileKind.PlasticBottle, WasteTileKind.PlasticBag, WasteTileKind.PlasticCup }
            : (WasteTileKind[])allowedTypes.Clone();
        random = new System.Random(seed);
        CreateFreshPlayableLayout(challengeId);
    }

    public WasteTileKind Get(int row, int column) => cells[row, column];

    public bool TrySwap(int rowA, int colA, int rowB, int colB)
    {
        if (!Inside(rowA, colA) || !Inside(rowB, colB) ||
            Mathf.Abs(rowA - rowB) + Mathf.Abs(colA - colB) != 1) return false;
        Swap(rowA, colA, rowB, colB);
        if (FindMatches().Count > 0) return true;
        Swap(rowA, colA, rowB, colB);
        return false;
    }

    public List<MatchRun> FindMatches()
    {
        var matches = new List<MatchRun>();
        for (int row = 0; row < Height; row++)
        {
            int start = 0;
            while (start < Width)
            {
                int end = start + 1;
                while (end < Width && cells[row, end] == cells[row, start]) end++;
                if (end - start >= 3) matches.Add(new MatchRun(cells[row, start], true, row, start, end - start));
                start = end;
            }
        }
        for (int column = 0; column < Width; column++)
        {
            int start = 0;
            while (start < Height)
            {
                int end = start + 1;
                while (end < Height && cells[end, column] == cells[start, column]) end++;
                if (end - start >= 3) matches.Add(new MatchRun(cells[start, column], false, column, start, end - start));
                start = end;
            }
        }
        return matches;
    }

    /// <summary>Builds the effect set. Four clears a full line; five clears every matching waste type.</summary>
    public HashSet<int> BuildClearSet(List<MatchRun> matches)
    {
        var clear = new HashSet<int>();
        foreach (MatchRun run in matches)
        {
            for (int i = 0; i < run.Length; i++)
                clear.Add(run.Horizontal ? run.Fixed * Width + run.Start + i : (run.Start + i) * Width + run.Fixed);

            if (run.Length == 4)
            {
                if (run.Horizontal)
                    for (int column = 0; column < Width; column++) clear.Add(run.Fixed * Width + column);
                else
                    for (int row = 0; row < Height; row++) clear.Add(row * Width + run.Fixed);
            }
            else if (run.Length >= 5)
            {
                for (int row = 0; row < Height; row++)
                for (int column = 0; column < Width; column++)
                    if (cells[row, column] == run.Kind) clear.Add(row * Width + column);
            }
        }
        return clear;
    }

    public WasteTileKind[] ClearDropAndRefill(HashSet<int> cleared)
    {
        var collected = new WasteTileKind[cleared.Count];
        int index = 0;
        foreach (int cell in cleared) collected[index++] = cells[cell / Width, cell % Width];
        for (int column = 0; column < Width; column++)
        {
            int write = Height - 1;
            for (int row = Height - 1; row >= 0; row--)
            {
                if (cleared.Contains(row * Width + column)) continue;
                cells[write--, column] = cells[row, column];
            }
            while (write >= 0) cells[write--, column] = RandomType();
        }
        return collected;
    }

    public bool HasPossibleMove()
    {
        for (int row = 0; row < Height; row++)
        for (int column = 0; column < Width; column++)
        {
            if (column + 1 < Width && IsValidSwap(row, column, row, column + 1)) return true;
            if (row + 1 < Height && IsValidSwap(row, column, row + 1, column)) return true;
        }
        return false;
    }

    public void Reshuffle()
    {
        CreateFreshPlayableLayout(null);
    }

    public string LayoutHash()
    {
        var text = new StringBuilder(Height * Width);
        for (int row = 0; row < Height; row++)
        for (int column = 0; column < Width; column++) text.Append((int)cells[row, column]).Append(',');
        return StableHash(text.ToString()).ToString("X8");
    }

    private void CreateFreshPlayableLayout(string challengeId)
    {
        for (int attempt = 0; attempt < 300; attempt++)
        {
            for (int row = 0; row < Height; row++)
            for (int column = 0; column < Width; column++)
            {
                WasteTileKind kind;
                do { kind = RandomType(); }
                while ((column >= 2 && cells[row, column - 1] == kind && cells[row, column - 2] == kind) ||
                       (row >= 2 && cells[row - 1, column] == kind && cells[row - 2, column] == kind));
                cells[row, column] = kind;
            }

            if (!HasPossibleMove()) continue;
            if (challengeId != null && !EcoProgressSave.TryRememberPuzzleLayout(challengeId, LayoutHash())) continue;
            return;
        }

        // Guaranteed no-match layout with a known legal swap, rotated to avoid a fixed fallback board.
        for (int offset = 0; offset < allowed.Length; offset++)
        {
            for (int row = 0; row < Height; row++)
            for (int column = 0; column < Width; column++)
                cells[row, column] = allowed[(row + column * 2 + offset) % allowed.Length];
            cells[0, 0] = allowed[offset % allowed.Length];
            cells[0, 1] = allowed[(offset + 1) % allowed.Length];
            cells[0, 2] = allowed[offset % allowed.Length];
            cells[1, 1] = allowed[offset % allowed.Length];
            if (FindMatches().Count == 0 && HasPossibleMove() &&
                (challengeId == null || EcoProgressSave.TryRememberPuzzleLayout(challengeId, LayoutHash()))) return;
        }
    }

    private WasteTileKind RandomType() => allowed[random.Next(allowed.Length)];

    private bool IsValidSwap(int rowA, int colA, int rowB, int colB)
    {
        Swap(rowA, colA, rowB, colB);
        bool result = FindMatches().Count > 0;
        Swap(rowA, colA, rowB, colB);
        return result;
    }

    private void Swap(int rowA, int colA, int rowB, int colB)
    {
        WasteTileKind value = cells[rowA, colA];
        cells[rowA, colA] = cells[rowB, colB];
        cells[rowB, colB] = value;
    }

    private static bool Inside(int row, int column) => row >= 0 && row < Height && column >= 0 && column < Width;

    private static int StableHash(string value)
    {
        unchecked
        {
            int hash = 23;
            foreach (char character in value) hash = hash * 31 + character;
            return hash;
        }
    }
}

public struct MatchRun
{
    public WasteTileKind Kind;
    public bool Horizontal;
    public int Fixed;
    public int Start;
    public int Length;

    public MatchRun(WasteTileKind kind, bool horizontal, int fixedIndex, int start, int length)
    {
        Kind = kind;
        Horizontal = horizontal;
        Fixed = fixedIndex;
        Start = start;
        Length = length;
    }
}
