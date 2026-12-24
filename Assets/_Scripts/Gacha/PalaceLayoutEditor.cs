using static PalaceLayoutData;
using System.Collections.Generic;
using AvrinGames.Palace;
using RTLTMPro;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Adapts the inventory and its upgrade buttons to the same board used by the Test scene.
internal sealed class PalaceLayoutEditor
{
    private readonly Dictionary<string, PalaceUpgradeItem> items = new();
    private readonly Dictionary<CanvasGroup, (float alpha, bool raycasts)> inventoryGroups = new();
    private readonly Dictionary<string, Vector2Int> previousCells = new();
    private readonly PalaceInventoryView owner;
    private readonly PalaceController controller;
    private readonly PalaceBoardView board;
    private readonly PalaceInteraction interaction;
    private readonly PalaceFeedback feedback;
    private readonly CanvasGroup overlay;
    private readonly PalaceConfig config;
    private readonly RectTransform template;
    private RectTransform footer;
    private Button back, forward, flip;
    private TMP_Text saveLabel;
    private CanvasGroup moveHint;
    private string remoteJson;
    private int saveAttempt;
    private bool saving;
    private PalaceLayout saved;
    private string key;
    public bool Editing => controller && controller.IsEditMode;

    internal PalaceLayoutEditor(PalaceInventoryView owner, RectTransform room, RectTransform template,
        PalaceController prefab, PalaceUpgradeItem[] inventory)
    {
        this.owner = owner;
        this.template = template;
        controller = Object.Instantiate(prefab, room, false);
        board = controller.GetComponentInChildren<PalaceBoardView>(true);
        interaction = controller.GetComponentInChildren<PalaceInteraction>(true);
        feedback = controller.GetComponent<PalaceFeedback>();
        overlay = controller.gameObject.AddComponent<CanvasGroup>();
        overlay.alpha = 0;
        overlay.blocksRaycasts = false;

        foreach (var item in inventory)
        {
            if (item.transform.parent != room || !Uids.TryGetValue(item.name, out var uid)) continue;
            items.Add(uid, item);
            if (item.clickArea) BindPress(item.clickArea.gameObject, uid);
            if (item.upgradeBadge) BindPress(item.upgradeBadge, uid);
        }

        config = Object.Instantiate(controller.Config);
        config.columns = 18;
        config.rows = 28;
        config.horizontalInset = HorizontalInset;
        config.cellSize = config.roomSize.x * .05f;
        config.roomSize = new Vector2(config.roomSize.x, config.cellSize * 40);
        config.gridOrigin = new Vector2(1, 4) * config.cellSize;
        config.MirrorAboutImageCenter = true;
        config.catalog.Clear();
        config.defaultLayout.RemoveAll(p => !items.ContainsKey(p.uid));
        config.defaultLayout.Sort((a, b) => items[a.uid].transform.GetSiblingIndex()
            .CompareTo(items[b.uid].transform.GetSiblingIndex()));
        foreach (var placement in config.defaultLayout)
        {
            var item = items[placement.uid];
            var rect = (RectTransform)item.transform;
            var def = Object.Instantiate(placement.item);
            previousCells.Add(placement.uid, new Vector2Int(placement.x, placement.y));
            var cells = Floor[placement.uid];
            placement.x = cells.x;
            placement.y = cells.y;
            placement.flip = item.FlipRoot.localScale.x < 0;
            def.width = cells.width;
            def.height = cells.height;
            def.footprintOffset = BaseOffset(placement.uid);
            placement.item = def;
            def.animationType = PalaceAnimationType.None;
            def.sprite = item.itemImage.sprite;
            def.spriteSize = Vector2.Scale(rect.anchorMax - rect.anchorMin, config.roomSize);
            var corner = new Vector2(rect.anchorMin.x, 1 - rect.anchorMax.y);
            def.spriteOffset = Vector2.Scale(corner, config.roomSize) -
                config.FootprintRect(def, placement.x, placement.y).position;
            config.catalog.Add(def);
        }
        controller.ConfigureDraft(config);
        controller.gameObject.SetActive(true);
        controller.EditModeChanged += ShowEditor;
        controller.LayoutChanged += Refresh;
        controller.SelectionChanged += Refresh;
        controller.InputLockChanged += Refresh;
    }

