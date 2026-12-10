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
    [SerializeField] private Button voiceChatButton;
    private ChatEmojiKeyboard keyboard;
    private Action openVoiceChat;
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

    public void BindVoiceChat(Action open) => openVoiceChat = open;

    private void OpenVoiceChat()
    {
        if (openVoiceChat == null) return;
        CloseKeyboard();
        openVoiceChat();
    }

    public void CloseKeyboard()
    {
        if (keyboard != null) keyboard.Close();
        if (Input != null) Input.SetFocus(false);
        if (ActionsPanel != null) ActionsPanel.SetActive(false);
    }

    private void OnEnable() => Canvas.willRenderCanvases += SyncNativeRect;

    private void SyncNativeRect()
    {
        if (Input != null && Input.isActiveAndEnabled && Input.InputField != null && Input.InputField.textComponent != null)
            Input.SetRectNative(Input.InputField.textComponent.rectTransform);
    }

    private void OnDisable()
    {
        Canvas.willRenderCanvases -= SyncNativeRect;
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
        var canvas = GetComponentInParent<Canvas>().rootCanvas;
        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        bool outside = false;
        if (UnityEngine.Input.touchCount > 0)
        {
            foreach (var touch in UnityEngine.Input.touches)
                if (touch.phase == TouchPhase.Began && !InsideActions(touch.position, camera)) outside = true;
        }
        else if (UnityEngine.Input.GetMouseButtonDown(0))
            outside = !InsideActions(UnityEngine.Input.mousePosition, camera);
        if (!outside) return;
        ActionsPanel.SetActive(false);
    }

    private bool InsideActions(Vector2 point, Camera camera) =>
        RectTransformUtility.RectangleContainsScreenPoint((RectTransform)ActionsPanel.transform, point, camera) ||
        (Plus != null && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)Plus.transform, point, camera));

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
        if (Input != null)
        {
            Input.IsManualHideControl = true;
            Input.TouchFocusScope = (RectTransform)transform;
            var editor = Input.GetComponent<TMPro.TMP_InputField>();
            if (editor != null)
            {
                editor.richText = false;
                editor.isRichTextEditingAllowed = false;
                if (editor.textComponent != null)
                {
                    var text = editor.textComponent;
                    text.richText = false;
                    text.parseCtrlCharacters = false;
                    if (text is RTLTMPro.RTLTextMeshPro rtl)
                    {
                        rtl.ForceFix = false;
                        rtl.FixTags = false;
                        rtl.PreserveNumbers = true;
                        rtl.UpdateText();
                    }
                }
            }
        }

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
        if (voiceChatButton != null) voiceChatButton.onClick.AddListener(OpenVoiceChat);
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
        if (Send != null)
        {
            Send.enabled = true;
            if (Send.targetGraphic != null) Send.targetGraphic.raycastTarget = true;
            if (!Send.TryGetComponent<CanvasGroup>(out var group)) group = Send.gameObject.AddComponent<CanvasGroup>();
            group.ignoreParentGroups = true;
            group.interactable = group.blocksRaycasts = true;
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
