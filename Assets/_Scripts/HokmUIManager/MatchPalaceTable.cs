using System.Collections.Generic;
using AvrinGames.Palace;
using Tetra;
using Tetra.Data;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shows the host's palace behind a match, zoomed until its table covers the normal table exactly.
/// The gameplay layout never changes. When every player supports it, the match opens on the whole room:
/// the badges play over it, the camera moves to the table, then the gameplay UI slides in from the edges.
/// Presentation only: any failure leaves the normal table on screen.
/// </summary>
[DisallowMultipleComponent]
public sealed class MatchPalaceTable : MonoBehaviour
{
    [Header("Table Alignment")]
    [Tooltip("Final table position offset in canvas units. Positive X moves right; positive Y moves up.")]
    [SerializeField] private Vector2 tableOffset;
    [Tooltip("Extra padding on each side in canvas units. X adjusts width; Y adjusts height. Negative values shrink the table.")]
    [SerializeField] private Vector2 tablePadding;

    [Header("Palace Dark Overlay")]
    [Tooltip("Target color and alpha at the end of the zoom. Alpha starts at zero and fades in with the zoom.")]
    [SerializeField] private Color darkOverlayColor = new Color(0f, 0f, 0f, 0.85f);

    [Header("Intro Dark Overlay")]
    [Tooltip("Multiplies the intro dark layer's animated alpha. Set to 1 to preserve the original animation opacity.")]
    [SerializeField, Range(0f, 1f)] private float introDarknessMultiplier = 0.7f;

    private const float FadeSeconds = 0.35f;
    // Shared match intro clock. The camera leaves while the badges slide out.
    private const float ZoomStart = 1.95f;
    // Leaves room for the UI entrance and a short rest before the deal.
    private const float ZoomEnd = HokmGameSession.MatchIntroAnimationSeconds + HokmGameSession.PalaceIntroSeconds - 0.75f;
    // Part of the way covered by a slow drift that starts with the badges, so the camera never starts from rest.
    private const float DriftShare = 0.08f;
    // The last part of the landing is not visible any more, so the UI does not wait for it.
    private const float HudStart = ZoomEnd - 0.25f;
    private const float HudSlideSeconds = 1f;
    private const float HudStagger = 0.05f;
    // Longest time the UI may stay hidden while waiting for the palace, or for the session once it is here.
    private const float PalaceLimitSeconds = 6f;
    private const float SessionLimitSeconds = 12f;
    private const float PreloadSeconds = 60f;
    private const int MaxFetches = 3;
    private const float RetrySeconds = 5f;
    // The palace table art has thinner side margins than the normal table art (92.6% against 89.6% of the width).
    private const float TableWidthFit = 0.968f;
    private static readonly Color32 Backdrop = new Color32(38, 22, 12, 255);
    // Paths under the canvas, and the screen edge each part comes from. Zero only fades.
    private static readonly (string path, Vector2 side, int order)[] HudParts =
    {
        ("PlayerInfoPanel0", Vector2.down, 0), ("PlayerInfoPanel2", Vector2.up, 1),
        ("PlayerInfoPanel1", Vector2.right, 1), ("PlayerInfoPanel3", Vector2.left, 1),
        ("ShortMessageBTN", Vector2.right, 2), ("SettingsAndOptions/SettingsBTN", Vector2.right, 3),
        ("Voice Actions Parent/Local Microphone Button", Vector2.left, 2),
        ("Voice Actions Parent/Left Speaker Button", Vector2.left, 2),
        ("Voice Actions Parent/Right Speaker Button", Vector2.right, 2),
        ("Voice Actions Parent/Teammate Speaker Button", Vector2.up, 2),
        ("Table", Vector2.zero, 3)
    };

    private sealed class HudPart
    {
        public CanvasGroup group;
        public RectTransform rect;
        public Vector2 side, home, offset;
        public float delay;
    }

    private sealed class Piece
    {
        public PalaceUpgradeItem source;
        public string uid;
        public Image image;
        public RectTransform node;
        public RectTransform visual;
        public Rect home;
        public Vector3 homeScale;
        public Vector2 offset;
    }

