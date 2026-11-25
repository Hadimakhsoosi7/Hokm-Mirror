using System.Collections;
using UnityEngine;

public class FirstTimeAvatarPopup : MonoBehaviour
{
    [SerializeField] private GameObject editProfilePanel;

    private IEnumerator Start()
    {
        var announcement = FindFirstObjectByType<AnnouncementUI>();
        var offer = FindFirstObjectByType<SpecialOfferUI>();
        var dailyReward = FindFirstObjectByType<DailyRewardUI>();

        while (announcement != null && (!announcement.IsStartupResolved || announcement.IsPanelVisible))
            yield return null;
        while (offer != null && (!offer.IsStartupResolved || offer.IsPanelVisible))
            yield return null;

        if (dailyReward != null && DailyRewardManager.Instance != null)
            DailyRewardManager.Instance.Initialize();
        float dailyDeadline = Time.realtimeSinceStartup + 90f;
        while (dailyReward != null && DailyRewardManager.Instance != null &&
               !DailyRewardManager.Instance.IsInitialized && Time.realtimeSinceStartup < dailyDeadline)
            yield return null;
        if (dailyReward != null && DailyRewardManager.Instance != null &&
            DailyRewardManager.Instance.IsInitialized)
        {
            dailyReward.TryAutoOpen();
            while (dailyReward.IsPanelVisible) yield return null;
        }

        if (PlayerPrefs.GetInt(PrefsKeys.IsFirstMatchEverPlayed, 0) == 0 &&
            PlayerPrefs.GetInt(PrefsKeys.HasShownFirstAvatar, 0) == 0 && editProfilePanel != null)
        {
            AutoPanelAnimator.OpenPopup(editProfilePanel);
            PlayerPrefs.SetInt(PrefsKeys.HasShownFirstAvatar, 1);
            PlayerPrefs.Save();
        }
    }
}
