using System.IO;
using RTLTMPro;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Hokm.Clans.Editor
{
    // Creates the simple starting layout once. An existing prefab is never overwritten, so art edits are safe.
    public static class ClanGoldenPassGiftPrefabBuilder
    {
        private const string PrefabPath = "Assets/_Assets/Resources/" + ClanGoldenPassGiftMessageView.ResourceName + ".prefab";
        private const string FontPath = "Assets/_Assets/Fonts/Lalezar-Fixed SDF.asset";

        [InitializeOnLoadMethod]
        private static void BuildIfMissing()
        {
            if (!File.Exists(PrefabPath)) EditorApplication.delayCall += BuildWhenReady;
        }

        private static void BuildWhenReady()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += BuildWhenReady;
                return;
            }
            if (!EditorApplication.isPlayingOrWillChangePlaymode && !File.Exists(PrefabPath)) Build();
        }

        [MenuItem("Tools/Hokm/Clan/Select Golden Pass Gift Message Prefab")]
        private static void SelectPrefab()
        {
            if (!File.Exists(PrefabPath)) Build();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Selection.activeObject = prefab;
            EditorGUIUtility.PingObject(prefab);
        }

        private static void Build()
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            var root = new GameObject(ClanGoldenPassGiftMessageView.ResourceName, typeof(RectTransform));
            try
            {
                var rootRect = (RectTransform)root.transform;
                rootRect.sizeDelta = new Vector2(900, 320);
                var layout = root.AddComponent<LayoutElement>();
                layout.minHeight = 320;
                layout.preferredHeight = 320;

                var background = AddImage("Background", rootRect, Vector2.zero, Vector2.one, new Color(.20f, .16f, .42f, 1));
                background.raycastTarget = true;

                var sender = AddRtlText("SenderName", rootRect, new Vector2(.30f, .78f), new Vector2(.96f, .97f), font, 34, TextAlignmentOptions.MidlineRight, "نام بازیکن");
                AddRtlText("Title", rootRect, new Vector2(.30f, .50f), new Vector2(.96f, .76f), font, 40, TextAlignmentOptions.MidlineRight, "اشتراک طلایی گرفت");
                var time = AddRtlText("Time", rootRect, new Vector2(.04f, .80f), new Vector2(.30f, .97f), font, 24, TextAlignmentOptions.MidlineLeft, "زمان");

                var rewardPanel = AddImage("RewardPanel", rootRect, Vector2.zero, new Vector2(1, .42f), new Color(.08f, .07f, .24f, 1));
                var panelRect = rewardPanel.rectTransform;

                var buttonImage = AddImage("ClaimButton", panelRect, new Vector2(.03f, .14f), new Vector2(.30f, .86f), new Color(.27f, .70f, .24f, 1));
                buttonImage.raycastTarget = true;
                var button = buttonImage.gameObject.AddComponent<Button>();
                button.targetGraphic = buttonImage;
                var claimLabel = AddRtlText("Label", buttonImage.rectTransform, new Vector2(.05f, .05f), new Vector2(.95f, .95f), font, 34, TextAlignmentOptions.Center, "دریافت");
                claimLabel.enableAutoSizing = true;
                claimLabel.fontSizeMin = 16;
                claimLabel.fontSizeMax = 34;

                var coinIcon = AddImage("CoinIcon", panelRect, new Vector2(.32f, .14f), new Vector2(.41f, .86f), new Color(.98f, .78f, .20f, 1));
                coinIcon.preserveAspect = true;

                var amount = AddChild<TextMeshProUGUI>("RewardAmount", panelRect, new Vector2(.42f, .14f), new Vector2(.56f, .86f));
                ConfigureText(amount, font, 38, TextAlignmentOptions.Center);
                amount.text = "x 500";

                var rewardText = AddRtlText("RewardText", panelRect, new Vector2(.57f, .14f), new Vector2(.97f, .86f), font, 30, TextAlignmentOptions.MidlineRight, "جایزه رایگان از طرف هم‌اتحادی شما");
                rewardText.enableAutoSizing = true;
                rewardText.fontSizeMin = 16;
                rewardText.fontSizeMax = 30;

                var item = root.AddComponent<ClanListItemView>();
                item.Heading = sender;
                item.Timestamp = time;
                item.UseContextMenu = true;

                var view = root.AddComponent<ClanGoldenPassGiftMessageView>();
                view.RewardAmount = amount;
                view.ClaimButton = button;
                view.ClaimLabel = claimLabel;

                Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log("Golden pass gift message prefab created: " + PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
            AssetDatabase.Refresh();
        }

        private static T AddChild<T>(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax) where T : Component
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect.gameObject.AddComponent<T>();
        }

        private static Image AddImage(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Color color)
        {
            var image = AddChild<Image>(name, parent, anchorMin, anchorMax);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static RTLTextMeshPro AddRtlText(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, TMP_FontAsset font, float size, TextAlignmentOptions alignment, string text)
        {
            var label = AddChild<RTLTextMeshPro>(name, parent, anchorMin, anchorMax);
            ConfigureText(label, font, size, alignment);
            label.Farsi = true;
            label.PreserveNumbers = true;
            label.text = text;
            return label;
        }

        private static void ConfigureText(TMP_Text label, TMP_FontAsset font, float size, TextAlignmentOptions alignment)
        {
            if (font != null) label.font = font;
            label.fontSize = size;
            label.alignment = alignment;
            label.color = Color.white;
            label.richText = false;
            label.raycastTarget = false;
        }
    }
}