    private Image table;
    private RectTransform tableRect;
    private Image carpet;
    private HokmGameSession session;

    private RectTransform view;
    private CanvasGroup viewGroup;
    private Image backdrop;
    private Image darkOverlay;
    private CanvasGroup introDarkGroup;
    private RectTransform room;
    private CanvasGroup roomGroup;
    private readonly List<Piece> pieces = new List<Piece>();
    private readonly List<HudPart> hud = new List<HudPart>();

    // Room proportions from the profile palace.
    private float roomAspect;
    private float tableHeight;
    private Vector2 tableCenter;
    private float endRotation;

    private Vector2 startPosition, endPosition, layoutSize, layoutTable;
    private Vector2 layoutOffset, layoutPadding;
    private float startScale = 1f;

    private float attachedAt;
    private bool hudHidden;
    private bool entering;
    private float enterTime;
    // The plain backdrop hides the normal table until the palace is here.
    private bool covered;
    private int fetches;
    private bool fetching;
    private float nextFetch;
    private bool loaded;
    private string loadedHost;
    private bool failed;
    private bool settled;
    private float fade;
    private bool zooming;
    private float zoomTime;

    private static string preloadHost;
    private static FlexData preloadPalace;
    private static bool preloadMixed;
    private static float preloadAt = float.NegativeInfinity;

    /// <summary>Called from the lobby with the current host and members. Repeated calls are cheap.</summary>
    public static void Preload(TetraServer.Lobby.Member host, List<TetraServer.Lobby.Member> members)
    {
        string hostId = host?.AccountInfo?.AccountId;
        if (string.IsNullOrEmpty(hostId)) return;

        // Mixed versions start without the opening. Trust the list only if it carries our own version.
        bool own = false, all = true;
        foreach (var member in members)
        {
            bool supports = member.InputFlexData != null && member.InputFlexData[HokmGameSession.PalaceIntroVersionInputKey]
                .asIntDef(0) == HokmGameSession.PalaceIntroVersion;
            all &= supports;
            own |= supports && member.AccountInfo != null && member.AccountInfo.IsOwner;
        }
        preloadMixed = own && !all;

        if (hostId != preloadHost) preloadPalace = null;
        else if (Time.unscaledTime - preloadAt < (preloadPalace != null ? PreloadSeconds : RetrySeconds)) return;
        preloadHost = hostId;
        preloadAt = Time.unscaledTime;
        ProfileManager.FetchUserProfileNetwork(hostId, response =>
        {
            if (hostId == preloadHost) preloadPalace = PalaceOf(response) ?? preloadPalace;
        });
    }

    private static FlexData PalaceOf(FlexData response)
    {
        FlexData palace = response?["user"]["profile"]["Palace"];
        return palace != null && palace["RoomStage"].asIntDef(-1) >= 0 ? palace : null;
    }

    public static void Attach(Image table, HokmGameSession session, bool useLobbyPreview)
    {
        if (table == null || session == null) return;
        var palace = table.GetComponent<MatchPalaceTable>();
        if (palace == null) palace = table.gameObject.AddComponent<MatchPalaceTable>();
        palace.table = table;
        palace.tableRect = table.rectTransform;
        palace.session = session;
        palace.attachedAt = Time.unscaledTime;
        var carpetTransform = table.transform.parent.Find("Carpet");
        if (carpetTransform != null) palace.carpet = carpetTransform.GetComponent<Image>();
        palace.enabled = true;
        if (useLobbyPreview) palace.Open(true);
    }

    // The first frame already belongs to the palace, so the normal table never flashes.
    private void Open(bool useLobbyPreview)
    {
        if (!TryBuild()) return;
        covered = true;
        view.gameObject.SetActive(true);
        viewGroup.alpha = 1f;
        SetTableAlpha(0f);
        bool known = useLobbyPreview && preloadPalace != null;
        if (!known || !preloadMixed) HideHud();
        if (!known) return;
        TryApply(preloadPalace, preloadHost);
        if (loaded) roomGroup.alpha = fade = 1f;
        else Uncover();
    }

