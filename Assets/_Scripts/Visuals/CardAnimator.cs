using UnityEngine;
using UnityEngine.Splines;

namespace CardGame.Visuals
{
    public class CardAnimator : MonoBehaviour
    {
        public static CardAnimator Instance { get; private set; }

        [Header("Deal Animation Settings")]
        public float dealDuration = 0.4f;
        public float arcHeight = 2f;
        public float spinAmount = 360f;

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else Destroy(gameObject);
        }

        // ================ توابع جدید برای انیمیشن پخش کارت ================

        public void DealCard(Transform cardTransform, Vector3 startPos, Vector3 targetPos, System.Action onComplete = null)
        {
            LeanTween.cancel(cardTransform.gameObject);

            // تنظیم موقعیت اولیه
            cardTransform.position = startPos;
            cardTransform.localScale = Vector3.zero;

            // نقطه میانی برای قوس (اختیاری)
            Vector3 midPoint = (startPos + targetPos) / 2;
            midPoint.y += arcHeight;

            // 1. بزرگ شدن با فنر
            LeanTween.scale(cardTransform.gameObject, Vector3.one, dealDuration * 0.5f)
                .setEase(LeanTweenType.easeOutBack)
                .setDelay(0.05f);

            // 2. حرکت با قوس
            LeanTween.move(cardTransform.gameObject, targetPos, dealDuration)
                .setEase(LeanTweenType.easeOutCubic);

            // 3. چرخش 360 درجه
            LeanTween.rotate(cardTransform.gameObject, new Vector3(0, spinAmount, 0), dealDuration)
                .setEase(LeanTweenType.easeOutQuad);

            // 4. کال‌بک اتمام
            if (onComplete != null)
            {
                LeanTween.delayedCall(dealDuration, onComplete);
            }
        }

        public void FlipCard(Transform cardTransform, bool faceUp, float delay = 0f)
        {
            float targetY = faceUp ? 0 : 180;

            LeanTween.rotateY(cardTransform.gameObject, targetY, 0.2f)
                .setEase(LeanTweenType.easeOutBack)
                .setDelay(delay);
        }

        public void GlowCard(Transform cardTransform)
        {
            LeanTween.scale(cardTransform.gameObject, Vector3.one * 1.1f, 0.1f)
                .setEase(LeanTweenType.easeOutQuad)
                .setLoopPingPong(2);
        }

        // ================ توابع قبلی (دست نخورده) ================

        public void MoveToSplinePoint(Transform cardTransform, SplineContainer spline, float t, float duration = 0.5f)
        {
            Vector3 worldPos = spline.EvaluatePosition(t);
            Vector3 forward = spline.EvaluateTangent(t);
            Vector3 up = spline.EvaluateUpVector(t);
            Quaternion rotation = Quaternion.LookRotation(up, -forward) * Quaternion.Euler(180, 0, 90);

            LeanTween.cancel(cardTransform.gameObject);
            LeanTween.move(cardTransform.gameObject, worldPos, duration).setEase(LeanTweenType.easeOutCubic);
            LeanTween.rotate(cardTransform.gameObject, rotation.eulerAngles, duration).setEase(LeanTweenType.easeOutCubic);
            LeanTween.scale(cardTransform.gameObject, Vector3.one, duration).setEase(LeanTweenType.easeOutCubic);
        }

        public void MoveToPoint(Transform cardTransform, Vector3 targetPosition, Quaternion targetRotation, float duration = 0.5f)
        {
            LeanTween.cancel(cardTransform.gameObject);
            LeanTween.move(cardTransform.gameObject, targetPosition, duration).setEase(LeanTweenType.easeOutCubic);
            LeanTween.rotate(cardTransform.gameObject, targetRotation.eulerAngles, duration).setEase(LeanTweenType.easeOutCubic);
        }

        public void MoveToPoint(Transform cardTransform, Vector3 targetPosition, float duration = 0.5f)
        {
            LeanTween.cancel(cardTransform.gameObject);
            LeanTween.move(cardTransform.gameObject, targetPosition, duration).setEase(LeanTweenType.easeOutQuart);
            LeanTween.rotate(cardTransform.gameObject, Vector3.zero, duration).setEase(LeanTweenType.easeOutQuart);
        }

        public void MoveToSlot(Transform cardTransform, Transform targetSlot, float duration = 0.5f)
        {
            if (targetSlot == null) return;

            LeanTween.cancel(cardTransform.gameObject);
            LeanTween.move(cardTransform.gameObject, targetSlot.position, duration).setEase(LeanTweenType.easeOutQuart);
            LeanTween.rotate(cardTransform.gameObject, targetSlot.rotation.eulerAngles, duration).setEase(LeanTweenType.easeOutQuart);
        }

        public void ScaleCard(Transform cardTransform, Vector3 targetScale, float duration = 0.2f)
        {
            LeanTween.cancel(cardTransform.gameObject, true);
            LeanTween.scale(cardTransform.gameObject, targetScale, duration).setEase(LeanTweenType.easeOutBack);
        }
    }
}