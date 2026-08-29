using UnityEngine;
using UnityEngine.UI;
using RTLTMPro;
using System;
using Newtonsoft.Json.Linq;

public class DonationPanelUI : MonoBehaviour
{
    public static DonationPanelUI Instance;

    [Header("Level Requirements")]
    [SerializeField] private ComingSoonController levelLockController;
    private const int REQUIRED_LEVEL = 3;

    [Header("Main Panel")]
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private RTLTextMeshPro balanceText;
    [SerializeField] private RTLTextMeshPro remainingQuotaText;
    [SerializeField] private Button btnDonate;
    [SerializeField] private Button btnCloseMain;

    [Header("Packages")]
    [SerializeField] private Button[] packageButtons;
    [SerializeField] private GameObject[] darkOverlays;
    [SerializeField] private RTLTextMeshPro[] packageTexts;

    [Header("Success Panel")]
    [SerializeField] private GameObject successPanel;
    [SerializeField] private RTLTextMeshPro successQuotaText;
    [SerializeField] private Button btnCloseSuccess;

    private string currentTargetId;
    private int selectedPackageId = 1;

    private int[] packageCosts = new int[3];
    private int currentRemainingQuota = 0; // 🟢 متغیر جدید برای نگهداری اعتبار روزانه

    private AutoPanelAnimator mainPanelAnimator;
    private AutoPanelAnimator successPanelAnimator;

    private void Awake()
    {
        Instance = this;

        if (mainPanel != null) mainPanelAnimator = mainPanel.GetComponent<AutoPanelAnimator>();
        if (successPanel != null) successPanelAnimator = successPanel.GetComponent<AutoPanelAnimator>();

        btnCloseMain.onClick.AddListener(CloseAll);
        btnCloseSuccess.onClick.AddListener(CloseAll);
        btnDonate.onClick.AddListener(OnDonateClicked);

        for (int i = 0; i < packageButtons.Length; i++)
        {
            int index = i;
            packageButtons[i].onClick.AddListener(() => SelectPackage(index + 1));
        }
    }

    public void OpenPanel(string targetAccountId)
    {
        if (string.IsNullOrEmpty(targetAccountId)) return;

        if (levelLockController != null)
        {
            bool hasLevel = levelLockController.CanAccess(REQUIRED_LEVEL);
            if (!hasLevel)
            {
                return;
            }
        }
        else
        {
            Debug.LogWarning("LevelLockController is not assigned in DonationPanelUI!");
        }

        currentTargetId = targetAccountId;

        if (successPanel.activeSelf) successPanel.SetActive(false);

        mainPanel.SetActive(true);

        btnDonate.interactable = false;
        balanceText.text = "...";
        remainingQuotaText.text = "...";

        DonationManager.GetDonationInfo(
            onSuccess: (json) =>
            {
                balanceText.text = json["CurrentCoin"].ToObject<int>().ToString("N0");
                currentRemainingQuota = json["RemainingQuota"].ToObject<int>();
                remainingQuotaText.text = currentRemainingQuota.ToString("N0");

                packageCosts[0] = json["Pkg1_Amount"].ToObject<int>();
                packageCosts[1] = json["Pkg2_Amount"].ToObject<int>();
                packageCosts[2] = json["Pkg3_Amount"].ToObject<int>();

                packageTexts[0].text = packageCosts[0].ToString();
                packageTexts[1].text = packageCosts[1].ToString();
                packageTexts[2].text = packageCosts[2].ToString();

                SelectPackage(1);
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
                darkOverlays[i].SetActive(false);
            else
                darkOverlays[i].SetActive((i + 1) != packageId);
        }

        // 🟢 آپدیت وضعیت دکمه اهدا بر اساس اعتبار روزانه
        UpdateButtonState();
    }

    // 🟢 متد جدید برای بررسی اینکه آیا کاربر اعتبار روزانه کافی دارد یا خیر
    private void UpdateButtonState()
    {
        // اگر هنوز دیتای بسته‌ها از سرور نیامده، دکمه خاموش بماند
        if (selectedPackageId == -1 || packageCosts[0] == 0)
        {
            btnDonate.interactable = false;
            return;
        }

        int requiredCoins = packageCosts[selectedPackageId - 1];

        // اگر اعتبار باقی‌مانده بیشتر یا مساوی مقدار بسته باشد دکمه روشن می‌شود، در غیر این صورت خاموش می‌ماند
        btnDonate.interactable = (currentRemainingQuota >= requiredCoins);
    }

    private void OnDonateClicked()
    {
        if (selectedPackageId == -1 || string.IsNullOrEmpty(currentTargetId)) return;

        int requiredCoins = packageCosts[selectedPackageId - 1];

        if (CurrencyManager.HasEnoughCoin(requiredCoins))
        {
            ExecuteDonation();
        }
        else
        {
            if (NotEnoughCurrencyManager.Instance != null)
            {
                NotEnoughCurrencyManager.Instance.HandleCoinShortage(requiredCoins,
                    onPayWithCashConfirmed: (cashCost) =>
                    {
                        CurrencyManager.ExchangeCashForCoin(cashCost,
                            onSuccess: () =>
                            {
                                balanceText.text = CurrencyManager.Coin.ToString("N0");
                                ExecuteDonation();
                            },
                            onError: (errorMsg) =>
                            {
                                Debug.LogError("Exchange Error: " + errorMsg);
                            });
                    },
                    onGoToStoreClicked: () =>
                    {
                        CloseAll();
                    });
            }
        }
    }

    private void ExecuteDonation()
    {
        btnDonate.interactable = false;

        DonationManager.SendCoin(currentTargetId, selectedPackageId,
            onSuccess: (newBalance, remainingQuota) =>
            {
                if (mainPanelAnimator != null) mainPanelAnimator.ClosePanel();
                else mainPanel.SetActive(false);

                successPanel.SetActive(true);
                successQuotaText.text = remainingQuota.ToString("N0");
            },
            onError: (error) =>
            {
                Debug.LogError("Donate Error: " + error);
                // اگر ارور داد وضعیت دکمه دوباره چک شود
                UpdateButtonState();
            }
        );
    }

    private void CloseAll()
    {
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