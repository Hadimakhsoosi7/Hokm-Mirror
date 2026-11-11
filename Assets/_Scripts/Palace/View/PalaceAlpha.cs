using System.Collections.Generic;
using UnityEngine;

namespace AvrinGames.Palace
{
    /// <summary>Reads sprite alpha for pixel-accurate picking. Sprites need Read/Write enabled.</summary>
    public static class PalaceAlpha
    {
        static readonly HashSet<Texture2D> warned = new HashSet<Texture2D>();

        /// <summary>Alpha at normalized sprite coordinates. Unreadable textures count as opaque.</summary>
        public static float Sample(Sprite sprite, float u, float v)
        {
            if (sprite == null) return 0f;
            var tex = sprite.texture;
            if (!tex.isReadable || (sprite.packed && sprite.packingMode == SpritePackingMode.Tight))
            {
                if (warned.Add(tex))
                    GameLog.LogWarning($"[Palace] '{sprite.name}' can't be alpha-picked: enable Read/Write and avoid tight atlas packing. Using its full rectangle.");
                return 1f;
            }
            Rect r = sprite.textureRect;
            return tex.GetPixelBilinear((r.x + u * r.width) / tex.width, (r.y + v * r.height) / tex.height).a;
        }
    }
}
