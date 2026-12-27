using System;
using Newtonsoft.Json.Linq;
using TMPro;
using Tetra;
using Tetra.Core;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Displays server-owned match chests. Never grants chests or advances the cycle locally.</summary>
public sealed class MenuChestSlots : MonoBehaviour
{
    [Serializable]
    private sealed class SlotView
    {
        public Image chest;
        public TMP_Text time;
        public GameObject timerBackground;
        public GameObject lockedPanel;
        public GameObject emptyIcon;
        public AnimationClip rewardAnimation;
        [NonSerialized] public TMP_FontAsset defaultFont;
        [NonSerialized] public Material defaultMaterial;
        [NonSerialized] public GameObject idleRoot;
        [NonSerialized] public string idleType;
        [NonSerialized] public bool showingReady;
    }

    [SerializeField] private SlotView[] slots;
    [SerializeField] private GameObject trophyNeededPanel;
    [SerializeField] private Animator rewardAnimator;
    [SerializeField] private Sprite wooden, silver, golden, magical;
    [SerializeField] private TMP_FontAsset readyFont;
    [SerializeField] private RuntimeAnimatorController readyIdleController;

    [Header("Empty Slot Feedback")]
    [SerializeField] private GameObject chestSlotsStatus;
    [SerializeField, Min(.1f)] private float emptySlotStatusDuration = 3f;
    private JArray snapshot;
    private float nextTick, nextRefresh;
    private bool refreshing;
    private string lastError;
    private long loggedRevision = -1;
    private float fastRefreshUntil;
    private string deferredMatchChestId;
    private float showTutorialAfter;
    private float hideEmptySlotStatusAt;

    internal RectTransform TutorialTarget
    {
        get
        {
            if (RewardTransitionData.DeferMatchChestAnimation || Time.unscaledTime < showTutorialAfter) return null;
            for (int i = 0; i < slots.Length; i++)
            {
                var chest = ChestAt(i);
                if ((bool?)chest?["FirstChest"] == true && (long?)chest["ReadyUtcTicks"] is long ready &&
                    ready > 0 && ready <= GachaService.EstimatedServerUtcTicks)
                    return slots[i].chest.transform.parent as RectTransform;
            }
            return null;
        }
    }

    private void Awake()
    {
        HideEmptySlotStatus();
        if (rewardAnimator)
        {
            rewardAnimator.keepAnimatorStateOnDisable = true;
            rewardAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
        }
        foreach (var view in slots)
        {
            view.defaultFont = view.time.font;
            view.defaultMaterial = view.time.fontSharedMaterial;
            var root = view.chest.transform.parent.gameObject;
            var button = root.GetComponent<Button>() ?? root.AddComponent<Button>();
            button.targetGraphic = root.GetComponent<Image>();
            button.onClick = new Button.ButtonClickedEvent();
            SlotView captured = view;
            button.onClick.AddListener(() =>
            {
                int index = Array.IndexOf(slots, captured);
                var chest = ChestAt(index);
                if (chest == null)
                {
                    UIAudioManager.SuppressAutomaticFeedback();
                    ShowEmptySlotStatus();
                    return;
                }
                HideEmptySlotStatus();
                var flow = GetComponent<MenuChestFlow>();
                long started = (long?)chest["StartedUtcTicks"] ?? 0, ready = (long?)chest["ReadyUtcTicks"] ?? 0;
                if (started > 0 && ready <= GachaService.EstimatedServerUtcTicks) flow.OpenReady((string)chest["ChestId"], captured.chest.sprite);
                else flow.Show((string)chest["ChestId"], captured.chest.sprite);
            });
        }
    }

    private void OnEnable()
    {
        if (!ProgressManager.UsesAccountProgression)
        {
            RenderState();
            enabled = false;
            return;
        }
        GachaService.StateChanged += RenderState;
        ProgressManager.OnTrophyChanged += TrophyChanged;
        if (HasPendingMatchChest) fastRefreshUntil = Time.unscaledTime + 6f;
        RenderState();
        Refresh();
    }

    private void OnDisable()
    {
        HideEmptySlotStatus();
        GachaService.StateChanged -= RenderState;
        ProgressManager.OnTrophyChanged -= TrophyChanged;
    }

    private void TrophyChanged(int trophy) => RenderState();

    private void OnApplicationFocus(bool focused)
    {
        if (focused && isActiveAndEnabled) Refresh();
    }

