using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AvrinGames.Palace
{
    /// <summary>Small static copy of a layout built from Images. Needs no RenderTexture.</summary>
    public class PalaceMiniPreview : MonoBehaviour
    {
        [SerializeField] RectTransform content;
        [SerializeField] Image room;

        readonly List<Image> pool = new List<Image>();

        public void Show(PalaceConfig cfg, PalaceLayout layout)
        {
            room.enabled = layout != null;
            room.sprite = cfg.roomSprite;
            int used = 0;
            if (layout != null)
            {
                float k = content.rect.width / cfg.roomSize.x;
                foreach (var it in layout.items)
                {
                    var def = cfg.GetItem(it.defId);
                    if (def == null) continue;
                    var img = Get(used++);
                    img.sprite = def.sprite;
                    var r = cfg.SpriteRect(def, it.x, it.y, it.flip, it.rot);
                    var rt = img.rectTransform;
                    rt.anchoredPosition = new Vector2(r.center.x * k, -r.center.y * k);
                    rt.sizeDelta = r.size * k;
                    rt.localScale = new Vector3(it.flip ? -1 : 1, 1, 1);
                }
            }
            for (int i = used; i < pool.Count; i++) pool[i].gameObject.SetActive(false);
        }

        Image Get(int i)
        {
            if (i == pool.Count)
            {
                var go = new GameObject("Mini", typeof(RectTransform));
                go.transform.SetParent(content, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                var img = go.AddComponent<Image>();
                img.raycastTarget = false;
                pool.Add(img);
            }
            pool[i].gameObject.SetActive(true);
            return pool[i];
        }
    }
}
