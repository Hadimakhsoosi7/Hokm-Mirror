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
        public TMP_Text Tag, Score, MemberCount, RoleLabel;
        public ChatMessageUI ChatStyle;
        public Image Avatar;
        public AvatarDatabase AvatarDatabase;
        [NonSerialized] public ClanListItemView TemplateSource;
        public RectTransform Actions;
        public Button ActionTemplate;
        public Image Background;
        public Color NormalColor = new Color(.10f, .15f, .23f, 1);
        public Color MineColor = new Color(.09f, .27f, .30f, 1);
        public bool UseContextMenu;
        public bool FlexibleMessageHeight;
        public string HeadingText { get; private set; }
        public Action<ClanListItemView> Clicked;
        public Action LayoutChanged;
        public readonly List<ItemAction> MenuActions = new List<ItemAction>();
        public sealed class ItemAction { public string Label; public Action Invoke; public bool Enabled; public bool Negative; }
        private readonly List<Button> buttons = new List<Button>();
        private int actionCount;

        private void Awake()
        {
            if (Avatar != null && AvatarDatabase != null) Avatar.sprite = AvatarDatabase.GetSprite("Avatar01");
            var click = GetComponent<Button>();
            if (click == null) click = gameObject.AddComponent<Button>();
            click.targetGraphic = Background;
            click.interactable = true;
            if (Background != null) Background.raycastTarget = true;
            click.onClick.AddListener(() => Clicked?.Invoke(this));
            foreach (var child in GetComponentsInChildren<Button>(true))
                if (child != click) child.onClick.AddListener(() => Clicked?.Invoke(this));
        }

        public void Set(string heading, string body, bool mine = false, bool golden = false)
        {
            if (Avatar != null && Avatar.sprite == null && AvatarDatabase != null)
                Avatar.sprite = AvatarDatabase.GetSprite("Avatar01");
            if (Background != null) Background.raycastTarget = true;
            HeadingText = heading ?? "";
            Heading.text = HeadingText; if (Body != null) Body.text = body ?? "";
            if (RoleLabel != null) RoleLabel.text = "";
            if (Score != null) Score.text = "";
            if (MemberCount != null) MemberCount.text = "";
            if (Body != null) Body.gameObject.SetActive(!string.IsNullOrEmpty(body));
            if (ChatStyle != null) ChatStyle.SetupClan(HeadingText, body ?? "", mine, golden, () => Clicked?.Invoke(this));
            else if (Background != null) Background.color = mine ? MineColor : NormalColor;
            actionCount = 0;
            Clicked = null;
            MenuActions.Clear();
            foreach (var button in buttons) button.gameObject.SetActive(false);
            if (!UseContextMenu) Actions.gameObject.SetActive(false);
        }
        private void LateUpdate()
        {
            if (!FlexibleMessageHeight) return;
            var layout = GetComponent<LayoutElement>();
            if (layout == null || Body.rectTransform.rect.width <= 0) return;
            float bodyFraction = Body.rectTransform.anchorMax.y - Body.rectTransform.anchorMin.y;
            float preferred = Body.GetPreferredValues(Body.text, Body.rectTransform.rect.width, Mathf.Infinity).y;
            float height = ChatStyle != null ? Mathf.Max(200, preferred + 80) :
                Mathf.Max(180, (preferred + 24) / Mathf.Max(.1f, bodyFraction));
            if (ChatStyle != null && ChatStickerMessage.IsSticker(Body.text)) height = Mathf.Max(320, height);
            if (!Mathf.Approximately(layout.preferredHeight, height))
            {
                layout.preferredHeight = height;
                LayoutChanged?.Invoke();
            }
        }
        public void AddAction(string label, Action action, bool enabled = true, bool negative = false)
        {
            if (UseContextMenu)
            { MenuActions.Add(new ItemAction { Label = label, Invoke = action, Enabled = enabled, Negative = negative }); return; }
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
