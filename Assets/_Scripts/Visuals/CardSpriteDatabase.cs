using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "CardSpriteDatabase", menuName = "Hokm/Card Sprite Database")]
public class CardSpriteDatabase : ScriptableObject
{
    [Header("Card Back")]
    public Sprite cardBack;

    [Header("Cards — Fill each slot")]
    public CardEntry[] cards = new CardEntry[52];

    private Dictionary<string, Sprite> spriteMap;

    public void Init()
    {
        spriteMap = new Dictionary<string, Sprite>();
        foreach (var entry in cards)
        {
            if (entry.sprite != null && !spriteMap.ContainsKey(entry.name))
                spriteMap.Add(entry.name, entry.sprite);
        }
    }

    public Sprite GetSprite(string suit, string rank)
    {
        if (spriteMap == null) Init();
        string key = $"{suit}_{rank}";
        if (spriteMap.TryGetValue(key, out Sprite s)) return s;
        Debug.LogWarning($"Sprite not found: {key}");
        return cardBack;
    }

    public Sprite GetSprite(string cardName)
    {
        if (spriteMap == null) Init();
        if (spriteMap.TryGetValue(cardName, out Sprite s)) return s;
        Debug.LogWarning($"Sprite not found: {cardName}");
        return cardBack;
    }

    private void OnEnable()
    {
        if (cards == null || cards.Length != 52)
            GenerateEntries();
    }

    [ContextMenu("Generate 52 Card Entries")]
    public void GenerateEntries()
    {
        string[] suits = { "Spade", "Heart", "Diamond", "Club" };
        string[] ranks = { "Ace", "2", "3", "4", "5", "6", "7", "8", "9", "10", "Jack", "Queen", "King" };

        cards = new CardEntry[52];
        int index = 0;
        foreach (var suit in suits)
        {
            foreach (var rank in ranks)
            {
                cards[index] = new CardEntry
                {
                    name = $"{suit}_{rank}",
                    sprite = null
                };
                index++;
            }
        }
    }
}

[System.Serializable]
public class CardEntry
{
    [HideInInspector] public string name;
    public Sprite sprite;
}
