using UnityEngine;

public class GlobalSwipeDetector : MonoBehaviour
{
    [Header("Settings")]
    public float swipeThreshold = 100f;

    [Header("References")]
    public FooterMenu footerMenu;

    private Vector2 touchStartPosition;
    private bool isSwiping = false;

    void Update()
    {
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
}