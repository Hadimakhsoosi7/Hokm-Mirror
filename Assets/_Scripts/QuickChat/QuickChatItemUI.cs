using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class QuickChatItemUI : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private TextMeshProUGUI messageText;

    private int _messageId;
    private HokmGameSession _session;
    private QuickChatPanelUI _parentPanel;

    public void Setup(int messageId, string text, HokmGameSession session, QuickChatPanelUI parentPanel)
    {
        _messageId = messageId;
        _session = session;
        _parentPanel = parentPanel;

        messageText.text = text;

        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(OnMessageClicked);
    }

    private void OnMessageClicked()
    {
        if (_parentPanel != null && !_parentPanel.CanSendItem(_messageId, isSticker: false))
        {
            if (_session != null && !_session.IsTutorial && !_session.IsCatchingUp)
                PlayerEngagementAnalytics.Interaction(false, _messageId, true);
            return;
        }

        if (_session != null)
        {
            _session.RequestSendQuickChat(_messageId);
        }

        // 🟢 اضافه کردن پیام به لیست پیام‌های اخیر
        if (_parentPanel != null)
        {
            _parentPanel.AddToRecent(_messageId);
            _parentPanel.ClosePanel();
        }
    }
}
