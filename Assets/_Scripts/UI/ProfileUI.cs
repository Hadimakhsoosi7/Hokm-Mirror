using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Tetra;
using RTLTMPro;

public class ProfileUI : MonoBehaviour
{
    [Header("Nickname")]
    [SerializeField] private RTLTextMeshPro nicknameText;
    [SerializeField] private TMP_InputField nicknameInput;
    [SerializeField] private Button nicknameConfirmButton;

    [Header("Avatar Display")]
    [SerializeField] private Image avatarImage;

    [Header("Avatar Data")]
    [SerializeField] private string avatarKey = "Avatar01";
    [SerializeField] private AvatarDatabase avatarDatabase;

    [Header("Premium Banner")]
    [SerializeField] private Image bannerImage;          
    [SerializeField] private Sprite normalBannerSprite;  
    [SerializeField] private Sprite premiumBannerSprite; 

    private bool initialized = false;

    private void OnEnable()
    {
        ProfileManager.OnNicknameChanged += UpdateNicknameUI;
        ProfileManager.OnAvatarChanged += UpdateAvatarUI;

        if (nicknameConfirmButton != null)
            nicknameConfirmButton.onClick.AddListener(OnNicknameConfirm);

        if (TetraServer.IsOnline)
        {
            if (!initialized)
                InitializeProfile();
            else
                RefreshAll();
        }
        else
        {
            TetraServer.OnLoginToServer += OnServerReady;
        }
    }

    private void OnDisable()
    {
        try
        {
            ProfileManager.OnNicknameChanged -= UpdateNicknameUI;
            ProfileManager.OnAvatarChanged -= UpdateAvatarUI;
            TetraServer.OnLoginToServer -= OnServerReady;
        }
        catch (System.Exception)
        {
        }

        if (nicknameConfirmButton != null)
        {
            nicknameConfirmButton.onClick.RemoveListener(OnNicknameConfirm);
        }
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

        ProfileManager.Initialize("Player", avatarKey);
        RefreshAll();
    }

    private void RefreshAll()
    {
        UpdateNicknameUI(ProfileManager.Nickname);

        string key = ProfileManager.CurrentAvatarKey;
        if (!string.IsNullOrEmpty(key))
            UpdateAvatarUI(key);

        // 🟢 فراخوانی متد آپدیت بنر در زمان رفرش شدن اطلاعات
        UpdateBannerUI();
    }

    private void OnNicknameConfirm()
    {
        string newName = nicknameInput.text.Trim();
        if (!string.IsNullOrEmpty(newName))
            ProfileManager.SetNickname(newName);
    }

    private void UpdateNicknameUI(string nickname)
    {
        if (nicknameText != null)
            nicknameText.text = nickname;
    }

    private void UpdateAvatarUI(string key)
    {
        if (string.IsNullOrEmpty(key)) return;

        if (avatarImage != null && avatarDatabase != null)
        {
            Sprite sprite = avatarDatabase.GetSprite(key);
            if (sprite != null)
            {
                avatarImage.sprite = sprite;
            }
        }
    }

    private void UpdateBannerUI()
    {
        if (bannerImage == null) return;

        bool isPremium = false;

        if (TetraServer.ProfileFlexData != null)
        {
            var goldenPathData = TetraServer.ProfileFlexData["GoldenPath"];

            if (goldenPathData != null)
            {
                isPremium = goldenPathData["IsPremium"].asIntDef(0) == 1;
            }
        }

        bannerImage.sprite = isPremium ? premiumBannerSprite : normalBannerSprite;
    }

    public void ApplyAvatar()
    {
        ProfileManager.SetAvatar(avatarKey);
    }

    public void ApplyAvatar(string key)
    {
        avatarKey = key;
        ProfileManager.SetAvatar(key);
    }
}