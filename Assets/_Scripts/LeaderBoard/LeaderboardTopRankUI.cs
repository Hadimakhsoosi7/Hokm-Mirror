using UnityEngine;
using UnityEngine.UI;
using TMPro;
using RTLTMPro;
using Tetra;
using Tetra.Data;
using System;

public class LeaderboardTopRankUI : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private RTLTextMeshPro nicknameText;
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private RTLTextMeshPro levelText;
    [SerializeField] private Image avatarImage;
    [SerializeField] private AvatarDatabase avatarDatabase;

    public void Setup(Tetra.LeaderboardRow row)
    {
        if (nicknameText != null)
            nicknameText.text = string.IsNullOrEmpty(row.Nickname) ? "کاربر ناشناس" : row.Nickname;

        if (scoreText != null)
            scoreText.text = row.Score.ToString("N0");

        SetAvatarAndLevelFromData(row.AvatarFlexData);
    }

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
        if (avatarDatabase == null)
        {
            Debug.LogError("🛑 [LeaderboardTopRankUI] 'avatarDatabase' is NOT assigned in the Inspector!");
            return;
        }

        if (avatarImage == null || string.IsNullOrEmpty(avatarKey)) return;

        Sprite sprite = avatarDatabase.GetSprite(avatarKey);
        if (sprite != null)
        {
            avatarImage.sprite = sprite;
        }
        else
        {
            Debug.LogWarning($"[LeaderboardTopRankUI] Avatar key '{avatarKey}' not found in database.");
        }
    }
}