    private void Update()
    {
        if (hideEmptySlotStatusAt > 0f && Time.unscaledTime >= hideEmptySlotStatusAt)
            HideEmptySlotStatus();
        if (Time.unscaledTime >= nextTick)
        {
            nextTick = Time.unscaledTime + 1f;
            RenderTimers();
        }
        // Also catches settlement completed just after returning from the match.
        if (Time.unscaledTime >= nextRefresh) Refresh();
    }

    private void ShowEmptySlotStatus()
    {
        if (!isActiveAndEnabled || !chestSlotsStatus) return;
        chestSlotsStatus.SetActive(true);
        hideEmptySlotStatusAt = Time.unscaledTime + Mathf.Max(.1f, emptySlotStatusDuration);
    }

    private void HideEmptySlotStatus()
    {
        hideEmptySlotStatusAt = 0f;
        if (chestSlotsStatus) chestSlotsStatus.SetActive(false);
    }

    private bool? previouslyFull;
    private void Refresh()
    {
        nextRefresh = Time.unscaledTime + (HasPendingMatchChest && Time.unscaledTime < fastRefreshUntil ? .75f : 20f);
        if (refreshing || !TetraServer.IsOnline || GachaService.IsBusy) return;
        refreshing = true;
        GachaService.Refresh(state =>
        {
            refreshing = false;
            lastError = null;
            long revision = (long?)state["Revision"] ?? -1;
            if (revision == loggedRevision) return;
            loggedRevision = revision;
            int occupied = 0;
            var receivedSlots = state["Slots"] as JArray;
            if (receivedSlots != null)
                foreach (var slot in receivedSlots) if (slot is JObject) occupied++;
            if (receivedSlots != null && slots != null && slots.Length > 0)
            {
                bool full = occupied >= slots.Length;
                if (previouslyFull == false && full)
                    AnalyticsManager.Track("chest_interaction", new { schema_v = 2, action = "full", slots = slots.Length });
                previouslyFull = full;
            }
            var lastMatch = state["LastMatch"] as JObject;
            GameLog.Log($"[Gacha] Menu state: revision={revision}, chests={occupied}/4, cycle={state["CycleIndex"]}, lastMatchMode={lastMatch?["Mode"]}, winner={lastMatch?["IsWinner"]}, goldenPassHands={state["GoldenPath"]?["HandsWon"]}");
        }, error =>
        {
            refreshing = false;
            if (lastError == error) return;
            lastError = error;
            GameLog.LogWarning($"[Gacha] Menu chest refresh failed: {error}. Check the running server's GachaInventory code and match settlement hooks.");
        }, skipUnchanged: !HasPendingMatchChest);
    }

    private void RenderState() => RenderSlots();

    internal float RenderSlots()
    {
        // Hide the slot row (not this component's GameObject, so refreshes keep running) until gacha is opened.
        bool palaceUnlocked = ProgressManager.IsPalaceUnlocked;
        bool locked = !palaceUnlocked || GachaService.IsLocked;
        foreach (var view in slots) view.chest.transform.parent.gameObject.SetActive(!locked);
        if (trophyNeededPanel) trophyNeededPanel.SetActive(!palaceUnlocked);
        if (locked)
        {
            HideEmptySlotStatus();
            return 0f;
        }
        var state = GachaService.StateSnapshot;
        snapshot = state?["Slots"] as JArray;
        var match = state?["LastMatch"] as JObject;
        deferredMatchChestId = RewardTransitionData.DeferMatchChestAnimation && IsPendingMatch(match)
            ? (string)(match["Chest"] as JObject)?["ChestId"]
            : null;
        for (int i = 0; i < slots.Length; i++)
        {
            SlotView view = slots[i];
            JObject chest = ChestAt(i);
            // A deferred reward is temporarily hidden, but its slot is already occupied.
            var storedChest = snapshot != null && i < snapshot.Count ? snapshot[i] as JObject : null;
            if (view.emptyIcon) view.emptyIcon.SetActive(storedChest == null);
            Sprite icon = chest == null ? null : GetChestIcon((string)chest["ChestType"]);
            view.chest.gameObject.SetActive(chest != null && icon != null);
            view.chest.sprite = icon;
            view.chest.preserveAspect = true;
            if (view.lockedPanel) view.lockedPanel.SetActive(chest != null && ((long?)chest["StartedUtcTicks"] ?? 0) == 0);
            if (chest == null) SetReady(view, false, null);
            if (view.timerBackground) view.timerBackground.SetActive(chest != null);
            view.time.gameObject.SetActive(chest != null);
        }
        RenderTimers();
        return RewardTransitionData.DeferMatchChestAnimation ? 0f : PlayMatchChestAnimation(match);
    }

