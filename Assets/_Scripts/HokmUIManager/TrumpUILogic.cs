using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Hokm;

public class TrumpUILogic
{
    private HokmUIManager ui;
    private HokmGameSession session;

    private int currentReDealCostCoin = 0;
    private int currentReDealCostCash = 0;

    public TrumpUILogic(HokmUIManager uiManager, HokmGameSession gameSession)
    {
        this.ui = uiManager;
        this.session = gameSession;
    }

    public void Initialize()
    {
        if (ui.btnClubs != null) ui.btnClubs.onClick.AddListener(() => session.RequestChooseTrump((int)Suit.Clubs));
        if (ui.btnDiamonds != null) ui.btnDiamonds.onClick.AddListener(() => session.RequestChooseTrump((int)Suit.Diamonds));
        if (ui.btnHearts != null) ui.btnHearts.onClick.AddListener(() => session.RequestChooseTrump((int)Suit.Hearts));
        if (ui.btnSpades != null) ui.btnSpades.onClick.AddListener(() => session.RequestChooseTrump((int)Suit.Spades));

        if (ui.btnReDeal != null)
        {
            ui.btnReDeal.onClick.AddListener(() =>
            {
                if (currentReDealCostCoin > 0 && !CurrencyManager.HasEnoughCoin(currentReDealCostCoin))
                {
                    ui.ShowWarningToast("موجودی سکه شما کافی نمی باشد!");
                    return;
                }

                if (currentReDealCostCash > 0 && !CurrencyManager.HasEnoughCash(currentReDealCostCash))
                {
                    ui.ShowWarningToast("موجودی اسکناس شما کافی نمی باشد!");
                    return;
                }

                ui.btnReDeal.interactable = false;
                session.RequestReDeal();
            });
        }

        session.OnHakemMustChooseTrump += HandleHakemMustChooseTrump;
        session.OnTrumpChosen += HandleTrumpChosen;
        session.OnTrumpCoup += HandleTrumpCoup;
        session.OnPhaseChanged += HandlePhaseChanged;
        session.OnReDealRequestFailed += HandleReDealRequestFailed;

        // 🟢 با اطمینان کامل به رویداد تایمر متصل می‌شویم
        if (TurnTimerManager.I != null)
        {
            TurnTimerManager.I.OnTimerTick += HandleTimerTick;
        }

        HandlePhaseChanged(session.CurrentPhase);
    }

    public void Dispose()
    {
        if (ui.btnClubs != null) ui.btnClubs.onClick.RemoveAllListeners();
        if (ui.btnDiamonds != null) ui.btnDiamonds.onClick.RemoveAllListeners();
        if (ui.btnHearts != null) ui.btnHearts.onClick.RemoveAllListeners();
        if (ui.btnSpades != null) ui.btnSpades.onClick.RemoveAllListeners();

        if (ui.btnReDeal != null) ui.btnReDeal.onClick.RemoveAllListeners();

        session.OnHakemMustChooseTrump -= HandleHakemMustChooseTrump;
        session.OnTrumpChosen -= HandleTrumpChosen;
        session.OnTrumpCoup -= HandleTrumpCoup;
        session.OnPhaseChanged -= HandlePhaseChanged;
        session.OnReDealRequestFailed -= HandleReDealRequestFailed;

        if (TurnTimerManager.I != null)
        {
            TurnTimerManager.I.OnTimerTick -= HandleTimerTick;
        }
    }

