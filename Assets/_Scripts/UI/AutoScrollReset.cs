using UnityEngine;
using UnityEngine.UI;
using System.Collections;

[RequireComponent(typeof(ScrollRect))]
public class AutoScrollReset : MonoBehaviour
{
    private ScrollRect scrollRect;

    private void Awake()
    {
        scrollRect = GetComponent<ScrollRect>();
    }

    private void OnEnable()
    {
        // اجرای کوروتین به جای فراخوانی مستقیم
        StartCoroutine(ResetScrollCoroutine());
    }

    public void ResetScrollToTop()
    {
        // چک می‌کنیم که گیم‌ابجکت فعال باشه تا کوروتین بتونه اجرا بشه
        if (scrollRect != null && gameObject.activeInHierarchy)
        {
            StartCoroutine(ResetScrollCoroutine());
        }
    }

    private IEnumerator ResetScrollCoroutine()
    {
        // یک فریم صبر می‌کنیم تا یونیتی چیدمان (Layout) را آپدیت کند
        yield return new WaitForEndOfFrame();

        if (scrollRect != null)
        {
            scrollRect.verticalNormalizedPosition = 1f;
        }
    }
}