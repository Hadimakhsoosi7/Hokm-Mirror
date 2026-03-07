using UnityEngine;
using UnityEngine.Splines;
using CardGame.Core;
using CardGame.Visuals;
using System.Collections.Generic;
using System.Linq;

public class CardVisualController : MonoBehaviour
{
    [Header("Visual Settings")]
    public GameObject cardPrefab;
    public Transform deckSpawnPoint;
    public float dealSpeed = 0.35f;

    [Header("Spline Layout Settings")]
    public float spacing = 0.08f;

    private List<GameObject> activeCards = new List<GameObject>();
    private List<CardView> localPlayerHand = new List<CardView>();
    private SplineContainer localHandSpline;

    public void AnimateCardDeal(CardData data, Transform targetSpline, bool isLocalPlayer)
    {
        // 1. ساخت کارت در محل دسته کارت‌ها
        GameObject cardObj = Instantiate(cardPrefab, deckSpawnPoint.position, deckSpawnPoint.rotation);
        cardObj.transform.SetParent(targetSpline, true);
        activeCards.Add(cardObj);

        CardView view = cardObj.GetComponent<CardView>();
        if (view != null)
        {
            CardModel model = new CardModel(data);
            model.IsFaceUp = isLocalPlayer;
            view.Setup(model);

            if (isLocalPlayer)
            {
                localPlayerHand.Add(view);
                // گرفتن کامپوننت اسپلاین برای بازیکن محلی
                if (localHandSpline == null)
                {
                    localHandSpline = targetSpline.GetComponent<SplineContainer>();
                }
            }
        }

        // --- رفع مشکل: تزریق دیتا به Interaction Handler ---
        CardInteractionHandler interaction = cardObj.GetComponent<CardInteractionHandler>();
        if (interaction != null)
        {
            // قرار دادن دیتای کارت درون اسکریپت تعاملی تا GameManager بتواند آن را پیدا کند
            interaction.myCardData = data;

            // اگر کارت برای حریف یا هوش مصنوعی است، امکان کلیک و کشیدن را غیرفعال می‌کنیم
            // اما کامپوننت را حذف نمی‌کنیم تا GameManager همچنان بتواند دیتای آن را جستجو کند
            if (!isLocalPlayer)
            {
                interaction.enabled = false;
            }
        }
        // ----------------------------------------------------

        cardObj.transform.localScale = Vector3.zero;

        if (!isLocalPlayer)
        {
            // برای حریفان: رفتن به مرکز اسپلاین (t = 0.5)
            SplineContainer oppSpline = targetSpline.GetComponent<SplineContainer>();
            Vector3 targetPos = targetSpline.position;

            if (oppSpline != null)
            {
                targetPos = (Vector3)oppSpline.EvaluatePosition(0.5f);
            }

            LeanTween.move(cardObj, targetPos, dealSpeed).setEase(LeanTweenType.easeOutSine);
            LeanTween.scale(cardObj, Vector3.one, dealSpeed).setEase(LeanTweenType.easeOutBack);

            float randomRot = UnityEngine.Random.Range(-5f, 5f);
            Vector3 targetRot = targetSpline.rotation.eulerAngles + new Vector3(0, 0, randomRot);
            LeanTween.rotate(cardObj, targetRot, dealSpeed);
        }
        else
        {
            // محاسبه دقیق و حرکت کارت‌های بازیکن محلی روی اسپلاین
            UpdateLocalHandLayout();
        }
    }

    public void SortLocalPlayerHand()
    {
        if (localPlayerHand == null || localPlayerHand.Count == 0) return;

        localPlayerHand = localPlayerHand
            .Where(card => card != null && card.Model != null)
            .OrderBy(card => card.Model.Data.NetworkId / 13)
            .ThenByDescending(card => card.Model.Data.NetworkId % 13)
            .ToList();

        for (int i = 0; i < localPlayerHand.Count; i++)
        {
            localPlayerHand[i].transform.SetSiblingIndex(i);
        }

        UpdateLocalHandLayout();
    }

    private void UpdateLocalHandLayout()
    {
        if (localPlayerHand.Count == 0 || localHandSpline == null) return;

        float currentSpacing = (localPlayerHand.Count > 8) ? spacing * 0.8f : spacing;
        float totalWidth = (localPlayerHand.Count - 1) * currentSpacing;
        float startT = 0.5f - (totalWidth / 2f);

        for (int i = 0; i < localPlayerHand.Count; i++)
        {
            CardView cardView = localPlayerHand[i];
            if (cardView == null) continue;

            float t = startT + (i * currentSpacing);
            t = Mathf.Clamp(t, 0.01f, 0.99f);

            Vector3 worldPos = (Vector3)localHandSpline.EvaluatePosition(t);
            Vector3 forward = (Vector3)localHandSpline.EvaluateTangent(t);
            Vector3 up = (Vector3)localHandSpline.EvaluateUpVector(t);

            Quaternion worldRot = Quaternion.LookRotation(up, -forward) * Quaternion.Euler(180, 0, 90);

            LeanTween.cancel(cardView.gameObject);

            LeanTween.move(cardView.gameObject, worldPos, dealSpeed).setEase(LeanTweenType.easeOutQuad);
            LeanTween.rotate(cardView.gameObject, worldRot.eulerAngles, dealSpeed).setEase(LeanTweenType.easeOutQuad);
            LeanTween.scale(cardView.gameObject, Vector3.one, dealSpeed).setEase(LeanTweenType.easeOutBack);
        }
    }

    public void ClearTable()
    {
        foreach (var card in activeCards)
        {
            if (card != null)
            {
                LeanTween.cancel(card);
                Destroy(card);
            }
        }
        activeCards.Clear();
        localPlayerHand.Clear();
        localHandSpline = null;
    }
}
