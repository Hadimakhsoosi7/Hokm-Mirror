using System;
using RTLTMPro;
using TMPro;
using UMI;
using UnityEngine;
using UnityEngine.UI;

namespace Hokm.Clans
{
    public static class ClanPlaceholderBuilder
    {
        private static readonly Color Background = new Color(.055f, .085f, .14f, 1);
        private static readonly Color Surface = new Color(.10f, .15f, .23f, 1);
        private static readonly Color Accent = new Color(.12f, .43f, .49f, 1);
        public static ClanMenuView Build(RectTransform parent, TMP_FontAsset font)
        {
            var root = Rect("ClanPlaceholder", parent); Stretch(root);
            var view = root.gameObject.AddComponent<ClanMenuView>();
            view.Font = font != null ? font : TMP_Settings.defaultFontAsset;
            var design = Rect("PortraitLayout", root);
            design.anchorMin = design.anchorMax = new Vector2(.5f, .5f);
            var portrait = root.gameObject.AddComponent<ClanPortraitLayout>(); portrait.DesignRoot = design;
            portrait.Refresh();
            var background = Rect("Background", design); Stretch(background);
            background.gameObject.AddComponent<Image>().color = Background;
            background.GetComponent<Image>().raycastTarget = false;
            background.offsetMin = new Vector2(0, 185); background.offsetMax = new Vector2(0, -210);
            var navigation = At("Navigation", design, 360, 110, 360, 96);
            var tabs = navigation.gameObject.AddComponent<HorizontalLayoutGroup>(); tabs.spacing = 12;
            tabs.childControlHeight = tabs.childControlWidth = true; tabs.childForceExpandWidth = false;
            view.CreateButton = RowButton(navigation, "ایجاد کلن", view.Font, null);
            view.ChatTab = RowButton(navigation, "گفت‌وگو", view.Font, null);
            view.ExploreTab = RowButton(navigation, "جستجو", view.Font, null);
            foreach (var tab in new[] { view.CreateButton, view.ChatTab })
            { tab.GetComponent<LayoutElement>().flexibleWidth = 0; tab.GetComponent<LayoutElement>().preferredWidth = 232; }
            view.ExploreTab.GetComponent<LayoutElement>().flexibleWidth = 0; view.ExploreTab.GetComponent<LayoutElement>().preferredWidth = 128;
            var banner = At("ClanBanner", design, 20, 232, 1040, 144);
            banner.gameObject.AddComponent<Image>().color = Accent;
            view.MembersTab = banner.gameObject.AddComponent<Button>();
            var badge = At("EmblemPlaceholder", banner, 20, 16, 110, 110);
            badge.gameObject.AddComponent<Image>().color = Surface;
            view.BannerEmblem = TextAt(badge, "نماد ۱", view.Font, 28, 8, 30, 94, 50);
            view.Title = TextAt(banner, "کلن", view.Font, 42, 150, 12, 650, 65);
            view.Connection = TextAt(banner, "", view.Font, 27, 150, 80, 600, 45);
            view.BannerScore = TextAt(banner, "", view.Font, 35, 800, 40, 220, 60);
            view.ClanBanner = banner.gameObject;
            var feedback = Bottom("Feedback", design, 24, 188, 1032, 42);
            view.Status = TextAt(feedback, "", view.Font, 25, 0, 0, 870, 42);
            view.Unread = TextAt(feedback, "", view.Font, 22, 875, 0, 157, 42);
            view.ExplorePanel = FullPage("Discovery", design, 222, 190);
            view.ChatPanel = FullPage("Chat", design, 400, 230);
            // Information is a large modal, not a separate navigation page.
            view.MembersPanel = Modal("ClanInformation", design, 52, 136, 80, out var info);
            view.DetailsPanel = view.MembersPanel;
            view.CloseDetails = ButtonAt(info, "×", view.Font, 814, 8, 96, 96);
            TextAt(info, "کلن", view.Font, 42, 280, 14, 360, 70);
            view.MoreButton = ButtonAt(info, "...", view.Font, 10, 8, 80, 90);
            var infoTabs = At("InfoTabs", info, 252, 156, 470, 96);
            var infoTabsLayout = infoTabs.gameObject.AddComponent<HorizontalLayoutGroup>(); infoTabsLayout.spacing = 12;
            infoTabsLayout.childControlWidth = infoTabsLayout.childControlHeight = true;
            infoTabsLayout.childForceExpandWidth = true;
            view.InformationTab = RowButton(infoTabs, "اطلاعات", view.Font, null);
            view.BlacklistTab = RowButton(infoTabs, "لیست سیاه", view.Font, null);
            var infoScroll = Scroll(info, "InformationScroll", Vector2.zero, Vector2.one, out var infoBody);
            ((RectTransform)infoScroll.transform).offsetMin = new Vector2(24, 24);
            ((RectTransform)infoScroll.transform).offsetMax = new Vector2(-24, -258);
            view.InformationBody = infoScroll.gameObject;
            var identity = Rect("ClanIdentity", infoBody); identity.gameObject.AddComponent<LayoutElement>().minHeight = 250;
            var emblem = At("EmblemPlaceholder", identity, 16, 20, 170, 190);
            emblem.gameObject.AddComponent<Image>().color = Accent; view.DetailEmblem = TextAt(emblem, "نماد ۱", view.Font, 32, 20, 64, 130, 60);
            view.DetailName = TextAt(identity, "", view.Font, 42, 210, 24, 390, 80);
            view.DetailTag = TextAt(identity, "", view.Font, 32, 210, 108, 390, 55);
            view.DetailScore = TextAt(identity, "", view.Font, 36, 610, 48, 250, 65);
            var infoActions = Row(infoBody, "MembershipActions");
            view.JoinButton = RowButton(infoActions, "پیوستن", view.Font, null);
            view.SettingsTab = RowButton(infoActions, "تنظیمات", view.Font, null);
            view.LeaveButton = RowButton(infoActions, "خروج از کلن", view.Font, null);
            infoActions.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            infoActions.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
            view.SettingsTab.GetComponent<LayoutElement>().flexibleWidth = 0; view.SettingsTab.GetComponent<LayoutElement>().preferredWidth = 120;
            view.LeaveButton.GetComponent<LayoutElement>().flexibleWidth = 0; view.LeaveButton.GetComponent<LayoutElement>().preferredWidth = 260;
            view.JoinButton.GetComponent<LayoutElement>().flexibleWidth = 0; view.JoinButton.GetComponent<LayoutElement>().preferredWidth = 250;
            view.DetailText = Label(infoBody, "", view.Font, 30, 0);
            view.ShareClanButton = RowButton(infoBody, "دعوت دوستان به کلن", view.Font, null);
            var stats = Rect("ClanStatistics", infoBody); stats.gameObject.AddComponent<Image>().color = Surface;
            stats.gameObject.AddComponent<LayoutElement>().minHeight = 348;
            view.StatsText = TextAt(stats, "عملکرد", view.Font, 36, 270, 12, 360, 60);
            view.StatsText.alignment = TextAlignmentOptions.Center;
            view.StatMembers = TextAt(stats, "", view.Font, 30, 32, 96, 400, 90);
            view.StatType = TextAt(stats, "", view.Font, 30, 450, 96, 390, 90);
            view.StatMinimum = TextAt(stats, "", view.Font, 30, 32, 218, 400, 90);
            Label(infoBody, "آنلاین‌ها", view.Font, 34, 0);
            view.OnlineRows = ListRoot(infoBody, "OnlineMembers");
            Label(infoBody, "اعضای کلن", view.Font, 34, 0);
            view.MemberRows = ListRoot(infoBody, "Members");
            view.RefreshMembers = RowButton(infoBody, "تازه‌سازی", view.Font, null);
            var blackScroll = Scroll(info, "BlacklistScroll", Vector2.zero, Vector2.one, out var blackBody);
            ((RectTransform)blackScroll.transform).offsetMin = new Vector2(24, 24);
            ((RectTransform)blackScroll.transform).offsetMax = new Vector2(-24, -258);
            view.BlacklistBody = blackScroll.gameObject;
            Label(blackBody, "افراد غیرمجاز برای ورود به کلن", view.Font, 36, 0);
            view.BlacklistRows = ListRoot(blackBody, "BlockedMembers");

            var discovery = (RectTransform)view.ExplorePanel.transform;
            var search = At("Search", discovery, 32, 18, 1016, 116);
            var searchLayout = search.gameObject.AddComponent<HorizontalLayoutGroup>(); searchLayout.spacing = 24;
            searchLayout.childControlWidth = searchLayout.childControlHeight = true; searchLayout.childForceExpandWidth = false;
            view.SearchInput = Input(search, "نام یا شناسهٔ کلن", view.Font, 64);
            view.SearchInput.GetComponent<LayoutElement>().flexibleWidth = 4;
            view.SearchButton = RowButton(search, "جستجو", view.Font, null);
            view.SearchButton.GetComponent<LayoutElement>().preferredWidth = 200; view.SearchButton.GetComponent<LayoutElement>().flexibleWidth = 0;
            TextAt(discovery, "کلن‌های پیشنهادی برای شما", view.Font, 36, 60, 190, 960, 65);
            var resultScroll = Scroll(discovery, "SearchResults", Vector2.zero, Vector2.one, out view.SearchRows);
            ((RectTransform)resultScroll.transform).offsetMin = new Vector2(24, 88);
            ((RectTransform)resultScroll.transform).offsetMax = new Vector2(-24, -390);
            var paging = Bottom("Paging", discovery, 32, 8, 1016, 68);
            var pagingLayout = paging.gameObject.AddComponent<HorizontalLayoutGroup>(); pagingLayout.spacing = 20;
            pagingLayout.childControlWidth = pagingLayout.childControlHeight = true;
            view.PreviousPage = RowButton(paging, "قبلی", view.Font, null);
            view.PageLabel = Label(paging, "صفحهٔ ۱", view.Font, 28, 1);
            view.NextPage = RowButton(paging, "بعدی", view.Font, null);

            var chat = (RectTransform)view.ChatPanel.transform;
            view.MessageScroll = Scroll(chat, "Messages", Vector2.zero, Vector2.one, out view.MessageRows);
            ((RectTransform)view.MessageScroll.transform).offsetMin = new Vector2(0, 180);
            var messageLayout = view.MessageRows.GetComponent<VerticalLayoutGroup>();
            messageLayout.padding = new RectOffset(100, 240, 20, 20); messageLayout.spacing = 28;
            var compose = Bottom("Composer", chat, 60, 0, 960, 136);
            var typing = Bottom("Typing", chat, 70, 140, 900, 40);
            view.TypingLabel = Label(typing, "", view.Font, 26, 0); Stretch((RectTransform)view.TypingLabel.transform);
            var composeRow = compose.gameObject.AddComponent<HorizontalLayoutGroup>(); composeRow.spacing = 16;
            composeRow.childControlWidth = composeRow.childControlHeight = true; composeRow.childForceExpandWidth = false;
            view.ShareInviteButton = RowButton(compose, "+", view.Font, null);
            view.ShareInviteButton.GetComponent<LayoutElement>().preferredWidth = 90; view.ShareInviteButton.GetComponent<LayoutElement>().flexibleWidth = 0;
            view.MessageInput = Input(compose, "پیام…", view.Font, 200);
            view.MessageInput.GetComponent<LayoutElement>().flexibleWidth = 5;
            view.MobileMessageInput = view.MessageInput.GetComponent<MobileInputField>();
            view.MobileMessageInput.ReturnKey = MobileInputField.ReturnKeyType.Send;
            view.SendButton = RowButton(compose, "ارسال", view.Font, null);
            view.SendButton.GetComponent<LayoutElement>().preferredWidth = 125; view.SendButton.GetComponent<LayoutElement>().flexibleWidth = 0;

            view.CreatePanel = FullPage("CreateClan", design, 222, 190);
            view.FormPanel = Modal("ClanSettings", design, 52, 132, 150, out var settings);
            view.FormTitle = TextAt(settings, "تنظیمات کلن", view.Font, 42, 170, 14, 560, 80);
            view.FormTitle.alignment = TextAlignmentOptions.Center;
            view.CancelForm = ButtonAt(settings, "×", view.Font, 814, 8, 96, 96);
            var formScroll = Scroll(settings, "FormFields", Vector2.zero, Vector2.one, out var formBody);
            ((RectTransform)formScroll.transform).offsetMin = new Vector2(24, 24);
            ((RectTransform)formScroll.transform).offsetMax = new Vector2(-24, -150);
            view.FormFields = (RectTransform)formScroll.transform;
            view.FormFields.SetParent(view.CreatePanel.transform, false); Stretch(view.FormFields);
            view.FormFields.offsetMin = new Vector2(70, 32); view.FormFields.offsetMax = new Vector2(-70, -36);
            formBody.GetComponent<VerticalLayoutGroup>().spacing = 46;
            view.FormBanner = Label(formBody, "کلن خودت را بساز\nتیمت را کنار هم جمع کن", view.Font, 42, 0);
            view.FormBanner.GetComponent<LayoutElement>().minHeight = 210;
            var emblemRow = FormRow(formBody, "نماد کلن", view.Font, 150);
            view.EmblemRow = emblemRow.gameObject;
            view.EmblemLabel = Label(emblemRow, "نماد ۱", view.Font, 36, 0);
            view.EmblemLabel.GetComponent<LayoutElement>().flexibleWidth = 2;
            view.ChooseEmblem = RowButton(emblemRow, "انتخاب", view.Font, null);
            view.NameInput = FormInput(formBody, "نام کلن", "نام کلن", view.Font, 32, 96);
            view.DescriptionInput = FormInput(formBody, "توضیحات", "توضیحات", view.Font, 300, 348);
            view.DescriptionInput.lineType = TMP_InputField.LineType.MultiLineNewline;
            var visibility = FormRow(formBody, "نوع کلن", view.Font, 96);
            view.VisibilityPrevious = RowButton(visibility, "‹", view.Font, null);
            view.VisibilityInput = Dropdown(visibility, view.Font);
            view.VisibilityInput.GetComponent<LayoutElement>().flexibleWidth = 4;
            view.VisibilityNext = RowButton(visibility, "›", view.Font, null);
            var score = FormRow(formBody, "حداقل امتیاز", view.Font, 96);
            view.MinimumPrevious = RowButton(score, "−", view.Font, null);
            view.MinimumInput = Input(score, "0", view.Font, 12);
            view.MinimumInput.GetComponent<LayoutElement>().flexibleWidth = 4;
            view.MinimumInput.contentType = TMP_InputField.ContentType.DecimalNumber;
            view.MinimumNext = RowButton(score, "+", view.Font, null);
            var save = Row(formBody, "SaveRow"); save.GetComponent<LayoutElement>().minHeight = 240;
            save.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            view.SaveButton = RowButton(save, "ایجاد کلن", view.Font, null);
            view.SaveButton.GetComponent<LayoutElement>().preferredWidth = 350; view.SaveButton.GetComponent<LayoutElement>().minHeight = 156;
            view.SaveButton.GetComponent<LayoutElement>().flexibleWidth = 0;

            var confirmation = Rect("Confirmation", design); Stretch(confirmation);
            confirmation.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .7f);
            var dialog = Rect("Dialog", confirmation);
            dialog.anchorMin = dialog.anchorMax = new Vector2(.5f, .5f);
            dialog.sizeDelta = new Vector2(824, 548);
            dialog.gameObject.AddComponent<Image>().color = Surface;
            TextAt(dialog, "کلن", view.Font, 40, 180, 8, 464, 90).alignment = TextAlignmentOptions.Center;
            view.CloseConfirmation = ButtonAt(dialog, "×", view.Font, 688, 8, 96, 90);
            view.ConfirmationPanel = confirmation.gameObject;
            view.ConfirmationText = TextAt(dialog, "", view.Font, 43, 48, 150, 728, 200);
            view.ConfirmationText.alignment = TextAlignmentOptions.Center;
            view.ReportReason = Input(dialog, "دلیل گزارش", view.Font, 200);
            Place((RectTransform)view.ReportReason.transform, 48, 288, 728, 96);
            view.ConfirmButton = ButtonAt(dialog, "بله", view.Font, 120, 410, 260, 94);
            view.CancelConfirmation = ButtonAt(dialog, "نه", view.Font, 448, 410, 260, 94);
            var context = Rect("ContextMenu", design); Stretch(context);
            context.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .12f);
            view.ContextPanel = context.gameObject;
            view.CloseContext = context.gameObject.AddComponent<Button>();
            view.ContextBox = Box("Menu", context, new Vector2(.5f, .5f), new Vector2(.5f, .5f));
            view.ContextBox.sizeDelta = new Vector2(400, 300);
            view.ContextBox.gameObject.AddComponent<Image>().color = Surface;
            view.ContextTitle = Label(view.ContextBox, "", view.Font, 32, 0);
            view.ContextActionTemplate = RowButton(view.ContextBox, "عملیات", view.Font, null);
            view.ContextActionTemplate.gameObject.SetActive(false);
            view.EmblemRow.SetActive(false);
            var templates = Rect("RowTemplates", design);
            view.MessageTemplate = ItemTemplate(templates, "MessageTemplate", view.Font, true);
            view.MemberTemplate = ItemTemplate(templates, "MemberTemplate", view.Font, false);
            view.SearchTemplate = ItemTemplate(templates, "SearchTemplate", view.Font, false);
            templates.gameObject.SetActive(false);
            view.ChatPanel.SetActive(false); view.MembersPanel.SetActive(false); view.FormPanel.SetActive(false);
            view.CreatePanel.SetActive(false); view.ConfirmationPanel.SetActive(false); context.gameObject.SetActive(false);
            return view;
        }

        private static RectTransform At(string name, Transform parent, float x, float y, float width, float height)
        { var rect = Rect(name, parent); Place(rect, x, y, width, height); return rect; }
        private static void Place(RectTransform rect, float x, float y, float width, float height)
        { rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(width, height); }
        private static RectTransform Bottom(string name, Transform parent, float x, float bottom, float width, float height)
        { var rect = Rect(name, parent); rect.anchorMin = rect.anchorMax = Vector2.zero; rect.pivot = Vector2.zero; rect.anchoredPosition = new Vector2(x, bottom); rect.sizeDelta = new Vector2(width, height); return rect; }
        private static TMP_Text TextAt(Transform parent, string text, TMP_FontAsset font, int size, float x, float y, float width, float height)
        { var label = Label(parent, text, font, size, 0); Place((RectTransform)label.transform, x, y, width, height); return label; }
        private static Button ButtonAt(Transform parent, string text, TMP_FontAsset font, float x, float y, float width, float height)
        { var button = RowButton(parent, text, font, null); Place((RectTransform)button.transform, x, y, width, height); return button; }
        private static GameObject FullPage(string name, RectTransform parent, float top, float bottom)
        { var rect = Rect(name, parent); Stretch(rect); rect.offsetMin = new Vector2(0, bottom); rect.offsetMax = new Vector2(0, -top); return rect.gameObject; }
        private static GameObject Modal(string name, RectTransform parent, float side, float top, float bottom, out RectTransform body)
        {
            var overlay = Rect(name, parent); Stretch(overlay); overlay.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .65f);
            body = Rect("Window", overlay); Stretch(body); body.offsetMin = new Vector2(side, bottom); body.offsetMax = new Vector2(-side, -top);
            body.gameObject.AddComponent<Image>().color = Surface; return overlay.gameObject;
        }
        private static RectTransform ListRoot(Transform parent, string name)
        {
            var root = Rect(name, parent); var layout = root.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 14; layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandHeight = false; layout.childForceExpandWidth = true; return root;
        }
        private static RectTransform FormRow(Transform parent, string title, TMP_FontAsset font, float height)
        {
            var row = Row(parent, title); row.GetComponent<LayoutElement>().minHeight = height;
            row.GetComponent<HorizontalLayoutGroup>().spacing = 14;
            var label = Label(row, title, font, 36, 0); label.GetComponent<LayoutElement>().preferredWidth = 270;
            return row;
        }
        private static TMP_InputField FormInput(Transform parent, string title, string hint, TMP_FontAsset font, int limit, float height)
        {
            var row = FormRow(parent, title, font, height); var field = Input(row, hint, font, limit);
            field.GetComponent<LayoutElement>().flexibleWidth = 3; field.GetComponent<LayoutElement>().minHeight = height;
            return field;
        }

        private static ClanListItemView ItemTemplate(Transform parent, string name, TMP_FontAsset font, bool message)
        {
            var root = message ? MessageRow(parent, false) : Rect(name, parent); root.name = name;
            if (!message) root.gameObject.AddComponent<Image>().color = Surface;
            var item = root.gameObject.AddComponent<ClanListItemView>();
            item.Background = root.GetComponent<Image>();
            (root.GetComponent<Button>() ?? root.gameObject.AddComponent<Button>()).targetGraphic = item.Background;
            item.UseContextMenu = true;
            item.Heading = Label(root, "عنوان", font, message ? 32 : 38, 0);
            item.Body = Label(root, "متن", font, message ? 38 : 28, 0);
            root.gameObject.AddComponent<LayoutElement>().minHeight = message ? 180 : 140;
            if (!message)
            {
                var horizontal = root.gameObject.AddComponent<HorizontalLayoutGroup>(); horizontal.padding = new RectOffset(24, 24, 16, 16);
                horizontal.spacing = 24; horizontal.childControlWidth = horizontal.childControlHeight = true;
                horizontal.childForceExpandHeight = false; horizontal.childForceExpandWidth = false;
                var avatar = Rect("AvatarPlaceholder", root); avatar.SetAsFirstSibling();
                avatar.gameObject.AddComponent<Image>().color = Accent;
                var avatarLayout = avatar.gameObject.AddComponent<LayoutElement>(); avatarLayout.preferredWidth = 96; avatarLayout.minHeight = 96;
                var avatarText = Label(avatar, "نماد", font, 26, 0); Stretch((RectTransform)avatarText.transform); avatarText.alignment = TextAlignmentOptions.Center;
                item.Heading.GetComponent<LayoutElement>().flexibleWidth = 3;
                item.Body.GetComponent<LayoutElement>().preferredWidth = 300;
            }
            if (message)
            { item.Heading.alignment = TextAlignmentOptions.Left; item.Timestamp = Label(root, "", font, 23, 0); item.Timestamp.alignment = TextAlignmentOptions.Right; }
            item.Actions = Row(root, "Actions");
            item.ActionTemplate = RowButton(item.Actions, "عملیات", font, null);
            item.ActionTemplate.gameObject.SetActive(false); root.gameObject.SetActive(false);
            return item;
        }

        private static GameObject Page(string name, RectTransform parent)
        {
            var rect = Rect(name, parent); Stretch(rect);
            rect.offsetMin = new Vector2(16, 104); rect.offsetMax = new Vector2(-16, -188);
            return rect.gameObject;
        }
        public static RectTransform Rect(string name, Transform parent)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            gameObject.layer = 5; gameObject.transform.SetParent(parent, false);
            return (RectTransform)gameObject.transform;
        }
        private static void Stretch(RectTransform rect)
        { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero; }
        private static RectTransform Box(string name, RectTransform parent, Vector2 min, Vector2 max)
        {
            var rect = Rect(name, parent); Stretch(rect); rect.anchorMin = min; rect.anchorMax = max;
            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 8, 8); layout.spacing = 8;
            layout.childControlHeight = true; layout.childControlWidth = true;
            layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
            return rect;
        }
        private static RectTransform FixedBox(string name, RectTransform parent, bool top, float height)
        {
            var rect = Box(name, parent, new Vector2(0, top ? 1 : 0), new Vector2(1, top ? 1 : 0));
            rect.offsetMin = top ? new Vector2(0, -height) : Vector2.zero;
            rect.offsetMax = top ? Vector2.zero : new Vector2(0, height);
            return rect;
        }
        public static RectTransform Row(Transform parent, string name)
        {
            var row = Rect(name, parent);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 8; layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            row.gameObject.AddComponent<LayoutElement>().minHeight = 56;
            return row;
        }
        public static RectTransform MessageRow(Transform parent, bool mine)
        {
            var row = Rect(mine ? "MyMessage" : "Message", parent);
            row.gameObject.AddComponent<Image>().color = mine ? new Color(.09f, .27f, .30f, 1) : Surface;
            var layout = row.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(16, 16, 12, 12); layout.spacing = 8;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            return row;
        }
        public static TMP_Text Label(Transform parent, string text, TMP_FontAsset font, int size, float flexible)
        {
            var rect = Rect("Label", parent);
            var label = rect.gameObject.AddComponent<RTLTextMeshPro>();
            label.font = font; label.fontSize = size; label.color = new Color(.91f, .94f, .98f, 1);
            label.alignment = TextAlignmentOptions.Right; label.richText = false;
            label.raycastTarget = false; label.Farsi = true; label.PreserveNumbers = true; label.text = text;
            var layout = rect.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = size + 10; layout.flexibleHeight = flexible;
            if (flexible > 0) layout.flexibleWidth = flexible;
            return label;
        }
        public static Button RowButton(Transform parent, string text, TMP_FontAsset font, Action action)
        {
            var rect = Rect("Button_" + text, parent);
            var image = rect.gameObject.AddComponent<Image>(); image.color = Accent;
            var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            var colors = button.colors; colors.disabledColor = new Color(.5f, .5f, .5f, .45f); button.colors = colors;
            var layout = rect.gameObject.AddComponent<LayoutElement>(); layout.minHeight = 88; layout.flexibleWidth = 1;
            var label = Label(rect, text, font, 34, 0); Stretch((RectTransform)label.transform);
            ((RectTransform)label.transform).offsetMin = new Vector2(8, 4);
            ((RectTransform)label.transform).offsetMax = new Vector2(-8, -4);
            label.alignment = TextAlignmentOptions.Center;
            if (action != null) button.onClick.AddListener(() => action());
            return button;
        }
        private static TMP_InputField Input(Transform parent, string hint, TMP_FontAsset font, int limit)
        {
            var root = Rect("Input_" + hint, parent);
            var image = root.gameObject.AddComponent<Image>(); image.color = Surface;
            root.gameObject.AddComponent<LayoutElement>().minHeight = 96;
            var viewport = Rect("TextArea", root); Stretch(viewport);
            viewport.offsetMin = new Vector2(14, 6); viewport.offsetMax = new Vector2(-14, -6);
            viewport.gameObject.AddComponent<RectMask2D>();
            // UMI handles the native caret; RTL text also stays readable after focus is lost.
            var text = Rect("Text", viewport); Stretch(text);
            var label = text.gameObject.AddComponent<RTLTextMeshPro>();
            label.Farsi = true; label.PreserveNumbers = true;
            label.font = font; label.fontSize = 36; label.alignment = TextAlignmentOptions.MidlineRight;
            label.richText = false; label.raycastTarget = false; label.color = Color.white;
            var placeholder = Label(viewport, hint, font, 34, 0);
            Stretch((RectTransform)placeholder.transform); placeholder.color = new Color(.65f, .72f, .8f, 1);
            var field = root.gameObject.AddComponent<TMP_InputField>();
            field.targetGraphic = image; field.textViewport = viewport; field.textComponent = label;
            field.placeholder = placeholder; field.characterLimit = limit;
            field.richText = false; field.lineType = TMP_InputField.LineType.SingleLine;
            root.gameObject.AddComponent<MobileInputField>();
            return field;
        }
        private static ScrollRect Scroll(RectTransform parent, string name, Vector2 min, Vector2 max, out RectTransform content)
        {
            var root = Rect(name, parent); Stretch(root); root.anchorMin = min; root.anchorMax = max;
            root.gameObject.AddComponent<Image>().color = new Color(.035f, .06f, .10f, .6f);
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped;
            var viewport = Rect("Viewport", root); Stretch(viewport); viewport.gameObject.AddComponent<RectMask2D>();
            content = Rect("Content", viewport); content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f, 1); content.sizeDelta = Vector2.zero;
            content.anchoredPosition = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 8, 8); layout.spacing = 24;
            layout.childControlHeight = layout.childControlWidth = true;
            layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport; scroll.content = content;
            return scroll;
        }
        private static TMP_Dropdown Dropdown(RectTransform parent, TMP_FontAsset font)
        {
            var root = Rect("Visibility", parent); root.gameObject.AddComponent<Image>().color = Surface;
            root.gameObject.AddComponent<LayoutElement>().minHeight = 96;
            var caption = Label(root, "عمومی", font, 36, 0); Stretch((RectTransform)caption.transform);
            var template = Rect("Template", root); template.anchorMin = new Vector2(0, 0); template.anchorMax = new Vector2(1, 0);
            template.pivot = new Vector2(.5f, 1); template.sizeDelta = new Vector2(0, 190);
            template.anchoredPosition = Vector2.zero;
            template.gameObject.AddComponent<Image>().color = Surface;
            var viewport = Rect("Viewport", template); Stretch(viewport); viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect("Content", viewport); content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f, 1); content.sizeDelta = new Vector2(0, 56);
            content.anchoredPosition = Vector2.zero;
            var item = Rect("Item", content); Stretch(item);
            var image = item.gameObject.AddComponent<Image>(); image.color = Accent;
            var toggle = item.gameObject.AddComponent<Toggle>(); toggle.targetGraphic = image;
            var itemLabel = Label(item, "نوع کلن", font, 28, 0); Stretch((RectTransform)itemLabel.transform);
            var scroll = template.gameObject.AddComponent<ScrollRect>(); scroll.horizontal = false; scroll.viewport = viewport; scroll.content = content;
            var dropdown = root.gameObject.AddComponent<TMP_Dropdown>();
            dropdown.targetGraphic = root.GetComponent<Image>(); dropdown.captionText = caption; dropdown.template = template; dropdown.itemText = itemLabel;
            dropdown.options = new System.Collections.Generic.List<TMP_Dropdown.OptionData>
            { new TMP_Dropdown.OptionData("عمومی"), new TMP_Dropdown.OptionData("خصوصی"), new TMP_Dropdown.OptionData("بسته") };
            dropdown.RefreshShownValue(); template.gameObject.SetActive(false);
            return dropdown;
        }
    }
}
