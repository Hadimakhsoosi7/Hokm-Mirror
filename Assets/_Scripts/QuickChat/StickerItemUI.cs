using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class StickerItemUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Button button;
    [SerializeField] private UIStickerPlayer stickerPlayer;

    private int _stickerId;
    private HokmGameSession _session;
    private QuickChatPanelUI _parentPanel;

    public void Setup(int stickerId, Texture2D stickerTexture, HokmGameSession session, QuickChatPanelUI parentPanel)
    {
        _stickerId = stickerId;
        _session = session;
        _parentPanel = parentPanel;

        RawImage rawImage = stickerPlayer.GetComponent<RawImage>();
        if (rawImage != null)
        {
            rawImage.texture = stickerTexture;
        }

        stickerPlayer.SetupSticker();

        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(OnStickerClicked);
    }

    private void OnStickerClicked()
    {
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