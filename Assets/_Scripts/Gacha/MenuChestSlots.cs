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
    }

    [SerializeField] private SlotView[] slots;
    [SerializeField] private Sprite wooden, silver, golden, magical;
    private JArray snapshot;
    private float nextTick, nextRefresh;
    private bool refreshing;
    private string lastError;
    private long loggedRevision = -1;

    private void Awake()
    {
        foreach (var view in slots)
        {
            var root = view.chest.transform.parent.gameObject;
            var button = root.GetComponent<Button>() ?? root.AddComponent<Button>();
            button.targetGraphic = root.GetComponent<Image>();
            button.onClick = new Button.ButtonClickedEvent();
            SlotView captured = view;
            button.onClick.AddListener(() =>
            {
                int index = Array.IndexOf(slots, captured);
                var chest = ChestAt(index);
                if (chest != null) GetComponent<MenuChestFlow>().Show((string)chest["ChestId"], captured.chest.sprite);
            });
        }
    }

    private void OnEnable()
    {
        GachaService.StateChanged += RenderState;
        RenderState();
        Refresh();
    }

    private void OnDisable() { GachaService.StateChanged -= RenderState; }

    private void OnApplicationFocus(bool focused)
    {
        if (focused && isActiveAndEnabled) Refresh();
    }

    private void Update()
    {
        if (Time.unscaledTime >= nextTick)
        {
            nextTick = Time.unscaledTime + 1f;
            RenderTimers();
        }
        // Also catches settlement completed just after returning from the match.
        if (Time.unscaledTime >= nextRefresh) Refresh();
    }

    private void Refresh()
    {
        nextRefresh = Time.unscaledTime + 20f;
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
            var lastMatch = state["LastMatch"] as JObject;
            Debug.Log($"[Gacha] Menu state: revision={revision}, chests={occupied}/4, cycle={state["CycleIndex"]}, lastMatchMode={lastMatch?["Mode"]}, winner={lastMatch?["IsWinner"]}, goldenPassHands={state["GoldenPath"]?["HandsWon"]}");
        }, error =>
        {
            refreshing = false;
            if (lastError == error) return;
            lastError = error;
            Debug.LogWarning($"[Gacha] Menu chest refresh failed: {error}. Check the running server's GachaInventory code and match settlement hooks.");
        });
    }

    private void RenderState()
    {
        snapshot = GachaService.StateSnapshot?["Slots"] as JArray;
        for (int i = 0; i < slots.Length; i++)
        {
            SlotView view = slots[i];
            JObject chest = ChestAt(i);
            Sprite icon = Icon((string)chest?["ChestType"]);
            view.chest.gameObject.SetActive(chest != null && icon != null);
            view.chest.sprite = icon;
            view.chest.preserveAspect = true;
            // All four slots are available; the reference scene's locks are mockups.
            if (view.lockedPanel) view.lockedPanel.SetActive(false);
            if (view.timerBackground) view.timerBackground.SetActive(chest != null);
            view.time.gameObject.SetActive(chest != null);
        }
        RenderTimers();
    }

    private JObject ChestAt(int index)
    { return snapshot != null && index < snapshot.Count ? snapshot[index] as JObject : null; }

    private Sprite Icon(string type)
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

    private void RenderTimers()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            JObject chest = ChestAt(i);
            if (chest == null) continue;
            long ready = (long?)chest["ReadyUtcTicks"] ?? 0;
            long started = (long?)chest["StartedUtcTicks"] ?? 0;
            if (started == 0)
            {
                slots[i].time.text = "شروع نشده";
                continue;
            }
            long seconds = Math.Max(0, (long)Math.Ceiling((ready - GachaService.EstimatedServerUtcTicks) / (double)TimeSpan.TicksPerSecond));
            slots[i].time.text = seconds == 0 ? "آماده" : string.Format("{0:00}:{1:00}:{2:00}", seconds / 3600, seconds / 60 % 60, seconds % 60);
        }
    }
}
