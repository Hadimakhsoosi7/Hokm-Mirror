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
            copy = UnityEngine.Object.Instantiate(original);
            copy.name = original.name + " (Chat Input)";
            copy.hideFlags = HideFlags.DontSave;
            // A dynamic clone shares atlas textures but has its own packing
            // state: adding a character would overwrite glyphs used game-wide.
            copy.atlasPopulationMode = AtlasPopulationMode.Static;
            copy.hashCode = 0;
            copy.materialHashCode = 0;
            var textures = new Texture2D[original.atlasTextures.Length];
            for (int i = 0; i < textures.Length; i++)
                if (original.atlasTextures[i] != null)
                {
                    textures[i] = UnityEngine.Object.Instantiate(original.atlasTextures[i]);
                    textures[i].name = original.atlasTextures[i].name + " (Chat Input)";
                    textures[i].hideFlags = HideFlags.DontSave;
                }
            // TMP destroys a font's atlases in OnDestroy. A cloned font must
            // therefore own its textures, even when configured as read-only.
            copy.atlasTextures = textures;
            var glyphs = new Dictionary<uint, UnityEngine.TextCore.Glyph>();
            var glyphTable = new List<UnityEngine.TextCore.Glyph>();
            foreach (var glyph in original.glyphTable)
            {
                var cloned = new UnityEngine.TextCore.Glyph(glyph.index, glyph.metrics, glyph.glyphRect, glyph.scale, glyph.atlasIndex);
                glyphs[cloned.index] = cloned; glyphTable.Add(cloned);
            }
            copy.glyphTable.Clear();
            copy.glyphTable.AddRange(glyphTable);
            var characters = new List<TMP_Character>();
            foreach (var character in original.characterTable)
                if (glyphs.TryGetValue(character.glyphIndex, out var glyph))
                    characters.Add(new TMP_Character(character.unicode, copy, glyph) { scale = character.scale });
            copy.characterTable.Clear();
            copy.characterTable.AddRange(characters);
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(original.fontFeatureTable), copy.fontFeatureTable);
            copy.material = new Material(original.material) { name = original.material.name + " (Chat Input)", hideFlags = HideFlags.DontSave };
            copy.material.mainTexture = textures[0];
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
