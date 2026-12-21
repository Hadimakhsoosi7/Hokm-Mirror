using System;
using RTLTMPro;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class PromoCodePanel : MonoBehaviour
{
    [SerializeField] private GameObject giftPrefab;
    [SerializeField] private Transform root;

    private GameObject popup;
    private Button submit;
    private TMP_InputField input;
    private RTLTextMeshPro message;
    private bool pending;
    private int generation;
    private float deadline;

    private void Update()
    {
        if (!pending || Time.realtimeSinceStartup < deadline) return;
        ++generation;
        Ready();
        Error("پاسخ سرور نرسید. دوباره تلاش کنید.");
    }

    public void Open()
    {
        if (!popup)
        {
            popup = Instantiate(giftPrefab, root);
            var body = popup.transform.Find("Panel_BG/SubPanel_BG");
            input = body.Find("GiftCodeInput").GetComponent<TMP_InputField>();
            CodeInputDisplay.Bind(input);
            input.characterLimit = 64;
            message = body.Find("ErrorTXT").GetComponent<RTLTextMeshPro>();
            submit = body.Find("SubmitBTN").GetComponent<Button>();
            submit.onClick.AddListener(Submit);
            input.onSubmit.AddListener(_ => Submit());
        }
        if (pending) return;
        generation++;
        input.text = "";
        message.gameObject.SetActive(false);
        submit.interactable = !pending;
        AutoPanelAnimator.OpenPopup(popup, true);
    }

    private void Submit()
    {
        if (pending || !popup.activeInHierarchy) return;
        string code = input.text.Trim();
        if (code.Length == 0) { Error("کد هدیه را وارد کنید."); return; }
        if (!Tetra.TetraServer.IsOnline) { Error("اتصال به سرور برقرار نیست."); return; }
        pending = true;
        deadline = Time.realtimeSinceStartup + 25f;
        int id = generation;
        submit.interactable = false;
        message.gameObject.SetActive(false);
        input.DeactivateInputField();
        PromoManager.Redeem(code, (coins, cash) =>
        {
            if (!this || !popup) return;
            if (id != generation) return;
            if (!popup.activeInHierarchy) { Ready(); return; }
            Fly(submit, coins, cash, () =>
            {
                if (!this || !popup || id != generation) return;
                Ready();
                if (popup.activeSelf) AutoPanelAnimator.ClosePopup(popup);
            });
        }, error =>
        {
            if (!this || !popup || id != generation) return;
            Ready();
            Error(error);
        });
    }

    private void Ready()
    {
        pending = false;
        submit.interactable = true;
    }

    private void Error(string text)
    {
        message.gameObject.SetActive(true);
        message.text = text;
    }

    internal static void Fly(Button button, int coins, int cash, Action done)
    {
        var fx = CurrencyVFXManager.Instance;
        int remaining = (coins > 0 ? 1 : 0) + (cash > 0 ? 1 : 0);
        if (!fx || remaining == 0) { done(); return; }
        var canvas = button.GetComponentInParent<Canvas>().rootCanvas;
        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        var start = RectTransformUtility.WorldToScreenPoint(camera, button.transform.position);
        void Reached() { if (--remaining == 0) done(); }
        if (coins > 0) fx.PlayCurrencyVFX(start, coins, CurrencyVFXManager.CurrencyType.Coin, onAllTokensReached: Reached);
        if (cash > 0) fx.PlayCurrencyVFX(start, cash, CurrencyVFXManager.CurrencyType.Cash, onAllTokensReached: Reached);
    }
}

internal sealed class CodeInputDisplay : ITextPreprocessor
{
    private readonly FastStringBuilder buffer = new FastStringBuilder(RTLSupport.DefaultBufferSize);

    public static void Bind(TMP_InputField field)
    {
        var label = field.textComponent;
        label.textPreprocessor = new CodeInputDisplay();
        field.onValueChanged.AddListener(value => label.isRightToLeftText = IsPersian(value));
        label.isRightToLeftText = IsPersian(field.text);
    }

    private static bool IsPersian(string text)
    {
        foreach (char c in text)
            if (c >= '\u0600' && c <= '\u06ff' && char.IsLetter(c)) return true;
        return false;
    }

    public string PreprocessText(string text)
    {
        if (string.IsNullOrEmpty(text) || !IsPersian(text)) return text;
        // Keep TMP's trailing caret marker outside the shaping pass.
        bool marker = text[text.Length - 1] == '\u200B';
        buffer.Clear();
        RTLSupport.FixRTL(marker ? text.Substring(0, text.Length - 1) : text, buffer, true, true, true);
        buffer.Reverse();
        return marker ? buffer.ToString() + "\u200B" : buffer.ToString();
    }
}
