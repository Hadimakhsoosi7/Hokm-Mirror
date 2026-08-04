using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public enum ShakeStyle
{
    StandardRandom,
    HorizontalOnly,
    VerticalSlam,
    ExplosiveDecay,
    SmoothSineWave,
    SharpDiagonal,
    RotationalWiggle,
    OrbitalCircle,
    DoubleThump,
    JerkAndReturn
}

public class UIShakeTest : MonoBehaviour
{
    public static UIShakeTest Instance { get; private set; } // 👈 الگوی سینگلتون

    [Header("References")]
    [Tooltip("آبجکت‌هایی که می‌خواهید بلرزند (مثل میز، بک‌گراند و...) را اینجا بندازید")]
    public RectTransform[] targetUIs; // 🔴 تبدیل به آرایه شد
    public Button testButton;

    [Header("Style Select")]
    [Tooltip("نوع انیمیشن لرزش را از اینجا انتخاب کن")]
    public ShakeStyle shakeStyle = ShakeStyle.VerticalSlam;

    [Header("General Settings")]
    public float duration = 0.25f;
    public float magnitude = 15f;
    [Tooltip("سرعت نوسان برای مدل‌های سینوسی و موجی")]
    public float speed = 30f;

    private Coroutine shakeCoroutine;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this.gameObject);
        }
        else
        {
            Instance = this;
        }
    }

    private void Start()
    {
        if (testButton != null)
        {
            testButton.onClick.AddListener(TriggerShake);
        }
    }

    public void TriggerShake()
    {
        PlayShake(1.0f);
    }

    public void PlayShake(float intensityMultiplier = 1.0f)
    {
        // بررسی اینکه آیا آرایه خالی است یا نه
        if (targetUIs == null || targetUIs.Length == 0) return;

        if (shakeCoroutine != null) StopCoroutine(shakeCoroutine);
        shakeCoroutine = StartCoroutine(ShakeRoutine(intensityMultiplier));
    }

    private IEnumerator ShakeRoutine(float intensityMultiplier)
    {
        // 🔴 ساخت آرایه برای ذخیره پوزیشن و روتیشن اولیه تک‌تک آبجکت‌ها
        Vector3[] originalPositions = new Vector3[targetUIs.Length];
        Quaternion[] originalRotations = new Quaternion[targetUIs.Length];

        for (int i = 0; i < targetUIs.Length; i++)
        {
            if (targetUIs[i] != null)
            {
                originalPositions[i] = targetUIs[i].localPosition;
                originalRotations[i] = targetUIs[i].localRotation;
            }
        }

        float elapsed = 0f;
        float currentMagnitude = magnitude * intensityMultiplier;

        while (elapsed < duration)
        {
            float percentComplete = elapsed / duration;
            float damper = 1.0f - percentComplete;

            float x = 0f;
            float y = 0f;
            float zRot = 0f;

            // محاسبه لرزش (مثل قبل)
            switch (shakeStyle)
            {
                case ShakeStyle.StandardRandom:
                    x = Random.Range(-1f, 1f) * currentMagnitude;
                    y = Random.Range(-1f, 1f) * currentMagnitude;
                    break;
                case ShakeStyle.HorizontalOnly:
                    x = Mathf.Sign(Random.Range(-1f, 1f)) * currentMagnitude * damper;
                    break;
                case ShakeStyle.VerticalSlam:
                    y = Mathf.Sign(Random.Range(-1f, 1f)) * currentMagnitude * damper;
                    break;
                case ShakeStyle.ExplosiveDecay:
                    float explosiveDamper = Mathf.Pow(1f - percentComplete, 2f);
                    x = Random.Range(-1f, 1f) * currentMagnitude * explosiveDamper;
                    y = Random.Range(-1f, 1f) * currentMagnitude * explosiveDamper;
                    break;
                case ShakeStyle.SmoothSineWave:
                    x = Mathf.Sin(elapsed * speed) * currentMagnitude * damper;
                    y = Mathf.Cos(elapsed * speed) * (currentMagnitude * 0.5f) * damper;
                    break;
                case ShakeStyle.SharpDiagonal:
                    float diag = Random.Range(-1f, 1f) * currentMagnitude * damper;
                    x = diag;
                    y = diag;
                    break;
                case ShakeStyle.RotationalWiggle:
                    zRot = Mathf.Sin(elapsed * speed) * (currentMagnitude * 0.5f) * damper;
                    break;
                case ShakeStyle.OrbitalCircle:
                    x = Mathf.Sin(elapsed * speed) * currentMagnitude;
                    y = Mathf.Cos(elapsed * speed) * currentMagnitude;
                    break;
                case ShakeStyle.DoubleThump:
                    float thumpWave = Mathf.Sin(elapsed * speed);
                    y = -Mathf.Abs(thumpWave) * currentMagnitude * damper;
                    break;
                case ShakeStyle.JerkAndReturn:
                    x = Mathf.Lerp(currentMagnitude, 0f, percentComplete);
                    y = Mathf.Sin(elapsed * speed) * (currentMagnitude * 0.3f) * damper;
                    break;
            }

            // 🔴 اعمال لرزش به تک‌تک آبجکت‌های داخل آرایه
            for (int i = 0; i < targetUIs.Length; i++)
            {
                if (targetUIs[i] != null)
                {
                    targetUIs[i].localPosition = new Vector3(originalPositions[i].x + x, originalPositions[i].y + y, originalPositions[i].z);
                    targetUIs[i].localRotation = originalRotations[i] * Quaternion.Euler(0f, 0f, zRot);
                }
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        // 🔴 برگرداندن تک‌تک آبجکت‌ها به جایگاه و چرخش دقیق اولیه‌شان
        for (int i = 0; i < targetUIs.Length; i++)
        {
            if (targetUIs[i] != null)
            {
                targetUIs[i].localPosition = originalPositions[i];
                targetUIs[i].localRotation = originalRotations[i];
            }
        }
    }
}