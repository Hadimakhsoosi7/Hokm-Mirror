using System;
using UnityEngine;
using UMI;

namespace Hokm.Clans
{
    public sealed class ClanKeyboardLayout : IDisposable
    {
        private readonly RectTransform composer, scroll, navigation;
        private readonly Canvas canvas;
        private readonly float restBottom;
        private int keyboardPixels;

        public ClanKeyboardLayout(ClanMenuView view, RectTransform navigation)
        {
            composer = view.SendButton.transform.parent as RectTransform;
            scroll = view.MessageScroll.transform as RectTransform;
            this.navigation = navigation;
            canvas = composer.GetComponentInParent<Canvas>();
            restBottom = ChatComposerLayout.Bounds((RectTransform)canvas.transform, composer).min.y;
            if (view.MobileMessageInput != null) view.MobileMessageInput.TouchFocusScope = composer;
            MobileInput.OnKeyboardAction += Changed;
        }
        private void Changed(bool visible, int pixels) => keyboardPixels = visible ? Mathf.Max(0, pixels) : 0;
        public void Update(bool foreground)
        {
            if (composer == null || canvas == null) return;
            ChatComposerLayout.Place(composer, scroll, navigation, canvas,
                foreground ? ChatComposerLayout.KeyboardHeight(canvas, keyboardPixels) : 0, restBottom);
        }
        public void Dispose() => MobileInput.OnKeyboardAction -= Changed;
    }
}
