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

    [Header("Result States")]
    [Tooltip("اختیاری است؛ اگر خالی باشد آبجکت Successful خودکار پیدا می‌شود.")]
    [SerializeField] private GameObject successfulObject;
    [Tooltip("اختیاری است؛ اگر خالی باشد آبجکت NotSuccessful خودکار پیدا می‌شود.")]
    [SerializeField] private GameObject notSuccessfulObject;
    [Tooltip("متن داخل NotSuccessful؛ در صورت خالی بودن خودکار پیدا می‌شود.")]
    [SerializeField] private RTLTextMeshPro notSuccessfulText;

    private string currentTargetId;
    private int selectedPackageId = 1;

    private int[] packageCosts = new int[3];
    private int currentRemainingQuota = 0; 

    private AutoPanelAnimator mainPanelAnimator;
    private AutoPanelAnimator successPanelAnimator;

    private void Awake()
    {
        Instance = this;

        if (mainPanel != null) mainPanelAnimator = mainPanel.GetComponent<AutoPanelAnimator>();
        if (successPanel != null) successPanelAnimator = successPanel.GetComponent<AutoPanelAnimator>();

        if (successPanel != null)
        {
            if (successfulObject == null)
            {
                Transform successfulTransform = FindDescendant(successPanel.transform, "Successful");
                if (successfulTransform != null) successfulObject = successfulTransform.gameObject;
            }

            if (notSuccessfulObject == null)
            {
                Transform notSuccessfulTransform = FindDescendant(successPanel.transform, "NotSuccessful");
                if (notSuccessfulTransform != null) notSuccessfulObject = notSuccessfulTransform.gameObject;
            }

            if (notSuccessfulText == null && notSuccessfulObject != null)
                notSuccessfulText = notSuccessfulObject.GetComponentInChildren<RTLTextMeshPro>(true);
        }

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

        int requiredLevel = ProgressManager.UsesAccountProgression ? ProgressManager.CoinDonationLevel : REQUIRED_LEVEL;
        if (levelLockController != null)
        {
            bool hasLevel = levelLockController.CanAccess(requiredLevel);
            if (!hasLevel)
            {
                return;
            }
        }
        else
        {
            GameLog.LogWarning("LevelLockController is not assigned in DonationPanelUI!");
            if (ProgressManager.UsesAccountProgression && ProgressManager.CurrentLevel < requiredLevel) return;
        }

        currentTargetId = targetAccountId;

        // Close only after access is granted, so a level-locked donation keeps
        // the profile visible. Do not leave its closing animation above this modal.
        if (ProfilePanelUI.Instance != null) ProfilePanelUI.Instance.CloseImmediately();

        if (successPanel.activeSelf) successPanel.SetActive(false);

        SetResultState(true);

        AutoPanelAnimator.OpenPopup(mainPanel);
        mainPanel.transform.SetAsLastSibling();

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
                ShowResultPanel(remainingQuota, true);
            },
            onError: (errorCode, errorMessage, remainingRecipientQuota) =>
            {
                Debug.LogError("Donate Error: " + errorMessage);

                if (errorCode == DonationManager.RecipientDailyLimitReachedErrorCode)
                {
                    ShowRecipientLimitResult(remainingRecipientQuota);
                }
                else
                {
                    // برای خطاهای قابل تلاش مجدد، دکمه دوباره فعال می‌شود.
                    UpdateButtonState();
                }
            }
        );
    }

    private void ShowRecipientLimitResult(int remainingRecipientQuota)
    {
        remainingRecipientQuota = Mathf.Max(0, remainingRecipientQuota);

        if (notSuccessfulText != null)
        {
            notSuccessfulText.text =
                $"مقدار انتخاب‌شده بیشتر از سهمیه دریافت امروز این کاربر است.\n" +
                $"او امروز فقط می‌ تواند {remainingRecipientQuota:N0} سکه دیگر دریافت کند.";
        }

        ShowResultPanel(0, false);
    }

    private void ShowResultPanel(int remainingQuota, bool isSuccessful)
    {
        if (mainPanel.activeSelf)
        {
            if (mainPanelAnimator != null) mainPanelAnimator.ClosePanel();
            else mainPanel.SetActive(false);
        }

        SetResultState(isSuccessful);

        if (isSuccessful && successQuotaText != null)
            successQuotaText.text = remainingQuota.ToString("N0");

        AutoPanelAnimator.OpenPopup(successPanel);
    }

    private void SetResultState(bool isSuccessful)
    {
        if (successfulObject != null) successfulObject.SetActive(isSuccessful);
        if (notSuccessfulObject != null) notSuccessfulObject.SetActive(!isSuccessful);
    }

    private static Transform FindDescendant(Transform parent, string objectName)
    {
        if (parent == null) return null;

        foreach (Transform child in parent)
        {
            if (child.name == objectName) return child;

            Transform nested = FindDescendant(child, objectName);
            if (nested != null) return nested;
        }

        return null;
    }

    private void CloseAll()
    {
        if (mainPanel.activeSelf)
        {
            if (mainPanelAnimator != null) mainPanelAnimator.ClosePanel();
            else AutoPanelAnimator.ClosePopup(mainPanel);
        }

        if (successPanel.activeSelf)
        {
            if (successPanelAnimator != null) successPanelAnimator.ClosePanel();
            else AutoPanelAnimator.ClosePopup(successPanel);
        }
    }
}
