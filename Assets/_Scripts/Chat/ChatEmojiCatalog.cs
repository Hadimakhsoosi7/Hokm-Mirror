using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public static class ChatEmojiCatalog
{
    [Serializable] private sealed class Entry { public string emoji; public int index; }
    [Serializable] private sealed class Catalog { public Entry[] entries; }
    private static TMP_SpriteAsset sprites;
    private static ChatEmojiTextRenderer renderer;
    private static readonly Dictionary<string, int> indices = new Dictionary<string, int>();
    private static readonly Dictionary<int, Sprite> images = new Dictionary<int, Sprite>();
    private static bool loadedImages;
    private static readonly Dictionary<TMP_FontAsset, TMP_FontAsset> inputFonts = new Dictionary<TMP_FontAsset, TMP_FontAsset>();
    private static readonly HashSet<TMP_FontAsset> preparedInputs = new HashSet<TMP_FontAsset>();

    public static TMP_SpriteAsset Sprites
    {
        get
        {
            if (sprites == null) sprites = Resources.Load<TMP_SpriteAsset>("ChatEmoji/Twemoji");
            return sprites;
        }
    }

    public static void Prepare(TMP_Text text)
    {
        if (Sprites == null) return;
        text.spriteAsset = Sprites;
        text.tintAllSprites = false;
    }

    public static void PrepareInput(TMP_InputField input)
    {
        var text = input.textComponent;
        Prepare(text);
        if (Sprites == null || text.font == null) return;
        // Local emoji-font fallbacks are searched before sprite fallback in TMP.
        // Give the editable Unity field a shared, isolated copy of its font so
        // Windows color-font glyphs cannot win over our atlas (or show squares).
        // The original font, its material and atlas textures are never edited.
        text.emojiFallbackSupport = false;
        var original = text.font;
        if (preparedInputs.Contains(original)) return;
        if (!inputFonts.TryGetValue(original, out var copy) || copy == null)
        {
            // A static snapshot omits contextual Persian glyphs that were not
            // already baked, sending individual letters to a different font.
            // Create an independent dynamic atlas from the same source font;
            // never reuse the original dynamic font's packing state/textures.
            if (original.sourceFontFile == null)
            {
                GameLog.LogWarning("Chat input font has no source font; keeping the authored font.", input);
                return;
            }
            copy = TMP_FontAsset.CreateFontAsset(original.sourceFontFile,
                Mathf.Max(1, Mathf.RoundToInt(original.faceInfo.pointSize)), original.atlasPadding,
                original.atlasRenderMode, original.atlasWidth, original.atlasHeight,
                AtlasPopulationMode.Dynamic, true);
            if (copy == null) return;
            copy.name = original.name + " (Chat Input)";
            copy.hideFlags = HideFlags.DontSave;
            copy.hashCode = 0;
            copy.materialHashCode = 0;
            var atlas = copy.atlasTexture;
            var generatedMaterial = copy.material;
            copy.material = new Material(original.material) {
                name = original.material.name + " (Chat Input)", hideFlags = HideFlags.DontSave
            };
            copy.material.mainTexture = atlas;
            if (generatedMaterial != null) UnityEngine.Object.Destroy(generatedMaterial);
            var fallbacks = new List<TMP_FontAsset>();
            if (original.fallbackFontAssetTable != null)
                foreach (var font in original.fallbackFontAssetTable)
                    if (font != null && (font.faceInfo.familyName ?? "").IndexOf("emoji", StringComparison.OrdinalIgnoreCase) < 0)
                        fallbacks.Add(font);
            copy.fallbackFontAssetTable = fallbacks;
            ChatEmojiInputGlyphs.AddVariationSelectors(copy);
            copy.ReadFontAssetDefinition();
            inputFonts[original] = copy;
            preparedInputs.Add(copy);
        }
        text.font = copy;
        text.fontSharedMaterial = copy.material;
    }

    public static string Format(string unicode)
    {
        if (Sprites == null) return unicode ?? "";
        LoadCatalog();
        return renderer.Format(unicode);
    }

    private static void LoadCatalog()
    {
        if (renderer == null)
        {
            renderer = new ChatEmojiTextRenderer();
            var json = Resources.Load<TextAsset>("ChatEmoji/Catalog");
            if (json != null)
                foreach (var entry in JsonUtility.FromJson<Catalog>(json.text).entries)
                {
                    renderer.Add(entry.emoji, entry.index);
                    indices[entry.emoji] = indices[entry.emoji.Replace("\ufe0f", "")] = entry.index;
                }
        }
    }

    public static bool TryGetSprite(string emoji, out Sprite image)
    {
        image = null;
        if (Sprites == null) return false;
        LoadCatalog();
        if (!indices.TryGetValue(emoji, out int index)) return false;
        if (!loadedImages)
        {
            foreach (var sprite in Resources.LoadAll<Sprite>("ChatEmoji/TwemojiAtlas"))
                if (sprite.name.StartsWith("emoji_", StringComparison.Ordinal) && int.TryParse(sprite.name.Substring(6), out int id))
                    images[id] = sprite;
            loadedImages = true;
        }
        if (!images.TryGetValue(index, out image) || image == null)
        {
            var rect = Sprites.spriteGlyphTable[index].glyphRect;
            image = Sprite.Create((Texture2D)Sprites.spriteSheet, new Rect(rect.x, rect.y, rect.width, rect.height),
                new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
            image.name = "emoji_" + index;
            images[index] = image;
        }
        return image != null;
    }
}
