using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class PalaceLevelPanelView : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private TMP_Text palaceLevel, playerLevel;
    [SerializeField] private TMP_Text itemsProgressLabel, playerProgressLabel;
    [SerializeField] private Slider itemsSlider, playerSlider;
    [SerializeField] private UnityEngine.UI.Button upgradeReady, upgradeLocked;
    [SerializeField] private UnityEngine.UI.Button closeButton;
    [SerializeField] private TMP_Text readyLabel, lockedLabel;
    [SerializeField] private GameObject lockIcon;

    private int upgradeStage;
    private RectTransform panelSurface;
    private System.Action<int> confirmUpgrade;
    internal bool RequiresUpgrade => upgradeStage > 0 && gameObject.activeInHierarchy;
    internal RectTransform TutorialTarget => RequiresUpgrade ? upgradeReady.transform as RectTransform : null;

    private void Awake()
    {
        GachaText.DetachLocalization(readyLabel, lockedLabel);
        itemsSlider.interactable = false;
        playerSlider.interactable = false;
     //   itemsProgressLabel.outlineColor = playerProgressLabel.outlineColor = new Color32(255, 230, 165, 255);
      //  itemsProgressLabel.outlineWidth = playerProgressLabel.outlineWidth = .16f;
        upgradeReady.transition = Selectable.Transition.None;
        upgradeLocked.transition = Selectable.Transition.None;
        upgradeReady.interactable = false;
        upgradeLocked.interactable = false;
        readyLabel.text = "ارتقا";
        upgradeReady.onClick.AddListener(ConfirmUpgrade);
        if (closeButton) closeButton.onClick.AddListener(Close);

        panelSurface = (RectTransform)transform.Find("PanelBG");
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && panelSurface &&
            !RectTransformUtility.RectangleContainsScreenPoint(panelSurface, eventData.position, eventData.pressEventCamera))
            Close();
    }

    internal void Open(JObject snapshot)
    {
        if (!(snapshot?["RoomProgress"] is JObject)) return;
        AutoPanelAnimator.OpenPopup(gameObject);
        Render(snapshot);
    }

    internal void OpenUpgrade(JObject snapshot, int stage, System.Action<int> onConfirm)
    {
        bool wasRequired = RequiresUpgrade;
        upgradeStage = stage;
        confirmUpgrade = onConfirm;
        if (wasRequired) Render(snapshot);
        else
        {
            Open(snapshot);
            upgradeReady.Select();
        }
    }

    internal void Close()
    {
        if (!RequiresUpgrade) Dismiss();
    }

    internal void Dismiss()
    {
        upgradeStage = 0;
        confirmUpgrade = null;
        AutoPanelAnimator.ClosePopup(gameObject);
    }

    private void ConfirmUpgrade()
    {
        if (!RequiresUpgrade) return;
        var confirm = confirmUpgrade;
        int stage = upgradeStage;
        Dismiss();
        confirm?.Invoke(stage);
    }

    internal void Render(JObject snapshot)
    {
        if (!(snapshot?["RoomProgress"] is JObject room))
        {
            Dismiss();
            return;
        }

        int stage = (int?)room["Stage"] ?? 0;
        int accountLevel = (int?)snapshot["AccountLevel"] ?? ProgressManager.CurrentLevel;
        int? nextLevel = (int?)room["NextAccountLevel"];
        bool ready = RequiresUpgrade;
        int requiredPercent = (int?)room["NextItemPercent"] ?? 0;
        double itemPercent = (double?)room["ItemPercent"] ?? 0d;
        bool levelMet = ready || !nextLevel.HasValue || accountLevel >= nextLevel.Value;
        bool itemsMet = ready || !nextLevel.HasValue || itemPercent + 1e-9 >= requiredPercent;

        palaceLevel.text = $"سطح {stage}";
        playerLevel.text = accountLevel.ToString();
        int accountXp = (int?)snapshot["Wallet"]?["XP"] ?? ProgressManager.XP;
        int previousRoomXp = (int?)room["PreviousRoomXp"] ?? 0;
        int targetLevel = ready
            ? (previousRoomXp > 0 ? ProgressManager.GetLevelFromTotalXP(previousRoomXp) : accountLevel)
            : nextLevel ?? accountLevel;
        int targetXp = (int?)room["NextAccountXp"] ?? ProgressManager.GetTotalXpRequiredForLevel(targetLevel);
        playerSlider.normalizedValue = levelMet ? 1f : Mathf.InverseLerp(previousRoomXp, targetXp, accountXp);
        playerProgressLabel.text = $"{accountLevel}/{targetLevel}";

        itemsSlider.normalizedValue = itemsMet ? 1f : (float)(itemPercent / requiredPercent);
        int itemsProgress = itemsMet ? 100 : Mathf.Min(99, Mathf.FloorToInt(itemsSlider.normalizedValue * 100f));
        itemsProgressLabel.text = $"{itemsProgress}%";

        lockIcon.SetActive(!ready && nextLevel.HasValue);
        lockedLabel.text = nextLevel.HasValue ? "ارتقا پس از تکمیل شرایط" : "بالاترین سطح قصر";
        upgradeReady.interactable = ready;
        upgradeReady.gameObject.SetActive(ready);
        upgradeLocked.gameObject.SetActive(!ready);
        if (closeButton) closeButton.gameObject.SetActive(!ready);
    }
}
