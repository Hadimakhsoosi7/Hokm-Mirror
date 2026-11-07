using System.Collections.Generic;
using Hokm;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Builds the 2D Liars table in the game scene and its table button. Safe to run again:
/// an existing LiarsTable is left as it is. Every image is a placeholder you can replace.
/// </summary>
public static class LiarsUIBuilder
{
    private const string GameScenePath = "Assets/_Scenes/GameScene - Copy.unity";
    private const int LiarsTableIndex = 11;
    private const string RootName = "LiarsTable";

    private static readonly Vector2 CardSize = new Vector2(130f, 190f);

    [MenuItem("Tools/Liars/Build UI")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Liars", "Exit Play mode first.", "OK");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        string previousScene = SceneManager.GetActiveScene().path;

        var report = new List<string>();
        BuildTable(report);
        ShelemUIBuilder.BuildTableButton("LiarsButton", LiarsTableIndex, "دروغگو", report);
        ShelemUIBuilder.WireMenuTableButton(LiarsTableIndex, report);

        if (!string.IsNullOrEmpty(previousScene) && previousScene != SceneManager.GetActiveScene().path)
        {
            EditorSceneManager.OpenScene(previousScene, OpenSceneMode.Single);
        }

        Debug.Log("[LiarsUIBuilder] Done.\n" + string.Join("\n", report));
    }

    private static void BuildTable(List<string> report)
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        HokmUIManager ui = Object.FindFirstObjectByType<HokmUIManager>(FindObjectsInactive.Include);

        if (ui == null || ui.bidPanel == null || ui.btnBidPass == null)
        {
            Debug.LogError("[LiarsUIBuilder] HokmUIManager, its bidPanel or btnBidPass was not found in the game scene.");
            return;
        }

        LiarsTableUI existing = Object.FindFirstObjectByType<LiarsTableUI>(FindObjectsInactive.Include);
        if (existing != null)
        {
            RemoveLegacyObjects(existing, report);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            report.Add("LiarsTable already exists; only old objects were removed.");
            return;
        }

        Transform titleSource = ui.bidPanel.transform.Find("Title");
        TMP_Text textSource = titleSource != null ? titleSource.GetComponent<TMP_Text>() : null;
        if (textSource == null)
        {
            Debug.LogError("[LiarsUIBuilder] bidPanel/Title text was not found; it is the font source.");
            return;
        }

        Sprite panelSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        Sprite circleSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        // ── Root and controller ──
        var host = new GameObject("LiarsTableUI", typeof(RectTransform));
        host.transform.SetParent(ui.bidPanel.transform.parent, false);
        host.transform.SetSiblingIndex(ui.bidPanel.transform.GetSiblingIndex());
        Stretch((RectTransform)host.transform);
        LiarsTableUI table = host.AddComponent<LiarsTableUI>();
        table.ui = ui;

        GameObject root = new GameObject(RootName, typeof(RectTransform));
        root.transform.SetParent(host.transform, false);
        Stretch((RectTransform)root.transform);
        table.root = root;
        Transform r = root.transform;

        // ── Target ──
        table.targetCardImage = CreateCard(r, "TargetCard", new Vector2(-120f, 420f), CardSize * 0.8f, textSource);
        table.targetText = CreateText(r, "TargetText", new Vector2(120f, 420f), new Vector2(380f, 90f), 54f, textSource);

        // ── Pile and claim (thrown cards use Hokm's table slots) ──
        table.pileArea = CreateRect(r, "PileArea", new Vector2(0f, 40f), new Vector2(420f, 260f));
        table.pileImage = CreateCard(table.pileArea, "PileCard", Vector2.zero, CardSize, textSource);
        table.pileImage.raycastTarget = false;
        table.pileCountText = CreateText(table.pileArea, "PileCount", new Vector2(0f, -140f), new Vector2(200f, 60f), 44f, textSource);
        table.claimText = CreateText(r, "ClaimText", new Vector2(0f, 220f), new Vector2(1100f, 70f), 44f, textSource);
        table.messageText = CreateText(r, "MessageText", new Vector2(0f, 300f), new Vector2(1600f, 80f), 50f, textSource);

        // ── Buttons (the hand itself is Hokm's CardDealAnimator) ──

        table.playButton = CloneButton(ui.btnBidPass, r, "LiarsPlayButton", "بازی کن", new Vector2(780f, -430f));
        table.liarButton = CloneButton(ui.btnBidPass, r, "LiarsCallButton", "دروغگو!", new Vector2(780f, -290f));

