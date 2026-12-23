using UnityEngine;
using UnityEngine.UI;

public class SettingsMenuAnimator : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private Button settingsButton;

    [Header("Music")]
    [SerializeField] private Button musicOnButton;
    [SerializeField] private Button musicOffButton;

    [Header("Sound Effects")]
    [SerializeField] private Button sfxOnButton;
    [SerializeField] private Button sfxOffButton;

    [Header("Give Up")]
    [SerializeField] private Button giveUpButton;

    private const string GameMusicPref = "GameScene_MusicMuted";
    private const string GameSFXPref = "GameScene_SFXMuted";

    public Button SettingsButton => settingsButton;

    private bool isMusicMuted;
    private bool isSfxMuted;

    private void Start()
    {
        LoadAudioPreferences();
        RegisterListeners();
        UpdateAudioButtons();

        if (settingsPanel != null)
        {
            settingsPanel.SetActive(false);
        }
    }

    private void RegisterListeners()
    {
        if (settingsButton != null)
            settingsButton.onClick.AddListener(OpenSettingsPanel);

        if (musicOnButton != null)
            musicOnButton.onClick.AddListener(ToggleMusic);

        if (musicOffButton != null)
            musicOffButton.onClick.AddListener(ToggleMusic);

        if (sfxOnButton != null)
            sfxOnButton.onClick.AddListener(ToggleSFX);

        if (sfxOffButton != null)
            sfxOffButton.onClick.AddListener(ToggleSFX);

        if (giveUpButton != null)
            giveUpButton.onClick.AddListener(CloseSettingsPanel);
    }

    private void OpenSettingsPanel()
    {
        if (settingsPanel != null)
        {
            settingsPanel.SetActive(true);
        }
    }

    private void CloseSettingsPanel()
    {
        if (settingsPanel == null) return;

        AutoPanelAnimator panelAnimator = settingsPanel.GetComponent<AutoPanelAnimator>();
        if (panelAnimator != null)
        {
            panelAnimator.ClosePanel();
        }
        else
        {
            settingsPanel.SetActive(false);
        }
    }

    private void ToggleMusic()
    {
        isMusicMuted = !isMusicMuted;
        ApplyMusicState();

        PlayerPrefs.SetInt(GameMusicPref, isMusicMuted ? 1 : 0);
        PlayerPrefs.Save();

        UpdateAudioButtons();
    }

    private void ToggleSFX()
    {
        isSfxMuted = !isSfxMuted;
        ApplySFXState();

        PlayerPrefs.SetInt(GameSFXPref, isSfxMuted ? 1 : 0);
        PlayerPrefs.Save();

        UpdateAudioButtons();
    }

    private void LoadAudioPreferences()
    {
        isMusicMuted = PlayerPrefs.GetInt(GameMusicPref, 0) == 1;
        isSfxMuted = PlayerPrefs.GetInt(GameSFXPref, 0) == 1;

        ApplyMusicState();
        ApplySFXState();
    }

    private void ApplyMusicState()
    {
        if (HokmAudioManager.Instance != null &&
            HokmAudioManager.Instance.IsMusicMuted != isMusicMuted)
        {
            HokmAudioManager.Instance.ToggleMusic();
        }
    }

    private void ApplySFXState()
    {
        if (HokmAudioManager.Instance != null &&
            HokmAudioManager.Instance.IsSFXMuted != isSfxMuted)
        {
            HokmAudioManager.Instance.ToggleSFX();
        }
    }

    private void UpdateAudioButtons()
    {
        if (musicOnButton != null)
            musicOnButton.gameObject.SetActive(!isMusicMuted);

        if (musicOffButton != null)
            musicOffButton.gameObject.SetActive(isMusicMuted);

        if (sfxOnButton != null)
            sfxOnButton.gameObject.SetActive(!isSfxMuted);

        if (sfxOffButton != null)
            sfxOffButton.gameObject.SetActive(isSfxMuted);
    }

    private void OnDestroy()
    {
        if (settingsButton != null)
            settingsButton.onClick.RemoveListener(OpenSettingsPanel);

        if (musicOnButton != null)
            musicOnButton.onClick.RemoveListener(ToggleMusic);

        if (musicOffButton != null)
            musicOffButton.onClick.RemoveListener(ToggleMusic);

        if (sfxOnButton != null)
            sfxOnButton.onClick.RemoveListener(ToggleSFX);

        if (sfxOffButton != null)
            sfxOffButton.onClick.RemoveListener(ToggleSFX);

        if (giveUpButton != null)
            giveUpButton.onClick.RemoveListener(CloseSettingsPanel);
    }
}
