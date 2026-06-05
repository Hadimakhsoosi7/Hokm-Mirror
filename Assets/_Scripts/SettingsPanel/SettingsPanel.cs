using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using Tetra;
using Tetra.Data;
using Newtonsoft.Json.Linq;

public class SettingsPopup : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject panel;
    [SerializeField] private Button openButton;
    [SerializeField] private Button closeButton;

    [Header("Change Name")]
    [SerializeField] private GameObject changeNamePanel;
    [SerializeField] private Button openChangeNameButton;
    [SerializeField] private Button closeChangeNameButton;
    [SerializeField] private TMP_InputField nameInput;
    [SerializeField] private Button confirmButton;
    [SerializeField] private TMP_Text confirmButtonText;

    [Header("Support Panel")]
    [SerializeField] private GameObject supportPanel;
    [SerializeField] private Button openSupportButton;
    [SerializeField] private Button closeSupportButton;

    [Header("Success Message")]
    [SerializeField] private TMP_Text successMessageText;

    [Header("Audio Settings")]
    [SerializeField] private Button musicButton;
    [SerializeField] private Image musicButtonImage;
    [SerializeField] private Sprite musicOnSprite;
    [SerializeField] private Sprite musicOffSprite;

    [SerializeField] private Button sfxButton;
    [SerializeField] private Image sfxButtonImage;
    [SerializeField] private Sprite sfxOnSprite;
    [SerializeField] private Sprite sfxOffSprite;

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
        changeNamePanel.SetActive(false);
        supportPanel.SetActive(false);

        nameInput.characterLimit = MAX_CHAR;
        confirmButton.interactable = false;

        LoadAudioSettings();

        openButton.onClick.AddListener(() => panel.SetActive(true));
        closeButton.onClick.AddListener(() => ClosePanelWithAnimation(panel));
        openChangeNameButton.onClick.AddListener(OpenChangeNamePanel);
        closeChangeNameButton.onClick.AddListener(() => ClosePanelWithAnimation(changeNamePanel));
        confirmButton.onClick.AddListener(ChangeName);
        nameInput.onValueChanged.AddListener(OnNameInputChanged);

        openSupportButton.onClick.AddListener(() => supportPanel.SetActive(true));
        closeSupportButton.onClick.AddListener(() => ClosePanelWithAnimation(supportPanel));

        if (musicButton != null) musicButton.onClick.AddListener(ToggleMusic);
        if (sfxButton != null) sfxButton.onClick.AddListener(ToggleSFX);

        if (PlayerPrefs.GetInt("HasCompletedFirstGame", 0) == 1)
        {
            PlayerPrefs.SetInt("HasCompletedFirstGame", 0);
            PlayerPrefs.Save();

            StartCoroutine(ShowNamePanelAfterLoad());
        }
    }

    IEnumerator ShowNamePanelAfterLoad()
    {
        yield return new WaitForSeconds(0.5f);

        SettingsPopup settings = FindObjectOfType<SettingsPopup>();
        if (settings != null)
        {
            settings.OpenChangeNameForFirstGame();
        }
    }

    private void LoadAudioSettings()
    {
        isMusicOn = PlayerPrefs.GetInt("MusicSetting", 1) == 1;
        isSfxOn = PlayerPrefs.GetInt("SFXSetting", 1) == 1;

        UpdateAudioUI();
        ApplyAudioSettings();
    }

    private void ToggleMusic()
    {
        isMusicOn = !isMusicOn;
        PlayerPrefs.SetInt("MusicSetting", isMusicOn ? 1 : 0);
        PlayerPrefs.Save();

        UpdateAudioUI();
        ApplyAudioSettings();
    }

    private void ToggleSFX()
    {
        isSfxOn = !isSfxOn;
        PlayerPrefs.SetInt("SFXSetting", isSfxOn ? 1 : 0);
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

        if (sfxButtonImage != null)
        {
            sfxButtonImage.sprite = isSfxOn ? sfxOnSprite : sfxOffSprite;
        }
    }

    private void ApplyAudioSettings()
    {
        if (UIAudioManager.Instance != null)
        {
            UIAudioManager.Instance.ApplySettings(isSfxOn, isMusicOn);
        }
    }

    void OpenChangeNamePanel()
    {
        changeNamePanel.SetActive(true);
        nameInput.text = ProfileManager.Nickname;

        isFirstTimeFree = !TetraServer.ClientFlexData["Meta"]["HasChangedName"].asBoolDef(false);

        if (confirmButtonText != null)
            confirmButtonText.text = isFirstTimeFree ? "تایید (رایگان)" : "تایید (۱۰۰۰ سکه)";

        UpdateConfirmButton(nameInput.text.Trim());
    }

    void OnNameInputChanged(string input)
    {
        UpdateConfirmButton(input.Trim());
    }

    void UpdateConfirmButton(string name)
    {
        bool validLength = name.Length >= MIN_CHAR;
        bool notSameName = name != ProfileManager.Nickname;

        if (!validLength || !notSameName)
        {
            confirmButton.interactable = false;
            return;
        }

        if (!isFirstTimeFree && CurrencyManager.Coin < 1000)
        {
            confirmButton.interactable = false;
            return;
        }

        confirmButton.interactable = true;
    }

    void ChangeName()
    {
        string newName = nameInput.text.Trim();

        if (newName.Length < MIN_CHAR || newName.Length > MAX_CHAR)
            return;

        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        entity.RPC("ChangeName", (RPCCallBack cb) =>
        {
            if (cb.Success)
            {
                ProfileManager.SetNickname(newName);
                CurrencyManager.Refresh();

                ClosePanelWithAnimation(changeNamePanel);
                nameInput.text = "";

                StartCoroutine(ShowSuccessMessage());
            }
        });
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
        nameInput.onValueChanged.RemoveListener(OnNameInputChanged);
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
            targetPanel.SetActive(false);
        }
    }

    public void OpenChangeNameForFirstGame()
    {
        OpenChangeNamePanel();
    }
}