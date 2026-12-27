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
    private static readonly Color ReadyColor = new Color32(92, 230, 110, 255);
    private Button rewardButton;
    private Image rewardBackground, rewardFrame;
    private GameObject chestPreview;
    private AutoPanelAnimator rewardAnimator;
    private int? bobTweenId;
    private float restingY;
    private bool closingReward;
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
        chestPreview = rewardInstance.Find("FirstChestRewardIMG").gameObject;
        rewardBackground = rewardInstance.GetComponent<Image>();
        rewardFrame = rewardInstance.Find("Image").GetComponent<Image>();
        rewardAmount = rewardInstance.Find("CoinText").GetComponent<TMP_Text>();
        GachaText.DetachLocalization(rewardAmount);
        rewardButton = rewardInstance.GetComponent<Button>() ?? rewardInstance.gameObject.AddComponent<Button>();
        rewardButton.targetGraphic = rewardBackground;
        rewardButton.transition = Selectable.Transition.None;
        rewardButton.onClick.AddListener(Claim);
        rewardInstance.gameObject.SetActive(false);
        rewardAnimator = rewardInstance.GetComponent<AutoPanelAnimator>() ??
                         rewardInstance.gameObject.AddComponent<AutoPanelAnimator>();
        rewardAnimator.animType = AutoPanelAnimator.AnimType.Pop;
        rewardAnimator.playSounds = false;
    }

    private void OnEnable()
    {
        claims = rewards = null;
        pending = false;
        request++;
        account = TetraServer.AccountId;
        nextRequest = 0;
        ProgressManager.OnTrophyChanged += Render;
        AnalyticsManager.Track("trophy_path", new { schema_v = 2, action = "view", result = "observed" });
        FooterMenu.TabChanged += RefreshRewardMotion;
        FooterMenu.FooterVisibilityChanged += RefreshRewardMotion;
        Render(ProgressManager.Trophy);
    }

    private void OnDisable()
    {
        ProgressManager.OnTrophyChanged -= Render;
        FooterMenu.TabChanged -= RefreshRewardMotion;
        FooterMenu.FooterVisibilityChanged -= RefreshRewardMotion;
        StopRewardMotion();
        closingReward = false;
        visibleMilestone = 0;
        rewardInstance.gameObject.SetActive(false);
    }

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
        if (closingReward && !rewardInstance.gameObject.activeSelf)
        {
            closingReward = false;
            visibleMilestone = 0;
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
        rewardButton.interactable = false;
        if (closingReward || !isActiveAndEnabled) return;

        int nextReward = 0;
        if (current < Goal && claims != null && rewards != null)
        {
            for (int milestone = Step; milestone < Goal; milestone += Step)
            {
                string key = milestone.ToString();
                int amount = (int?)rewards[key] ?? 0;
                if (amount <= 0 || (bool?)claims[key] == true) continue;
                nextReward = milestone;
                break;
            }
            int lastCoin = Goal - Step;
            if (nextReward == 0 && current >= lastCoin && (bool?)claims[lastCoin.ToString()] == true)
                nextReward = Goal;
        }

        // Keep the old amount visible until the exit animation finishes.
        if (visibleMilestone != 0 && visibleMilestone != nextReward)
        {
            StopRewardMotion();
            closingReward = true;
            rewardAnimator.ClosePanel();
            return;
        }
        if (nextReward == 0) return;

        visibleMilestone = nextReward;
        bool showChest = nextReward == Goal;
        chestPreview.SetActive(showChest);
        rewardIcon.gameObject.SetActive(!showChest);
        rewardAmount.gameObject.SetActive(!showChest);
        if (!showChest) rewardAmount.text = rewards[nextReward.ToString()].ToString();

        bool canClaim = !showChest && current >= nextReward && !pending && !ProgressManager.IsPalaceUnlocked;
        rewardButton.interactable = canClaim;
        rewardBackground.color = rewardFrame.color = canClaim ? ReadyColor : Color.white;
        rewardInstance.gameObject.SetActive(true);
        RefreshRewardMotion();
    }

    private void RefreshRewardMotion()
    {
        var footer = FooterMenu.Instance;
        if (!rewardButton.interactable || !footer || !footer.IsHomePageVisible)
        {
            StopRewardMotion();
            return;
        }
        if (bobTweenId.HasValue) return;

        restingY = rewardInstance.anchoredPosition.y;
        bobTweenId = LeanTween.moveY(rewardInstance, restingY + 4f, 0.8f)
            .setEase(LeanTweenType.easeInOutSine).setLoopPingPong().id;
    }

    private void StopRewardMotion()
    {
        if (!bobTweenId.HasValue) return;
        LeanTween.cancel(bobTweenId.Value);
        bobTweenId = null;
        var position = rewardInstance.anchoredPosition;
        position.y = restingY;
        rewardInstance.anchoredPosition = position;
    }

    private void Claim()
    {
        if (visibleMilestone == 0 || visibleMilestone >= Goal || !rewardButton.interactable || !TetraServer.IsOnline ||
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
            if (milestone > 0)
                AnalyticsManager.Track("trophy_path", new { schema_v = 2, action = "claim",
                    milestone, result = granted > 0 ? "success" : "unknown" });
            if (milestone > 0 && granted > 0 && CurrencyVFXManager.Instance)
                CurrencyVFXManager.Instance.PlayCurrencyVFX(rewardPosition, granted,
                    CurrencyVFXManager.CurrencyType.Coin, CurrencyVFXManager.AnimStyle.Fountain);
        }, args);
    }
}
