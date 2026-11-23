using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using RTLTMPro;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class GachaShopPanel : MonoBehaviour
{
    [SerializeField] private MenuChestFlow rewardView;

    private static readonly string[] Offers = { "ShopGiant", "ShopLegendary", "ShopRoyal" };
    private readonly Button[] buttons = new Button[3];
    private readonly TMP_Text[] labels = new TMP_Text[3];
    private GameObject popup;
    private TMP_Text status;
    private TMP_Text actionLabel;
    private Button action;
    private TMP_FontAsset font;
    private string selection;
    private bool buying;

    private void Awake()
    {
        if (!ProgressManager.UsesAccountProgression) { enabled = false; return; }
        font = GetComponentInChildren<TMP_Text>(true)?.font;
        var launcher = CreateButton(transform, "صندوق‌های فروشگاه", Open, out _);
        var rect = (RectTransform)launcher.transform;
        rect.anchorMin = new Vector2(0, .5f);
        rect.anchorMax = new Vector2(.34f, .5f);
        rect.offsetMin = new Vector2(15, -42);
        rect.offsetMax = new Vector2(0, 42);
    }

    private void OnEnable()
    {
        GachaService.StateChanged += Render;
        GachaService.CatalogChanged += Render;
    }

    private void OnDisable()
    {
        GachaService.StateChanged -= Render;
        GachaService.CatalogChanged -= Render;
        if (popup) popup.SetActive(false);
    }

    private void OnDestroy()
    {
        if (popup) Destroy(popup);
    }

    private void Open()
    {
        var canvas = GetComponentInParent<Canvas>();
        if (!canvas) return;
        if (!popup) Build(canvas.rootCanvas.transform);
        selection = null;
        status.text = "";
        popup.SetActive(true);
        popup.transform.SetAsLastSibling();
        Render();
        if (ProgressManager.CurrentLevel < ProgressManager.PalaceLevel || !Tetra.TetraServer.IsOnline) return;
        GachaService.Refresh(null, ShowError);
        GachaService.LoadCatalog(null, ShowError);
    }

    private void Build(Transform parent)
    {
        var shade = CreateRect(parent, "GachaShop");
        Stretch(shade, Vector2.zero, Vector2.zero);
        shade.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .78f);
        popup = shade.gameObject;
        var body = CreateRect(shade, "Offers");
        body.anchorMin = new Vector2(.08f, .2f);
        body.anchorMax = new Vector2(.92f, .8f);
        body.offsetMin = body.offsetMax = Vector2.zero;
        body.gameObject.AddComponent<Image>().color = new Color(.07f, .13f, .2f);
        var layout = body.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(25, 25, 25, 25);
        layout.spacing = 12;
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = true;
        CreateLabel(body, "صندوق‌های فروشگاه", 40);
        for (int i = 0; i < Offers.Length; i++)
        {
            string offer = Offers[i];
            buttons[i] = CreateButton(body, MenuChestFlow.Title(offer), () =>
            {
                selection = offer;
                status.text = "";
                Render();
            }, out labels[i]);
        }
        status = CreateLabel(body, "", 32);
        action = CreateButton(body, "تأیید خرید", Buy, out actionLabel);
        CreateButton(body, "بستن", () => { if (!buying) popup.SetActive(false); }, out _);
    }

    private void Render()
    {
        if (!popup || !popup.activeSelf) return;
        bool unlocked = ProgressManager.CurrentLevel >= ProgressManager.PalaceLevel;
        var catalog = GachaService.CatalogSnapshot?["Chests"] as JArray;
        for (int i = 0; i < Offers.Length; i++)
        {
            string offer = Offers[i];
            var chest = catalog?.OfType<JObject>().FirstOrDefault(c => (string)c["Name"] == offer);
            int cost = (int?)chest?["CashCost"] ?? 0;
            int level = ProgressManager.CurrentLevel;
            var row = (chest?["Rows"] as JArray)?.OfType<JObject>()
                .LastOrDefault(r => ((int?)r["AccountLevel"] ?? int.MaxValue) <= level);
            int cards = (int?)row?["totalCards"] ?? 0;
            labels[i].text = MenuChestFlow.Title(offer) + (cost > 0 && cards > 0 ? $"   {cost} اسکناس · {cards} کارت" : "");
            buttons[i].interactable = unlocked && !buying && (cost > 0 || GachaService.HasPendingChestPurchase(offer));
        }
        if (!unlocked) status.text = "فروشگاه صندوق در سطح ۴ حساب باز می‌شود.";
        var selected = catalog?.OfType<JObject>().FirstOrDefault(c => (string)c["Name"] == selection);
        int selectedCost = (int?)selected?["CashCost"] ?? 0;
        bool retry = selection != null && GachaService.HasPendingChestPurchase(selection);
        actionLabel.text = retry ? "بررسی خرید قبلی" : selectedCost > 0 ? $"تأیید خرید با {selectedCost} اسکناس" : "تأیید خرید";
        action.interactable = unlocked && !buying && !GachaService.IsBusy && (retry || selectedCost > 0 && GachaService.IsReady && !GachaService.HasPendingOperation);
    }

    private void Buy()
    {
        string offer = selection;
        if (offer == null || buying) return;
        int cost = (int?)(GachaService.CatalogSnapshot?["Chests"] as JArray)?.OfType<JObject>()
            .FirstOrDefault(c => (string)c["Name"] == offer)?["CashCost"] ?? 0;
        bool retry = GachaService.HasPendingChestPurchase(offer);
        if (!retry && cost <= 0) return;
        buying = true;
        status.text = "";
        Render();
        void Complete(JObject receipt)
        {
            buying = false;
            if (!this) return;
            var result = receipt["Result"] as JObject ?? receipt;
            if (result["Reward"] is JObject reward)
            {
                popup.SetActive(false);
                if (rewardView) rewardView.ShowPurchasedReward(reward, offer);
            }
            else ShowError("InvalidGachaResponse");
        }
        if (retry) GachaService.RetryPending(Complete, ShowError);
        else GachaService.BuyChest(offer, cost, Complete, ShowError);
    }

    private void ShowError(string code)
    {
        buying = false;
        if (!this || !popup || !popup.activeSelf) return;
        status.text = code switch
        {
            "InsufficientCash" => "اسکناس کافی نیست.",
            "GachaLocked" or "OfferLocked" => "فروشگاه صندوق هنوز در دسترس نیست.",
            "PriceChanged" => "قیمت عوض شد. دوباره بررسی کن.",
            "GachaTimeout" or "GachaTransportError" => "ارتباط قطع شد. خرید قبلی را بررسی کن.",
            _ => "خرید انجام نشد."
        };
        if (code == "PriceChanged") GachaService.LoadCatalog();
        Render();
    }

    private static RectTransform CreateRect(Transform parent, string name)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.gameObject.layer = parent.gameObject.layer;
        return rect;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = min;
        rect.offsetMax = max;
    }

    private TMP_Text CreateLabel(Transform parent, string text, int size)
    {
        var label = CreateRect(parent, "Label").gameObject.AddComponent<RTLTextMeshPro>();
        if (font) label.font = font;
        label.text = text;
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.fontSizeMin = 18;
        label.fontSizeMax = size;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return label;
    }

    private Button CreateButton(Transform parent, string text, Action click, out TMP_Text label)
    {
        var rect = CreateRect(parent, "Button");
        var image = rect.gameObject.AddComponent<Image>();
        image.color = new Color(.13f, .29f, .43f);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => click());
        label = CreateLabel(rect, text, 33);
        Stretch(label.rectTransform, new Vector2(8, 4), new Vector2(-8, -4));
        return button;
    }
}
