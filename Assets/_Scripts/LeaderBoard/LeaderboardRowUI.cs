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
        nicknameText.text = string.IsNullOrEmpty(row.Nickname) ? "Unknown" : row.Nickname;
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
            deltaText.text = "—";
            deltaText.color = Color.gray;
        }

        // ======================== هایلایت ردیف خود بازیکن ========================
        bool isSelf = row.AccountId == TetraServer.AccountId;
        if (backgroundImage != null)
        {
            backgroundImage.color = isSelf ? selfColor : normalColor;
        }

        // ======================== لود آواتار ========================
        SetAvatarFromFlexData(row.AvatarFlexData);

        // ======================== ProfileButton ========================
        if (profileButton != null)
        {
            profileButton.SetLeaderboardRow(row);
            Debug.Log($"[LeaderboardRowUI] ✅ ProfileButton set for '{row.Nickname}'");
        }
        else
        {
            Debug.LogWarning("[LeaderboardRowUI] ⚠️ profileButton is NULL! Drag it in Inspector.");
        }
    }

    // ======================== Avatar ========================

    private void SetAvatarFromFlexData(string avatarJson)
    {
        if (string.IsNullOrEmpty(avatarJson)) return;

        try
        {
            // تبدیل استرینگ خام به JObject
            var jObj = JObject.Parse(avatarJson);
            if (jObj == null) return;

            foreach (var prop in jObj.Properties())
            {
                if (prop.Value.Type == JTokenType.Boolean && (bool)prop.Value)
                {
                    SetAvatar(prop.Name);
                    return;
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[LeaderboardRowUI] Avatar parse error: {e.Message}");
        }
    }

    private void SetAvatar(string avatarKey)
    {
        if (avatarImage == null || avatarDatabase == null) return;
        if (string.IsNullOrEmpty(avatarKey)) return;

        Sprite sprite = avatarDatabase.GetSprite(avatarKey);
        if (sprite != null)
            avatarImage.sprite = sprite;
    }
}
