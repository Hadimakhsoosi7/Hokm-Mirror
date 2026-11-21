using System;
using System.Collections.Generic;
using System.Globalization;
using Tetra;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ChatStickerPicker : MonoBehaviour
{
    public RectTransform Content, PackBar;
    public Button ItemTemplate, RecentButton;
    public Button[] PackTabs;
    public ChatKeyboardSectionList SectionList;
    public TMP_Text Status;
    private ChatComposerView owner;
    private StickerDatabase database;
    private List<Button>[] cells;
    private string[] cellSignatures;
    private bool initialized, sending;
    private string buying;
    private float nextRefresh, sendingSince;
    private int sendSequence;
    private const string RecentKey = "Hokm_RecentStickers";

    public void Initialize(ChatComposerView composer, TMP_Text _)
    {
        owner = composer;
        database = ChatStickerCatalog.Instance != null ? ChatStickerCatalog.Instance.Database : null;
        ItemTemplate.onClick.RemoveAllListeners();
        ItemTemplate.gameObject.SetActive(false);
        cells = new List<Button>[SectionList.Sections.Length];
        cellSignatures = new string[SectionList.Sections.Length];
        for (int i = 0; i < cells.Length; i++)
        {
            cells[i] = new List<Button>();
            foreach (var button in SectionList.Sections[i].Grid.GetComponentsInChildren<Button>(true))
                if (button != ItemTemplate) cells[i].Add(button);
        }
        RecentButton.onClick.AddListener(() => SectionList.JumpTo(0));
        if (database != null && database.staticPacks != null)
        {
            for (int i = 0; i < database.staticPacks.Length; i++)
            {
                var pack = database.staticPacks[i]; int index = i + 1;
                PackTabs[i].onClick.AddListener(() => SectionList.JumpTo(index));
                // A designer-assigned pack icon always takes precedence.
                var icon = PackTabs[i].transform.Find("PackImage").GetComponent<Image>();
                if (icon.sprite == null && pack.stickers.Length > 0) ShowImage(PackTabs[i], pack.stickers[0].id);
                var section = SectionList.Sections[index];
                section.Heading.text = pack.packName;
                section.BuyButton.onClick.AddListener(() => BuyPack(pack));
                section.PremiumButton.onClick.AddListener(OpenPremium);
            }
        }
        SectionList.Sections[0].Heading.text = "استیکرهای اخیر";
        SectionList.SelectionChanged += SelectedSection;
        initialized = true;
        SectionList.Initialize();
        Refresh();
        SelectedSection(0);
    }

    private void OpenPremium()
    {
        var panel = FriendlyMatchUIManager.Instance != null ? FriendlyMatchUIManager.Instance.goldenPathPanel : null;
        if (panel != null) { panel.SetActive(true); panel.transform.SetAsLastSibling(); }
        else Status.text = "پنجرهٔ خرید اشتراک در دسترس نیست.";
    }

    public void Reveal() { if (initialized) Refresh(); }
    private void JumpToPack(string id)
    {
        if (database == null) return;
        for (int i = 0; i < database.staticPacks.Length; i++)
            if (database.staticPacks[i].packId == id) { SectionList.JumpTo(i + 1); return; }
    }
    private void SelectedSection(int index)
    {
        SetSelected(RecentButton, index == 0);
        for (int i = 0; i < PackTabs.Length; i++) SetSelected(PackTabs[i], index == i + 1);
    }
    private static void SetSelected(Button button, bool selected)
    {
        var underline = button.transform.Find("Selected");
        if (underline != null) underline.gameObject.SetActive(selected);
    }
    private void Update()
    {
        if (!initialized || owner == null || !owner.EmojiKeyboardOpen) return;
        if (sending && Time.unscaledTime - sendingSince >= 12)
        { sending = false; Status.text = "وضعیت ارسال نامشخص است؛ پیش از تکرار، چت را بررسی کنید."; }
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 1;
        Refresh();
    }
    private void Refresh()
    {
        if (!initialized) return;
        var position = SectionList.Capture();
        bool layoutChanged = false;
        var recentIds = new List<int>();
        foreach (string value in PlayerPrefs.GetString(RecentKey, "").Split(','))
            if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int id) &&
                ChatStickerCatalog.CanSend(id) && !recentIds.Contains(id)) recentIds.Add(id);
        layoutChanged |= UpdateCells(0, recentIds, true);
        SectionList.Sections[0].Empty.text = database == null ? "اطلاعات استیکرها در دسترس نیست." : "استیکر اخیری ندارید؛ بسته‌ها را در ادامه ببینید.";
        if (database != null)
        for (int i = 0; i < database.staticPacks.Length; i++)
        {
            var pack = database.staticPacks[i];
            var section = SectionList.Sections[i + 1];
            bool active = QuickChatManager.IsPackActive(pack.packId, pack.isPremium);
            layoutChanged |= section.PurchasePanel.activeSelf != !active;
            section.PurchasePanel.SetActive(!active);
            section.Subtitle.text = active ? (QuickChatManager.IsUserPremium() ? "فعال با اشتراک طلایی" :
                "اعتبار باقی‌مانده: " + QuickChatManager.GetRemainingTimeMinimal(pack.packId)
                    .Replace("d", " روز").Replace("h", " ساعت").Replace("m", " دقیقه")) : "برای ارسال استیکر، این بسته را فعال کنید.";
            section.PurchaseDescription.text = "فعال‌سازی یک‌ماههٔ بستهٔ «" + pack.packName + "»";
            section.Price.text = pack.costCoins > 0 ? pack.costCoins + " سکه" : pack.costCash + " اسکناس";
            section.BuyButton.interactable = QuickChatManager.IsLoaded && buying == null &&
                !QuickChatManager.IsPurchasePending(pack.packId) && TetraServer.IsConnected;
            section.PremiumButton.interactable = buying == null;
            if (!active && !QuickChatManager.IsLoaded)
                section.Subtitle.text = QuickChatManager.IsLoading
                    ? "در حال دریافت وضعیت پک‌ها…" : "وضعیت پک‌ها دریافت نشد. دوباره وارد بازی شوید.";
            var ids = new List<int>();
            foreach (var sticker in pack.stickers)
                if (ChatStickerCatalog.TryGet(sticker.id, out _, out _, out _)) ids.Add(sticker.id);
            layoutChanged |= UpdateCells(i + 1, ids, active);
        }
        if (layoutChanged) { SectionList.Rebuild(); SectionList.Restore(position); }
    }
    private bool UpdateCells(int sectionIndex, List<int> ids, bool active)
    {
        string signature = string.Join(",", ids) + ":" + active + ":" + sending;
        if (signature == cellSignatures[sectionIndex]) return false;
        cellSignatures[sectionIndex] = signature;
        var section = SectionList.Sections[sectionIndex];
        section.Empty.gameObject.SetActive(ids.Count == 0);
        var buttons = cells[sectionIndex];
        for (int i = 0; i < ids.Count; i++)
        {
            if (i == buttons.Count) buttons.Add(Instantiate(ItemTemplate, section.Grid.transform, false));
            var button = buttons[i]; int id = ids[i];
            button.gameObject.SetActive(true);
            button.interactable = active && !sending;
            var locked = button.transform.Find("Locked");
            if (locked != null) locked.gameObject.SetActive(!active);
            ShowImage(button, id);
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => Send(id));
        }
        for (int i = ids.Count; i < buttons.Count; i++) buttons[i].gameObject.SetActive(false);
        return true;
    }
    private static void ShowImage(Button button, int id)
    {
        var target = button.transform.Find("StickerImage") ?? button.transform.Find("PackImage");
        var image = target.GetComponent<Image>();
        if (ChatStickerCatalog.TryGetSprite(id, out var sprite)) image.sprite = sprite;
        image.preserveAspect = true;
    }
    private void Send(int id)
    {
        if (sending) return;
        if (!ChatStickerCatalog.CanSend(id))
        {
            if (ChatStickerCatalog.TryGet(id, out var pack, out _, out _)) JumpToPack(pack.packId);
            Status.text = "اعتبار بسته تمام شده؛ برای ارسال، آن را دوباره فعال کنید.";
            return;
        }
        if (!ChatPhoneAccess.RequestSendPermission()) return;
        sending = true; sendingSince = Time.unscaledTime;
        int sequence = ++sendSequence;
        Refresh();
        owner.SendSticker(ChatStickerMessage.Create(id), success => {
            if (this == null) return;
            if (sequence != sendSequence) { if (success) AddRecent(id); return; }
            sending = false;
            if (success)
            {
                AddRecent(id);
                Status.text = "";
            }
            else Status.text = "استیکر ارسال نشد؛ اتصال و اعتبار بسته را بررسی کنید.";
            Refresh();
        });
    }

    private static void AddRecent(int id)
    {
        string value = id.ToString(CultureInfo.InvariantCulture);
        var ids = new List<string>(PlayerPrefs.GetString(RecentKey, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
        ids.RemoveAll(item => item == value); ids.Insert(0, value);
        if (ids.Count > 12) ids.RemoveRange(12, ids.Count - 12);
        PlayerPrefs.SetString(RecentKey, string.Join(",", ids)); PlayerPrefs.Save();
    }

    private void BuyPack(StickerDatabase.StaticStickerPack pack)
    {
        if (buying != null || !TetraServer.IsConnected || QuickChatManager.IsPurchasePending(pack.packId)) return;
        if (QuickChatManager.IsPackActive(pack.packId, pack.isPremium)) { Refresh(); return; }
        if (pack.costCash > CurrencyManager.Cash && NotEnoughCurrencyManager.Instance != null)
        {
            NotEnoughCurrencyManager.Instance.HandleCashShortage(pack.costCash, null);
            return;
        }
        string id = pack.packId;
        buying = id; Status.text = "در حال فعال‌سازی بسته ..."; Refresh();
        QuickChatManager.BuyChatPack(id, () => {
            if (this == null) return;
            buying = null; Status.text = "بسته فعال شد."; Refresh();
        }, error => {
            if (this == null) return;
            buying = null;
            bool cashShortage = error != null &&
                (error.Contains("اسکناس") && (error.Contains("کافی") || error.Contains("ناکافی")) ||
                 error == "InsufficientCash" || error == "Insufficient cash.");
            if (cashShortage && NotEnoughCurrencyManager.Instance != null)
            {
                Status.text = "";
                NotEnoughCurrencyManager.Instance.HandleCashShortage(pack.costCash, null, true);
            }
            else Status.text = error;
            Refresh();
        });
    }
    private void OnDestroy()
    { if (SectionList != null) SectionList.SelectionChanged -= SelectedSection; }
}
