using UnityEngine;

public class DailyRewardDayUI : MonoBehaviour
{
    [SerializeField] private GameObject lockIcon;
    [SerializeField] private GameObject claimedIcon; // اضافه شدن آیکون دریافت شده

    public void Setup(DailyRewardManager.DayStatus status)
    {
        // حالت پیش‌فرض: هر دو غیرفعال (برای روز جاری که هنوز دریافت نشده)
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

        // اعمال تغییرات روی گیم‌ابجکت‌ها
        if (lockIcon != null) lockIcon.SetActive(isLocked);
        if (claimedIcon != null) claimedIcon.SetActive(isClaimed);
    }
}