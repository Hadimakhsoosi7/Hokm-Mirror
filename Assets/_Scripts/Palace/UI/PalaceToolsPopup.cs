using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AvrinGames.Palace
{
    /// <summary>Floating tools for the selected item: layer order and mirror.</summary>
    public class PalaceToolsPopup : MonoBehaviour
    {
        [SerializeField] PalaceController controller;
        [SerializeField] PalaceBoardView board;
        [SerializeField] PalaceFeedback feedback;
        [SerializeField] RectTransform panel;
        [SerializeField] TMP_Text label;
        [SerializeField] Button back, down, up, front, flip;
        [SerializeField] float gap = 22f;

        bool visible;

        void Awake()
        {
            back.onClick.AddListener(() => Layer(PalaceLayerOp.Back));
            down.onClick.AddListener(() => Layer(PalaceLayerOp.Down));
            up.onClick.AddListener(() => Layer(PalaceLayerOp.Up));
            front.onClick.AddListener(() => Layer(PalaceLayerOp.Front));
            flip.onClick.AddListener(() =>
            {
                controller.ToggleFlip(controller.SelectedUid);
                feedback.Flip();
            });
            panel.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            controller.SelectionChanged += Refresh;
            controller.LayoutChanged += Refresh;
            controller.EditModeChanged += Refresh;
            controller.InputLockChanged += Refresh;
        }

        void OnDisable()
        {
            controller.SelectionChanged -= Refresh;
            controller.LayoutChanged -= Refresh;
            controller.EditModeChanged -= Refresh;
            controller.InputLockChanged -= Refresh;
        }

        void OnDestroy() { if (panel != null) LeanTween.cancel(panel.gameObject); }

        void Layer(PalaceLayerOp op)
        {
            string uid = controller.SelectedUid;
            if (!controller.ChangeLayer(uid, op)) return;
            board.GetView(uid)?.Pulse();
            feedback.UiTap();
        }

        void Refresh()
        {
            var item = controller.SelectedUid != null ? controller.Layout.Find(controller.SelectedUid) : null;
            bool show = item != null && controller.IsEditMode && !controller.InputLocked;
            if (!show)
            {
                visible = false;
                LeanTween.cancel(panel.gameObject);
                panel.gameObject.SetActive(false);
                return;
            }

            var cfg = controller.Config;
            var def = cfg.GetItem(item.defId);
            int index = controller.Layout.IndexOf(item.uid), count = controller.Layout.items.Count;
            label.text = $"{def.displayName} · لایه {PalaceText.Digits(index + 1)} از {PalaceText.Digits(count)}";
            up.interactable = front.interactable = index < count - 1;
            down.interactable = back.interactable = index > 0;

            bool appearing = !visible;
            visible = true;
            panel.gameObject.SetActive(true);
            Position(cfg.SpriteRect(def, item.x, item.y, item.flip), cfg.FootprintRect(def, item.x, item.y));

            if (appearing)
            {
                LeanTween.cancel(panel.gameObject);
                panel.localScale = new Vector3(0.7f, 0.7f, 1f);
                LeanTween.scale(panel.gameObject, Vector3.one, 0.24f).setEase(LeanTweenType.easeOutBack);
            }
        }

        void Position(Rect sprite, Rect footprint)
        {
            var stage = board.Stage;
            var boardRt = board.Board;
            float topRoom = Mathf.Min(sprite.yMin, footprint.yMin);
            float bottomRoom = Mathf.Max(sprite.yMax, footprint.yMax);
            float centerX = sprite.center.x;

            Vector2 size = panel.rect.size;
            Rect s = stage.rect;
            float yTop = ToStage(boardRt, stage, centerX, topRoom).y + gap;
            float yBottom = ToStage(boardRt, stage, centerX, bottomRoom).y - gap - size.y;
            // Above the item when it fits, otherwise below it, otherwise pinned inside the stage.
            float y = yTop + size.y <= s.yMax ? yTop : yBottom >= s.yMin ? yBottom : s.yMax - size.y;

            float x = Mathf.Clamp(ToStage(boardRt, stage, centerX, 0).x, s.xMin + size.x * 0.5f + 8f, s.xMax - size.x * 0.5f - 8f);
            panel.pivot = new Vector2(0.5f, 0f);
            panel.localPosition = new Vector3(x, y, 0f);
        }

        static Vector2 ToStage(RectTransform boardRt, RectTransform stage, float roomX, float roomY)
        {
            var local = new Vector3(roomX - boardRt.sizeDelta.x * 0.5f, -roomY, 0f);
            return stage.InverseTransformPoint(boardRt.TransformPoint(local));
        }
    }
}
