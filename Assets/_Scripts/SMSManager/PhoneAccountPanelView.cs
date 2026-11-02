using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Authored UI: the controller changes data and visibility, never layout or typography.</summary>
public sealed class PhoneAccountPanelView : MonoBehaviour
{
    [Tooltip("Controller identifier: keep unchanged. Edit the child texts and RectTransforms to change the UI.")]
    public string PageId;
    public TMP_Text Title;
    public TMP_Text Message;
    public TMP_Text Value;
    public Button Primary;
    public Button Secondary;
    public Button Close;
    public ScrollRect AccountsScroll;
    public RectTransform AccountsContent;
    public PhoneAccountRowView AccountRowPrefab;
    [TextArea(3, 8)] public string DynamicMessageTemplate;

    public static string AuthoredText(TMP_Text text)
    {
        if (text == null) return "";
        return text is RTLTMPro.RTLTextMeshPro rtl ? rtl.OriginalText : text.text;
    }
}
