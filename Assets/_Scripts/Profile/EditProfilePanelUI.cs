using UnityEngine;
using UnityEngine.UI;
using TMPro;
using RTLTMPro;
using Tetra;
using Tetra.Data;
using System.Collections;

public class EditProfilePanelUI : MonoBehaviour
{
    private bool initialized = false;

    [Header("Main Panel")]
    [SerializeField] private GameObject editProfilePanel;
    [SerializeField] private Button btnClose;

    [Header("Avatar Section")]
    [SerializeField] private Image currentAvatarImage;
    [SerializeField] private Button btnEditAvatar;
    [SerializeField] private GameObject avatarSelectionPanel;
    [SerializeField] private AvatarDatabase avatarDatabase;

    [Header("Username Section")]
    [SerializeField] private TMP_InputField usernameInput;
    [SerializeField] private Button btnSubmitUsername;
    [SerializeField] private TMP_Text submitUsernameText; 
    [SerializeField] private TMP_Text successMessageText;  

    [Header("Social Media Section")]
    [SerializeField] private TMP_InputField instagramInput;
    [SerializeField] private TMP_InputField telegramInput;
    [SerializeField] private TMP_InputField rubikaInput;
    [SerializeField] private Button btnSaveSocialIds;

    [Header("Premium Section")]
    [SerializeField] private GameObject buyPremiumPanel;

    const int MIN_CHAR = 3;
    const int MAX_CHAR = 12;
    const string ENTITY_GROUP = "Manager";
    const string ENTITY_NAME = "Economy";

    private bool isFirstTimeFree;

    private void Start()
    {
        if (btnClose != null) btnClose.onClick.AddListener(ClosePanel);
        if (btnEditAvatar != null) btnEditAvatar.onClick.AddListener(OpenAvatarSelection);
        if (btnSubmitUsername != null) btnSubmitUsername.onClick.AddListener(OnClick_SubmitUsername);
        if (btnSaveSocialIds != null) btnSaveSocialIds.onClick.AddListener(OnClick_SaveSocialIds);

        if (usernameInput != null)
        {
            usernameInput.characterLimit = MAX_CHAR;
            usernameInput.onValueChanged.AddListener(OnUsernameInputChanged);
        }

        if (avatarSelectionPanel != null) avatarSelectionPanel.SetActive(false);
        if (successMessageText != null) successMessageText.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        // ثبت‌نام در رویداد تغییر آواتار
        ProfileManager.OnAvatarChanged += UpdateAvatarUI;

        if (TetraServer.IsOnline)
        {
            if (!initialized)
                InitializeProfile();
            else
                RefreshProfileData();
        }
        else
        {
            TetraServer.OnLoginToServer += OnServerReady;
        }
    }

    private void OnDisable()
    {
        // لغو ثبت‌نام رویدادها
        ProfileManager.OnAvatarChanged -= UpdateAvatarUI;
        TetraServer.OnLoginToServer -= OnServerReady;
    }

    private void OnServerReady()
    {
        TetraServer.OnLoginToServer -= OnServerReady;
        InitializeProfile();
    }

    private void InitializeProfile()
    {
        if (initialized) return;
        initialized = true;

        // نکته: اگر لود اولیه پروفایل قبلاً در جای دیگری مثل ProfileUI انجام شده، 
        // خط زیر صرفاً جهت اطمینان از مقداردهی است و دیتای آواتار را تغییر نمی‌دهد.
        ProfileManager.Initialize("Player", ProfileManager.CurrentAvatarKey);
        RefreshProfileData();
    }

    private void RefreshProfileData()
    {
        // لود آواتار با متد استاندارد جدید
        string key = ProfileManager.CurrentAvatarKey;
        if (!string.IsNullOrEmpty(key))
            UpdateAvatarUI(key);

        if (usernameInput != null)
        {
            usernameInput.text = ProfileManager.Nickname;
        }

        if (TetraServer.ClientFlexData != null)
        {
            isFirstTimeFree = !TetraServer.ClientFlexData["Meta"]["HasChangedName"].asBoolDef(false);
        }

        if (submitUsernameText != null)
            submitUsernameText.text = isFirstTimeFree ? "تایید (رایگان)" : "تایید (۱۰۰۰ سکه)";

        UpdateSubmitButton(usernameInput.text.Trim());

        if (TetraServer.ProfileFlexData != null)
        {
            string currentInsta = TetraServer.ProfileFlexData["SocialMedia"]["Instagram"].asStringDef("");
            string currentTele = TetraServer.ProfileFlexData["SocialMedia"]["Telegram"].asStringDef("");
            string currentRubika = TetraServer.ProfileFlexData["SocialMedia"]["Rubika"].asStringDef("");

            if (instagramInput != null) instagramInput.text = currentInsta;
            if (telegramInput != null) telegramInput.text = currentTele;
            if (rubikaInput != null) rubikaInput.text = currentRubika;
        }
    }

    private void UpdateAvatarUI(string key)
    {
        if (string.IsNullOrEmpty(key)) return;

        if (currentAvatarImage != null && avatarDatabase != null)
        {
            Sprite sprite = avatarDatabase.GetSprite(key);
            if (sprite != null)
            {
                currentAvatarImage.sprite = sprite;
            }
        }
    }
    public void ClosePanel()
    {
        if (editProfilePanel != null)
        {
            AutoPanelAnimator animator = editProfilePanel.GetComponent<AutoPanelAnimator>();
            if (animator != null)
            {
                animator.ClosePanel();
            }
            else
            {
                AutoPanelAnimator.ClosePopup(editProfilePanel);
            }
        }
    }

