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
    [SerializeField] private Sprite friendlyMatchIcon, clanJoinIcon, palaceAccessIcon, clanCreateIcon, coinDonationIcon;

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
    private TMP_Text newLevelLabel, palaceLevelLabel, unlockLabel;
    private UnityEngine.UI.Image grantedIcon;
    private UnityEngine.UI.Image grantTemplate;
    private readonly List<UnityEngine.UI.Image> grantTiles = new();
    private readonly List<(Sprite Icon, string Status, bool IsPalace)> unlocks = new();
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
        var grant = levelUpPanel.Find("GrantedIcon");
        grantedIcon = grant.GetComponent<UnityEngine.UI.Image>();
        palaceLevelLabel = grant.Find("PalaceLVL_TXT").GetComponent<TMP_Text>();
        unlockLabel = grant.Find("StatuesTXT").GetComponent<TMP_Text>();
        GachaText.DetachLocalization(newLevelLabel, palaceLevelLabel, unlockLabel);
        grantTemplate = Instantiate(grantedIcon, levelUpPanel);
        grantTemplate.name = "GrantTemplate";
        grantTemplate.gameObject.SetActive(false);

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
        if (!levelUpPanel ||
            !ProgressManager.TryTakeLevelUp(out int previous, out int level) ||
            level <= displayedLevelUp) return;

        PresentLevelUp(Mathf.Max(previous, displayedLevelUp), level);
    }

    private void PresentLevelUp(int previous, int level)
    {
        displayedLevelUp = level;
        newLevelLabel.text = level.ToString();
        if (!IsLevelUpOpen) unlocks.Clear();
        if (friendlyMatch)
            AddUnlock(friendlyMatch.requiredLevel, friendlyMatchIcon, "ساخت میز دوستانه در دسترس قرار گرفت!");
        AddUnlock(ProgressManager.ClanJoinLevel, clanJoinIcon, "عضویت در اتحاد در دسترس قرار گرفت!");
        AddUnlock(ProgressManager.PalaceLevel, palaceAccessIcon, "قصر در دسترس قرار گرفت!", isPalace: true);
        AddUnlock(ProgressManager.ClanCreateLevel, clanCreateIcon, "ساخت اتحاد در دسترس قرار گرفت!");
        AddUnlock(ProgressManager.CoinDonationLevel, coinDonationIcon, "اهدای سکه در دسترس قرار گرفت!");
        RenderUnlocks();
        levelUpPanel.SetAsLastSibling();
        levelUpPanel.gameObject.SetActive(true);

        void AddUnlock(int requiredLevel, Sprite icon, string status, bool isPalace = false)
        {
            if (previous < requiredLevel && level >= requiredLevel)
                unlocks.Add((icon, status, isPalace));
        }
    }

    private void RenderUnlocks()
    {
        int count = unlocks.Count;
        grantedIcon.gameObject.SetActive(count > 0);
        foreach (var tile in grantTiles) tile.gameObject.SetActive(false);
        if (count == 0) return;
        if (count == 1)
        {
            unlockLabel.gameObject.SetActive(true);
            SetGrant(grantedIcon, unlockLabel, palaceLevelLabel, unlocks[0]);
            return;
        }

        // The original GrantedIcon remains the animated parent of the row.
        grantedIcon.enabled = false;
        unlockLabel.gameObject.SetActive(false);
        palaceLevelLabel.gameObject.SetActive(false);
        float spacing = 2.7f / count;
        float width = Mathf.Min(.9f, spacing - .12f);
        for (int i = 0; i < count; i++)
        {
            if (i == grantTiles.Count)
            {
                var copy = Instantiate(grantTemplate, grantedIcon.rectTransform);
                copy.GetComponent<AspectRatioFitter>().enabled = false;
                grantTiles.Add(copy);
            }
            var tile = grantTiles[i];
            float center = .5f + ((count - 1) * .5f - i) * spacing;
            var rect = tile.rectTransform;
            rect.anchorMin = new Vector2(center - width * .5f, (1f - width) * .5f);
            rect.anchorMax = new Vector2(center + width * .5f, (1f + width) * .5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var status = rect.Find("StatuesTXT").GetComponent<TMP_Text>();
            status.rectTransform.anchorMin = new Vector2(0f, -.65f);
            status.rectTransform.anchorMax = new Vector2(1f, -.08f);
            status.enableAutoSizing = true;
            status.fontSizeMin = 18f;
            SetGrant(tile, status, rect.Find("PalaceLVL_TXT").GetComponent<TMP_Text>(), unlocks[i]);
            tile.gameObject.SetActive(true);
        }
    }

    private static void SetGrant(UnityEngine.UI.Image icon, TMP_Text status, TMP_Text palaceLevel,
        (Sprite Icon, string Status, bool IsPalace) unlock)
    {
        icon.sprite = unlock.Icon;
        icon.enabled = unlock.Icon != null;
        status.text = unlock.Status;
        palaceLevel.gameObject.SetActive(unlock.IsPalace);
        if (unlock.IsPalace) palaceLevel.text = "1";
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
