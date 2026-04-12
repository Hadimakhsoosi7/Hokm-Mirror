using UnityEngine;

public class DailyRewardDayUI : MonoBehaviour
{
    [SerializeField] private GameObject lockIcon;

    public void Setup(DailyRewardManager.DayStatus status)
    {
        bool isLocked = status == DailyRewardManager.DayStatus.Locked;
        lockIcon.SetActive(isLocked);
    }
}
