using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hokm.Clans
{
    public sealed class ClanContextMenuView : MonoBehaviour
    {
        public RectTransform Box;
        public TMP_Text Title;
        public Button Close;
        public Button ActionTemplate;
        public Sprite NegativeButtonSprite;
        private readonly List<Button> buttons = new List<Button>();
        private bool wired;

        public void Show(string title, IEnumerable<ClanListItemView.ItemAction> actions, RectTransform source)
        {
            if (!wired)
            {
                if (Close != null) Close.onClick.AddListener(() => AutoPanelAnimator.ClosePopup(gameObject));
                wired = true;
            }
            foreach (var button in buttons) button.gameObject.SetActive(false);
            ActionTemplate.gameObject.SetActive(false);
            Title.text = title;
            var layout = Box.GetComponent<VerticalLayoutGroup>();
            if (layout == null) layout = Box.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 16, 24);
            layout.spacing = 16; layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            var titleLayout = Title.GetComponent<LayoutElement>();
            if (titleLayout == null) titleLayout = Title.gameObject.AddComponent<LayoutElement>();
            titleLayout.preferredHeight = 60;
            int index = 0;
            foreach (var action in actions.OrderBy(x => x.Negative))
            {
                if (index == buttons.Count) buttons.Add(Instantiate(ActionTemplate, Box, false));
                var button = buttons[index++];
                if (button.targetGraphic is Image image && ActionTemplate.targetGraphic is Image templateImage)
                    image.sprite = action.Negative && NegativeButtonSprite != null ? NegativeButtonSprite : templateImage.sprite;
                button.gameObject.SetActive(true); button.interactable = action.Enabled;
                var fit = button.GetComponent<AspectRatioFitter>(); if (fit != null) fit.enabled = false;
                var size = button.GetComponent<LayoutElement>();
                if (size == null) size = button.gameObject.AddComponent<LayoutElement>();
                size.preferredHeight = 90;
                var label = button.GetComponentInChildren<TMP_Text>(true);
                label.characterSpacing = 0;
                label.enableAutoSizing = true;
                label.fontSizeMin = 24; label.fontSizeMax = 40;
                label.enableWordWrapping = false;
                // A cloned template may already hold the same original string but stale shaped text.
                // Refresh RTL explicitly even when the text setter short-circuits for that string.
                if (label is RTLTMPro.RTLTextMeshPro rtl)
                {
                    rtl.text = action.Label;
                    rtl.UpdateText();
                }
                else label.text = action.Label;
                button.onClick.RemoveAllListeners();
                var invoke = action.Invoke;
                button.onClick.AddListener(() => { AutoPanelAnimator.ClosePopup(gameObject); invoke?.Invoke(); });
            }
            AutoPanelAnimator.OpenPopup(gameObject); transform.SetAsLastSibling();
            Box.anchorMin = Box.anchorMax = Box.pivot = new Vector2(.5f, .5f);
            var host = (RectTransform)transform;
            float width = Mathf.Min(640, host.rect.width - 40);
            float height = 100 + index * 106;
            Box.sizeDelta = new Vector2(width, height);
            var position = source != null ? (Vector2)host.InverseTransformPoint(source.position) : Vector2.zero;
            float x = Mathf.Max(0, (host.rect.width - width) * .5f - 20);
            float y = Mathf.Max(0, (host.rect.height - height) * .5f - 20);
            Box.anchoredPosition = new Vector2(Mathf.Clamp(position.x, -x, x), Mathf.Clamp(position.y, -y, y));
            LayoutRebuilder.ForceRebuildLayoutImmediate(Box);
        }
    }
}