    private void Update()
    {
        if (session == null) return;
        if (introDarkGroup != null) introDarkGroup.alpha = introDarknessMultiplier;
        if (entering) EnterHud();

        bool resolved = session.IsPalaceTableResolved;
        string host = session.PalaceHostAccountId;
        if (resolved && host == null) { Stop(); return; }
        // The lobby knew another host.
        if (resolved && loaded && !settled && loadedHost != host)
        {
            loaded = false;
            fade = 0f;
            room.gameObject.SetActive(false);
        }

        float waited = Time.unscaledTime - attachedAt;
        if (!loaded && covered && waited > PalaceLimitSeconds) Uncover();
        if (!(resolved && loaded) && waited > (loaded ? SessionLimitSeconds : PalaceLimitSeconds)) ShowHud();

        // Mixed versions, or a player returning after the opening, start on the table right away.
        bool opening = resolved && session.HasPalaceIntro && session.IsMatchIntroPending &&
                       session.MatchIntroElapsed < ZoomEnd;
        // Regular tables learn their host from the session. Never reuse a previous lobby's preview.
        if (opening && view == null && !failed && waited < PalaceLimitSeconds) Open(false);
        if (resolved && !opening && !zooming && !entering) ShowHud();

        if (!loaded)
        {
            if (resolved) Fetch();
            return;
        }
        if (resolved) session.MarkPalaceViewReady();

        if (view.rect.size != layoutSize || tableRect.rect.size != layoutTable ||
            tableOffset != layoutOffset || tablePadding != layoutPadding)
        {
            Layout();
            if (settled) { Place(1f); Cull(); }
        }
        if (settled) { ApplyOverlay(1f); return; }

        fade = Mathf.Min(1f, fade + Time.unscaledDeltaTime / FadeSeconds);
        (covered ? roomGroup : viewGroup).alpha = fade;
        if (zooming || (opening && hudHidden)) { Zoom(opening); return; }
        if (!resolved && hudHidden) { Place(0f); return; }

        // No zoom: already in place, or a cross-fade from the normal table.
        Place(1f);
        if (!covered) SetTableAlpha(1f - fade);
        if (fade >= 1f && resolved) Settle();
    }

    private void Zoom(bool opening)
    {
        if (opening && !session.HasMatchIntroStarted) { Place(0f); return; }
        float elapsed = opening ? session.MatchIntroElapsed : ZoomEnd;

        if (!zooming)
        {
            zooming = true;
            zoomTime = elapsed;
            SetTableAlpha(0f);
        }
        else
        {
            // The session clock moves in 50 Hz steps and can jitter with the network. Follow render time and
            // correct by changing the speed slightly, because a jump would be visible.
            float drift = elapsed - zoomTime;
            if (Mathf.Abs(drift) > 1f) zoomTime = elapsed;
            else zoomTime += Time.unscaledDeltaTime * (1f + Mathf.Clamp(drift, -0.2f, 0.2f));
        }

        Place(CameraProgress(zoomTime));
        if (zoomTime >= HudStart) StartHudEntrance();
        if (zoomTime < ZoomEnd) return;

        zooming = false;
        Settle();
    }

    // A slow drift that grows into the zoom, then a long soft landing. Speed is continuous everywhere.
    private static float CameraProgress(float time)
    {
        float d = Mathf.Clamp01(time / ZoomEnd);
        float drift = DriftShare * d * d * (3f - 2f * d);
        float t = Mathf.Clamp01((time - ZoomStart) / (ZoomEnd - ZoomStart));
        // Integral of t^2 (1 - t)^3, scaled to end at 1.
        float zoom = t * t * t * (20f + t * (-45f + t * (36f - 10f * t)));
        return 1f - (1f - drift) * (1f - zoom);
    }

    // ── Loading ──

