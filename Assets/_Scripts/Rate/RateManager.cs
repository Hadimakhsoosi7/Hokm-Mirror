using UnityEngine;
using UnityEngine.UI;
using Tetra;

public class RateManager : MonoBehaviour
{
    [Header("UI Panels")]
    public GameObject ratePanel;
    public GameObject thankYouPanel;

    [Header("Stars UI")]
    public Image[] starImages;
    public Sprite emptyStarSprite;
    public Sprite filledStarSprite;

    [Header("Action Buttons")]
    public Button submitButton;

    private int currentSelectedStars = 0;
    private const string RATE_TARGET_WINS_KEY = "NextRateWinTarget";

    private void Start()
    {
        if (submitButton != null)
        {
            submitButton.interactable = false;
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
            ratePanel.SetActive(true);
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
                starImages[i].sprite = filledStarSprite;
            }
            else
            {
                starImages[i].sprite = emptyStarSprite;
            }
        }
    }

    public void SubmitRate()
    {
        if (currentSelectedStars == 0) return;

        TetraServer.SetRateScore(currentSelectedStars);
        ratePanel.SetActive(false);

        if (currentSelectedStars == 5)
        {
            OpenStoreToRate();
        }
        else
        {
            if (thankYouPanel != null)
            {
                thankYouPanel.SetActive(true);
            }
        }
    }

    public void CloseRatePanel()
    {
        ratePanel.SetActive(false);
        int currentTarget = PlayerPrefs.GetInt(RATE_TARGET_WINS_KEY, 1);
        int nextTarget = currentTarget * 3;

        PlayerPrefs.SetInt(RATE_TARGET_WINS_KEY, nextTarget);
        PlayerPrefs.Save();
    }

    private void OpenStoreToRate()
    {
        // مدیریت استورها به کلاس کمکی محول شد
        StoreRateHelper.OpenRatePage();
    }
}