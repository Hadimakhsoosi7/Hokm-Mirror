using UnityEngine;
using UnityEngine.UI;

/// <summary>Three rounded bars that move with a player's voice; dots when silent, crossed out when muted.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class VoiceBars : MaskableGraphic
{
    private const int BarCount = 3;
    private const int CapSegments = 6;

    [SerializeField] private Color mutedColor = new Color(0.62f, 0.62f, 0.62f, 1f);
    [SerializeField] private Color slashColor = new Color(0.93f, 0.22f, 0.18f, 1f);
    [SerializeField, Range(0.05f, 0.3f)] private float barWidth = 0.18f;
    [SerializeField, Range(0f, 0.3f)] private float gap = 0.12f;
    [SerializeField] private float speed = 11f;

    private readonly float[] heights = new float[BarCount];
    private float level;
    private bool muted;

    /// <param name="voiceLevel">0 is silent, 1 is loud.</param>
    public void SetState(bool isMuted, float voiceLevel)
    {
        level = isMuted ? 0f : Mathf.Clamp01(voiceLevel);
        if (muted == isMuted) return;
        muted = isMuted;
        SetVerticesDirty();
    }

    protected override void OnDisable()
    {
        level = 0f;
        System.Array.Clear(heights, 0, BarCount);
        base.OnDisable();
    }

    private void Update()
    {
        if (!Application.isPlaying) return;

        bool changed = false;
        float blend = 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime);
        for (int i = 0; i < BarCount; i++)
        {
            float target = 0f;
            if (level > 0f)
            {
                // Different rates keep the bars from moving together; the middle one is the tallest.
                float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * speed * (1f + 0.23f * i) + i * 2.1f);
                target = level * (i == 1 ? 1f : 0.75f) * Mathf.Lerp(0.3f, 1f, wave);
            }

            float next = Mathf.Lerp(heights[i], target, blend);
            if (target == 0f && next < 0.005f) next = 0f;
            if (Mathf.Approximately(next, heights[i])) continue;
            heights[i] = next;
            changed = true;
        }

        if (changed) SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = GetPixelAdjustedRect();
        float size = Mathf.Min(rect.width, rect.height);
        float radius = size * barWidth * 0.5f;
        float step = size * (barWidth + gap);
        Color barColor = muted ? mutedColor * color : color;

        for (int i = 0; i < BarCount; i++)
        {
            Vector2 center = rect.center + Vector2.right * ((i - (BarCount - 1) * 0.5f) * step);
            Vector2 half = Vector2.up * (heights[i] * (size * 0.5f - radius));
            AddCapsule(vh, center - half, center + half, radius, barColor);
        }

        if (!muted) return;
        Vector2 diagonal = new Vector2(1f, 1f) * (size * 0.36f);
        AddCapsule(vh, rect.center - diagonal, rect.center + diagonal, size * 0.05f, slashColor * color);
    }

    private static void AddCapsule(VertexHelper vh, Vector2 from, Vector2 to, float radius, Color tint)
    {
        Vector2 direction = to - from;
        float angle = direction.sqrMagnitude > 0.0001f ? Mathf.Atan2(direction.y, direction.x) : Mathf.PI * 0.5f;
        int first = vh.currentVertCount;
        const int points = (CapSegments + 1) * 2;

        vh.AddVert((from + to) * 0.5f, tint, Vector4.zero);
        for (int i = 0; i < points; i++)
        {
            bool endCap = i <= CapSegments;
            int step = endCap ? i : i - CapSegments - 1;
            float theta = angle + (endCap ? -0.5f : 0.5f) * Mathf.PI + Mathf.PI * step / CapSegments;
            Vector2 point = (endCap ? to : from) + new Vector2(Mathf.Cos(theta), Mathf.Sin(theta)) * radius;
            vh.AddVert(point, tint, Vector4.zero);
        }

        for (int i = 0; i < points; i++)
            vh.AddTriangle(first, first + 1 + (i + 1) % points, first + 1 + i);
    }
}
