using System;
using UnityEngine;
using UnityEngine.UI;

namespace AvrinGames.Palace
{
    /// <summary>
    /// One placed item. Hierarchy (each level has its own tween channel, so they never fight):
    /// Root (position) > Juice (lift, squash) > Shaker (error shake) > Flip (mirror, turn) > Shadow, Highlight, Visual.
    /// Animator clips run on Visual, so they can't conflict with these tweens.
    /// </summary>
    public class PalaceItemView : MonoBehaviour
    {
        static readonly Color ShadowRest = new Color(0.2f, 0.09f, 0.03f, 0.3f);
        static readonly Color ShadowLift = new Color(0f, 0f, 0f, 0.3f);
        static readonly Vector2 ShadowRestOffset = new Vector2(0, -3);
        static readonly Vector2 ShadowLiftOffset = new Vector2(0, -22);

        public string Uid { get; private set; }
        public PalaceItemDefinition Definition { get; private set; }
        public RectTransform Root { get; private set; }
        public Image Visual => visual;

        RectTransform juice, shaker, flipNode, shadowRect;
        Image visual, shadow, highlight;
        Image cover;
        Transform coverParent;
        int coverIndex;
        PalaceConfig config;
        bool flipped;
        int rotation;
        Vector2 shadowOffset = ShadowRestOffset;
        float juiceScale = 1f, juiceY;
        float highlightPulse;
        bool selected;

        public Vector2 AnchoredPosition
        {
            get => Root.anchoredPosition;
            set => Root.anchoredPosition = value;
        }

        public static PalaceItemView Create(RectTransform parent, PalaceItemDefinition def, string uid, PalaceConfig config)
        {
            var root = NewRect($"Item_{uid}", parent, new Vector2(0.5f, 0f));
            root.anchorMin = root.anchorMax = new Vector2(0, 1);
            root.sizeDelta = def.spriteSize;

            var view = root.gameObject.AddComponent<PalaceItemView>();
            view.Root = root;
            view.Uid = uid;
            view.Definition = def;
            view.config = config;

            view.juice = Stretch(NewRect("Juice", root, new Vector2(0.5f, 0f)));
            view.shaker = Stretch(NewRect("Shaker", view.juice, new Vector2(0.5f, 0f)));
            view.flipNode = Stretch(NewRect("Flip", view.shaker, new Vector2(0.5f, 0.5f)));

            view.shadowRect = Stretch(NewRect("Shadow", view.flipNode, new Vector2(0.5f, 0.5f)));
            view.shadow = NewImage(view.shadowRect, def.sprite, ShadowRest);
            view.shadowRect.anchoredPosition = ShadowRestOffset;

            var hl = Stretch(NewRect("Highlight", view.flipNode, new Vector2(0.5f, 0.5f)));
            hl.localScale = new Vector3(1.06f, 1.05f, 1f);
            view.highlight = NewImage(hl, def.sprite, new Color(1f, 0.82f, 0.35f, 0.7f));
            view.highlight.enabled = false;

            var vis = Stretch(NewRect("Visual", view.flipNode, new Vector2(0.5f, 0.5f)));
            view.visual = NewImage(vis, def.sprite, Color.white);

            if (def.animationType == PalaceAnimationType.Flipbook && def.flipbookFrames != null && def.flipbookFrames.Length > 0)
            {
                vis.gameObject.AddComponent<PalaceFlipbook>().Play(def.flipbookFrames, def.flipbookFps);
            }
            else if (def.animationType == PalaceAnimationType.Animator && def.animatorController != null)
            {
                var animator = vis.gameObject.AddComponent<Animator>();
                animator.runtimeAnimatorController = def.animatorController;
            }
            return view;
        }

        static RectTransform NewRect(string name, Transform parent, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.pivot = pivot;
            return rt;
        }

        static RectTransform Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        static Image NewImage(RectTransform rt, Sprite sprite, Color color)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        void LateUpdate()
        {
            if (visual.sprite != shadow.sprite)
                shadow.sprite = highlight.sprite = visual.sprite;

            if (selected)
            {
                highlightPulse += Time.unscaledDeltaTime * 4f;
                var c = highlight.color;
                c.a = 0.45f + 0.3f * Mathf.Sin(highlightPulse);
                highlight.color = c;
            }
        }

