using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AvrinGames.Palace
{
    /// <summary>Bottom bar for arranging: done, grid, undo, redo, reset, slots. Also the status line.</summary>
    public class PalaceEditBar : MonoBehaviour
    {
        [SerializeField] PalaceController controller;
        [SerializeField] PalaceBoardView board;
        [SerializeField] PalaceFeedback feedback;
        [SerializeField] PalaceToast toast;
        [SerializeField] PalaceConfirmDialog dialog;
        [SerializeField] PalaceSlotsPanel slotsPanel;
        [SerializeField] RectTransform bar;
        [SerializeField] CanvasGroup barGroup;
        [SerializeField] TMP_Text status;
        [SerializeField] Button done, grid, undo, redo, reset, slots;
        [SerializeField] Image gridIcon;

        float shownY;

        void Awake()
        {
            shownY = bar.anchoredPosition.y;
            done.onClick.AddListener(() => { feedback.UiTap(); controller.SetEditMode(false); });
            grid.onClick.AddListener(() => { feedback.UiTap(); board.ToggleGrid(); RefreshGridIcon(); });
            undo.onClick.AddListener(() => { feedback.UiTap(); controller.Undo(); });
            redo.onClick.AddListener(() => { feedback.UiTap(); controller.Redo(); });
            slots.onClick.AddListener(() => { feedback.UiTap(); slotsPanel.Open(); });
            reset.onClick.AddListener(() =>
            {
                feedback.UiTap();
                dialog.Show("بازگشت به چیدمان اول؟",
                    "همه وسایل به جای اولشان برمی‌گردند. اسلات‌ها دست نمی‌خورند و با دکمه برگشت می‌توانی لغوش کنی.",
                    "ریست", () =>
                    {
                        controller.ResetToDefault();
                        toast.Show("چیدمان اول برگشت");
                    });
            });
        }

        void Start()
        {
            controller.EditModeChanged += OnEditMode;
            controller.LayoutChanged += Refresh;
            controller.SlotsChanged += Refresh;
            ApplyBar(false, true);
            RefreshGridIcon();
            Refresh();
        }

        void OnDestroy()
        {
            if (controller != null)
            {
                controller.EditModeChanged -= OnEditMode;
                controller.LayoutChanged -= Refresh;
                controller.SlotsChanged -= Refresh;
            }
            if (bar != null) LeanTween.cancel(bar.gameObject);
        }

        void OnEditMode()
        {
            ApplyBar(controller.IsEditMode, false);
            Refresh();
        }

        void ApplyBar(bool show, bool instant)
        {
            float hiddenY = shownY - bar.rect.height - 60f;
            float target = show ? shownY : hiddenY;
            barGroup.interactable = barGroup.blocksRaycasts = show;
            LeanTween.cancel(bar.gameObject);
            if (instant)
            {
                bar.anchoredPosition = new Vector2(bar.anchoredPosition.x, target);
                barGroup.alpha = show ? 1f : 0f;
                return;
            }
            float y0 = bar.anchoredPosition.y, a0 = barGroup.alpha;
            LeanTween.value(bar.gameObject, t =>
                {
                    bar.anchoredPosition = new Vector2(bar.anchoredPosition.x, Mathf.LerpUnclamped(y0, target, t));
                    barGroup.alpha = Mathf.Lerp(a0, show ? 1f : 0f, t);
                }, 0f, 1f, 0.3f)
                .setEase(show ? LeanTweenType.easeOutBack : LeanTweenType.easeInQuad);
        }

        void RefreshGridIcon()
        {
            gridIcon.color = board.GridVisible ? new Color(0.96f, 0.82f, 0.5f) : new Color(1f, 1f, 1f, 0.45f);
        }

        void Refresh()
        {
            undo.interactable = controller.History.CanUndo;
            redo.interactable = controller.History.CanRedo;

            if (!controller.IsEditMode)
            {
                status.text = "برای چیدن، روی یک وسیله نگه دار";
                return;
            }
            int active = controller.Save.activeSlot;
            status.text = active < 0
                ? "چیدمان فعلی در اسلات ذخیره نشده"
                : $"اسلات {PalaceText.Digits(active + 1)} · " + (controller.IsActiveSlotDirty ? "تغییرات ذخیره نشده" : "ذخیره شده");
        }
    }
}
