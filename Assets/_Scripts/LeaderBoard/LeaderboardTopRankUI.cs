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
    [SerializeField] private RTLTextMeshPro nicknameText_Outline;
    [SerializeField] private RTLTextMeshPro nicknameText_Gold;
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private RTLTextMeshPro levelText;
    [SerializeField] private Image avatarImage;
    [SerializeField] private AvatarDatabase avatarDatabase;


    // 🟢 رفرنس دکمه پروفایل (جدید)
    [Header("References")]
    [SerializeField] private ProfileButton profileButton;

    public void Setup(Tetra.LeaderboardRow row)
    {
        if (nicknameText != null && nicknameText_Gold != null && nicknameText_Outline != null)
            nicknameText.text = string.IsNullOrEmpty(row.Nickname) ? "کاربر ناشناس" : row.Nickname;
            nicknameText_Outline.text = string.IsNullOrEmpty(row.Nickname) ? "کاربر ناشناس" : row.Nickname;
            nicknameText_Gold.text = string.IsNullOrEmpty(row.Nickname) ? "کاربر ناشناس" : row.Nickname;

        if (scoreText != null)
            scoreText.text = row.Score.ToString("N0");

        // استخراج وضعیت طلایی بودن و اعمال آن
        bool shouldBeGolden = SetAvatarAndLevelFromData(row.AvatarFlexData);


        if (nicknameText_Gold != null && nicknameText_Outline != null)
        {
            nicknameText_Outline.gameObject.SetActive(shouldBeGolden);
            nicknameText_Gold.gameObject.SetActive(shouldBeGolden);
            nicknameText.gameObject.SetActive(!shouldBeGolden);
        }

        // 🟢 تنظیم دکمه پروفایل با اطلاعات ردیف لیدربرد
        if (profileButton != null)
        {
            profileButton.SetLeaderboardRow(row);
        }
    }

    private bool SetAvatarAndLevelFromData(string avatarDataStr)
    {
        // مقادیر پیش‌فرض
        string avatarKey = "Avatar01";
        int level = 1;
        bool isPremium = false; // مقدار پیش‌فرض پرمیوم

        // اینجا دیتای آواتار فقط خوانده (Parse) می‌شود و هیچ‌گونه ذخیره‌سازی یا تغییر دیتایی داخل ساختار آواتار انجام نمی‌شود
        if (!string.IsNullOrEmpty(avatarDataStr) && avatarDataStr != "{}" && avatarDataStr != "null")
        {
            try
            {
                if (avatarDataStr.Trim().StartsWith("{"))
                {
                    FlexData fd = FlexData.Parse(avatarDataStr);

                    string parsedAvatar = fd["Appearance"]["Selected"].asString;
                    if (!string.IsNullOrEmpty(parsedAvatar))
                    {
                        avatarKey = parsedAvatar;
                    }

                    int xp = fd["Stats"]["XP"].asIntDef(0);
                    if (xp > 0)
                    {
                        level = ProgressManager.GetLevelFromTotalXP(xp);
                    }

                    // خواندن وضعیت گلدن پس برای تاپ رنک‌ها
                    if (fd["GoldenPath"] != null)
                    {
                        isPremium = fd["GoldenPath"]["IsPremium"].asInt == 1;
                    }
                }
                else
                {
                    avatarKey = avatarDataStr.Trim();
                }
            }
            catch (Exception e)
            {
                GameLog.LogWarning($"[Leaderboard] Parse error for data '{avatarDataStr}': {e.Message}");
            }
        }

        // اعمال آواتار
        SetAvatar(avatarKey);

        // اعمال لول
        if (levelText != null)
        {
            levelText.text = level.ToString();
        }

        return isPremium; // برگرداندن وضعیت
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
            GameLog.LogWarning($"[LeaderboardTopRankUI] Avatar key '{avatarKey}' not found in database.");
        }
    }
}