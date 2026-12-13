using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace AvrinGames.Palace
{
    // One dynamic mesh for the entire impact. No per-particle objects, tweens or frame allocations.
    public sealed class PalaceLandingDust : MaskableGraphic
    {
        private struct Puff
        {
            public Vector2 origin, drift;
            public float size, delay, duration;
            public bool grain;
        }

        private readonly Puff[] puffs = new Puff[24];
        private Sprite sprite;
        private Vector4 uv;
        private int count;
        private float elapsed, lifetime;

        public override Texture mainTexture => sprite ? sprite.texture : base.mainTexture;

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        internal void Burst(Rect area, Sprite texture, Color tint, int density)
        {
            sprite = texture;
            uv = DataUtility.GetOuterUV(sprite);
            color = tint;
            elapsed = lifetime = 0;
            int clouds = Mathf.Clamp(density + Mathf.RoundToInt((area.width - 110f) / 30f), 5, 14);
            count = clouds + clouds / 2;
            float strength = Mathf.Clamp(Mathf.Sqrt(area.width / 110f), .78f, 1.35f);
            for (int i = 0; i < count; i++)
            {
                bool grain = i >= clouds;
                float side = grain ? Random.Range(-1f, 1f) : 2f * (i + .5f) / clouds - 1f;
                ref var puff = ref puffs[i];
                puff.grain = grain;
                puff.origin = new Vector2(area.center.x + side * area.width * .47f,
                    -area.yMax + Random.Range(0f, 5f));
                puff.drift = new Vector2(side * Random.Range(22f, 44f),
                    grain ? Random.Range(15f, 29f) : Random.Range(6f, 17f)) * strength;
                puff.size = (grain ? Random.Range(3f, 6f) : Random.Range(22f, 35f)) * strength;
                puff.delay = grain ? 0f : Mathf.Abs(side) * .045f + Random.Range(0f, .035f);
                puff.duration = grain ? Random.Range(.23f, .36f) : Random.Range(.34f, .52f);
                lifetime = Mathf.Max(lifetime, puff.delay + puff.duration);
            }
            enabled = true;
            SetVerticesDirty();
        }

        private void Update()
        {
            elapsed += Time.unscaledDeltaTime;
            if (elapsed >= lifetime) enabled = false;
            else SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Vector2 topLeft = new Vector2(rectTransform.rect.xMin, rectTransform.rect.yMax);
            for (int i = 0; i < count; i++)
            {
                ref var puff = ref puffs[i];
                float t = (elapsed - puff.delay) / puff.duration;
                if (t < 0f || t >= 1f) continue;
                float spread = t * (2f - t);
                Vector2 pos = topLeft + puff.origin;
                pos.x += puff.drift.x * spread;
                pos.y += puff.drift.y * (puff.grain ? 4f * t * (1f - t) : t);
                float w = puff.size * (puff.grain ? .5f : .22f + .55f * spread);
                float h = w * (puff.grain ? 1f : .38f + .46f * spread);
                Color tint = Color.Lerp(color, Color.white, puff.grain ? .65f : .3f * spread);
                tint.a *= (1f - t) * (puff.grain ? 1f : Mathf.Min(1f, 12f * t) * .83f);
                int start = mesh.currentVertCount;
                mesh.AddVert(new Vector3(pos.x - w, pos.y - h), tint, new Vector2(uv.x, uv.y));
                mesh.AddVert(new Vector3(pos.x - w, pos.y + h), tint, new Vector2(uv.x, uv.w));
                mesh.AddVert(new Vector3(pos.x + w, pos.y + h), tint, new Vector2(uv.z, uv.w));
                mesh.AddVert(new Vector3(pos.x + w, pos.y - h), tint, new Vector2(uv.z, uv.y));
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start + 2, start + 3, start);
            }
        }
    }
}
