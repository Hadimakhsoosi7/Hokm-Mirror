using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace RTLLocalizationStudio
{
    /// <summary>
    /// Connects TMP texts without a LocalizedLabel at runtime, but only while a language other than the
    /// source is selected and only when their text is registered. Scenes and prefabs stay untouched.
    /// Enabled by LocalizationProfile.translateUnboundText; LocalizationIgnore excludes user content.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class UnboundTextTranslator : MonoBehaviour
    {
        /// <summary>Set by the RTL bridge: reads the unshaped source and attaches its renderer.</summary>
        public static Func<TMP_Text, string> ReadSource;
        public static Action<TMP_Text> AttachRenderer;
        private readonly HashSet<TMP_Text> pending = new HashSet<TMP_Text>();
        private readonly List<TMP_Text> batch = new List<TMP_Text>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (!Localization.Profile || !Localization.Profile.translateUnboundText) return;
            var host = new GameObject(nameof(UnboundTextTranslator)) { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(host);
            host.AddComponent<UnboundTextTranslator>();
        }

        private static bool Active => SourceTextIndex.IsReady && Localization.Language != Localization.Profile.defaultLanguage;

        private void OnEnable()
        {
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(TextChanged);
            SourceTextIndex.Ready += QueueAll;
            Localization.LanguageChanged += QueueAll;
            SourceTextIndex.Initialize();
            QueueAll();
        }
        private void OnDisable()
        {
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(TextChanged);
            SourceTextIndex.Ready -= QueueAll;
            Localization.LanguageChanged -= QueueAll;
        }
        private void QueueAll()
        {
            if (!Active) return;
            foreach (var text in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None)) pending.Add(text);
        }
        // Raised while the canvas rebuilds, where adding components is not safe; LateUpdate does the work.
        private void TextChanged(UnityEngine.Object changed)
        {
            if (Active && changed is TMP_Text text) pending.Add(text);
        }
        private void LateUpdate()
        {
            if (pending.Count == 0) return;
            batch.AddRange(pending);
            pending.Clear();
            if (Active) foreach (var text in batch) if (text) Connect(text);
            batch.Clear();
        }

        private static void Connect(TMP_Text text)
        {
            var label = text.GetComponent<LocalizedLabel>();
            if (label && (label.enabled || !label.autoTranslateWrittenText)) return;
            string source = ReadSource != null ? ReadSource(text) : text.text;
            if (!SourceTextIndex.TryResolve(source, null, out _) || Excluded(text)) return;
            // A label that game code switched off to write its own text can translate that text again.
            if (label) { label.enabled = true; return; }
            AttachRenderer?.Invoke(text);
            text.gameObject.AddComponent<LocalizedLabel>();
        }
        private static bool Excluded(TMP_Text text)
        {
            foreach (var marker in text.GetComponentsInParent<LocalizationIgnore>(true))
                if (marker.gameObject == text.gameObject || marker.includeChildren) return true;
            // What the player types must never be replaced; the placeholder may be translated.
            var input = text.GetComponentInParent<TMP_InputField>(true);
            return input && input.textComponent == text;
        }
    }
}
