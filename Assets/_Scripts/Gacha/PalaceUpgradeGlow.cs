using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace AvrinGames.Palace
{
    /// <summary>Bakes silhouette distance once, then draws a flowing shader aura behind the item.</summary>
    [AddComponentMenu("UI/Palace Upgrade Glow")]
    [DisallowMultipleComponent]
    public sealed class PalaceUpgradeGlow : MaskableGraphic
    {
        [SerializeField] private Image sourceImage;
        [SerializeField] private Shader silhouetteBakeShader;
        [SerializeField, Range(4f, 64f)] private float glowRadius = 36f;
        [SerializeField, Range(0f, 1f)] private float phaseOffset;

        private static readonly int GlowTime = Shader.PropertyToID("_PalaceUpgradeGlowTime");
        private static readonly int SourceTexture = Shader.PropertyToID("_SourceTex");
        private static readonly int AlphaTexture = Shader.PropertyToID("_AlphaTex");
        private static readonly int ExternalAlpha = Shader.PropertyToID("_EnableExternalAlpha");
        private static readonly int Spread = Shader.PropertyToID("_Spread");
        private static readonly int SourceMask = Shader.PropertyToID("_SourceMask");
        private static readonly int JumpStep = Shader.PropertyToID("_PalaceGlowJumpStep");
        private static int clockFrame = -1;

        private Sprite bakedSprite;
        private Texture bakedTexture;
        private Rect bakedSourceRect, expandedRect;
        private float bakedRadius, sourceAlpha = -1f;
        private RenderTexture glowField;
        private Material bakeMaterial;
        private Mesh silhouetteMesh;

        public override Texture mainTexture => glowField ? glowField : Texture2D.whiteTexture;

        protected override void OnEnable()
        {
            raycastTarget = false;
            base.OnEnable();
            RefreshSilhouette();
        }

        private void LateUpdate()
        {
            // One shared shader clock; animation needs no material instances or per-frame mesh rebuilding.
            if (clockFrame != Time.frameCount)
            {
                clockFrame = Time.frameCount;
                Shader.SetGlobalFloat(GlowTime, Time.unscaledTime);
            }
            RefreshSilhouette();
        }

        private void RefreshSilhouette()
        {
            var sprite = sourceImage ? sourceImage.overrideSprite : null;
            if (!sprite && sourceImage) sprite = sourceImage.sprite;
            if (!sourceImage || !sourceImage.enabled || !sprite || !material || !silhouetteBakeShader ||
                material.shader.name != "UI/Palace/UpgradeAvailableGlow")
            {
                if (glowField) { ReleaseField(); SetAllDirty(); }
                return;
            }

            Rect sourceRect = DrawingRect(sprite);
            if (sourceRect.width <= 0f || sourceRect.height <= 0f) return;
            float radius = Mathf.Clamp(glowRadius, 4f, 64f);
            if (!glowField || !glowField.IsCreated() || bakedSprite != sprite || bakedTexture != sprite.texture ||
                bakedSourceRect != sourceRect || !Mathf.Approximately(bakedRadius, radius))
            {
                Bake(sprite, sourceRect, radius);
                SetAllDirty();
            }
            if (!Mathf.Approximately(sourceAlpha, sourceImage.color.a))
            {
                sourceAlpha = sourceImage.color.a;
                SetVerticesDirty();
            }
        }

        private Rect DrawingRect(Sprite sprite)
        {
            Rect rect = sourceImage.GetPixelAdjustedRect();
            if (!sourceImage.preserveAspect || rect.width <= 0f || rect.height <= 0f) return rect;
            float aspect = sprite.rect.width / sprite.rect.height;
            Vector2 pivot = sourceImage.rectTransform.pivot;
            if (aspect > rect.width / rect.height)
            {
                float height = rect.width / aspect;
                rect.y += (rect.height - height) * pivot.y;
                rect.height = height;
            }
            else
            {
                float width = rect.height * aspect;
                rect.x += (rect.width - width) * pivot.x;
                rect.width = width;
            }
            return rect;
        }

        private void Bake(Sprite sprite, Rect sourceRect, float radius)
        {
            ReleaseField();
            bakedSprite = sprite;
            bakedTexture = sprite.texture;
            bakedSourceRect = sourceRect;
            bakedRadius = radius;
            float padding = radius + 2f;
            expandedRect = Rect.MinMaxRect(sourceRect.xMin - padding, sourceRect.yMin - padding,
                sourceRect.xMax + padding, sourceRect.yMax + padding);

            // Dimensions are multiples of four, with a maximum of 512 pixels on the longest side.
            float scale = 512f / Mathf.Max(expandedRect.width, expandedRect.height);
            int width = RoundToFour(expandedRect.width * scale);
            int height = RoundToFour(expandedRect.height * scale);
            glowField = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = "Palace Upgrade Aura Field",
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            glowField.Create();

            if (!bakeMaterial) bakeMaterial = new Material(silhouetteBakeShader) { hideFlags = HideFlags.HideAndDontSave };
            bakeMaterial.SetTexture(SourceTexture, sprite.texture);
            bakeMaterial.SetTexture(AlphaTexture, sprite.associatedAlphaSplitTexture);
            bakeMaterial.SetFloat(ExternalAlpha, sprite.associatedAlphaSplitTexture ? 1f : 0f);
            bakeMaterial.SetVector(Spread, new Vector4(radius / expandedRect.width, radius / expandedRect.height, 0f, 0f));

            if (!silhouetteMesh) silhouetteMesh = new Mesh { name = "Palace Upgrade Silhouette", hideFlags = HideFlags.HideAndDontSave };
            silhouetteMesh.Clear();
            Vector2[] vertices = sprite.vertices;
            Vector3[] positions = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector2 pixel = vertices[i] * sprite.pixelsPerUnit + sprite.pivot;
                Vector2 point = sourceRect.position + Vector2.Scale(pixel / sprite.rect.size, sourceRect.size);
                positions[i] = new Vector3((point.x - expandedRect.xMin) / expandedRect.width * 2f - 1f,
                    (point.y - expandedRect.yMin) / expandedRect.height * 2f - 1f, 0f);
            }
            ushort[] triangles = sprite.triangles;
            int[] indices = new int[triangles.Length];
            for (int i = 0; i < indices.Length; i++) indices[i] = triangles[i];
            silhouetteMesh.vertices = positions;
            silhouetteMesh.uv = sprite.uv;
            silhouetteMesh.triangles = indices;

            var mask = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            mask.filterMode = FilterMode.Bilinear;
            mask.wrapMode = TextureWrapMode.Clamp;
            var seedFormat = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)
                ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32;
            var seedsA = RenderTexture.GetTemporary(width, height, 0, seedFormat, RenderTextureReadWrite.Linear);
            var seedsB = RenderTexture.GetTemporary(width, height, 0, seedFormat, RenderTextureReadWrite.Linear);
            seedsA.filterMode = seedsB.filterMode = FilterMode.Point;
            seedsA.wrapMode = seedsB.wrapMode = TextureWrapMode.Clamp;
            bakeMaterial.SetTexture(SourceMask, mask);
            var commands = new CommandBuffer { name = "Bake Palace Upgrade Aura" };
            var previousTarget = RenderTexture.active;
            try
            {
                commands.SetRenderTarget(mask);
                commands.ClearRenderTarget(false, true, Color.clear);
                // Capture only the sprite mesh at its original UVs: adjacent atlas sprites cannot bleed in.
                commands.DrawMesh(silhouetteMesh, Matrix4x4.identity, bakeMaterial, 0, 0);
                commands.Blit(mask, seedsA, bakeMaterial, 1);
                RenderTexture current = seedsA, next = seedsB;
                // Jump flooding gives a smooth distance falloff instead of repeated silhouette bands.
                for (int step = Mathf.NextPowerOfTwo(Mathf.Max(width, height)) / 2; step > 0; step >>= 1)
                {
                    commands.SetGlobalVector(JumpStep, new Vector4((float)step / width, (float)step / height, 0f, 0f));
                    commands.Blit(current, next, bakeMaterial, 2);
                    (current, next) = (next, current);
                }
                commands.Blit(current, glowField, bakeMaterial, 3);
                Graphics.ExecuteCommandBuffer(commands);
            }
            finally
            {
                RenderTexture.active = previousTarget;
                commands.Release();
                RenderTexture.ReleaseTemporary(mask);
                RenderTexture.ReleaseTemporary(seedsA);
                RenderTexture.ReleaseTemporary(seedsB);
            }
        }

        private static int RoundToFour(float value) => Mathf.Clamp(Mathf.CeilToInt(value / 4f) * 4, 4, 512);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!glowField || !sourceImage || !sourceImage.enabled) return;
            Matrix4x4 transform = rectTransform.worldToLocalMatrix * sourceImage.rectTransform.localToWorldMatrix;
            AddVertex(mesh, transform, expandedRect.xMin, expandedRect.yMin, 0f, 0f);
            AddVertex(mesh, transform, expandedRect.xMin, expandedRect.yMax, 0f, 1f);
            AddVertex(mesh, transform, expandedRect.xMax, expandedRect.yMax, 1f, 1f);
            AddVertex(mesh, transform, expandedRect.xMax, expandedRect.yMin, 1f, 0f);
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(2, 3, 0);
        }

        private void AddVertex(VertexHelper mesh, Matrix4x4 transform, float x, float y, float u, float v)
        {
            UIVertex vertex = UIVertex.simpleVert;
            vertex.position = transform.MultiplyPoint3x4(new Vector3(x, y, 0f));
            Color tint = color;
            tint.a *= sourceImage.color.a;
            vertex.color = tint;
            vertex.uv0 = new Vector4(u, v, 0f, phaseOffset);
            mesh.AddVert(vertex);
        }

        private void ReleaseField()
        {
            if (!glowField) return;
            glowField.Release();
            Dispose(glowField);
            glowField = null;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            ReleaseField();
            Dispose(bakeMaterial);
            Dispose(silhouetteMesh);
            bakeMaterial = null;
            silhouetteMesh = null;
        }

        private static void Dispose(Object resource)
        {
            if (!resource) return;
            if (Application.isPlaying) Destroy(resource);
            else DestroyImmediate(resource);
        }
    }
}
