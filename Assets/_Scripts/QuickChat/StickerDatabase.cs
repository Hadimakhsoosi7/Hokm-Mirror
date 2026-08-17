using UnityEngine;
using System;

[CreateAssetMenu(fileName = "StickerDatabase", menuName = "Hokm/Sticker Database")]
public class StickerDatabase : ScriptableObject
{
    [Serializable]
    public class StickerItem
    {
        public int id;
        public Texture2D texture;
    }

    [Serializable]
    public class StickerPack
    {
        public string packId;
        public string packName;      
        public bool isPremium;     
        public int costCoins;   
        public int costCash;   
        public StickerItem[] stickers;
    }

    public StickerPack[] packs;

    public Texture2D GetStickerTexture(int stickerId)
    {
        foreach (var pack in packs)
        {
            foreach (var sticker in pack.stickers)
            {
                if (sticker.id == stickerId)
                    return sticker.texture;
            }
        }

        Debug.LogWarning($"[StickerDatabase] Sticker with ID {stickerId} not found!");
        return null;
    }
}