using System;
using System.Collections.Generic;
using TMPro;
using UMI;
using UnityEngine;
using UnityEngine.UI;

// The authored prefab stays underneath the native keyboard while it is open.
public sealed class ChatEmojiKeyboard : MonoBehaviour
{
    public const string StickerMessage = "[STICKER]:placeholder";
    public RectTransform Panel;
    public CanvasGroup Visibility;
    public Button CloseButton, BackspaceButton, EmojiTab, StickerTab, StickerButton;
    public Image StickerPreview;
    public ChatStickerPicker StickerPicker;
    public Button[] Categories;
    public GameObject EmojiPage, StickerPage;
    public GameObject CategoryBar, StickerPacksBar;
    public RectTransform EmojiContent;
    public Button EmojiTemplate;
    public ScrollRect EmojiScroll;
    public ChatKeyboardSectionList EmojiSections;
    public TMP_Text SectionTitle;
    [Min(300)] public float DesktopPreviewHeight = 720;
    public Color SelectedColor = new Color(.25f, .75f, .63f);
    private static ChatEmojiKeyboard activeKeyboard;
    private ChatComposerView owner;
    private Canvas canvas;
    private TMP_InputField editor;
    private bool emojiMode, nativeVisible, focused, stickers, awaitingNative;
    private float nativeRequestedAt;
    private int keyboardPixels, tabAtOpen = -1;
    private List<Button>[] sectionCells;
    private readonly List<string> recent = new List<string>();
    private static int lastKeyboardPixels;
    private static readonly string[] Titles = { "ایموجی‌های اخیر", "صورتک‌ها و افراد", "حیوانات و طبیعت", "خوراکی‌ها", "بازی و ورزش", "سفر و وسایل نقلیه", "اشیا", "نمادها" };
    private static readonly string[][] Emojis = {
        new[] { "😂", "❤️", "😍", "😊", "👍", "🙏", "😭", "🥰", "🔥", "🎉", "😎", "🤔", "👋", "💔", "😘", "😅", "😢", "🤩", "😁", "🙈", "💪", "😔", "😳", "😡", "🤗", "💯", "✅", "😜", "🌹", "💙", "😱", "💋", "🙌", "👀", "😇", "😏" },
        new[] { "😀", "😃", "😄", "😁", "😆", "😅", "😂", "🤣", "😊", "😇", "🙂", "🙃", "😉", "😍", "🥰", "😘", "😋", "😛", "😜", "🤪", "🤨", "🤔", "😎", "🤩", "🥳", "😏", "😒", "😞", "😔", "😢", "😭", "😤", "😠", "😡", "🤯", "😳", "🥺", "😱", "😴", "🤗", "🤭", "🤫", "🤥", "😶", "🙄", "😬", "🤐", "🤢", "🤮", "🤧", "😷", "🤒", "🤕", "👋", "🤚", "✋", "👌", "✌️", "🤞", "🤟", "🤘", "👍", "👎", "👏", "🙌", "🙏", "💪", "👀", "💋", "❤️", "🧡", "💛", "💚", "💙", "💜", "🖤", "🤍", "💔", "💕", "💖", "💘" },
        new[] { "🐶", "🐱", "🐭", "🐹", "🐰", "🦊", "🐻", "🐼", "🐨", "🐯", "🦁", "🐮", "🐷", "🐸", "🐵", "🐔", "🐧", "🐦", "🦆", "🦅", "🦉", "🦋", "🐝", "🐢", "🐬", "🐳", "🌸", "🌹", "🌻", "🌲", "🌵", "🍀", "☀️", "🌙", "⭐", "🌈" },
        new[] { "🍎", "🍐", "🍊", "🍋", "🍌", "🍉", "🍇", "🍓", "🍒", "🍑", "🥭", "🍍", "🥑", "🥕", "🌽", "🍞", "🧀", "🥚", "🍔", "🍟", "🍕", "🌭", "🥪", "🍿", "🍣", "🍚", "🍜", "🍦", "🍩", "🍪", "🎂", "🍫", "☕", "🍵", "🧃", "🥤" },
        new[] { "⚽", "🏀", "🏈", "⚾", "🎾", "🏐", "🎱", "🏓", "🏸", "🥊", "🥋", "⛳", "🏆", "🥇", "🥈", "🥉", "🎮", "🎯", "🎲", "🎭", "🎨", "🎤", "🎧", "🎹", "🎸", "🎻", "🎬" },
        new[] { "🚗", "🚕", "🚙", "🚌", "🚎", "🏎️", "🚓", "🚑", "🚒", "🚚", "🚲", "🛵", "🏍️", "🚂", "🚆", "✈️", "🚀", "🚁", "⛵", "🚢", "🏠", "🏡", "🏢", "🏰", "🗼", "🗽", "🌍" },
        new[] { "💡", "🔦", "🕯️", "📱", "💻", "⌨️", "🖥️", "🖨️", "📷", "📺", "⏰", "⌚", "🔋", "🔌", "💰", "💎", "🔑", "🔒", "🎁", "🎈", "📚", "✏️", "📝", "✉️", "📦", "🛒", "🧸" },
        new[] { "❤️", "💯", "✅", "❌", "❓", "❗", "⚠️", "🚫", "♻️", "🔴", "🟠", "🟡", "🟢", "🔵", "🟣", "⚫", "⚪", "⬆️", "⬇️", "⬅️", "➡️", "➕", "➖", "✖️", "➗", "♠️", "♥️", "♦️", "♣️" }
    };

