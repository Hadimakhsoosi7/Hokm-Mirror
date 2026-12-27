using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Asks the player for a report reason, then sends it through the caller's Tetra report call.
/// Loads the Resources prefab "ReportReasonPopup" (build it from Tools/Hokm/Report); without the
/// prefab it builds the same layout at runtime, so reporting works before the UI is designed.
/// </summary>
public sealed class ReportReasonPopup : MonoBehaviour
{
    public const string ResourcePath = "ReportReasonPopup";
    public const string NoReasonText = "بدون توضیح";
    public const int MaxReasonLength = 200;
    private const float SendTimeoutSeconds = 10f;
    private const float CloseAfterSuccessSeconds = 1.2f;

    [Header("Required")]
    public GameObject Window;
    public TMP_InputField ReasonInput;
    public Button SubmitButton;

    [Header("Optional")]
    public TMP_Text TitleText;
    public TMP_Text StatusText;
    public Button CancelButton;
    public Button BackgroundButton;
    [Tooltip("Each button fills the reason with its own label text.")]
    public Button[] PresetReasonButtons;

    private static ReportReasonPopup instance;

    // Sends the reason; the popup waits for the callback (true = sent) or times out.
    private Action<string, Action<bool>> send;
    private Coroutine pending;
    private int requestVersion;
    private bool sending;

    /// <summary>Opens the popup. <paramref name="send"/> gets the reason and must call its callback once.</summary>
    /// <param name="hint">Overrides the hint/status line; null keeps the panel's own text.</param>
    /// <param name="placeholder">Overrides the input placeholder; null keeps the panel's own text.</param>
    public static void Show(string title, Action<string, Action<bool>> send, string hint = null, string placeholder = null)
    {
        if (send == null) return;
        var popup = GetOrCreate();
        if (popup == null) { Debug.LogError("[Report] Popup could not be created."); return; }
        popup.Open(title, send, hint, placeholder);
    }

    private static ReportReasonPopup GetOrCreate()
    {
        if (instance != null) return instance;
        // The designed panel (ReportPlayerPanel) placed in the scene wins over the fallbacks.
        var placed = FindFirstObjectByType<ReportReasonPopup>(FindObjectsInactive.Include);
        if (placed != null)
        {
            instance = placed;
            if (!placed.awoken) { placed.gameObject.SetActive(true); placed.Init(); }
            return instance;
        }
        var prefab = Resources.Load<ReportReasonPopup>(ResourcePath);
        var popup = prefab != null ? Instantiate(prefab) : ReportPopupBuilder.Build(null);
        popup.name = "ReportReasonPopup";
        popup.gameObject.SetActive(true); // Runs Awake for a built or inactive-saved popup.
        instance = popup;
        return instance;
    }

