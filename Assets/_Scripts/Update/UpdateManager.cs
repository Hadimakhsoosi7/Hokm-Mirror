using UnityEngine;
using Tetra; // فضای نام تترا

public class UpdateManager : MonoBehaviour
{
    [Header("UI Panels")]
    public GameObject forceUpdatePanel;
    public GameObject optionalUpdatePanel;

    void Start()
    {
        // پنل‌ها را در ابتدا خاموش می‌کنیم
        forceUpdatePanel.SetActive(false);
        optionalUpdatePanel.SetActive(false);

        // متصل کردن ایونت‌های تترا
        TetraServer.OnForceUpdate += HandleForceUpdate;
        TetraServer.OnLoginToServer += CheckForOptionalUpdate;
    }

    private void HandleForceUpdate()
    {
        // اگر آپدیت اجباری بود، پنل اجباری روشن شود
        // و اگر پنل اختیاری روشن است، خاموش شود
        optionalUpdatePanel.SetActive(false);
        forceUpdatePanel.SetActive(true);
    }

    private void CheckForOptionalUpdate()
    {
        // بعد از لاگین موفق چک می‌کنیم آیا آپدیتی هست؟
        // دقت کنید اگر آپدیت اجباری باشد، رویداد OnForceUpdate خودش فراخوانی می‌شود
        // پس اینجا فقط برای حالت اختیاری چک می‌کنیم
        if (TetraServer.IsUpdateAvailable && !forceUpdatePanel.activeSelf)
        {
            optionalUpdatePanel.SetActive(true);

            // اگر خواستید ورژن جدید را به کاربر نشان دهید:
            // Debug.Log("New version available: " + TetraServer.LastVersionAvailable);
        }
    }

    void OnDestroy()
    {
        // جلوگیری از نشت حافظه (Memory Leak)
        TetraServer.OnForceUpdate -= HandleForceUpdate;
        TetraServer.OnLoginToServer -= CheckForOptionalUpdate;
    }
}