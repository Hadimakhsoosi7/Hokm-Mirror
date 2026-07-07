using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ProfileBadgeSlot : MonoBehaviour
{
    [Header("Badge Settings")]
    public string badgeId;

    [Header("UI References")]
    public Image badgeImage;
    public GameObject multiplierContainer;
    public TextMeshProUGUI multiplierText;

    [Header("Color Settings")]
    public Color lockedColor = new Color(0.3f, 0.3f, 0.3f, 1f);
    public Color unlockedColor = Color.white;

    // 🟢 متد آپدیت شده: گرفتن اسپرایت (عکس) بج به عنوان ورودی دوم
    public void Setup(int count, Sprite iconSprite)
    {
        gameObject.SetActive(true);

        // 🟢 تنظیم عکس بج روی Image
        if (badgeImage != null && iconSprite != null)
        {
            badgeImage.sprite = iconSprite;
        }

        // مدیریت ضریب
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

        // تاریک و روشن کردن عکس بج
        if (badgeImage != null)
        {
            if (count <= 0)
                badgeImage.color = lockedColor;
            else
                badgeImage.color = unlockedColor;
        }
    }
}