        // ── Ghost banner ──
        TMP_Text ghost = CreateText(r, "GhostBanner", new Vector2(0f, 520f), new Vector2(1400f, 80f), 46f, textSource);
        ghost.text = "شما حذف شدید؛ حالا تماشاگر هستید و دست همه را می‌بینید";
        ghost.color = new Color(0.8f, 0.85f, 1f);
        table.ghostBanner = ghost.gameObject;
        ghost.gameObject.SetActive(false);

        // ── Seats ──
        table.seats = new LiarsTableUI.SeatWidgets[4];
        for (int seat = 0; seat < 4; seat++)
        {
            table.seats[seat] = BuildSeat(r, ui, seat, textSource, panelSprite, circleSprite);
        }

        // ── Shot overlay ──
        GameObject shot = new GameObject("ShotOverlay", typeof(RectTransform));
        shot.transform.SetParent(r, false);
        Stretch((RectTransform)shot.transform);
        table.shotOverlay = shot;

        table.shotFlash = CreateImage(shot.transform, "Flash", Vector2.zero, Vector2.zero, null, new Color(1f, 1f, 1f, 0f));
        Stretch(table.shotFlash.rectTransform);
        table.shotFlash.gameObject.SetActive(false);

        table.shotGunImage = CreateImage(shot.transform, "ShotGun", Vector2.zero, new Vector2(300f, 200f), panelSprite, new Color(0.35f, 0.35f, 0.38f));
        TMP_Text gunLabel = CreateText(table.shotGunImage.transform, "Label", Vector2.zero, new Vector2(300f, 80f), 40f, textSource);
        gunLabel.text = "هفت‌تیر";
        table.shotText = CreateText(table.shotGunImage.transform, "ShotText", new Vector2(0f, -150f), new Vector2(600f, 80f), 56f, textSource);
        shot.SetActive(false);

        // ── King, queen and ace stay empty so they follow the player's card skin ──
        if (ui.cardSpriteData != null) table.cardBackSprite = ui.cardSpriteData.Back;

        // ── Hokm objects with no meaning here ──
        var hide = new List<GameObject>();
        AddIfSet(hide, ui.scoreText);
        AddIfSet(hide, ui.trickInfoText);
        AddIfSet(hide, ui.myTeamHandScoreText);
        AddIfSet(hide, ui.opponentTeamHandScoreText);
        AddIfSet(hide, ui.centerCrownObject);
        if (ui.myTeamTrickDots != null) foreach (GameObject dot in ui.myTeamTrickDots) if (dot != null) hide.Add(dot);
        if (ui.opponentTeamTrickDots != null) foreach (GameObject dot in ui.opponentTeamTrickDots) if (dot != null) hide.Add(dot);
        table.hideInLiarsMode = hide.ToArray();

