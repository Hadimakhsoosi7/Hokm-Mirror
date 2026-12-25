using System;
using UnityEngine;

namespace AvrinGames.Palace
{
    /// <summary>
    /// Owns the palace state and all commands. Views listen to its events.
    /// Hook future tap behavior to <see cref="ItemTapped"/>.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class PalaceController : MonoBehaviour
    {
        [SerializeField] PalaceConfig config;

        /// <summary>Set before this component's Awake runs to replace local saving (e.g. with a server).</summary>
        public static IPalaceStorage StorageOverride;

        public event Action LayoutChanged;
        public event Action SelectionChanged;
        public event Action EditModeChanged;
        public event Action SlotsChanged;
        /// <summary>Single tap outside arrangement mode. Nothing is subscribed yet by design.</summary>
        public event Action<PalacePlacedItem, PalaceItemDefinition> ItemTapped;

        public PalaceConfig Config => config;
        public PalaceLayout Layout { get; private set; }
        public PalaceHistory History { get; private set; }
        public PalaceSaveData Save { get; private set; }
        public bool IsEditMode { get; private set; }
        public string SelectedUid { get; private set; }
        /// <summary>While true, commands from buttons are ignored (a drag is in progress).</summary>
        public bool InputLocked
        {
            get => inputLocked;
            set
            {
                if (inputLocked == value) return;
                inputLocked = value;
                InputLockChanged?.Invoke();
            }
        }
        bool inputLocked;
        public event Action InputLockChanged;

        IPalaceStorage storage;
        PalaceLayout defaults;
        internal bool IsDraft { get; private set; }

        // The menu owns persistence. Its board edits a private working copy until confirmation.
        internal void ConfigureDraft(PalaceConfig settings)
        {
            config = settings;
            IsDraft = true;
        }

        internal void RestoreDraft(PalaceLayout saved)
        {
            History = new PalaceHistory(config.undoLimit);
            Layout = Repair(saved);
            LayoutChanged?.Invoke();
        }

        void Awake()
        {
            if (config == null) { Debug.LogError("[Palace] Config is missing.", this); enabled = false; return; }
            defaults = config.BuildDefaultLayout();
            if (IsDraft)
            {
                RestoreDraft(null);
                return;
            }
            storage = StorageOverride ?? new PlayerPrefsPalaceStorage(config.saveKey);
            History = new PalaceHistory(config.undoLimit);
            LoadSave();
        }

        void LoadSave()
        {
            Save = storage.Load() ?? new PalaceSaveData();
            Layout = Repair(Save.current);
            Save.current = Layout;
            while (Save.slots.Count < config.slotCount) Save.slots.Add(new PalaceSlot());
            if (Save.slots.Count > config.slotCount) Save.slots.RemoveRange(config.slotCount, Save.slots.Count - config.slotCount);
            foreach (var s in Save.slots)
                if (s.used) s.layout = Repair(s.layout);
            if (Save.activeSlot >= Save.slots.Count || (Save.activeSlot >= 0 && !Save.slots[Save.activeSlot].used))
                Save.activeSlot = -1;
        }

        PalaceLayout Repair(PalaceLayout layout) =>
            PalaceRules.Sanitize(layout, defaults, config.columns, config.rows, config.HasItem, config.FootprintOf, config.horizontalInset);

        void Persist()
        {
            if (IsDraft) return;
            Save.current = Layout;
            storage.Save(Save);
        }

        // ---- Queries ----

        public bool CanPlace(string uid, string defId, int x, int y) =>
            PalaceRules.CanPlace(Layout, uid, config.FootprintOf(defId).Turned(Layout.Find(uid)?.rot ?? 0), x, y, config.columns, config.rows, config.FootprintOf, config.horizontalInset);

        public bool IsActiveSlotDirty =>
            Save.activeSlot < 0 || !Save.slots[Save.activeSlot].layout.SameAs(Layout);

        // ---- Mode and selection ----

        public void SetEditMode(bool on)
        {
            if (IsEditMode == on || InputLocked) return;
            IsEditMode = on;
            if (!on) Select(null);
            EditModeChanged?.Invoke();
        }

        /// <summary>Called by the interaction layer when a hold begins; bypasses the input lock.</summary>
        public void EnterEditFromHold()
        {
            if (IsEditMode) return;
            IsEditMode = true;
            EditModeChanged?.Invoke();
        }

        public void Select(string uid)
        {
            if (SelectedUid == uid) return;
            SelectedUid = uid;
            SelectionChanged?.Invoke();
        }

        public void RaiseItemTapped(string uid)
        {
            var item = Layout.Find(uid);
            if (item != null) ItemTapped?.Invoke(item, config.GetItem(item.defId));
        }

        // ---- Commands (all undoable) ----

        void Commit(PalaceLayout before)
        {
            if (before.SameAs(Layout)) return;
            History.Record(before);
            Persist();
            LayoutChanged?.Invoke();
        }

        public bool MoveItem(string uid, int x, int y)
        {
            var item = Layout.Find(uid);
            if (item == null || !CanPlace(uid, item.defId, x, y)) return false;
            var before = Layout.Clone();
            item.x = x; item.y = y;
            Commit(before);
            return true;
        }

        public void ToggleFlip(string uid)
        {
            if (InputLocked) return;
            var item = Layout.Find(uid);
            if (item == null) return;
            var before = Layout.Clone();
            item.flip = !item.flip;
            Commit(before);
        }

        /// <summary>Turns an item a quarter clockwise around its center, moving furniture that is in the way.</summary>
        public bool Rotate(string uid)
        {
            if (InputLocked) return false;
            var item = Layout.Find(uid);
            var def = item != null ? config.GetItem(item.defId) : null;
            if (def == null || def.rotation == PalaceRotation.None) return false;
            var before = Layout.Clone();
            var old = def.Footprint.Turned(item.rot);
            item.rot = (item.rot + 1) & 3;
            var turned = def.Footprint.Turned(item.rot);
            if (turned.w != old.w && !PalaceRules.PlaceAndPush(Layout, item,
                    item.x + (old.w - turned.w) / 2, item.y + (old.h - turned.h) / 2,
                    config.columns, config.rows, config.FootprintOf, config.horizontalInset))
            {
                Layout = before;
                return false;
            }
            Commit(before);
            return true;
        }

        public bool ChangeLayer(string uid, PalaceLayerOp op)
        {
            if (InputLocked) return false;
            var before = Layout.Clone();
            if (!PalaceRules.ChangeLayer(Layout, uid, op, VisuallyOverlap)) return false;
            Commit(before);
            return true;
        }

        bool VisuallyOverlap(string a, string b)
        {
            var ia = Layout.Find(a); var ib = Layout.Find(b);
            var da = config.GetItem(ia.defId); var db = config.GetItem(ib.defId);
            return config.SpriteRect(da, ia.x, ia.y, ia.flip, ia.rot).Overlaps(config.SpriteRect(db, ib.x, ib.y, ib.flip, ib.rot));
        }

        public void Undo()
        {
            if (InputLocked || !History.CanUndo) return;
            Layout = History.Undo(Layout);
            AfterHistoryStep();
        }

        public void Redo()
        {
            if (InputLocked || !History.CanRedo) return;
            Layout = History.Redo(Layout);
            AfterHistoryStep();
        }

        void AfterHistoryStep()
        {
            Persist();
            LayoutChanged?.Invoke();
        }

        public void ResetToDefault()
        {
            if (InputLocked) return;
            var before = Layout;
            Layout = Repair(defaults);
            Commit(before);
        }

        // ---- Slots ----

        public void SaveToSlot(int index)
        {
            if (InputLocked) return;
            var s = Save.slots[index];
            s.used = true;
            s.savedAtTicks = DateTime.UtcNow.Ticks;
            s.layout = Layout.Clone();
            Save.activeSlot = index;
            Persist();
            SlotsChanged?.Invoke();
        }

        public void LoadSlot(int index)
        {
            if (InputLocked || !Save.slots[index].used) return;
            var before = Layout;
            Layout = Save.slots[index].layout.Clone();
            Save.activeSlot = index;
            Commit(before);
            Persist();
            SlotsChanged?.Invoke();
        }

        public void DeleteSlot(int index)
        {
            if (InputLocked) return;
            Save.slots[index] = new PalaceSlot();
            if (Save.activeSlot == index) Save.activeSlot = -1;
            Persist();
            SlotsChanged?.Invoke();
        }
    }
}
