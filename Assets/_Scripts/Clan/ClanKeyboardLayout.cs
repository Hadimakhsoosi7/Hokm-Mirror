using System;
using UnityEngine;
using UMI;

namespace Hokm.Clans
{
    public sealed class ClanKeyboardLayout : IDisposable
    {
        private readonly RectTransform composer, scroll, navigation, typing;
        private readonly Canvas canvas;
        private readonly float restBottom;
        private int keyboardPixels;
        private bool wasForeground;

        public ClanKeyboardLayout(ClanMenuView view, RectTransform navigation)
            : this(view.SendButton.transform.parent as RectTransform, view.MessageScroll.transform as RectTransform,
                view.TypingLabel != null ? view.TypingLabel.rectTransform : null, navigation)
        {
            if (view.MobileMessageInput != null) view.MobileMessageInput.TouchFocusScope = composer;
        }

        public ClanKeyboardLayout(RectTransform composer, RectTransform scroll, RectTransform typing, RectTransform navigation)
        {
            this.composer = composer;
            this.scroll = scroll;
            this.typing = typing;
            this.navigation = navigation;
            canvas = (navigation != null ? navigation : composer).GetComponentInParent<Canvas>().rootCanvas;
            restBottom = ChatComposerLayout.Bounds((RectTransform)canvas.transform, composer).min.y;
            MobileInput.OnKeyboardAction += Changed;
        }
        private void Changed(bool visible, int pixels) => keyboardPixels = visible ? Mathf.Max(0, pixels) : 0;
        public void Update(bool foreground)
        {
            // Restore the resting position once on exit, then leave hidden chat panels alone.
            if (!foreground && !wasForeground) return;
            wasForeground = foreground;
            if (composer == null || canvas == null) return;
            ChatComposerLayout.Place(composer, scroll, navigation, canvas,
                foreground ? ChatComposerLayout.KeyboardHeight(canvas, keyboardPixels) : 0, restBottom);
            if (scroll == null) return;
            var canvasRect = (RectTransform)canvas.transform;
            float band = canvasRect.rect.width / 1080f * 56f;
            float top = ChatComposerLayout.Bounds(canvasRect, composer).max.y;
            if (typing != null)
            {
                var parent = (RectTransform)typing.parent;
                typing.anchorMin = new Vector2(0, 0);
                typing.anchorMax = new Vector2(1, 0);
                typing.pivot = new Vector2(.5f, .5f);
                var messageBounds = ChatComposerLayout.Bounds(canvasRect, scroll);
                float width = parent.InverseTransformVector(canvasRect.TransformVector(
                    new Vector3(messageBounds.size.x, 0, 0))).x;
                typing.sizeDelta = new Vector2(width - parent.rect.width, parent.InverseTransformVector(
                    canvasRect.TransformVector(new Vector3(0, band, 0))).y);
                typing.position = canvasRect.TransformPoint(new Vector3(
                    messageBounds.center.x, top + band * .5f, 0));
            }
            float delta = top + band - ChatComposerLayout.Bounds(canvasRect, scroll).min.y;
            if (Mathf.Abs(delta) > .1f)
                scroll.offsetMin += new Vector2(0, scroll.parent.InverseTransformVector(
                    canvasRect.TransformVector(new Vector3(0, delta, 0))).y);
        }
        public void Dispose() => MobileInput.OnKeyboardAction -= Changed;
    }
}