    public void OpenAvatarSelection()
    {
        if (avatarSelectionPanel != null)
            AutoPanelAnimator.OpenPopup(avatarSelectionPanel);
    }

    // --- متدهای مربوط به تغییر نام کاربری ---
    private void OnUsernameInputChanged(string input)
    {
        UpdateSubmitButton(input.Trim());
    }

    private void UpdateSubmitButton(string name)
    {
        if (btnSubmitUsername == null) return;

        bool validLength = name.Length >= MIN_CHAR;
        bool notSameName = name != ProfileManager.Nickname;

        if (!validLength || !notSameName)
        {
            btnSubmitUsername.interactable = false;
            return;
        }

        if (!isFirstTimeFree && CurrencyManager.Coin < 1000)
        {
            btnSubmitUsername.interactable = false;
            return;
        }

        btnSubmitUsername.interactable = true;
    }

    private void OnClick_SubmitUsername()
    {
        string newUsername = usernameInput.text.Trim();

        if (newUsername.Length < MIN_CHAR || newUsername.Length > MAX_CHAR)
            return;

        btnSubmitUsername.interactable = false;

        Entity entity = TetraServer.EntityManager.GetEntity(ENTITY_NAME, ENTITY_GROUP);

        entity.RPC("ChangeName", (RPCCallBack cb) =>
        {
            if (cb.Success)
            {
                ProfileManager.SetNickname(newUsername);
                CurrencyManager.Refresh();

                isFirstTimeFree = false;
                if (submitUsernameText != null) submitUsernameText.text = "تایید (۱۰۰۰ سکه)";
                UpdateSubmitButton(newUsername);

                if (gameObject.activeInHierarchy)
                    StartCoroutine(ShowSuccessMessage("نام شما با موفقیت تغییر یافت"));
            }
            else
            {
                btnSubmitUsername.interactable = true;
                GameLog.LogWarning("[EditProfile] Failed to change username.");
            }
        });
    }

    private void OnClick_SaveSocialIds()
    {
        // ۱. بررسی وضعیت پریمیوم بودن کاربر
        bool isPremium = TetraServer.ProfileFlexData["GoldenPath"]["IsPremium"].asIntDef(0) == 1;

        if (!isPremium)
        {
            // اگر کاربر پریمیوم نبود، پنل خرید اشتراک باز شده و پروسه متوقف می‌شود
            if (buyPremiumPanel != null)
            {
                AutoPanelAnimator.OpenPopup(buyPremiumPanel);
            }
            else
            {
                GameLog.LogWarning("Buy Premium Panel is not assigned in the inspector!");
            }

            return; // جلوگیری از اجرای کدهای پایین و ارسال ریکوئست
        }

        // ۲. دریافت مقادیر آیدی‌ها
        string instaId = instagramInput != null ? instagramInput.text.Trim() : "";
        string teleId = telegramInput != null ? telegramInput.text.Trim() : "";
        string rubikaId = rubikaInput != null ? rubikaInput.text.Trim() : "";

        // ۳. گرفتن انتیتی منیجر
        Entity socialMediaEntity = TetraServer.EntityManager.GetEntity(ServerEntities.SocialMedia, ServerEntities.Manager);
        if (socialMediaEntity == null)
        {
            Debug.LogError("SocialMedia Entity not found in Manager group!");
            return;
        }

        // ۴. غیرفعال کردن دکمه حین ارسال درخواست
        if (btnSaveSocialIds != null) btnSaveSocialIds.interactable = false;

        int pendingRequests = 3;
        bool hasError = false;

        // ۵. تعریف اکشن برای ارسال RPC
        System.Action<string, string> sendSocialRpc = (platform, id) =>
        {
            socialMediaEntity.RPC("SetSocialMedia", (callback) =>
            {
                pendingRequests--;

                if (!callback.Success)
                {
                    hasError = true;
                    Debug.LogError($"Failed to save {platform} ID. Error: {callback.Error}");
                }
                else
                {
                    GameLog.Log($"[{platform}] ID successfully saved: {id}");
                }

                // وقتی پاسخ هر ۳ درخواست برگشت
                if (pendingRequests == 0)
                {
                    if (btnSaveSocialIds != null) btnSaveSocialIds.interactable = true;

                    if (!hasError && gameObject.activeInHierarchy)
                    {
                        StartCoroutine(ShowSuccessMessage("آیدی ‌ها با موفقیت ذخیره شدند"));
                    }
                }
            }, platform, id);
        };

        // ۶. ارسال هر سه ریکوئست
        sendSocialRpc("Instagram", instaId);
        sendSocialRpc("Telegram", teleId);
        sendSocialRpc("Rubika", rubikaId);
    }

    IEnumerator ShowSuccessMessage(string message)
    {
        if (successMessageText == null) yield break;

        successMessageText.text = message;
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

    public void UpdateAvatarImageUI(Sprite newAvatarSprite)
    {
        if (currentAvatarImage != null && newAvatarSprite != null)
        {
            currentAvatarImage.sprite = newAvatarSprite;
        }
    }

    private void OnDestroy()
    {
        if (usernameInput != null)
            usernameInput.onValueChanged.RemoveListener(OnUsernameInputChanged);
    }
}