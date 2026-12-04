using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using RTLTMPro;
using Tetra;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Spotlights the current tutorial control and consumes input everywhere else.</summary>
public sealed class PalaceTutorialGuide : MonoBehaviour
{
    [Header("Spotlight")]
    [SerializeField, Range(0f, 1f)] private float overlayOpacity = .83f;
    [SerializeField] private Color outlineColor = new Color32(246, 191, 82, 255);
    [SerializeField, Min(0f)] private float outlineWidth = 4f;
    [SerializeField, Min(0f)] private float instructionGap = 24f;
    [SerializeField, Min(14f)] private float instructionFontSize = 42f;
    [SerializeField] private TMP_FontAsset instructionFont;

    [Header("Persian instructions")]
    [SerializeField] private string visitHome = "برای باز کردن صندوق اول، روی خانه بزن.";
    [SerializeField] private string openChest = "اولین صندوقت آماده‌ست. روی صندوق بزن تا بازش کنی.";
    [SerializeField] private string continueLabel = "ادامه";
    [SerializeField] private string chestRewards = "کارت‌های اولین ارتقا رو گرفتی. روی ادامه بزن.";
    [SerializeField] private string visitPalace = "روی قصر بزن تا از کارت‌هات استفاده کنیم.";
    [SerializeField] private string confirmPalace = "روی ارتقا بزن تا سطح قصر رو تأیید کنی.";
    [SerializeField] private string selectTable = "کارت‌های میز آماده‌ان. روی میز بزن.";
    [SerializeField] private string selectRug = "کارت‌های فرش آماده‌ان. روی فرش بزن.";
    [SerializeField] private string upgradeItem = "حالا روی دکمهٔ ارتقا بزن.";

    private readonly Vector3[] corners = new Vector3[4];
    private readonly List<RaycastResult> hits = new List<RaycastResult>();
    private readonly Image[] shades = new Image[4];
    private readonly Image[] edges = new Image[4];
    private FooterMenu footer;
    private PalaceInventoryView palace;
    private MenuChestSlots slots;
    private MenuChestFlow chestFlow;
    private JObject state;
    private Button target, hotspot;
    private RectTransform overlay, canvasBounds;
    private TMP_Text hint;
    private EventSystem eventSystem;
    private PointerEventData probe;
    private float pulseStarted;

    internal bool IsShowing => overlay && overlay.gameObject.activeInHierarchy;
    internal string ContinueLabel => continueLabel;

    internal static bool IsFirstChestPending(JObject snapshot) =>
        (bool?)snapshot?["PalaceTutorialEnabled"] == true &&
        snapshot["Slots"] is JArray chests &&
        chests.OfType<JObject>().Any(chest => (bool?)chest["FirstChest"] == true);

    internal static int PendingUpgradeItem(JObject snapshot)
    {
        if ((bool?)snapshot?["PalaceTutorialEnabled"] != true ||
            !(snapshot["PalaceTutorial"] is JObject tutorial)) return 0;

        int id = (int)tutorial["ItemId"];
        int level = (int?)snapshot["Items"]?[id.ToString()]?["Level"] ?? 0;
        return level == (int)tutorial["FromLevel"] ? id : 0;
    }

    private void Start()
    {
        footer = GetComponent<FooterMenu>();
        palace = footer.cosmeticsPanel.GetComponent<PalaceInventoryView>();
        slots = FindFirstObjectByType<MenuChestSlots>(FindObjectsInactive.Include);
        if (slots) chestFlow = slots.GetComponent<MenuChestFlow>();
        GachaService.StateChanged += ReadState;
        ReadState();
    }

    private void OnDisable() => Hide();
    private void OnDestroy()
    {
        GachaService.StateChanged -= ReadState;
        if (overlay) Destroy(overlay.gameObject);
    }

    private void ReadState() => state = GachaService.StateSnapshot;

    private void LateUpdate()
    {
        RectTransform nextRect = FindTarget(out string message);
        var next = nextRect ? nextRect.GetComponent<Button>() : null;
        if (!next || !next.IsActive() || !next.IsInteractable() ||
            !next.TryGetComponent<RectTransform>(out var rect) || !IsExposed(next, rect))
        {
            Hide();
            return;
        }

        var canvas = next.GetComponentInParent<Canvas>().rootCanvas;
        if (!overlay) BuildOverlay(canvas);
        Rect opening = ScreenRelativeBounds(rect);
        opening = Rect.MinMaxRect(
            Mathf.Max(opening.xMin, 0), Mathf.Max(opening.yMin, 0),
            Mathf.Min(opening.xMax, canvasBounds.rect.width), Mathf.Min(opening.yMax, canvasBounds.rect.height));
        if (opening.width < 1f || opening.height < 1f)
        {
            Hide();
            return;
        }

        if (target != next)
        {
            target = next;
            pulseStarted = Time.unscaledTime;
        }

        overlay.gameObject.SetActive(true);
        if (EventSystem.current && EventSystem.current.currentSelectedGameObject != hotspot.gameObject)
            EventSystem.current.SetSelectedGameObject(hotspot.gameObject);

        SetRect((RectTransform)hotspot.transform, opening);
        LayoutSpotlight(opening, message);
    }

