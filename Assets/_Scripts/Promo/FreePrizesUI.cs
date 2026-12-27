using System.Collections.Generic;
using Hokm.UI;
using Newtonsoft.Json.Linq;
using RTLTMPro;
using Tetra;
using UnityEngine;
using UnityEngine.UI;

public sealed class FreePrizesUI : MonoBehaviour
{
    [SerializeField] private Transform root;
    [SerializeField] private GameObject panelPrefab;
    [SerializeField] private DailyRewardUI daily;
    [SerializeField] private ReferralUI referrals;
    [SerializeField] private AccountRecoveryUI registration;
    [SerializeField] private PromoCodePanel gift;

    private sealed class Row
    {
        public Button Button;
        public GameObject Action, Claimed;
        public RTLTextMeshPro Label;
    }

    private readonly Dictionary<string, Row> rows = new();
    private GameObject panel;
    private JObject state;
    private int request;
    private bool busy;
    private float deadline;
    private bool refreshPending;
    private string account;

    private void OnEnable()
    {
        PhoneRecoveryBridge.OnChangeBindStatus += PhoneChanged;
        referrals.InviteeClaimed += ReferralClaimed;
    }

    private void OnDisable()
    {
        PhoneRecoveryBridge.OnChangeBindStatus -= PhoneChanged;
        referrals.InviteeClaimed -= ReferralClaimed;
    }

    private void ReferralClaimed()
    {
        if (state != null) state["ReferralClaimed"] = true;
        if (panel) SetClaimed(rows["ReferralCode"], true);
        if (busy) refreshPending = true;
    }

    private void PhoneChanged(bool linked, string number)
    {
        if (!panel || !panel.activeSelf) return;
        if (busy) refreshPending = true;
        else Request(null);
    }

    public void Open()
    {
        if (!panel) Build();
        AutoPanelAnimator.OpenPopup(panel, true);
        AnalyticsManager.Track("free_prize", new { schema_v = 2, kind = "other", action = "view", result = "observed" });
        if (account != TetraServer.AccountId || !busy)
        {
            account = TetraServer.AccountId;
            state = null;
            SetClaimed(rows["ReferralCode"], false);
            Request(null);
        }
    }

    private void Build()
    {
        panel = Instantiate(panelPrefab, root);
        var body = panel.transform.Find("Panel_BG/SubPanel_BG");
        var cards = body.Find("FeaturedCards");
        cards.Find("GiftCode/ActionBTN").GetComponent<Button>().onClick.AddListener(gift.Open);
        cards.Find("DailyReward/ActionBTN").GetComponent<Button>().onClick.AddListener(daily.Open);
        cards.Find("ReferralFriends/ActionBTN").GetComponent<Button>().onClick.AddListener(referrals.OpenFriendsPanel);
        var content = body.Find("RewardsScrollView").GetComponent<ScrollRect>().content;
        foreach (Transform child in content)
        {
            string key = child.name;
            var button = child.Find("Claimable/ActionBTN").GetComponent<Button>();
            var label = button.transform.Find("ActionTXT").GetComponent<RTLTextMeshPro>();
            rows[key] = new Row
            {
                Button = button, Label = label,
                Action = child.Find("Claimable").gameObject,
                Claimed = child.Find("Claimed").gameObject
            };
            if (key == "ReferralCode") button.onClick.AddListener(referrals.OpenCodePanel);
            else button.onClick.AddListener(() => Click(key));
        }
    }

    private static void SetClaimed(Row row, bool claimed)
    {
        row.Action.SetActive(!claimed);
        row.Claimed.SetActive(claimed);
    }

    private void Render()
    {
        foreach (var pair in rows)
        {
            var key = pair.Key;
            var row = pair.Value;
            if (key == "ReferralCode")
            {
                if (state != null) SetClaimed(row, (bool?)state["ReferralClaimed"] == true);
                continue;
            }
            var data = state?[key];
            SetClaimed(row, (bool?)data?["Claimed"] == true);
            bool enabled = (int?)data?["Coins"] > 0 &&
                (key == "Account" || !string.IsNullOrEmpty((string)data?["Url"]));
            row.Button.interactable = !busy && (state == null || enabled);
            row.Label.text = state == null ? (busy ? "…" : "تلاش مجدد") :
                !enabled ? "به‌زودی" :
                GetActionLabel(key);
        }
    }

    private string GetActionLabel(string key)
    {
        return key switch
        {
            "Account" => (bool?)state["Linked"] == true ? "دریافت" : "اتصال",
            "Instagram" => "فالو کن",
            "Telegram" or "Rubika" => "عضو شو",
            _ => "دریافت"
        };
    }

    private void Click(string key)
    {
        if (busy) return;
        if (state == null || account != TetraServer.AccountId) { Open(); return; }
        if (key == "Account")
        {
            if ((bool?)state["Linked"] != true) { registration.OpenRegistration(); return; }
        }
        else
        {
            string url = (string)state[key]["Url"];
            if (string.IsNullOrEmpty(url)) return;
            Application.OpenURL(url);
        }
        Request(key);
    }

    private void Update()
    {
        if (!busy || Time.realtimeSinceStartup < deadline) return;
        ++request;
        Finish(null);
    }

    private void Request(string key)
    {
        int id = ++request;
        busy = true;
        deadline = Time.realtimeSinceStartup + 20f;
        Render();
        var entity = TetraServer.IsOnline ? TetraServer.EntityManager.GetEntity("FreePrizes", "Manager") : null;
        if (entity == null) { Finish(null); return; }
        entity.RPC(key == null ? "GetFreePrizes" : "ClaimFreePrize", callback =>
        {
            if (!this || id != request) return;
            JObject result = null;
            if (callback.Success && account == TetraServer.AccountId)
            {
                try { result = JObject.Parse(callback.Value); }
                catch (Newtonsoft.Json.JsonException) { }
            }
            if ((string)result?["Status"] != "Success") { Finish(null); return; }
            int amount = (int?)result["CoinsAdded"] ?? 0;
            if (key != null)
                AnalyticsManager.Track("free_prize", new { schema_v = 2, action = "claim",
                    kind = key is "Account" or "Telegram" or "Instagram" or "Rubika" ? key : "other",
                    result = amount > 0 ? "success" : "unknown" });
            if (key != null && amount > 0)
            {
                PlayerEngagementAnalytics.ExpectWallet("free_prize", amount);
                CurrencyManager.Refresh();
                if (panel.activeInHierarchy)
                    PromoCodePanel.Fly(rows[key].Button, amount, 0, () => { });
            }
            Finish(result);
        }, key == null ? System.Array.Empty<object>() : new object[] { key });
    }

    private void Finish(JObject result)
    {
        state = result;
        busy = false;
        Render();
        if (!refreshPending) return;
        refreshPending = false;
        Request(null);
    }
}
