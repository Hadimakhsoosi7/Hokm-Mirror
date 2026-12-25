using System;
using System.Collections.Generic;
using UnityEngine;

namespace AvrinGames.Palace
{
    [Serializable]
    public class PalaceDefaultPlacement
    {
        public string uid;
        public PalaceItemDefinition item;
        public int x, y;
        public bool flip;
        [Range(0, 3)] public int rot;
    }

    /// <summary>Room geometry, item catalog, the default arrangement and feel settings.</summary>
    [CreateAssetMenu(menuName = "Palace/Config", fileName = "PalaceConfig")]
    public class PalaceConfig : ScriptableObject
    {
        [Header("Room (coordinates are room-image pixels)")]
        public Sprite roomSprite;
        public Vector2 roomSize = new Vector2(587, 945);
        public Vector2 gridOrigin = new Vector2(51, 201);
        public float cellSize = 52.667f;
        [Min(1)] public int columns = 9;
        [Min(1)] public int rows = 14;
        [Min(0)] public int horizontalInset;

        public Rect UsableFloorRect => new Rect(gridOrigin + Vector2.right * (horizontalInset * cellSize),
            new Vector2(columns - 2 * horizontalInset, rows) * cellSize);

        [Header("Content")]
        public List<PalaceItemDefinition> catalog = new List<PalaceItemDefinition>();
        [Tooltip("Reset target and first-run arrangement. List order is draw order (last = on top).")]
        public List<PalaceDefaultPlacement> defaultLayout = new List<PalaceDefaultPlacement>();

        [Header("Save")]
        public string saveKey = "palace_save_v1";
        [Min(1)] public int slotCount = 3;
        [Min(1)] public int undoLimit = 60;

        [Header("Interaction")]
        [Min(0.05f)] public float holdSeconds = 0.3f;
        [Tooltip("Finger travel (screen px at 1080 wide) that cancels a hold or starts dragging a selected item.")]
        public float dragThreshold = 18f;
        [Range(0.01f, 1f)] public float alphaPickThreshold = 0.16f;
        [Tooltip("Also pick an item when pressing its empty footprint cells.")]
        public bool pickFootprintFallback;

        [Header("Feel")]
        public float liftScale = 1.08f;
        public float liftHeight = 14f;
        public float dragSmoothTime = 0.05f;
        public float moveTweenSeconds = 0.24f;
        public float shakeSeconds = 0.35f;
        public float shakeAmount = 9f;

        readonly Dictionary<string, PalaceItemDefinition> byId = new Dictionary<string, PalaceItemDefinition>();

        public PalaceItemDefinition GetItem(string id)
        {
            if (byId.Count != catalog.Count) RebuildLookup();
            return id != null && byId.TryGetValue(id, out var def) ? def : null;
        }

        void RebuildLookup()
        {
            byId.Clear();
            foreach (var d in catalog)
                if (d != null && !string.IsNullOrEmpty(d.id)) byId[d.id] = d;
        }

        void OnValidate() => byId.Clear();

        public PalaceFootprint FootprintOf(string defId)
        {
            var d = GetItem(defId);
            return d != null ? d.Footprint : new PalaceFootprint(1, 1, false);
        }

        public bool HasItem(string defId) => GetItem(defId) != null;

        public PalaceLayout BuildDefaultLayout()
        {
            var layout = new PalaceLayout();
            foreach (var p in defaultLayout)
            {
                if (p.item == null) continue;
                layout.items.Add(new PalacePlacedItem { uid = p.uid, defId = p.item.id, x = p.x, y = p.y, flip = p.flip, rot = p.rot });
            }
            return layout;
        }

        internal bool MirrorAboutImageCenter { get; set; }

        /// <summary>Menu mirrors the image in place. Test also mirrors the offset inside the footprint.
        /// The rect is always the unrotated image box; views turn it around its center.</summary>
        public Rect SpriteRect(PalaceItemDefinition def, int x, int y, bool flip, int rot = 0)
        {
            // Keep the image centered on the turned footprint.
            var turned = def.Footprint.Turned(rot);
            float cx = x + (turned.w - def.width) * .5f, cy = y + (turned.h - def.height) * .5f;
            float ox = flip && !MirrorAboutImageCenter
                ? def.width * cellSize - (def.spriteOffset.x + def.spriteSize.x) : def.spriteOffset.x;
            return new Rect(gridOrigin.x + (cx + def.footprintOffset.x) * cellSize + ox,
                gridOrigin.y + (cy + def.footprintOffset.y) * cellSize + def.spriteOffset.y,
                def.spriteSize.x, def.spriteSize.y);
        }

        public Rect FootprintRect(PalaceItemDefinition def, int x, int y, int rot = 0)
        {
            var f = def.Footprint.Turned(rot);
            return new Rect(gridOrigin.x + (x + f.offsetX) * cellSize,
                gridOrigin.y + (y + f.offsetY) * cellSize, f.w * cellSize, f.h * cellSize);
        }
    }
}
