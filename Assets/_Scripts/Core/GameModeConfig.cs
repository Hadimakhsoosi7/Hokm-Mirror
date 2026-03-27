using System;
using UnityEngine;

[Serializable]
public class GameModeConfig
{
    public string modeName = "Classic";
    public int entryCost = 100;
    public int rewardAmount = 180;
    public CurrencyType entryType = CurrencyType.Coin;
    public CurrencyType rewardType = CurrencyType.Coin;
    public int handsPerRound = 3;
}

public enum CurrencyType
{
    Coin,
    Cash
}
