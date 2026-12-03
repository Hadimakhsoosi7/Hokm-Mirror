using UnityEngine;

public sealed class PalaceCardArt : ScriptableObject
{
    [SerializeField] private Sprite common;
    [SerializeField] private Sprite rare;
    [SerializeField] private Sprite epic;
    [SerializeField] private Sprite legendary;
    [SerializeField] private Sprite resources;

    public Sprite Resources => resources;

    public Sprite ForRarity(string rarity) => rarity switch
    {
        "Rare" => rare,
        "Epic" => epic,
        "Legendary" => legendary,
        _ => common
    };
}