    private RectTransform FindTarget(out string message)
    {
        message = null;
        if (!palace || !palace.TutorialTextStyle) return null;

        // A committed receipt can still be finished while the connection is being restored.
        if (chestFlow && chestFlow.TutorialRewardTarget)
        {
            message = chestRewards;
            return chestFlow.TutorialRewardTarget;
        }

        if (!TetraServer.IsOnline || !GachaService.IsReady || GachaService.IsLocked ||
            RewardTransitionData.DeferMatchChestAnimation || footer.IsTutorialBlocked ||
            (chestFlow && chestFlow.IsShowingChestUI)) return null;

        if (IsFirstChestPending(state))
        {
            if (footer.IsHomeTabSelected)
            {
                message = openChest;
                return slots ? slots.TutorialTarget : null;
            }
            message = visitHome;
            return footer.homeBackground.image ? footer.homeBackground.image.rectTransform : null;
        }

        int itemId = PendingUpgradeItem(state);
        if (itemId == 0) return null;
        if (!footer.IsPalaceTabSelected)
        {
            message = visitPalace;
            return footer.cosmeticsBackground.image ? footer.cosmeticsBackground.image.rectTransform : null;
        }

        // The story has its own dimmer and artwork. Only forward input to its Next button.
        if (palace.TutorialStoryTarget) return palace.TutorialStoryTarget;
        if (palace.TutorialPalaceLevelTarget)
        {
            message = confirmPalace;
            return palace.TutorialPalaceLevelTarget;
        }

        var item = palace.GetTutorialTarget(itemId, out bool isUpgradeButton);
        message = isUpgradeButton ? upgradeItem : itemId == 1 ? selectTable : selectRug;
        return item;
    }

