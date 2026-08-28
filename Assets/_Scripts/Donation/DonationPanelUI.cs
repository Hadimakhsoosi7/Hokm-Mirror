using UnityEngine;
using UnityEngine.UI;
using RTLTMPro;
using System;
using Newtonsoft.Json.Linq;

public class DonationPanelUI : MonoBehaviour
{
    public static DonationPanelUI Instance;

    [Header("Main Panel")]
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private RTLTextMeshPro balanceText;
    [SerializeField] private RTLTextMeshPro remainingQuotaText;
    [SerializeField] private Button btnDonate;
    [SerializeField] private Button btnCloseMain;

    [Header("Packages")]
    [SerializeField] private Button[] packageButtons;       // 3 دکمه بسته‌ها
    [SerializeField] private GameObject[] darkOverlays;     // هاله تاریک روی بسته‌های انتخاب نشده
    [SerializeField] private RTLTextMeshPro[] packageTexts; // متن تعداد سکه روی هر بسته

    [Header("Success Panel")]
    [SerializeField] private GameObject successPanel;
    [SerializeField] private RTLTextMeshPro successQuotaText;
    [SerializeField] private Button btnCloseSuccess;

    private string currentTargetId;
    private int selectedPackageId = 1; // پیش‌فرض روی 1 تنظیم شد

    // 🟢 اضافه شدن متغیرهای انیماتور
    private AutoPanelAnimator mainPanelAnimator;
    private AutoPanelAnimator successPanelAnimator;

    private void Awake()
    {
        Instance = this;

        // 🟢 گرفتن کامپوننت انیماتور از پنل‌ها
        if (mainPanel != null) mainPanelAnimator = mainPanel.GetComponent<AutoPanelAnimator>();
        if (successPanel != null) successPanelAnimator = successPanel.GetComponent<AutoPanelAnimator>();

        btnCloseMain.onClick.AddListener(CloseAll);
        btnCloseSuccess.onClick.AddListener(CloseAll);
        btnDonate.onClick.AddListener(OnDonateClicked);

        for (int i = 0; i < packageButtons.Length; i++)
        {
            int index = i; // جلوگیری از مشکل Closure
            packageButtons[i].onClick.AddListener(() => SelectPackage(index + 1));
        }
    }

    public void OpenPanel(string targetAccountId)
    {
        if (string.IsNullOrEmpty(targetAccountId)) return;

        currentTargetId = targetAccountId;

        // غیرفعال کردن سریع پنل موفقیت در صورت باز بودن
        if (successPanel.activeSelf) successPanel.SetActive(false);

        mainPanel.SetActive(true); // انیمیشن باز شدن به صورت خودکار با OnEnable اجرا می‌شود

        // انتخاب بسته اول (100 سکه‌ای) به عنوان پیش‌فرض
        SelectPackage(1);

        // مقداردهی موقت تا لود شدن از سرور
        balanceText.text = "...";
        remainingQuotaText.text = "...";

        DonationManager.GetDonationInfo(
            onSuccess: (json) =>
            {
                balanceText.text = json["CurrentCoin"].ToObject<int>().ToString("N0");
                remainingQuotaText.text = json["RemainingQuota"].ToObject<int>().ToString("N0");

                packageTexts[0].text = json["Pkg1_Amount"].ToObject<int>().ToString();
                packageTexts[1].text = json["Pkg2_Amount"].ToObject<int>().ToString();
                packageTexts[2].text = json["Pkg3_Amount"].ToObject<int>().ToString();
            },
            onError: (error) =>
            {
                Debug.LogError(error);
                CloseAll();
            }
        );
    }

    private void SelectPackage(int packageId)
    {
        selectedPackageId = packageId;

        for (int i = 0; i < darkOverlays.Length; i++)
        {
            if (packageId == -1)
            {
                darkOverlays[i].SetActive(false);
            }
            else
            {
                darkOverlays[i].SetActive((i + 1) != packageId);
            }
        }

        btnDonate.interactable = (packageId != -1);
    }

    private void OnDonateClicked()
    {
        if (selectedPackageId == -1 || string.IsNullOrEmpty(currentTargetId)) return;

        btnDonate.interactable = false;

        DonationManager.SendCoin(currentTargetId, selectedPackageId,
            onSuccess: (newBalance, remainingQuota) =>
            {
                // 🟢 بسته شدن پنل اصلی با انیمیشن
                if (mainPanelAnimator != null) mainPanelAnimator.ClosePanel();
                else mainPanel.SetActive(false);

                // باز شدن پنل موفقیت (انیمیشن با OnEnable اجرا می‌شود)
                successPanel.SetActive(true);

                successQuotaText.text = remainingQuota.ToString("N0");
            },
            onError: (error) =>
            {
                Debug.LogError("Donate Error: " + error);
                btnDonate.interactable = true;
            }
        );
    }

    private void CloseAll()
    {
        // 🟢 بررسی و بستن هر پنلی که باز است با انیمیشن مخصوص خودش
        if (mainPanel.activeSelf)
        {
            if (mainPanelAnimator != null) mainPanelAnimator.ClosePanel();
            else mainPanel.SetActive(false);
        }

        if (successPanel.activeSelf)
        {
            if (successPanelAnimator != null) successPanelAnimator.ClosePanel();
            else successPanel.SetActive(false);
        }
    }
}