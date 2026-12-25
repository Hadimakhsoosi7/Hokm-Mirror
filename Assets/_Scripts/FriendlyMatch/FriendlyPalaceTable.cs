using System.Collections.Generic;
using Tetra.Data;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shows the host's palace behind a friendly match, zoomed until its table covers the normal table exactly.
/// The gameplay layout never moves. When every player supports it, the match opens with a camera zoom.
/// Presentation only: any failure leaves the normal table on screen.
/// </summary>
public sealed class FriendlyPalaceTable : MonoBehaviour
{
    private const float FadeSeconds = 0.35f;
    private const float ZoomDelay = 0.35f;
    private const float HudFadeSeconds = 0.4f;
    // Longest time the normal table may stay hidden while waiting for the session or the palace.
    private const float HiddenLimitSeconds = 6f;
    private const int MaxFetches = 3;
    private const float RetrySeconds = 5f;
    // The palace table art has thinner side margins than the normal table art (92.6% against 89.6% of the width).
    private const float TableWidthFit = 0.968f;
    private static readonly Color32 Backdrop = new Color32(38, 22, 12, 255);
    private static readonly string[] HudNames =
    {
        "Table", "PlayerInfoPanel0", "PlayerInfoPanel1", "PlayerInfoPanel2", "PlayerInfoPanel3",
        "ShortMessageBTN", "SettingsAndOptions", "Voice Actions Parent"
    };

    private sealed class Piece
    {
        public PalaceUpgradeItem source;
        public string uid;
        public Image image;
        public RectTransform node;
        public Rect home;
    }

    private Image table;
    private RectTransform tableRect;
    private Image carpet;
    private HokmGameSession session;

    private RectTransform view;
    private CanvasGroup viewGroup;
    private Image backdrop;
    private RectTransform room;
    private readonly List<Piece> pieces = new List<Piece>();
    private readonly List<CanvasGroup> hud = new List<CanvasGroup>();

    // Room proportions from the profile palace.
    private float roomAspect;
    private float tableHeight;
    private Vector2 tableCenter;

    private Vector2 startPosition, endPosition, layoutSize;
    private float startScale = 1f;

    private bool hudHidden;
    private float hiddenSince;
    private int fetches;
    private bool fetching;
    private float nextFetch;
    private bool loaded;
    private bool failed;
    private bool settled;
    private float fade;
    private bool zooming;
    private float zoomTime;

    public static void Attach(Image table, HokmGameSession session)
    {
        if (session == null) return;
        var palace = table.gameObject.AddComponent<FriendlyPalaceTable>();
        palace.table = table;
        palace.tableRect = table.rectTransform;
        palace.session = session;
        var carpetTransform = table.transform.parent.Find("Carpet");
        if (carpetTransform != null) palace.carpet = carpetTransform.GetComponent<Image>();
        // Avoid a flash of the normal table before the zoom starts.
        if (MatchmakingManager.IsFriendlyMatch && MatchmakingManager.UsesTeamLobby) palace.HideHud();
    }

    private void Update()
    {
        if (hudHidden && !loaded && Time.unscaledTime - hiddenSince > HiddenLimitSeconds) ShowHud();
        if (!session.IsPalaceTableResolved) return;
        if (session.PalaceHostAccountId == null) { Stop(); return; }

        // Mixed versions, or a player returning after the opening, start on the table right away.
        bool opening = session.HasPalaceIntro && session.IsMatchIntroPending &&
                       session.PalaceIntroElapsed < HokmGameSession.PalaceIntroSeconds;
        if (!opening && !zooming) ShowHud();

        if (!loaded) { Fetch(); return; }
        if (view.rect.size != layoutSize)
        {
            Layout();
            if (settled) { Place(1f); Cull(); }
        }
        if (settled) return;

        fade = Mathf.Min(1f, fade + Time.unscaledDeltaTime / FadeSeconds);
        viewGroup.alpha = fade;
        if (zooming || (opening && hudHidden)) { Zoom(opening); return; }

        // No zoom: cross-fade from the normal table in place.
        Place(1f);
        SetTableAlpha(1f - fade);
        if (fade >= 1f) Settle();
    }

