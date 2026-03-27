using UnityEngine;
using UnityEngine.UI;

public class DailyRewardDayUI : MonoBehaviour
{
    [SerializeField] private Image dayImage;

    [Header("Sprites")]
    [SerializeField] private Sprite lockedSprite;
    [SerializeField] private Sprite currentSprite;
    [SerializeField] private Sprite claimedSprite;

    public void Setup(DailyRewardManager.DayStatus status)
    {
        dayImage.sprite = status switch
        {
            DailyRewardManager.DayStatus.Claimed => claimedSprite,
            DailyRewardManager.DayStatus.Current => currentSprite,
            _ => lockedSprite
        };
    }
}
