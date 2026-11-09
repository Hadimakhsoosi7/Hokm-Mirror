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
    private const string AssetsFolder = "Assets/LiarsAssets";
    private const string ThrowButtonName = "AddFriendBTN";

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
            AddVoiceWidgets(existing, ui, report);
            AssignArtAndSounds(existing, report);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            report.Add("LiarsTable already exists; only old objects were removed and missing voice widgets added.");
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

        // The game is portrait, so these stay near the centre above the hand.
        table.playButton = CloneButton(ui.btnBidPass, r, "LiarsPlayButton", "پرتاب کارت", new Vector2(170f, -510f));
        table.liarButton = CloneButton(ui.btnBidPass, r, "LiarsCallButton", "دروغگو!", new Vector2(-170f, -510f));

        // ── Ghost banner ──
        TMP_Text ghost = CreateText(r, "GhostBanner", new Vector2(0f, 520f), new Vector2(1400f, 80f), 46f, textSource);
        ghost.text = "حذف شدی";
        ghost.color = new Color(0.8f, 0.85f, 1f);
        table.ghostBanner = ghost.gameObject;
        ghost.gameObject.SetActive(false);

        // ── Seats ──
        table.seats = new LiarsTableUI.SeatWidgets[4];
        for (int seat = 0; seat < 4; seat++)
        {
            table.seats[seat] = BuildSeat(r, ui, seat, textSource, panelSprite, circleSprite);
        }

        AddVoiceWidgets(table, ui, report);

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

        AssignArtAndSounds(table, report);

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

    private static void AssignArtAndSounds(LiarsTableUI table, List<string> report)
    {
        table.tableSlamClip = LoadClip("HitTable.mp3", report);
        table.revolverSpinClip = LoadClip("RevolverSpin.mp3", report);
        table.dryFireClip = LoadClip("DryFireGun.mp3", report);
        table.gunshotClip = LoadClip("Gunshot.mp3", report);

        Sprite revolver = LoadSprite("Revolver.png", report);
        if (revolver != null)
        {
            ApplyRevolver(table.shotGunImage, revolver, 400f);
            foreach (LiarsTableUI.SeatWidgets widgets in table.seats)
            {
                if (widgets != null) ApplyRevolver(widgets.gunImage, revolver, 120f);
            }
        }

        EditorUtility.SetDirty(table);
    }

    private static AudioClip LoadClip(string fileName, List<string> report)
    {
        string path = $"{AssetsFolder}/Audio/{fileName}";
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (clip == null) report.Add("Missing sound: " + path);
        return clip;
    }

    private static Sprite LoadSprite(string fileName, List<string> report)
    {
        string path = $"{AssetsFolder}/Sprites/{fileName}";
        if (AssetImporter.GetAtPath(path) is TextureImporter importer && importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.SaveAndReimport();
        }

        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) report.Add("Missing sprite: " + path);
        return sprite;
    }

    private static void ApplyRevolver(Image image, Sprite revolver, float size)
    {
        if (image == null) return;

        image.sprite = revolver;
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        image.color = Color.white;
        image.rectTransform.sizeDelta = Vector2.one * size;

        // The placeholder name label is not needed once the picture is there.
        Transform label = image.transform.Find("Label");
        if (label != null) Object.DestroyImmediate(label.gameObject);
    }

    /// <summary>Adds each avatar's mute button and speaking ring. Seats that have them are skipped.</summary>
    private static void AddVoiceWidgets(LiarsTableUI table, HokmUIManager ui, List<string> report)
    {
        MatchVoiceController matchVoice = ui.matchVoiceController != null
            ? ui.matchVoiceController
            : Object.FindFirstObjectByType<MatchVoiceController>(FindObjectsInactive.Include);

        if (matchVoice != null)
        {
            var serialized = new SerializedObject(matchVoice);
            table.voiceOnSprite = serialized.FindProperty("micOnSprite").objectReferenceValue as Sprite;
            table.voiceOffSprite = serialized.FindProperty("micOffSprite").objectReferenceValue as Sprite;
        }

        // The local panel has no throw button, so its mic copies another seat's.
        Button throwButton = null;
        for (int seat = 0; seat < table.seats.Length && throwButton == null; seat++)
        {
            Image avatar = ui.playerAvatarImages != null && seat < ui.playerAvatarImages.Length ? ui.playerAvatarImages[seat] : null;
            RectTransform panel = avatar != null ? FindPlayerPanel(avatar.transform) : null;
            if (panel != null) throwButton = FindThrowButton(panel);
        }

        if (throwButton == null) report.Add($"{ThrowButtonName} was not found; the mute buttons were not rebuilt.");

        int added = 0;
        for (int seat = 0; seat < table.seats.Length; seat++)
        {
            LiarsTableUI.SeatWidgets widgets = table.seats[seat];
            Image avatar = ui.playerAvatarImages != null && seat < ui.playerAvatarImages.Length ? ui.playerAvatarImages[seat] : null;
            if (widgets == null || avatar == null) continue;

            if (widgets.speakingIndicator == null)
            {
                widgets.speakingIndicator = CreateSpeakingRing(avatar.rectTransform);
                added++;
            }

            RectTransform panel = FindPlayerPanel(avatar.transform);
            if (panel == null || throwButton == null) continue;

            // Earlier versions sat inside the avatar, under the profile button that took their clicks.
            if (widgets.muteButton == null || widgets.muteButton.transform.parent != panel)
            {
                if (widgets.muteButton != null) Object.DestroyImmediate(widgets.muteButton.gameObject);
                Button source = FindThrowButton(panel) ?? throwButton;
                widgets.muteButton = CreateMuteButton(panel, source, table.voiceOnSprite, out widgets.muteIcon);
                added++;
            }
        }

        PlaceOwnGunLeftOfPanel(table, ui);
        EditorUtility.SetDirty(table);
        report.Add($"Added {added} voice widgets.");
    }

    private static RectTransform FindPlayerPanel(Transform avatar)
    {
        for (Transform current = avatar; current != null; current = current.parent)
        {
            if (current.name.StartsWith("PlayerInfoPanel")) return (RectTransform)current;
        }

        return null;
    }

    private static Button FindThrowButton(RectTransform panel)
    {
        Transform button = panel.Find(ThrowButtonName);
        return button != null ? button.GetComponent<Button>() : null;
    }

    /// <summary>The right side of the local player's panel holds the chat button. A moved seat is left alone.</summary>
    private static void PlaceOwnGunLeftOfPanel(LiarsTableUI table, HokmUIManager ui)
    {
        RectTransform seat = table.seats[0] != null ? table.seats[0].root : null;
        Image avatar = ui.playerAvatarImages != null && ui.playerAvatarImages.Length > 0 ? ui.playerAvatarImages[0] : null;
        RectTransform panel = avatar != null ? FindPlayerPanel(avatar.transform) : null;
        if (seat == null || panel == null || seat.anchorMin != new Vector2(0.5f, 0.5f)) return;

        seat.anchorMin = seat.anchorMax = new Vector2(panel.anchorMin.x, (panel.anchorMin.y + panel.anchorMax.y) * 0.5f);
        seat.anchoredPosition = new Vector2(-70f, 0f);
    }

    /// <summary>A sibling drawn behind the avatar, slightly larger, so only its border shows.</summary>
    private static GameObject CreateSpeakingRing(RectTransform avatar)
    {
        var go = new GameObject("LiarsSpeakingRing", typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(avatar.parent, false);
        rect.SetSiblingIndex(avatar.GetSiblingIndex());
        rect.anchorMin = avatar.anchorMin;
        rect.anchorMax = avatar.anchorMax;
        rect.pivot = avatar.pivot;
        rect.anchoredPosition = avatar.anchoredPosition;
        rect.sizeDelta = avatar.sizeDelta + Vector2.one * 28f;

        Image ring = go.AddComponent<Image>();
        ring.color = new Color(0.25f, 0.95f, 0.4f);
        ring.raycastTarget = false;
        go.SetActive(false);
        return go;
    }

    /// <summary>A copy of the throw button, last in the panel so it sits above the profile button.</summary>
    private static Button CreateMuteButton(RectTransform panel, Button source, Sprite micSprite, out Image icon)
    {
        Button button = Object.Instantiate(source, panel);
        button.name = "LiarsMuteButton";

        for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            UnityEventTools.RemovePersistentListener(button.onClick, i);
        }

        var rect = (RectTransform)button.transform;
        var sourceRect = (RectTransform)source.transform;

        if (source.transform.parent == panel)
        {
            // The opposite top corner of the same panel.
            rect.anchorMin = new Vector2(1f - sourceRect.anchorMax.x, sourceRect.anchorMin.y);
            rect.anchorMax = new Vector2(1f - sourceRect.anchorMin.x, sourceRect.anchorMax.y);
        }
        else
        {
            // Another panel's anchors do not fit this one: keep the size, sit above the avatar's corner.
            AspectRatioFitter fitter = button.GetComponent<AspectRatioFitter>();
            if (fitter != null) Object.DestroyImmediate(fitter);

            Vector2 size = sourceRect.rect.size;
            rect.anchorMin = rect.anchorMax = new Vector2(0.62f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, 8f);
            rect.sizeDelta = size.x > 1f && size.y > 1f ? size : Vector2.one * 90f;
        }

        rect.SetAsLastSibling();

        icon = button.transform.GetChild(0).GetComponent<Image>();
        icon.name = "MicIcon";
        icon.sprite = micSprite;
        icon.preserveAspect = true;

        button.gameObject.SetActive(false);
        return button;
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
        rect.sizeDelta = new Vector2(300f, 125f);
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
