using Tetra.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Presentation-only bottom drawer for the ProfilePanel prefab.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public sealed class ProfilePalaceDrawer : MonoBehaviour,
    IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
{
    [SerializeField] private Button arrowButton;
    [SerializeField] private RectTransform arrowIcon;
    [SerializeField] private ScrollRect profileScroll;
    [SerializeField] private CanvasGroup profileInput;
    [SerializeField] private RectTransform palaceItemsRoot;
    [SerializeField] private GameObject palaceNotEnoughPercent;
    [Header("Palace Summary")]
    [SerializeField] private TMPro.TMP_Text palaceLevelText;
    [SerializeField] private TMPro.TMP_Text palaceItemsProgressText;
    [Tooltip("Part of the full-size palace sheet visible below the profile when closed.")]
    [SerializeField, Range(0.1f, 0.6f)] private float peekFraction = 0.3f;
    [SerializeField, Min(0.05f)] private float animationDuration = 0.3f;
    [SerializeField, Range(0.05f, 0.5f)] private float dragCommitFraction = 0.12f;

    private RectTransform drawer;
    private RectTransform area;
    private float progress;
    private float target;
    private float animationStart;
    private float animationTime;
    private bool animating;
    private bool dragging;
    private int pointerId;
    private float dragStartY;
    private float dragStartProgress;
    private float lastDragY;
    private float lastDragTime;
    private float dragVelocity;
    private bool originalInteractable;
    private bool originalBlocksRaycasts;
    private PalaceUpgradeItem[] palaceItems;
    private readonly System.Collections.Generic.Dictionary<PalaceUpgradeItem, (Vector2 min, Vector2 max, Vector3 scale)>
        defaultPlacement = new();

    internal RectTransform PalaceItemsRoot => palaceItemsRoot;
    internal (Vector2 min, Vector2 max, Vector3 scale) GetDefaultPlacement(PalaceUpgradeItem view)
    {
        if (!defaultPlacement.TryGetValue(view, out var home))
        {
            var rect = (RectTransform)view.transform;
            home = (rect.anchorMin, rect.anchorMax, view.FlipRoot.localScale);
            defaultPlacement.Add(view, home);
        }
        return home;
    }

    public bool IsOpen => target > 0.5f;
    public float OpenFraction => progress;

    private readonly PlayerEngagementAnalytics.PalaceVisit analyticsVisit = new();
    private string visitOwner;
    private bool visitReady;

    public void ShowPalace(FlexData profile, bool isSelfProfile = false)
    {
        analyticsVisit.SetVisible(false, visitOwner, "profile");
        visitReady = false;
        visitOwner = isSelfProfile ? "self" : "other";
        UpdatePalaceSummary(profile);
        bool isLocked = profile != null && profile["Stats"]["PalaceCompletionPercent"].asIntDef(0) < 10;
        if (palaceNotEnoughPercent != null)
        {
            if (isLocked)
            {
                var message = palaceNotEnoughPercent.GetComponentInChildren<TMPro.TMP_Text>(true);
                if (message != null)
                    message.text = isSelfProfile ? "قصرتان آماده نیست" : "قصر این کاربر آماده نیست";
            }
            palaceNotEnoughPercent.SetActive(isLocked);
        }
        if (palaceItemsRoot != null)
            palaceItemsRoot.gameObject.SetActive(!isLocked);

        if (isLocked)
        {
            gameObject.SetActive(palaceNotEnoughPercent != null);
            return;
        }

        FlexData palace = profile?["Palace"];
        int roomStage = palace?["RoomStage"].asIntDef(-1) ?? -1;
        if (roomStage < 0 || !palaceItemsRoot)
        {
            gameObject.SetActive(false);
            return;
        }

        palaceItems ??= palaceItemsRoot.GetComponentsInChildren<PalaceUpgradeItem>(true);
        // LayoutJson is a projection for clients that predate rotation.
        var layout = PalaceLayoutData.Decode(palace["LayoutJsonV3"].asStringDef("")) ??
            PalaceLayoutData.Decode(palace["LayoutJson"].asStringDef(""));
        FlexData items = palace["Items"];
        foreach (var view in palaceItems)
        {
            if (view.itemId == PalaceInventoryView.RoomViewId)
            {
                // Stage zero uses the first room sprite as the background for the locked furnishing.
                view.ShowInProfile(Mathf.Max(1, roomStage), 1, locked: false, color: palace["RoomColor"].asStringDef(""));
                continue;
            }

            PalaceLayoutData.Uids.TryGetValue(view.name, out var uid);
            // This drawer is reused across profiles, including accounts without a saved layout.
            var pose = uid == null ? null : layout?.Find(uid);
            if (uid != null && PalaceLayoutData.RotationOf(uid) == AvrinGames.Palace.PalaceRotation.Views)
            {
                string side = PalaceLayoutData.ViewUid(pose?.rot ?? PalaceLayoutData.HomeRotation(uid));
                view.ShowViewOf(System.Array.Find(palaceItems, other =>
                    PalaceLayoutData.Uids.TryGetValue(other.name, out var otherUid) && otherUid == side));
            }
            FlexData item = items[view.itemId];
            bool owned = roomStage > 0 && item["Owned"].asBoolDef(false);
            int startLevel = item["StartLevel"].asIntDef(1);
            int level = owned ? item["Level"].asIntDef(startLevel) : startLevel;
            view.ShowInProfile(level, startLevel, locked: !owned, color: owned ? item["Color"].asStringDef("") : null);
            if (uid == null) continue;
            var rect = (RectTransform)view.transform;
            var home = GetDefaultPlacement(view);
            var offset = pose == null ? Vector2.zero : PalaceLayoutData.Offset(pose);
            rect.anchorMin = home.min + offset;
            rect.anchorMax = home.max + offset;
            view.FlipRoot.localScale = home.scale;
            view.ApplyPose(pose ?? new AvrinGames.Palace.PalacePlacedItem
                { uid = uid, flip = home.scale.x < 0, rot = PalaceLayoutData.HomeRotation(uid) });
            if (uid == "carpet") rect.SetAsFirstSibling();
        }

        visitReady = true;
        gameObject.SetActive(true);
    }

    private void UpdatePalaceSummary(FlexData profile)
    {
        int roomStage = profile?["Palace"]["RoomStage"].asIntDef(-1) ?? -1;
        if (palaceLevelText) palaceLevelText.text = roomStage >= 0 ? AvrinGames.Palace.PalaceText.Digits(roomStage) : "—";
        if (palaceItemsProgressText)
            palaceItemsProgressText.text = profile == null ? "—" : AvrinGames.Palace.PalaceText.Digits(profile["Stats"]["PalaceCompletionPercent"].asIntDef(0)) + "٪";
    }

    private void Awake()
    {
        drawer = (RectTransform)transform;
        area = drawer.parent as RectTransform;
        GachaText.DetachLocalization(palaceLevelText, palaceItemsProgressText);
    }

    private void OnEnable()
    {
        if (profileInput != null)
        {
            originalInteractable = profileInput.interactable;
            originalBlocksRaycasts = profileInput.blocksRaycasts;
        }
        if (arrowButton != null)
            arrowButton.onClick.AddListener(Toggle);
        dragging = animating = false;
        target = 0f;
        Apply(0f);
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) analyticsVisit.SetVisible(false, visitOwner, "profile");
    }

    private void OnDisable()
    {
        analyticsVisit.SetVisible(false, visitOwner, "profile");
        if (arrowButton != null)
            arrowButton.onClick.RemoveListener(Toggle);
        dragging = animating = false;
        target = 0f;
        Apply(0f);
    }

    public void Toggle() => SetOpen(!IsOpen);
    public void Open() => SetOpen(true);
    public void Close() => SetOpen(false);

    public void SetOpen(bool open)
    {
        if (!isActiveAndEnabled || drawer == null || area == null)
            return;
        dragging = false;
        target = open ? 1f : 0f;
        animationStart = progress;
        animationTime = 0f;
        animating = true;
        if (profileScroll != null)
            profileScroll.StopMovement();
    }

    private void Update()
    {
        analyticsVisit.SetVisible(visitReady && progress >= 0.99f, visitOwner, "profile");
        if (!animating)
            return;
        animationTime += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(animationTime / Mathf.Max(0.05f, animationDuration));
        Apply(Mathf.Lerp(animationStart, target, 1f - Mathf.Pow(1f - t, 3f)));
        if (t >= 1f)
            animating = false;
    }

    private void LateUpdate()
    {
        // Only a viewport resize changes the sheet's height, never its opening progress.
        if (area != null && drawer != null
            && !Mathf.Approximately(drawer.rect.height, area.rect.height))
            Apply(progress);
    }

    private void Apply(float value)
    {
        if (drawer == null || area == null)
            return;
        progress = Mathf.Clamp01(value);
        // A full-height sheet slides under the clip. Its bounds do not expand as it opens.
        Vector2 topLeft = new Vector2(0f, 1f);
        Vector2 topRight = Vector2.one;
        Vector2 topPivot = new Vector2(0.5f, 1f);
        if (drawer.anchorMin != topLeft) drawer.anchorMin = topLeft;
        if (drawer.anchorMax != topRight) drawer.anchorMax = topRight;
        if (drawer.pivot != topPivot) drawer.pivot = topPivot;
        Vector2 size = new Vector2(0f, area.rect.height);
        if (drawer.sizeDelta != size) drawer.sizeDelta = size;
        float travel = area.rect.height * (1f - peekFraction);
        drawer.anchoredPosition = new Vector2(0f, -travel * (1f - progress));
        if (arrowIcon != null)
            arrowIcon.localRotation = Quaternion.Euler(0f, 0f, 180f * progress);
        if (profileInput != null)
        {
            bool available = progress <= 0.001f;
            profileInput.interactable = available && originalInteractable;
            profileInput.blocksRaycasts = available && originalBlocksRaycasts;
        }
    }

    private bool LocalPoint(PointerEventData data, Vector2 screen, out Vector2 point)
    {
        point = Vector2.zero;
        return area != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(
            area, screen, data.pressEventCamera, out point);
    }

    public void OnInitializePotentialDrag(PointerEventData data) => data.useDragThreshold = true;

    public void OnBeginDrag(PointerEventData data)
    {
        if (data.button != PointerEventData.InputButton.Left || dragging
            || !LocalPoint(data, data.pressPosition, out Vector2 point))
            return;
        pointerId = data.pointerId;
        dragging = true;
        animating = false;
        dragStartY = lastDragY = point.y;
        dragStartProgress = progress;
        lastDragTime = Time.unscaledTime;
        dragVelocity = 0f;
        // A drag that started on the Button must not become a click on release.
        data.eligibleForClick = false;
        if (profileScroll != null)
            profileScroll.StopMovement();
    }

    public void OnDrag(PointerEventData data)
    {
        if (!dragging || data.pointerId != pointerId
            || !LocalPoint(data, data.position, out Vector2 point))
            return;
        float travel = Mathf.Max(1f, area.rect.height * (1f - peekFraction));
        float elapsed = Time.unscaledTime - lastDragTime;
        if (elapsed > 0.001f)
            dragVelocity = (point.y - lastDragY) / travel / elapsed;
        lastDragY = point.y;
        lastDragTime = Time.unscaledTime;
        Apply(dragStartProgress + (point.y - dragStartY) / travel);
        data.eligibleForClick = false;
    }

    public void OnEndDrag(PointerEventData data)
    {
        if (!dragging || data.pointerId != pointerId)
            return;
        data.eligibleForClick = false;
        float displacement = progress - dragStartProgress;
        bool open = progress >= 0.5f;
        if (Time.unscaledTime - lastDragTime < 0.12f && Mathf.Abs(dragVelocity) > 1f)
            open = dragVelocity > 0f;
        else if (Mathf.Abs(displacement) >= dragCommitFraction)
            open = displacement > 0f;
        SetOpen(open);
    }

    public void OnScroll(PointerEventData data)
    {
        if (dragging || Mathf.Abs(data.scrollDelta.y) < 0.01f)
            return;
        SetOpen(data.scrollDelta.y > 0f);
        data.Use();
    }
}
