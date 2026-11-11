using UnityEngine;
using UnityEngine.UI;
using Tetra;

public class RateManager : MonoBehaviour
{
    [Header("UI Panels")]
    public GameObject ratePanel;
    public GameObject thankYouPanel;
    public GameObject profileEditPanel; // اضافه شدن رفرنس پنل پروفایل

    [Header("Stars UI")]
    public Image[] starImages;
    public Sprite emptyStarSprite;
    public Sprite filledStarSprite;
    public Color FilledStarColor = Color.white;
    public Color EmptyStarColor;

    [Header("Action Buttons")]
    public Button submitButton;

    private int currentSelectedStars = 0;
    private const string RATE_TARGET_WINS_KEY = "NextRateWinTarget";

    private void Start()
    {
        GameLog.Log("[RateManager] Start: Initializing...");
        if (submitButton != null)
        {
            submitButton.interactable = false;
        }
        else
        {
            GameLog.LogWarning("[RateManager] Submit Button is not assigned in the Inspector!");
        }

        CheckAndShowRatePanel();
    }

    public void CheckAndShowRatePanel()
    {
        int totalWins = TetraServer.ProfileFlexData["Stats"]["TotalWins"].asIntDef(0);
        int targetWins = PlayerPrefs.GetInt(RATE_TARGET_WINS_KEY, 1);
        bool hasNotRated = TetraServer.RateScore == -1;

        if (totalWins >= targetWins && hasNotRated)
        {
            AutoPanelAnimator.OpenPopup(ratePanel);
        }
    }

    public void OnStarClicked(int starIndex)
    {
        currentSelectedStars = starIndex;

        if (submitButton != null)
        {
            submitButton.interactable = true;
        }

        for (int i = 0; i < starImages.Length; i++)
        {
            if (i < starIndex)
            {
                starImages[i].color = FilledStarColor;
            }
            else
            {
                starImages[i].color = EmptyStarColor;
            }
        }
    }

    public void SubmitRate()
    {
        if (currentSelectedStars == 0) return;

        TetraServer.SetRateScore(currentSelectedStars);

        // 1. بستن پنل امتیازدهی
        AutoPanelAnimator.ClosePopup(ratePanel);

        // 2. باز کردن پنل ادیت پروفایل با انیمیشن
        if (profileEditPanel != null)
        {
            AutoPanelAnimator.OpenPopup(profileEditPanel);
        }

        // 3. ادامه منطق قبلی
        if (currentSelectedStars == 5)
        {
            OpenStoreToRate();
        }
        else
        {
            if (thankYouPanel != null)
            {
                AutoPanelAnimator.OpenPopup(thankYouPanel);
            }
        }
    }

    public void CloseRatePanel()
    {
        AutoPanelAnimator.ClosePopup(ratePanel);
        int currentTarget = PlayerPrefs.GetInt(RATE_TARGET_WINS_KEY, 1);
        PlayerPrefs.SetInt(RATE_TARGET_WINS_KEY, currentTarget * 3);
        PlayerPrefs.Save();
    }

    private void OpenStoreToRate()
    {
        StoreRateHelper.OpenRatePage();
    }
}