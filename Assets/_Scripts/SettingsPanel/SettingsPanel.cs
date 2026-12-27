using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using Tetra;
using Tetra.Data;
using Newtonsoft.Json.Linq;
using RTLTMPro;

public class SettingsPopup : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject panel;
    [SerializeField] private Button openButton;
    [SerializeField] private Button closeButton;

    [Header("Support Panel")]
    [SerializeField] private GameObject supportPanel;
    [SerializeField] private Button openSupportButton;
    [SerializeField] private Button closeSupportButton;

    [Header("Language Panel")]
    [SerializeField] private LanguagePanel languagePanel;
    [SerializeField] private Button openLanguageButton;
    [SerializeField] private TMP_Text currentLanguageText;

    [Header("Success Message")]
    [SerializeField] private TMP_Text successMessageText;

    [Header("Audio Settings")]
    [SerializeField] private Button musicButton;
    [SerializeField] private Image musicButtonImage;
    [SerializeField] private Sprite musicOnSprite;
    [SerializeField] private Sprite musicOffSprite;
    [SerializeField] private RTLTextMeshPro musicButtonText;

    [SerializeField] private Button sfxButton;
    [SerializeField] private Image sfxButtonImage;
    [SerializeField] private Sprite sfxOnSprite;
    [SerializeField] private Sprite sfxOffSprite;
    [SerializeField] private RTLTextMeshPro sfxButtonText;

    const int MIN_CHAR = 3;
    const int MAX_CHAR = 12;
    const string ENTITY_GROUP = "Manager";
    const string ENTITY_NAME = "Economy";

    private bool isFirstTimeFree;
    private bool isMusicOn = true;
    private bool isSfxOn = true;

    void Start()
    {
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        panel.SetActive(false);
        supportPanel.SetActive(false);


        LoadAudioSettings();

        openButton.onClick.AddListener(() => AutoPanelAnimator.OpenPopup(panel));
        closeButton.onClick.AddListener(() => ClosePanelWithAnimation(panel));

        openSupportButton.onClick.AddListener(() => AutoPanelAnimator.OpenPopup(supportPanel));
        closeSupportButton.onClick.AddListener(() => ClosePanelWithAnimation(supportPanel));

        languagePanel.gameObject.SetActive(false);
        currentLanguageText.text = languagePanel.CurrentLanguageName;
        openLanguageButton.onClick.AddListener(() => AutoPanelAnimator.OpenPopup(languagePanel.gameObject));

        if (musicButton != null) musicButton.onClick.AddListener(ToggleMusic);
        if (sfxButton != null) sfxButton.onClick.AddListener(ToggleSFX);

        if (PlayerPrefs.GetInt(PrefsKeys.HasCompletedFirstGame, 0) == 1)
        {
            PlayerPrefs.SetInt(PrefsKeys.HasCompletedFirstGame, 0);
            PlayerPrefs.Save();
        }
    }

    private void LoadAudioSettings()
    {
        isMusicOn = PlayerPrefs.GetInt(PrefsKeys.MusicSetting, 1) == 1;
        isSfxOn = PlayerPrefs.GetInt(PrefsKeys.SfxSetting, 1) == 1;

        UpdateAudioUI();
        ApplyAudioSettings();
    }

    private void ToggleMusic()
    {
        isMusicOn = !isMusicOn;
        AnalyticsManager.Track("setting_changed", new { schema_v = 2, kind = "music", enabled = isMusicOn });
        PlayerPrefs.SetInt(PrefsKeys.MusicSetting, isMusicOn ? 1 : 0);
        PlayerPrefs.Save();

        UpdateAudioUI();
        ApplyAudioSettings();
    }

    private void ToggleSFX()
    {
        isSfxOn = !isSfxOn;
        AnalyticsManager.Track("setting_changed", new { schema_v = 2, kind = "sfx", enabled = isSfxOn });
        PlayerPrefs.SetInt(PrefsKeys.SfxSetting, isSfxOn ? 1 : 0);
        PlayerPrefs.Save();

        UpdateAudioUI();
        ApplyAudioSettings();
    }

    private void UpdateAudioUI()
    {
        if (musicButtonImage != null)
        {
            musicButtonImage.sprite = isMusicOn ? musicOnSprite : musicOffSprite;
        }
        if (musicButtonText != null) musicButtonText.text = isMusicOn ? "روشن" : "خاموش";

        if (sfxButtonImage != null)
        {
            sfxButtonImage.sprite = isSfxOn ? sfxOnSprite : sfxOffSprite;
        }
        if (sfxButtonText != null) sfxButtonText.text = isSfxOn ? "روشن" : "خاموش";
    }

    private void ApplyAudioSettings()
    {
        if (UIAudioManager.Instance != null)
        {
            UIAudioManager.Instance.ApplySettings(isSfxOn, isMusicOn);
        }
    }



    IEnumerator ShowSuccessMessage()
    {
        successMessageText.text = ".نام شما با موفقیت تغییر یافت";
        successMessageText.gameObject.SetActive(true);

        yield return new WaitForSeconds(1.5f);

        float fadeTime = 0.5f;
        float elapsed = 0f;
        Color color = successMessageText.color;

        while (elapsed < fadeTime)
        {
            elapsed += Time.deltaTime;
            color.a = Mathf.Lerp(1, 0, elapsed / fadeTime);
            successMessageText.color = color;
            yield return null;
        }

        successMessageText.gameObject.SetActive(false);
        color.a = 1;
        successMessageText.color = color;
    }

    void OnDestroy()
    {
        
    }

    private void ClosePanelWithAnimation(GameObject targetPanel)
    {
        if (targetPanel == null) return;

        AutoPanelAnimator animator = targetPanel.GetComponent<AutoPanelAnimator>();
        if (animator != null)
        {
            animator.ClosePanel();
        }
        else
        {
            AutoPanelAnimator.ClosePopup(targetPanel);
        }
    }
}