    public float Height
    {
        get
        {
            if (!Application.isMobilePlatform)
                return Mathf.Min(DesktopPreviewHeight, ((RectTransform)canvas.transform).rect.height * .65f);
            float height = ChatComposerLayout.KeyboardHeight(canvas,
                keyboardPixels > 0 ? keyboardPixels : lastKeyboardPixels);
            return height > 0 ? height : ((RectTransform)canvas.transform).rect.height * .4f;
        }
    }
    public bool IsOpen => emojiMode;
    public float ReservedHeight => emojiMode || nativeVisible || awaitingNative ? Height : 0;

    public void Initialize(ChatComposerView composer)
    {
        owner = composer;
        canvas = GetComponentInParent<Canvas>().rootCanvas;
        editor = owner.Input.GetComponent<TMP_InputField>();
        // Input text stays raw Unicode. Sprite fallback supplies glyphs missing
        // from its font without introducing markup into the editable value.
        ChatEmojiCatalog.PrepareInput(editor);
        owner.Input.OnFocusChanged += FocusChanged;
        editor.onSelect.AddListener(EditorSelected);
        MobileInput.OnKeyboardAction += KeyboardChanged;
        CloseButton.onClick.AddListener(Close);
        BackspaceButton.onClick.AddListener(Backspace);
        EmojiTab.onClick.AddListener(() => SelectTab(false));
        StickerTab.onClick.AddListener(() => SelectTab(true));
        // Native input needs the focus hooks immediately. The picker grids can wait.
        EmojiPage.SetActive(false);
        StickerPage.SetActive(false);
        SectionTitle.gameObject.SetActive(false);
        SetVisible(false);
    }

    private void PrepareEmojiPage()
    {
        if (sectionCells != null) return;
        for (int i = 0; i < Categories.Length; i++)
        { int category = i; Categories[i].onClick.AddListener(() => ShowCategory(category)); }
        foreach (var value in PlayerPrefs.GetString(PrefsKeys.ChatRecentEmoji, "").Split('|'))
            if (!string.IsNullOrEmpty(value) && IsSupported(value) && recent.Count < 36) recent.Add(value);
        EmojiTemplate.gameObject.SetActive(false);
        EmojiTab.GetComponentInChildren<TMP_Text>(true).text = "ایموجی";
        StickerTab.GetComponentInChildren<TMP_Text>(true).text = "استیکر";
        sectionCells = new List<Button>[Emojis.Length];
        for (int i = 0; i < Emojis.Length; i++)
        {
            sectionCells[i] = new List<Button>();
            var section = EmojiSections.Sections[i];
            section.Heading.text = Titles[i];
            foreach (var button in section.Grid.GetComponentsInChildren<Button>(true))
                if (button != EmojiTemplate) sectionCells[i].Add(button);
            PopulateSection(i, i == 0 && recent.Count > 0 ? recent.ToArray() : Emojis[i]);
        }
        EmojiSections.SelectionChanged += CategorySelected;
        EmojiSections.Initialize();
        CategorySelected(0);
    }

    private static bool IsSupported(string emoji)
    {
        foreach (var category in Emojis)
            if (Array.IndexOf(category, emoji) >= 0) return true;
        return false;
    }

