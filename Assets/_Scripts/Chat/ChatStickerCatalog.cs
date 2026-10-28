using UnityEngine;
using System.Collections.Generic;

// References the actual gameplay database, never a duplicate inventory/catalog.
public sealed class ChatStickerCatalog : ScriptableObject
{
    public StickerDatabase Database;
    private static ChatStickerCatalog instance;
    private static readonly Dictionary<int, Sprite> images = new Dictionary<int, Sprite>();
    public static ChatStickerCatalog Instance
    {
        get
        {
            if (instance == null) instance = Resources.Load<ChatStickerCatalog>("ChatStickerCatalog");
            return instance;
        }
    }
    public static bool TryGet(int id, out StickerDatabase.StaticStickerPack pack, out Texture2D texture, out Rect uv)
    {
        pack = null; texture = null; uv = new Rect(0, 0, 1, 1);
        var database = Instance != null ? Instance.Database : null;
        if (database == null || database.staticPacks == null) return false;
        foreach (var candidate in database.staticPacks)
        {
            if (candidate.stickers == null) continue;
            foreach (var sticker in candidate.stickers)
            {
                if (sticker.id != id) continue;
                if (!database.TryGetStaticStickerUV(id, out uv)) return false;
                pack = candidate; texture = database.staticStickersAtlas;
                return texture != null;
            }
        }
        return false;
    }
    public static bool CanSend(int id) => TryGet(id, out var pack, out _, out _) &&
        QuickChatManager.IsPackActive(pack.packId, pack.isPremium);
    public static bool CanSend(string body) => ChatStickerMessage.TryParse(body, out var id) && CanSend(id);

    public static bool TryGetSprite(int id, out Sprite image)
    {
        image = null;
        if (!TryGet(id, out _, out var texture, out var uv)) return false;
        if (!images.TryGetValue(id, out image) || image == null)
        {
            image = Sprite.Create(texture, new Rect(uv.x * texture.width, uv.y * texture.height,
                uv.width * texture.width, uv.height * texture.height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
            image.name = "sticker_" + id;
            images[id] = image;
        }
        return image != null;
    }
}
