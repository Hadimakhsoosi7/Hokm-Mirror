using UnityEngine;
using UnityEngine.UI;
using TMPro;
using RTLTMPro;
using Tetra;
using Tetra.Data;
using Newtonsoft.Json.Linq;
using System;

public class LeaderboardRowUI : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private TextMeshProUGUI rankText;
    [SerializeField] private RTLTextMeshPro nicknameText;
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI deltaText;
    [SerializeField] private RTLTextMeshPro levelText; // <--- متغیر جدید برای لول
    [SerializeField] private Image avatarImage;
    [SerializeField] private Image backgroundImage;

    [Header("Colors")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color selfColor = new Color(1f, 0.9f, 0.5f, 0.3f);

    [Header("References")]
    [SerializeField] private ProfileButton profileButton;
    [SerializeField] private AvatarDatabase avatarDatabase;

    public void Setup(LeaderboardRow row)
    {
        rankText.text = row.Rank.ToString();

        // تنظیم اسم با پشتیبانی از RTL
        nicknameText.text = string.IsNullOrEmpty(row.Nickname) ? "کاربر ناشناس" : row.Nickname;

        scoreText.text = row.Score.ToString("N0");

        // ======================== Delta ========================
        if (row.Delta > 0)
        {
            deltaText.text = $"▲{row.Delta}";
            deltaText.color = Color.green;
        }
        else if (row.Delta < 0)
        {
            deltaText.text = $"▼{Mathf.Abs(row.Delta)}";
            deltaText.color = Color.red;
        }
        else
        {
            deltaText.text = "";
            deltaText.color = Color.gray;
        }

        // ======================== هایلایت ردیف خود بازیکن ========================
        bool isSelf = row.AccountId == TetraServer.AccountId;
        if (backgroundImage != null)
        {
            backgroundImage.color = isSelf ? selfColor : normalColor;
        }

        // ======================== لود آواتار و لول با سیستم جدید ========================
        SetAvatarAndLevelFromData(row.AvatarFlexData);

        // ======================== ProfileButton ========================
        if (profileButton != null)
        {
            profileButton.SetLeaderboardRow(row);
        }
        else
        {
            Debug.LogWarning("[LeaderboardRowUI] ⚠️ profileButton is NULL! Drag it in Inspector.");
        }
    }

    // ======================== سیستم هوشمند Avatar و Level ========================

    private void SetAvatarAndLevelFromData(string avatarDataStr)
    {
        // مقادیر پیش‌فرض
        string avatarKey = "Avatar01";
        int level = 1;

        if (!string.IsNullOrEmpty(avatarDataStr) && avatarDataStr != "{}" && avatarDataStr != "null")
        {
            try
            {
                // بررسی می‌کنیم که آیا دیتا جیسون است یا فقط یک متن ساده
                if (avatarDataStr.Trim().StartsWith("{"))
                {
                    // 🟢 فرمت جدید ما (دارای جیسون)
                    FlexData fd = FlexData.Parse(avatarDataStr);

                    // ۱. خواندن آواتار از گروه Appearance
                    string parsedAvatar = fd["Appearance"]["Selected"].asString;
                    if (!string.IsNullOrEmpty(parsedAvatar))
                    {
                        avatarKey = parsedAvatar;
                    }

                    // ۲. خواندن XP از گروه Stats و تبدیل به لول
                    int xp = fd["Stats"]["XP"].asIntDef(0);
                    if (xp > 0)
                    {
                        level = ProgressManager.GetLevelFromTotalXP(xp);
                    }
                }
                else
                {
                    // 🟠 فرمت قدیمی/ساده (سرور فقط اسم آواتار را فرستاده است)
                    avatarKey = avatarDataStr.Trim();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Leaderboard] Parse error for data '{avatarDataStr}': {e.Message}");
            }
        }

        // اعمال آواتار
        SetAvatar(avatarKey);

        // اعمال لول
        if (levelText != null)
        {
            levelText.text = level.ToString();
        }
    }

    private void SetAvatar(string avatarKey)
    {
        if (avatarImage == null || avatarDatabase == null || string.IsNullOrEmpty(avatarKey))
            return;

        Sprite sprite = avatarDatabase.GetSprite(avatarKey);
        if (sprite != null)
        {
            avatarImage.sprite = sprite;
        }
        else
        {
            Debug.LogWarning($"[LeaderboardRowUI] Avatar key '{avatarKey}' not found in database.");
        }
    }
}