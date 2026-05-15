using UnityEngine;
using UnityEngine.UI;
using TMPro;
using RTLTMPro;
using Newtonsoft.Json.Linq;
using System;

public class LeaderboardTopRankUI : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private RTLTextMeshPro nicknameText;
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private Image avatarImage;
    [SerializeField] private AvatarDatabase avatarDatabase; // مرجع دیتابیس آواتارها

    public void Setup(Tetra.LeaderboardRow row)
    {
        // تنظیم نام
        if (nicknameText != null)
            nicknameText.text = string.IsNullOrEmpty(row.Nickname) ? "کاربر ناشناس" : row.Nickname;

        // تنظیم امتیاز (تروفی)
        if (scoreText != null)
            scoreText.text = row.Score.ToString("N0");

        // تنظیم آواتار
        SetAvatarFromFlexData(row.AvatarFlexData);
    }

    private void SetAvatarFromFlexData(string avatarDataStr)
    {
        if (string.IsNullOrEmpty(avatarDataStr) || avatarDataStr == "{}" || avatarImage == null || avatarDatabase == null)
            return;

        try
        {
            string avatarKey = "";
            if (!avatarDataStr.StartsWith("{"))
            {
                avatarKey = avatarDataStr;
            }
            else
            {
                var jObj = JObject.Parse(avatarDataStr);
                avatarKey = jObj["Selected"]?.ToString() ?? "";
            }

            if (!string.IsNullOrEmpty(avatarKey))
            {
                Sprite s = avatarDatabase.GetSprite(avatarKey);
                if (s != null) avatarImage.sprite = s;
            }
        }
        catch { /* Ignore errors */ }
    }
}