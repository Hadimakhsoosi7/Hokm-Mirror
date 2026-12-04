using UnityEngine;
using System.Collections;
using System;
using System.Collections.Generic;
using TMPro;
using Tetra;
using UnityEngine.UI;

[DefaultExecutionOrder(-1000)]
public class MainMenuRewardHandler : MonoBehaviour
{
    private const float ChestDelayAfterCoins = .3f;

    [SerializeField] private RectTransform levelUpPanel;
    [SerializeField] private FriendlyMatchUIManager friendlyMatch;

    private bool hasPendingRewards;
    private bool isWin;
    private int coinReward;
    private int xpReward;
    private int trophyChange;
    private int? accountXpBeforeMatch;
    private bool matchXpConfirmed;
    private int displayedLevelUp = -1;
    private CurrencyUI currencyUI;
    private ProgressUI progressUI;
    private TMP_Text newLevelLabel, unlockLabel;
    private GameObject unlockMessage;
    private bool ratePromptPending;
    private bool IsLevelUpOpen => levelUpPanel && levelUpPanel.gameObject.activeSelf;

    private void Awake()
    {
        if (levelUpPanel) ConfigureLevelUpPanel();
        if (!RewardTransitionData.HasPendingRewards) return;

        hasPendingRewards = true;
        isWin = RewardTransitionData.IsWin;
        coinReward = RewardTransitionData.Coins;
        xpReward = RewardTransitionData.XP;
        trophyChange = RewardTransitionData.Trophies;
        accountXpBeforeMatch = RewardTransitionData.AccountXpBeforeMatch;
        matchXpConfirmed = RewardTransitionData.MatchXpConfirmed;

        // Consume the transition immediately, but prepare the old values during
        // Awake so the final server values are never visible for a frame first.
        RewardTransitionData.HasPendingRewards = false;

        currencyUI = FindFirstObjectByType<CurrencyUI>(FindObjectsInactive.Include);
        progressUI = FindFirstObjectByType<ProgressUI>(FindObjectsInactive.Include);

        if (isWin && coinReward > 0)
            currencyUI?.PrepareMatchCoinReward(CurrencyManager.Coin, coinReward);

        if (xpReward > 0)
            PrepareXpReward();

        if (isWin && trophyChange > 0)
            progressUI?.PrepareMatchTrophyReward(ProgressManager.Trophy, trophyChange);
    }

    private void Start()
    {
        ProgressManager.OnLevelUp += ShowLevelUp;
        ShowLevelUp();
        if (hasPendingRewards)
            StartCoroutine(PlayPendingRewardsVFX());
    }

    private void OnDestroy()
    {
        ProgressManager.OnLevelUp -= ShowLevelUp;
        if (hasPendingRewards && isWin) RewardTransitionData.DeferMatchChestAnimation = false;
    }

    private void ConfigureLevelUpPanel()
    {
        newLevelLabel = levelUpPanel.Find("LevelBadge_IMG/PlayerLevelTXT").GetComponent<TMP_Text>();
        var message = levelUpPanel.Find("ResourcesCard");
        unlockMessage = message.gameObject;
        message.GetComponent<UnityEngine.UI.Image>().enabled = false;
        message.Find("GoldIcon_IMG").gameObject.SetActive(false);
        unlockLabel = message.GetComponentInChildren<TMP_Text>(true);
        unlockLabel.enableAutoSizing = true;
        unlockLabel.fontSizeMin = 20;
        unlockLabel.fontSizeMax = 48;
        unlockLabel.rectTransform.anchorMin = new Vector2(-1, .1f);
        unlockLabel.rectTransform.anchorMax = new Vector2(2, 1);
        GachaText.DetachLocalization(newLevelLabel, unlockLabel);

        var close = levelUpPanel.Find("CloseBTN").GetComponent<UnityEngine.UI.Button>();
        close.onClick.AddListener(CloseLevelUp);
        var backdrop = levelUpPanel.gameObject.AddComponent<UnityEngine.UI.Button>();
        var background = levelUpPanel.GetComponent<UnityEngine.UI.Image>();
        background.raycastTarget = true;
        backdrop.targetGraphic = background;
        backdrop.transition = Selectable.Transition.None;
        backdrop.navigation = new Navigation { mode = Navigation.Mode.None };
        backdrop.onClick.AddListener(CloseLevelUp);
    }

