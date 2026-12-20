using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Tetra.Voice;
using System.Collections;
using System;
using Tetra.Core;
using Tetra.Data;
using Newtonsoft.Json.Linq;
using Tetra;

public class MatchVoiceController : MonoBehaviour
{
    public static MatchVoiceController Instance { get; private set; }

    [Header("Scene Voice Invite UI")]
    [SerializeField] private GameObject sceneVoiceInvitePanel; 
    [SerializeField] private Button sceneBtnJoinVoice;
    [SerializeField] private Button sceneBtnLeaveVoice;

    [Header("Voice Settings")]
    [SerializeField] private int coinCost = 500;
    [SerializeField] private float freeTimeSeconds = 60f;
    [SerializeField] private float warningTimeSeconds = 15f; 
    [SerializeField] private float extendedTimeSeconds = 300f;

    private GameObject chatInvitePanel;
    private Button chatBtnJoin;

    [Header("Active Voice Controls UI (Post-Join)")]
    [SerializeField] private GameObject[] voiceControlsPanels;
    [SerializeField] private Button btnLeaveVoice;
    [SerializeField] private Button btnToggleMic;
    [SerializeField] private Image imgMicIcon;
    [SerializeField] private TextMeshProUGUI txtTimer;
    [SerializeField] private Sprite micOnSprite;
    [SerializeField] private Sprite micOffSprite;

    [Header("Paywall Popup (Eskenas)")]
    [SerializeField] private GameObject paywallPanel;
    [SerializeField] private TextMeshProUGUI paywallWarningText;
    [SerializeField] private Button btnPayCoin;
    [SerializeField] private Button btnCancelPay;

    [Header("Server Setup")]
    [SerializeField] private string entityGroup = "MatchEconomy";
    [SerializeField] private string entityName = "Manager";

    public string matchVoiceRoomId { get; private set; }

    private bool friendlyResult;
    private bool isWarningPhase = false;

    public void DisableFriendlyResultVoice()
    {
        friendlyResult = true;
        StopTimer();
        if (sceneVoiceInvitePanel != null) sceneVoiceInvitePanel.SetActive(false);
        if (chatInvitePanel != null) chatInvitePanel.SetActive(false);
        if (paywallPanel != null) paywallPanel.SetActive(false);
        if (voiceControlsPanels != null)
            foreach (var panel in voiceControlsPanels)
                if (panel != null) panel.SetActive(false);
    }

    private bool hasPaid = false;
    private Coroutine timerCoroutine;
    private float timeRemaining;
    private bool isVoiceConnected = false;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        if (btnLeaveVoice != null) btnLeaveVoice.onClick.AddListener(OnLeaveVoiceClicked);
        if (btnToggleMic != null) btnToggleMic.onClick.AddListener(OnToggleMicClicked);
        if (btnPayCoin != null) btnPayCoin.onClick.AddListener(OnPayCoinClicked);
        if (btnCancelPay != null) btnCancelPay.onClick.AddListener(OnCancelPayClicked);

