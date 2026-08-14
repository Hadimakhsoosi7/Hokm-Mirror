using UMI;
using UnityEngine;

public class UMIKeyboardHandler : MonoBehaviour
{
    [Header("Core References")]
    [Tooltip("کامپوننت Canvas اصلی بازی که UI داخل آن قرار دارد")]
    public RectTransform CanvasRect;

    [Header("Elements to Move")]
    [Tooltip("لیست فیلدها یا پنل‌هایی که می‌خواهید با باز شدن کیبورد بالا بروند")]
    public RectTransform[] ElementsToMove;

    // آرایه‌ای برای ذخیره موقعیت اولیه هر المان
    private float[] _defaultYPositions;

    void Awake()
    {
        // ۱. مقداردهی اولیه پکیج (ضروری)
        MobileInput.Init();

        // ۲. ذخیره موقعیت Y اولیه تمام المان‌ها تا بعد از بسته شدن کیبورد به سر جایشان برگردند
        _defaultYPositions = new float[ElementsToMove.Length];
        for (int i = 0; i < ElementsToMove.Length; i++)
        {
            if (ElementsToMove[i] != null)
            {
                _defaultYPositions[i] = ElementsToMove[i].anchoredPosition.y;
            }
        }

        // ۳. ثبت‌نام در رویداد کیبورد
        MobileInput.OnKeyboardAction += OnKeyboardAction;
    }

    void OnDestroy()
    {
        // لغو ثبت‌نام برای جلوگیری از ارور و نشت حافظه
        MobileInput.OnKeyboardAction -= OnKeyboardAction;
    }

    private void OnKeyboardAction(bool isShow, int nativeHeight)
    {
        if (CanvasRect == null || ElementsToMove.Length == 0) return;

        if (isShow)
        {
            // فرمول اختصاصی UMI برای تبدیل ارتفاع واقعی کیبورد به مقیاس یونیتی
            float ratio = (float)Screen.height / CanvasRect.sizeDelta.y / MobileInput.GetScreenScale();
            float keyboardHeight = nativeHeight / ratio;

#if UNITY_IOS
            // اصلاح مقیاس مخصوص دستگاه‌های iOS (طبق داکیومنت پکیج)
            float scale = MobileInput.GetScreenScale();
            if (scale >= 3f)
            {
                keyboardHeight *= 2.8f / scale;
            }
#endif

            // بالا بردن تمام المان‌های لیست به اندازه ارتفاع کیبورد
            for (int i = 0; i < ElementsToMove.Length; i++)
            {
                if (ElementsToMove[i] != null)
                {
                    ElementsToMove[i].anchoredPosition = new Vector2(
                        ElementsToMove[i].anchoredPosition.x,
                        _defaultYPositions[i] + keyboardHeight
                    );
                }
            }
        }
        else
        {
            // برگرداندن تمام المان‌ها به موقعیت اولیه هنگام بسته شدن کیبورد
            for (int i = 0; i < ElementsToMove.Length; i++)
            {
                if (ElementsToMove[i] != null)
                {
                    ElementsToMove[i].anchoredPosition = new Vector2(
                        ElementsToMove[i].anchoredPosition.x,
                        _defaultYPositions[i]
                    );
                }
            }
        }
    }
}