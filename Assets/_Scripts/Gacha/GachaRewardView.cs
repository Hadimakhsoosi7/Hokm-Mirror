using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Presents a committed receipt with the project's existing chest/card animations.</summary>
public sealed class GachaRewardView : MonoBehaviour
{
    [SerializeField] private PalaceCardArt cardArt;

    private sealed class Entry { public int Id, Count; public bool IsNew; }
    private readonly List<Entry> entries = new List<Entry>();
    private ChestAnimationController animationController;
    private Transform cards, card, coins, newWordLabel;
    private TMP_Text nameLabel, rarityLabel, subjectLabel;
    private Sprite[] icons;
    private Sprite coinIcon;
    private JArray catalogItems;
    private bool summaryVisible;
    private Transform collected;
    private bool finished;
    private int revealedIndex = -1;
    private Transform chestParent;
    private string visibleChest;
    private bool openImmediately;
    private bool openingStarted;
    private bool useRarityCardArt;
    private Sprite defaultCardImage;
    private Button advanceButton, tutorialContinue;
    private bool dismissing;
    internal RectTransform TutorialTarget => finished && tutorialContinue && tutorialContinue.interactable
        ? tutorialContinue.transform as RectTransform : null;

    public void Configure(JObject reward, string chestType, Sprite[] itemIcons, Sprite rewardCoinIcon,
        bool openImmediately, bool useRarityCardArt, PalaceCardsManagerVFX palaceCardsVfx, JObject tutorial = null)
    {
        this.openImmediately = openImmediately;
        this.useRarityCardArt = useRarityCardArt;
        icons = itemIcons;
        coinIcon = rewardCoinIcon;
        catalogItems = GachaService.CatalogSnapshot?["Items"] as JArray;
        animationController = GetComponent<ChestAnimationController>();
        cards = transform.Find("CardsParent");
        newWordLabel = cards.Find("NewWordTXT");
        if (newWordLabel) newWordLabel.gameObject.SetActive(false);
        card = cards.Find("ChestCard_IMG");
        defaultCardImage = card.GetComponent<Image>().sprite;
        coins = cards.Find("CoinBarIMG");
        nameLabel = cards.Find("ItemName").GetComponent<TMP_Text>();
        rarityLabel = cards.Find("ItemRarety").GetComponent<TMP_Text>();
        subjectLabel = cards.Find("ItemSubject").GetComponent<TMP_Text>();
        int tutorialItem = (int?)tutorial?["ItemId"] ?? 0;
        var newItemIds = reward["NewItemIds"] as JArray;
        var rewardCards = (JObject)reward["Cards"];
        if (tutorialItem > 0 && (int?)rewardCards[tutorialItem.ToString()] is int tutorialCards && tutorialCards > 0)
            AddCard(tutorialItem, tutorialCards);
        int coinCount = (int?)reward["Coin"] ?? 0;
        if (tutorialItem == 0 && coinCount > 0) entries.Add(new Entry { Id = 0, Count = coinCount });
        foreach (var property in rewardCards.Properties())
            if ((int)property.Value > 0 && int.Parse(property.Name) != tutorialItem)
                AddCard(int.Parse(property.Name), (int)property.Value);
        if (tutorialItem > 0 && coinCount > 0) entries.Add(new Entry { Id = 0, Count = coinCount });
        if (entries.Count == 0) entries.Add(new Entry { Id = 0, Count = coinCount });

        chestParent = transform.Find("GoldChestParent");
        visibleChest = ChestObjectNames.TryGetValue(chestType, out var name) ? name : "GoldeChest";
        foreach (string chestName in ChestObjectNames.Values)
            chestParent.Find(chestName).gameObject.SetActive(chestName == name);
        var ribbon = chestParent.Find("Ribbon/RibbonTXT").GetComponent<TMP_Text>();
        ribbon.text = MenuChestFlow.Title(chestType);
        // Sample reward rows are replaced with real receipt entries.
        foreach (Transform child in cards.Find("CardsCollectedParent")) child.gameObject.SetActive(false);
        cards.Find("HandSlider").gameObject.SetActive(false);
        animationController.RewardRevealed += Reveal;
        BuildSummary();
        animationController.SummaryStarted += ShowSummary;
        animationController.SequenceFinished += Finished;
        animationController.ConfigureRewards(entries.Count);
        advanceButton = transform.Find("Button").GetComponent<Button>();
        advanceButton.onClick = new Button.ButtonClickedEvent();
        advanceButton.onClick.AddListener(() =>
        {
            if (!animationController.CanAcceptInput)
            {
                UIAudioManager.SuppressAutomaticFeedback();
                return;
            }
            if (finished)
            {
                if (!tutorialContinue) Dismiss(palaceCardsVfx);
                return;
            }
            if (!openingStarted)
            {
                StartCoroutine(OpenAndRevealFirstReward());
                return;
            }
            bool isPlaying = animationController.IsPlaying;
            if (isPlaying || revealedIndex < 0) UIAudioManager.SuppressAutomaticFeedback();
            if (isPlaying || revealedIndex >= 0) animationController.OnChestButtonPressed();
        });
        if (tutorialItem > 0)
        {
            var guide = FooterMenu.Instance ? FooterMenu.Instance.GetComponent<PalaceTutorialGuide>() : null;
            string label = guide ? guide.ContinueLabel : "ادامه";
            tutorialContinue = PalaceTutorialGuide.AddContinueButton(transform, nameLabel, label, () => Dismiss(palaceCardsVfx));
            tutorialContinue.gameObject.SetActive(false);
        }
        // Fit to the same full-screen parent canvas as the original popup.
        var rect = (RectTransform)transform;
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
        card.gameObject.SetActive(false);

        void AddCard(int id, int count)
        {
            bool isNew = newItemIds?.Any(token => token.Type == JTokenType.Integer && (int)token == id) == true;
            entries.Add(new Entry { Id = id, Count = count, IsNew = isNew });
        }
    }

