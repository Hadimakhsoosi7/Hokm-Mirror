using TMPro;
using UnityEngine;

namespace AvrinGames.Palace
{
    public class PalaceToast : MonoBehaviour
    {
        [SerializeField] TMP_Text label;
        [SerializeField] CanvasGroup group;
        [SerializeField] float holdSeconds = 1.8f;

        RectTransform rt;
        Vector2 home;

        void Awake()
        {
            rt = (RectTransform)transform;
            home = rt.anchoredPosition;
            group.alpha = 0f;
            group.blocksRaycasts = false;
        }

        public void Show(string message)
        {
            label.text = message;
            LeanTween.cancel(gameObject);
            Vector2 start = home + new Vector2(0, -36);
            float a0 = group.alpha;
            LeanTween.value(gameObject, t =>
                {
                    rt.anchoredPosition = Vector2.LerpUnclamped(start, home, t);
                    group.alpha = Mathf.Lerp(a0, 1f, t);
                }, 0f, 1f, 0.24f)
                .setEase(LeanTweenType.easeOutBack)
                .setOnComplete(() =>
                    LeanTween.value(gameObject, a => group.alpha = a, 1f, 0f, 0.25f).setDelay(holdSeconds));
        }

        void OnDestroy() => LeanTween.cancel(gameObject);
    }
}
