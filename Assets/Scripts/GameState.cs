using System.Text.RegularExpressions;
using UnityEngine;

public static class GameState
{
    public const int TotalLevels = 10;
    public const int BaseCoinsRequired = 20;
    public const int CoinsIncrementPerLevel = 10;

    // Общее количество собранных монет за всю игру
    public static int Coins = 0;

    // Монеты, собранные на текущем уровне (нужны для открытия портала текущего уровня)
    public static int LevelCoins = 0;

    // Номер текущего уровня (1..10)
    public static int CurrentLevel = 1;

    // Сколько монет нужно собрать на текущем уровне:
    // Level 1 = 20, Level 2 = 30, Level 3 = 40, ..., Level 10 = 110
    public static int CoinsRequired = BaseCoinsRequired;

    public static int GetCoinsRequiredForLevel(int level)
    {
        int clampedLevel = Mathf.Max(1, level);
        return BaseCoinsRequired + (clampedLevel - 1) * CoinsIncrementPerLevel;
    }

    public static string GetNextSceneName(int level)
    {
        int clampedLevel = Mathf.Max(1, level);
        if (clampedLevel < TotalLevels)
            return "Level" + (clampedLevel + 1);

        // После прохождения 10-го уровня возвращаемся на стартовую сцену
        return "SampleScene";
    }

    public static int GetLevelFromSceneName(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return 1;

        Match match = Regex.Match(sceneName, @"Level(\d+)", RegexOptions.IgnoreCase);
        if (match.Success && int.TryParse(match.Groups[1].Value, out int parsedLevel))
        {
            return Mathf.Clamp(parsedLevel, 1, TotalLevels);
        }

        // SampleScene считается уровнем 1
        return 1;
    }

    public static void SyncWithScene(string sceneName)
    {
        int level = GetLevelFromSceneName(sceneName);
        if (level != CurrentLevel)
        {
            CurrentLevel = level;
            LevelCoins = 0;
        }
        CoinsRequired = GetCoinsRequiredForLevel(CurrentLevel);
    }

    public static void PrepareForNextLevel(string nextSceneName)
    {
        CurrentLevel = GetLevelFromSceneName(nextSceneName);
        LevelCoins = 0;
        CoinsRequired = GetCoinsRequiredForLevel(CurrentLevel);
    }

    public static void AddCoins(int amount)
    {
        Coins += amount;
        LevelCoins += amount;
    }

    public static void ResetIfNeeded()
    {
        // Сброс для «новой игры»
        Coins = 0;
        LevelCoins = 0;
        CurrentLevel = 1;
        CoinsRequired = BaseCoinsRequired;
    }
}