    private void BindPress(GameObject target, string uid)
    {
        var press = target.AddComponent<PalaceLayoutPress>();
        press.editor = this;
        press.uid = uid;
    }

    internal void BeginFromButton()
    {
        if (Editing || !owner.CanArrange || controller.InputLocked) return;
        controller.SetEditMode(true);
        feedback.UiTap();
        ShowMoveHint();
    }

    internal bool Press(string uid, PointerEventData e)
    {
        if (!owner.CanArrange || Editing || !board.GetView(uid)) return false;
        return interaction.Press(e, uid);
    }

    internal float Threshold => config.dragThreshold * Screen.width / 1080f;
    internal void Drag(PointerEventData e) => interaction.OnDrag(e);
    internal void Release(PointerEventData e) => interaction.OnPointerUp(e);
    internal void AbortPress(int? pointerId = null) => interaction.CancelPress(pointerId);

    internal void Load(string account, string jsonFromServer)
    {
        string next = "Palace.Layout.v6." + account;
        if (key == next && (Editing || string.IsNullOrEmpty(jsonFromServer) || remoteJson == jsonFromServer)) return;
        Cancel();
        key = next;
        PalaceLayout loaded = Decode(jsonFromServer);
        remoteJson = loaded != null ? jsonFromServer : null;
        string source = PlayerPrefs.HasKey(key) ? key : "Palace.Layout.v5." + account;
        if (!PlayerPrefs.HasKey(source)) source = "Palace.Layout.v4." + account;
        if (!PlayerPrefs.HasKey(source)) source = "Palace.Layout.v3." + account;
        bool legacy = loaded == null && !PlayerPrefs.HasKey(source);
        if (loaded != null) source = key;
        else
        {
            string json = PlayerPrefs.GetString(legacy ? "Palace.Layout.v2." + account : source, "");
            if (!string.IsNullOrEmpty(json))
            {
                try { loaded = JsonUtility.FromJson<PalaceLayout>(json); }
                catch (System.ArgumentException) { loaded = null; }
            }
        }
        // Only accept coordinates and mirrors. Identity and draw order belong to Menu.
        var layout = config.BuildDefaultLayout();
        if (loaded?.items != null)
            foreach (var item in layout.items)
            {
                var old = loaded.items.Find(p => p != null && p.uid == item.uid);
                if (old == null) continue;
                if (legacy)
                {
                    // Convert the displacement from each original scene anchor, including the four chairs.
                    var origin = previousCells[item.uid];
                    item.x += Mathf.RoundToInt((old.x - origin.x) * (52.666668f / 587f / .05f));
                    item.y += Mathf.RoundToInt((old.y - origin.y) * (.68f / 14 / .025f));
                    item.flip |= old.flip;
                    continue;
                }
                item.x = old.x + (source != key ? Floor[item.uid].x - LegacyFloor[item.uid].x : 0);
                item.y = old.y + (source != key ? Floor[item.uid].y - LegacyFloor[item.uid].y : 0);
                // Preserve the carpet center from v3 (14x14) and v4 (10x10).
                if (source != key && item.uid == "carpet")
                {
                    if (source == "Palace.Layout.v3." + account) item.x += 2;
                    else if (source == "Palace.Layout.v4." + account)
                        item.y = Mathf.Clamp(item.y - 2, 0, config.rows - Floor["carpet"].height);
                }
                item.flip = old.flip;
            }
        controller.RestoreDraft(layout);
        saved = controller.Layout.Clone();
        if (remoteJson != null) PlayerPrefs.SetString(key, JsonUtility.ToJson(saved));
        ApplySaved();
    }

    private void ApplySaved()
    {
        foreach (var pose in saved.items)
        {
            var item = items[pose.uid];
            var rect = (RectTransform)item.transform;
            var bounds = config.SpriteRect(config.GetItem(pose.defId), pose.x, pose.y, pose.flip);
            rect.anchorMin = new Vector2(bounds.xMin / config.roomSize.x, 1 - bounds.yMax / config.roomSize.y);
            rect.anchorMax = new Vector2(bounds.xMax / config.roomSize.x, 1 - bounds.yMin / config.roomSize.y);
            var scale = item.FlipRoot.localScale;
            scale.x = Mathf.Abs(scale.x) * (pose.flip ? -1 : 1);
            item.FlipRoot.localScale = scale;
        }
    }

