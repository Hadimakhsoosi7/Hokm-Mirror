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
        GachaText.DetachLocalization(readyLabel, lockedLabel, palaceLevel, playerLevel, playerProgressLabel);
        playerSlider.interactable = false;
        var row = playerSlider.transform.parent as RectTransform;
        var itemRow = itemsSlider.transform.parent as RectTransform;
        if (itemRow && row && itemRow != row && itemRow.parent == row.parent)
        {
            var offset = (itemRow.anchorMin - row.anchorMin) * .5f;
            row.anchorMin += offset;
            row.anchorMax += offset;
            itemRow.gameObject.SetActive(false);
        }
        var title = row.Find("PlayerLevelWordTXT")?.GetComponent<TMP_Text>();
        if (title)
        {
            GachaText.DetachLocalization(title);
            title.text = "کاپ";
        }
        var percentage = row.Find("PlayerRequireedLevelPercentageBG");
        if (percentage) percentage.gameObject.SetActive(false);
        playerLevel.enableAutoSizing = true;
        playerLevel.fontSizeMin = 12;
        playerProgressLabel.enableAutoSizing = true;
        playerProgressLabel.fontSizeMin = 12;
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
        int trophy = (int?)room["Trophy"] ?? ProgressManager.Trophy;
        int? next = (int?)room["NextArenaTrophy"];
        int floor = (int?)room["CurrentArenaTrophy"] ?? 0;
        bool ready = RequiresUpgrade;

        palaceLevel.text = $"سطح {stage}";
        playerLevel.text = trophy.ToString();
        playerProgressLabel.text = next.HasValue ? $"{trophy}/{next.Value}" : $"{trophy} کاپ";
        playerSlider.normalizedValue = next.HasValue ? Mathf.InverseLerp(floor, next.Value, trophy) : 1f;
        lockIcon.SetActive(!ready && next.HasValue);
        lockedLabel.text = next.HasValue ? $"ارتقای قصر در {next.Value} کاپ" : "بالاترین سطح قصر";
        upgradeReady.interactable = ready;
        upgradeReady.gameObject.SetActive(ready);
        upgradeLocked.gameObject.SetActive(!ready);
        if (closeButton) closeButton.gameObject.SetActive(!ready);
    }
}