    private bool awoken;
    private string defaultStatus = "";
    private string panelStatus = "";
    private string panelPlaceholder;

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        Init();
    }

    // Runs once; also called directly when the scene panel sits under an inactive parent.
    private void Init()
    {
        if (awoken) return;
        awoken = true;
        // A hint text used as the status line comes back when the status is cleared.
        if (StatusText != null) panelStatus = defaultStatus = LabelText(StatusText);
        if (ReasonInput != null && ReasonInput.placeholder is TMP_Text ph) panelPlaceholder = LabelText(ph);
        // Nested in a menu canvas: draw above profile/chat panels like the standalone popup.
        var parentCanvas = transform.parent != null ? transform.parent.GetComponentInParent<Canvas>(true) : null;
        if (parentCanvas != null && GetComponent<Canvas>() == null)
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 600;
            gameObject.AddComponent<GraphicRaycaster>();
        }
        // No characterLimit: it can cut an emoji in half, which RTLTMPro cannot render.
        // The length is enforced on submit instead.
        if (ReasonInput != null) { ReasonInput.characterLimit = 0; ReasonInput.shouldHideMobileInput = false; }
        if (SubmitButton != null) SubmitButton.onClick.AddListener(Submit);
        if (CancelButton != null) CancelButton.onClick.AddListener(Close);
        if (BackgroundButton != null) BackgroundButton.onClick.AddListener(Close);
        if (PresetReasonButtons != null)
            foreach (var button in PresetReasonButtons)
            {
                if (button == null) continue;
                var label = button.GetComponentInChildren<TMP_Text>(true);
                button.onClick.AddListener(() => { if (!sending) WriteReason(LabelText(label)); });
            }
        if (Window != null)
        {
            Window.SetActive(false);
            // Native UMI fields (chat composer) draw above Unity UI; hide them while this is open.
            var animator = Window.GetComponent<AutoPanelAnimator>();
            if (animator == null) animator = Window.AddComponent<AutoPanelAnimator>();
            animator.suspendMobileInputs = true;
        }
    }

    private void OnDestroy() { if (instance == this) instance = null; }

    private void Open(string title, Action<string, Action<bool>> sendReport, string hint, string placeholder)
    {
        send = sendReport;
        requestVersion++;
        sending = false;
        if (pending != null) { StopCoroutine(pending); pending = null; }
        if (TitleText != null) TitleText.text = string.IsNullOrEmpty(title) ? "گزارش تخلف" : title;
        defaultStatus = hint ?? panelStatus;
        if (panelPlaceholder != null && ReasonInput.placeholder is TMP_Text ph) ph.text = placeholder ?? panelPlaceholder;
        WriteReason("");
        SetStatus("");
        SetInteractable(true);
        transform.SetAsLastSibling();
        if (Window != null)
        {
            AutoPanelAnimator.OpenPopup(Window);
            AnalyticsManager.Track("report_action", new { schema_v = 2, action = "open", target = "other", result = "observed" });
        }
    }

    private void Submit()
    {
        if (sending || send == null) return;
        string reason = (ReadReason() ?? "").Trim();
        // A reason is optional; the server and clan validation still need some text.
        if (reason.Length == 0) reason = NoReasonText;
        if (reason.Length > MaxReasonLength)
        {
            int cut = char.IsHighSurrogate(reason[MaxReasonLength - 1]) ? MaxReasonLength - 1 : MaxReasonLength;
            reason = reason.Substring(0, cut);
        }

        sending = true;
        SetInteractable(false);
        SetStatus("در حال ارسال...");
        int version = ++requestVersion;
        pending = StartCoroutine(Timeout(version));
        try { send(reason, ok => Finish(version, ok)); }
        catch (Exception e) { Debug.LogException(e); Finish(version, false); }
    }

    private IEnumerator Timeout(int version)
    {
        yield return new WaitForSecondsRealtime(SendTimeoutSeconds);
        pending = null;
        Finish(version, false);
    }

    // Ignores late answers from a request the player already closed or retried.
    private void Finish(int version, bool ok)
    {
        if (this == null || version != requestVersion || !sending) return;
        sending = false;
        if (pending != null) { StopCoroutine(pending); pending = null; }
        if (!ok)
        {
            SetStatus("ارسال گزارش انجام نشد. دوباره تلاش کنید.");
            SetInteractable(true);
            return;
        }
        SetStatus("گزارش شما ثبت شد. ممنون!");
        pending = StartCoroutine(CloseLater(version));
    }

    private IEnumerator CloseLater(int version)
    {
        yield return new WaitForSecondsRealtime(CloseAfterSuccessSeconds);
        pending = null;
        if (version == requestVersion) Close();
    }

    private void Close()
    {
        requestVersion++; // A reply that arrives after closing is ignored.
        sending = false;
        if (pending != null) { StopCoroutine(pending); pending = null; }
        send = null;
        if (Window != null) AutoPanelAnimator.ClosePopup(Window);
    }

    private void SetStatus(string text)
    {
        if (StatusText == null) return;
        if (string.IsNullOrEmpty(text)) text = defaultStatus;
        StatusText.text = text;
        StatusText.gameObject.SetActive(!string.IsNullOrEmpty(text));
    }

    private void SetInteractable(bool value)
    {
        if (SubmitButton != null) SubmitButton.interactable = value;
        if (ReasonInput != null) ReasonInput.interactable = value;
        if (PresetReasonButtons != null)
            foreach (var button in PresetReasonButtons) if (button != null) button.interactable = value;
    }

    // RTLTextMeshPro.text returns the shaped display string; the reason needs the typed one.
    private static string LabelText(TMP_Text label) =>
        label is RTLTMPro.RTLTextMeshPro rtl ? rtl.OriginalText : label != null ? label.text : "";

    private string ReadReason() => ReasonInput != null ? ReasonInput.text : "";

    private void WriteReason(string value) { if (ReasonInput != null) ReasonInput.text = value; }
}
