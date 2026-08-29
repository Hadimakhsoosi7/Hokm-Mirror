using UnityEngine;
using RTLTMPro;
using Tetra;
using Tetra.Data;

public class GiftBadgeUI : MonoBehaviour
{
    public static GiftBadgeUI Instance;

    [SerializeField] private GameObject badgeObject; // آبجکت دایره قرمز
    [SerializeField] private RTLTextMeshPro countText; // تکست عدد داخل دایره

    private void Awake()
    {
        Instance = this;
    }

    private void OnEnable()
    {
        RefreshBadge();

        // ثبت نام برای دریافت رویداد تغییرات صندوقچه
        TetraServer.ClientFlexData["Donation"]["Inbox"].OnChange += OnInboxChanged;
    }

    private void OnDisable()
    {
        // حذف رویداد برای جلوگیری از باگ مموری لیک
        TetraServer.ClientFlexData["Donation"]["Inbox"].OnChange -= OnInboxChanged;
    }

    // این متد زمانی که سرور دیتای اینباکس را تغییر دهد خودکار صدا زده می‌شود
    private void OnInboxChanged(string key, object value, FlexData fd)
    {
        RefreshBadge();
    }

    public void RefreshBadge()
    {
        int uncollectedCount = 0;
        FlexData inboxData = TetraServer.ClientFlexData["Donation"]["Inbox"];

        if (inboxData != null)
        {
            var inboxJson = inboxData.ToJObject();
            if (inboxJson != null)
            {
                foreach (var gift in inboxJson)
                {
                    int amount = gift.Value["Amount"]?.ToObject<int>() ?? 0;
                    if (amount > 0) uncollectedCount++;
                }
            }
        }

        if (uncollectedCount > 0)
        {
            badgeObject.SetActive(true);
            if (countText != null) countText.text = uncollectedCount.ToString();
        }
        else
        {
            badgeObject.SetActive(false);
        }
    }
}