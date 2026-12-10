using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>Attach to the object containing an Image OR SpriteRenderer.</summary>
[DisallowMultipleComponent]
public sealed class PalaceItemFlashUpgradeEffect : MonoBehaviour
{
    [Tooltip("A material using Palace/UpgradeFlash. Assign it here; the script creates a private copy.")]
    [SerializeField] private Material effectMaterial;
    [SerializeField, Min(0.01f)] private float riseDuration = 0.22f;
    [SerializeField, Min(0f)] private float holdDuration = 0.10f;
    [SerializeField, Min(0.01f)] private float fadeDuration = 0.55f;
    [SerializeField] private Color flashColor = new Color(1f, 0.96f, 0.8f, 1f);
    [SerializeField] private bool useUnscaledTime = true;
    [Header("Glow")]
    [SerializeField] private bool enableGlow = true;
    [SerializeField] private Color glowColor = new Color(1f, 0.75f, 0.25f, 1f);
    [Tooltip("Glow radius in UI units for Images, or texture pixels for SpriteRenderers.")]
    [SerializeField, Min(0f)] private float glowRadius = 16f;
    [SerializeField, Range(0f, 3f)] private float glowIntensity = 2f;
    [Tooltip("Called at full white. Optional place to update item data or play particles.")]
    public UnityEvent onPeak = new UnityEvent();
    public UnityEvent onFinished = new UnityEvent();

    private static readonly int Flash = Shader.PropertyToID("_Flash");
    private static readonly int FlashColor = Shader.PropertyToID("_FlashColor");
    private static readonly int GlowColor = Shader.PropertyToID("_GlowColor");
    private static readonly int GlowIntensity = Shader.PropertyToID("_GlowIntensity");
    private PalaceUpgradeGlow uiGlow;
    private GameObject spriteGlowObject;
    private MeshRenderer spriteGlowRenderer;
    private Mesh spriteGlowMesh;
    private MaterialPropertyBlock spriteGlowProperties;
    private Sprite glowSprite;
    private float builtGlowRadius = -1f;
    private SpriteRenderer spriteRenderer;
    private Image image;
    private Material originalMaterial;
    private Material instance;
    private Coroutine routine;
    private int playVersion;
    private float amount;

    private void Awake()
    {
        image = GetComponent<Image>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        if ((image == null && spriteRenderer == null) || effectMaterial == null ||
            !effectMaterial.HasProperty(Flash))
        {
            Debug.LogError("Assign a Palace/UpgradeFlash material and attach this component to an Image or SpriteRenderer.", this);
            enabled = false;
            return;
        }
        instance = new Material(effectMaterial);
        instance.name = effectMaterial.name + " (Upgrade Instance)";
        originalMaterial = image != null ? image.material : spriteRenderer.sharedMaterial;
        if (image != null) image.material = instance;
        else spriteRenderer.sharedMaterial = instance;
        if (image != null)
        {
            uiGlow = gameObject.AddComponent<PalaceUpgradeGlow>();
            uiGlow.hideFlags = HideFlags.HideInInspector | HideFlags.DontSave;
        }
        else
        {
            spriteGlowObject = new GameObject("Upgrade Glow", typeof(MeshFilter), typeof(MeshRenderer));
            spriteGlowObject.hideFlags = HideFlags.HideAndDontSave;
            spriteGlowObject.transform.SetParent(transform, false);
            spriteGlowMesh = new Mesh { name = "Upgrade Glow", hideFlags = HideFlags.HideAndDontSave };
            spriteGlowObject.GetComponent<MeshFilter>().sharedMesh = spriteGlowMesh;
            spriteGlowRenderer = spriteGlowObject.GetComponent<MeshRenderer>();
            spriteGlowRenderer.sharedMaterial = instance;
            spriteGlowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            spriteGlowRenderer.receiveShadows = false;
            spriteGlowProperties = new MaterialPropertyBlock();
        }
        SetAmount(0f);
    }

    // Connect a UI Button or Animation Event to this method.
    public void PlayUpgrade() { Play(null); }

    // The new level sprite is revealed during the white flash.
    public void Play(Sprite upgradedSprite)
    {
        if (!isActiveAndEnabled || instance == null) return;
        CancelUpgrade();
        int version = playVersion;
        routine = StartCoroutine(Animate(upgradedSprite, version));
    }

