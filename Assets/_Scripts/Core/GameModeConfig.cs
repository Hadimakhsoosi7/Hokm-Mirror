using System;
using UnityEngine;

[Serializable]
public class GameModeConfig
{
    [Header("Visuals")]
    public Sprite tableBackgroundSprite;

    public string titleFa;
    public string modeName = "Table_1";
    public int entryCost = 100;
    public int rewardAmount = 250;
    public CurrencyType entryType = CurrencyType.Coin;
    public CurrencyType rewardType = CurrencyType.Coin;
    public int handsPerRound = 3;

    [Header("Progression Rewards")]
    public int xpReward = 50;
    public int winTrophy = 30;
    public int loseTrophyPenalty = 10;

    [Header("Bot Difficulty Distribution (Max 3)")]
    [Range(0, 3)] public int easyBotCount = 0;
    [Range(0, 3)] public int mediumBotCount = 0;
    [Range(0, 3)] public int hardBotCount = 0;

    [Header("Coup Rules (read from TablesData)")]
    public bool coupOnCut = true;
    public bool coupOnJack = true;
}

public enum CurrencyType
{
    Coin,
    Cash
}