    internal void InventoryChanged(PalaceUpgradeItem item, bool available)
    {
        if (!Uids.TryGetValue(item.name, out var uid)) return;
        var group = item.GetComponent<CanvasGroup>();
        if (!group) return;
        var cover = item.LockedOverlay;
        if (cover && !cover.sprite)
        {
            // An override leaves the original sprite null, so SetLocked still denies inspection.
            cover.overrideSprite = item.itemImage.sprite;
            cover.color = new Color(.45f, .45f, .45f, 1f);
            cover.gameObject.SetActive(available && !item.itemImage.enabled && cover.overrideSprite);
            if (cover.gameObject.activeSelf) group.blocksRaycasts = true;
        }
        if (!Editing) return;
        var view = board.GetView(uid);
        view.Visual.sprite = item.itemImage.sprite;
        view.Visual.preserveAspect = item.itemImage.preserveAspect;
        view.ShowCover(!item.itemImage.enabled && cover && cover.gameObject.activeSelf ? cover : null);
        float alpha = inventoryGroups.TryGetValue(group, out var original) ? original.alpha : group.alpha;
        inventoryGroups[group] = (alpha, group.blocksRaycasts);
        group.blocksRaycasts = false;
        group.alpha = 0;
    }

    private void ShowEditor()
    {
        if (Editing)
        {
            if (!footer) CreateControls();
            if (saveLabel) saveLabel.text = "ثبت";
            controller.transform.SetAsLastSibling();
            foreach (var item in items.Values) InventoryChanged(item, true);
        }
        else
        {
            if (moveHint)
            {
                LeanTween.cancel(moveHint.gameObject);
                moveHint.gameObject.SetActive(false);
            }
            foreach (var uid in items.Keys) board.GetView(uid)?.ShowCover(null);
            foreach (var pair in inventoryGroups)
                if (pair.Key)
                {
                    pair.Key.alpha = pair.Value.alpha;
                    pair.Key.blocksRaycasts = pair.Value.raycasts;
                }
            inventoryGroups.Clear();
        }
        overlay.alpha = Editing ? 1 : 0;
        overlay.blocksRaycasts = Editing;
        owner.SetLayoutEditing(Editing);
        Slide(Editing);
        Refresh();
    }

    private void Save()
    {
        var layout = controller.Layout.Clone();
        string json = Encode(layout);
        if (json == null || string.IsNullOrEmpty(Tetra.TetraServer.AccountId))
        {
            if (saveLabel) saveLabel.text = "ثبت نشد";
            return;
        }
        int attempt = ++saveAttempt;
        saving = true;
        controller.InputLocked = true;
        if (saveLabel) saveLabel.text = "...";
        GachaService.SavePalaceLayout(json, remoteJson, () =>
        {
            if (!controller || attempt != saveAttempt) return;
            saving = false;
            controller.InputLocked = false;
            remoteJson = json;
            PlayerPrefs.SetString(key, JsonUtility.ToJson(layout));
            PlayerPrefs.Save();
            saved = layout;
            ApplySaved();
            controller.SetEditMode(false);
            controller.RestoreDraft(saved);
        }, code =>
        {
            if (!controller || attempt != saveAttempt) return;
            saving = false;
            controller.InputLocked = false;
            if (saveLabel) saveLabel.text = "ثبت مجدد";
            feedback.Error();
            GameLog.LogWarning("[Palace] Layout save failed: " + code);
            if (code == "PalaceLayoutChanged")
            {
                Cancel();
                GachaService.Refresh();
            }
        });
    }

    internal void Cancel()
    {
        if (!controller) return;
        if (saving)
        {
            saveAttempt++;
            saving = false;
            controller.InputLocked = false;
        }
        interaction.CancelPress();
        if (!Editing) return;
        controller.SetEditMode(false);
        controller.RestoreDraft(saved);
    }

