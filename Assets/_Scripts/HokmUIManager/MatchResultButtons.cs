using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Puts the result screen buttons in one centered row. Hidden buttons leave no gap, and the row
/// is anchored to the screen height, so it stays visible on foldables.
/// </summary>
public static class MatchResultButtons
{
    private const string RowName = "Btns";
    private const string ExitName = "ReturnTomainmenu";
    private const string RematchName = "ReMatchBtn";
    private const string ChatName = "ChatAfterMaychBtn";

    private const float RowCenterY = 0.119f;
    private const float RowSideMargin = 0.03f;
    private const float ButtonWidth = 300f;
    private const float ButtonHeight = 117f;
    private const float Spacing = 24f;

    private static readonly Color32 RematchTextColor = new Color32(58, 34, 0, 255);

    /// <param name="rematch">Null hides the play again button.</param>
    public static void Arrange(GameObject panel, bool showChat, MatchRematch rematch)
    {
        if (panel == null) return;
        var row = panel.transform.Find(RowName) as RectTransform;
        if (row == null) return;

        row.anchorMin = new Vector2(RowSideMargin, RowCenterY);
        row.anchorMax = new Vector2(1f - RowSideMargin, RowCenterY);
        row.pivot = new Vector2(0.5f, 0.5f);
        row.anchoredPosition = Vector2.zero;
        row.sizeDelta = new Vector2(0f, ButtonHeight);

        if (!row.TryGetComponent(out HorizontalLayoutGroup layout))
            layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = Spacing;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = true;

        Place(row, ExitName, 0, true);
        Transform rematchButton = Place(row, RematchName, 1, rematch != null);
        Place(row, ChatName, 2, showChat);

        if (rematch == null || rematchButton == null) return;
        if (rematchButton.TryGetComponent(out Image image) && rematch.ButtonSprite != null)
            image.sprite = rematch.ButtonSprite;
        var label = rematchButton.GetComponentInChildren<TMPro.TMP_Text>(true);
        if (label != null) label.color = RematchTextColor;
        if (rematchButton.TryGetComponent(out Button button)) rematch.Bind(button);
    }

    private static Transform Place(Transform row, string name, int order, bool visible)
    {
        Transform button = row.Find(name);
        if (button == null) return null;
        // Narrow screens shrink the buttons together instead of pushing one off the edge.
        if (!button.TryGetComponent(out LayoutElement element))
            element = button.gameObject.AddComponent<LayoutElement>();
        element.minWidth = 0f;
        element.preferredWidth = ButtonWidth;
        element.flexibleWidth = 0f;
        button.SetSiblingIndex(order);
        button.gameObject.SetActive(visible);
        return button;
    }
}
