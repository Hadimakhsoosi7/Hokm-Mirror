using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class StickerItemUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Button button;
    [SerializeField] private UIStickerPlayer stickerPlayer;

    // 🟢 اضافه کردن رفرنس به RawImage برای دسترسی سریع‌تر
    [SerializeField] private RawImage rawImage;

    private int _stickerId;
    private HokmGameSession _session;
    private QuickChatPanelUI _parentPanel;

    // 🟢 متد اول: برای راه‌اندازی استیکرهای متحرک (ساختار قبلی)
    public void SetupAnimated(int stickerId, Texture2D stickerTexture, HokmGameSession session, QuickChatPanelUI parentPanel)
    {
        InitializeBase(stickerId, session, parentPanel);

        if (rawImage != null)
        {
            rawImage.texture = stickerTexture;
            rawImage.uvRect = new Rect(0, 0, 1, 1); // ریست کردن برش عکس به حالت کامل
        }

        if (stickerPlayer != null)
        {
            stickerPlayer.enabled = true; // روشن کردن پلیر
            stickerPlayer.SetupSticker();
        }
    }

    // 🟢 متد دوم: برای راه‌اندازی استیکرهای ثابت (جدید)
    public void SetupStatic(int stickerId, Texture2D atlasTexture, Rect uvRect, HokmGameSession session, QuickChatPanelUI parentPanel)
    {
        InitializeBase(stickerId, session, parentPanel);

        if (rawImage != null)
        {
            rawImage.texture = atlasTexture;
            rawImage.uvRect = uvRect; // اعمال مختصات برش برای نمایش فقط یک استیکر از عکس اصلی
            rawImage.material = null; // حذف متریال شیدر متحرک برای جلوگیری از تداخل
        }

        if (stickerPlayer != null)
        {
            stickerPlayer.enabled = false; // خاموش کردن اسکریپت پلیر
        }
    }

    // 🟢 تابع کمکی برای جلوگیری از تکرار کدهای مشترک
    private void InitializeBase(int stickerId, HokmGameSession session, QuickChatPanelUI parentPanel)
    {
        _stickerId = stickerId;
        _session = session;
        _parentPanel = parentPanel;

        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(OnStickerClicked);
    }

    private void OnStickerClicked()
    {
        if (_parentPanel != null && !_parentPanel.CanSendItem(_stickerId, isSticker: true))
        {
            if (_session != null && !_session.IsTutorial && !_session.IsCatchingUp)
                PlayerEngagementAnalytics.Interaction(true, _stickerId, true);
            return;
        }

        if (_session != null)
        {
            _session.RequestSendQuickChat(_stickerId);
        }

        if (_parentPanel != null)
        {
            _parentPanel.AddToRecent(_stickerId);
            _parentPanel.ClosePanel();
        }
    }
}
