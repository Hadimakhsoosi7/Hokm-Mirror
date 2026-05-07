using UnityEngine;

public class DailyRewardDayUI : MonoBehaviour
{
    [SerializeField] private GameObject lockIcon;
    [SerializeField] private GameObject claimedIcon;

    public void Setup(DailyRewardManager.DayStatus status)
    {
        bool isLocked = false;
        bool isClaimed = false;

        if (status == DailyRewardManager.DayStatus.Locked)
        {
            isLocked = true;
        }
        else if (status == DailyRewardManager.DayStatus.Claimed)
        {
            isClaimed = true;
        }

        if (lockIcon != null) lockIcon.SetActive(isLocked);
        if (claimedIcon != null) claimedIcon.SetActive(isClaimed);
    }
}