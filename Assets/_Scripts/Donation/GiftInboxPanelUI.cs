using UnityEngine;
using UnityEngine.UI;
using RTLTMPro;
using Tetra;
using Tetra.Data;

public class GiftInboxPanelUI : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private GameObject panel;
    [SerializeField] private RTLTextMeshPro totalGiftsAmountText;
    [SerializeField] private Button btnClose;

    [Header("List Setup")]
    [SerializeField] private Transform contentContainer;
    [SerializeField] private GiftRowUI giftRowPrefab;
    [SerializeField] private AvatarDatabase avatarDatabase;

    private AutoPanelAnimator panelAnimator;

    private void Awake()
    {
        if (panel != null)
        {
            panelAnimator = panel.GetComponent<AutoPanelAnimator>();
        }

        btnClose.onClick.AddListener(ClosePanel);
    }

    public void OpenPanel()
    {
        AutoPanelAnimator.OpenPopup(panel); // انیمیشن باز شدن به صورت خودکار توسط OnEnable در AutoPanelAnimator اجرا می‌شود
        AnalyticsManager.Track("gift_action", new { schema_v = 2, action = "view", kind = "coin", result = "observed" });
        RefreshList();
    }

    private void RefreshList()
    {
        foreach (Transform child in contentContainer)
        {
            Destroy(child.gameObject);
        }

        int totalPendingCoins = 0;
        FlexData inboxData = TetraServer.ClientFlexData["Donation"]["Inbox"];

        if (inboxData != null)
        {
            var inboxJson = inboxData.ToJObject();
            if (inboxJson != null)
            {
                foreach (var gift in inboxJson)
                {
                    int amount = gift.Value["Amount"]?.ToObject<int>() ?? 0;
                    if (amount <= 0) continue;

                    string gId = gift.Key;
                    string sId = gift.Value["SenderId"]?.ToString();
                    string sName = gift.Value["SenderName"]?.ToString();
                    string sAvatar = gift.Value["SenderAvatar"]?.ToString();

                    totalPendingCoins += amount;

                    GiftRowUI row = Instantiate(giftRowPrefab, contentContainer);
                    Sprite avSprite = avatarDatabase != null ? avatarDatabase.GetSprite(sAvatar) : null;

                    row.Setup(gId, sId, sName, amount, avSprite, OnCollectGift);
                }
            }
        }

        totalGiftsAmountText.text = totalPendingCoins.ToString("N0");
    }

    private void OnCollectGift(GiftRowUI rowUI, string giftId)
    {
        Vector3 spawnPosition = rowUI.transform.position;

        DonationManager.ClaimGift(giftId,
            onSuccess: (claimedAmount) =>
            {
                if (CurrencyVFXManager.Instance != null)
                {
                    CurrencyVFXManager.Instance.PlayCurrencyVFX(
                        spawnPosition,
                        claimedAmount,
                        CurrencyVFXManager.CurrencyType.Coin,
                        CurrencyVFXManager.AnimStyle.Burst
                    );
                }

                Destroy(rowUI.gameObject);
                RefreshList();

                if (GiftBadgeUI.Instance != null) GiftBadgeUI.Instance.RefreshBadge();
            },
            onError: (errorMsg) =>
            {
                Debug.LogError(errorMsg);
            });
    }

    public void ClosePanel()
    {
        if (panelAnimator != null)
        {
            panelAnimator.ClosePanel(); // استفاده از انیمیشن برای بسته شدن
        }
        else
        {
            AutoPanelAnimator.ClosePopup(panel); // در صورتی که کامپوننت انیماتور وجود نداشت
        }
    }
}
