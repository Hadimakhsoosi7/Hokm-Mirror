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
    public Button Plus;
    public GameObject ActionsPanel;
    public Button FriendlyMatch;
    public Button EmojiButton;
    private ChatEmojiKeyboard keyboard;
    private Action<string, Action<bool>> sendSticker;
    public bool EmojiKeyboardOpen => keyboard != null && keyboard.IsOpen;
    public float CustomKeyboardHeight => keyboard != null ? keyboard.ReservedHeight : 0;
    public void BindSticker(Action<string, Action<bool>> send) => sendSticker = send;
    public void SendSticker(string message, Action<bool> completed = null)
    {
        if (!ChatStickerCatalog.CanSend(message) || sendSticker == null)
        { completed?.Invoke(false); return; }
        sendSticker(message, completed);
    }
    private Func<Action<string>> prepareInvitation;
    private bool creatingRoom;

    public void BindFriendlyMatch(Func<Action<string>> prepare) => prepareInvitation = prepare;

    public void CloseKeyboard()
    {
        if (keyboard != null) keyboard.Close();
        if (Input != null) Input.SetFocus(false);
        if (ActionsPanel != null) ActionsPanel.SetActive(false);
    }

    private void OnDisable()
    {
        if (keyboard != null) keyboard.Close();
        if (ActionsPanel != null) ActionsPanel.SetActive(false);
    }

    private void CreateFriendlyRoom()
    {
        if (creatingRoom || prepareInvitation == null || FriendlyMatchUIManager.Instance == null) return;
        var invite = prepareInvitation();
        if (invite == null) return;
        creatingRoom = true;
        if (ActionsPanel != null) ActionsPanel.SetActive(false);
        FriendlyMatchUIManager.Instance.CreateRoomFromChat(invite, () => creatingRoom = false);
    }
    private Func<bool> isAwayFromLatest;
    private Action scrollToLatest;

    private void Update()
    {
        if (ActionsPanel == null || !ActionsPanel.activeSelf) return;
        if (!UnityEngine.Input.GetMouseButtonDown(0)) return;
        var canvas = GetComponentInParent<Canvas>().rootCanvas;
        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        var point = UnityEngine.Input.mousePosition;
        // Leave the two menu buttons to their own click handlers. All other
        // presses close the popup without blocking the underlying UI.
        if (FriendlyMatch != null && RectTransformUtility.RectangleContainsScreenPoint(
            (RectTransform)FriendlyMatch.transform, point, camera)) return;
        if (Plus != null && RectTransformUtility.RectangleContainsScreenPoint(
            (RectTransform)Plus.transform, point, camera)) return;
        ActionsPanel.SetActive(false);
    }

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
        if (Input != null && EmojiButton != null)
        {
            var prefab = Resources.Load<ChatEmojiKeyboard>("ChatEmojiKeyboard");
            if (prefab != null)
            {
                var canvas = GetComponentInParent<Canvas>().rootCanvas;
                keyboard = Instantiate(prefab, canvas.transform, false);
                keyboard.Initialize(this);
                EmojiButton.onClick.AddListener(keyboard.Toggle);
            }
        }
        if (ActionsPanel != null) ActionsPanel.SetActive(false);
        if (Plus != null) Plus.onClick.AddListener(() => {
            if (!creatingRoom && ActionsPanel != null) ActionsPanel.SetActive(!ActionsPanel.activeSelf);
        });
        if (FriendlyMatch != null) FriendlyMatch.onClick.AddListener(CreateFriendlyRoom);
        foreach (var button in new[] { Plus, FriendlyMatch, EmojiButton })
        {
            if (button == null) continue;
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
        }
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

    private void OnDestroy()
    {
        if (keyboard != null) Destroy(keyboard.gameObject);
    }
}
