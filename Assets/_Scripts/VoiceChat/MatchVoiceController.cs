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

    [Header("Voice Settings")]
    [SerializeField] private int eskenasCost = 5;
    [SerializeField] private float freeTimeSeconds = 60f;

    // =====================================
    // رفرنس‌های داینامیک (از داخل پریفب چت میاد)
    // =====================================
    private GameObject chatInvitePanel;
    private Button chatBtnJoin;

    // =====================================
    // رفرنس‌های ثابت (بیرون از چت، روی صفحه)
    // =====================================
    [Header("Active Voice Controls UI (Post-Join)")]
    [SerializeField] private GameObject voiceControlsPanel;
    [SerializeField] private Button btnLeaveVoice;
    [SerializeField] private Button btnToggleMic;
    [SerializeField] private Image imgMicIcon;
    [SerializeField] private TextMeshProUGUI txtTimer;
    [SerializeField] private Sprite micOnSprite;
    [SerializeField] private Sprite micOffSprite;

    [Header("Paywall Popup (Eskenas)")]
    [SerializeField] private GameObject paywallPanel;
    [SerializeField] private Button btnPayEskenas;
    [SerializeField] private Button btnCancelPay;

    [Header("Server Setup")]
    [SerializeField] private string entityGroup = "MatchEconomy";
    [SerializeField] private string entityName = "Manager";

    public string matchVoiceRoomId { get; private set; }

    private bool hasPaid = false;
    private Coroutine timerCoroutine;
    private float timeRemaining;
    private bool isVoiceConnected = false;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        // بایند کردن رویدادهای ثابت
        if (btnLeaveVoice != null) btnLeaveVoice.onClick.AddListener(OnLeaveVoiceClicked);
        if (btnToggleMic != null) btnToggleMic.onClick.AddListener(OnToggleMicClicked);
        if (btnPayEskenas != null) btnPayEskenas.onClick.AddListener(OnPayEskenasClicked);
        if (btnCancelPay != null) btnCancelPay.onClick.AddListener(OnCancelPayClicked);

        paywallPanel?.SetActive(false);
        voiceControlsPanel?.SetActive(false);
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

    // این متد فقط دکمه داخل چت را ثبت می‌کند
    public void RegisterChatInviteUI(GameObject invitePanel, Button joinBtn, string roomId)
    {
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

    private void SyncVoiceUI()
    {
        bool isConnected = isVoiceConnected;

        // هندل کردن دکمه داخل چت
        if (chatBtnJoin != null) chatBtnJoin.interactable = !isConnected;

        // هندل کردن پنل میکروفون (بیرون چت)
        if (voiceControlsPanel != null) voiceControlsPanel.SetActive(isConnected);

        if (isConnected)
        {
            if (VoiceChatManager.Instance != null)
                UpdateMicUI(VoiceChatManager.Instance.IsMuted);
        }
        else
        {
            if (txtTimer != null)
            {
                txtTimer.text = "01:00";
                txtTimer.color = Color.white;
            }
        }
    }

    private void OnJoinVoiceClicked()
    {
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
        isVoiceConnected = (state == VoiceConnectionState.Connected);

        SyncVoiceUI();

        if (state == VoiceConnectionState.Connected)
        {
            if (!hasPaid)
            {
                if (timerCoroutine != null) StopCoroutine(timerCoroutine);
                timerCoroutine = StartCoroutine(FreeVoiceTimerRoutine());
            }
            else
            {
                if (txtTimer != null)
                {
                    txtTimer.text = "Unlimited";
                    txtTimer.color = Color.green;
                }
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

    private IEnumerator FreeVoiceTimerRoutine()
    {
        timeRemaining = freeTimeSeconds;

        while (timeRemaining > 0)
        {
            timeRemaining -= Time.deltaTime;

            TimeSpan timeSpan = TimeSpan.FromSeconds(timeRemaining);

            if (txtTimer != null)
            {
                txtTimer.text = string.Format("{0:D2}:{1:D2}", timeSpan.Minutes, timeSpan.Seconds);
                if (timeRemaining <= 10f) txtTimer.color = Color.red;
                else txtTimer.color = Color.white;
            }

            yield return null;
        }

        if (VoiceChatManager.Instance != null)
            VoiceChatManager.Instance.ToggleMicrophone(true);

        ShowPaywall();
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
        paywallPanel?.SetActive(true);
    }

    private void OnPayEskenasClicked()
    {
        btnPayEskenas.interactable = false;

        Entity entity = TetraServer.EntityManager.GetEntity(entityName, entityGroup);
        if (entity == null)
        {
            Debug.LogError("Server Entity not found for Voice Chat Payment!");
            btnPayEskenas.interactable = true;
            return;
        }

        FlexData requestData = new FlexData();
        entity.RPC("PayForVoiceChat", (Action<RPCCallBack>)((cb) =>
        {
            btnPayEskenas.interactable = true;

            if (cb.Success)
            {
                try
                {
                    JObject responseJson = JObject.Parse(cb.Value);

                    if (responseJson["Status"]?.ToString() == "Success")
                    {
                        hasPaid = true;
                        paywallPanel.SetActive(false);

                        if (txtTimer != null)
                        {
                            txtTimer.text = "Unlimited";
                            txtTimer.color = Color.green;
                        }

                        if (VoiceChatManager.Instance != null)
                            VoiceChatManager.Instance.ToggleMicrophone(false);

                        CurrencyManager.Refresh();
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
        Debug.LogWarning("Payment Failed: " + errorMsg);
        paywallPanel.SetActive(false);

        NotEnoughCurrencyManager.Instance.HandleCashShortage(eskenasCost, () =>
        {
            if (FooterMenu.Instance != null) FooterMenu.Instance.OnShopClicked();
        });

        if (VoiceChatManager.Instance != null)
            VoiceChatManager.Instance.Disconnect();
    }

    private void OnCancelPayClicked()
    {
        paywallPanel.SetActive(false);
        if (VoiceChatManager.Instance != null)
            VoiceChatManager.Instance.Disconnect();
    }

    public void SetupMatchVoice(string sessionId)
    {
        matchVoiceRoomId = $"voice_match_{sessionId}";
        hasPaid = false;
        isVoiceConnected = false;
    }

    public void JoinFromChatPrefab(string matchId)
    {
        SetupMatchVoice(matchId);
        OnJoinVoiceClicked();
    }
}