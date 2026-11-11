using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class GoToStoreButton : MonoBehaviour
{
    [Header("Optional Settings")]
    [Tooltip("اگر می‌خواهید با باز شدن فروشگاه، این پنل بسته شود آن را اینجا قرار دهید")]
    [SerializeField] private GameObject currentPanelToClose;

    private void Start()
    {
        Button btn = GetComponent<Button>();
        btn.onClick.AddListener(NavigateToStore);
    }

    public void NavigateToStore()
    {
        // ۱. باز کردن فروشگاه از طریق فوتر
        if (FooterMenu.Instance != null)
        {
            FooterMenu.Instance.OnShopClicked();
        }
        else
        {
            GameLog.LogWarning("[GoToStoreButton] FooterMenu.Instance is null!");
        }

        // ۲. بستن پنل فعلی با انیمیشن (اگر تنظیم شده باشد)
        if (currentPanelToClose != null)
        {
            AutoPanelAnimator animator = currentPanelToClose.GetComponent<AutoPanelAnimator>();
            if (animator != null)
            {
                animator.ClosePanel();
            }
            else
            {
                currentPanelToClose.SetActive(false);
            }
        }
    }
}