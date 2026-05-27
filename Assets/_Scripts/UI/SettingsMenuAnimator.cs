using UnityEngine;
using UnityEngine.UI;

public class SettingsMenuAnimator : MonoBehaviour
{
    [Header("UI Elements (RectTransforms)")]
    public RectTransform settingsButton;
    public RectTransform musicButton;
    public RectTransform sfxButton;
    public RectTransform surrenderButton;

    [Header("UI Images (برای تغییر آیکون)")]
    public Image musicButtonImage;
    public Image sfxButtonImage;

    [Header("Icons")]
    public Sprite musicOnIcon;
    public Sprite musicOffIcon;
    public Sprite sfxOnIcon;
    public Sprite sfxOffIcon;

    [Header("Animation Settings")]
    public float animDuration = 0.35f;
    public float staggerDelay = 0.08f;

    private bool isOpen = false;
    private Vector3 musicOriginalPos;
    private Vector3 sfxOriginalPos;
    private Vector3 surrenderOriginalPos;
    private Vector3 closedPos;

    // کلیدهای اختصاصی برای ذخیره تنظیمات در گیم‌سین (مستقل از سین اصلی)
    private const string GameMusicPref = "GameScene_MusicMuted";
    private const string GameSFXPref = "GameScene_SFXMuted";

    void Start()
    {
        musicOriginalPos = musicButton.localPosition;
        sfxOriginalPos = sfxButton.localPosition;
        surrenderOriginalPos = surrenderButton.localPosition;
        closedPos = settingsButton.localPosition;

        musicButton.localPosition = closedPos;
        sfxButton.localPosition = closedPos;
        surrenderButton.localPosition = closedPos;

        musicButton.localScale = Vector3.zero;
        sfxButton.localScale = Vector3.zero;
        surrenderButton.localScale = Vector3.zero;

        // لود کردن تنظیمات ذخیره شده برای این سین در ابتدای بازی
        LoadAudioPreferences();

        // تنظیم آیکون‌های اولیه
        UpdateAudioIcons();
    }

    public void OnSettingsButtonClicked()
    {
        isOpen = !isOpen;

        LeanTween.cancel(musicButton.gameObject);
        LeanTween.cancel(sfxButton.gameObject);
        LeanTween.cancel(surrenderButton.gameObject);

        // نکته: طبق ترجیح قبلی‌ات، دکمه‌ها در حین انیمیشن هم قابل کلیک هستند و نیازی به قفل کردن Raycast نیست

        if (isOpen)
        {
            LeanTween.moveLocal(musicButton.gameObject, musicOriginalPos, animDuration).setEase(LeanTweenType.easeOutBack);
            LeanTween.scale(musicButton.gameObject, Vector3.one, animDuration).setEase(LeanTweenType.easeOutBack);

            LeanTween.moveLocal(sfxButton.gameObject, sfxOriginalPos, animDuration).setEase(LeanTweenType.easeOutBack).setDelay(staggerDelay);
            LeanTween.scale(sfxButton.gameObject, Vector3.one, animDuration).setEase(LeanTweenType.easeOutBack).setDelay(staggerDelay);

            LeanTween.moveLocal(surrenderButton.gameObject, surrenderOriginalPos, animDuration).setEase(LeanTweenType.easeOutBack).setDelay(staggerDelay * 2);
            LeanTween.scale(surrenderButton.gameObject, Vector3.one, animDuration).setEase(LeanTweenType.easeOutBack).setDelay(staggerDelay * 2);
        }
        else
        {
            LeanTween.moveLocal(surrenderButton.gameObject, closedPos, animDuration).setEase(LeanTweenType.easeInBack);
            LeanTween.scale(surrenderButton.gameObject, Vector3.zero, animDuration).setEase(LeanTweenType.easeInBack);

            LeanTween.moveLocal(sfxButton.gameObject, closedPos, animDuration).setEase(LeanTweenType.easeInBack).setDelay(staggerDelay);
            LeanTween.scale(sfxButton.gameObject, Vector3.zero, animDuration).setEase(LeanTweenType.easeInBack).setDelay(staggerDelay);

            LeanTween.moveLocal(musicButton.gameObject, closedPos, animDuration).setEase(LeanTweenType.easeInBack).setDelay(staggerDelay * 2);
            LeanTween.scale(musicButton.gameObject, Vector3.zero, animDuration).setEase(LeanTweenType.easeInBack).setDelay(staggerDelay * 2);
        }
    }

    public void OnMusicButtonClicked()
    {
        if (HokmAudioManager.Instance != null)
        {
            HokmAudioManager.Instance.ToggleMusic();
            UpdateAudioIcons();

            // ذخیره وضعیت جدید موزیک در پلیرپرفز (1 = قطع، 0 = وصل)
            PlayerPrefs.SetInt(GameMusicPref, HokmAudioManager.Instance.IsMusicMuted ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    public void OnSFXButtonClicked()
    {
        if (HokmAudioManager.Instance != null)
        {
            HokmAudioManager.Instance.ToggleSFX();
            UpdateAudioIcons();

            // ذخیره وضعیت جدید افکت صوتی در پلیرپرفز (1 = قطع، 0 = وصل)
            PlayerPrefs.SetInt(GameSFXPref, HokmAudioManager.Instance.IsSFXMuted ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    // متد اختصاصی برای لود کردن وضعیت ذخیره‌شده
    private void LoadAudioPreferences()
    {
        if (HokmAudioManager.Instance == null) return;

        // خواندن تنظیمات (اگر ذخیره نشده بود، پیش‌فرض 0 یعنی وصل بودن صدا است)
        bool isMusicMutedPref = PlayerPrefs.GetInt(GameMusicPref, 0) == 1;
        bool isSfxMutedPref = PlayerPrefs.GetInt(GameSFXPref, 0) == 1;

        // اگر وضعیت منیجر با وضعیت ذخیره‌شده یکی نبود، آن را تغییر می‌دهیم
        if (HokmAudioManager.Instance.IsMusicMuted != isMusicMutedPref)
        {
            HokmAudioManager.Instance.ToggleMusic();
        }

        if (HokmAudioManager.Instance.IsSFXMuted != isSfxMutedPref)
        {
            HokmAudioManager.Instance.ToggleSFX();
        }
    }

    // متد اختصاصی برای آپدیت کردن آیکون‌ها
    private void UpdateAudioIcons()
    {
        if (HokmAudioManager.Instance == null) return;

        if (musicButtonImage != null)
        {
            musicButtonImage.sprite = HokmAudioManager.Instance.IsMusicMuted ? musicOffIcon : musicOnIcon;
        }

        if (sfxButtonImage != null)
        {
            sfxButtonImage.sprite = HokmAudioManager.Instance.IsSFXMuted ? sfxOffIcon : sfxOnIcon;
        }
    }
}