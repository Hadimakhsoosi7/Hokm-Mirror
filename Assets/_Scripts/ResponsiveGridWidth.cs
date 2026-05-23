using UnityEngine;
using UnityEngine.UI;

[ExecuteInEditMode]
[RequireComponent(typeof(GridLayoutGroup))]
[RequireComponent(typeof(RectTransform))]
public class ResponsiveGridWidth : MonoBehaviour
{
    [Header("Grid Settings")]
    public int columns = 2;
    [Tooltip("Width divided by Height (e.g., 16/9 = 1.77)")]
    public float cellAspectRatio = 1f;

    [Header("Relative Spacing")]
    [Tooltip("Percentage of Container Width (0.01 = 1%)")]
    public float horizontalSpacingPercent = 0.02f;
    [Tooltip("Percentage of Child Height (0.01 = 1%)")]
    public float verticalSpacingPercent = 0.05f;

    private GridLayoutGroup grid;
    private RectTransform rectTransform;

    void Start()
    {
        grid = GetComponent<GridLayoutGroup>();
        rectTransform = GetComponent<RectTransform>();
        UpdateCellWidth();
    }

    void OnRectTransformDimensionsChange()
    {
        UpdateCellWidth();
    }

    void Update()
    {
        if (!Application.isPlaying)
        {
            UpdateCellWidth();
        }
    }

    public void UpdateCellWidth()
    {
        if (grid == null || rectTransform == null || columns <= 0 || cellAspectRatio <= 0) return;

        float containerWidth = rectTransform.rect.width;
        if (containerWidth <= 0) return;

        // 1. Calculate Horizontal Spacing
        float dynamicSpacingX = containerWidth * horizontalSpacingPercent;

        // 2. Calculate Available Width and Cell Width
        float availableWidth = containerWidth - grid.padding.left - grid.padding.right - (dynamicSpacingX * (columns - 1));
        float cellWidth = availableWidth / columns;

        // 3. Calculate Cell Height using Aspect Ratio
        float cellHeight = cellWidth / cellAspectRatio;

        // 4. Calculate Vertical Spacing based on new Cell Height
        float dynamicSpacingY = cellHeight * verticalSpacingPercent;

        // 5. Apply Values
        grid.spacing = new Vector2(dynamicSpacingX, dynamicSpacingY);
        grid.cellSize = new Vector2(cellWidth, cellHeight);
    }
}
