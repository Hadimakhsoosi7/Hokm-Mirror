using UnityEngine;
using UnityEngine.UI;

public class UIFlipbook : MonoBehaviour
{
    public Sprite[] frames;
    public float fps = 10f;
    public bool playOnEnable = true;
    public float delayBeforeHide = 0.5f; // زمان مکث روی فریم آخر قبل از محو شدن (قابل تنظیم در ادیتور)

    private Image img;
    private int index = 0;
    private float timer = 0f;
    private bool playing = false;

    // متغیرهای مدیریت تاخیر خاموش شدن
    private bool waitingToHide = false;
    private float hideTimer = 0f;

    void Awake()
    {
        img = GetComponent<Image>();
    }

    void OnEnable()
    {
        if (playOnEnable)
            PlayFromStart();
    }

    public void PlayFromStart()
    {
        if (frames == null || frames.Length == 0 || img == null)
            return;

        // ریست کردن تمام متغیرها برای جلوگیری از تداخل اجراهای پشت سر هم
        index = 0;
        timer = 0f;
        playing = true;
        waitingToHide = false;
        hideTimer = 0f;

        img.sprite = frames[0];
    }

    void Update()
    {
        // ۱. اگر انیمیشن تمام شده و فقط منتظریم زمان بگذره تا خاموش بشه
        if (waitingToHide)
        {
            hideTimer += Time.deltaTime;
            if (hideTimer >= delayBeforeHide)
            {
                waitingToHide = false; // پایان انتظار
                gameObject.SetActive(false); // محو کردن آبجکت
            }
            return;
        }

        // ۲. منطق پخش فریم‌های انیمیشن
        if (!playing || frames == null || frames.Length == 0)
            return;

        timer += Time.deltaTime;

        if (timer >= 1f / fps)
        {
            timer = 0f;
            index++;

            // اگر به فریم آخر رسیدیم
            if (index >= frames.Length)
            {
                index = frames.Length - 1;
                img.sprite = frames[index];

                playing = false; // توقف انیمیشن

                // رفتن به فاز "انتظار برای خاموش شدن"
                waitingToHide = true;
                hideTimer = 0f;

                return;
            }

            img.sprite = frames[index];
        }
    }
}