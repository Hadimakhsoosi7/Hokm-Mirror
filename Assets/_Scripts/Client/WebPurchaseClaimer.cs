using System.Collections;
using UnityEngine;

// Delivers website (webshop) purchases and plays the cash fly animation for them.
// The server grants the cash itself; this only asks for what was delivered and shows it.
public class WebPurchaseClaimer : MonoBehaviour
{
    // The server verifies Zarinpal payments in the background on login; give it time before asking.
    private const float LOGIN_CLAIM_DELAY = 4f;

    private static WebPurchaseClaimer instance;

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

    // Only claim where the reward can be shown (main menu currency bar). Otherwise the server keeps it for later.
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

    public static void PlayReward(int cashAdded, int coinsAdded)
    {
        CurrencyUI currencyUI = FindFirstObjectByType<CurrencyUI>();
        CurrencyVFXManager vfx = CurrencyVFXManager.Instance;
        if (currencyUI == null || vfx == null) return; // Values are already refreshed; just no animation.

        Vector3 startPos = new Vector3(Screen.width / 2f, Screen.height / 2f, 0f);

        if (cashAdded > 0)
        {
            currencyUI.PrepareCashReward(CurrencyManager.Cash, cashAdded);
            vfx.PlayCurrencyVFX(
                startPos,
                cashAdded,
                CurrencyVFXManager.CurrencyType.Cash,
                CurrencyVFXManager.AnimStyle.Fountain,
                onProgress: progress => currencyUI.SetCashRewardProgress(progress));
        }

        if (coinsAdded > 0)
        {
            currencyUI.PrepareMatchCoinReward(CurrencyManager.Coin, coinsAdded);
            vfx.PlayCurrencyVFX(
                startPos,
                coinsAdded,
                CurrencyVFXManager.CurrencyType.Coin,
                CurrencyVFXManager.AnimStyle.Burst,
                onProgress: progress => currencyUI.SetMatchCoinRewardProgress(progress));
        }
    }
}