        EditorUtility.SetDirty(table);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        report.Add("Created LiarsTableUI. Replace the placeholder images (gun, joker, devil, bullet hole) and move items if needed.");
        report.Add($"It hides {hide.Count} Hokm objects in this mode; edit LiarsTableUI.hideInLiarsMode to change that.");
    }

    private static LiarsTableUI.SeatWidgets BuildSeat(
        Transform root, HokmUIManager ui, int seat, TMP_Text textSource, Sprite panelSprite, Sprite circleSprite)
    {
        var widgets = new LiarsTableUI.SeatWidgets();
        Image avatar = ui.playerAvatarImages != null && seat < ui.playerAvatarImages.Length ? ui.playerAvatarImages[seat] : null;

        // Fallback positions when the avatar is missing: bottom, right, top, left.
        Vector2[] fallback = { new Vector2(-700f, -380f), new Vector2(1050f, 0f), new Vector2(0f, 420f), new Vector2(-1050f, 0f) };

        RectTransform seatRoot = CreateRect(root, "LiarsSeat_" + seat, fallback[seat], new Vector2(260f, 150f));
        if (avatar != null)
        {
            seatRoot.position = avatar.rectTransform.position;
            float side = seat == 0 || seat == 3 ? 1f : -1f;
            seatRoot.anchoredPosition += new Vector2(side * (avatar.rectTransform.rect.width * 0.5f + 150f), 0f);
        }

        widgets.root = seatRoot;
        widgets.gunImage = CreateImage(seatRoot, "Gun", new Vector2(0f, 25f), new Vector2(140f, 90f), panelSprite, new Color(0.35f, 0.35f, 0.38f));
        TMP_Text gunLabel = CreateText(widgets.gunImage.transform, "Label", Vector2.zero, new Vector2(140f, 60f), 28f, textSource);
        gunLabel.text = "هفت‌تیر";
        widgets.chanceText = CreateText(seatRoot, "Chance", new Vector2(0f, -40f), new Vector2(200f, 50f), 36f, textSource);
        widgets.cardCountText = CreateText(seatRoot, "CardCount", new Vector2(0f, -85f), new Vector2(240f, 50f), 32f, textSource);

        // The bullet hole sits on the avatar itself, so it follows the avatar layout.
        Transform overlayParent = avatar != null ? avatar.transform : seatRoot;
        GameObject dead = new GameObject("LiarsDeadOverlay", typeof(RectTransform));
        dead.transform.SetParent(overlayParent, false);
        Stretch((RectTransform)dead.transform);
        Image tint = dead.AddComponent<Image>();
        tint.color = new Color(0f, 0f, 0f, 0.55f);
        tint.raycastTarget = false;
        Image hole = CreateImage(dead.transform, "BulletHole", new Vector2(15f, 10f), new Vector2(70f, 70f), circleSprite, new Color(0.12f, 0.02f, 0.02f));
        hole.raycastTarget = false;
        dead.SetActive(false);
        widgets.deadOverlay = dead;

        return widgets;
    }

    /// <summary>The first version had its own hand, reveal cards and ghost hand texts; Hokm's cards replace them.</summary>
    private static void RemoveLegacyObjects(LiarsTableUI table, List<string> report)
    {
        var legacy = new List<GameObject>();
        foreach (Transform child in table.GetComponentsInChildren<Transform>(true))
        {
            string name = child.name;
            if (name == "HandArea" || name == "GhostHand" || name.StartsWith("Reveal_")) legacy.Add(child.gameObject);
        }

        foreach (GameObject item in legacy)
        {
            if (item != null) Object.DestroyImmediate(item);
        }

        // Sprites the first version copied from one suit; empty follows the card skin.
        table.kingSprite = table.queenSprite = table.aceSprite = null;
        EditorUtility.SetDirty(table);
        report.Add($"Removed {legacy.Count} old Liars objects.");
    }

    // ══ Helpers ══

    private static void AddIfSet(List<GameObject> list, Component component)
    {
        if (component != null) list.Add(component.gameObject);
    }

    private static void AddIfSet(List<GameObject> list, GameObject item)
    {
        if (item != null) list.Add(item);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;
    }

    private static RectTransform CreateRect(Transform parent, string name, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static Image CreateImage(Transform parent, string name, Vector2 position, Vector2 size, Sprite sprite, Color color)
    {
        RectTransform rect = CreateRect(parent, name, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>A card image with a Label child; the label names the card while it has no sprite.</summary>
    private static Image CreateCard(Transform parent, string name, Vector2 position, Vector2 size, TMP_Text textSource)
    {
        Image card = CreateImage(parent, name, position, size, null, Color.white);
        card.raycastTarget = true;
        card.preserveAspect = true;
        CreateText(card.transform, "Label", Vector2.zero, size, 40f, textSource);
        return card;
    }

    private static TMP_Text CreateText(Transform parent, string name, Vector2 position, Vector2 size, float fontSize, TMP_Text source)
    {
        GameObject go = Object.Instantiate(source.gameObject, parent);
        go.name = name;
        go.SetActive(true);
        for (int i = go.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(go.transform.GetChild(i).gameObject);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;

        TMP_Text text = go.GetComponent<TMP_Text>();
        text.text = string.Empty;
        text.fontSize = fontSize;
        text.enableAutoSizing = false;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    private static Button CloneButton(Button source, Transform parent, string name, string label, Vector2 position)
    {
        GameObject go = Object.Instantiate(source.gameObject, parent);
        go.name = name;
        go.SetActive(false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.localScale = Vector3.one;

        Button button = go.GetComponent<Button>();
        for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            UnityEventTools.RemovePersistentListener(button.onClick, i);
        }

        TMP_Text text = go.GetComponentInChildren<TMP_Text>(true);
        if (text != null) text.text = label;
        return button;
    }
}
