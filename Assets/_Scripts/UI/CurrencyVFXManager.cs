using UnityEngine;
using UnityEngine.UI;
using System;

public class CurrencyVFXManager : MonoBehaviour
{
    public static CurrencyVFXManager Instance;

    [Header("References")]
    public GameObject tokenPrefab;

    [Header("Targets")]
    public RectTransform coinUITarget;
    public RectTransform cashUITarget;
    public RectTransform xpUITarget;       // اضافه شد
    public RectTransform trophyUITarget;   // اضافه شد

    [Header("Sprites")]
    public Sprite coinSprite;
    public Sprite cashSprite;
    public Sprite xpSprite;       // اضافه شد
    public Sprite trophySprite;   // اضافه شد

    [Header("Animation Settings")]
    [Range(5, 30)] public int maxVisualTokens = 15;
    public float spreadRadius = 150f;

    [Header("Punch Settings")]
    public float punchScaleMultiplier = 1.2f;
    public float punchDuration = 0.2f;

    [Header("Audio Settings (UIAudioManager Names)")]
    public string coinBurstSound = "CoinBurst";      
    public string coinCollectSound = "CoinCollect";  
    public string cashBurstSound = "CashBurst";     
    public string cashCollectSound = "CashCollect";  
    public string xpBurstSound = "XPBurst";          // اضافه شد
    public string xpCollectSound = "XPCollect";      // اضافه شد
    public string trophyBurstSound = "TrophyBurst";  // اضافه شد
    public string trophyCollectSound = "TrophyCollect";// اضافه شد

    public enum AnimStyle { Burst, Fountain }
    // مقادیر جدید به Enum اضافه شدند
    public enum CurrencyType { Coin, Cash, XP, Trophy } 

    [Header("--- Testing ---")]
    public bool enableTesting = true;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    private void Update()
    {
        if (enableTesting)
        {
            if (Input.GetKeyDown(KeyCode.Space))
                TestCoinBurst();
            if (Input.GetKeyDown(KeyCode.C))
                TestCashFountain();
            if (Input.GetKeyDown(KeyCode.X)) // تست XP
                TestXPFountain();
            if (Input.GetKeyDown(KeyCode.T)) // تست کاپ
                TestTrophyBurst();
        }
    }

    public void TestCoinBurst()
    {
        if (!enableTesting) return;
        Vector3 centerPos = new Vector3(Screen.width / 2f, Screen.height / 2f, 0);
        PlayCurrencyVFX(centerPos, 1500, CurrencyType.Coin, AnimStyle.Burst, () =>
        {
            GameLog.Log("✅ [TEST] All Coin tokens reached the target!");
        });
    }

    public void TestCashFountain()
    {
        if (!enableTesting) return;
        Vector3 centerPos = new Vector3(Screen.width / 2f, Screen.height / 2f, 0);
        PlayCurrencyVFX(centerPos, 20, CurrencyType.Cash, AnimStyle.Fountain, () =>
        {
            GameLog.Log("✅ [TEST] All Cash tokens reached the target!");
        });
    }

    public void TestXPFountain()
    {
        if (!enableTesting) return;
        Vector3 centerPos = new Vector3(Screen.width / 2f, Screen.height / 2f, 0);
        PlayCurrencyVFX(centerPos, 50, CurrencyType.XP, AnimStyle.Fountain, () =>
        {
            GameLog.Log("✅ [TEST] All XP tokens reached the target!");
        });
    }

    public void TestTrophyBurst()
    {
        if (!enableTesting) return;
        Vector3 centerPos = new Vector3(Screen.width / 2f, Screen.height / 2f, 0);
        PlayCurrencyVFX(centerPos, 30, CurrencyType.Trophy, AnimStyle.Burst, () =>
        {
            GameLog.Log("✅ [TEST] All Trophy tokens reached the target!");
        });
    }