    private void EditorSelected(string _) => FocusChanged(true);
    private void FocusChanged(bool value)
    {
        focused = value;
        if (!value || MobileInputField.NativeViewsSuspended) return;
        Activate();
        emojiMode = false;
        awaitingNative = Application.platform == RuntimePlatform.Android;
        nativeRequestedAt = Time.unscaledTime;
        RememberTab();
        // Preparing this behind the native Android view avoids a blank frame
        // when switching the system keyboard off.
        SetVisible(false);
        Visibility.blocksRaycasts = false;
    }

    private void RememberTab() => tabAtOpen = FooterMenu.Instance != null ? FooterMenu.Instance.CurrentTab : -1;

    private void KeyboardChanged(bool visible, int pixels)
    {
        if (owner == null || !owner.isActiveAndEnabled || activeKeyboard != this || MobileInputField.NativeViewsSuspended) return;
        if (visible && focused)
        {
            nativeVisible = true;
            awaitingNative = false;
            // Ignore transient navigation-bar/inset heights during Android IME transitions.
            if (pixels * MobileInput.GetScreenScale() >= Screen.height * .2f)
                keyboardPixels = lastKeyboardPixels = pixels;
            Resize();
            SetVisible(emojiMode);
            Visibility.blocksRaycasts = emojiMode;
        }
        else if (!visible)
        {
            nativeVisible = false;
            awaitingNative = false;
            SetVisible(emojiMode);
        }
    }

    private void Activate()
    {
        if (activeKeyboard != null && activeKeyboard != this) activeKeyboard.Close();
        activeKeyboard = this;
    }

    public void Toggle()
    {
        if (MobileInputField.NativeViewsSuspended) return;
        Activate();
        if (emojiMode)
        {
            emojiMode = false;
            SetVisible(false);
            awaitingNative = Application.platform == RuntimePlatform.Android;
            nativeRequestedAt = Time.unscaledTime;
            Visibility.blocksRaycasts = false;
            owner.Input.SetFocus(true);
            return;
        }
        emojiMode = true;
        awaitingNative = false;
        RememberTab();
        Resize();
        if (sectionCells == null) SelectTab(false);
        SetVisible(true);
        Visibility.blocksRaycasts = true;
        if (stickers) StickerPicker.Reveal();
        owner.Input.SetFocus(false);
        if (UnityEngine.EventSystems.EventSystem.current != null)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
    }

    public static void CloseActive()
    {
        if (activeKeyboard != null) activeKeyboard.Close();
    }

    public void Close()
    {
        if (activeKeyboard == this) activeKeyboard = null;
        emojiMode = nativeVisible = focused = awaitingNative = false;
        SetVisible(false);
        if (owner != null && owner.Input != null) owner.Input.SetFocus(false);
    }

    private void Update()
    {
        if (owner == null) return;
        if (awaitingNative && Time.unscaledTime - nativeRequestedAt > 1.5f)
        { awaitingNative = false; SetVisible(emojiMode); }
        if (!owner.isActiveAndEnabled || (Application.isMobilePlatform && !owner.Input.Visible) ||
            (tabAtOpen >= 0 && FooterMenu.Instance != null && FooterMenu.Instance.CurrentTab != tabAtOpen))
        {
            if (emojiMode || nativeVisible || awaitingNative) Close();
            return;
        }
        if (emojiMode && UnityEngine.Input.GetKeyDown(KeyCode.Escape)) Close();
        if (emojiMode || nativeVisible || awaitingNative) Resize();
    }

