using UnityEngine;
using TMPro;

public class ProfileBadgeSlot : MonoBehaviour
{
    [Header("Badge Settings")]
    public string badgeId; // در Inspector ست کنید: Daily_1, Weekly_2, Monthly_1 و...

    [Header("UI References")]
    public TextMeshProUGUI multiplierText; // متنی که مینویسه x2

    public void Setup(int count)
    {
        gameObject.SetActive(true); // روشن کردن اسلات

        if (count > 1)
        {
            multiplierText.gameObject.SetActive(true);
            multiplierText.text = "x" + count;
        }
        else
        {
            multiplierText.gameObject.SetActive(false); // مخفی کردن x اگر فقط 1 بار گرفته
        }
    }
}