using UnityEngine;
using UnityEngine.UI;

public class ScrollController : MonoBehaviour
{
    public ScrollRect targetScrollRect;

    public void SetVerticalPosition(float normalizedPosition)
    {
        if (targetScrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            targetScrollRect.verticalNormalizedPosition = Mathf.Clamp01(normalizedPosition);
        }
        else
        {
            //GameLog.LogWarning("لطفاً ScrollRect را در اسکریپت ScrollController تنظیم کنید.");
        }
    }

    public void SetHorizontalPosition(float normalizedPosition)
    {
        if (targetScrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            targetScrollRect.horizontalNormalizedPosition = Mathf.Clamp01(normalizedPosition);
        }
    }
}