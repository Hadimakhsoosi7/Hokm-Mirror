using UnityEngine;
using UnityEngine.UI;
using Tetra;
using TMPro;
using UnityEditor;
using UnityEditor.PackageManager;

public class RateManager : MonoBehaviour
{
    [Header("UI Panels")]
    public GameObject ratePanel;
    public GameObject thankYouPanel;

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
        Debug.Log("[RateManager] Start: Initializing...");
        if (submitButton != null)
        {
            submitButton.interactable = false;
        }
        else
        {
            Debug.LogWarning("[RateManager] Submit Button is not assigned in the Inspector!");
        }

        CheckAndShowRatePanel();
    }

    public void CheckAndShowRatePanel()
    {
        int totalWins = TetraServer.ProfileFlexData["Stats"]["TotalWins"].asIntDef(0);
        int targetWins = PlayerPrefs.GetInt(RATE_TARGET_WINS_KEY, 1);
        bool hasNotRated = TetraServer.RateScore == -1;

        Debug.Log($"[RateManager] Checking conditions - TotalWins: {totalWins}, TargetWins: {targetWins}, HasNotRated: {hasNotRated}");

        if (totalWins >= targetWins && hasNotRated)
        {
            Debug.Log("[RateManager] Conditions met. Showing Rate Panel.");
            ratePanel.SetActive(true);
        }
    }

    public void OnStarClicked(int starIndex)
    {
        Debug.Log($"[RateManager] OnStarClicked called with index: {starIndex}");
        currentSelectedStars = starIndex;

        if (submitButton != null)
        {
            submitButton.interactable = true;
        }

        for (int i = 0; i < starImages.Length; i++)
        {
            if (i < starIndex)
            {
                // starImages[i].sprite = filledStarSprite;
                starImages[i].color = FilledStarColor;
            }
            else
            {
                // starImages[i].sprite = emptyStarSprite;
                starImages[i].color = EmptyStarColor;
            }
        }
    }

    public void SubmitRate()
    {
        Debug.Log($"[RateManager] SubmitRate clicked! currentSelectedStars = {currentSelectedStars}");

        if (currentSelectedStars == 0)
        {
            Debug.LogWarning("[RateManager] Submit cancelled! currentSelectedStars is 0. Make sure the star buttons are correctly linked to OnStarClicked(int) in the Inspector.");
            return;
        }

        Debug.Log("[RateManager] Sending score to TetraServer...");
        TetraServer.SetRateScore(currentSelectedStars);

        Debug.Log("[RateManager] Closing Rate Panel.");
        ratePanel.SetActive(false);

        if (currentSelectedStars == 5)
        {
            Debug.Log("[RateManager] User rated 5 stars! Opening Store...");
            OpenStoreToRate();
        }
        else
        {
            Debug.Log($"[RateManager] User rated {currentSelectedStars} stars. Opening Thank You Panel...");
            if (thankYouPanel != null)
            {
                thankYouPanel.SetActive(true);
            }
            else
            {
                Debug.LogWarning("[RateManager] Thank You Panel is not assigned in the Inspector!");
            }
        }
    }

    public void CloseRatePanel()
    {
        Debug.Log("[RateManager] CloseRatePanel clicked.");
        ratePanel.SetActive(false);
        int currentTarget = PlayerPrefs.GetInt(RATE_TARGET_WINS_KEY, 1);
        int nextTarget = currentTarget * 3;

        Debug.Log($"[RateManager] Next rate target wins set to: {nextTarget}");
        PlayerPrefs.SetInt(RATE_TARGET_WINS_KEY, nextTarget);
        PlayerPrefs.Save();
    }

    private void OpenStoreToRate()
    {
        Debug.Log("[RateManager] Calling StoreRateHelper.OpenRatePage()...");
        StoreRateHelper.OpenRatePage();
    }
}