    // 🟢 هندل کردن ایمنِ تایمر (جلوگیری از خطای تقسیم بر صفر و کرش UI)
    private void HandleTimerTick(float remaining, float total)
    {
        try
        {
            if (ui == null || ui.trumpSelectionPanel == null || !ui.trumpSelectionPanel.activeInHierarchy) return;

            if (TurnTimerManager.I != null && TurnTimerManager.I.ActiveTimerType == TimerType.ChoosingTrump)
            {
                float ratio = (total > 0f) ? (remaining / total) : 0f; // جلوگیری از خروجی NaN

                if (ui.trumpTimerFillImage != null) ui.trumpTimerFillImage.fillAmount = ratio;
                if (ui.trumpTimerText != null) ui.trumpTimerText.text = Mathf.CeilToInt(remaining).ToString();
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[TrumpUILogic] Error in Timer Tick: {ex.Message}");
        }
    }

    private void HandleReDealRequestFailed(string message)
    {
        if (ui.btnReDeal != null && session.CurrentPhase == GamePhase.ChoosingTrump)
        {
            ui.btnReDeal.interactable = session.RedealCount < 3;
        }

        if (!string.IsNullOrEmpty(message))
        {
            ui.ShowWarningToast(message);
        }
    }

    private void HandlePhaseChanged(GamePhase phase)
    {
        if (phase != GamePhase.ChoosingTrump)
        {
            if (ui.trumpSelectionPanel != null) ui.trumpSelectionPanel.SetActive(false);
            if (ui.waitingForHakemPanel != null) ui.waitingForHakemPanel.SetActive(false);

            if (ui.trumpTimerFillImage != null) ui.trumpTimerFillImage.fillAmount = 0;
            if (ui.trumpTimerText != null) ui.trumpTimerText.text = "0";
        }
    }

    private void HandleHakemMustChooseTrump(int hakemIdx, List<Card> firstFive)
    {
        try
        {
            for (int playerIdx = 0; playerIdx < 4; playerIdx++)
            {
                int seat = ui.ToSeatIndex(playerIdx);
                string name = ui.GetPlayerNickname(playerIdx);

                if (ui.playerNameTexts != null && ui.playerName_GoldTexts != null && seat < ui.playerNameTexts.Length && ui.playerNameTexts[seat] != null && ui.playerName_GoldTexts[seat] != null)
                    ui.playerNameTexts[seat].text = name;
                    ui.playerName_OutlineTexts[seat].text = name;
                    ui.playerName_GoldTexts[seat].text = name;

                if (ui.playerAvatarImages != null && seat < ui.playerAvatarImages.Length && ui.playerAvatarImages[seat] != null
                    && session.Members != null && playerIdx < session.Members.Count)
                {
                    ui.playerAvatarImages[seat].sprite = ui.GetAvatarSprite(session.Members[playerIdx].Avatar);
                    ui.playerAvatarImages[seat].gameObject.SetActive(true);
                }
            }

            bool iAmHakem = (session.MyPlayerIndex == hakemIdx);

            if (session.IsCatchingUp)
            {
                if (iAmHakem)
                {
                    if (ui.trumpSelectionPanel != null) ui.trumpSelectionPanel.SetActive(true);
                    SetupReDealButton();
                }
                else
                {
                    if (ui.waitingForHakemPanel != null) ui.waitingForHakemPanel.SetActive(true);
                    if (ui.waitingHakemNameText != null) ui.waitingHakemNameText.text = ui.GetPlayerNickname(hakemIdx);
                }

                if (ui.crownAnimator != null && ui.centerCrownObject != null)
                {
                    ui.centerCrownObject.SetActive(true);
                    ui.crownAnimator.enabled = true;
                    int seat = ui.ToSeatIndex(hakemIdx);
                    string animName = seat == 0 ? "CrownToMyPanelHakem" : seat == 1 ? "CrownToHakemRight" : seat == 2 ? "CrownToHakemTeammate" : "CrownToHakemLeft";
                    ui.crownAnimator.Play(animName, -1, 1f);
                }
                return;
            }

            if (ui.trumpSelectionPanel != null) ui.trumpSelectionPanel.SetActive(false);
            if (ui.waitingForHakemPanel != null) ui.waitingForHakemPanel.SetActive(false);

            int hakemSeatIndex = ui.ToSeatIndex(hakemIdx);
            PlayCrownAnimation(hakemSeatIndex);

            ui.StartCoroutine(ShowHakemPanelsAfterCrown(hakemIdx));
        }
        catch (Exception ex)
        {
            Debug.LogError($"[TrumpUILogic] Error in HandleHakemMustChooseTrump: {ex.Message}");
        }
    }

    private IEnumerator ShowHakemPanelsAfterCrown(int hakemIdx)
    {
        yield return new WaitForSeconds(1.2f);

        if (session.IsCatchingUp) yield break;
        if (session.CurrentPhase != GamePhase.ChoosingTrump) yield break;

        bool iAmHakem = (session.MyPlayerIndex == hakemIdx);

        if (iAmHakem)
        {
            GameLog.Log("<color=green>[TrumpUILogic] Activating Trump Selection Panel NOW!</color>");
            if (ui.trumpSelectionPanel != null) ui.trumpSelectionPanel.SetActive(true);

            // اگر پنل باز شد ولی دکمه ReDeal ارور داد، لااقل پنل باز بمونه
            try { SetupReDealButton(); }
            catch (Exception ex) { Debug.LogError($"[TrumpUILogic] ReDeal Button Error: {ex.Message}"); }
        }
        else
        {
            GameLog.Log("<color=yellow>[TrumpUILogic] Activating Waiting Panel NOW!</color>");
            if (ui.waitingForHakemPanel != null) ui.waitingForHakemPanel.SetActive(true);
            if (ui.waitingHakemNameText != null)
            {
                ui.waitingHakemNameText.text = ui.GetPlayerNickname(hakemIdx);
            }
        }
    }

    private void SetupReDealButton()
    {
        if (ui.btnReDeal == null) return;

        if (!session.SupportsReDeal)
        {
            ui.btnReDeal.gameObject.SetActive(false);
            return;
        }

        ui.btnReDeal.interactable = false;

        MatchEconomyManager.FetchReDealPrices((prices) =>
        {
            try
            {
                if (ui == null || ui.btnReDeal == null) return;

                string modeName = PlayerPrefs.GetString(Hokm.HokmMatchConfig.ActiveModePrefKey, "Table_1");
                int costCoin = 0, costCash = 0;

                if (prices.ContainsKey(modeName))
                {
                    costCoin = prices[modeName][0];
                    costCash = prices[modeName][1];
                }
                else if (prices.ContainsKey("Default"))
                {
                    costCoin = prices["Default"][0];
                    costCash = prices["Default"][1];
                }

                if (ui.reDealCurrencyIcon != null) ui.reDealCurrencyIcon.gameObject.SetActive(true);

                if (costCash > 0)
                {
                    currentReDealCostCash = costCash;  
                    currentReDealCostCoin = 0;        

                    if (ui.reDealCostText != null) ui.reDealCostText.text = costCash.ToString();
                    if (ui.reDealCurrencyIcon != null) ui.reDealCurrencyIcon.sprite = ui.cashSprite;
                }
                else if (costCoin > 0)
                {
                    currentReDealCostCoin = costCoin;  
                    currentReDealCostCash = 0;

                    if (ui.reDealCostText != null) ui.reDealCostText.text = costCoin.ToString();
                    if (ui.reDealCurrencyIcon != null) ui.reDealCurrencyIcon.sprite = ui.coinSprite;
                }
                else
                {
                    currentReDealCostCoin = 0;        
                    currentReDealCostCash = 0;

                    if (ui.reDealCostText != null) ui.reDealCostText.text = "رایگان";
                    if (ui.reDealCurrencyIcon != null) ui.reDealCurrencyIcon.gameObject.SetActive(false);
                }

                if (session.RedealCount >= 3)
                {
                    ui.btnReDeal.interactable = false;
                    if (ui.reDealCostText != null) ui.reDealCostText.text = "سقف مجاز";
                    if (ui.reDealCurrencyIcon != null) ui.reDealCurrencyIcon.gameObject.SetActive(false);
                }
                else
                {
                    ui.btnReDeal.interactable = true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[TrumpUILogic] Error in FetchReDealPrices callback: {ex.Message}");
            }
        });
    }

    private void HandleTrumpChosen(Suit suit)
    {
        if (ui.trumpSelectionPanel != null) ui.trumpSelectionPanel.SetActive(false);
        if (ui.waitingForHakemPanel != null) ui.waitingForHakemPanel.SetActive(false);

        if (session.IsCatchingUp)
        {
            if (ui.trumpAnimatorController != null && ui.cardSpriteData != null)
            {
                Sprite trumpSprite = GetTrumpSprite(suit);
                ui.trumpAnimatorController.PlayTrumpAnimation(trumpSprite);
            }
            return;
        }

        ui.StartCoroutine(TrumpChosenRoutine(suit));
    }

    private void HandleTrumpCoup(int winnerIndex, Suit newTrump)
    {
        if (ui.trumpAnimatorController != null && ui.cardSpriteData != null)
        {
            ui.trumpAnimatorController.PlayTrumpAnimation(GetTrumpSprite(newTrump));
        }

        if (!session.IsCatchingUp)
        {
            ui.ShowBidToast(ui.GetPlayerNickname(winnerIndex), "کودتا! حکم عوض شد");
        }
    }

    private IEnumerator TrumpChosenRoutine(Suit suit)
    {
        yield return new WaitForSeconds(ui.delayBeforeTrumpAnimation);

        if (ui.trumpAnimatorController != null && ui.cardSpriteData != null)
        {
            Sprite trumpSprite = GetTrumpSprite(suit);
            ui.trumpAnimatorController.PlayTrumpAnimation(trumpSprite);
        }
    }

    private void PlayCrownAnimation(int seatIndex)
    {
        if (ui.crownAnimator == null || ui.centerCrownObject == null) return;
        ui.centerCrownObject.SetActive(true);
        ui.crownAnimator.enabled = true;

        switch (seatIndex)
        {
            case 0: ui.crownAnimator.Play("CrownToMyPanelHakem", -1, 0f); break;
            case 1: ui.crownAnimator.Play("CrownToHakemRight", -1, 0f); break;
            case 2: ui.crownAnimator.Play("CrownToHakemTeammate", -1, 0f); break;
            case 3: ui.crownAnimator.Play("CrownToHakemLeft", -1, 0f); break;
        }
    }

    private Sprite GetTrumpSprite(Suit suit)
    {
        return suit switch
        {
            Suit.Clubs => ui.cardSpriteData.clubsTrumpSprite,
            Suit.Diamonds => ui.cardSpriteData.diamondsTrumpSprite,
            Suit.Hearts => ui.cardSpriteData.heartsTrumpSprite,
            Suit.Spades => ui.cardSpriteData.spadesTrumpSprite,
            _ => null
        };
    }
}