using UnityEngine;

namespace AvrinGames.Palace
{
    public enum PalaceAnimationType { None, Flipbook, Animator }

    /// <summary>
    /// None mirrors the item. Spin turns the top-down sprite and its footprint.
    /// Views keeps the footprint and swaps the sprite: 0 front, 1 facing left, 2 back, 3 facing right (view 1 mirrored).
    /// </summary>
    public enum PalaceRotation { None, Spin, Views }

    /// <summary>One kind of furniture. Create via Tools > Palace > Item Creator.</summary>
    [CreateAssetMenu(menuName = "Palace/Item Definition", fileName = "PalaceItem")]
    public class PalaceItemDefinition : ScriptableObject
    {
        public string id;
        public string displayName;
        public Sprite sprite;

        [Header("Footprint (cells)")]
        [Min(1)] public int width = 1;
        [Min(1)] public int height = 1;
        [Tooltip("Floor-contact offset in cells, relative to the item's integer placement anchor.")]
        public Vector2 footprintOffset;
        [Tooltip("Floor items (carpets) can sit under furniture; they only collide with other floor items.")]
        public bool isFloorItem;
        public PalaceRotation rotation;

        [Header("Sprite placement (room pixels)")]
        public Vector2 spriteSize = new Vector2(52, 52);
        [Tooltip("Offset of the sprite's top-left corner from the footprint's top-left corner.")]
        public Vector2 spriteOffset;

        [Header("Animation")]
        public PalaceAnimationType animationType;
        public Sprite[] flipbookFrames;
        [Min(0.1f)] public float flipbookFps = 12f;
        [Tooltip("Clips should animate the Image sprite on the object named 'Visual'.")]
        public RuntimeAnimatorController animatorController;

        public PalaceFootprint Footprint => new PalaceFootprint(width, height, isFloorItem, footprintOffset.x, footprintOffset.y)
            { turns = rotation == PalaceRotation.Spin };

        /// <summary>Fits the sprite to the footprint width and aligns it to the footprint bottom.</summary>
        public void AutoFitSprite(float cellSize)
        {
            float w = width * cellSize;
            float aspect = sprite != null && sprite.rect.width > 0 ? sprite.rect.height / sprite.rect.width : 1f;
            spriteSize = new Vector2(w, w * aspect);
            spriteOffset = new Vector2(0, height * cellSize - spriteSize.y);
        }
    }
}
