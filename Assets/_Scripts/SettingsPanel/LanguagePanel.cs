using System;
using RTLLocalizationStudio;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Language picker opened from the settings panel. Closing is handled by AutoPanelAnimator.</summary>
public class LanguagePanel : MonoBehaviour
{
    [Serializable]
    private class Option
    {
        [Tooltip("Locale code registered in the RTLLocalizationStudio profile.")]
        public string code;
        [Tooltip("Name of the language written in that language; never translated.")]
        public string nativeName;
        public Button button;
        public Image background;
    }

    [SerializeField] private Option[] options;
    [SerializeField] private Sprite selectedSprite;
    [SerializeField] private Sprite normalSprite;
    [SerializeField] private string loadingSceneName = "LoginScene";

    private bool isRestarting;

    public string CurrentLanguageName
    {
        get
        {
            string current = Localization.Language;
            foreach (var option in options)
                if (option.code == current) return option.nativeName;
            return current;
        }
    }

    private void Awake()
    {
        foreach (var option in options)
        {
            string code = option.code;
            option.button.onClick.AddListener(() => Select(code));
        }
    }

    private void OnEnable()
    {
        string current = Localization.Language;
        foreach (var option in options)
            option.background.sprite = option.code == current ? selectedSprite : normalSprite;
    }

    private void Select(string code)
    {
        if (isRestarting) return;
        if (code == Localization.Language)
        {
            AutoPanelAnimator.ClosePopup(gameObject);
            return;
        }

        isRestarting = true;
        Localization.SetLanguage(code);
        if (Localization.Language == code) AnalyticsManager.Track("setting_changed", new { schema_v = 2, kind = "language", language = code });
        // LoginManager drops the old connection and logs in again, so every screen is rebuilt.
        SceneManager.LoadScene(loadingSceneName);
    }
}
