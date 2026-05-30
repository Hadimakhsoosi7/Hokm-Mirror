using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Hokm;

public class TrumpUILogic
{
    private HokmUIManager ui;
    private HokmGameSession session;
    private Coroutine trumpTimerCoroutine;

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

        session.OnHakemMustChooseTrump += HandleHakemMustChooseTrump;
        session.OnTrumpChosen += HandleTrumpChosen;

        session.OnPhaseChanged += HandlePhaseChanged;

        // 🟢 سینک کردن آنیِ UI در همون لحظه تولد کلاس
        HandlePhaseChanged(session.CurrentPhase);
    }

    public void Dispose()
    {
        session.OnHakemMustChooseTrump -= HandleHakemMustChooseTrump;
        session.OnTrumpChosen -= HandleTrumpChosen;
        session.OnPhaseChanged -= HandlePhaseChanged;
    }

    private void HandlePhaseChanged(GamePhase phase)
    {
        if (phase != GamePhase.ChoosingTrump)
        {
            if (ui.trumpSelectionPanel != null) ui.trumpSelectionPanel.SetActive(false);
            if (ui.waitingForHakemPanel != null) ui.waitingForHakemPanel.SetActive(false);
        }
    }

    private void HandleHakemMustChooseTrump(int hakemIdx, List<Card> firstFive)
    {
        for (int playerIdx = 0; playerIdx < 4; playerIdx++)
        {
            int seat = ui.ToSeatIndex(playerIdx);
            string name = ui.GetPlayerNickname(playerIdx);

            if (ui.playerNameTexts != null && seat < ui.playerNameTexts.Length && ui.playerNameTexts[seat] != null)
                ui.playerNameTexts[seat].text = name;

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
            // 🟢 در حالت ریکانکت: پنل‌ها فوراً باز می‌شن (بدون کوروتین)
            if (iAmHakem)
            {
                if (ui.trumpSelectionPanel != null) ui.trumpSelectionPanel.SetActive(true);
            }
            else
            {
                if (ui.waitingForHakemPanel != null) ui.waitingForHakemPanel.SetActive(true);
                if (ui.waitingHakemNameText != null) ui.waitingHakemNameText.text = ui.GetPlayerNickname(hakemIdx);
            }

            // 🟢 تریک یونیتی: بردن تاج مستقیماً به فریم آخرِ انیمیشن (بدون حرکت کردن)
            if (ui.crownAnimator != null && ui.centerCrownObject != null)
            {
                ui.centerCrownObject.SetActive(true);
                ui.crownAnimator.enabled = true;
                int seat = ui.ToSeatIndex(hakemIdx);
                string animName = seat == 0 ? "CrownToMyPanelHakem" : seat == 1 ? "CrownToHakemRight" : seat == 2 ? "CrownToHakemTeammate" : "CrownToHakemLeft";
                ui.crownAnimator.Play(animName, -1, 1f); // عدد 1f یعنی انیمیشن در ثانیه آخرش متوقف بشه
            }
            return;
        }

        if (ui.trumpSelectionPanel != null) ui.trumpSelectionPanel.SetActive(false);
        if (ui.waitingForHakemPanel != null) ui.waitingForHakemPanel.SetActive(false);

        int hakemSeatIndex = ui.ToSeatIndex(hakemIdx);
        PlayCrownAnimation(hakemSeatIndex);

        ui.StartCoroutine(ShowHakemPanelsAfterCrown(hakemIdx));
    }

    private IEnumerator ShowHakemPanelsAfterCrown(int hakemIdx)
    {
        yield return new WaitForSeconds(1.2f); // صبر برای انیمیشن تاج

        if (session.IsCatchingUp) yield break;

        // 🟢 کمربند ایمنی ضدگلوله: اگر تو این 1.2 ثانیه، فاز بازی عوض شده بود، اصلاً پنل رو باز نکن!
        if (session.CurrentPhase != GamePhase.ChoosingTrump) yield break;

        bool iAmHakem = (session.MyPlayerIndex == hakemIdx);

        if (iAmHakem)
        {
            if (ui.trumpSelectionPanel != null) ui.trumpSelectionPanel.SetActive(true);
            StartTrumpTimer();
        }
        else
        {
            if (ui.waitingForHakemPanel != null) ui.waitingForHakemPanel.SetActive(true);
            if (ui.waitingHakemNameText != null)
            {
                ui.waitingHakemNameText.text = ui.GetPlayerNickname(hakemIdx);
            }
        }
    }

    private void HandleTrumpChosen(Suit suit)
    {
        StopTrumpTimer();
        if (ui.trumpSelectionPanel != null) ui.trumpSelectionPanel.SetActive(false);
        if (ui.waitingForHakemPanel != null) ui.waitingForHakemPanel.SetActive(false);

        if (session.IsCatchingUp)
        {
            // 🟢 فقط در حالت کچ‌آپ فوراً نشانگر حکم رو سینک کن و خارج شو
            if (ui.trumpAnimatorController != null && ui.cardSpriteData != null)
            {
                Sprite trumpSprite = GetTrumpSprite(suit);
                ui.trumpAnimatorController.PlayTrumpAnimation(trumpSprite);
            }
            return;
        }

        // 🟢 در حالت عادی فقط به کوروتین بسپار تا با تاخیر شیک خودش اجرا بشه
        ui.StartCoroutine(TrumpChosenRoutine(suit));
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

    private void StartTrumpTimer()
    {
        StopTrumpTimer();
        trumpTimerCoroutine = ui.StartCoroutine(TrumpTimerRoutine());
    }

    private void StopTrumpTimer()
    {
        if (trumpTimerCoroutine != null)
        {
            ui.StopCoroutine(trumpTimerCoroutine);
            trumpTimerCoroutine = null;
        }
    }

    private IEnumerator TrumpTimerRoutine()
    {
        float timer = ui.trumpSelectionTime;
        while (timer > 0)
        {
            timer -= Time.deltaTime;
            if (ui.trumpTimerFillImage != null) ui.trumpTimerFillImage.fillAmount = timer / ui.trumpSelectionTime;
            if (ui.trumpTimerText != null) ui.trumpTimerText.text = Mathf.CeilToInt(timer).ToString();
            yield return null;
        }
        if (ui.trumpTimerFillImage != null) ui.trumpTimerFillImage.fillAmount = 0;
        if (ui.trumpTimerText != null) ui.trumpTimerText.text = "0";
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