        void OnDestroy()
        {
            LeanTween.cancel(gameObject);
            if (juice != null) LeanTween.cancel(juice.gameObject);
            if (shaker != null) LeanTween.cancel(shaker.gameObject);
            if (flipNode != null) LeanTween.cancel(flipNode.gameObject);
        }

        // ---- State ----

        // Move the existing lock artwork and its level label with the item, outside the mirror transform.
        internal void ShowCover(Image next)
        {
            if (cover == next) return;
            if (cover && coverParent)
            {
                cover.transform.SetParent(coverParent, false);
                cover.transform.SetSiblingIndex(coverIndex);
            }
            cover = next;
            flipNode.gameObject.SetActive(!cover);
            if (!cover) return;
            coverParent = cover.transform.parent;
            coverIndex = cover.transform.GetSiblingIndex();
            cover.transform.SetParent(shaker, false);
        }

        public void SetSelected(bool on)
        {
            selected = on;
            highlight.enabled = on;
            highlightPulse = 0f;
        }

        public void ApplyFlipInstant(bool flip)
        {
            flipped = flip;
            LeanTween.cancel(flipNode.gameObject);
            flipNode.localScale = new Vector3(flip ? -1 : 1, 1, 1);
        }

        /// <summary>Shows the item's mirror or rotation. The owner supplies the sprite of each side for Views items.</summary>
        internal void SetPose(PalacePlacedItem item, bool animate)
        {
            bool turned = rotation != item.rot;
            rotation = item.rot;
            switch (Definition.rotation)
            {
                case PalaceRotation.Spin:
                    if (!animate) SetAngle(-90f * rotation, true);
                    else if (turned) AnimateAngle(-90f * rotation);
                    break;
                case PalaceRotation.Views:
                    ApplyFlipInstant(rotation == 3);
                    if (animate && turned) Pulse();
                    break;
                default:
                    if (animate) AnimateFlip(item.flip); else ApplyFlipInstant(item.flip);
                    break;
            }
        }

        void AnimateAngle(float to)
        {
            LeanTween.cancel(flipNode.gameObject);
            float from = flipNode.localEulerAngles.z;
            LeanTween.value(flipNode.gameObject, v => SetAngle(v), from, from + Mathf.DeltaAngle(from, to), 0.28f)
                .setEase(LeanTweenType.easeOutBack);
        }

        void SetAngle(float angle, bool stop = false)
        {
            if (stop) LeanTween.cancel(flipNode.gameObject);
            flipNode.localRotation = Quaternion.Euler(0f, 0f, angle);
            SetShadowOffset(shadowOffset);
        }

        // The shadow turns with the sprite, but it must always fall toward the bottom of the screen.
        void SetShadowOffset(Vector2 offset)
        {
            shadowOffset = offset;
            shadowRect.anchoredPosition = Quaternion.Inverse(flipNode.localRotation) * offset;
        }

        public void AnimateFlip(bool flip)
        {
            if (flipped == flip) return;
            flipped = flip;
            LeanTween.cancel(flipNode.gameObject);
            float from = flipNode.localScale.x, to = flip ? -1f : 1f;
            LeanTween.value(flipNode.gameObject, v => flipNode.localScale = new Vector3(v, 1, 1), from, to, 0.28f)
                .setEase(LeanTweenType.easeOutBack);
        }

        // ---- Motion ----

        public void MoveTo(Vector2 target, float seconds, LeanTweenType ease, Action done = null)
        {
            LeanTween.cancel(gameObject);
            Vector2 from = Root.anchoredPosition;
            if (seconds <= 0f || (from - target).sqrMagnitude < 0.01f)
            {
                Root.anchoredPosition = target;
                done?.Invoke();
                return;
            }
            var tw = LeanTween.value(gameObject, t => Root.anchoredPosition = Vector2.LerpUnclamped(from, target, t), 0f, 1f, seconds)
                .setEase(ease);
            if (done != null) tw.setOnComplete(done);
        }

        public void StopMoving() => LeanTween.cancel(gameObject);

        void TweenJuice(float scale, float y, float seconds, LeanTweenType ease, Action done = null)
        {
            LeanTween.cancel(juice.gameObject);
            float s0 = juiceScale, y0 = juiceY;
            var tw = LeanTween.value(juice.gameObject, t =>
                {
                    juiceScale = Mathf.LerpUnclamped(s0, scale, t);
                    juiceY = Mathf.LerpUnclamped(y0, y, t);
                    juice.localScale = new Vector3(juiceScale, juiceScale, 1f);
                    juice.anchoredPosition = new Vector2(0, juiceY);
                }, 0f, 1f, seconds).setEase(ease);
            if (done != null) tw.setOnComplete(done);
        }

