using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Win screen confetti: two bursts, then a rain that lasts until the panel closes. Drawn with
/// the sheet of the Super Confetti FX package.
/// The game canvas is Screen Space - Overlay, where particle systems are invisible, so the pieces
/// are a UI mesh. It sits between the dark overlay and the panel content: it can never cover text
/// or buttons. Only plain paper shapes are used, not the seasonal ones (hearts, stars, pumpkins...).
/// </summary>
[RequireComponent(typeof(Canvas), typeof(CanvasRenderer))]
public sealed class WinConfetti : MaskableGraphic
{
    private const string ResourcePath = "WinConfetti/WinConfetti";
    private const string ContentName = "GameWonPanel";

    [SerializeField] private Texture2D sheet;
    [SerializeField] private bool playOnEnable = true;
    [SerializeField, Min(0.1f)] private float playbackSpeed = 1f;
    [Header("Amount")]
    [SerializeField, Range(0, 60)] private int firstBurstPerSide = 39;
    [SerializeField, Range(0, 60)] private int secondBurstPerSide = 18;
    [Tooltip("Rain pieces in the air at once.")]
    [SerializeField, Range(0, 120)] private int rainPieces = 72;
    [Header("Timing (seconds)")]
    [SerializeField] private float startDelay = 0.3f;
    [SerializeField] private float secondBurstDelay = 0.55f;
    [SerializeField] private float rainDelay = 1f;
    [Header("Look")]
    [Tooltip("Piece size as a fraction of the screen's short side.")]
    [SerializeField] private Vector2 pieceSize = new Vector2(0.018f, 0.03f);
    [Tooltip("Repeat a color to make it more common.")]
    [SerializeField] private Color[] palette =
    {
        new Color32(255, 196, 31, 255), new Color32(255, 196, 31, 255), new Color32(255, 196, 31, 255), // royal gold
        new Color32(255, 230, 138, 255), new Color32(255, 230, 138, 255),                               // champagne
        new Color32(140, 58, 255, 255), new Color32(140, 58, 255, 255), new Color32(140, 58, 255, 255), // royal purple
        new Color32(190, 130, 255, 255),                                                                // amethyst
        new Color32(233, 64, 200, 255),                                                                 // magenta
        new Color32(255, 84, 140, 255),                                                                 // rose
        new Color32(38, 208, 206, 255)                                                                  // turquoise
    };

    // Positions and speeds are fractions of the rect, so every aspect ratio looks the same.
    private const float Drag = 1.7f;
    private const float Gravity = 0.3f;
    private const float FadeSeconds = 0.8f;
    private const float MaxStep = 0.05f;
    private const float RainLife = 5.8f;

    private struct Piece
    {
        public Vector2 position, velocity, size;
        public float delay, age, life;
        public float angle, spin, flip, flipSpeed, sway, swaySpeed;
        public Rect uv;
        public Color color;
        public bool rain;
    }

    private Piece[] pieces;
    private bool playing;

    public override Texture mainTexture => sheet != null ? sheet : base.mainTexture;

    /// <summary>Adds the confetti to the win panel; it plays every time the panel opens.</summary>
    public static void Attach(GameObject winPanel)
    {
        if (winPanel == null || winPanel.GetComponentInChildren<WinConfetti>(true) != null) return;
        var prefab = Resources.Load<WinConfetti>(ResourcePath);
        if (prefab == null) return;
        var content = winPanel.transform.Find(ContentName);
        var confetti = Instantiate(prefab, winPanel.transform, false);
        confetti.name = prefab.name;
        // Without the content panel fall back to the very back, never in front of text.
        confetti.transform.SetSiblingIndex(content != null ? content.GetSiblingIndex() : 0);
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        raycastTarget = false;
        if (Application.isPlaying && playOnEnable) Play();
    }

    protected override void OnDisable()
    {
        Stop();
        base.OnDisable();
    }

    public void Stop()
    {
        playing = false;
        pieces = null;
        SetVerticesDirty();
    }