    private void Zoom(bool opening)
    {
        float elapsed = session.PalaceIntroElapsed;
        if (elapsed < 0f && opening) { Place(0f); return; }
        if (!opening) elapsed = HokmGameSession.PalaceIntroSeconds;

        if (!zooming)
        {
            zooming = true;
            zoomTime = elapsed;
            SetTableAlpha(0f);
        }
        else
        {
            // The session clock moves in 50 Hz steps, so follow render time and correct only real drift.
            zoomTime += Time.unscaledDeltaTime;
            if (Mathf.Abs(zoomTime - elapsed) > 0.25f) zoomTime = elapsed;
        }

        const float length = HokmGameSession.PalaceIntroSeconds;
        float t = Mathf.Clamp01((zoomTime - ZoomDelay) / (length - ZoomDelay - 0.1f));
        Place(t * t * t * (t * (t * 6f - 15f) + 10f));
        SetHudAlpha(Mathf.Clamp01((zoomTime - (length - HudFadeSeconds)) / HudFadeSeconds));
        if (zoomTime < length) return;

        zooming = false;
        viewGroup.alpha = 1f;
        ShowHud();
        Settle();
    }

    // ── Loading ──

    private void Fetch()
    {
        if (failed || fetching || fetches >= MaxFetches || Time.unscaledTime < nextFetch) return;
        // Copy the pictures before anyone can open a profile, which moves the items to that player's layout.
        if (view == null && !Build())
        {
            failed = true;
            session.MarkPalaceViewReady();
            ShowHud();
            return;
        }
        fetching = true;
        fetches++;
        nextFetch = Time.unscaledTime + RetrySeconds;
        // Shares the request with the intro badges.
        var intro = tableRect.parent.GetComponentInChildren<MatchIntroUI>(true);
        if (intro != null) intro.FetchPlayerProfile(session.PalaceHostAccountId, HandleProfile);
        else ProfileManager.FetchUserProfileNetwork(session.PalaceHostAccountId, HandleProfile);
    }

    private void HandleProfile(FlexData response)
    {
        if (this == null) return;
        fetching = false;
        try
        {
            FlexData palace = response?["user"]["profile"]["Palace"];
            if (palace != null && palace["RoomStage"].asIntDef(-1) >= 0) Apply(palace);
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception, this);
            failed = true;
            loaded = false;
        }

