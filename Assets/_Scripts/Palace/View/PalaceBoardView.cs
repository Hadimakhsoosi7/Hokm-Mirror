using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AvrinGames.Palace
{
    /// <summary>
    /// Renders the room and items. All children use room-pixel coordinates from the top-left;
    /// the whole board is scaled to fit its parent, so it works at any screen size.
    /// </summary>
    public class PalaceBoardView : MonoBehaviour
    {
        static readonly Color GhostOk = new Color(0.26f, 0.83f, 0.48f, 0.42f);
        static readonly Color GhostBad = new Color(1f, 0.3f, 0.37f, 0.45f);
        static readonly Color SelectColor = new Color(0.94f, 0.76f, 0.42f, 0.28f);
        static readonly Color OccupiedColor = new Color(1f, 0.3f, 0.37f, 0.2f);

        [SerializeField] PalaceController controller;
        [SerializeField] RectTransform stage;
        [SerializeField] Image room;
        [SerializeField] RawImage grid;
        [SerializeField] CanvasGroup gridGroup;
        [SerializeField] RectTransform occupiedLayer;
        [SerializeField] RectTransform itemsLayer;
        [SerializeField] Image selectRect;
        [SerializeField] Image ghost;
        [SerializeField] Sprite cellSprite;

        readonly Dictionary<string, PalaceItemView> views = new Dictionary<string, PalaceItemView>();
        readonly List<Image> occupiedPool = new List<Image>();
        RectTransform board;
        Vector2 lastStageSize;
        string draggedUid;
        Texture2D gridTexture;
        bool ghostInitialized;

        public bool GridVisible { get; private set; } = true;
        public RectTransform Board => board;
        public RectTransform Stage => stage;

        void Awake() => board = (RectTransform)transform;

        void Start()
        {
            var cfg = controller.Config;
            board.anchorMin = board.anchorMax = new Vector2(0.5f, 1f);
            board.pivot = new Vector2(0.5f, 1f);
            board.sizeDelta = cfg.roomSize;
            board.anchoredPosition = Vector2.zero;
            room.sprite = cfg.roomSprite;

            Place((RectTransform)grid.transform, new Rect(cfg.gridOrigin, new Vector2(cfg.columns, cfg.rows) * cfg.cellSize));
            gridTexture = CreateGridTexture();
            grid.texture = gridTexture;
            grid.uvRect = new Rect(0, 0, cfg.columns, cfg.rows);
            gridGroup.alpha = 0f;

            ghost.gameObject.SetActive(false);
            selectRect.gameObject.SetActive(false);

            controller.LayoutChanged += OnLayoutChanged;
            controller.SelectionChanged += RefreshSelection;
            controller.EditModeChanged += RefreshGrid;

            Fit();
            SyncItems(false);
        }

        void OnDestroy()
        {
            if (controller != null)
            {
                controller.LayoutChanged -= OnLayoutChanged;
                controller.SelectionChanged -= RefreshSelection;
                controller.EditModeChanged -= RefreshGrid;
            }
            if (gridTexture != null) Destroy(gridTexture);
        }

        void Update()
        {
            if (stage.rect.size != lastStageSize) Fit();
        }

        void Fit()
        {
            lastStageSize = stage.rect.size;
            var size = controller.Config.roomSize;
            if (controller.IsDraft)
            {
                board.localScale = new Vector3(lastStageSize.x / size.x, lastStageSize.y / size.y, 1f);
                return;
            }
            float s = Mathf.Min(lastStageSize.x / size.x, lastStageSize.y / size.y);
            board.localScale = new Vector3(s, s, 1f);
        }

        // ---- Coordinates ----

        public bool ScreenToRoom(Vector2 screen, Camera cam, out Vector2 roomPoint)
        {
            bool ok = RectTransformUtility.ScreenPointToLocalPointInRectangle(board, screen, cam, out var local);
            roomPoint = new Vector2(local.x + board.sizeDelta.x * 0.5f, -local.y);
            return ok;
        }

        /// <summary>Item root anchor (bottom-center of the sprite) for a sprite rect in room pixels.</summary>
        public static Vector2 RootPosition(Rect spriteRect) =>
            new Vector2(spriteRect.x + spriteRect.width * 0.5f, -(spriteRect.y + spriteRect.height));

        static void Place(RectTransform rt, Rect room)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(room.x, -room.y);
            rt.sizeDelta = room.size;
        }

        // ---- Sync ----

        public PalaceItemView GetView(string uid) => uid != null && views.TryGetValue(uid, out var v) ? v : null;

        void OnLayoutChanged() => SyncItems(true);

        void SyncItems(bool animate)
        {
            var cfg = controller.Config;
            var layout = controller.Layout;
            var alive = new HashSet<string>();

            foreach (var item in layout.items)
            {
                var def = cfg.GetItem(item.defId);
                alive.Add(item.uid);
                var rect = cfg.SpriteRect(def, item.x, item.y, item.flip);
                var target = RootPosition(rect);

                if (!views.TryGetValue(item.uid, out var view))
                {
                    view = PalaceItemView.Create(itemsLayer, def, item.uid, cfg);
                    view.AnchoredPosition = target;
                    view.ApplyFlipInstant(item.flip);
                    views[item.uid] = view;
                    continue;
                }
                if (item.uid == draggedUid) continue;
                view.MoveTo(target, animate ? cfg.moveTweenSeconds : 0f, LeanTweenType.easeOutBack);
                if (animate) view.AnimateFlip(item.flip); else view.ApplyFlipInstant(item.flip);
            }

            List<string> dead = null;
            foreach (var kv in views)
                if (!alive.Contains(kv.Key)) (dead ??= new List<string>()).Add(kv.Key);
            if (dead != null)
                foreach (var uid in dead)
                {
                    Destroy(views[uid].gameObject);
                    views.Remove(uid);
                }

            ApplyDrawOrder();
            RefreshSelection();
        }

        public void ApplyDrawOrder()
        {
            var items = controller.Layout.items;
            for (int i = 0; i < items.Count; i++)
                if (views.TryGetValue(items[i].uid, out var v)) v.Root.SetSiblingIndex(i);
            // A lifted item always stays on top until it lands.
            if (draggedUid != null && views.TryGetValue(draggedUid, out var dragged)) dragged.Root.SetAsLastSibling();
        }

        // ---- Picking ----

        /// <summary>Topmost item under a room-pixel point, using alpha.</summary>
        public string Pick(Vector2 roomPoint)
        {
            var cfg = controller.Config;
            var items = controller.Layout.items;
            // Transparent margins on a neighbouring sprite must not intercept a chair's own cells.
            if (controller.IsDraft)
                foreach (var item in items)
                {
                    var definition = cfg.GetItem(item.defId);
                    if (!definition.isFloorItem && GetView(item.uid).gameObject.activeSelf &&
                        cfg.FootprintRect(definition, item.x, item.y).Contains(roomPoint))
                        return item.uid;
                }
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var it = items[i];
                if (!views.TryGetValue(it.uid, out var view) || !view.gameObject.activeSelf) continue;
                var def = cfg.GetItem(it.defId);
                if (view.HitTest(cfg.SpriteRect(def, it.x, it.y, it.flip), roomPoint, it.flip, cfg.alphaPickThreshold))
                    return it.uid;
            }
            if (!cfg.pickFootprintFallback) return null;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var it = items[i];
                if (GetView(it.uid).gameObject.activeSelf &&
                    cfg.FootprintRect(cfg.GetItem(it.defId), it.x, it.y).Contains(roomPoint)) return it.uid;
            }
            return null;
        }

        // ---- Selection and overlays ----

        void RefreshSelection()
        {
            foreach (var kv in views) kv.Value.SetSelected(kv.Key == controller.SelectedUid && draggedUid == null);

            var sel = controller.SelectedUid != null ? controller.Layout.Find(controller.SelectedUid) : null;
            bool show = sel != null && controller.IsEditMode && draggedUid == null;
            selectRect.gameObject.SetActive(show);
            if (show)
            {
                Place(selectRect.rectTransform, controller.Config.FootprintRect(controller.Config.GetItem(sel.defId), sel.x, sel.y));
                selectRect.color = SelectColor;
            }
        }

        void RefreshGrid()
        {
            LeanTween.cancel(gridGroup.gameObject);
            if (controller.IsDraft) gridGroup.alpha = draggedUid != null ? 1f : 0f;
            else LeanTween.alphaCanvas(gridGroup, controller.IsEditMode && GridVisible ? 1f : 0f, 0.25f);
            RefreshSelection();
        }

        public void ToggleGrid()
        {
            GridVisible = !GridVisible;
            RefreshGrid();
        }

        // ---- Drag presentation ----

        public void BeginDragVisuals(string uid)
        {
            draggedUid = uid;
            if (controller.IsDraft) RefreshGrid();
            var item = controller.Layout.Find(uid);
            views[uid].Root.SetAsLastSibling();
            ghostInitialized = false;
            ghost.gameObject.SetActive(true);
            ShowOccupied(item);
            RefreshSelection();
        }

        public void UpdateGhost(string uid, int x, int y, bool ok)
        {
            var cfg = controller.Config;
            var def = cfg.GetItem(controller.Layout.Find(uid).defId);
            var rect = cfg.FootprintRect(def, x, y);
            var rt = ghost.rectTransform;
            Vector2 target = new Vector2(rect.x, -rect.y);
            if (!ghostInitialized)
            {
                Place(rt, rect);
                ghostInitialized = true;
            }
            else
            {
                LeanTween.cancel(ghost.gameObject);
                Vector2 from = rt.anchoredPosition;
                LeanTween.value(ghost.gameObject, t => rt.anchoredPosition = Vector2.Lerp(from, target, t), 0f, 1f, 0.09f)
                    .setEase(LeanTweenType.easeOutQuad);
            }
            ghost.color = ok ? GhostOk : GhostBad;
        }

        public void EndDragVisuals()
        {
            draggedUid = null;
            ApplyDrawOrder();
            if (controller.IsDraft) RefreshGrid();
            LeanTween.cancel(ghost.gameObject);
            ghost.gameObject.SetActive(false);
            foreach (var o in occupiedPool) o.gameObject.SetActive(false);
            RefreshSelection();
        }

        void ShowOccupied(PalacePlacedItem dragged)
        {
            var cfg = controller.Config;
            bool floor = cfg.FootprintOf(dragged.defId).isFloor;
            int used = 0;
            foreach (var other in controller.Layout.items)
            {
                if (other.uid == dragged.uid) continue;
                var def = cfg.GetItem(other.defId);
                if (def.isFloorItem != floor) continue;
                if (used == occupiedPool.Count)
                {
                    var go = new GameObject("Occupied", typeof(RectTransform));
                    go.transform.SetParent(occupiedLayer, false);
                    var img = go.AddComponent<Image>();
                    img.sprite = cellSprite;
                    img.type = Image.Type.Sliced;
                    img.raycastTarget = false;
                    img.color = OccupiedColor;
                    occupiedPool.Add(img);
                }
                var o = occupiedPool[used++];
                o.gameObject.SetActive(true);
                Place(o.rectTransform, cfg.FootprintRect(def, other.x, other.y));
            }
            for (int i = used; i < occupiedPool.Count; i++) occupiedPool[i].gameObject.SetActive(false);
        }

        static Texture2D CreateGridTexture()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                name = "PalaceGrid"
            };
            var line = new Color32(90, 40, 10, 130);
            var clear = new Color32(90, 40, 10, 0);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                px[y * n + x] = x < 2 || y < 2 ? line : clear;
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }
    }
}
