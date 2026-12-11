using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class PalaceLevelPanelView : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private TMP_Text palaceLevel, playerLevel;
    [SerializeField] private TMP_Text playerProgressLabel;
    [SerializeField] private Slider playerSlider;
    [Tooltip("Optional separate ready-state button. When empty, Upgrade Locked handles both states.")]
    [SerializeField] private UnityEngine.UI.Button upgradeReady;
    [SerializeField] private UnityEngine.UI.Button upgradeLocked;
    [SerializeField] private UnityEngine.UI.Button closeButton;
    [SerializeField] private TMP_Text readyLabel, lockedLabel;
    [SerializeField] private GameObject lockIcon;

    private int upgradeStage;
    private RectTransform panelSurface;
    private System.Action<int> confirmUpgrade;
    private Button UpgradeButton => upgradeReady ? upgradeReady : upgradeLocked;
    internal bool RequiresUpgrade => upgradeStage > 0 && gameObject.activeInHierarchy;
    internal RectTransform TutorialTarget => RequiresUpgrade && UpgradeButton ? UpgradeButton.transform as RectTransform : null;

    private void Awake()
    {
        // Layout, typography and decorative visibility are authored in the prefab.
        GachaText.DetachLocalization(readyLabel, lockedLabel, palaceLevel, playerLevel, playerProgressLabel);
        if (readyLabel) readyLabel.text = "ارتقا";
        if (playerSlider) playerSlider.interactable = false;
        if (upgradeReady) upgradeReady.interactable = false;
        if (upgradeLocked) upgradeLocked.interactable = false;
        if (UpgradeButton) UpgradeButton.onClick.AddListener(ConfirmUpgrade);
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
        if (!(snapshot?["RoomProgress"] is JObject)) return;
        bool wasRequired = RequiresUpgrade;
        upgradeStage = stage;
        confirmUpgrade = onConfirm;
        if (wasRequired) Render(snapshot);
        else
        {
            Open(snapshot);
            if (UpgradeButton) UpgradeButton.Select();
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

        if (palaceLevel) palaceLevel.text = $"سطح {stage}";
        if (playerLevel) playerLevel.text = trophy.ToString();
        if (playerProgressLabel) playerProgressLabel.text = next.HasValue ? $"{trophy}/{next.Value}" : $"{trophy} کاپ";
        if (playerSlider) playerSlider.normalizedValue = next.HasValue ? Mathf.InverseLerp(floor, next.Value, trophy) : 1f;
        if (lockIcon) lockIcon.SetActive(!ready && next.HasValue);
        if (lockedLabel)
            lockedLabel.text = ready && !upgradeReady ? "ارتقا" : next.HasValue ? $"ارتقا قصر در کاپ {next.Value}" : "بالاترین سطح قصر";
        if (upgradeReady)
        {
            upgradeReady.interactable = ready;
            upgradeReady.gameObject.SetActive(ready);
        }
        // Keep the locked button visible only while waiting for the next palace upgrade.
        if (upgradeLocked && upgradeLocked != upgradeReady)
        {
            upgradeLocked.interactable = !upgradeReady && ready;
            upgradeLocked.gameObject.SetActive(!upgradeReady || !ready);
        }
        if (closeButton) closeButton.gameObject.SetActive(!ready);
    }
}
