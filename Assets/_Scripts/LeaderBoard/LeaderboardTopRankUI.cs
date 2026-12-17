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

    // Clan mode hides the avatar frame and centers the cup bar under the name.
    private RectTransform avatarFrame, cupBar;
    private Vector2 cupBarMin, cupBarMax;
    private string clanId;

    private bool initialized;

    private void Awake() { Init(); }

    // Lazy: Setup can run before Awake when the holder is still inactive.
    private void Init()
    {
        if (initialized) return;
        initialized = true;
        avatarFrame = avatarImage != null ? DirectChild(avatarImage.transform) : null;
        cupBar = scoreText != null ? DirectChild(scoreText.transform) : null;
        if (cupBar != null) { cupBarMin = cupBar.anchorMin; cupBarMax = cupBar.anchorMax; }
        if (profileButton != null) ClanPreviewOpener.Hook(profileButton, () => clanId);
    }

    // The ancestor of t that is a direct child of this holder.
    private RectTransform DirectChild(Transform t)
    {
        while (t != null && t.parent != transform) t = t.parent;
        return t as RectTransform;
    }

    private void SetClanLayout(bool clan)
    {
        Init();
        if (avatarFrame != null) avatarFrame.gameObject.SetActive(!clan);
        if (cupBar == null) return;
        cupBar.anchorMin = cupBarMin;
        cupBar.anchorMax = cupBarMax;
        var nameRect = nicknameText != null ? DirectChild(nicknameText.transform) : null;
        if (!clan || nameRect == null) return;
        float shift = (nameRect.anchorMin.x + nameRect.anchorMax.x - cupBarMin.x - cupBarMax.x) * 0.5f;
        cupBar.anchorMin = new Vector2(cupBarMin.x + shift, cupBarMin.y);
        cupBar.anchorMax = new Vector2(cupBarMax.x + shift, cupBarMax.y);
    }

    public void Setup(Tetra.LeaderboardRow row, string formattedScore = null)
    {
        clanId = null;
        SetClanLayout(false);
        if (nicknameText != null && nicknameText_Gold != null && nicknameText_Outline != null)
            nicknameText.text = string.IsNullOrEmpty(row.Nickname) ? "کاربر ناشناس" : row.Nickname;
            nicknameText_Outline.text = string.IsNullOrEmpty(row.Nickname) ? "کاربر ناشناس" : row.Nickname;
            nicknameText_Gold.text = string.IsNullOrEmpty(row.Nickname) ? "کاربر ناشناس" : row.Nickname;

        if (scoreText != null)
            scoreText.text = formattedScore ?? row.Score.ToString("N0");

        // استخراج وضعیت طلایی بودن و اعمال آن
        bool shouldBeGolden = SetAvatarAndLevelFromData(row);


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

    public void SetupClan(ClanLeaderboardRow row)
    {
        string clanName = string.IsNullOrEmpty(row.Name) ? "اتحاد ناشناس" : row.Name;
        if (nicknameText != null) { nicknameText.text = clanName; nicknameText.gameObject.SetActive(true); }
        if (nicknameText_Outline != null) { nicknameText_Outline.text = clanName; nicknameText_Outline.gameObject.SetActive(false); }
        if (nicknameText_Gold != null) { nicknameText_Gold.text = clanName; nicknameText_Gold.gameObject.SetActive(false); }
        if (scoreText != null) scoreText.text = row.Score.ToString("N0");

        SetClanLayout(true);

        if (profileButton != null) profileButton.Clear();
        clanId = row.ClanId;
    }

    private bool SetAvatarAndLevelFromData(Tetra.LeaderboardRow row)
    {
        string avatarDataStr = row.AvatarFlexData;
        // مقادیر پیش‌فرض
        string avatarKey = "Avatar01";
        int? level = ProfileManager.GetRemoteLevel(null);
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

                    level = ProfileManager.GetRemoteLevel(fd);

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

        if (ProgressManager.UsesAccountProgression && row.AccountXp is int accountXp)
            level = ProgressManager.GetLevelFromTotalXP(accountXp);

        // اعمال لول
        if (levelText != null)
        {
            levelText.text = level?.ToString() ?? "—";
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
