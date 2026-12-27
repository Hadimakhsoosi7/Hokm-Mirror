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
    [SerializeField] private RTLTextMeshPro nicknameText_outline;
    [SerializeField] private RTLTextMeshPro nicknameText_Gold;
    [SerializeField] private Transform NormalNameAssets;
    [SerializeField] private Transform GoldenNameAssets;
    [SerializeField] private Transform GoldenPattern;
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

    private string clanId;

    private void Awake()
    {
        // Clan rows open the clan panel; player rows keep using ProfileButton (clanId is null there).
        ClanPreviewOpener.Hook(profileButton != null ? (Component)profileButton : this, () => clanId);
    }

    private static string FormatRank(int rank, int listedCount)
    {
        if (rank > 0) return rank.ToString();
        // The RPC only returns the top 50. Keep the fallback display-only.
        if (listedCount >= 50) return "+" + listedCount;
        return listedCount > 0 ? (listedCount + 1).ToString() : "آخر";
    }

    public void Setup(LeaderboardRow row, string formattedScore = null, int listedCount = 0)
    {
        clanId = null;
        rankText.text = FormatRank(row.Rank, listedCount);
        nicknameText.text = string.IsNullOrEmpty(row.Nickname) ? "کاربر ناشناس" : row.Nickname;
        nicknameText_outline.text = string.IsNullOrEmpty(row.Nickname) ? "کاربر ناشناس" : row.Nickname;
        nicknameText_Gold.text = string.IsNullOrEmpty(row.Nickname) ? "کاربر ناشناس" : row.Nickname;
        scoreText.text = formattedScore ?? row.Score.ToString("N0");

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

        bool isSelf = !string.IsNullOrEmpty(row.AccountId) && row.AccountId == TetraServer.AccountId;
        if (backgroundImage != null)
        {
            backgroundImage.color = isSelf ? selfColor : normalColor;
        }

        // 🟢 استخراج وضعیت طلایی بودن بازیکن از دیتا
        bool shouldBeGolden;
        if (isSelf && row.AvatarFlexData == null)
        {
            SetAvatar(ProfileManager.CurrentAvatarKey);
            if (levelText != null) levelText.text = ProgressManager.CurrentLevel.ToString();
            shouldBeGolden = TetraServer.ProfileFlexData["GoldenPath"]["IsPremium"].asIntDef(0) == 1;
        }
        else shouldBeGolden = SetAvatarAndLevelFromData(row);

        // 🟢 اعمال وضعیت روی کامپوننت افکت
        if (GoldenNameAssets != null && GoldenPattern != null)
        {
            GoldenPattern.gameObject.SetActive(shouldBeGolden);
            GoldenNameAssets.gameObject.SetActive(shouldBeGolden);
            NormalNameAssets.gameObject.SetActive(!shouldBeGolden);

        }

        if (profileButton != null)
        {
            profileButton.SetLeaderboardRow(row);
        }
    }

    // Clan rows reuse this component (ClanLeaderbordListItem); its unused player fields may be null.
    public void SetupClan(ClanLeaderboardRow row, bool isMyClan, int listedCount = 0)
    {
        string clanName = string.IsNullOrEmpty(row.Name) ? "اتحاد ناشناس" : row.Name;
        if (rankText != null) rankText.text = FormatRank(row.Rank, listedCount);
        if (nicknameText != null) nicknameText.text = clanName;
        if (nicknameText_outline != null) nicknameText_outline.text = clanName;
        if (nicknameText_Gold != null) nicknameText_Gold.text = clanName;
        if (scoreText != null) scoreText.text = row.Score.ToString("N0");

        if (deltaText != null)
        {
            deltaText.text = row.Delta > 0 ? $"▲{row.Delta}" : row.Delta < 0 ? $"▼{Mathf.Abs(row.Delta)}" : "";
            deltaText.color = row.Delta > 0 ? Color.green : row.Delta < 0 ? Color.red : Color.gray;
        }

        if (backgroundImage != null) backgroundImage.color = isMyClan ? selfColor : normalColor;

        if (GoldenPattern != null) GoldenPattern.gameObject.SetActive(false);
        if (GoldenNameAssets != null) GoldenNameAssets.gameObject.SetActive(false);
        if (NormalNameAssets != null) NormalNameAssets.gameObject.SetActive(true);

        if (profileButton != null) profileButton.Clear();
        clanId = row.ClanId;
    }

    private bool SetAvatarAndLevelFromData(LeaderboardRow row)
    {
        string avatarDataStr = row.AvatarFlexData;
        string avatarKey = "Avatar01";
        int? level = ProfileManager.GetRemoteLevel(null);
        bool isPremium = false; // 🟢 مقدار پیش‌فرض

        if (!string.IsNullOrEmpty(avatarDataStr) && avatarDataStr != "{}" && avatarDataStr != "null")
        {
            try
            {
                FlexData fd = FlexData.Parse(avatarDataStr);

                string parsedAvatar = fd["Appearance"]["Selected"].asString;
                if (!string.IsNullOrEmpty(parsedAvatar))
                {
                    avatarKey = parsedAvatar;
                }

                level = ProfileManager.GetRemoteLevel(fd);

                // 🟢 استخراج وضعیت گلدن پس
                if (fd["GoldenPath"] != null)
                {
                    isPremium = fd["GoldenPath"]["IsPremium"].asInt == 1;
                }
            }
            catch (Exception e)
            {
                GameLog.LogWarning($"[Leaderboard] Parse error: {e.Message}");
            }
        }

        SetAvatar(avatarKey);

        if (ProgressManager.UsesAccountProgression && row.AccountXp is int accountXp)
            level = ProgressManager.GetLevelFromTotalXP(accountXp);

        if (levelText != null)
        {
            levelText.text = level?.ToString() ?? "—";
        }

        return isPremium; // 🟢 برگرداندن نتیجه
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
