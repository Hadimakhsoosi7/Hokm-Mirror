using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class UIDotParticles : MonoBehaviour
{
    public enum RespawnMode
    {
        BottomEdge,
        CustomPosition,
        RandomInsideRect
    }

    [Header("Respawn")]
    [SerializeField] private RespawnMode respawnMode = RespawnMode.BottomEdge;

    [Tooltip("Used by BottomEdge mode: how far below the area particles start.")]
    [SerializeField] private float respawnMargin = 10f;

    [Tooltip("Used by CustomPosition mode: particles respawn at a random X in this range.")]
    [SerializeField] private Vector2 respawnXRange = new Vector2(-100f, 100f);

    [Tooltip("Used by CustomPosition mode: the local Y position where particles respawn.")]
    [SerializeField] private float respawnY = -200f;

    [Header("Movement")]
    [SerializeField] private Vector2 speedRange = new Vector2(12f, 35f);
    [SerializeField] private float horizontalSway = 18f;
    [SerializeField] private Vector2 lifetimeRange = new Vector2(3f, 7f);

    [Header("Appearance")]
    [SerializeField, Range(0f, 1f)] private float opacity = 0.8f;
    [SerializeField] private Vector2 sizeRange = new Vector2(0.7f, 1.2f);
    [SerializeField] private Vector2 rotationSpeedRange = new Vector2(-25f, 25f);
    [SerializeField] private float twinkleSpeed = 4f;

    private RectTransform area;
    private readonly List<Dot> dots = new List<Dot>();

    private class Dot
    {
        public RectTransform rect;
        public Image image;
        public Color originalColor;
        public Vector3 originalScale;
        public float originalRotation;

        public float age;
        public float lifetime;
        public float startX;
        public float startY;
        public float speed;
        public float sway;
        public float phase;
        public float size;
        public float rotation;
        public float rotationSpeed;
    }

    private void Awake()
    {
        area = GetComponent<RectTransform>();

        // Each dot should be a direct child with an Image component.
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            Image image = child.GetComponent<Image>();
            RectTransform rect = child.GetComponent<RectTransform>();

            if (image == null || rect == null)
                continue;

            Dot dot = new Dot
            {
                rect = rect,
                image = image,
                originalColor = image.color,
                originalScale = child.localScale,
                originalRotation = child.localEulerAngles.z
            };

            dots.Add(dot);
            Spawn(dot, firstSpawn: true);
        }
    }

    private void Update()
    {
        if (area == null)
            return;

        float deltaTime = Time.deltaTime;

        foreach (Dot dot in dots)
        {
            dot.age += deltaTime;

            if (dot.age >= dot.lifetime)
            {
                Spawn(dot, firstSpawn: false);
                continue;
            }

            float x = dot.startX
                    + Mathf.Sin(dot.age * 2f + dot.phase) * dot.sway;
            float y = dot.startY + dot.speed * dot.age;

            Vector3 position = dot.rect.localPosition;
            position.x = x;
            position.y = y;
            dot.rect.localPosition = position;

            float fadeIn = Mathf.Clamp01(dot.age / (dot.lifetime * 0.18f));
            float fadeOut = Mathf.Clamp01(
                (dot.lifetime - dot.age) / (dot.lifetime * 0.25f));

            float twinkle = 0.65f + 0.35f *
                Mathf.Sin(dot.age * twinkleSpeed + dot.phase);

            Color color = dot.originalColor;
            color.a *= opacity * Mathf.Min(fadeIn, fadeOut) * twinkle;
            dot.image.color = color;

            dot.rotation += dot.rotationSpeed * deltaTime;
            dot.rect.localRotation = Quaternion.Euler(0f, 0f, dot.rotation);
            dot.rect.localScale = dot.originalScale * dot.size;
        }
    }

    private void Spawn(Dot dot, bool firstSpawn)
    {
        Rect rect = area.rect;

        dot.lifetime = Random.Range(lifetimeRange.x, lifetimeRange.y);
        dot.speed = Random.Range(speedRange.x, speedRange.y);
        dot.sway = Random.Range(horizontalSway * 0.5f, horizontalSway);
        dot.phase = Random.Range(0f, Mathf.PI * 2f);
        dot.size = Random.Range(sizeRange.x, sizeRange.y);
        dot.rotationSpeed = Random.Range(
            rotationSpeedRange.x, rotationSpeedRange.y);
        dot.rotation = dot.originalRotation;

        if (firstSpawn)
        {
            // Spread the initial dots through the whole area.
            float initialX = Random.Range(rect.xMin, rect.xMax);
            float initialY = Random.Range(rect.yMin, rect.yMax);

            // Stagger their lifetimes while keeping their initial positions.
            dot.age = Random.Range(0f, dot.lifetime * 0.5f);
            dot.startX = initialX
                - Mathf.Sin(dot.age * 2f + dot.phase) * dot.sway;
            dot.startY = initialY - dot.speed * dot.age;
            return;
        }

        dot.age = 0f;

        switch (respawnMode)
        {
            case RespawnMode.BottomEdge:
                dot.startX = Random.Range(rect.xMin, rect.xMax);
                dot.startY = rect.yMin - respawnMargin;
                break;

            case RespawnMode.CustomPosition:
                dot.startX = Random.Range(respawnXRange.x, respawnXRange.y);
                dot.startY = respawnY;
                break;

            case RespawnMode.RandomInsideRect:
                dot.startX = Random.Range(rect.xMin, rect.xMax);
                dot.startY = Random.Range(rect.yMin, rect.yMax);
                break;
        }
    }

    private void OnDisable()
    {
        foreach (Dot dot in dots)
        {
            if (dot.image != null)
                dot.image.color = dot.originalColor;

            if (dot.rect != null)
            {
                dot.rect.localScale = dot.originalScale;
                dot.rect.localRotation =
                    Quaternion.Euler(0f, 0f, dot.originalRotation);
            }
        }
    }
}