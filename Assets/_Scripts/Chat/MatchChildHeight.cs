using UnityEngine;

[ExecuteAlways]
public class MatchChildHeight : MonoBehaviour
{
    [SerializeField] private RectTransform child;
    [SerializeField] private float extraHeight = 1f;

    private RectTransform rectTransform;
    private float lastChildHeight;

    void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        if (child == null && transform.childCount > 0)
            child = transform.GetChild(0) as RectTransform;
    }

    void Update()
    {
        if (child == null || rectTransform == null) return;

        float childHeight = child.rect.height;

        if (Mathf.Abs(childHeight - lastChildHeight) > 0.01f)
        {
            lastChildHeight = childHeight;
            rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, childHeight + extraHeight);
        }
    }
}