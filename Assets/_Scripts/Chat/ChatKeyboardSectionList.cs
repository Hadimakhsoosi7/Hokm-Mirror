using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(ScrollRect))]
public sealed class ChatKeyboardSectionList : MonoBehaviour, IBeginDragHandler
{
    public ChatKeyboardSection[] Sections;
    public int Columns = 9;
    public float JumpDuration = .22f;
    public event Action<int> SelectionChanged;
    private ScrollRect scroll;
    private Vector2 viewportSize;
    private float[] sectionTops;
    private int selected = -1, jumpIndex = -1;
    private float jumpStart, jumpTime;
    private bool initialized, changingLayout, layoutPending, hasBuilt;

    public void Initialize()
    {
        if (initialized) return;
        initialized = true;
        scroll = GetComponent<ScrollRect>();
        scroll.onValueChanged.AddListener(Scrolled);
        Rebuild();
    }

    public struct ReadingPosition { public int Section; public float Offset; }
    public ReadingPosition Capture()
    {
        Initialize();
        if (!hasBuilt) return new ReadingPosition();
        int index = CurrentSection();
        return new ReadingPosition { Section = index, Offset = scroll.content.anchoredPosition.y - Top(index) };
    }
    public void Restore(ReadingPosition position)
    {
        if (jumpIndex >= 0) return;
        SetY(Top(Mathf.Clamp(position.Section, 0, Sections.Length - 1)) + position.Offset);
        SyncSelection();
    }

    public void Rebuild()
    {
        if (!initialized) { Initialize(); return; }
        if (!gameObject.activeInHierarchy) { layoutPending = true; return; }
        changingLayout = true;
        Canvas.ForceUpdateCanvases();
        viewportSize = scroll.viewport.rect.size;
        foreach (var section in Sections)
        {
            var grid = section.Grid;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = Columns;
            float width = Mathf.Max(1, viewportSize.x - grid.padding.horizontal - grid.spacing.x * (Columns - 1)) / Columns;
            grid.cellSize = new Vector2(width, width);
        }
        var layout = scroll.content.GetComponent<VerticalLayoutGroup>();
        layout.padding.bottom = 16;
        LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
        // Let the final section align with the top even if it is shorter than
        // the viewport (for example an empty recent section or a locked pack).
        if (Sections.Length > 0)
            layout.padding.bottom = ChatKeyboardScrollMath.BottomPadding(viewportSize.y, Sections[Sections.Length - 1].Rect.rect.height);
        LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
        if (sectionTops == null || sectionTops.Length != Sections.Length) sectionTops = new float[Sections.Length];
        for (int i = 0; i < Sections.Length; i++)
        {
            var rect = Sections[i].Rect;
            sectionTops[i] = -scroll.content.InverseTransformPoint(rect.TransformPoint(new Vector3(0, rect.rect.yMax, 0))).y;
        }
        changingLayout = false;
        layoutPending = false; hasBuilt = true;
        if (jumpIndex < 0) SyncSelection();
    }

    public void JumpTo(int index)
    {
        Initialize(); Rebuild();
        scroll.StopMovement();
        jumpIndex = Mathf.Clamp(index, 0, Sections.Length - 1);
        jumpStart = scroll.content.anchoredPosition.y;
        jumpTime = 0;
        Select(jumpIndex);
    }

    private void Update()
    {
        if (!initialized) return;
        if (layoutPending || (scroll.viewport.rect.size - viewportSize).sqrMagnitude > .25f)
        {
            bool preserve = hasBuilt;
            var position = Capture(); Rebuild();
            if (preserve) Restore(position); else SetY(0);
        }
        if (jumpIndex < 0) return;
        if (Input.mouseScrollDelta.y != 0) { jumpIndex = -1; SyncSelection(); return; }
        jumpTime += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(jumpTime / Mathf.Max(.01f, JumpDuration));
        SetY(Mathf.Lerp(jumpStart, Top(jumpIndex), 1 - Mathf.Pow(1 - t, 3)));
        if (t >= 1) { jumpIndex = -1; SyncSelection(); }
    }
    public void OnBeginDrag(PointerEventData _) { jumpIndex = -1; SyncSelection(); }
    private void Scrolled(Vector2 _) { if (!changingLayout && jumpIndex < 0) SyncSelection(); }
    private void SetY(float value)
    {
        scroll.content.anchoredPosition = new Vector2(scroll.content.anchoredPosition.x,
            ChatKeyboardScrollMath.ClampOffset(value, scroll.content.rect.height, scroll.viewport.rect.height));
    }
    private float Top(int index)
    {
        return sectionTops != null && index < sectionTops.Length ? sectionTops[index] : 0;
    }
    private int CurrentSection()
    {
        return sectionTops == null ? 0 : ChatKeyboardScrollMath.SectionAt(scroll.content.anchoredPosition.y + 2, sectionTops);
    }
    private void SyncSelection() { if (Sections.Length > 0) Select(CurrentSection()); }
    private void Select(int index)
    {
        if (selected == index) return;
        selected = index; SelectionChanged?.Invoke(index);
    }
    private void OnEnable() { layoutPending = true; }
    private void OnDisable() { jumpIndex = -1; }
    private void OnDestroy() { if (scroll != null) scroll.onValueChanged.RemoveListener(Scrolled); }
}
