using UnityEngine;
using System.Collections.Generic;

public class GlobalSwipeDetector : MonoBehaviour
{
    [Header("Settings")]
    public float swipeThreshold = 100f;

    [Header("References")]
    public FooterMenu footerMenu;

    [Header("Blocking Panels")]
    [Tooltip("وقتی هر کدام از این پنل‌ها فعال باشند، سوایپ کار نخواهد کرد")]
    public List<GameObject> blockingPanels;

    private Vector2 touchStartPosition;
    private bool isSwiping = false;

    void Update()
    {
        // چک می‌کنیم آیا هیچ‌کدام از پنل‌های مسدودکننده فعال هستند یا نه
        if (IsAnyBlockingPanelActive())
        {
            isSwiping = false; // ریست کردن وضعیت در صورت باز شدن ناگهانی پنل
            return; // خروج از آپدیت و نادیده گرفتن ورودی‌ها
        }

        // برای اندروید و موس هر دو کار می‌کنه
        if (Input.GetMouseButtonDown(0))
        {
            touchStartPosition = Input.mousePosition;
            isSwiping = true;
        }

        if (Input.GetMouseButtonUp(0) && isSwiping)
        {
            isSwiping = false;
            Vector2 touchEndPosition = Input.mousePosition;
            Vector2 swipeDelta = touchEndPosition - touchStartPosition;

            if (Mathf.Abs(swipeDelta.x) > swipeThreshold)
            {
                if (swipeDelta.x > 0)
                {
                    // Swipe به راست
                    footerMenu?.SwipeToPrevious();
                }
                else
                {
                    // Swipe به چپ
                    footerMenu?.SwipeToNext();
                }
            }
        }
    }

    // متد کمکی برای بررسی وضعیت پنل‌ها
    private bool IsAnyBlockingPanelActive()
    {
        foreach (GameObject panel in blockingPanels)
        {
            // اگر پنل وجود داشت و فعال بود، مقدار true برمی‌گرداند
            if (panel != null && panel.activeInHierarchy)
            {
                return true;
            }
        }
        return false;
    }
}