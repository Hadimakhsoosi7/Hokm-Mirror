using UnityEngine;

/// <summary>Avoids the selected image when placing an authored-size panel and clips its badge connector.</summary>
internal static class ItemInfoPlacement
{
    public static float SafeMargin(Rect bounds, float requested) =>
        Mathf.Clamp(requested, 0f, Mathf.Max(0f, Mathf.Min(bounds.width, bounds.height) * .5f - .5f));

    public static float FitScale(Rect bounds, Vector2 size, float margin)
    {
        float widthScale = size.x > 0f ? Mathf.Max(0f, bounds.width - margin * 2f) / size.x : 1f;
        float heightScale = size.y > 0f ? Mathf.Max(0f, bounds.height - margin * 2f) / size.y : 1f;
        return Mathf.Clamp01(Mathf.Min(widthScale, heightScale));
    }

    public static Vector2 CenterBeside(Rect bounds, Rect badge, Rect selectedImage, Vector2 size, float margin, float gap,
        float preferredConnectorLength = 0f, float connectorPadding = 0f)
    {
        Vector2 half = size * .5f;
        Rect badgeArea = Expand(badge, gap);
        Rect imageArea = Expand(selectedImage, margin);
        Rect preferredBadgeArea = Expand(badge, Mathf.Max(gap, preferredConnectorLength + connectorPadding * 2f));
        Vector2 best = bounds.center;
        float bestBadgeOverlap = float.PositiveInfinity;
        float bestImageOverlap = float.PositiveInfinity;
        float bestShortfall = float.PositiveInfinity;
        float bestDistance = float.PositiveInfinity;
        // Obstacle edges and canvas edges cover the available spaces, including corners.
        int candidateCount = preferredConnectorLength > 0f ? 9 : 7;
        for (int x = 0; x < candidateCount; x++)
        for (int y = 0; y < candidateCount; y++)
        {
            Vector2 center = new Vector2(
                Candidate(x, badge.center.x, badgeArea.xMin, badgeArea.xMax,
                    imageArea.xMin, imageArea.xMax, preferredBadgeArea.xMin, preferredBadgeArea.xMax,
                    bounds.xMin + margin, bounds.xMax - margin, half.x),
                Candidate(y, badge.center.y, badgeArea.yMin, badgeArea.yMax,
                    imageArea.yMin, imageArea.yMax, preferredBadgeArea.yMin, preferredBadgeArea.yMax,
                    bounds.yMin + margin, bounds.yMax - margin, half.y));
            Rect panel = new Rect(center - half, size);
            float badgeOverlap = OverlapArea(panel, badgeArea);
            float imageOverlap = OverlapArea(panel, imageArea);
            float distance = (center - badge.center).sqrMagnitude;
            float shortfall = 0f;
            if (preferredConnectorLength > 0f)
                shortfall = TryGetConnector(badge, panel, connectorPadding, out Vector2 start, out Vector2 end)
                    ? Mathf.Max(0f, preferredConnectorLength - (end - start).magnitude) : preferredConnectorLength;
            bool sameBadgeOverlap = Mathf.Abs(badgeOverlap - bestBadgeOverlap) <= .01f;
            bool sameImageOverlap = Mathf.Abs(imageOverlap - bestImageOverlap) <= .01f;
            bool sameShortfall = Mathf.Abs(shortfall - bestShortfall) <= .01f;
            if (badgeOverlap < bestBadgeOverlap - .01f ||
                (sameBadgeOverlap && (imageOverlap < bestImageOverlap - .01f ||
                    (sameImageOverlap && (shortfall < bestShortfall - .01f ||
                        (sameShortfall && distance < bestDistance))))))
            {
                best = center;
                bestBadgeOverlap = badgeOverlap;
                bestImageOverlap = imageOverlap;
                bestShortfall = shortfall;
                bestDistance = distance;
            }
        }
        // If space is insufficient, keep the authored size and minimize image overlap.
        return best;
    }

    private static float Candidate(int index, float badgeCenter, float badgeMin, float badgeMax,
        float imageMin, float imageMax, float preferredMin, float preferredMax, float min, float max, float halfSize)
    {
        float value;
        switch (index)
        {
            case 1: value = badgeMin - halfSize; break;
            case 2: value = badgeMax + halfSize; break;
            case 3: value = imageMin - halfSize; break;
            case 4: value = imageMax + halfSize; break;
            case 5: value = min + halfSize; break;
            case 6: value = max - halfSize; break;
            case 7: value = preferredMin - halfSize; break;
            case 8: value = preferredMax + halfSize; break;
            default: value = badgeCenter; break;
        }
        return ClampCenter(value, min, max, halfSize);
    }

    private static Rect Expand(Rect rect, float padding) =>
        Rect.MinMaxRect(rect.xMin - padding, rect.yMin - padding, rect.xMax + padding, rect.yMax + padding);

    private static float OverlapArea(Rect a, Rect b) =>
        Mathf.Max(0f, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin)) *
        Mathf.Max(0f, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));

    private static float ClampCenter(float value, float min, float max, float halfSize) =>
        max - min >= halfSize * 2f ? Mathf.Clamp(value, min + halfSize, max - halfSize) : (min + max) * .5f;

    public static bool TryGetConnector(Rect badge, Rect panel, float padding, out Vector2 start, out Vector2 end)
    {
        start = end = Vector2.zero;
        padding = Mathf.Max(0f, padding);
        Rect panelArea = Expand(panel, padding);
        // Prefer a perpendicular connection to the nearest edge over a center-to-center diagonal.
        Vector2 target = new Vector2(Mathf.Clamp(badge.center.x, panelArea.xMin, panelArea.xMax),
            Mathf.Clamp(badge.center.y, panelArea.yMin, panelArea.yMax));
        Vector2 delta = target - badge.center;
        float distance = delta.magnitude;
        if (distance < .01f || badge.width <= 0f || badge.height <= 0f || panel.width <= 0f || panel.height <= 0f)
            return false;

        Vector2 direction = delta / distance;
        Vector2 clearance = Vector2.one * padding;
        float fromBadge = ExitDistance(badge.size * .5f + clearance, direction);
        if (distance <= fromBadge) return false;
        start = badge.center + direction * fromBadge;
        end = target;
        return true;
    }

    private static float ExitDistance(Vector2 halfSize, Vector2 direction)
    {
        float x = Mathf.Abs(direction.x) > .00001f ? halfSize.x / Mathf.Abs(direction.x) : float.PositiveInfinity;
        float y = Mathf.Abs(direction.y) > .00001f ? halfSize.y / Mathf.Abs(direction.y) : float.PositiveInfinity;
        return Mathf.Min(x, y);
    }
}
