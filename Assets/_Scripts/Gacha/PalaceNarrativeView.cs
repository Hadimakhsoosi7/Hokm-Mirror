using System;
using System.Collections;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed class PalaceNarrativeView : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private TMP_Text bubble;
    [SerializeField] private UnityEngine.UI.Button nextButton, skipButton;

    private static readonly string[] Pages =
    {
        "روزی روزگاری، پشت دروازه‌های این قصر، هر شب صدای ورق‌بازی و خنده می‌پیچید.",
        "تا یک شب که چراغ‌ها خاموش شدند و نشان‌های قصر توی صندوق‌ها پنهان ماندند.",
        "با هر برد، فرصتی داری که صندوقی به دست بیاری. کارت‌های داخلش بهت کمک می‌کنن وسایل قصر رو ارتقا بدی.",
        "من چراغ اول رو روشن می‌کنم. بقیه‌اش با توئه. خوش اومدی به قصرت!"
    };

    private int page;
    private Coroutine typing;
    internal event Action Completed;
    internal TMP_Text TextStyle => bubble;

    private void Awake()
    {
        GachaText.DetachLocalization(bubble);
        nextButton.onClick.AddListener(Next);
        skipButton.onClick.AddListener(Finish);
        var backdrop = gameObject.AddComponent<UnityEngine.UI.Image>();
        backdrop.color = Color.clear;
        backdrop.canvasRenderer.cullTransparentMesh = false;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) Next();
    }

    internal void Show(bool guided)
    {
        if (skipButton) skipButton.gameObject.SetActive(!guided);
        if (gameObject.activeSelf) return;
        page = 0;
        var canvas = GetComponentInParent<Canvas>(true);
        if (canvas && transform.parent != canvas.rootCanvas.transform)
            transform.SetParent(canvas.rootCanvas.transform, false);
        transform.SetAsLastSibling();
        gameObject.SetActive(true);
        ShowPage();
    }

    internal void Hide() => gameObject.SetActive(false);

    private void OnDisable()
    {
        StopTyping();
    }

    private void ShowPage()
    {
        typing = StartCoroutine(TypePage(Pages[page]));
    }

    private IEnumerator TypePage(string line)
    {
        bubble.text = string.Empty;
        var characters = StringInfo.GetTextElementEnumerator(line);
        var pause = new WaitForSecondsRealtime(.025f);
        while (characters.MoveNext())
        {
            int end = characters.ElementIndex + characters.GetTextElement().Length;
            bubble.text = line.Substring(0, end);
            yield return pause;
        }
        typing = null;
    }

    private void Next()
    {
        if (typing != null)
        {
            StopTyping();
            bubble.text = Pages[page];
            return;
        }
        if (++page == Pages.Length) Finish();
        else ShowPage();
    }

    private void StopTyping()
    {
        if (typing == null) return;
        StopCoroutine(typing);
        typing = null;
    }

    private void Finish()
    {
        Hide();
        Completed?.Invoke();
    }
}
