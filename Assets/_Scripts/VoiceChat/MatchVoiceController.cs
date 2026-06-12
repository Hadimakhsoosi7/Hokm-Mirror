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
    [Header("Voice Settings")]
    [SerializeField] private int eskenasCost = 5;
    [SerializeField] private float freeTimeSeconds = 60f;

    [Header("Voice Chat Item UI (Pre-Join)")]
    [SerializeField] private GameObject preJoinPanel; // پنل اولیه که فقط دکمه Join داره
    [SerializeField] private Button btnJoinVoice;

    [Header("Active Voice Controls UI (Post-Join)")]
    [SerializeField] private GameObject voiceControlsPanel; // پنل بعد از جوین شدن
    [SerializeField] private Button btnLeaveVoice;
    [SerializeField] private Button btnToggleMic;
    [SerializeField] private Image imgMicIcon;
    [SerializeField] private Sprite micOnSprite;
    [SerializeField] private Sprite micOffSprite;
    [SerializeField] private TextMeshProUGUI txtTimer;

    [Header("Paywall Popup (Eskenas)")]
    [SerializeField] private GameObject paywallPanel;
    [SerializeField] private Button btnPayEskenas;
    [SerializeField] private Button btnCancelPay;

    // اسم انتیتی سرور که متد PayForVoiceChat رو توش نوشتی
    [Header("Server Setup")]
    [SerializeField] private string entityGroup = "MatchEconomy";
    [SerializeField] private string entityName = "Manager";

    private string matchVoiceRoomId;
    private bool hasPaid = false;
    private Coroutine timerCoroutine;
    private float timeRemaining;

    private void Awake()
    {
        if (btnJoinVoice != null) btnJoinVoice.onClick.AddListener(OnJoinVoiceClicked);
        if (btnLeaveVoice != null) btnLeaveVoice.onClick.AddListener(OnLeaveVoiceClicked);
        if (btnToggleMic != null) btnToggleMic.onClick.AddListener(OnToggleMicClicked);

        if (btnPayEskenas != null) btnPayEskenas.onClick.AddListener(OnPayEskenasClicked);
        if (btnCancelPay != null) btnCancelPay.onClick.AddListener(OnCancelPayClicked);

        ResetUI();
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

    /// <summary>
    /// وقتی پنل برد/باخت باز میشه، این متد رو صدا بزن
    /// </summary>
    public void SetupMatchVoice(string sessionId)
    {
        matchVoiceRoomId = $"voice_match_{sessionId}";
        hasPaid = false;
        ResetUI();
    }

    private void ResetUI()
    {
        preJoinPanel?.SetActive(true);
        btnJoinVoice.interactable = true;

        voiceControlsPanel?.SetActive(false);
        paywallPanel?.SetActive(false);

        if (txtTimer != null)
        {
            txtTimer.text = "01:00";
            txtTimer.color = Color.white;
        }
    }

    private void OnJoinVoiceClicked()
    {
        btnJoinVoice.interactable = false;
        VoiceChatManager.Instance.ConnectToRoom(matchVoiceRoomId);
    }

    private void OnLeaveVoiceClicked()
    {
        VoiceChatManager.Instance.Disconnect();
    }

    private void OnToggleMicClicked()
    {
        bool isCurrentlyMuted = VoiceChatManager.Instance.IsMuted;
        VoiceChatManager.Instance.ToggleMicrophone(!isCurrentlyMuted);
    }

    private void HandleVoiceStateChanged(VoiceConnectionState state)
    {
        if (state == VoiceConnectionState.Connected)
        {
            preJoinPanel?.SetActive(false);
            voiceControlsPanel?.SetActive(true);
            UpdateMicUI(VoiceChatManager.Instance.IsMuted);

            if (!hasPaid)
            {
                if (timerCoroutine != null) StopCoroutine(timerCoroutine);
                timerCoroutine = StartCoroutine(FreeVoiceTimerRoutine());
            }
        }
        else if (state == VoiceConnectionState.Disconnected || state == VoiceConnectionState.Error)
        {
            ResetUI();
            StopTimer();
        }
    }

    private void UpdateMicUI(bool isMuted)
    {
        if (imgMicIcon != null)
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
            if (txtTimer != null) txtTimer.text = string.Format("{0:D2}:{1:D2}", timeSpan.Minutes, timeSpan.Seconds);

            if (timeRemaining <= 10f && txtTimer != null)
            {
                txtTimer.color = Color.red;
            }

            yield return null;
        }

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

        VoiceChatManager.Instance.Disconnect();
    }

    private void OnCancelPayClicked()
    {
        paywallPanel.SetActive(false);
        VoiceChatManager.Instance.Disconnect();
    }
}