    public void Play()
    {
        pieces = new Piece[(firstBurstPerSide + secondBurstPerSide) * 2 + rainPieces];
        int next = 0;
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < firstBurstPerSide; i++)
                pieces[next++] = Launch(side, startDelay + Random.Range(0f, 0.12f), 0.3f, 0.75f);
            for (int i = 0; i < secondBurstPerSide; i++)
                pieces[next++] = Launch(side, startDelay + secondBurstDelay + Random.Range(0f, 0.12f), 0.2f, 0.55f);
        }
        // Spread over one lifetime, so recycling the pieces keeps the rain even.
        for (int i = 0; i < rainPieces; i++)
            pieces[next++] = Drop(startDelay + rainDelay + RainLife * i / rainPieces);
        playing = true;
        SetVerticesDirty();
    }

    private Piece Drop(float delay)
    {
        var piece = Create(delay, RainLife + Random.Range(-0.4f, 0.4f));
        piece.position = new Vector2(Random.Range(0.02f, 0.98f), 1.03f);
        piece.velocity = new Vector2(0f, -Gravity / Drag);
        piece.rain = true;
        return piece;
    }

    // Two cannons just outside the lower side edges, aimed up and inwards.
    private Piece Launch(int side, float delay, float minRise, float maxRise)
    {
        var piece = Create(delay, Random.Range(3.4f, 4.6f));
        piece.position = new Vector2(side < 0 ? -0.03f : 1.03f, 0.24f);
        // With linear drag a piece travels about velocity / Drag before it only falls.
        piece.velocity = new Vector2(-side * Random.Range(0.06f, 0.6f), Random.Range(minRise, maxRise) + 0.12f) * Drag;
        return piece;
    }

    private Piece Create(float delay, float life)
    {
        float size = Random.Range(pieceSize.x, pieceSize.y);
        float shape = Random.value;
        // Cells of the 4x4 sheet: square, circle and triangle. Narrow squares read as paper strips.
        Vector2Int cell = shape < 0.72f ? new Vector2Int(0, 3) : shape < 0.9f ? new Vector2Int(1, 3) : new Vector2Int(0, 1);
        float width = shape < 0.45f ? 0.45f : shape < 0.72f ? 0.85f : 0.8f;
        const float inset = 0.008f;
        return new Piece
        {
            delay = delay,
            life = life,
            size = new Vector2(size * width, size),
            angle = Random.Range(0f, Mathf.PI * 2f),
            spin = Random.Range(-2.2f, 2.2f),
            flip = Random.Range(0f, Mathf.PI * 2f),
            flipSpeed = Random.Range(3.5f, 8f),
            sway = Random.Range(0.008f, 0.022f),
            swaySpeed = Random.Range(1.6f, 3f),
            uv = new Rect(cell.x * 0.25f + inset, cell.y * 0.25f + inset, 0.25f - inset * 2f, 0.25f - inset * 2f),
            color = palette != null && palette.Length > 0 ? palette[Random.Range(0, palette.Length)] : Color.white
        };
    }

    private void Update()
    {
        Advance(Time.unscaledDeltaTime);
    }

    private void Advance(float deltaTime)
    {
        if (!playing) return;
        float step = Mathf.Min(deltaTime, MaxStep) * playbackSpeed;
        float keep = Mathf.Exp(-Drag * step);
        bool alive = false;
        for (int i = 0; i < pieces.Length; i++)
        {
            ref Piece p = ref pieces[i];
            if (p.delay > 0f) { p.delay -= step; alive = true; continue; }
            if (p.age >= p.life)
            {
                if (!p.rain) continue;
                p = Drop(0f);
            }
            alive = true;
            p.age += step;
            p.velocity.y -= Gravity * step;
            p.velocity *= keep;
            p.position += p.velocity * step;
            p.angle += p.spin * step;
            p.flip += p.flipSpeed * step;
        }
        playing = alive;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (!playing || pieces == null || sheet == null) return;
        Rect area = rectTransform.rect;
        float shortSide = Mathf.Min(area.width, area.height);
        for (int i = 0; i < pieces.Length; i++)
        {
            Piece p = pieces[i];
            if (p.delay > 0f || p.age >= p.life) continue;

            float sway = Mathf.Sin(p.age * p.swaySpeed + p.flip * 0.1f) * p.sway * Mathf.Min(p.age, 1f);
            Vector2 center = new Vector2(
                area.xMin + (p.position.x + sway) * area.width,
                area.yMin + p.position.y * area.height);

            // Tumbling paper: squash one axis and darken the back side.
            float facing = Mathf.Cos(p.flip);
            float light = Mathf.Lerp(0.7f, 1f, facing * 0.5f + 0.5f);
            Color c = p.color * color;
            c = new Color(c.r * light, c.g * light, c.b * light, c.a * Mathf.Clamp01((p.life - p.age) / FadeSeconds));

            float sin = Mathf.Sin(p.angle), cos = Mathf.Cos(p.angle);
            Vector2 half = p.size * (shortSide * 0.5f);
            float tall = half.y * Mathf.Max(0.12f, Mathf.Abs(facing));
            Vector2 right = new Vector2(cos, sin) * half.x;
            Vector2 up = new Vector2(-sin, cos) * tall;

            int first = vh.currentVertCount;
            vh.AddVert(center - right - up, c, new Vector2(p.uv.xMin, p.uv.yMin));
            vh.AddVert(center - right + up, c, new Vector2(p.uv.xMin, p.uv.yMax));
            vh.AddVert(center + right + up, c, new Vector2(p.uv.xMax, p.uv.yMax));
            vh.AddVert(center + right - up, c, new Vector2(p.uv.xMax, p.uv.yMin));
            vh.AddTriangle(first, first + 1, first + 2);
            vh.AddTriangle(first, first + 2, first + 3);
        }
    }
}
