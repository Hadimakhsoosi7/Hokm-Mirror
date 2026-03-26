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

    private bool initialized = false;

    private void OnEnable()
    {
        ProfileManager.OnNicknameChanged += UpdateNicknameUI;
        ProfileManager.OnAvatarChanged += UpdateAvatarUI;

        nicknameConfirmButton.onClick.AddListener(OnNicknameConfirm);

        // ✅ اگه سرور آماده‌ست → Initialize کن
        if (TetraServer.IsOnline)
        {
            InitializeProfile();
        }
        else
        {
            // ✅ منتظر لاگین بمون
            TetraServer.OnLoginToServer += OnServerReady;
        }
    }

    private void OnDisable()
    {
        ProfileManager.OnNicknameChanged -= UpdateNicknameUI;
        ProfileManager.OnAvatarChanged -= UpdateAvatarUI;

        nicknameConfirmButton.onClick.RemoveListener(OnNicknameConfirm);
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

        Debug.Log("[ProfileUI] Initializing ProfileManager...");
        ProfileManager.Initialize("Player", avatarKey);
        RefreshAll();
    }

    private void RefreshAll()
    {
        UpdateNicknameUI(ProfileManager.Nickname);

        string key = ProfileManager.CurrentAvatarKey;
        if (!string.IsNullOrEmpty(key))
            UpdateAvatarUI(key);
    }

    // ═══════════════════════════════════
    //  Nickname (دست‌نخورده)
    // ═══════════════════════════════════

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

    // ═══════════════════════════════════
    //  Avatar (اصلاح‌شده)
    // ═══════════════════════════════════

    private void UpdateAvatarUI(string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            Debug.LogWarning("[ProfileUI] Avatar key is empty!");
            return;
        }

        if (avatarImage != null && avatarDatabase != null)
        {
            Sprite sprite = avatarDatabase.GetSprite(key);
            if (sprite != null)
            {
                avatarImage.sprite = sprite;
                Debug.Log($"[ProfileUI] ✅ Avatar displayed → {key}");
            }
            else
            {
                Debug.LogWarning($"[ProfileUI] ❌ Sprite NOT found for key: {key}");
            }
        }
    }

    /// <summary>
    /// آواتار رو با Key فعلی که توی Inspector نوشتی ست میکنه
    /// </summary>
    public void ApplyAvatar()
    {
        ProfileManager.SetAvatar(avatarKey);
    }

    /// <summary>
    /// از کد هر Key ای بدی ست میشه
    /// </summary>
    public void ApplyAvatar(string key)
    {
        avatarKey = key;
        ProfileManager.SetAvatar(key);
    }
}