    private void Dismiss(PalaceCardsManagerVFX palaceCardsVfx)
    {
        if (dismissing) return;
        dismissing = true;
        if (palaceCardsVfx)
        {
            palaceCardsVfx.cards = entries.Where(entry => entry.Id > 0)
                .Select(entry => new PalaceCardsManagerVFX.CardVisual
                {
                    cardImage = cardArt ? cardArt.ForRarity((string)CatalogItem(entry.Id)?["Rarity"]) : defaultCardImage,
                    itemIcon = RewardIcon(entry.Id)
                }).ToArray();
            palaceCardsVfx.PlayAnimation();
        }
        Destroy(gameObject);
    }

    private void Start()
    {
        if (openImmediately) StartCoroutine(OpenOnNextFrame());
    }

    private IEnumerator OpenOnNextFrame()
    {
        yield return null;
        if (!openingStarted) yield return OpenAndRevealFirstReward();
    }

    private IEnumerator OpenAndRevealFirstReward()
    {
        openingStarted = true;
        animationController.OnChestButtonPressed();
        while (animationController.IsPlaying || !animationController.CanAcceptInput)
            yield return null;
        animationController.OnChestButtonPressed();
    }

    private static readonly IReadOnlyDictionary<string, string> ChestObjectNames = new Dictionary<string, string>
    {
        { "Wooden", "WoodenChest" }, { "Silver", "SilverChest" }, { "Golden", "GoldeChest" },
        { "Magical", "MagicalChest" }, { "ShopGiant", "GiantChest" },
        { "ShopLegendary", "AfsaneiChest" }, { "ShopRoyal", "ShahaneChest" }
    };

    private JObject CatalogItem(int id)
    {
        return catalogItems?.OfType<JObject>()
            .FirstOrDefault(item => (int)item["ItemId"] == id);
    }

    private static string LocalizedTitle(JToken title, string fallback)
    {
        if (title == null) return fallback;
        if (title.Type == JTokenType.String)
        {
            string value = (string)title;
            if (string.IsNullOrWhiteSpace(value)) return fallback;
            if (!value.TrimStart().StartsWith("{")) return value;
            try { title = JObject.Parse(value); } catch { return fallback; }
        }
        return (string)title["Fa"] ?? (string)title["fa"] ?? (string)title["En"] ?? fallback;
    }

    private void FillCard(Transform target, Entry entry, string rarity)
    {
        Sprite art = entry.Id == 0 ? cardArt?.Resources :
            useRarityCardArt && cardArt ? cardArt.ForRarity(rarity) : null;
        target.GetComponent<Image>().sprite = art ? art : defaultCardImage;
        var amount = target.GetComponentInChildren<TMP_Text>(true);
        amount.gameObject.SetActive(true);
        amount.text = "×" + entry.Count;
        foreach (Transform child in target)
            if (child.name.StartsWith("CardSubjectIMG")) child.gameObject.SetActive(child.name == "CardSubjectIMG");
        Image image = target.Find("CardSubjectIMG").GetComponent<Image>();
        image.sprite = RewardIcon(entry.Id);
        image.enabled = image.sprite != null;
        image.preserveAspect = true;
    }