    private void Resize()
    {
        Panel.anchorMin = Vector2.zero;
        Panel.anchorMax = new Vector2(1, 0);
        Panel.pivot = new Vector2(.5f, 0);
        Panel.anchoredPosition = Vector2.zero;
        Panel.localScale = Vector3.one;
        Panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Height);

    }

    private void SetVisible(bool value)
    {
        // The backing layout remains prepared, but only emoji mode is rendered.
        // Delayed native keyboard events must never expose a strip over navigation.
        value &= emojiMode;
        Visibility.alpha = value ? 1 : 0;
        if (value) transform.SetAsLastSibling();
        Visibility.interactable = value && emojiMode;
        Visibility.blocksRaycasts = value && emojiMode;
    }

    private bool stickersPrepared;
    private void SelectTab(bool sticker)
    {
        stickers = sticker;
        EmojiPage.SetActive(!sticker);
        StickerPage.SetActive(sticker);
        CategoryBar.SetActive(!sticker);
        StickerPacksBar.SetActive(sticker);
        if (!sticker) PrepareEmojiPage();
        else if (!stickersPrepared)
        {
            StickerPicker.Initialize(owner, SectionTitle);
            stickersPrepared = true;
        }
        EmojiTab.GetComponentInChildren<TMP_Text>().color = sticker ? Color.gray : SelectedColor;
        StickerTab.GetComponentInChildren<TMP_Text>().color = sticker ? SelectedColor : Color.gray;
        BackspaceButton.gameObject.SetActive(!sticker);
        SectionTitle.text = sticker ? "استیکرهای اخیر" : Titles[currentCategory];
        if (sticker) StickerPicker.Reveal();
        else EmojiSections.Rebuild();
    }

    private int currentCategory;
    private void ShowCategory(int category) => EmojiSections.JumpTo(category);

    private void CategorySelected(int category)
    {
        currentCategory = category;
        for (int i = 0; i < Categories.Length; i++)
            Categories[i].transform.Find("Selected").gameObject.SetActive(i == category);
    }

    private void PopulateSection(int index, string[] values)
    {
        var cells = sectionCells[index];
        var section = EmojiSections.Sections[index];
        for (int i = 0; i < values.Length; i++)
        {
            if (i == cells.Count) cells.Add(Instantiate(EmojiTemplate, section.Grid.transform, false));
            string emoji = values[i];
            var button = cells[i];
            button.gameObject.SetActive(true);
            var image = button.transform.Find("Emoji").GetComponent<Image>();
            if (ChatEmojiCatalog.TryGetSprite(emoji, out var sprite)) image.sprite = sprite;
            image.preserveAspect = true;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => Insert(emoji));
        }
        for (int i = values.Length; i < cells.Count; i++) cells[i].gameObject.SetActive(false);
    }

    private void Insert(string emoji)
    {
        string text = owner.Input.Text ?? "";
        int start = Mathf.Clamp(Math.Min(editor.selectionStringFocusPosition, editor.selectionStringAnchorPosition), 0, text.Length);
        int end = Mathf.Clamp(Math.Max(editor.selectionStringFocusPosition, editor.selectionStringAnchorPosition), start, text.Length);
        string updated = text.Remove(start, end - start).Insert(start, emoji);
        if (editor.characterLimit > 0 && updated.Length > editor.characterLimit) return;
        owner.Input.Text = updated;
        editor.stringPosition = editor.selectionStringFocusPosition = start + emoji.Length;
        owner.Input.SetCaret(start + emoji.Length);
        recent.Remove(emoji); recent.Insert(0, emoji);
        if (recent.Count > 36) recent.RemoveAt(recent.Count - 1);
        PlayerPrefs.SetString(PrefsKeys.ChatRecentEmoji, string.Join("|", recent));
        var position = EmojiSections.Capture();
        PopulateSection(0, recent.ToArray());
        EmojiSections.Rebuild();
        EmojiSections.Restore(position);
    }

    private void Backspace()
    {
        string text = owner.Input.Text ?? "";
        int start = Mathf.Clamp(Math.Min(editor.selectionStringFocusPosition, editor.selectionStringAnchorPosition), 0, text.Length);
        int end = Mathf.Clamp(Math.Max(editor.selectionStringFocusPosition, editor.selectionStringAnchorPosition), start, text.Length);
        if (start == end && start > 0)
            start = ChatEmojiEditing.PreviousElementStart(text, start);
        if (start == end) return;
        owner.Input.Text = text.Remove(start, end - start);
        editor.stringPosition = editor.selectionStringFocusPosition = start;
        owner.Input.SetCaret(start);
    }

    private void OnDestroy()
    {
        if (activeKeyboard == this) activeKeyboard = null;
        MobileInput.OnKeyboardAction -= KeyboardChanged;
        if (EmojiSections != null) EmojiSections.SelectionChanged -= CategorySelected;
        if (owner != null && owner.Input != null) owner.Input.OnFocusChanged -= FocusChanged;
        if (editor != null) editor.onSelect.RemoveListener(EditorSelected);
    }
}