    private void ShowLevelUp()
    {
        if (!levelUpPanel || IsLevelUpOpen ||
            !ProgressManager.TryTakeLevelUp(out int previous, out int level) ||
            level <= displayedLevelUp) return;

        PresentLevelUp(Mathf.Max(previous, displayedLevelUp), level);
    }

    private void PresentLevelUp(int previous, int level)
    {
        displayedLevelUp = level;
        newLevelLabel.text = level.ToString();
        var unlocked = new List<string>(5);
        if (friendlyMatch && previous < friendlyMatch.requiredLevel && level >= friendlyMatch.requiredLevel)
            unlocked.Add("ساخت میز دوستانه");
        if (previous < ProgressManager.ClanJoinLevel && level >= ProgressManager.ClanJoinLevel)
            unlocked.Add("عضویت در اتحاد");
        if (previous < ProgressManager.PalaceLevel && level >= ProgressManager.PalaceLevel)
            unlocked.Add("قصر");
        if (previous < ProgressManager.ClanCreateLevel && level >= ProgressManager.ClanCreateLevel)
            unlocked.Add("ساخت اتحاد");
        if (previous < ProgressManager.CoinDonationLevel && level >= ProgressManager.CoinDonationLevel)
            unlocked.Add("اهدای سکه");
        unlockLabel.text = string.Join("\n", unlocked);
        unlockMessage.SetActive(unlocked.Count > 0);
        levelUpPanel.SetAsLastSibling();
        levelUpPanel.gameObject.SetActive(true);
    }

    private void CloseLevelUp()
    {
        if (!levelUpPanel.gameObject.activeSelf) return;
        levelUpPanel.gameObject.SetActive(false);
        ShowLevelUp();
        if (ratePromptPending && !levelUpPanel.gameObject.activeSelf) ShowRatePanelAfterWin();
    }

    private IEnumerator PlayPendingRewardsVFX()
    {
        // یک تاخیر کوتاه می‌گذاریم تا ترانزیشن پنل‌های منوی اصلی کامل شود و صفحه آرام بگیرد
        yield return new WaitForSeconds(0.6f);

        if (isWin && ProgressManager.UsesAccountProgression)
        {
            if (!matchXpConfirmed) yield return ResolveWinXp();
            ShowLevelUp();
            if (IsLevelUpOpen) yield return new WaitWhile(() => IsLevelUpOpen);
            if (levelUpPanel && accountXpBeforeMatch is int before && xpReward > 0)
            {
                int previous = ProgressManager.GetLevelFromTotalXP(before);
                int earned = ProgressManager.GetLevelFromTotalXP(GetMatchXpTotal(before));
                if (earned > Mathf.Max(previous, displayedLevelUp))
                {
                    PresentLevelUp(Mathf.Max(previous, displayedLevelUp), earned);
                    yield return new WaitWhile(() => IsLevelUpOpen);
                }
            }
        }

        // نقطه شروع پرواز جوایز (مرکز صفحه)
        Vector3 startPos = new Vector3(Screen.width / 2f, Screen.height / 2f, 0f);
        CurrencyVFXManager vfx = CurrencyVFXManager.Instance;

        if (vfx == null)
        {
            GameLog.LogWarning("[MainMenuRewardHandler] CurrencyVFXManager was not found.");
            CompleteRewardCounters();
            if (isWin) yield return FinishWinRewards();
            yield break;
        }

        if (isWin)
        {
            int pendingAnimations = (trophyChange > 0 ? 1 : 0) +
                                    (xpReward > 0 ? 1 : 0) +
                                    (coinReward > 0 ? 1 : 0);
            Action onRewardReached = () => pendingAnimations--;

            // پخش انیمیشن کاپ
            if (trophyChange > 0)
            {
                vfx.PlayCurrencyVFX(
                    startPos,
                    trophyChange,
                    CurrencyVFXManager.CurrencyType.Trophy,
                    CurrencyVFXManager.AnimStyle.Fountain,
                    onAllTokensReached: onRewardReached,
                    onProgress: progress => progressUI?.SetMatchTrophyRewardProgress(progress));
            }
            
            // پخش انیمیشن XP
            if (xpReward > 0)
            {
                vfx.PlayCurrencyVFX(
                    startPos,
                    xpReward,
                    CurrencyVFXManager.CurrencyType.XP,
                    CurrencyVFXManager.AnimStyle.Burst,
                    onAllTokensReached: onRewardReached,
                    onProgress: progress => progressUI?.SetMatchXpRewardProgress(progress));
            }
            
            // پخش انیمیشن سکه‌ها
            if (coinReward > 0)
            {
                vfx.PlayCurrencyVFX(
                    startPos,
                    coinReward,
                    CurrencyVFXManager.CurrencyType.Coin,
                    CurrencyVFXManager.AnimStyle.Burst,
                    onAllTokensReached: onRewardReached,
                    onProgress: progress => currencyUI?.SetMatchCoinRewardProgress(progress));
            }

            float deadline = Time.unscaledTime + 3f;
            if (pendingAnimations > 0)
                yield return new WaitUntil(() => pendingAnimations == 0 || Time.unscaledTime >= deadline);
            CompleteRewardCounters();
            yield return FinishWinRewards();
        }
        else
        {
            // در صورت باخت، معمولاً فقط XP داده می‌شود
            if (xpReward > 0)
            {
                vfx.PlayCurrencyVFX(
                    startPos,
                    xpReward,
                    CurrencyVFXManager.CurrencyType.XP,
                    CurrencyVFXManager.AnimStyle.Fountain,
                    onProgress: progress => progressUI?.SetMatchXpRewardProgress(progress));
            }
        }
    }