    private void Fetch()
    {
        if (failed) { session.MarkPalaceViewReady(); return; }
        if (fetching || fetches >= MaxFetches || Time.unscaledTime < nextFetch) return;
        if (!TryBuild()) { session.MarkPalaceViewReady(); ShowHud(); return; }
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
        FlexData palace = PalaceOf(response);
        if (palace != null) TryApply(palace, session.PalaceHostAccountId);

        // Never hold the other players for a palace that did not arrive.
        session.MarkPalaceViewReady();
        if (!loaded) { Uncover(); ShowHud(); }
    }

    // Copies the pictures before anyone can open a profile, which moves the items to that player's layout.
    private bool TryBuild()
    {
        if (failed) return false;
        if (view != null) return true;
        try { failed = !Build(); }
        catch (System.Exception exception) { Fail(exception); }
        return !failed;
    }

    private void TryApply(FlexData palace, string host)
    {
        try
        {
            Apply(palace);
            loadedHost = host;
        }
        catch (System.Exception exception) { Fail(exception); }
    }

    private void Fail(System.Exception exception)
    {
        Debug.LogException(exception, this);
        failed = true;
        loaded = false;
    }

    private void Apply(FlexData palace)
    {
        int stage = palace["RoomStage"].asIntDef(0);
        var layout = PalaceLayoutData.Decode(palace["LayoutJsonV3"].asStringDef("")) ??
            PalaceLayoutData.Decode(palace["LayoutJson"].asStringDef(""));
        FlexData items = palace["Items"];
        foreach (var piece in pieces)
        {
            if (piece.uid == null)
            {
                piece.source.GetOwnAppearance(Mathf.Max(1, stage), 1, palace["RoomColor"].asStringDef("")).Apply(piece.image);
                continue;
            }

            var pose = layout?.Find(piece.uid) ?? new PalacePlacedItem
            {
                uid = piece.uid, flip = piece.homeScale.x < 0f,
                rot = PalaceLayoutData.HomeRotation(piece.uid)
            };
            piece.offset = layout == null ? Vector2.zero : PalaceLayoutData.Offset(pose);
            piece.visual.localScale = new Vector3(
                Mathf.Abs(piece.homeScale.x) * (PalaceLayoutData.IsMirrored(pose) ? -1f : 1f),
                piece.homeScale.y, piece.homeScale.z);
            float angle = PalaceLayoutData.Angle(pose);
            piece.visual.localRotation = Quaternion.Euler(0f, 0f, angle);
            if (piece.uid == "table")
            {
                tableCenter = piece.home.center + piece.offset;
                room.pivot = tableCenter;
                // Turn the camera around the saved table, leaving its layout intact.
                endRotation = Mathf.DeltaAngle(0f, -angle);
            }

            PalaceUpgradeItem appearance = piece.source;
            if (PalaceLayoutData.RotationOf(piece.uid) == PalaceRotation.Views)
            {
                string side = PalaceLayoutData.ViewUid(pose.rot);
                appearance = pieces.Find(other => other.uid == side)?.source ?? appearance;
            }
            FlexData item = items[piece.source.itemId];
            bool owned = stage > 0 && item["Owned"].asBoolDef(false);
            // The table set is always there, otherwise there is nothing to play on.
            bool essential = piece.uid == "table" || piece.uid == "carpet" || piece.uid.StartsWith("chair");
            piece.node.gameObject.SetActive(owned || essential);
            if (!owned && !essential) continue;
            int startLevel = item["StartLevel"].asIntDef(1);
            appearance.GetOwnAppearance(
                owned ? item["Level"].asIntDef(startLevel) : startLevel, startLevel,
                owned ? item["Color"].asStringDef("") : null).Apply(piece.image);
        }

        view.gameObject.SetActive(true);
        room.gameObject.SetActive(true);
        (covered ? roomGroup : viewGroup).alpha = 0f;
        Layout();
        Place(settled ? 1f : 0f);
        loaded = true;

        var badgeDark = tableRect.parent.Find("IntroBadges/DarkLayer");
        if (badgeDark != null)
        {
            introDarkGroup = badgeDark.GetComponent<CanvasGroup>();
            // Unity's null check also catches missing native components with a managed wrapper.
            if (introDarkGroup == null) introDarkGroup = badgeDark.gameObject.AddComponent<CanvasGroup>();
            introDarkGroup.alpha = introDarknessMultiplier;
        }
    }

