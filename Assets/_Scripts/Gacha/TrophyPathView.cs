using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TMPro;
using Tetra;
using UnityEngine;
using UnityEngine.UI;

public sealed class TrophyPathView : MonoBehaviour
{
    [SerializeField] private Slider progress;
    [SerializeField] private TMP_Text count;
    [SerializeField] private RectTransform rewardInstance;

    private const int Step = 40;
    private const int Goal = ProgressManager.PalaceUnlockTrophy;
    private Button rewardButton;
    private Transform rewardIcon;
    private TMP_Text rewardAmount;
    private int visibleMilestone;
    private JObject claims, rewards;
    private string account;
    private int request;
    private bool pending;
    private float nextRequest;

    private void Awake()
    {
        GachaText.DetachLocalization(count);
        progress.interactable = false;
        rewardIcon = rewardInstance.Find("ItemOrCheck");
        rewardAmount = rewardInstance.Find("CoinText").GetComponent<TMP_Text>();
        GachaText.DetachLocalization(rewardAmount);
        rewardButton = rewardInstance.GetComponent<Button>() ?? rewardInstance.gameObject.AddComponent<Button>();
        rewardButton.targetGraphic = rewardInstance.GetComponent<Image>();
        rewardButton.onClick.AddListener(Claim);
    }

    private void OnEnable()
    {
        claims = rewards = null;
        pending = false;
        request++;
        account = TetraServer.AccountId;
        nextRequest = 0;
        ProgressManager.OnTrophyChanged += Render;
        Render(ProgressManager.Trophy);
    }

    private void OnDisable() => ProgressManager.OnTrophyChanged -= Render;

    private void Update()
    {
        if (account != TetraServer.AccountId)
        {
            account = TetraServer.AccountId;
            claims = rewards = null;
            pending = false;
            request++;
            nextRequest = 0;
            Render(ProgressManager.Trophy);
        }
        if (Time.unscaledTime < nextRequest) return;
        if (pending)
        {
            // A timed-out claim is reconciled with the server before another click.
            request++;
            pending = false;
            claims = null;
            Render(ProgressManager.Trophy);
        }
        if (TetraServer.IsOnline && (claims == null || rewards == null))
            Send("GetState");
    }

    private void Render(int trophy)
    {
        int current = Mathf.Clamp(trophy, 0, Goal);
        int nextMilestone = Mathf.Min(Goal, (current / Step + 1) * Step);
        int previousMilestone = nextMilestone - Step;
        progress.normalizedValue = (float)(current - previousMilestone) / Step;
        count.text = $"{current}/{nextMilestone}";
        visibleMilestone = 0;
        if (current < Goal && claims != null && rewards != null)
        {
            for (int milestone = Step; milestone <= current; milestone += Step)
            {
                string key = milestone.ToString();
                int amount = (int?)rewards[key] ?? 0;
                if (amount <= 0 || (bool?)claims[key] == true) continue;
                visibleMilestone = milestone;
                rewardAmount.text = amount.ToString();
                break;
            }
        }
        rewardButton.interactable = visibleMilestone > 0 && !pending;
        rewardInstance.gameObject.SetActive(visibleMilestone > 0);
    }

    private void Claim()
    {
        if (visibleMilestone == 0 || !rewardButton.interactable || !TetraServer.IsOnline ||
            account != TetraServer.AccountId || ProgressManager.IsPalaceUnlocked) return;
        Send("Claim", visibleMilestone);
    }

    private void Send(string method, int milestone = 0)
    {
        var entity = TetraServer.EntityManager.GetEntity(ServerEntities.TrophyPath, ServerEntities.Manager);
        nextRequest = Time.unscaledTime + 5f;
        if (entity == null) return;

        int ticket = ++request;
        string requestAccount = account;
        pending = true;
        nextRequest = Time.unscaledTime + 15f;
        Render(ProgressManager.Trophy);
        object[] args = milestone == 0 ? Array.Empty<object>() : new object[] { milestone };
        Vector3 rewardPosition = rewardIcon.position;
        entity.RPC(method, callback =>
        {
            if (!this || ticket != request || requestAccount != TetraServer.AccountId) return;
            pending = false;
            nextRequest = Time.unscaledTime + 5f;
            JObject state = null;
            if (callback.Success)
            {
                try { state = JObject.Parse(callback.Value); }
                catch (JsonException error) { Debug.LogWarning($"[TrophyPath] {error.Message}", this); }
            }
            claims = state?["Claims"] as JObject;
            rewards = state?["Rewards"] as JObject ?? rewards;
            Render(ProgressManager.Trophy);

            int granted = (int?)state?["Granted"] ?? 0;
            if (milestone > 0 && granted > 0 && CurrencyVFXManager.Instance)
                CurrencyVFXManager.Instance.PlayCurrencyVFX(rewardPosition, granted,
                    CurrencyVFXManager.CurrencyType.Coin, CurrencyVFXManager.AnimStyle.Fountain);
        }, args);
    }
}
