using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Attach to SMSManager (outside the popup root). Assign the popup and its two buttons.
/// Text is owned entirely by the scene/prefab; this component never changes it.
/// </summary>
public sealed class ChatPhoneRegistrationPopup : MonoBehaviour
{
    [SerializeField] private GameObject popupRoot;
    [SerializeField] private Button registerPhoneButton;
    [SerializeField] private Button exitButton;
    [SerializeField] private AccountRecoveryUI accountRecovery;

    private void Awake()
    {
        if (accountRecovery == null) accountRecovery = GetComponent<AccountRecoveryUI>();
        if (popupRoot != null && popupRoot != gameObject) popupRoot.SetActive(false);
    }

    private void OnEnable()
    {
        ChatPhoneAccess.RegistrationRequested += Show;
        ChatPhoneAccess.Changed += OnAccessChanged;
        if (registerPhoneButton != null) registerPhoneButton.onClick.AddListener(RegisterPhone);
        if (exitButton != null) exitButton.onClick.AddListener(Close);
    }

    private void OnDisable()
    {
        ChatPhoneAccess.RegistrationRequested -= Show;
        ChatPhoneAccess.Changed -= OnAccessChanged;
        if (registerPhoneButton != null) registerPhoneButton.onClick.RemoveListener(RegisterPhone);
        if (exitButton != null) exitButton.onClick.RemoveListener(Close);
        if (popupRoot != null && popupRoot != gameObject) popupRoot.SetActive(false);
    }

    public void Show()
    {
        if (!ChatPhoneAccess.RequiresPhoneRegistration || popupRoot == null || popupRoot == gameObject) return;
        if (popupRoot.activeSelf) return;
        AutoPanelAnimator.OpenPopup(popupRoot);
        AnalyticsManager.Track("account_flow", new { schema_v = 2, flow = "bind", origin = "chat", step = "open", result = "observed" });
        popupRoot.transform.SetAsLastSibling();
    }

    public void Close()
    {
        if (popupRoot != null && popupRoot != gameObject) AutoPanelAnimator.ClosePopup(popupRoot);
    }

    public void RegisterPhone()
    {
        if (accountRecovery == null || !accountRecovery.isActiveAndEnabled ||
            accountRecovery.timerPanel == null || accountRecovery.recoveryBridge == null)
        {
            Debug.LogError("Assign the SMSManager AccountRecoveryUI to the chat registration popup.", this);
            return;
        }
        Close();
        accountRecovery.OpenRegistration();
        accountRecovery.timerPanel.transform.SetAsLastSibling();
    }

    private void OnAccessChanged()
    {
        if (!ChatPhoneAccess.RequiresPhoneRegistration) Close();
    }
}