    // ── View ──

    // Capture the original template before a profile moves or rotates its shared views.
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
        var tableHome = drawer.GetDefaultPlacement(tableSource);
        tableHeight = tableHome.max.y - tableHome.min.y;
        tableCenter = (tableHome.min + tableHome.max) * 0.5f;

        view = NewRect("MatchPalace", tableRect.parent);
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
        roomGroup = room.gameObject.AddComponent<CanvasGroup>();
        room.gameObject.SetActive(false);
        pieces.Add(new Piece { source = roomSource, image = Copy(roomSource.itemImage, room) });

        RectTransform tableNode = null;
        foreach (var source in sources)
        {
            string uid = UidOf(source);
            if (uid == null || source.itemImage == null) continue;
            var node = NewRect(uid, room);
            if (uid == "table") tableNode = node;
            var visual = NewRect("Visual", node);
            Stretch(visual);
            var home = drawer.GetDefaultPlacement(source);
            visual.localScale = home.scale;
            foreach (Transform child in source.FlipRoot)
            {
                var image = child.GetComponent<Image>();
                if (image == null || !child.gameObject.activeSelf || (image != source.itemImage && !image.enabled)) continue;
                var copy = Copy(image, visual);
                if (image == source.itemImage)
                    pieces.Add(new Piece
                    {
                        source = source, uid = uid, image = copy, node = node, visual = visual,
                        home = Rect.MinMaxRect(home.min.x, home.min.y, home.max.x, home.max.y),
                        homeScale = home.scale
                    });
            }
        }

