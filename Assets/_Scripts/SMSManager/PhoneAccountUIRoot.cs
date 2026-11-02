using TMPro;
using UnityEngine;

public sealed class PhoneAccountUIRoot : MonoBehaviour
{
    public PhoneAccountPanelView[] Panels;
    public PhoneAccountTexts Texts;
    public TMP_FontAsset TextFont;
    public TMP_FontAsset NumberFont;

    private void Awake()
    {
        if (!Application.isPlaying || Panels == null) return;
        foreach (var panel in Panels)
            if (panel != null) panel.gameObject.SetActive(false);
    }

    public PhoneAccountPanelView FindPage(string id)
    {
        foreach (var panel in Panels)
            if (panel != null && panel.PageId == id) return panel;
        return null;
    }
}
