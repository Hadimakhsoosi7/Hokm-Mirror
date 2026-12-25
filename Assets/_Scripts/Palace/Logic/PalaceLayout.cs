using System;
using System.Collections.Generic;

namespace AvrinGames.Palace
{
    // Pure C# data and rules (no UnityEngine dependency) so they stay easy to test.

    [Serializable]
    public class PalacePlacedItem
    {
        public string uid;      // unique per placed copy
        public string defId;    // PalaceItemDefinition.id
        public int x, y;        // top-left cell of the footprint
        public bool flip;
        public int rot;         // clockwise quarter turns (0-3), only for items that rotate instead of mirroring

        public PalacePlacedItem Clone() => (PalacePlacedItem)MemberwiseClone();

        public bool SameAs(PalacePlacedItem o) =>
            uid == o.uid && defId == o.defId && x == o.x && y == o.y && flip == o.flip && rot == o.rot;
    }

    /// <summary>A whole arrangement. List order is draw order (last = on top).</summary>
    [Serializable]
    public class PalaceLayout
    {
        public List<PalacePlacedItem> items = new List<PalacePlacedItem>();

        public PalaceLayout Clone()
        {
            var c = new PalaceLayout();
            foreach (var i in items) c.items.Add(i.Clone());
            return c;
        }

        public PalacePlacedItem Find(string uid)
        {
            foreach (var i in items) if (i.uid == uid) return i;
            return null;
        }

        public int IndexOf(string uid)
        {
            for (int i = 0; i < items.Count; i++) if (items[i].uid == uid) return i;
            return -1;
        }

        public bool SameAs(PalaceLayout o)
        {
            if (o == null || o.items.Count != items.Count) return false;
            for (int i = 0; i < items.Count; i++) if (!items[i].SameAs(o.items[i])) return false;
            return true;
        }
    }

    [Serializable]
    public class PalaceSlot
    {
        public bool used;
        public long savedAtTicks;   // UTC ticks
        public PalaceLayout layout;
    }

    /// <summary>Everything that gets persisted.</summary>
    [Serializable]
    public class PalaceSaveData
    {
        public PalaceLayout current;
        public List<PalaceSlot> slots = new List<PalaceSlot>();
        public int activeSlot = -1;
    }

    public struct PalaceFootprint
    {
        public int w, h;
        public bool isFloor;   // floor items (carpets) collide only with other floor items
        public float offsetX, offsetY;
        public bool turns;     // width and height swap on odd quarter turns
        public PalaceFootprint(int w, int h, bool isFloor, float offsetX = 0f, float offsetY = 0f)
        { this.w = w; this.h = h; this.isFloor = isFloor; this.offsetX = offsetX; this.offsetY = offsetY; turns = false; }

        public PalaceFootprint Turned(int rot) => turns && (rot & 1) == 1
            ? new PalaceFootprint(h, w, isFloor, offsetX, offsetY) { turns = true } : this;
    }

    public enum PalaceLayerOp { Up, Down, Front, Back }

    public static class PalaceRules
    {
        public static bool InBounds(PalaceFootprint f, int x, int y, int cols, int rows, int horizontalInset = 0) =>
            x + f.offsetX >= horizontalInset && y + f.offsetY >= 0 &&
            x + f.offsetX + f.w <= cols - horizontalInset && y + f.offsetY + f.h <= rows;

        static bool Overlap(int ax, int ay, PalaceFootprint a, int bx, int by, PalaceFootprint b) =>
            ax + a.offsetX < bx + b.offsetX + b.w && ax + a.offsetX + a.w > bx + b.offsetX &&
            ay + a.offsetY < by + b.offsetY + b.h && ay + a.offsetY + a.h > by + b.offsetY;

        /// <summary>True when an item may sit at (x,y). Floor and furniture layers ignore each other.</summary>
        public static bool CanPlace(PalaceLayout layout, string uid, PalaceFootprint f, int x, int y,
            int cols, int rows, Func<string, PalaceFootprint> footprintOf, int horizontalInset = 0)
        {
            if (!InBounds(f, x, y, cols, rows, horizontalInset)) return false;
            foreach (var other in layout.items)
            {
                if (other.uid == uid) continue;
                var of = footprintOf(other.defId).Turned(other.rot);
                if (of.isFloor != f.isFloor) continue;
                if (Overlap(x, y, f, other.x, other.y, of)) return false;
            }
            return true;
        }

        /// <summary>Nearest free cell to (nearX,nearY). Returns false if the room is full.</summary>
        public static bool FindFreeCell(PalaceLayout layout, string uid, PalaceFootprint f, int nearX, int nearY,
            int cols, int rows, Func<string, PalaceFootprint> footprintOf, out int outX, out int outY, int horizontalInset = 0)
        {
            outX = outY = 0;
            int best = int.MaxValue;
            for (int y = 0; y <= rows - f.h; y++)
            for (int x = 0; x <= cols - f.w; x++)
            {
                int d = (x - nearX) * (x - nearX) + (y - nearY) * (y - nearY);
                if (d >= best || !CanPlace(layout, uid, f, x, y, cols, rows, footprintOf, horizontalInset)) continue;
                best = d; outX = x; outY = y;
            }
            return best != int.MaxValue;
        }

