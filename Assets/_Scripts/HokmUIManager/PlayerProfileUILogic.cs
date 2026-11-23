using UnityEngine;
using UnityEngine.UI;
using Tetra.Data;

public class PlayerProfileUILogic
{
    private HokmUIManager ui;
    private HokmGameSession session;

    public PlayerProfileUILogic(HokmUIManager ui, HokmGameSession session)
    {
        this.ui = ui;
        this.session = session;
    }

    public void Initialize()
    {
        if (ui.playerAvatarImages != null)
        {
            for (int i = 0; i < ui.playerAvatarImages.Length; i++)
            {
                if (ui.playerAvatarImages[i] != null)
                {
                    Button btn = ui.playerAvatarImages[i].GetComponent<Button>() ?? ui.playerAvatarImages[i].gameObject.AddComponent<Button>();
                    int seatIndex = i;
                    btn.onClick.AddListener(() => OnAvatarClicked(seatIndex));
                }
            }
        }

        if (ui.playerProfileButtons != null)
        {
            for (int i = 0; i < ui.playerProfileButtons.Length; i++)
            {
                if (ui.playerProfileButtons[i] != null)
                {
                    int seatIndex = i;
                    ui.playerProfileButtons[i].onClick.AddListener(() => OnAvatarClicked(seatIndex));
                }
            }
        }
    }

    public void Dispose() { }

    // === متد محاسبه و نمایش لول تمام بازیکن‌ها در بازی ===
    public void UpdateAllPlayersLevels()
    {
        if (session.Members == null || ui.playerLevelTexts == null) return;

        for (int i = 0; i < 4; i++)
        {
            int seatIndex = i;
            int playerIndex = ui.ToPlayerIndex(seatIndex);

            // بررسی اینکه ایندکس معتبر باشد و تکست مربوط به این صندلی در ادیتور ست شده باشد
            if (playerIndex >= 0 && playerIndex < session.Members.Count &&
                seatIndex < ui.playerLevelTexts.Length && ui.playerLevelTexts[seatIndex] != null)
            {
                var member = session.Members[playerIndex];
                if (member == null) continue;

                int level = 1;

                // خواندن اطلاعات آواتار (FlexData) و تبدیل XP به لول
                if (member.Avatar != null)
                {
                    try
                    {
                        int xp = member.Avatar["Stats"][ProgressManager.XpField].asIntDef(0);
                        if (xp > 0 || ProgressManager.UsesAccountProgression) level = ProgressManager.GetLevelFromTotalXP(xp);
                    }
                    catch (System.Exception e) { GameLog.LogWarning("[PlayerProfile] avatar XP read failed: " + e.Message); }
                }

                // ست کردن عدد لول در UI
                ui.playerLevelTexts[seatIndex].text = level.ToString();
            }
        }
    }
    // ================================================================

    private void OnAvatarClicked(int seatIndex)
    {
        if (session.Members == null) return;
        int playerIndex = ui.ToPlayerIndex(seatIndex);

        if (playerIndex >= 0 && playerIndex < session.Members.Count)
        {
            var member = session.Members[playerIndex];

            // جلوگیری از کلیک روی پروفایل خودمان (یا در صورت نیاز می‌تونی این شرط رو برداری تا پروفایل خودش رو هم ببینه)
            if (member == null || playerIndex == session.MyPlayerIndex) return;

            if (ProfilePanelUI.Instance != null)
            {
                string accountId = member.AccountId;

                // 🟢 فراخوانی مستقیم سیستم شبکه‌ای جدید برای دریافت و نمایش پروفایل کامل
                ProfilePanelUI.Instance.OpenProfileFromNetwork(accountId);
            }
        }
    }
}