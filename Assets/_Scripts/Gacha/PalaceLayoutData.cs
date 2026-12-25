using System.Collections.Generic;
using AvrinGames.Palace;
using UnityEngine;

// The wire order is fixed across layout versions. Never derive it from scene or dictionary order.
internal static class PalaceLayoutData
{
    internal const int HorizontalInset = 1;

    private static readonly string[] Order =
    {
        "carpet", "table", "chairL", "chairR", "chairT", "chairB", "plant", "roses",
        "throne", "clock", "lion", "books", "fire", "tea", "chest", "gramo"
    };

    internal static readonly Dictionary<string, string> Uids = new()
    {
        ["Carpet_Prefab"] = "carpet", ["Throne_Prefab"] = "throne",
        ["Vase_Prefab"] = "roses", ["Plant_Prefab"] = "plant",
        ["Clock_Prefab"] = "clock", ["Lion_Prefab"] = "lion",
        ["TeaCart_Prefab"] = "tea", ["Chest_Prefab"] = "chest",
        ["BookShelf_Prefab"] = "books", ["Brazier_Prefab"] = "fire",
        ["Gramophone_Prefab"] = "gramo", ["Table_Prefab"] = "table",
        ["Chairs_Prefab"] = "chairB", ["Chairs_Prefab 1"] = "chairR",
        ["Chairs_Prefab 2"] = "chairL", ["Chairs_Prefab 3"] = "chairT"
    };

    // One approximate floor-contact rectangle per item, shared by every appearance level.
    // Table/carpet retain their full surface; upright furniture reserves the area under its base.
    internal static readonly Dictionary<string, RectInt> Floor = new()
    {
        ["carpet"] = new(4, 7, 10, 14),
        ["table"] = new(7, 11, 4, 6),
        ["chairL"] = new(5, 15, 2, 1), ["chairR"] = new(11, 15, 2, 1),
        ["chairT"] = new(8, 10, 2, 1), ["chairB"] = new(8, 19, 2, 1),
        ["plant"] = new(3, 4, 2, 1), ["roses"] = new(14, 4, 2, 1),
        ["throne"] = new(7, 5, 4, 1), ["clock"] = new(1, 8, 3, 1),
        ["lion"] = new(13, 9, 3, 1), ["books"] = new(1, 18, 3, 1),
        ["fire"] = new(14, 18, 2, 1), ["tea"] = new(1, 24, 4, 3),
        ["chest"] = new(7, 25, 4, 1), ["gramo"] = new(13, 25, 3, 1)
    };

    // Horizontal offsets use half-cell steps so integer dragging reaches both side boundaries symmetrically.
    // Fractional vertical offsets keep the rectangle under the base without moving the artwork.
    internal static readonly Dictionary<string, Vector2> BaseOffsets = new()
    {
        ["chairL"] = new(0f, -.45f), ["chairR"] = new(0f, -.3f), ["chairB"] = new(0f, -.25f),
        ["plant"] = new(-.5f, -.5f), ["roses"] = new(-.5f, -.15f),
        ["throne"] = new(0f, .5f), ["clock"] = new(0f, .5f),
        ["lion"] = new(.5f, .75f), ["books"] = new(0f, .5f),
        ["fire"] = new(0f, -.3f), ["tea"] = new(0f, 0f),
        ["chest"] = new(0f, .45f), ["gramo"] = new(.5f, .9f)
    };

    // The table and carpet are drawn from above and spin. The chairs have one picture per direction.
    internal static PalaceRotation RotationOf(string uid) =>
        uid == "carpet" || uid == "table" ? PalaceRotation.Spin :
        uid.StartsWith("chair") ? PalaceRotation.Views : PalaceRotation.None;

    internal static int HomeRotation(string uid) =>
        uid == "chairR" ? 1 : uid == "chairB" ? 2 : uid == "chairL" ? 3 : 0;

    /// <summary>The chair whose artwork shows this direction. Facing right is the mirrored side view.</summary>
    internal static string ViewUid(int rot) => rot == 0 ? "chairT" : rot == 2 ? "chairB" : "chairR";

    internal static bool IsMirrored(PalacePlacedItem pose) =>
        RotationOf(pose.uid) == PalaceRotation.Views ? pose.rot == 3 : pose.flip;

    internal static float Angle(PalacePlacedItem pose) =>
        RotationOf(pose.uid) == PalaceRotation.Spin ? -90f * pose.rot : 0f;

    /// <summary>Reads a mirror flag saved before rotation existed. Side chairs share one picture, so it is their direction.</summary>
    internal static void SetSavedFlip(PalacePlacedItem item, bool flip)
    {
        bool rotates = RotationOf(item.uid) != PalaceRotation.None;
        item.flip = flip && !rotates;
        item.rot = !rotates ? 0 :
            item.uid == "chairL" || item.uid == "chairR" ? (flip ? 3 : 1) : HomeRotation(item.uid);
    }

    // V2 can only store the side a mirrored picture faces. Anything else needs V3.
    private static bool NeedsRotationFormat(PalacePlacedItem item) =>
        item.uid == "chairL" || item.uid == "chairR" ? (item.rot & 1) == 0 : item.rot != HomeRotation(item.uid);

    internal static Vector2 BaseOffset(string uid) => BaseOffsets.TryGetValue(uid, out var offset) ? offset : Vector2.zero;

