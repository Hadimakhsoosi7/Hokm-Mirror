using UnityEngine;
using UnityEngine.UI;
using TMPro;
using RTLTMPro;
using Tetra;
using Tetra.Data;
using System;

public class LeaderboardRowUI : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private TextMeshProUGUI rankText;
    [SerializeField] private RTLTextMeshPro nicknameText;
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI deltaText;
    [SerializeField] private RTLTextMeshPro levelText;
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
        nicknameText.text = string.IsNullOrEmpty(row.Nickname) ? "کاربر ناشناس" : row.Nickname;
        scoreText.text = row.Score.ToString("N0");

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

        bool isSelf = row.AccountId == TetraServer.AccountId;
        if (backgroundImage != null)
        {
            backgroundImage.color = isSelf ? selfColor : normalColor;
        }

        SetAvatarAndLevelFromData(row.AvatarFlexData);

        if (profileButton != null)
        {
            profileButton.SetLeaderboardRow(row);
        }
    }

    private void SetAvatarAndLevelFromData(string avatarDataStr)
    {
        string avatarKey = "Avatar01";
        int level = 1;

        if (!string.IsNullOrEmpty(avatarDataStr) && avatarDataStr != "{}" && avatarDataStr != "null")
        {
            try
            {
                FlexData fd = FlexData.Parse(avatarDataStr);

                // 🟢 اصلاح شد: خواندن آواتار از ساختار جدید و اصولی
                string parsedAvatar = fd["Appearance"]["Selected"].asString;
                if (!string.IsNullOrEmpty(parsedAvatar))
                {
                    avatarKey = parsedAvatar;
                }

                // 🟢 اصلاح شد: خواندن تجربه (XP) از ساختار جدید و اصولی
                int xp = fd["Stats"]["XP"].asIntDef(0);
                if (xp > 0)
                {
                    level = ProgressManager.GetLevelFromTotalXP(xp);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Leaderboard] Parse error: {e.Message}");
            }
        }

        SetAvatar(avatarKey);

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
    }
}