using RTLTMPro;
using Tetra;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class MonthlyPrizePanelBuilder
{
    // Builds the panel in the open Menu scene, reusing the daily reward panel's look.
    [MenuItem("Tools/Hokm/Build Monthly Prize Panel")]
    private static void Build()
    {
        var existing = Object.FindFirstObjectByType<MonthlyPrizePanelUI>(FindObjectsInactive.Include);
        if (existing != null)
        {
            Selection.activeObject = existing.gameObject;
            EditorUtility.DisplayDialog("Monthly Prize Panel", "This scene already has the panel.", "OK");
            return;
        }

        var daily = Object.FindFirstObjectByType<DailyRewardUI>(FindObjectsInactive.Include);
        var vfx = Object.FindFirstObjectByType<CurrencyVFXManager>(FindObjectsInactive.Include);
        var badges = Object.FindFirstObjectByType<BadgeManager>(FindObjectsInactive.Include);
        if (daily == null || vfx == null || badges == null)
        {
            EditorUtility.DisplayDialog("Monthly Prize Panel", "Open the Menu scene first.", "OK");
            return;
        }

        var dailySerialized = new SerializedObject(daily);
        var dailyPanel = dailySerialized.FindProperty("rewardPanel").objectReferenceValue as GameObject;
        var dailyClaim = dailySerialized.FindProperty("claimButton").objectReferenceValue as Button;
        var dailyLabel = dailySerialized.FindProperty("claimButtonText").objectReferenceValue as TMP_Text;
        if (dailyPanel == null || dailyClaim == null || dailyLabel == null)
        {
            EditorUtility.DisplayDialog("Monthly Prize Panel", "DailyRewardUI references are missing.", "OK");
            return;
        }

        var scaler = dailyPanel.GetComponentInParent<CanvasScaler>(true);
        float width = (scaler != null ? scaler.referenceResolution.x : 1080f) * 0.85f;
        float height = width * 1.05f;

        // Full-screen dim layer. The script lives here so the whole popup animates together.
        var root = new GameObject("MonthlyPrizePanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
        Undo.RegisterCreatedObjectUndo(root, "Build Monthly Prize Panel");
        var rootRect = root.GetComponent<RectTransform>();
        rootRect.SetParent(dailyPanel.transform.parent, false);
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;
        root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.75f);
        root.AddComponent<AutoPanelAnimator>();

        var card = new GameObject("Card", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var cardRect = card.GetComponent<RectTransform>();
        cardRect.SetParent(rootRect, false);
        Place(cardRect, Vector2.zero, new Vector2(width, height));
        CopyBackground(dailyPanel, card.GetComponent<Image>());

        TMP_FontAsset font = dailyLabel.font;
        CreateText("Title", cardRect, font, "تبریک!", width * 0.11f, height * 0.36f, width, height, new Color(1f, 0.84f, 0.3f));
        var message = CreateText("Message", cardRect, font, "", width * 0.058f, height * 0.17f, width, height, Color.white);
        var amount = CreateText("Amount", cardRect, font, "900", width * 0.13f, -height * 0.07f, width * 0.55f, height, new Color(1f, 0.84f, 0.3f));
        amount.rectTransform.anchoredPosition += new Vector2(-width * 0.1f, 0f);

        var icon = new GameObject("CashIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var iconRect = icon.GetComponent<RectTransform>();
        iconRect.SetParent(cardRect, false);
        Place(iconRect, new Vector2(width * 0.22f, -height * 0.07f), Vector2.one * (width * 0.2f));
        var iconImage = icon.GetComponent<Image>();
        iconImage.sprite = vfx.cashSprite;
        iconImage.preserveAspect = true;
        iconImage.raycastTarget = false;

        // The clone keeps the daily button's art and press feedback, without its callbacks.
        var claimObject = Object.Instantiate(dailyClaim.gameObject, cardRect, false);
        claimObject.name = "ClaimButton";
        claimObject.SetActive(true);
        var claim = claimObject.GetComponent<Button>();
        claim.onClick = new Button.ButtonClickedEvent();
        claim.interactable = true;
        var claimRect = claimObject.GetComponent<RectTransform>();
        Vector2 claimSize = dailyClaim.GetComponent<RectTransform>().rect.size;
        if (claimSize.x < 1f || claimSize.y < 1f) claimSize = new Vector2(width * 0.6f, height * 0.16f);
        Place(claimRect, new Vector2(0f, -height * 0.33f), claimSize);
        var claimLabel = claimObject.GetComponentInChildren<TMP_Text>(true);
        claimLabel.gameObject.SetActive(true);
        claimLabel.text = "دریافت جایزه";

        var panel = root.AddComponent<MonthlyPrizePanelUI>();
        var serialized = new SerializedObject(panel);
        serialized.FindProperty("messageText").objectReferenceValue = message;
        serialized.FindProperty("amountText").objectReferenceValue = amount;
        serialized.FindProperty("claimButton").objectReferenceValue = claim;
        serialized.FindProperty("claimButtonText").objectReferenceValue = claimLabel;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        var badgesSerialized = new SerializedObject(badges);
        badgesSerialized.FindProperty("monthlyPrizePanel").objectReferenceValue = panel;
        badgesSerialized.ApplyModifiedProperties();

        root.SetActive(false);
        Selection.activeObject = root;
        EditorSceneManager.MarkSceneDirty(root.scene);
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void CopyBackground(GameObject source, Image target)
    {
        Image best = null;
        float bestArea = 0f;

        foreach (var image in source.GetComponentsInChildren<Image>(true))
        {
            if (image.sprite == null || !image.name.Contains("BG")) continue;
            float area = image.rectTransform.rect.width * image.rectTransform.rect.height;
            if (area > bestArea)
            {
                best = image;
                bestArea = area;
            }
        }

        if (best == null)
        {
            target.color = new Color(0.16f, 0.12f, 0.3f, 1f);
            return;
        }

        target.sprite = best.sprite;
        target.type = best.type;
        target.color = best.color;
        target.pixelsPerUnitMultiplier = best.pixelsPerUnitMultiplier;
    }

    private static RTLTextMeshPro CreateText(
        string name, RectTransform parent, TMP_FontAsset font, string text,
        float size, float y, float width, float height, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Place(rect, new Vector2(0f, y), new Vector2(width * 0.9f, height * 0.18f));

        var label = go.AddComponent<RTLTextMeshPro>();
        label.font = font;
        label.fontSize = size;
        label.alignment = TextAlignmentOptions.Center;
        label.color = color;
        label.raycastTarget = false;
        label.text = text;
        return label;
    }
}
