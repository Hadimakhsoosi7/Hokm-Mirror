using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hokm.Clans
{
    // A designer-owned template, reused by message, member and discovery lists.
    public sealed class ClanListItemView : MonoBehaviour
    {
        public TMP_Text Heading, Body, Timestamp;
        public RectTransform Actions;
        public Button ActionTemplate;
        public Image Background;
        public Color NormalColor = new Color(.10f, .15f, .23f, 1);
        public Color MineColor = new Color(.09f, .27f, .30f, 1);
        public bool UseContextMenu;
        public string HeadingText { get; private set; }
        public Action<ClanListItemView> Clicked;
        public readonly List<ItemAction> MenuActions = new List<ItemAction>();
        public sealed class ItemAction { public string Label; public Action Invoke; public bool Enabled; }
        private readonly List<Button> buttons = new List<Button>();
        private int actionCount;

        private void Awake()
        {
            var click = GetComponent<Button>() ?? gameObject.AddComponent<Button>();
            click.targetGraphic = Background;
            click.onClick.AddListener(() => Clicked?.Invoke(this));
        }

        public void Set(string heading, string body, bool mine = false)
        {
            HeadingText = heading ?? "";
            Heading.text = HeadingText; Body.text = body ?? "";
            Body.gameObject.SetActive(!string.IsNullOrEmpty(body));
            if (Background != null) Background.color = mine ? MineColor : NormalColor;
            actionCount = 0;
            Clicked = null;
            MenuActions.Clear();
            foreach (var button in buttons) button.gameObject.SetActive(false);
            Actions.gameObject.SetActive(false);
        }
        public void AddAction(string label, Action action, bool enabled = true)
        {
            if (UseContextMenu)
            { MenuActions.Add(new ItemAction { Label = label, Invoke = action, Enabled = enabled }); return; }
            Actions.gameObject.SetActive(true);
            if (actionCount == buttons.Count) buttons.Add(Instantiate(ActionTemplate, Actions, false));
            var button = buttons[actionCount++];
            button.gameObject.SetActive(true); button.interactable = enabled;
            button.GetComponentInChildren<TMP_Text>(true).text = label;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => action?.Invoke());
        }
    }
}
