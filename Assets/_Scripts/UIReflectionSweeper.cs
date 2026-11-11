using UnityEngine;

public class UIReflectionSweeper : MonoBehaviour
{
    [Header("Target Object")]
    [Tooltip("آبجکت رفلکشن (فرزند) را اینجا بکشید")]
    public RectTransform reflectionObject;

    [Header("Movement Settings")]
    [Tooltip("نقطه شروع (مختصات X محلی سمت راست)")]
    public float startPositionX = 200f;

    [Tooltip("نقطه پایان (مختصات X محلی سمت چپ)")]
    public float endPositionX = -200f;

    [Tooltip("سرعت حرکت بر اساس پیکسل بر ثانیه")]
    public float speed = 300f;

    [Header("Loop Settings")]
    [Tooltip("آیا انیمیشن تکرار شود؟")]
    public bool loop = true;

    [Tooltip("میزان وقفه (بر حسب ثانیه) قبل از شروع مجدد رفلکشن")]
    public float delayBetweenLoops = 1.5f;

    // متغیرهای داخلی برای مدیریت وضعیت
    private bool isWaiting;
    private float waitTimer;
    private Vector2 currentPos;

    void Start()
    {
        if (reflectionObject == null)
        {
            GameLog.LogWarning("Reflection Object is not assigned!");
            enabled = false;
            return;
        }

        // کش کردن پوزیشن اولیه و قرار دادن آبجکت در نقطه شروع
        currentPos = reflectionObject.anchoredPosition;
        ResetToStart();
    }

    void Update()
    {
        if (isWaiting)
        {
            waitTimer += Time.deltaTime;
            if (waitTimer >= delayBetweenLoops)
            {
                isWaiting = false;
                ResetToStart();
            }
            return;
        }

        // جابجایی به سمت چپ (کاهش مقدار X)
        currentPos.x -= speed * Time.deltaTime;
        reflectionObject.anchoredPosition = currentPos;

        // بررسی اینکه آیا به نقطه پایان رسیده است یا خیر
        if (currentPos.x <= endPositionX)
        {
            if (loop)
            {
                isWaiting = true;
                waitTimer = 0f; // شروع تایمر وقفه
            }
            else
            {
                enabled = false; // غیرفعال کردن اسکریپت در صورت عدم نیاز به تکرار
            }
        }
    }

    // تابعی برای برگرداندن آبجکت به نقطه شروع
    private void ResetToStart()
    {
        currentPos.x = startPositionX;
        reflectionObject.anchoredPosition = currentPos;
    }
}
