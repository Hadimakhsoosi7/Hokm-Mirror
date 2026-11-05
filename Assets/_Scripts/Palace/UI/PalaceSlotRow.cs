using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AvrinGames.Palace
{
    public class PalaceSlotRow : MonoBehaviour
    {
        [SerializeField] PalaceMiniPreview preview;
        [SerializeField] TMP_Text title, subtitle, saveLabel;
        [SerializeField] Button load, save, delete;
        [SerializeField] Image frame;
        [SerializeField] GameObject emptyMark;

        public event Action LoadClicked, SaveClicked, DeleteClicked;

        void Awake()
        {
            load.onClick.AddListener(() => LoadClicked?.Invoke());
            save.onClick.AddListener(() => SaveClicked?.Invoke());
            delete.onClick.AddListener(() => DeleteClicked?.Invoke());
        }

        public void Bind(PalaceConfig cfg, int index, PalaceSlot slot, bool active, bool dirty)
        {
            title.text = $"اسلات {PalaceText.Digits(index + 1)}" + (active ? (dirty ? " · فعال، تغییر کرده" : " · فعال") : "");
            subtitle.text = slot.used ? PalaceText.Date(slot.savedAtTicks) : "خالی";
            saveLabel.text = slot.used ? "ذخیره روی این" : "ذخیره در این اسلات";
            load.gameObject.SetActive(slot.used);
            delete.gameObject.SetActive(slot.used);
            emptyMark.SetActive(!slot.used);
            preview.Show(cfg, slot.used ? slot.layout : null);
            frame.color = active ? new Color(0.94f, 0.76f, 0.42f, 1f) : new Color(0.94f, 0.76f, 0.42f, 0.3f);
        }
    }
}