        darkOverlay = NewRect("DarkOverlay", room).gameObject.AddComponent<Image>();
        Stretch(darkOverlay.rectTransform);
        darkOverlay.color = new Color(darkOverlayColor.r, darkOverlayColor.g, darkOverlayColor.b, 0f);
        darkOverlay.raycastTarget = false;
        if (tableNode != null) tableNode.SetAsLastSibling();
        return true;
    }

    private void Layout()
    {
        layoutSize = view.rect.size;
        Vector2 tableSize = layoutTable = tableRect.rect.size;
        layoutOffset = tableOffset;
        layoutPadding = tablePadding;
        if (layoutSize.x <= 0f || layoutSize.y <= 0f || tableSize.y <= 0f)
        {
            // The canvas has no size yet. Update tries again.
            layoutSize = Vector2.zero;
            return;
        }
        tableSize = Vector2.Max(Vector2.one, tableSize + tablePadding * 2f);
        // At scale 1 the palace table fits the normal table with the configured padding.
        float height = tableSize.y / tableHeight;
        room.sizeDelta = new Vector2(height * roomAspect, height);
        foreach (var piece in pieces)
        {
            if (piece.uid == null) continue;
            piece.node.anchorMin = piece.node.anchorMax = piece.home.center + piece.offset;
            piece.node.sizeDelta = piece.uid == "table" ? new Vector2(tableSize.x * TableWidthFit, tableSize.y) : new Vector2(piece.home.height, piece.home.height) * height;
        }

        Vector2 center = view.InverseTransformPoint(tableRect.TransformPoint(tableRect.rect.center));
        endPosition = center - view.rect.center + tableOffset;
        // Start with the whole room, cropped only as much as the screen shape needs.
        startScale = Mathf.Max(layoutSize.x / room.sizeDelta.x, layoutSize.y / room.sizeDelta.y);
        startPosition = Vector2.Scale(tableCenter - new Vector2(0.5f, 0.5f), room.sizeDelta) * startScale;
    }

    // Equal scale ratios per step look like constant camera speed. The position is linear in the scale,
    // which keeps one screen point fixed and the room edges outside the screen.
    private void Place(float progress)
    {
        ApplyOverlay(progress);
        float scale = Mathf.Pow(startScale, 1f - progress);
        float travel = startScale < 0.999f ? (scale - startScale) / (1f - startScale) : 1f;
        room.localScale = new Vector3(scale, scale, 1f);
        room.localRotation = Quaternion.Euler(0f, 0f, endRotation * Mathf.Clamp01(progress));
        room.anchoredPosition = Vector2.LerpUnclamped(startPosition, endPosition, travel);
    }

    private void ApplyOverlay(float progress)
    {
        var color = darkOverlayColor;
        color.a *= Mathf.Clamp01(progress);
        darkOverlay.color = color;
        var backgroundColor = Color.Lerp(Backdrop, color, color.a);
        backgroundColor.a = 1f;
        backdrop.color = backgroundColor;
    }

    private void Settle()
    {
        settled = true;
        Place(1f);
        viewGroup.alpha = roomGroup.alpha = 1f;
        SetTableAlpha(0f);
        // A rotated room or a table near its edge can expose the area outside the room art.
        backdrop.enabled = true;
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
        foreach (var (path, side, order) in HudParts)
        {
            var target = tableRect.parent.Find(path) as RectTransform;
            // An existing group belongs to another animation.
            if (target == null || target.GetComponent<CanvasGroup>() != null) continue;
            var group = target.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            // Positions stay untouched until the entrance, so other scripts read the real ones on start.
            hud.Add(new HudPart { group = group, rect = target, side = side, delay = order * HudStagger });
        }
    }

    // Each part slides from its own screen edge to its place.
    private void StartHudEntrance()
    {
        if (!hudHidden || entering) return;
        foreach (var part in hud)
        {
            if (part.group == null) continue;
            part.home = part.rect.anchoredPosition;
            part.offset = Vector2.Scale(part.side, DistanceToEdge(part.rect, part.side));
        }
        entering = true;
        enterTime = 0f;
    }

    private void EnterHud()
    {
        // A long frame must not swallow the motion.
        enterTime += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        bool done = true;
        foreach (var part in hud)
        {
            if (part.group == null) continue;
            float t = Mathf.Clamp01((enterTime - part.delay) / HudSlideSeconds);
            // Integral of t (1 - t)^2, scaled to end at 1: soft start, long landing.
            float moved = t * t * (6f + t * (-8f + 3f * t));
            part.rect.anchoredPosition = part.home + part.offset * (1f - moved);
            part.group.alpha = Mathf.Clamp01(t * 2f);
            done &= t >= 1f;
        }
        if (done) ShowHud();
    }

    private static Vector2 DistanceToEdge(RectTransform rect, Vector2 side)
    {
        Rect screen = ((RectTransform)rect.parent).rect, own = rect.rect;
        own.position += (Vector2)rect.localPosition;
        // The extra size covers small buttons that stick out of their panel.
        return own.size * 0.25f + new Vector2(
            side.x > 0f ? screen.xMax - own.xMin : own.xMax - screen.xMin,
            side.y > 0f ? screen.yMax - own.yMin : own.yMax - screen.yMin);
    }

    private void ShowHud()
    {
        if (!hudHidden) return;
        hudHidden = false;
        foreach (var part in hud)
        {
            if (part.group == null) continue;
            if (entering) part.rect.anchoredPosition = part.home;
            part.group.alpha = 1f;
            part.group.blocksRaycasts = true;
            Destroy(part.group);
        }
        hud.Clear();
        entering = false;
    }

    // Back to the normal table.
    private void Uncover()
    {
        if (!covered) return;
        covered = false;
        view.gameObject.SetActive(false);
        SetTableAlpha(1f);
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
        Uncover();
        if (view != null) Destroy(view.gameObject);
        enabled = false;
    }

    private void OnDisable() => ShowHud();

    // ── Helpers ──

    private static string UidOf(PalaceUpgradeItem item) =>
        PalaceLayoutData.Uids.TryGetValue(item.name, out var uid) ? uid : null;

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
