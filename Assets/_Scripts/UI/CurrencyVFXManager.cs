using UnityEngine;
using UnityEngine.UI;
using System;
using System.Collections.Generic;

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
    [Tooltip("Pile radius in canvas units. Keep below the token size so tokens overlap.")]
    public float clusterRadius = 85f;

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
        else
        {
            Destroy(gameObject);
            return;
        }

        // A nested canvas keeps moving tokens from rebuilding the whole menu canvas every frame.
        if (!GetComponent<Canvas>()) gameObject.AddComponent<Canvas>();
        for (int i = 0; i < maxVisualTokens; i++) pool.Push(CreateToken());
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

        Animate(Mathf.Min(Time.unscaledDeltaTime, MaxStep));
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

        int count = Mathf.Min(actualAmount, maxVisualTokens);
        if (count <= 0 || !isActiveAndEnabled)
        {
            onProgress?.Invoke(1f);
            onAllTokensReached?.Invoke();
            return;
        }

        // Keep flying tokens above popup panels on the same canvas.
        transform.SetAsLastSibling();

        if (UIAudioManager.Instance != null && !string.IsNullOrEmpty(burstSound))
            UIAudioManager.Instance.PlaySound(burstSound);

        // Rewards started together get their own pile instead of covering each other.
        int lane = 0;
        foreach (var other in flights)
            if (other.age <= 0f) lane++;
        float laneOffset = lane == 0 ? 0f : (lane % 2 == 1 ? 1f : -1f) * ((lane + 1) / 2) * clusterRadius * 2.2f;

        // Everything is in canvas units, so spacing scales with the tokens on every resolution.
        Vector2 start = transform.InverseTransformPoint(startScreenPos);
        Vector2 end = TargetPosition(targetRect);
        var flight = new Flight
        {
            type = type,
            target = targetRect,
            collectSound = collectSound,
            start = start,
            age = -lane * 0.08f,
            duration = Mathf.Clamp(Vector2.Distance(start, end) / 2000f, 0.4f, 0.6f),
            bend = end.x >= start.x ? 0.15f : -0.15f,
            tokens = new Token[count],
            onProgress = onProgress,
            onComplete = onAllTokensReached
        };

        for (int i = 0; i < count; i++)
        {
            Vector2 offset;
            if (style == AnimStyle.Fountain)
            {
                float x = count == 1 ? 0f : Mathf.Lerp(-1f, 1f, (float)i / (count - 1));
                offset = new Vector2(x, i % 2 == 0 ? 1f : 0.55f) * clusterRadius;
            }
            else
            {
                // Golden-angle disc: an even, overlapping pile for any token count.
                float angle = i * 2.4f;
                float radius = count == 1 ? 0f : clusterRadius * Mathf.Sqrt((i + 0.5f) / count);
                offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }

            Image image = RentToken();
            image.sprite = selectedSprite;
            image.rectTransform.localPosition = start;
            image.rectTransform.localScale = Vector3.zero;
            image.rectTransform.SetAsLastSibling();
            flight.tokens[i] = new Token
            {
                image = image,
                rect = image.rectTransform,
                rest = start + offset + new Vector2(laneOffset, 0f),
                tilt = UnityEngine.Random.Range(-18f, 18f),
                scale = UnityEngine.Random.Range(0.75f, 0.9f),
                // The top of the pile leaves first.
                launch = PopDuration + HoldDuration + (count - 1 - i) * LaunchInterval
            };
        }
        flights.Add(flight);
    }

    private const float PopDuration = 0.22f;
    private const float HoldDuration = 0.06f;
    private const float LaunchInterval = 0.03f;
    private const float LandingScale = 0.45f;
    // A slow frame delays the animation slightly instead of making tokens jump apart.
    private const float MaxStep = 0.05f;

    private struct Token
    {
        public Image image;
        public RectTransform rect;
        public Vector2 rest;
        public float tilt, scale, launch;
    }

    private sealed class Flight
    {
        public CurrencyType type;
        public RectTransform target;
        public string collectSound;
        public Vector2 start;
        public float age, duration, bend;
        public int reached;
        public Token[] tokens;
        public Action<float> onProgress;
        public Action onComplete;
    }

    private readonly List<Flight> flights = new List<Flight>();
    private readonly Stack<Image> pool = new Stack<Image>();
    private readonly float[] punches = new float[4]; // Remaining punch (1..0) per CurrencyType.

    private Image RentToken()
    {
        Image image = pool.Count > 0 ? pool.Pop() : CreateToken();
        image.gameObject.SetActive(true);
        return image;
    }

    private Image CreateToken()
    {
        var image = Instantiate(tokenPrefab, transform).GetComponent<Image>();
        image.raycastTarget = false;
        image.maskable = false;
        image.gameObject.SetActive(false);
        return image;
    }

    private Vector2 TargetPosition(RectTransform target) =>
        transform.InverseTransformPoint(target.TransformPoint(target.rect.center));

    private void OnDisable()
    {
        for (int i = 0; i < punches.Length; i++)
        {
            if (punches[i] <= 0f) continue;
            punches[i] = 0f;
            var target = Target((CurrencyType)i);
            if (target) target.localScale = Vector3.one;
        }
    }

    private RectTransform Target(CurrencyType type) => type switch
    {
        CurrencyType.Coin => coinUITarget,
        CurrencyType.Cash => cashUITarget,
        CurrencyType.XP => xpUITarget,
        _ => trophyUITarget
    };

    private void Animate(float step)
    {
        // Backwards: finished flights are removed and callbacks may append new ones.
        for (int i = flights.Count - 1; i >= 0; i--)
            AnimateFlight(flights[i], step);

        for (int i = 0; i < punches.Length; i++)
        {
            if (punches[i] <= 0f) continue;
            punches[i] = Mathf.Max(0f, punches[i] - step / Mathf.Max(0.01f, punchDuration));
            var target = Target((CurrencyType)i);
            if (target) target.localScale = Vector3.one * Mathf.Lerp(1f, punchScaleMultiplier, punches[i]);
        }
    }

    private void AnimateFlight(Flight flight, float step)
    {
        flight.age += step;
        if (flight.age <= 0f) return;

        Vector2 end = flight.target ? TargetPosition(flight.target) : flight.start;
        int landed = 0;
        for (int i = 0; i < flight.tokens.Length; i++)
        {
            ref Token token = ref flight.tokens[i];
            if (!token.image) continue;

            float t = (flight.age - token.launch) / flight.duration;
            if (t >= 1f)
            {
                token.image.gameObject.SetActive(false);
                pool.Push(token.image);
                token.image = null;
                landed++;
            }
            else if (t > 0f)
            {
                float eased = 1f - Mathf.Cos(t * Mathf.PI * 0.5f);
                Vector2 path = end - token.rest;
                Vector2 control = token.rest + path * 0.35f + new Vector2(-path.y, path.x) * flight.bend;
                Vector2 position = Vector2.Lerp(
                    Vector2.Lerp(token.rest, control, eased), Vector2.Lerp(control, end, eased), eased);
                Place(token, position, Mathf.Lerp(token.scale, LandingScale, eased), token.tilt * (1f - eased));
            }
            else
            {
                float pop = Mathf.Clamp01(flight.age / PopDuration);
                float inverse = 1f - pop;
                float spread = 1f - inverse * inverse * inverse;
                // easeOutBack
                float bounce = 1f - inverse * inverse * (2.70158f * inverse - 1.70158f);
                Place(token, Vector2.LerpUnclamped(flight.start, token.rest, spread),
                    token.scale * bounce, token.tilt * spread);
            }
        }

        if (landed == 0) return;

        flight.reached += landed;
        punches[(int)flight.type] = 1f;
        bool complete = flight.reached == flight.tokens.Length;
        if (complete) flights.Remove(flight);

        bool playCollectSound = complete ||
            (flight.type != CurrencyType.Coin && flight.type != CurrencyType.Cash);
        if (playCollectSound && UIAudioManager.Instance != null && !string.IsNullOrEmpty(flight.collectSound))
            UIAudioManager.Instance.PlaySound(flight.collectSound);

        flight.onProgress?.Invoke((float)flight.reached / flight.tokens.Length);
        if (complete) flight.onComplete?.Invoke();
    }

    private static void Place(in Token token, Vector2 position, float scale, float tilt)
    {
        token.rect.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, 0f, tilt));
        token.rect.localScale = new Vector3(scale, scale, 1f);
    }
}