    private IEnumerator ResolveWinXp()
    {
        string sessionId = RewardTransitionData.MatchChestSessionId;
        string accountId = RewardTransitionData.MatchChestAccountId;
        if (string.IsNullOrEmpty(sessionId) || accountId != TetraServer.AccountId) yield break;

        float deadline = Time.unscaledTime + 3f;
        while (TetraServer.IsOnline && accountId == TetraServer.AccountId && Time.unscaledTime < deadline)
        {
            int? receiptXp = null;
            bool retry = false;
            bool answered = false;
            GachaService.GetMatchXp(sessionId, xp =>
            {
                receiptXp = xp;
                answered = true;
            }, error =>
            {
                retry = error == "MatchProgressPending";
                answered = true;
            });
            yield return new WaitUntil(() => answered || Time.unscaledTime >= deadline);
            if (receiptXp.HasValue && accountId == TetraServer.AccountId)
            {
                xpReward = receiptXp.Value;
                if (xpReward > 0) PrepareXpReward();
                yield break;
            }
            if (!retry) yield break;
            yield return new WaitForSecondsRealtime(.5f);
        }
    }

    private int GetMatchXpTotal(int before) => (int)Math.Min(int.MaxValue, (long)before + xpReward);

    private void PrepareXpReward()
    {
        int total = ProgressManager.XP;
        if (isWin && accountXpBeforeMatch is int before)
            total = Mathf.Max(total, GetMatchXpTotal(before));
        progressUI?.PrepareMatchXpReward(total, xpReward);
    }

    private void CompleteRewardCounters()
    {
        currencyUI?.SetMatchCoinRewardProgress(1f);
        progressUI?.SetMatchXpRewardProgress(1f);
        progressUI?.SetMatchTrophyRewardProgress(1f);
    }

    private float ReleaseMatchChest()
    {
        if (!RewardTransitionData.DeferMatchChestAnimation) return 0f;
        RewardTransitionData.DeferMatchChestAnimation = false;
        var chestSlots = FindFirstObjectByType<MenuChestSlots>();
        return chestSlots ? chestSlots.RenderSlots() : 0f;
    }

    private IEnumerator FinishWinRewards()
    {
        if (coinReward > 0 && RewardTransitionData.DeferMatchChestAnimation)
            yield return new WaitForSecondsRealtime(ChestDelayAfterCoins);

        float chestDuration = ReleaseMatchChest();
        if (chestDuration > 0f)
            yield return new WaitForSecondsRealtime(chestDuration);
        ShowRatePanelAfterWin();
    }

    private void ShowRatePanelAfterWin()
    {
        if (!isWin) return;
        ratePromptPending = IsLevelUpOpen;
        if (ratePromptPending) return;
        var rateManager = FindFirstObjectByType<RateManager>();
        rateManager?.CheckAndShowRatePanel();
    }
}
