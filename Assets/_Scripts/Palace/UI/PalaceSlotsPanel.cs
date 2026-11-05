using UnityEngine;
using UnityEngine.UI;

namespace AvrinGames.Palace
{
    /// <summary>Bottom sheet that saves, loads and deletes arrangement slots.</summary>
    public class PalaceSlotsPanel : MonoBehaviour
    {
        [SerializeField] PalaceController controller;
        [SerializeField] PalaceFeedback feedback;
        [SerializeField] PalaceToast toast;
        [SerializeField] PalaceConfirmDialog dialog;
        [SerializeField] CanvasGroup group;
        [SerializeField] RectTransform sheet;
        [SerializeField] Button backdrop, close;
        [SerializeField] PalaceSlotRow[] rows;

        float shownY;

        void Awake()
        {
            shownY = sheet.anchoredPosition.y;
            backdrop.onClick.AddListener(Close);
            close.onClick.AddListener(Close);
            for (int i = 0; i < rows.Length; i++)
            {
                int index = i;
                rows[i].LoadClicked += () => Load(index);
                rows[i].SaveClicked += () => Save(index);
                rows[i].DeleteClicked += () => Delete(index);
            }
            gameObject.SetActive(false);
        }

        void OnEnable() { if (controller != null) controller.SlotsChanged += Refresh; }
        void OnDisable() { if (controller != null) controller.SlotsChanged -= Refresh; }

        void OnDestroy()
        {
            LeanTween.cancel(gameObject);
            if (sheet != null) LeanTween.cancel(sheet.gameObject);
        }

        public void Open()
        {
            gameObject.SetActive(true);
            Refresh();
            group.blocksRaycasts = true;
            LeanTween.cancel(gameObject);
            LeanTween.cancel(sheet.gameObject);
            group.alpha = 0f;
            LeanTween.alphaCanvas(group, 1f, 0.2f);
            float hidden = shownY - sheet.rect.height - 80f;
            SetSheetY(hidden);
            LeanTween.value(sheet.gameObject, SetSheetY, hidden, shownY, 0.34f).setEase(LeanTweenType.easeOutBack);
        }

        void Close()
        {
            group.blocksRaycasts = false;
            LeanTween.cancel(gameObject);
            LeanTween.cancel(sheet.gameObject);
            float from = sheet.anchoredPosition.y, hidden = shownY - sheet.rect.height - 80f;
            LeanTween.value(sheet.gameObject, SetSheetY, from, hidden, 0.2f).setEase(LeanTweenType.easeInQuad);
            LeanTween.alphaCanvas(group, 0f, 0.2f).setOnComplete(() => gameObject.SetActive(false));
        }

        void SetSheetY(float y) => sheet.anchoredPosition = new Vector2(sheet.anchoredPosition.x, y);

        void Refresh()
        {
            var save = controller.Save;
            for (int i = 0; i < rows.Length; i++)
            {
                bool exists = i < save.slots.Count;
                rows[i].gameObject.SetActive(exists);
                if (exists)
                    rows[i].Bind(controller.Config, i, save.slots[i], save.activeSlot == i, controller.IsActiveSlotDirty);
            }
        }

        void Save(int i)
        {
            feedback.UiTap();
            void DoSave()
            {
                controller.SaveToSlot(i);
                toast.Show($"در اسلات {PalaceText.Digits(i + 1)} ذخیره شد");
            }
            var save = controller.Save;
            if (save.slots[i].used && save.activeSlot != i)
                dialog.Show($"بازنویسی اسلات {PalaceText.Digits(i + 1)}؟",
                    "چیدمان قبلی این اسلات پاک می‌شود و چیدمان فعلی جایش می‌نشیند.", "بازنویسی", DoSave);
            else DoSave();
        }

        void Load(int i)
        {
            feedback.UiTap();
            controller.Select(null);
            controller.LoadSlot(i);
            Close();
            toast.Show($"اسلات {PalaceText.Digits(i + 1)} بارگذاری شد · با دکمه برگشت لغو می‌شود");
        }

        void Delete(int i)
        {
            feedback.UiTap();
            dialog.Show($"حذف اسلات {PalaceText.Digits(i + 1)}؟", "این کار قابل برگشت نیست.", "حذف", () =>
            {
                controller.DeleteSlot(i);
                toast.Show("اسلات حذف شد");
            });
        }
    }
}
