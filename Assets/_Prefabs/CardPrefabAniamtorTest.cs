using UnityEngine;
using System.Collections;

[RequireComponent(typeof(RectTransform))]
public class CardFlySimple : MonoBehaviour
{
    public RectTransform target;
    public float duration = 1.5f;

    RectTransform rt;
    RectTransform canvasRect;

    void Start()
    {
        rt = GetComponent<RectTransform>();
        canvasRect = GetComponentInParent<Canvas>().GetComponent<RectTransform>();

        StartCoroutine(Fly());
    }

    IEnumerator Fly()
    {
        Vector2 startPos = rt.anchoredPosition;

        Vector2 endPos;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRect,
            RectTransformUtility.WorldToScreenPoint(null, target.position),
            null,
            out endPos
        );

        float t = 0f;

        while (t < duration)
        {
            t += Time.deltaTime;
            float p = t / duration;

            rt.anchoredPosition = Vector2.Lerp(startPos, endPos, p);

            yield return null;
        }

        rt.anchoredPosition = endPos;
    }
}
