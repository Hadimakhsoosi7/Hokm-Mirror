using UnityEngine;
using System;

[CreateAssetMenu(fileName = "StickerDatabase", menuName = "Hokm/Sticker Database")]
public class StickerDatabase : ScriptableObject
{
    // ==========================================
    // بخش استیکرهای متحرک (ساختار قبلی بدون تغییر)
    // ==========================================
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

    [Header("Animated Stickers")]
    public StickerPack[] packs;


    // ==========================================
    // بخش استیکرهای ثابت (ساختار جدید)
    // ==========================================
    [Header("Static Stickers Settings")]
    [Tooltip("عکس اصلی شامل تمام استیکرهای ثابت (مثلا montage.jpg) را اینجا قرار دهید")]
    public Texture2D staticStickersAtlas;

    [Tooltip("تعداد ستون‌های عکس")]
    public int atlasColumns = 4;

    [Tooltip("تعداد سطرهای عکس")]
    public int atlasRows = 12;

    [Serializable]
    public class StaticStickerItem
    {
        public int id;
        [Tooltip("شماره استیکر در عکس (از 0 تا 47) - از بالا چپ به راست شمرده می‌شود")]
        public int atlasIndex;
    }

    [Serializable]
    public class StaticStickerPack
    {
        public string packId;
        public string packName;
        public bool isPremium;
        public int costCoins;
        public int costCash;
        public StaticStickerItem[] stickers; // برای هر پک 12 تا استیکر اینجا اضافه کن
    }

    [Header("Static Stickers")]
    public StaticStickerPack[] staticPacks;

    // ==========================================
    // متدها
    // ==========================================

    // متد قبلی برای گرفتن تکسچر متحرک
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
        return null;
    }

    // بررسی اینکه آیا استیکر ثابت است یا متحرک؟
    public bool IsStaticSticker(int stickerId)
    {
        foreach (var pack in staticPacks)
        {
            foreach (var sticker in pack.stickers)
            {
                if (sticker.id == stickerId) return true;
            }
        }
        return false;
    }

    // متد جدید برای گرفتن مختصات برش استیکر ثابت روی عکس اصلی
    public bool TryGetStaticStickerUV(int stickerId, out Rect uvRect)
    {
        uvRect = new Rect(0, 0, 1, 1);

        if (staticStickersAtlas == null) return false;

        foreach (var pack in staticPacks)
        {
            foreach (var sticker in pack.stickers)
            {
                if (sticker.id == stickerId)
                {
                    // محاسبه عرض و ارتفاع هر خانه
                    float width = 1f / atlasColumns;
                    float height = 1f / atlasRows;

                    // پیدا کردن موقعیت X و Y بر اساس ایندکس (0 تا 47)
                    int x = sticker.atlasIndex % atlasColumns;
                    int y = sticker.atlasIndex / atlasColumns;

                    // در یونیتی محور Y برای UV از پایین به بالا است، پس ردیف را معکوس می‌کنیم
                    int invertedY = (atlasRows - 1) - y;

                    // خروجی نهایی مختصات
                    uvRect = new Rect(x * width, invertedY * height, width, height);
                    return true;
                }
            }
        }

        GameLog.LogWarning($"[StickerDatabase] Static Sticker with ID {stickerId} not found!");
        return false;
    }
}