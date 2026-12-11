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
    public int winTrophyMin = -1;
    public int winTrophyMax = -1;
    internal bool hasSettlementRewards;
    public int loseTrophyPenalty = 10;

    [Header("Bot Difficulty Distribution (Max 3)")]
    [Range(0, 3)] public int easyBotCount = 0;
    [Range(0, 3)] public int mediumBotCount = 0;
    [Range(0, 3)] public int hardBotCount = 0;

    [Header("Search Bots (read from TablesData)")]
    [Tooltip("Deals the Hard bots try per decision. 0 keeps the old bots. Weak phones use half.")]
    public int botSearchWorlds = 0;

    [Header("Coup Rules (read from TablesData)")]
    public bool coupOnCut = true;
    public bool coupOnJack = true;

    [Header("Upside Rules (read from TablesData)")]
    public bool upsideRevolution = true;
    public bool upsideBlindHakem = true;
    public bool upsideFlame = true;

    [Header("Treasure Rules (read from TablesData)")]
    public bool treasureStars = true;
    public bool treasureBomb = true;
    public bool treasureGolden = true;

    [Header("Thunder Rules (read from TablesData)")]
    public bool thunderTenCard = true;
    public bool thunderSpeedRumble = true;

    [Header("Liars Rules (read from TablesData)")]
    public bool liarsDevilCard = false;
    public int liarsJokerCount = 2;
    public int liarsHandSize = 5;
    public int liarsChamberCount = 6;
    public int liarsTurnSeconds = 20;
}

public enum CurrencyType
{
    Coin,
    Cash
}