    internal static PalaceFootprint FootprintOf(string uid)
    {
        var area = Floor[uid];
        var offset = BaseOffset(uid);
        return new PalaceFootprint(area.width, area.height, uid == "carpet", offset.x, offset.y)
            { turns = RotationOf(uid) == PalaceRotation.Spin };
    }

    // V1 coordinates used taller collision boxes. Retain them only for validation and migration.
    internal static readonly Dictionary<string, RectInt> LegacyFloor = new()
    {
        ["carpet"] = new(4, 7, 10, 14),
        ["table"] = new(7, 11, 4, 6),
        ["chairL"] = new(5, 13, 2, 2), ["chairR"] = new(11, 13, 2, 2),
        ["chairT"] = new(8, 9, 2, 2), ["chairB"] = new(8, 17, 2, 2),
        ["plant"] = new(2, 1, 3, 3), ["roses"] = new(13, 1, 3, 3),
        ["throne"] = new(7, 2, 4, 4), ["clock"] = new(1, 5, 3, 4),
        ["lion"] = new(13, 7, 4, 3), ["books"] = new(0, 14, 5, 4),
        ["fire"] = new(14, 16, 2, 3), ["tea"] = new(1, 22, 4, 4),
        ["chest"] = new(7, 23, 4, 3), ["gramo"] = new(13, 22, 4, 4)
    };

    internal static string Encode(PalaceLayout layout)
    {
        var values = new int[Order.Length + 1];
        // Keep V2 for arrangements without a new rotation, so they also save on a server that predates V3.
        bool rotated = layout.items.Exists(item => RotationOf(item.uid) != PalaceRotation.None && NeedsRotationFormat(item));
        values[0] = rotated ? 3 : 2;
        for (int i = 0; i < Order.Length; i++)
        {
            var item = layout.Find(Order[i]);
            if (item == null) return null;
            values[i + 1] = item.x + 18 * item.y + 504 *
                (rotated && RotationOf(item.uid) != PalaceRotation.None ? item.rot : IsMirrored(item) ? 1 : 0);
        }
        return "[" + string.Join(",", values) + "]";
    }

    internal static PalaceLayout Decode(string json)
    {
        if (string.IsNullOrEmpty(json) || json.Length > 83 ||
            (!json.StartsWith("[1,") && !json.StartsWith("[2,") && !json.StartsWith("[3,")) || !json.EndsWith("]"))
            return null;
        bool legacy = json.StartsWith("[1,"), rotated = json.StartsWith("[3,");
        var footprints = legacy ? LegacyFloor : Floor;
        var values = json.Substring(3, json.Length - 4).Split(',');
        if (values.Length != Order.Length) return null;
        var result = new PalaceLayout();
        var occupied = new List<Rect>();
        for (int i = 0; i < Order.Length; i++)
        {
            string uid = Order[i];
            var rotation = rotated ? RotationOf(uid) : PalaceRotation.None;
            if (!int.TryParse(values[i], out int n) || n < 0 || n >= (rotation != PalaceRotation.None ? 2016 : 1008) ||
                n.ToString() != values[i])
                return null;
            var area = footprints[uid];
            int turns = n / 504;
            if (rotation == PalaceRotation.Spin && (turns & 1) == 1)
                area.size = new Vector2Int(area.height, area.width);
            area.position = new Vector2Int(n % 18, n % 504 / 18);
            var offset = legacy ? Vector2.zero : BaseOffset(uid);
            var bounds = new Rect(area.x + offset.x, area.y + offset.y, area.width, area.height);
            if (bounds.xMin < 0 || bounds.yMin < 0 || bounds.xMax > 18 || bounds.yMax > 28) return null;
            if (uid != "carpet")
            {
                foreach (var other in occupied)
                    if (bounds.Overlaps(other)) return null;
                occupied.Add(bounds);
            }
            var item = new PalacePlacedItem { uid = uid, defId = uid, x = area.x, y = area.y };
            if (rotation != PalaceRotation.None) item.rot = turns;
            else SetSavedFlip(item, turns == 1);
            result.items.Add(item);
        }
        // Keep the visual displacement when the floor-contact anchor moves under the furniture.
        if (legacy)
        {
            foreach (var item in result.items)
            {
                item.x += Floor[item.uid].x - LegacyFloor[item.uid].x;
                item.y += Floor[item.uid].y - LegacyFloor[item.uid].y;
            }
        }
        var defaults = new PalaceLayout();
        foreach (string uid in Order)
            defaults.items.Add(new PalacePlacedItem { uid = uid, defId = uid, x = Floor[uid].x, y = Floor[uid].y, rot = HomeRotation(uid) });
        // Old saves may still touch the previous side boundaries. Move them to the nearest free cell.
        return PalaceRules.Sanitize(result, defaults, 18, 28, Floor.ContainsKey, FootprintOf, HorizontalInset);
    }

    // Coordinates are normalized to the parent room, independent of canvas size and scale.
    internal static Vector2 Offset(PalacePlacedItem item)
    {
        RectInt origin = Floor[item.uid];
        // Images turn around their center, so compare the footprint centers.
        var turned = FootprintOf(item.uid).Turned(item.rot);
        float x = item.x + (turned.w - origin.width) * .5f, y = item.y + (turned.h - origin.height) * .5f;
        return new Vector2((x - origin.x) * .05f, (origin.y - y) * .025f);
    }
}
