using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class TableBackgroundManager : MonoBehaviour
{
    [System.Serializable]
    public class TableVisualMapping
    {
        public string modeName; // مثل Table_1 یا Table_3 یا Friendly
        public Sprite backgroundSprite; // عکس پس‌زمینه مخصوص این میز
    }

    [Header("=== References ===")]
    [SerializeField] private Image tableBackgroundImage; // کامپوننت تصویر پس‌زمینه بازی

    [Header("=== Table Configurations ===")]
    [SerializeField] private List<TableVisualMapping> availableTableVisuals;
    [SerializeField] private Sprite defaultBackgroundSprite; // بک‌گراند زاپاس در صورت بروز خطا

    void Start()
    {
        if (tableBackgroundImage == null) return;
        MatchPalaceTable.Attach(tableBackgroundImage, GetComponent<HokmGameSession>(),
            MatchmakingManager.IsFriendlyMatch && MatchmakingManager.UsesTeamLobby);

        string targetModeName = string.Empty;

        // حالت اول: بازی به صورت عادی لود شده و اطلاعات مچ‌میکینگ زنده است
        if (MatchmakingManager.CurrentMode != null)
        {
            targetModeName = MatchmakingManager.CurrentMode.modeName;
        }
        // حالت دوم (ریکانکت): کلاینت مستقیم از لاگین آمده، پس نام میز را از حافظه می‌خوانیم
        else if (PlayerPrefs.HasKey(Hokm.HokmMatchConfig.ActiveModePrefKey))
        {
            targetModeName = PlayerPrefs.GetString(Hokm.HokmMatchConfig.ActiveModePrefKey);
            GameLog.Log($"[TableReconnect] Reconnected to an active game. Restoring table: {targetModeName}");
        }

        // پیدا کردن تصویر بر اساس نام مِدی که لود شده است
        if (!string.IsNullOrEmpty(targetModeName))
        {
            Sprite matchedSprite = GetSpriteByModeName(targetModeName);
            if (matchedSprite != null)
            {
                tableBackgroundImage.sprite = matchedSprite;
                return;
            }
        }

        // اگر هیچکدام پیدا نشد، تصویر دیفالت ست شود
        if (defaultBackgroundSprite != null)
        {
            tableBackgroundImage.sprite = defaultBackgroundSprite;
        }
    }

    private Sprite GetSpriteByModeName(string modeName)
    {
        if (availableTableVisuals == null) return null;

        foreach (var mapping in availableTableVisuals)
        {
            if (mapping.modeName == modeName)
            {
                return mapping.backgroundSprite;
            }
        }
        return null;
    }
}