    private bool IsExposed(Button button, RectTransform rect)
    {
        var canvas = button.GetComponentInParent<Canvas>();
        var current = EventSystem.current;
        if (!current || !canvas) return false;
        if (eventSystem != current)
        {
            eventSystem = current;
            probe = new PointerEventData(current);
        }
        Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        probe.position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
        current.RaycastAll(probe, hits);
        foreach (var hit in hits)
        {
            var hitTransform = hit.gameObject.transform;
            if (overlay && (hitTransform == overlay || hitTransform.IsChildOf(overlay))) continue;
            return ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit.gameObject) == button.gameObject;
        }
        return false;
    }

    private void Hide()
    {
        if (!overlay || !overlay.gameObject.activeSelf) return;
        if (EventSystem.current && EventSystem.current.currentSelectedGameObject == hotspot.gameObject)
            EventSystem.current.SetSelectedGameObject(null);
        overlay.gameObject.SetActive(false);
        target = null;
    }

    private void BuildOverlay(Canvas root)
    {
        canvasBounds = (RectTransform)root.transform;
        overlay = CreateRect("PalaceTutorialOverlay", canvasBounds);
        Stretch(overlay, Vector2.zero, Vector2.one);
        var canvas = overlay.gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingLayerID = root.sortingLayerID;
        canvas.sortingOrder = short.MaxValue;
        overlay.gameObject.AddComponent<GraphicRaycaster>();

        var blocker = overlay.gameObject.AddComponent<Image>();
        blocker.color = Color.clear;
        blocker.canvasRenderer.cullTransparentMesh = false;
        for (int i = 0; i < shades.Length; i++)
        {
            var image = CreateRect("Shade", overlay).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            shades[i] = image;
            edges[i] = CreateRect("Outline", overlay).gameObject.AddComponent<Image>();
            edges[i].raycastTarget = false;
        }

        hint = AddLabel("Instruction", overlay, palace.TutorialTextStyle, string.Empty);
        if (instructionFont) hint.font = instructionFont;
        var hitArea = CreateRect("TutorialHitArea", overlay).gameObject.AddComponent<Image>();
        hitArea.color = Color.clear;
        hitArea.canvasRenderer.cullTransparentMesh = false;
        hotspot = hitArea.gameObject.AddComponent<Button>();
        hotspot.targetGraphic = hitArea;
        hotspot.transition = Selectable.Transition.None;
        hotspot.navigation = new Navigation { mode = Navigation.Mode.None };
        hotspot.onClick.AddListener(() =>
        {
            if (target && target.IsActive() && target.IsInteractable() &&
                IsExposed(target, (RectTransform)target.transform))
                target.onClick.Invoke();
        });
    }

    private void LayoutSpotlight(Rect opening, string message)
    {
        Rect screen = canvasBounds.rect;
        float width = screen.width;
        float height = screen.height;
        float footerTop = footer.footerContainer ?
            Mathf.Clamp(ScreenRelativeBounds(footer.footerContainer).yMax, 0f, height) : 0f;
        bool decorate = !string.IsNullOrEmpty(message);
        for (int i = 0; i < shades.Length; i++)
        {
            shades[i].gameObject.SetActive(decorate || (i == 0 && footerTop > 0f));
            shades[i].color = new Color(0, 0, 0, overlayOpacity);
            edges[i].gameObject.SetActive(decorate && outlineWidth > 0f);
        }
        hint.gameObject.SetActive(decorate);
        if (!decorate)
        {
            SetRect(shades[0].rectTransform, new Rect(0, 0, width, footerTop));
            return;
        }

        SetRect(shades[0].rectTransform, Rect.MinMaxRect(0, 0, width, opening.yMin));
        SetRect(shades[1].rectTransform, Rect.MinMaxRect(0, opening.yMax, width, height));
        SetRect(shades[2].rectTransform, Rect.MinMaxRect(0, opening.yMin, opening.xMin, opening.yMax));
        SetRect(shades[3].rectTransform, Rect.MinMaxRect(opening.xMax, opening.yMin, width, opening.yMax));

        float line = Mathf.Min(outlineWidth, Mathf.Min(opening.width, opening.height) * .5f);
        SetRect(edges[0].rectTransform, new Rect(opening.xMin, opening.yMin, opening.width, line));
        SetRect(edges[1].rectTransform, new Rect(opening.xMin, opening.yMax - line, opening.width, line));
        SetRect(edges[2].rectTransform, new Rect(opening.xMin, opening.yMin, line, opening.height));
        SetRect(edges[3].rectTransform, new Rect(opening.xMax - line, opening.yMin, line, opening.height));
        float elapsed = Time.unscaledTime - pulseStarted;
        Color border = outlineColor;
        if (elapsed < 2f) border.a *= .8f + .2f * Mathf.Cos(elapsed * Mathf.PI * 2f);
        foreach (var edge in edges) edge.color = border;

        float margin = width * .06f;
        float textHeight = Mathf.Max(instructionFontSize * 2f, width * .1f);
        float above = opening.yMax + instructionGap;
        float below = opening.yMin - instructionGap - textHeight;
        float textBottom = above + textHeight <= height - margin ? above : below;
        textBottom = Mathf.Clamp(textBottom, Mathf.Max(margin, footerTop + instructionGap), height - margin - textHeight);
        SetRect(hint.rectTransform, new Rect(margin, textBottom, width - margin * 2f, textHeight));
        hint.fontSizeMax = instructionFontSize;
        if (hint.text != message) hint.text = message;
    }

    private Rect ScreenRelativeBounds(RectTransform rect)
    {
        rect.GetWorldCorners(corners);
        Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        foreach (Vector3 corner in corners)
        {
            Vector2 point = (Vector2)canvasBounds.InverseTransformPoint(corner) - canvasBounds.rect.min;
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private static void SetRect(RectTransform rect, Rect area)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = area.position;
        rect.sizeDelta = area.size;
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static TMP_Text AddLabel(string name, Transform parent, TMP_Text style, string text)
    {
        var rect = CreateRect(name, parent);
        var label = rect.gameObject.AddComponent<RTLTextMeshPro>();
        label.font = style.font;
        label.color = Color.white;
        label.alignment = TextAlignmentOptions.Center;
        label.enableAutoSizing = true;
        label.fontSizeMin = 14;
        label.fontSizeMax = 42;
        label.raycastTarget = false;
        label.text = text;
        return label;
    }

    internal static Button AddContinueButton(Transform parent, TMP_Text style, string text, Action click)
    {
        var rect = CreateRect("FirstChestContinue", parent);
        Stretch(rect, new Vector2(.28f, .08f), new Vector2(.72f, .145f));
        var image = rect.gameObject.AddComponent<Image>();
        image.color = new Color32(85, 107, 30, 255);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => click());
        var label = AddLabel("Label", rect, style, text);
        Stretch(label.rectTransform, new Vector2(.05f, .04f), new Vector2(.95f, .96f));
        return button;
    }
}