    internal void Dispose()
    {
        if (moveHint)
        {
            LeanTween.cancel(moveHint.gameObject);
            Object.Destroy(moveHint.gameObject);
        }
        if (footer) Object.Destroy(footer.gameObject);
        if (controller) Object.Destroy(controller.gameObject);
        foreach (var def in config.catalog) Object.Destroy(def);
        Object.Destroy(config);
    }

    private void CreateControls()
    {
        footer = Object.Instantiate(template, FooterMenu.Instance.footerContainer.parent, false);
        footer.SetSiblingIndex(FooterMenu.Instance.footerContainer.GetSiblingIndex() + 1);
        footer.anchoredPosition = new Vector2(0, FooterMenu.Instance.footerHiddenY);
        Button Bind(string path, UnityEngine.Events.UnityAction action)
        {
            var button = footer.Find(path).GetComponent<Button>();
            button.onClick.AddListener(() =>
            {
                if (!Editing || controller.InputLocked || !owner.CanArrange) return;
                action();
            });
            return button;
        }
        back = Bind("Undo", controller.Undo);
        forward = Bind("Redo", controller.Redo);
        flip = Bind("Flip", () =>
        {
            controller.ToggleFlip(controller.SelectedUid);
            feedback.Flip();
        });
        Bind("Reset", controller.ResetToDefault);
        saveLabel = Bind("Done", Save).GetComponentInChildren<TMP_Text>(true);
    }

    private void ShowMoveHint()
    {
        if (!moveHint)
        {
            var anchor = owner.LayoutHintAnchor;
            if (!anchor || !saveLabel) return;

            var hintObject = new GameObject("PalaceMoveHint", typeof(RectTransform));
            hintObject.layer = anchor.gameObject.layer;
            var rect = (RectTransform)hintObject.transform;
            rect.SetParent(anchor.parent, false);
            rect.anchorMin = anchor.anchorMin;
            rect.anchorMax = anchor.anchorMax;
            rect.offsetMin = anchor.offsetMin;
            rect.offsetMax = anchor.offsetMax;

            var background = hintObject.AddComponent<UnityEngine.UI.Image>();
            background.color = new Color32(38, 21, 14, 240);
            background.raycastTarget = false;
            moveHint = hintObject.AddComponent<CanvasGroup>();
            moveHint.blocksRaycasts = false;
            moveHint.interactable = false;

            var labelObject = new GameObject("Label", typeof(RectTransform));
            labelObject.layer = hintObject.layer;
            var label = labelObject.AddComponent<RTLTextMeshPro>();
            label.rectTransform.SetParent(rect, false);
            label.rectTransform.anchorMin = new Vector2(.04f, .04f);
            label.rectTransform.anchorMax = new Vector2(.96f, .96f);
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            label.font = saveLabel.font;
            label.fontSharedMaterial = saveLabel.fontSharedMaterial;
            label.color = new Color32(255, 247, 224, 255);
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = 24f;
            label.fontSizeMax = 58f;
            label.raycastTarget = false;
            label.text = "برای جابجایی آیتم ها اونارو نگه دار و حرکت بده";
        }

        moveHint.alpha = 1f;
        moveHint.gameObject.SetActive(true);
        LeanTween.value(moveHint.gameObject, alpha => moveHint.alpha = alpha, 1f, 0f, .4f)
            .setDelay(3f)
            .setIgnoreTimeScale(true)
            .setOnComplete(() => moveHint.gameObject.SetActive(false));
    }

    private void Refresh()
    {
        if (!footer) return;
        back.interactable = !controller.InputLocked && controller.History.CanUndo;
        forward.interactable = !controller.InputLocked && controller.History.CanRedo;
        flip.interactable = !controller.InputLocked && controller.SelectedUid != null;
    }

    private void Slide(bool show)
    {
        var menu = FooterMenu.Instance;
        if (!footer || !menu) return;
        LeanTween.cancel(footer.gameObject);
        footer.gameObject.SetActive(true);
        LeanTween.moveY(footer, show ? menu.footerVisibleY : menu.footerHiddenY, menu.footerSlideDuration)
            .setIgnoreTimeScale(true).setEase(LeanTweenType.easeOutQuad)
            .setOnComplete(() => { if (!show && footer) footer.gameObject.SetActive(false); });
    }
}