    private static bool HasPendingMatchChest =>
        !string.IsNullOrEmpty(RewardTransitionData.MatchChestSessionId) &&
        RewardTransitionData.MatchChestAccountId == TetraServer.AccountId;

    private static bool IsPendingMatch(JObject match) =>
        HasPendingMatchChest && (string)match?["SessionId"] == RewardTransitionData.MatchChestSessionId;

    private float PlayMatchChestAnimation(JObject match)
    {
        if (!IsPendingMatch(match)) return 0f;

        RewardTransitionData.MatchChestSessionId = null;
        if (!(match["Chest"] is JObject earned)) return 0f;
        int index = (int?)earned["Slot"] ?? -1;
        if (index < 0 || index >= slots.Length ||
            (string)ChestAt(index)?["ChestId"] != (string)earned["ChestId"]) return 0f;

        var slot = slots[index];
        if (!slot.chest.sprite || !slot.rewardAnimation || !rewardAnimator) return 0f;
        rewardAnimator.enabled = true;
        rewardAnimator.Play("Base Layer." + slot.rewardAnimation.name, 0, 0f);
        showTutorialAfter = Time.unscaledTime + slot.rewardAnimation.length;
        return slot.rewardAnimation.length;
    }

    private JObject ChestAt(int index)
    {
        var chest = snapshot != null && index < snapshot.Count ? snapshot[index] as JObject : null;
        return deferredMatchChestId != null && (string)chest?["ChestId"] == deferredMatchChestId ? null : chest;
    }

    internal Sprite GetChestIcon(string type)
    {
        switch (type)
        {
            case "Wooden": return wooden;
            case "Silver": return silver;
            case "Golden": return golden;
            case "Magical": return magical;
            default: return null;
        }
    }

    private void SetReady(SlotView view, bool ready, string type)
    {
        if (view.showingReady != ready)
        {
            view.showingReady = ready;
            view.time.font = ready && readyFont ? readyFont : view.defaultFont;
            view.time.fontSharedMaterial = ready && readyFont ? readyFont.material : view.defaultMaterial;
        }
        if (view.idleRoot && view.idleType != type)
        {
            view.idleRoot.SetActive(false);
            Destroy(view.idleRoot);
            view.idleRoot = null;
        }
        if (ready && !view.idleRoot && readyIdleController)
        {
            // The original idle clip animates named sprite children, rather than the slot transform.
            view.idleType = type;
            view.idleRoot = new GameObject("ReadyChestIdle", typeof(RectTransform), typeof(Animator));
            var root = (RectTransform)view.idleRoot.transform;
            root.SetParent(view.chest.transform, false);
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            string childName = type == "Golden" ? "GoldeChest" : type + "Chest";
            var imageObject = new GameObject(childName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rect = (RectTransform)imageObject.transform;
            rect.SetParent(root, false);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            imageObject.layer = view.chest.gameObject.layer;
            view.idleRoot.layer = view.chest.gameObject.layer;
            var image = imageObject.GetComponent<Image>();
            image.sprite = view.chest.sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            var animator = view.idleRoot.GetComponent<Animator>();
            animator.runtimeAnimatorController = readyIdleController;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.Play("IDLEShakingAnimation", 0, 0);
        }
        if (view.idleRoot) view.idleRoot.SetActive(ready);
        view.chest.enabled = !ready || !view.idleRoot;
    }

    private void RenderTimers()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            JObject chest = ChestAt(i);
            if (chest == null) continue;
            long ready = (long?)chest["ReadyUtcTicks"] ?? 0;
            long started = (long?)chest["StartedUtcTicks"] ?? 0;
            bool isReady = started > 0 && ready <= GachaService.EstimatedServerUtcTicks;
            SetReady(slots[i], isReady, (string)chest["ChestType"]);
            if (slots[i].lockedPanel) slots[i].lockedPanel.SetActive(started == 0);
            slots[i].time.gameObject.SetActive(started > 0);
            if (slots[i].timerBackground) slots[i].timerBackground.SetActive(started > 0);
            if (started == 0)
            {
                slots[i].time.text = "";
                continue;
            }
            long seconds = Math.Max(0, (long)Math.Ceiling((ready - GachaService.EstimatedServerUtcTicks) / (double)TimeSpan.TicksPerSecond));
            slots[i].time.text = seconds == 0 ? "بازش کن!" : string.Format("{0:00}:{1:00}:{2:00}", seconds / 3600, seconds / 60 % 60, seconds % 60);
        }
    }
}
