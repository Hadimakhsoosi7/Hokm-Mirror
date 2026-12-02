using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class PalaceCardsManagerVFX : MonoBehaviour
{
    [Serializable]
    public struct CardVisual
    {
        public Sprite cardImage;
        public Sprite itemIcon;
    }

    [SerializeField, Tooltip("Defaults to the PalaceCard child.")]
    private Image cardTemplate;
    [Tooltip("The footer icon the cards fly into.")]
    public RectTransform destination;
    [Tooltip("One flying card per element.")]
    public CardVisual[] cards = Array.Empty<CardVisual>();

    [SerializeField, Min(0f), Tooltip("Seconds between card spawns.")]
    private float spawnInterval = 0.18f;

    private const string IconName = "ItemIcon_IMG";
    private const float PopDuration = 0.24f;
    private const float PopOvershoot = 1.5f;
    private const float HoldDuration = 0.08f;
    private const float FlyDuration = 0.48f;
    private const float FlightArcHeight = 55f;
    private const float Spread = 165f;

    private readonly List<GameObject> flyingCards = new List<GameObject>();

    private void Awake()
    {
        if (!cardTemplate)
        {
            var template = transform.Find("PalaceCard") ?? transform.Find("Card");
            if (template) cardTemplate = template.GetComponent<Image>();
        }

        if (cardTemplate && cardTemplate.transform.parent == transform)
            cardTemplate.gameObject.SetActive(false);
    }

    public void PlayAnimation()
    {
        if (!isActiveAndEnabled || cards == null || cards.Length == 0) return;

        if (!destination || !cardTemplate || !FindIcon(cardTemplate))
        {
            Debug.LogWarning("[PalaceCardsManagerVFX] Assign a destination and a card template with an ItemIcon_IMG image.", this);
            return;
        }

        transform.SetAsLastSibling();
        StartCoroutine(SpawnCards((CardVisual[])cards.Clone(), cardTemplate, destination));
    }

    private IEnumerator SpawnCards(CardVisual[] batch, Image template, RectTransform target)
    {
        float interval = Mathf.Max(0f, spawnInterval);
        for (int i = 0; i < batch.Length; i++)
        {
            if (i > 0 && interval > 0f)
                yield return new WaitForSecondsRealtime(interval);

            if (!template || !target) yield break;

            CardVisual visual = batch[i];
            Image card = Instantiate(template, transform, false);
            Image icon = FindIcon(card);
            card.sprite = visual.cardImage ? visual.cardImage : template.sprite;
            icon.sprite = visual.itemIcon;
            icon.enabled = visual.itemIcon != null;
            icon.preserveAspect = true;
            card.raycastTarget = false;
            icon.raycastTarget = false;

            Vector3 offset = Vector3.zero;
            if (batch.Length > 1)
            {
                float angle = Mathf.PI * 0.5f + 2f * Mathf.PI * i / batch.Length;
                offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * Spread;
            }

            flyingCards.Add(card.gameObject);
            StartCoroutine(AnimateCard(card.rectTransform, target, offset));
        }
    }

    private static Image FindIcon(Image card)
    {
        var icon = card.transform.Find(IconName) ?? card.transform.Find("Image");
        return icon ? icon.GetComponent<Image>() : null;
    }

    private IEnumerator AnimateCard(RectTransform card, RectTransform target, Vector3 offset)
    {
        Vector3 start = card.localPosition;
        Vector3 spreadPosition = start + offset;
        Vector3 displayScale = card.localScale * 0.8f;
        card.localScale = Vector3.zero;
        card.gameObject.SetActive(true);

        for (float elapsed = 0f; elapsed < PopDuration; elapsed += Time.unscaledDeltaTime)
        {
            float remaining = 1f - elapsed / PopDuration;
            float moveProgress = 1f - remaining * remaining * remaining;
            float scaleProgress = 1f + (PopOvershoot - (PopOvershoot + 1f) * remaining) * remaining * remaining;
            card.localPosition = Vector3.Lerp(start, spreadPosition, moveProgress);
            card.localScale = displayScale * scaleProgress;
            yield return null;
        }

        card.localPosition = spreadPosition;
        card.localScale = displayScale;
        yield return new WaitForSecondsRealtime(HoldDuration);

        for (float elapsed = 0f; target; elapsed += Time.unscaledDeltaTime)
        {
            float progress = Mathf.Clamp01(elapsed / FlyDuration);
            float travel = progress * progress;
            Vector3 targetPosition = transform.InverseTransformPoint(target.TransformPoint(target.rect.center));
            float arc = 4f * travel * (1f - travel) * FlightArcHeight;
            card.localPosition = Vector3.Lerp(spreadPosition, targetPosition, travel) + Vector3.up * arc;
            card.localScale = displayScale * Mathf.Lerp(1f, 0.12f, progress);
            if (progress >= 1f) break;
            yield return null;
        }

        flyingCards.Remove(card.gameObject);
        Destroy(card.gameObject);
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        foreach (GameObject card in flyingCards)
            Destroy(card);
        flyingCards.Clear();
    }
}