    public void PlayCurrencyVFX(
        Vector3 startScreenPos,
        int actualAmount,
        CurrencyType type,
        AnimStyle style = AnimStyle.Burst,
        Action onAllTokensReached = null,
        Action<float> onProgress = null)
    {
        Sprite selectedSprite = null;
        RectTransform targetRect = null;
        string burstSound = "";
        string collectSound = "";

        // جایگزینی با Switch-Case برای خوانایی بهتر با ۴ نوع مختلف
        switch (type)
        {
            case CurrencyType.Coin:
                selectedSprite = coinSprite;
                targetRect = coinUITarget;
                burstSound = coinBurstSound;
                collectSound = coinCollectSound;
                break;
            case CurrencyType.Cash:
                selectedSprite = cashSprite;
                targetRect = cashUITarget;
                burstSound = cashBurstSound;
                collectSound = cashCollectSound;
                break;
            case CurrencyType.XP:
                selectedSprite = xpSprite;
                targetRect = xpUITarget;
                burstSound = xpBurstSound;
                collectSound = xpCollectSound;
                break;
            case CurrencyType.Trophy:
                selectedSprite = trophySprite;
                targetRect = trophyUITarget;
                burstSound = trophyBurstSound;
                collectSound = trophyCollectSound;
                break;
        }

        // اگر تارگت یا اسپرایت تنظیم نشده بود، خطا بده و خارج شو تا ارور NullReference نگیریم
        if (targetRect == null || selectedSprite == null)
        {
            GameLog.LogWarning($"[CurrencyVFXManager] Target RectTransform or Sprite for {type} is not assigned in the inspector!");
            onProgress?.Invoke(1f);
            onAllTokensReached?.Invoke();
            return;
        }

        int tokensToSpawn = Mathf.Min(actualAmount, maxVisualTokens);
        if (tokensToSpawn <= 0)
        {
            onProgress?.Invoke(1f);
            onAllTokensReached?.Invoke();
            return;
        }

        int tokensReached = 0;

        // Keep flying tokens above popup panels on the same canvas.
        transform.SetAsLastSibling();

        float popDuration = 0.3f;
        float waitBeforeFly = 0.05f;
        float flyDuration = 0.45f;

        if (UIAudioManager.Instance != null && !string.IsNullOrEmpty(burstSound))
        {
            UIAudioManager.Instance.PlaySound(burstSound);
        }

        for (int i = 0; i < tokensToSpawn; i++)
        {
            GameObject token = Instantiate(tokenPrefab, transform);
            token.transform.position = startScreenPos;
            token.GetComponent<Image>().sprite = selectedSprite;
            token.transform.localScale = Vector3.zero;

            Vector3 targetOffset = Vector3.zero;
            if (style == AnimStyle.Burst)
            {
                float angle = i * (Mathf.PI * 2f / tokensToSpawn);
                float radius = (i % 2 == 0) ? spreadRadius : spreadRadius * 0.65f;
                targetOffset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * radius;
            }
            else if (style == AnimStyle.Fountain)
            {
                float normalizedIndex = tokensToSpawn == 1 ? 0.5f : (float)i / (tokensToSpawn - 1);
                float horizontalPos = Mathf.Lerp(-spreadRadius, spreadRadius, normalizedIndex);
                float verticalPos = spreadRadius * ((i % 2 == 0) ? 1.2f : 0.8f);
                targetOffset = new Vector3(horizontalPos, verticalPos, 0);
            }

            Vector3 midPoint = startScreenPos + targetOffset;
            float randomScale = UnityEngine.Random.Range(0.85f, 1.15f);

            LeanTween.scale(token, Vector3.one * randomScale, popDuration).setEase(LeanTweenType.easeOutBack);
            LeanTween.move(token, midPoint, popDuration).setEase(LeanTweenType.easeOutQuad);

            float individualDelay = i * 0.02f;
            float totalDelayBeforeFly = popDuration + waitBeforeFly + individualDelay;

            LeanTween.move(token, targetRect.position, flyDuration)
                .setDelay(totalDelayBeforeFly)
                .setEase(LeanTweenType.easeInBack)
                .setOnComplete(() =>
                {
                    Destroy(token);
                    tokensReached++;

                    bool playCollectSound = (type != CurrencyType.Coin && type != CurrencyType.Cash)
                        || tokensReached == tokensToSpawn;
                    if (playCollectSound && UIAudioManager.Instance != null && !string.IsNullOrEmpty(collectSound))
                    {
                        UIAudioManager.Instance.PlaySound(collectSound);
                    }

                    if (!LeanTween.isTweening(targetRect.gameObject))
                    {
                        targetRect.localScale = Vector3.one;
                        LeanTween.scale(targetRect.gameObject, Vector3.one * punchScaleMultiplier, punchDuration / 2f)
                            .setEase(LeanTweenType.easeOutQuad)
                            .setLoopPingPong(1);
                    }

                    onProgress?.Invoke((float)tokensReached / tokensToSpawn);

                    if (tokensReached == tokensToSpawn)
                    {
                        onAllTokensReached?.Invoke();
                    }
                });

            LeanTween.scale(token, Vector3.one * 0.4f, flyDuration)
                .setDelay(totalDelayBeforeFly)
                .setEase(LeanTweenType.easeInSine);
        }
    }
}
