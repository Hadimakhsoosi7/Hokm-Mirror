using UnityEngine;
using System.Collections.Generic;
using Hokm;

[CreateAssetMenu(fileName = "CardSpriteData", menuName = "Hokm/Card Sprite Data")]
public class CardSpriteData : ScriptableObject
{
    [SerializeField] private string basePath = "CardsSprites";
    [SerializeField] private string currentSkin = "Skin_01";

    public Sprite clubsTrumpSprite;
    public Sprite diamondsTrumpSprite;
    public Sprite heartsTrumpSprite;
    public Sprite spadesTrumpSprite;
    
    private Dictionary<int, Sprite> _map;
    private Sprite _back;
    private string _loadedSkin;

    public Sprite Back
    {
        get
        {
            if (_back == null || _loadedSkin != currentSkin)
                BuildMap();
            return _back;
        }
    }

    public Sprite Get(Card card)
    {
        if (_map == null || _loadedSkin != currentSkin)
            BuildMap();
        return _map.TryGetValue(card.Id, out var s) ? s : null;
    }

    public void SetSkin(string skinName)
    {
        currentSkin = skinName;
        _map = null;
        _back = null;
        _loadedSkin = null;
    }

    private void BuildMap()
    {
        _map = new Dictionary<int, Sprite>();
        string folder = $"{basePath}/{currentSkin}";

        foreach (Suit suit in System.Enum.GetValues(typeof(Suit)))
        {
            foreach (Rank rank in System.Enum.GetValues(typeof(Rank)))
            {
                string suitName = suit switch
                {
                    Suit.Spades => "Spades",
                    Suit.Hearts => "Hearts",
                    Suit.Diamonds => "Diamonds",
                    Suit.Clubs => "Clubs",
                    _ => ""
                };

                string rankName = rank switch
                {
                    Rank.Ace => "A",
                    Rank.King => "K",
                    Rank.Queen => "Q",
                    Rank.Jack => "J",
                    _ => ((int)rank).ToString()
                };

                string path = $"{folder}/{suitName}_{rankName}";
                Sprite sp = Resources.Load<Sprite>(path);

                if (sp != null)
                {
                    var card = new Card(suit, rank);
                    _map[card.Id] = sp;
                }
            }
        }

        _back = Resources.Load<Sprite>($"{folder}/Back");
        _loadedSkin = currentSkin;

        GameLog.Log($"[CardSpriteData] Loaded skin: {currentSkin} ({_map.Count} cards)");
    }
}
