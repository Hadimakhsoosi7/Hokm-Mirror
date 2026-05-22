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

    [Header("Sprites")]
    public Sprite coinSprite;
    public Sprite cashSprite;

    [Header("Animation Settings")]
    [Range(5, 30)] public int maxVisualTokens = 15;
    public float spreadRadius = 150f;

    [Header("Punch Settings")]
    public float punchScaleMultiplier = 1.2f;
    public float punchDuration = 0.2f;

    [Header("Audio Settings (UIAudioManager Names)")]
    public string coinBurstSound = "CoinBurst";       // صدای پخش شدن اولیه سکه‌ها
    public string coinCollectSound = "CoinCollect";   // صدای رسیدن هر تک‌سکه به نوار
    public string cashBurstSound = "CashBurst";       // صدای پخش شدن اسکناس
    public string cashCollectSound = "CashCollect";   // صدای رسیدن هر اسکناس به نوار

    public enum AnimStyle { Burst, Fountain }
    public enum CurrencyType { Coin, Cash }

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
        }
    }

    public void TestCoinBurst()
    {
        if (!enableTesting) return;
        Vector3 centerPos = new Vector3(Screen.width / 2f, Screen.height / 2f, 0);
        PlayCurrencyVFX(centerPos, 1500, CurrencyType.Coin, AnimStyle.Burst, () =>
        {
            Debug.Log("✅ [TEST] All Coin tokens reached the target!");
        });
    }

    public void TestCashFountain()
    {
        if (!enableTesting) return;
        Vector3 centerPos = new Vector3(Screen.width / 2f, Screen.height / 2f, 0);
        PlayCurrencyVFX(centerPos, 20, CurrencyType.Cash, AnimStyle.Fountain, () =>
        {
            Debug.Log("✅ [TEST] All Cash tokens reached the target!");
        });
    }

    public void PlayCurrencyVFX(Vector3 startScreenPos, int actualAmount, CurrencyType type, AnimStyle style = AnimStyle.Burst, Action onAllTokensReached = null)
    {
        Sprite selectedSprite = (type == CurrencyType.Coin) ? coinSprite : cashSprite;
        RectTransform targetRect = (type == CurrencyType.Coin) ? coinUITarget : cashUITarget;

        // تشخیص نام صداها بر اساس نوع پول
        string burstSound = (type == CurrencyType.Coin) ? coinBurstSound : cashBurstSound;
        string collectSound = (type == CurrencyType.Coin) ? coinCollectSound : cashCollectSound;

        int tokensToSpawn = Mathf.Min(actualAmount, maxVisualTokens);
        int tokensReached = 0;

        float popDuration = 0.3f;
        float waitBeforeFly = 0.05f;
        float flyDuration = 0.45f;

        // 🎵 پخش صدای انفجار اولیه (فقط یک بار در شروع انیمیشن) 🎵
        if (UIAudioManager.Instance != null)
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
                float horizontalPos = Mathf.Lerp(-spreadRadius, spreadRadius, (float)i / (tokensToSpawn - 1));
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

                    // 🎵 پخش صدای جمع‌آوری برای هر توکنی که به مقصد می‌رسد 🎵
                    if (UIAudioManager.Instance != null)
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