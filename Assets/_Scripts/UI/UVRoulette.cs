using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class UVRoulette : MonoBehaviour
{
    [Header("UI References")]
    public RawImage spinningStrip;    // همون عکسی که تار کردیم
    public Image finalAvatarImage;    // عکس شفاف و نهایی

    [Header("Settings")]
    public float maxSpeed = 3f;       // سرعت چرخش
    public float brakeDuration = 1.5f; // زمان ترمز گرفتن

    private float currentSpeed;
    private bool isSpinning;
    private Coroutine spinCoroutine;

    // این متد برای شروع چرخشه
    public void StartSpinning()
    {
        if (isSpinning) return;
        if (spinCoroutine != null) StopCoroutine(spinCoroutine);

        isSpinning = true;
        currentSpeed = maxSpeed;

        spinningStrip.gameObject.SetActive(true);
        finalAvatarImage.gameObject.SetActive(false);
    }

    // این متد رو وقتی سرور حریف رو پیدا کرد صدا می‌زنیم
    public void StopAtAvatar(Sprite finalSprite)
    {
        if (!gameObject.activeInHierarchy) return;
        spinCoroutine = StartCoroutine(BrakeRoutine(finalSprite));
    }

    public void ResetSlot(Sprite defaultSprite)
    {
        isSpinning = false;
        if (spinCoroutine != null) StopCoroutine(spinCoroutine);

        finalAvatarImage.sprite = defaultSprite;
        finalAvatarImage.gameObject.SetActive(true);
        spinningStrip.gameObject.SetActive(false);
    }

    void Update()
    {
        // حرکت دادن عکس تار شده به صورت بی‌نهایت
        if (isSpinning)
        {
            Rect uv = spinningStrip.uvRect;
            uv.y -= currentSpeed * Time.deltaTime; // حرکت به سمت پایین
            spinningStrip.uvRect = uv;
        }
    }

    private IEnumerator BrakeRoutine(Sprite finalSprite)
    {
        float elapsedTime = 0f;
        float startSpeed = currentSpeed;

        // ترمز نرم (Easing)
        while (elapsedTime < brakeDuration)
        {
            elapsedTime += Time.deltaTime;
            currentSpeed = Mathf.Lerp(startSpeed, 0f, elapsedTime / brakeDuration);
            yield return null;
        }

        currentSpeed = 0f;
        isSpinning = false;

        // نمایش آواتار اصلی و مخفی کردن نوار متحرک
        finalAvatarImage.sprite = finalSprite;
        finalAvatarImage.gameObject.SetActive(true);
        spinningStrip.gameObject.SetActive(false);
    }
}