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

    // === متد جدید برای محاسبه و نمایش لول تمام بازیکن‌ها در بازی ===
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
                        int xp = member.Avatar["Stats"]["XP"].asIntDef(0);
                        if (xp > 0) level = ProgressManager.GetLevelFromTotalXP(xp);
                    }
                    catch { }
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
            if (member == null || playerIndex == session.MyPlayerIndex) return;

            if (ProfilePanelUI.Instance != null)
            {
                string accountId = member.AccountId;
                string uniqueId = "";
                string nickname = member.Nickname ?? "Unknown";
                FlexData avatarData = member.Avatar;
                int level = 1, trophy = 0;

                if (avatarData != null)
                {
                    try
                    {
                        int xp = avatarData["Stats"]["XP"].asIntDef(0);
                        if (xp > 0) level = ProgressManager.GetLevelFromTotalXP(xp);
                        trophy = avatarData["Stats"]["Trophy"].asIntDef(0);
                    }
                    catch { }
                }

                var friendState = ProfilePanelUI.GetFriendState(accountId);
                ProfilePanelUI.Instance.ShowLeaderboardProfile(accountId, uniqueId, nickname, avatarData, friendState, level, trophy);
            }
        }
    }
}