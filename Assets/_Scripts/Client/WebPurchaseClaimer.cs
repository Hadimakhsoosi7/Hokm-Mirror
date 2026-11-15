using System.Collections;
using UnityEngine;

// Delivers website (webshop) purchases and opens the reward panel for them in the main menu.
// The server grants the cash itself and lists the delivered rewards in ClientFlexData.Shop.Rewards
// until the player claims them in the panel, so a reward shows on every menu visit until claimed.
public class WebPurchaseClaimer : MonoBehaviour
{
    // The server verifies Zarinpal payments in the background on login; give it time before asking.
    private const float LOGIN_CLAIM_DELAY = 4f;
    private const float POLL_INTERVAL = 0.25f;
    // The menu must be quiet this long (no startup panel loading or open) before a website reward opens.
    private const float MENU_QUIET_SECONDS = 2.5f;

    private static WebPurchaseClaimer instance;

    private float nextPoll;
    private float quietSince = -1f;
    private string lastRewardsRaw;

    public static void Ensure()
    {
        if (instance != null) return;
        var go = new GameObject("[WebPurchaseClaimer]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<WebPurchaseClaimer>();
    }

    public static void ClaimAfterLogin()
    {
        Ensure();
        instance.StopAllCoroutines();
        instance.StartCoroutine(instance.ClaimDelayed(LOGIN_CLAIM_DELAY));
    }

    // Only claim in the main menu (currency bar up), as before.
    public static bool CanShowReward()
    {
        CurrencyUI ui = FindFirstObjectByType<CurrencyUI>();
        return ui != null && ui.isActiveAndEnabled;
    }

    private IEnumerator ClaimDelayed(float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        if (CanShowReward()) CurrencyManager.ClaimWebPurchases(force: true);
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused && CanShowReward()) CurrencyManager.ClaimWebPurchases();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus && CanShowReward()) CurrencyManager.ClaimWebPurchases();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextPoll) return;
        nextPoll = Time.unscaledTime + POLL_INTERVAL;

        // The reward list changed (new delivery or server ack): the header must hide/show it at once.
        string raw = PurchaseRewardPanelUI.ReadServerRaw();
        if (raw != lastRewardsRaw)
        {
            lastRewardsRaw = raw;
            CurrencyManager.NotifyDisplayChanged();
        }

        if (PurchaseRewardPanelUI.IsShowing || !PurchaseRewardPanelUI.HasServerPending)
        {
            quietSince = -1f;
            return;
        }

        if (!CanShowReward() || StartupPanelsBusy())
        {
            quietSince = -1f;
            return;
        }

        if (quietSince < 0f) quietSince = Time.unscaledTime;
        if (Time.unscaledTime - quietSince < MENU_QUIET_SECONDS) return;

        PurchaseRewardPanelUI.TryShowNext(true);
    }

    // Notice, special offer and daily reward open on their own when the menu starts; the reward panel waits for them.
    private static bool StartupPanelsBusy()
    {
        AnnouncementUI announcement = FindFirstObjectByType<AnnouncementUI>();
        if (announcement != null && (announcement.IsLoadingPanel || announcement.IsPanelVisible)) return true;

        SpecialOfferUI offer = FindFirstObjectByType<SpecialOfferUI>();
        if (offer != null && (offer.IsLoadingPanel || offer.IsPanelVisible)) return true;

        DailyRewardUI daily = FindFirstObjectByType<DailyRewardUI>();
        if (daily != null && daily.IsPanelVisible) return true;

        DailyRewardManager dailyManager = DailyRewardManager.Instance;
        if (dailyManager != null && dailyManager.IsInitializing) return true;

        return false;
    }
}
