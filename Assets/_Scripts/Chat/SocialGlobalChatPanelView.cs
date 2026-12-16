using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Bind only the new SocialPanel chat. Its authored hierarchy is copied as a
// whole from ClanChatPanel, including the nested composer and scroll container.
public sealed class SocialGlobalChatPanelView : MonoBehaviour
{
    public ChatComposerView Composer;
    public ChatScrollerController Adapter;
    public TMP_Text Typing;
    public GameObject ClanHeader, TouchDismissArea;
    private bool prepared;

    public bool Prepare()
    {
        if (prepared) return true;
        if (Composer == null) Composer = GetComponentInChildren<ChatComposerView>(true);
        if (Adapter == null) Adapter = GetComponentInChildren<ChatScrollerController>(true);
        if (Composer == null || Composer.Input == null || Composer.Send == null || Adapter == null)
        {
            Debug.LogError("Social global chat is missing its composer, input, send button or message adapter.", this);
            return false;
        }
        if (ClanHeader != null) ClanHeader.SetActive(false);
        if (TouchDismissArea != null) TouchDismissArea.SetActive(false);
        if (Typing != null) Typing.text = "";
        if (TryGetComponent<Graphic>(out var background)) background.raycastTarget = false;
        // These are the same decoration rules applied by ClanMenuView.Wire.
        foreach (var graphic in GetComponentsInChildren<Graphic>(true))
            if (graphic.GetComponentInParent<Selectable>(true) == null &&
                (graphic is TMP_Text || graphic.GetComponentInParent<ScrollRect>(true) == null))
                graphic.raycastTarget = false;
        Composer.Input.IsManualHideControl = true;
        Composer.Input.TouchFocusScope = (RectTransform)Composer.transform;
        Composer.transform.SetAsLastSibling();
        Composer.Send.transform.SetAsLastSibling();
        prepared = true;
        return true;
    }

    private void Awake() { Prepare(); }
}