        /// <summary>Slight squeeze while the finger holds, hinting that a lift is coming.</summary>
        public void PressAnticipate() => TweenJuice(0.965f, 0f, Mathf.Max(0.08f, config.holdSeconds), LeanTweenType.easeOutQuad);

        public void PressRelease() => TweenJuice(1f, 0f, 0.18f, LeanTweenType.easeOutBack);

        public void Lift()
        {
            TweenJuice(config.liftScale, config.liftHeight, 0.2f, LeanTweenType.easeOutBack);
            TweenShadow(ShadowLiftOffset, ShadowLift);
        }

        /// <summary>Drops down with a soft squash and settle.</summary>
        public void Land(Action done = null)
        {
            TweenShadow(ShadowRestOffset, ShadowRest);
            TweenJuice(0.93f, 0f, 0.1f, LeanTweenType.easeInQuad, () =>
                TweenJuice(1f, 0f, 0.26f, LeanTweenType.easeOutElastic, done));
        }

        /// <summary>Lands softly with no squash, for a lift that went nowhere or a rejected drop.</summary>
        public void Settle()
        {
            TweenShadow(ShadowRestOffset, ShadowRest);
            TweenJuice(1f, 0f, 0.2f, LeanTweenType.easeOutBack);
        }

        public void Pulse()
        {
            LeanTween.cancel(juice.gameObject);
            juiceScale = 1f; juiceY = 0f;
            juice.anchoredPosition = Vector2.zero;
            juice.localScale = Vector3.one;
            TweenJuice(1.08f, 0f, 0.1f, LeanTweenType.easeOutQuad, () => TweenJuice(1f, 0f, 0.22f, LeanTweenType.easeOutBack));
        }

        public void Shake()
        {
            var go = shaker.gameObject;
            LeanTween.cancel(go);
            float amount = config.shakeAmount;
            LeanTween.value(go, t =>
                {
                    float decay = 1f - t;
                    shaker.anchoredPosition = new Vector2(Mathf.Sin(t * Mathf.PI * 6f) * amount * decay, 0);
                    shaker.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * Mathf.PI * 4f) * 1.6f * decay);
                }, 0f, 1f, config.shakeSeconds).setOnComplete(() =>
                {
                    shaker.anchoredPosition = Vector2.zero;
                    shaker.localRotation = Quaternion.identity;
                });
        }

        void TweenShadow(Vector2 toOffset, Color toColor)
        {
            var go = shadowRect.gameObject;
            LeanTween.cancel(go);
            Vector2 p0 = shadowOffset;
            Color c0 = shadow.color;
            LeanTween.value(go, t =>
                {
                    SetShadowOffset(Vector2.Lerp(p0, toOffset, t));
                    shadow.color = Color.Lerp(c0, toColor, t);
                }, 0f, 1f, 0.2f).setEase(LeanTweenType.easeOutQuad);
        }

        // ---- Alpha picking ----

        /// <summary>Tests a point in room pixels against the current sprite's alpha, honoring mirror and rotation.</summary>
        public bool HitTest(Rect spriteRect, Vector2 roomPoint, float threshold)
        {
            if (Definition.rotation == PalaceRotation.Spin && !cover)
            {
                // Undo the clockwise quarter turns. Room coordinates grow downward.
                Vector2 p = roomPoint - spriteRect.center;
                for (int i = 0; i < rotation; i++) p = new Vector2(p.y, -p.x);
                roomPoint = spriteRect.center + p;
            }
            if (!spriteRect.Contains(roomPoint)) return false;
            float u = (roomPoint.x - spriteRect.x) / spriteRect.width;
            float v = 1f - (roomPoint.y - spriteRect.y) / spriteRect.height;
            if (cover)
            {
                var rect = cover.rectTransform;
                return u >= rect.anchorMin.x && u <= rect.anchorMax.x &&
                       v >= rect.anchorMin.y && v <= rect.anchorMax.y;
            }
            if (flipped) u = 1f - u;
            return PalaceAlpha.Sample(visual.sprite, u, v) >= threshold;
        }
    }
}
