using System.Collections.Generic;
using AvrinGames.Palace;
using UnityEngine;

// The wire order is fixed for version 1. Never derive it from scene or dictionary order.
internal static class PalaceLayoutData
{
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

    // Footprints in Menu floor cells, measured from the top left. Chairs share only their upgrade ID.
    internal static readonly Dictionary<string, RectInt> Floor = new()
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
        values[0] = 1;
        for (int i = 0; i < Order.Length; i++)
        {
            var item = layout.Find(Order[i]);
            if (item == null) return null;
            values[i + 1] = item.x + 18 * item.y + (item.flip ? 504 : 0);
        }
        return "[" + string.Join(",", values) + "]";
    }

    internal static PalaceLayout Decode(string json)
    {
        if (string.IsNullOrEmpty(json) || json.Length > 67 || !json.StartsWith("[1,") || !json.EndsWith("]"))
            return null;
        var values = json.Substring(3, json.Length - 4).Split(',');
        if (values.Length != Order.Length) return null;
        var result = new PalaceLayout();
        var occupied = new List<RectInt>();
        for (int i = 0; i < Order.Length; i++)
        {
            if (!int.TryParse(values[i], out int n) || n < 0 || n >= 1008 || n.ToString() != values[i])
                return null;
            string uid = Order[i];
            var area = Floor[uid];
            area.position = new Vector2Int(n % 18, n % 504 / 18);
            if (area.xMax > 18 || area.yMax > 28) return null;
            if (uid != "carpet")
            {
                foreach (var other in occupied)
                    if (area.Overlaps(other)) return null;
                occupied.Add(area);
            }
            result.items.Add(new PalacePlacedItem { uid = uid, defId = uid, x = area.x, y = area.y, flip = n >= 504 });
        }
        return result;
    }

    // Coordinates are normalized to the parent room, independent of canvas size and scale.
    internal static Vector2 Offset(PalacePlacedItem item)
    {
        RectInt origin = Floor[item.uid];
        return new Vector2((item.x - origin.x) * .05f, (origin.y - item.y) * .025f);
    }
}