    private Sprite RewardIcon(int id) => id == 0 ? coinIcon : PalaceUpgradeItem.FindIcon(id) ??
        (icons != null && id > 0 && id <= icons.Length ? icons[id - 1] : null);

    private void Reveal(int index)
    {
        if (index < 0 || index >= entries.Count) return;
        revealedIndex = index;
        Entry entry = entries[index];
        var item = entry.Id > 0 ? CatalogItem(entry.Id) : null;
        string rarity = (string)item?["Rarity"];
        FillCard(card, entry, rarity);
        card.gameObject.SetActive(true);
        coins.gameObject.SetActive(entry.Id == 0);
        if (entry.Id == 0)
        {
            nameLabel.text = "طلا";
            rarityLabel.text = "کارت منابع";
            subjectLabel.text = "سکه های طلای شما";
            UpdateCoinBalance();
            return;
        }
        nameLabel.text = LocalizedTitle(item?["Title"], "آیتم " + entry.Id);
        rarityLabel.text = GachaText.Rarity(rarity);
        subjectLabel.text = "آیتم قصر";
    }

    private void UpdateCoinBalance()
    {
        coins.GetComponentInChildren<TMP_Text>(true).text = CurrencyManager.Coin.ToString();
    }

    private void BuildSummary()
    {
        collected = cards.Find("CardsCollectedParent");
        foreach (Transform child in collected) child.gameObject.SetActive(false);
        var grid = collected.GetComponent<GridLayoutGroup>();
        // Keep the prefab's finish-animation container and fit every receipt card inside it.
        if (grid)
        {
            int columns = Mathf.Min(4, Mathf.Max(1, entries.Count));
            int rows = Mathf.CeilToInt(entries.Count / (float)columns);
            float width = ((RectTransform)collected).rect.width;
            float height = ((RectTransform)collected).rect.height;
            if (width <= 0) width = 948;
            if (height <= 0) height = 762;
            float cellWidth = Mathf.Min(240, width / columns);
            float cellHeight = Mathf.Min(cellWidth * 1.4f, height / Mathf.Max(1, rows));
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = columns;
            grid.cellSize = new Vector2(cellHeight / 1.4f, cellHeight);
        }
        foreach (Entry entry in entries)
        {
            Transform tile = Instantiate(card, collected, false);
            tile.name = "Reward_" + entry.Id;
            var rect = (RectTransform)tile;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
            FillCard(tile, entry, entry.Id > 0 ? (string)CatalogItem(entry.Id)?["Rarity"] : null);
            tile.gameObject.SetActive(true);
        }
        collected.gameObject.SetActive(false);
    }

    private void ShowSummary()
    {
        summaryVisible = true;
        collected.gameObject.SetActive(true);
    }

    private void Finished()
    {
        finished = true;
        if (tutorialContinue)
        {
            tutorialContinue.transform.SetAsLastSibling();
            tutorialContinue.gameObject.SetActive(true);
        }
    }

    private void LateUpdate()
    {
        if (!cards) return;
        bool acceptsInput = animationController.CanAcceptInput;
        advanceButton.interactable = acceptsInput && (!finished || !tutorialContinue);
        if (tutorialContinue) tutorialContinue.interactable = finished && acceptsInput;
        cards.Find("HandSlider").gameObject.SetActive(false);
        foreach (Transform child in chestParent)
            if (child.name.EndsWith("Chest")) child.gameObject.SetActive(child.name == visibleChest);
        collected.gameObject.SetActive(summaryVisible);
        bool showDetails = revealedIndex >= 0 && !summaryVisible;
        nameLabel.gameObject.SetActive(showDetails);
        rarityLabel.gameObject.SetActive(showDetails);
        subjectLabel.gameObject.SetActive(showDetails);
        if (newWordLabel)
            newWordLabel.gameObject.SetActive(showDetails && entries[revealedIndex].Id > 0 && entries[revealedIndex].IsNew);
        card.gameObject.SetActive(showDetails);
        bool showCoins = showDetails && entries[revealedIndex].Id == 0;
        coins.gameObject.SetActive(showCoins);
        if (showCoins) UpdateCoinBalance();
    }

    private void OnDestroy()
    {
        if (!animationController) return;
        animationController.RewardRevealed -= Reveal;
        animationController.SummaryStarted -= ShowSummary;
        animationController.SequenceFinished -= Finished;
    }
}