        // Never hold the other players for a palace that did not arrive.
        session.MarkPalaceViewReady();
        if (!loaded) ShowHud();
    }

    private void Apply(FlexData palace)
    {
        int stage = palace["RoomStage"].asIntDef(0);
        FlexData items = palace["Items"];
        foreach (var piece in pieces)
        {
            if (piece.uid == null)
            {
                piece.image.sprite = piece.source.GetOwnAppearance(Mathf.Max(1, stage), 1, palace["RoomColor"].asStringDef(""));
                continue;
            }

            FlexData item = items[piece.source.itemId];
            bool owned = stage > 0 && item["Owned"].asBoolDef(false);
            // The table set is always there, otherwise there is nothing to play on.
            bool essential = piece.uid == "table" || piece.uid == "carpet" || piece.uid.StartsWith("chair");
            if (!owned && !essential)
            {
                piece.node.gameObject.SetActive(false);
                continue;
            }
            int startLevel = item["StartLevel"].asIntDef(1);
            piece.image.sprite = piece.source.GetOwnAppearance(
                owned ? item["Level"].asIntDef(startLevel) : startLevel, startLevel,
                owned ? item["Color"].asStringDef("") : null);
        }

        view.gameObject.SetActive(true);
        Layout();
        loaded = true;
    }

    // ── View ──

    // Copies only the pictures of the profile palace, in its default arrangement.
    private bool Build()
    {
        var drawer = tableRect.parent.GetComponentInChildren<ProfilePalaceDrawer>(true);
        if (drawer == null || drawer.PalaceItemsRoot == null) return false;

        PalaceUpgradeItem roomSource = null, tableSource = null;
        var sources = drawer.PalaceItemsRoot.GetComponentsInChildren<PalaceUpgradeItem>(true);
        foreach (var source in sources)
        {
            if (source.itemId == PalaceInventoryView.RoomViewId) roomSource = source;
            else if (UidOf(source) == "table") tableSource = source;
        }
        if (roomSource == null || tableSource == null) return false;

        roomAspect = roomSource.GetComponent<AspectRatioFitter>().aspectRatio;
        var tableHome = (RectTransform)tableSource.transform;
        tableHeight = tableHome.anchorMax.y - tableHome.anchorMin.y;
        tableCenter = Center(tableHome);

        view = NewRect("FriendlyPalace", tableRect.parent);
        view.gameObject.SetActive(false);
        Stretch(view);
        view.SetSiblingIndex(carpet != null ? carpet.transform.GetSiblingIndex() + 1 : 0);
        // Its own canvas keeps the zoom from rebuilding the gameplay UI. No raycaster, so it never takes input.
        view.gameObject.AddComponent<Canvas>();
        viewGroup = view.gameObject.AddComponent<CanvasGroup>();
        viewGroup.alpha = 0f;
        viewGroup.interactable = viewGroup.blocksRaycasts = false;

        backdrop = NewRect("Backdrop", view).gameObject.AddComponent<Image>();
        backdrop.color = Backdrop;
        backdrop.raycastTarget = false;
        Stretch(backdrop.rectTransform);

        room = NewRect("Room", view);
        room.anchorMin = room.anchorMax = new Vector2(0.5f, 0.5f);
        room.pivot = tableCenter;
        pieces.Add(new Piece { source = roomSource, image = Copy(roomSource.itemImage, room) });

        foreach (var source in sources)
        {
            string uid = UidOf(source);
            if (uid == null || source.itemImage == null) continue;
            var node = NewRect(uid, room);
            var visual = NewRect("Visual", node);
            Stretch(visual);
            visual.localScale = source.FlipRoot.localScale;
            var home = (RectTransform)source.transform;
            foreach (Transform child in source.FlipRoot)
            {
                var image = child.GetComponent<Image>();
                if (image == null || !child.gameObject.activeSelf || (image != source.itemImage && !image.enabled)) continue;
                var copy = Copy(image, visual);
                if (image == source.itemImage) 
                    pieces.Add(new Piece
                    {
                        source = source, uid = uid, image = copy, node = node,
                        home = Rect.MinMaxRect(home.anchorMin.x, home.anchorMin.y, home.anchorMax.x, home.anchorMax.y)
                    });
            }
        }
        return true;
    }

    private void Layout()
    {
        layoutSize = view.rect.size;
        Vector2 tableSize = tableRect.rect.size;
        if (layoutSize.x <= 0f || layoutSize.y <= 0f || tableSize.y <= 0f)
        {
            // The canvas has no size yet. Update tries again.
            layoutSize = Vector2.zero;
            return;
        }
        // At scale 1 the palace table is exactly as large as the normal table.
        float height = tableSize.y / tableHeight;
        room.sizeDelta = new Vector2(height * roomAspect, height);
        foreach (var piece in pieces)
        {
            if (piece.uid == null) continue;
            piece.node.anchorMin = piece.node.anchorMax = piece.home.center;
            piece.node.sizeDelta = piece.uid == "table" ? new Vector2(tableSize.x * TableWidthFit, tableSize.y) : new Vector2(piece.home.height, piece.home.height) * height;
        }

        Vector2 center = view.InverseTransformPoint(tableRect.TransformPoint(tableRect.rect.center));
        endPosition = center - view.rect.center;
        // Start with the whole room, cropped only as much as the screen shape needs.
        startScale = Mathf.Max(layoutSize.x / room.sizeDelta.x, layoutSize.y / room.sizeDelta.y);
        startPosition = Vector2.Scale(tableCenter - new Vector2(0.5f, 0.5f), room.sizeDelta) * startScale;
    }

    // Equal scale ratios per step look like constant camera speed. The position is linear in the scale,
    // which keeps one screen point fixed and the room edges outside the screen.
    private void Place(float progress)
    {
        float scale = Mathf.Pow(startScale, 1f - progress);
        float travel = startScale < 0.999f ? (scale - startScale) / (1f - startScale) : 1f;
        room.localScale = new Vector3(scale, scale, 1f);
        room.anchoredPosition = Vector2.LerpUnclamped(startPosition, endPosition, travel);
    }

    private void Settle()
    {
        settled = true;
        Place(1f);
        SetTableAlpha(0f);
        backdrop.enabled = false;
        if (carpet != null) carpet.enabled = false;
        Cull();

        // Card slams shake the table, so the palace has to move with it.
        var shake = UIShakeTest.Instance;
        if (shake == null || shake.targetUIs == null || System.Array.IndexOf(shake.targetUIs, view) >= 0) return;
        var targets = new List<RectTransform>(shake.targetUIs) { view };
        shake.targetUIs = targets.ToArray();
    }

    // Most of the room is outside the screen while playing.
    private void Cull()
    {
        Rect screen = view.rect;
        var corners = new Vector3[4];
        foreach (var image in room.GetComponentsInChildren<Image>())
        {
            image.rectTransform.GetWorldCorners(corners);
            Vector2 min = view.InverseTransformPoint(corners[0]), max = min;
            for (int i = 1; i < 4; i++)
            {
                Vector2 point = view.InverseTransformPoint(corners[i]);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
            image.enabled = screen.Overlaps(Rect.MinMaxRect(min.x, min.y, max.x, max.y));
        }
    }

    // ── Gameplay UI ──

    private void HideHud()
    {
        if (hudHidden) return;
        hudHidden = true;
        hiddenSince = Time.unscaledTime;
        foreach (string hudName in HudNames)
        {
            var target = tableRect.parent.Find(hudName);
            // An existing group belongs to another animation.
            if (target == null || target.GetComponent<CanvasGroup>() != null) continue;
            hud.Add(target.gameObject.AddComponent<CanvasGroup>());
        }
        SetHudAlpha(0f);
    }

    private void ShowHud()
    {
        if (!hudHidden) return;
        hudHidden = false;
        foreach (var group in hud)
            if (group != null) { group.alpha = 1f; Destroy(group); }
        hud.Clear();
    }

    private void SetHudAlpha(float alpha)
    {
        foreach (var group in hud)
            if (group != null) { group.alpha = alpha; group.blocksRaycasts = alpha >= 1f; }
    }

    private void SetTableAlpha(float alpha)
    {
        var color = table.color;
        color.a = alpha;
        table.color = color;
    }

    private void Stop()
    {
        ShowHud();
        Destroy(this);
    }

    private void OnDisable() => ShowHud();

    // ── Helpers ──

    private static string UidOf(PalaceUpgradeItem item) =>
        PalaceLayoutData.Uids.TryGetValue(item.name, out var uid) ? uid : null;

    private static Vector2 Center(RectTransform rect) => (rect.anchorMin + rect.anchorMax) * 0.5f;

    private static RectTransform NewRect(string name, Transform parent)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.gameObject.layer = parent.gameObject.layer;
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static Image Copy(Image source, Transform parent)
    {
        var from = source.rectTransform;
        var to = NewRect(source.name, parent);
        to.anchorMin = from.anchorMin;
        to.anchorMax = from.anchorMax;
        to.pivot = from.pivot;
        to.anchoredPosition = from.anchoredPosition;
        to.sizeDelta = from.sizeDelta;
        to.localRotation = from.localRotation;
        to.localScale = from.localScale;
        var image = to.gameObject.AddComponent<Image>();
        image.sprite = source.sprite;
        image.color = source.color;
        image.preserveAspect = source.preserveAspect;
        image.raycastTarget = false;
        return image;
    }
}
