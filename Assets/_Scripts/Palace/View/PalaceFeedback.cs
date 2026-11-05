using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AvrinGames.Palace
{
    /// <summary>Sounds, haptics and dust puffs in one place, so they're easy to tune or replace.</summary>
    public class PalaceFeedback : MonoBehaviour
    {
        /// <summary>Connect this to the game's sound setting.</summary>
        public static bool SoundEnabled = true;

        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip liftClip, dropClip, tickClip, errorClip, flipClip;
        [SerializeField] RectTransform fxLayer;
        [SerializeField] Sprite puffSprite;
        [SerializeField] int puffCount = 9;
        [SerializeField] Color puffColor = new Color(0.93f, 0.85f, 0.7f, 0.75f);

        readonly List<Image> pool = new List<Image>();

        void Play(AudioClip clip, float volume = 1f, float pitchJitter = 0.06f)
        {
            if (!SoundEnabled || clip == null || audioSource == null) return;
            audioSource.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            audioSource.PlayOneShot(clip, volume);
        }

        public void Lift() { Play(liftClip); PalaceHaptics.Vibrate(18); }
        public void Tick() { Play(tickClip, 0.6f); PalaceHaptics.Vibrate(4); }
        public void Error() { Play(errorClip); PalaceHaptics.Vibrate(60); }
        public void UiTap() { Play(tickClip, 0.8f, 0.02f); PalaceHaptics.Vibrate(8); }
        public void Flip() { Play(flipClip); PalaceHaptics.Vibrate(10); }

        /// <summary>Thud, vibration and a ring of dust along the footprint's bottom edge (room pixels).</summary>
        public void Drop(Rect footprint)
        {
            Play(dropClip);
            PalaceHaptics.Vibrate(25);
            for (int i = 0; i < puffCount; i++)
            {
                float k = puffCount > 1 ? (float)i / (puffCount - 1) : 0.5f;
                float x = footprint.x + footprint.width * k;
                float y = footprint.yMax - Random.Range(0f, 8f);
                float dir = (k - 0.5f) * 2f;
                Spawn(new Vector2(x, -y), new Vector2(dir * Random.Range(14f, 34f), Random.Range(6f, 26f)));
            }
        }

        void Spawn(Vector2 pos, Vector2 drift)
        {
            var img = GetPuff();
            var rt = img.rectTransform;
            var go = img.gameObject;
            rt.anchoredPosition = pos;
            float size = Random.Range(14f, 30f);
            rt.sizeDelta = new Vector2(size, size);
            go.SetActive(true);

            float life = Random.Range(0.32f, 0.55f);
            Color c = puffColor;
            Vector2 end = pos + drift;
            LeanTween.cancel(go);
            LeanTween.value(go, t =>
                {
                    rt.anchoredPosition = Vector2.LerpUnclamped(pos, end, t);
                    float s = Mathf.Lerp(0.6f, 1.5f, t);
                    rt.localScale = new Vector3(s, s, 1f);
                    img.color = new Color(c.r, c.g, c.b, c.a * (1f - t));
                }, 0f, 1f, life)
                .setEase(LeanTweenType.easeOutQuad)
                .setOnComplete(() => go.SetActive(false));
        }

        Image GetPuff()
        {
            foreach (var p in pool)
                if (!p.gameObject.activeSelf) return p;
            var go = new GameObject("Puff", typeof(RectTransform));
            go.transform.SetParent(fxLayer, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            var img = go.AddComponent<Image>();
            img.sprite = puffSprite;
            img.raycastTarget = false;
            pool.Add(img);
            return img;
        }

        void OnDestroy()
        {
            foreach (var p in pool)
                if (p != null) LeanTween.cancel(p.gameObject);
        }
    }
}
