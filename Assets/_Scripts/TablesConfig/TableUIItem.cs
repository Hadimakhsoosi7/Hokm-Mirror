using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TableUIItem : MonoBehaviour
{
    [Header("Table Settings")]
    [Tooltip("شماره این میز از 0 تا 4")]
    [SerializeField] private int tableIndex;
    [SerializeField] private MatchmakingManager matchManager;

    [Header("UI References")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text handsCountText;
    [SerializeField] private TMP_Text trophyText;
    [SerializeField] private TMP_Text xpText;
    [SerializeField] private TMP_Text rewardText;
    [SerializeField] private TMP_Text entryCostText;

    [SerializeField] private Button playButton;

    [Header("Tutorial")]
    [SerializeField] private Button infoButton;
    [SerializeField] private ModeTutorialPanel tutorialPanel;
    [SerializeField] private ModeTutorialData tutorialData;

    // این متد دقیقاً زمانی اجرا می‌شود که آبجکت در بازی Active شود
    private void OnEnable()
    {
        UpdateTableData();

        if (infoButton != null)
        {
            infoButton.onClick.RemoveAllListeners();
            infoButton.onClick.AddListener(OnInfoClicked);
        }
    }

    private void OnInfoClicked()
    {
        if (tutorialPanel != null) tutorialPanel.Open(tutorialData);
    }

    public void UpdateTableData()
    {
        // بررسی اینکه آیا دیتا از سرور لود شده و این میز وجود دارد یا خیر
        if (TableConfigManager.LoadedModes == null || tableIndex >= TableConfigManager.LoadedModes.Count)
            return;

        // دریافت کانفیگ مخصوص همین میز بر اساس ایندکس
        GameModeConfig config = TableConfigManager.LoadedModes[tableIndex];

        titleText.text = config.titleFa;
        handsCountText.text = config.handsPerRound.ToString();
        trophyText.text = config.winTrophy.ToString();
        xpText.text = config.xpReward.ToString();
        rewardText.text = config.rewardAmount.ToString();
        entryCostText.text = config.entryCost.ToString();

        playButton.onClick.RemoveAllListeners();
        playButton.onClick.AddListener(() => OnPlayClicked(config));
    }

    private void OnPlayClicked(GameModeConfig config)
    {
        if (matchManager != null)
        {
            matchManager.StartMatchmaking(config);
        }
    }
}