    public void CancelUpgrade()
    {
        playVersion++;
        if (routine != null) StopCoroutine(routine);
        routine = null;
        SetAmount(0f);
    }

    private IEnumerator Animate(Sprite upgradedSprite, int version)
    {
        yield return Ramp(0f, 1f, riseDuration);
        if (upgradedSprite != null)
        {
            if (image != null) image.sprite = upgradedSprite;
            else spriteRenderer.sprite = upgradedSprite;
        }
        onPeak.Invoke();
        if (version != playVersion) yield break;
        float elapsed = 0f;
        while (elapsed < holdDuration)
        {
            yield return null;
            elapsed += DeltaTime;
        }
        yield return Ramp(1f, 0f, fadeDuration);
        routine = null;
        onFinished.Invoke();
    }

    private float DeltaTime => useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;

    private IEnumerator Ramp(float from, float to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            SetAmount(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / duration)));
            yield return null;
            elapsed += DeltaTime;
        }
        SetAmount(to);
    }

    private void SetAmount(float value)
    {
        amount = value;
        UpdateGlow();
        Apply(instance);
        // A UI Mask may create a derived stencil material.
        if (image != null && instance != null) Apply(image.materialForRendering);
    }

    private void Apply(Material material)
    {
        if (material == null) return;
        material.SetFloat(Flash, amount);
        material.SetColor(FlashColor, flashColor);
        material.SetColor(GlowColor, glowColor);
        material.SetFloat(GlowIntensity, enableGlow ? glowIntensity : 0f);
    }

    private void LateUpdate()
    {
        UpdateGlow();
        Apply(instance);
        // Keep newly rebuilt UI stencil materials in sync.
        if (image != null && instance != null) Apply(image.materialForRendering);
    }

    private void UpdateGlow()
    {
        bool visible = isActiveAndEnabled && enableGlow && amount > 0f && glowIntensity > 0f && glowRadius > 0f;
        if (uiGlow != null) uiGlow.Configure(glowRadius, visible);
        if (spriteGlowRenderer == null) return;
        spriteGlowRenderer.enabled = visible && spriteRenderer.enabled && spriteRenderer.sprite != null;
        if (!spriteGlowRenderer.enabled) return;
        Sprite sprite = spriteRenderer.sprite;
        if (glowSprite != sprite || !Mathf.Approximately(builtGlowRadius, glowRadius))
        {
            PalaceUpgradeGlow.BuildSpriteMesh(spriteGlowMesh, sprite, glowRadius);
            glowSprite = sprite;
            builtGlowRadius = glowRadius;
        }
        spriteGlowObject.layer = gameObject.layer;
        spriteGlowObject.transform.localScale = new Vector3(spriteRenderer.flipX ? -1f : 1f,
            spriteRenderer.flipY ? -1f : 1f, 1f);
        spriteGlowRenderer.sortingLayerID = spriteRenderer.sortingLayerID;
        spriteGlowRenderer.sortingOrder = Mathf.Max(short.MinValue, spriteRenderer.sortingOrder - 1);
        spriteGlowProperties.SetTexture("_MainTex", sprite.texture);
        spriteGlowProperties.SetColor("_RendererColor", spriteRenderer.color);
        Texture2D alpha = sprite.associatedAlphaSplitTexture;
        spriteGlowProperties.SetFloat("_EnableExternalAlpha", alpha != null ? 1f : 0f);
        if (alpha != null)
        {
            spriteGlowProperties.SetTexture("_AlphaTex", alpha);
            instance.EnableKeyword("ETC1_EXTERNAL_ALPHA");
        }
        spriteGlowRenderer.SetPropertyBlock(spriteGlowProperties);
    }

    private void OnDisable() { CancelUpgrade(); }

    private void OnDestroy()
    {
        if (uiGlow != null) Destroy(uiGlow);
        if (spriteGlowObject != null) Destroy(spriteGlowObject);
        if (spriteGlowMesh != null) Destroy(spriteGlowMesh);
        if (instance == null) return;
        if (image != null && image.material == instance) image.material = originalMaterial;
        if (spriteRenderer != null && spriteRenderer.sharedMaterial == instance)
            spriteRenderer.sharedMaterial = originalMaterial;
        Destroy(instance);
    }
}
