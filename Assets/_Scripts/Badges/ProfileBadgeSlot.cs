using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;

public class ProfileBadgeSlot : MonoBehaviour, IPointerClickHandler, IDeselectHandler
{
    [Header("Badge Settings")]
    public string badgeId;

    [Header("UI References")]
    public Image badgeImage;
    public GameObject multiplierContainer;
    public TextMeshProUGUI multiplierText;

    [Header("Info Box Settings")]
    public GameObject infoBox;
    public TextMeshProUGUI infoTitleText;

    [Header("Color Settings")]
    public Color lockedColor = new Color(0.3f, 0.3f, 0.3f, 1f);
    public Color unlockedColor = Color.white;

    private void Start()
    {
        if (infoBox != null)
        {
            infoBox.SetActive(false);
            infoBox.transform.localScale = Vector3.zero; // مقیاس اولیه برای انیمیشن
        }
    }

    public void Setup(int count, Tetra.BadgeDefinition badgeDef)
    {
        gameObject.SetActive(true);

        if (badgeDef == null) return;

        if (badgeImage != null && badgeDef.BadgeIcon != null)
        {
            badgeImage.sprite = badgeDef.BadgeIcon;
        }

        if (infoTitleText != null)
        {
            infoTitleText.text = badgeDef.DisplayName;
        }

        if (count > 1)
        {
            if (multiplierContainer != null) multiplierContainer.SetActive(true);
            multiplierText.gameObject.SetActive(true);
            multiplierText.text = "x" + count;
        }
        else
        {
            if (multiplierContainer != null) multiplierContainer.SetActive(false);
            multiplierText.gameObject.SetActive(false);
        }

        if (badgeImage != null)
        {
            if (count <= 0)
                badgeImage.color = lockedColor;
            else
                badgeImage.color = unlockedColor;
        }
    }

    // 🟢 متد باز شدن با انیمیشن
    private void OpenInfoBox()
    {
        if (infoBox == null) return;

        LeanTween.cancel(infoBox); // اگر انیمیشن قبلی در حال اجراست متوقفش کن
        infoBox.SetActive(true);
        infoBox.transform.localScale = Vector3.zero;

        // انیمیشن نرم بزرگ شدن (easeOutBack افکت فنری جذابی میده)
        LeanTween.scale(infoBox, Vector3.one, 0.25f).setEase(LeanTweenType.easeOutBack);
    }

    // 🟢 متد بسته شدن با انیمیشن
    private void CloseInfoBox()
    {
        if (infoBox == null || !infoBox.activeSelf) return;

        LeanTween.cancel(infoBox);

        // انیمیشن نرم کوچک شدن
        LeanTween.scale(infoBox, Vector3.zero, 0.15f).setEase(LeanTweenType.easeInBack).setOnComplete(() =>
        {
            infoBox.SetActive(false);
        });
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (infoBox != null)
        {
            if (infoBox.activeSelf)
            {
                // اگر باز بود، ببندش و از حالت انتخاب خارج شو
                CloseInfoBox();
                EventSystem.current.SetSelectedGameObject(null);
            }
            else
            {
                // اگر بسته بود، بازش کن و این آبجکت رو به عنوان فوکوس تنظیم کن
                OpenInfoBox();
                AnalyticsManager.Track("profile_action", new { schema_v = 2, action = "badge_view", result = "observed" });
                EventSystem.current.SetSelectedGameObject(this.gameObject);
            }
        }
    }

    public void OnDeselect(BaseEventData eventData)
    {
        // وقتی جای دیگه‌ای کلیک بشه (مثلاً روی یه بج دیگه)، این متد خودکار اجرا میشه
        CloseInfoBox();
    }
}
