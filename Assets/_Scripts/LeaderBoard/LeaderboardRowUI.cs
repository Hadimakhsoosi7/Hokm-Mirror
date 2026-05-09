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

        SetAvatarFromFlexData(row.AvatarFlexData);

        if (profileButton != null)
        {
            profileButton.SetLeaderboardRow(row);
        }
        else
        {
            Debug.LogWarning("[LeaderboardRowUI] ⚠️ profileButton is NULL! Drag it in Inspector.");
        }
    }


    private void SetAvatarFromFlexData(string avatarDataStr)
    {
        if (string.IsNullOrEmpty(avatarDataStr) || avatarDataStr == "{}" || avatarDataStr == "null")
            return;

        try
        {
            if (!avatarDataStr.StartsWith("{"))
            {
                SetAvatar(avatarDataStr);
                return;
            }

            var jObj = JObject.Parse(avatarDataStr);
            if (jObj == null) return;

            if (jObj["Selected"] != null)
            {
                string keyFromSelected = jObj["Selected"].ToString();
                if (!string.IsNullOrEmpty(keyFromSelected))
                {
                    SetAvatar(keyFromSelected);
                    return;
                }
            }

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
            Debug.LogWarning($"[LeaderboardRowUI] Avatar parse error for data '{avatarDataStr}': {e.Message}");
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