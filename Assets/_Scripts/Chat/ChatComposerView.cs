using System;
using UnityEngine;
using UnityEngine.UI;
using UMI;

[DisallowMultipleComponent]
public sealed class ChatComposerView : MonoBehaviour
{
    public MobileInputField Input;
    public Button Send;
    public Button ScrollToLatest;
    private Func<bool> isAwayFromLatest;
    private Action scrollToLatest;

    public void BindScroll(Func<bool> isAway, Action scroll)
    {
        isAwayFromLatest = isAway;
        scrollToLatest = scroll;
    }

    private void LateUpdate()
    {
        if (ScrollToLatest != null)
            ScrollToLatest.gameObject.SetActive(isAwayFromLatest != null && isAwayFromLatest());
    }

    private void Awake()
    {
        transform.SetAsLastSibling();
        if (ScrollToLatest != null)
        {
            ScrollToLatest.gameObject.SetActive(false);
            ScrollToLatest.onClick.AddListener(() => scrollToLatest?.Invoke());
        }
        if (Input != null)
        {
            Input.IsManualHideControl = true;
            Input.TouchFocusScope = (RectTransform)transform;
        }
        if (Send != null)
        {
            // Sending must not select another UI control and deselect the editor.
            var navigation = Send.navigation;
            navigation.mode = Navigation.Mode.None;
            Send.navigation = navigation;
        }
    }
}
