using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Presents a committed receipt with the project's existing chest/card animations.</summary>
public sealed class GachaRewardView : MonoBehaviour
{
    private sealed class Entry { public int Id, Count; }
    private readonly List<Entry> entries = new List<Entry>();
    private ChestAnimationController animationController;
    private Transform cards, card, coins;
    private TMP_Text nameLabel, rarityLabel, subjectLabel;
    private Sprite[] icons;
    private bool finished;
    private int revealedIndex;
    private Transform chestParent;
    private string visibleChest;

    public void Configure(JObject reward, string chestType, Sprite[] itemIcons)
    {
        icons = itemIcons;
        animationController = GetComponent<ChestAnimationController>();
        cards = transform.Find("CardsParent");
        card = cards.Find("ChestCard_IMG");
        coins = cards.Find("CoinBarIMG");
        nameLabel = cards.Find("ItemName").GetComponent<TMP_Text>();
        rarityLabel = cards.Find("ItemRarety").GetComponent<TMP_Text>();
        subjectLabel = cards.Find("ItemSubject").GetComponent<TMP_Text>();
        int coinCount = (int?)reward["Coin"] ?? 0;
        if (coinCount > 0) entries.Add(new Entry { Id = 0, Count = coinCount });
        foreach (var property in ((JObject)reward["Cards"]).Properties())
            if ((int)property.Value > 0) entries.Add(new Entry { Id = int.Parse(property.Name), Count = (int)property.Value });

        chestParent = transform.Find("GoldChestParent");
        var names = new Dictionary<string, string> {
            { "Wooden", "WoodenChest" }, { "Silver", "SilverChest" }, { "Golden", "GoldeChest" },
            { "Magical", "MagicalChest" }, { "ShopGiant", "GiantChest" },
            { "ShopLegendary", "AfsaneiChest" }, { "ShopRoyal", "ShahaneChest" }
        };
        visibleChest = names.ContainsKey(chestType) ? names[chestType] : "GoldeChest";
        foreach (string name in names.Values) chestParent.Find(name).gameObject.SetActive(names.ContainsKey(chestType) && names[chestType] == name);
        var ribbon = chestParent.Find("Ribbon/RibbonTXT").GetComponent<TMP_Text>();
        ribbon.text = MenuChestFlow.Title(chestType);
        // Sample reward rows are replaced with real receipt entries.
        foreach (Transform child in cards.Find("CardsCollectedParent")) child.gameObject.SetActive(false);
        cards.Find("HandSlider").gameObject.SetActive(false);
        animationController.RewardRevealed += Reveal;
        animationController.SequenceFinished += Finished;
        animationController.ConfigureRewards(entries.Count);
        var button = transform.Find("Button").GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(() =>
        {
            if (finished) { Destroy(gameObject); return; }
            animationController.OnChestButtonPressed();
        });
        // Fit to the same full-screen parent canvas as the original popup.
        var rect = (RectTransform)transform;
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
        Reveal(0);
    }

    private void Reveal(int index)
    {
        if (index < 0 || index >= entries.Count) return;
        revealedIndex = index;
        Entry entry = entries[index];
        card.gameObject.SetActive(entry.Id != 0);
        coins.gameObject.SetActive(entry.Id == 0);
        cards.Find("HandSlider").gameObject.SetActive(false);
        subjectLabel.text = $"{index + 1} از {entries.Count}";
        if (entry.Id == 0)
        {
            coins.GetComponentInChildren<TMP_Text>(true).text = entry.Count.ToString();
            nameLabel.text = "سکه";
            rarityLabel.text = "جایزهٔ صندوق";
            return;
        }
        JObject catalogItem = (GachaService.CatalogSnapshot?["Items"] as JArray)?.OfType<JObject>()
            .FirstOrDefault(item => (int)item["ItemId"] == entry.Id);
        nameLabel.text = (string)catalogItem?["Title"] ?? "آیتم " + entry.Id;
        string rarity = (string)catalogItem?["Rarity"];
        rarityLabel.text = rarity == "Legendary" ? "افسانه‌ای" : rarity == "Epic" ? "حماسی" : rarity == "Rare" ? "کمیاب" : "معمولی";
        card.GetComponentInChildren<TMP_Text>(true).text = "×" + entry.Count;
        foreach (Transform child in card)
            if (child.name.StartsWith("CardSubjectIMG")) child.gameObject.SetActive(child.name == "CardSubjectIMG");
        Image image = card.Find("CardSubjectIMG").GetComponent<Image>();
        image.sprite = entry.Id <= icons.Length ? icons[entry.Id - 1] : null;
        image.enabled = image.sprite != null;
        image.preserveAspect = true;
    }

    private void Finished()
    {
        finished = true;
        nameLabel.text = "جایزه‌ها دریافت شدند";
        rarityLabel.text = "برای بستن بزن";
        subjectLabel.text = "";
        card.gameObject.SetActive(false);
        coins.gameObject.SetActive(false);
        TMP_Text summary = Instantiate(nameLabel, transform);
        summary.name = "ConfirmedRewardSummary";
        summary.gameObject.SetActive(true);
        summary.color = Color.white;
        summary.raycastTarget = false;
        summary.enableAutoSizing = true;
        summary.fontSizeMin = 18;
        summary.fontSizeMax = 42;
        summary.rectTransform.anchorMin = new Vector2(0.12f, 0.2f);
        summary.rectTransform.anchorMax = new Vector2(0.88f, 0.75f);
        summary.rectTransform.offsetMin = summary.rectTransform.offsetMax = Vector2.zero;
        summary.text = "جایزه‌ها دریافت شدند\n";
        var items = GachaService.CatalogSnapshot?["Items"] as JArray;
        foreach (var entry in entries)
        {
            var item = items?.OfType<JObject>().FirstOrDefault(i => (int)i["ItemId"] == entry.Id);
            summary.text += (entry.Id == 0 ? "سکه" : (string)item?["Title"] ?? "آیتم " + entry.Id) + " × " + entry.Count + "\n";
        }
        summary.text += "\nبرای بستن بزن";
    }

    private void LateUpdate()
    {
        // The sample clips keyframe active states of placeholder rewards.
        // Keep their motion, but never show those hardcoded reward rows.
        if (!cards) return;
        cards.Find("CardsCollectedParent").gameObject.SetActive(false);
        cards.Find("HandSlider").gameObject.SetActive(false);
        foreach (Transform child in chestParent)
            if (child.name.EndsWith("Chest")) child.gameObject.SetActive(child.name == visibleChest);
        if (finished)
        {
            nameLabel.gameObject.SetActive(true);
            rarityLabel.gameObject.SetActive(true);
            card.gameObject.SetActive(false);
            coins.gameObject.SetActive(false);
        }
        else if (entries.Count > 0)
        {
            card.gameObject.SetActive(entries[revealedIndex].Id != 0);
            coins.gameObject.SetActive(entries[revealedIndex].Id == 0);
        }
    }

    private void OnDestroy()
    {
        if (!animationController) return;
        animationController.RewardRevealed -= Reveal;
        animationController.SequenceFinished -= Finished;
    }
}