        /// <summary>
        /// Places an item near (x,y) and moves whatever it covers to the nearest free cells.
        /// On failure the layout may be partly changed, so the caller must restore its copy.
        /// </summary>
        public static bool PlaceAndPush(PalaceLayout layout, PalacePlacedItem item, int x, int y,
            int cols, int rows, Func<string, PalaceFootprint> footprintOf, int horizontalInset = 0)
        {
            var f = footprintOf(item.defId).Turned(item.rot);
            int minX = (int)Math.Ceiling(horizontalInset - f.offsetX), minY = (int)Math.Ceiling(-f.offsetY);
            int maxX = (int)Math.Floor(cols - horizontalInset - f.w - f.offsetX), maxY = (int)Math.Floor(rows - f.h - f.offsetY);
            if (maxX < minX || maxY < minY) return false;
            item.x = Math.Max(minX, Math.Min(maxX, x));
            item.y = Math.Max(minY, Math.Min(maxY, y));
            foreach (var other in layout.items)
            {
                if (other.uid == item.uid) continue;
                var of = footprintOf(other.defId).Turned(other.rot);
                if (of.isFloor != f.isFloor || !Overlap(item.x, item.y, f, other.x, other.y, of)) continue;
                if (!FindFreeCell(layout, other.uid, of, other.x, other.y, cols, rows, footprintOf,
                        out int freeX, out int freeY, horizontalInset)) return false;
                other.x = freeX;
                other.y = freeY;
            }
            return true;
        }

        /// <summary>
        /// Changes draw order. Up/Down jump past the next item that visually overlaps,
        /// so every press makes a visible difference. Returns false if nothing changed.
        /// </summary>
        public static bool ChangeLayer(PalaceLayout layout, string uid, PalaceLayerOp op, Func<string, string, bool> visuallyOverlaps)
        {
            var list = layout.items;
            int i = layout.IndexOf(uid);
            if (i < 0) return false;
            var me = list[i];
            int target = i;
            switch (op)
            {
                case PalaceLayerOp.Front: target = list.Count - 1; break;
                case PalaceLayerOp.Back: target = 0; break;
                case PalaceLayerOp.Up:
                    target = Math.Min(i + 1, list.Count - 1);
                    for (int n = i + 1; n < list.Count; n++)
                        if (visuallyOverlaps(uid, list[n].uid)) { target = n; break; }
                    break;
                case PalaceLayerOp.Down:
                    target = Math.Max(i - 1, 0);
                    for (int n = i - 1; n >= 0; n--)
                        if (visuallyOverlaps(uid, list[n].uid)) { target = n; break; }
                    break;
            }
            if (target == i) return false;
            list.RemoveAt(i);
            list.Insert(target, me);
            return true;
        }

        /// <summary>
        /// Repairs a loaded layout after content changed: removes unknown or duplicate items, relocates
        /// items that no longer fit, and adds new default items. Items with no free space are skipped.
        /// </summary>
        public static PalaceLayout Sanitize(PalaceLayout loaded, PalaceLayout defaults, int cols, int rows,
            Func<string, bool> defExists, Func<string, PalaceFootprint> footprintOf, int horizontalInset = 0)
        {
            var result = new PalaceLayout();
            var seen = new HashSet<string>();
            if (loaded != null)
                foreach (var item in loaded.items)
                {
                    if (item == null || string.IsNullOrEmpty(item.uid) || !defExists(item.defId) || !seen.Add(item.uid)) continue;
                    TryAdd(result, item.Clone(), cols, rows, footprintOf, horizontalInset);
                }
            for (int i = 0; i < defaults.items.Count; i++)
            {
                var d = defaults.items[i];
                if (seen.Contains(d.uid) || !defExists(d.defId)) continue;
                TryAdd(result, d.Clone(), cols, rows, footprintOf, horizontalInset);
            }
            return result;
        }

        static void TryAdd(PalaceLayout layout, PalacePlacedItem item, int cols, int rows, Func<string, PalaceFootprint> footprintOf, int horizontalInset)
        {
            var f = footprintOf(item.defId).Turned(item.rot);
            if (!CanPlace(layout, item.uid, f, item.x, item.y, cols, rows, footprintOf, horizontalInset))
            {
                if (!FindFreeCell(layout, item.uid, f, item.x, item.y, cols, rows, footprintOf, out int fx, out int fy, horizontalInset)) return;
                item.x = fx; item.y = fy;
            }
            if (f.isFloor) layout.items.Insert(CountFloor(layout, footprintOf), item);
            else layout.items.Add(item);
        }

        static int CountFloor(PalaceLayout layout, Func<string, PalaceFootprint> footprintOf)
        {
            int n = 0;
            foreach (var i in layout.items) if (footprintOf(i.defId).isFloor) n++;
            return n;
        }
    }

    /// <summary>Bounded undo/redo of layout snapshots.</summary>
    public class PalaceHistory
    {
        readonly int limit;
        readonly List<PalaceLayout> undo = new List<PalaceLayout>();
        readonly List<PalaceLayout> redo = new List<PalaceLayout>();

        public PalaceHistory(int limit) { this.limit = Math.Max(1, limit); }

        public bool CanUndo => undo.Count > 0;
        public bool CanRedo => redo.Count > 0;

        public void Record(PalaceLayout before)
        {
            undo.Add(before);
            if (undo.Count > limit) undo.RemoveAt(0);
            redo.Clear();
        }

        public PalaceLayout Undo(PalaceLayout current) => Step(undo, redo, current);
        public PalaceLayout Redo(PalaceLayout current) => Step(redo, undo, current);

        static PalaceLayout Step(List<PalaceLayout> from, List<PalaceLayout> to, PalaceLayout current)
        {
            if (from.Count == 0) return current;
            to.Add(current);
            var r = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            return r;
        }
    }
}