        paywallPanel?.SetActive(false);
        if (voiceControlsPanels != null)
        {
            foreach (var panel in voiceControlsPanels)
            {
                if (panel != null) panel.SetActive(false);
            }
        }
    }

    private void OnEnable()
    {
        VoiceChatManager.OnStateChanged += HandleVoiceStateChanged;
        VoiceChatManager.OnMicrophoneMuted += UpdateMicUI;
    }

    private void OnDisable()
    {
        VoiceChatManager.OnStateChanged -= HandleVoiceStateChanged;
        VoiceChatManager.OnMicrophoneMuted -= UpdateMicUI;
        StopTimer();
    }

    public void RegisterChatInviteUI(GameObject invitePanel, Button joinBtn, string roomId)
    {
        if (friendlyResult)
        {
            if (invitePanel != null) invitePanel.SetActive(false);
            return;
        }
        chatInvitePanel = invitePanel;
        chatBtnJoin = joinBtn;

        if (matchVoiceRoomId != $"voice_match_{roomId}")
        {
            matchVoiceRoomId = $"voice_match_{roomId}";
            hasPaid = false;
        }

        if (chatBtnJoin != null)
        {
            chatBtnJoin.onClick.RemoveAllListeners();
            chatBtnJoin.onClick.AddListener(OnJoinVoiceClicked);
        }

        SyncVoiceUI();
    }

    public void ActivateVoiceChatInScene(string roomId)
    {
        if (friendlyResult || ChatRoomUI.Instance == null || !ChatRoomUI.Instance.IsMatchChatOpen) return;
        if (matchVoiceRoomId != $"voice_match_{roomId}") SetupMatchVoice(roomId);

        if (sceneVoiceInvitePanel != null)
        {
            sceneVoiceInvitePanel.SetActive(true);
        }

        if (sceneBtnJoinVoice != null)
        {
            sceneBtnJoinVoice.onClick.RemoveAllListeners();
            sceneBtnJoinVoice.onClick.AddListener(OnJoinSceneVoiceClicked);
            sceneBtnJoinVoice.interactable = !isVoiceConnected;
        }

        if (sceneBtnLeaveVoice != null)
        {
            sceneBtnLeaveVoice.onClick.RemoveAllListeners();
            sceneBtnLeaveVoice.onClick.AddListener(OnLeaveVoiceClicked);
        }
    }

    private void OnJoinSceneVoiceClicked()
    {
        if (friendlyResult || ChatRoomUI.Instance == null || !ChatRoomUI.Instance.IsMatchChatOpen) return;
        if (sceneBtnJoinVoice != null) sceneBtnJoinVoice.interactable = false;

        if (sceneVoiceInvitePanel != null) sceneVoiceInvitePanel.SetActive(false);

        if (VoiceChatManager.Instance != null)
            VoiceChatManager.Instance.ConnectToRoom(matchVoiceRoomId);
    }

    private void SyncVoiceUI()
    {
        if (friendlyResult) return;
        bool isConnected = isVoiceConnected;

        if (sceneBtnJoinVoice != null) sceneBtnJoinVoice.gameObject.SetActive(!isConnected);
        if (sceneBtnLeaveVoice != null) sceneBtnLeaveVoice.gameObject.SetActive(isConnected);

        if (voiceControlsPanels != null)
        {
            foreach (var panel in voiceControlsPanels)
            {
                if (panel != null) panel.SetActive(isConnected);
            }
        }

        if (isConnected)
        {
            if (VoiceChatManager.Instance != null)
                UpdateMicUI(VoiceChatManager.Instance.IsMuted);
        }
    }

    private void OnJoinVoiceClicked()
    {
        if (friendlyResult || ChatRoomUI.Instance == null || !ChatRoomUI.Instance.IsMatchChatOpen) return;
        if (chatBtnJoin != null) chatBtnJoin.interactable = false;
        if (VoiceChatManager.Instance != null)
            VoiceChatManager.Instance.ConnectToRoom(matchVoiceRoomId);
    }

    private void OnLeaveVoiceClicked()
    {
        if (VoiceChatManager.Instance != null)
            VoiceChatManager.Instance.Disconnect();
    }

    private void OnToggleMicClicked()
    {
        if (VoiceChatManager.Instance != null)
        {
            bool isCurrentlyMuted = VoiceChatManager.Instance.IsMuted;
            VoiceChatManager.Instance.ToggleMicrophone(!isCurrentlyMuted);
        }
    }

    private void HandleVoiceStateChanged(VoiceConnectionState state)
    {
        // This controller's timer ends in a paywall and a return to the menu.
        if (friendlyResult || (VoiceChatManager.Instance != null && VoiceChatManager.Instance.IsGameplayVoice)) return;

        isVoiceConnected = (state == VoiceConnectionState.Connected);

        SyncVoiceUI();

        if (state == VoiceConnectionState.Connected)
        {
            AnalyticsManager.Track("voice_connected");
            if (timerCoroutine == null)
                timerCoroutine = StartCoroutine(GlobalVoiceTimerRoutine(hasPaid ? extendedTimeSeconds : freeTimeSeconds));
            if (hasPaid && txtTimer != null)
            {
                txtTimer.text = "Unlimited";
                txtTimer.color = Color.green;
            }
        }
        else if (state == VoiceConnectionState.Disconnected || state == VoiceConnectionState.Error)
        {
            StopTimer();
        }
    }

    private void UpdateMicUI(bool isMuted)
    {
        if (imgMicIcon != null && micOnSprite != null && micOffSprite != null)
        {
            imgMicIcon.sprite = isMuted ? micOffSprite : micOnSprite;
        }
    }

    private IEnumerator GlobalVoiceTimerRoutine(float totalTime)
    {
        float absoluteEndTime = Time.time + totalTime;
        isWarningPhase = false;

        while (Time.time < absoluteEndTime)
        {
            timeRemaining = absoluteEndTime - Time.time;
            TimeSpan timeSpan = TimeSpan.FromSeconds(timeRemaining);

            if (isVoiceConnected)
            {
                if (txtTimer != null)
                {
                    txtTimer.text = string.Format("{0:D2}:{1:D2}", timeSpan.Minutes, timeSpan.Seconds);
                    txtTimer.color = (timeRemaining <= warningTimeSeconds) ? Color.red : Color.white;
                }

                if (timeRemaining <= warningTimeSeconds && !isWarningPhase && !hasPaid)
                {
                    isWarningPhase = true;
                    ShowPaywall();
                }

                if (isWarningPhase && paywallPanel.activeSelf && paywallWarningText != null)
                {
                    paywallWarningText.text = $"تنها {(int)timeRemaining} ثانیه تا پایان گفتگوی صوتی باقیست!\nبا پرداخت {coinCost} سکه، ۵ دقیقه تمدید کنید.";
                }
            }

            yield return null;
        }

        HandleVoiceTimeout();
    }

    private void HandleVoiceTimeout()
    {
        SafeDisconnectAndLeave();
    }

    private void StopTimer()
    {
        if (timerCoroutine != null)
        {
            StopCoroutine(timerCoroutine);
            timerCoroutine = null;
        }
        if (txtTimer != null) txtTimer.color = Color.white;
    }

    private void ShowPaywall()
    {
        AutoPanelAnimator.OpenPopup(paywallPanel);
    }

    private void OnPayCoinClicked()
    {
        btnPayCoin.interactable = false;

        Entity entity = TetraServer.EntityManager.GetEntity(entityName, entityGroup);
        if (entity == null)
        {
            Debug.LogError("Server Entity not found for Voice Chat Payment!");
            btnPayCoin.interactable = true;
            return;
        }

        FlexData requestData = new FlexData();
        entity.RPC("PayForVoiceChat", (Action<RPCCallBack>)((cb) =>
        {
            btnPayCoin.interactable = true;

            if (cb.Success)
            {
                try
                {
                    JObject responseJson = JObject.Parse(cb.Value);

                    if (responseJson["Status"]?.ToString() == "Success")
                    {
                        CurrencyManager.Refresh();

                        ApplyGlobalExtension();

                        var session = FindObjectOfType<HokmGameSession>();
                        if (session != null)
                        {
                            session.RequestExtendVoiceChatGlobal();
                        }

                        if (VoiceChatManager.Instance != null && VoiceChatManager.Instance.IsMuted)
                            VoiceChatManager.Instance.ToggleMicrophone(false);
                    }
                    else
                    {
                        HandlePaymentFailure(responseJson["Message"]?.ToString());
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError("JSON Parse Error: " + ex.Message);
                }
            }
            else
            {
                Debug.LogError("RPC Connection Failed: " + cb.Error);
                HandlePaymentFailure("خطا در ارتباط با سرور");
            }
        }), requestData);
    }

    private void HandlePaymentFailure(string errorMsg)
    {
        GameLog.LogWarning("Payment Failed: " + errorMsg);
        AutoPanelAnimator.ClosePopup(paywallPanel);

        NotEnoughCurrencyManager.Instance.HandleCoinShortage(
            coinCost,
            null,
            () =>
            {
                if (FooterMenu.Instance != null) FooterMenu.Instance.OnShopClicked();
            });

        if (VoiceChatManager.Instance != null)
            VoiceChatManager.Instance.Disconnect();
    }

    private void OnCancelPayClicked()
    {
        HandleVoiceTimeout();
    }

    public void SetupMatchVoice(string sessionId)
    {
        matchVoiceRoomId = $"voice_match_{sessionId}";
        hasPaid = false;
        isVoiceConnected = false;
    }

    public void JoinFromChatPrefab(string matchId)
    {
        if (friendlyResult || ChatRoomUI.Instance == null || !ChatRoomUI.Instance.IsMatchChatOpen) return;
        if (matchVoiceRoomId != $"voice_match_{matchId}") SetupMatchVoice(matchId);
        OnJoinVoiceClicked();
    }

    public void ApplyGlobalExtension()
    {
        hasPaid = true;
        isWarningPhase = false;

        if (paywallPanel != null) AutoPanelAnimator.ClosePopup(paywallPanel);

        StopTimer();
        if (isVoiceConnected)
            timerCoroutine = StartCoroutine(GlobalVoiceTimerRoutine(extendedTimeSeconds));
    }

    public void SafeDisconnectAndLeave()
    {
        StartCoroutine(DisconnectAndLoadMenuRoutine());
    }

    private IEnumerator DisconnectAndLoadMenuRoutine()
    {
        if (paywallPanel != null) paywallPanel.SetActive(false);

        if (VoiceChatManager.Instance != null && VoiceChatManager.Instance.CurrentState != VoiceConnectionState.Disconnected)
        {
            VoiceChatManager.Instance.Disconnect();

            yield return new WaitForSeconds(0.5f);
        }

        UnityEngine.SceneManagement.SceneManager.LoadScene("Menu");
    }
}
