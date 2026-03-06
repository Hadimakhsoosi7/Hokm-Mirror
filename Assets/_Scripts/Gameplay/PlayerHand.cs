using CardGame.Network;
using CardGame.Visuals;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Tetra;
using UnityEngine;
using UnityEngine.Splines;

namespace CardGame.Core
{
    public class PlayerHand : MonoBehaviour
    {
        [Header("Hand Settings")]
        public int playerIndex;
        public SplineContainer handSpline;
        public float spacing = 0.08f;

        [Header("Selection")]
        [Tooltip("World-space Y offset for selected card")]
        public float selectionYOffset = 0.3f;   // ← world unit، نه pixel

        [Header("State")]
        public List<CardView> cardsInHand = new List<CardView>();
        private CardView _selectedCard;
        private CardView _draggingCard;

        // ─────────────────────────────────────────────────────────
        //  Clear / Add / Remove
        // ─────────────────────────────────────────────────────────
        public void ClearHand()
        {
            List<CardView> cardsToRemove = new List<CardView>(cardsInHand);
            cardsInHand.Clear();
            _selectedCard = null;
            _draggingCard = null;

            foreach (CardView card in cardsToRemove)
            {
                if (card != null)
                    StartCoroutine(FadeOutAndDestroy(card));
            }
        }

        private IEnumerator FadeOutAndDestroy(CardView card)
        {
            float duration = 0.5f;
            float elapsed = 0f;
            Vector3 startScale = card.transform.localScale;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                card.transform.localScale =
                    Vector3.Lerp(startScale, Vector3.zero, elapsed / duration);
                yield return null;
            }

            Destroy(card.gameObject);
        }

        public void AddCard(CardView card)
        {
            if (card == null) return;
            cardsInHand.Add(card);
            SortHand();
            ArrangeCards();
        }

        /// <summary>
        /// کارت رو از دست حذف کن (بعد از تأیید سرور صدا بزن)
        /// </summary>
        public void RemoveCard(CardView card)
        {
            if (card == null) return;
            if (!cardsInHand.Contains(card)) return;

            cardsInHand.Remove(card);
            if (_selectedCard == card) _selectedCard = null;
            if (_draggingCard == card) _draggingCard = null;
            ArrangeCards();
        }

        // ─────────────────────────────────────────────────────────
        //  Click / Selection
        // ─────────────────────────────────────────────────────────
        public void OnCardClicked(CardView cardView)
        {
            if (cardView == null) return;
            if (playerIndex != 0) return;   // فقط بازیکن محلی میتونه کارت بزنه

            if (_selectedCard == cardView)
            {
                // دومین کلیک → بازی کارت
                RequestPlayCard(cardView);
            }
            else
            {
                // اولین کلیک → انتخاب
                _selectedCard = cardView;
                ArrangeCards();
            }
        }

        public void DeselectCurrentCard()
        {
            if (_selectedCard != null)
            {
                _selectedCard = null;
                ArrangeCards();
            }
        }

        public void ForceSelectCard(CardView cardView)
        {
            if (_selectedCard == cardView) return;
            DeselectCurrentCard();
            _selectedCard = cardView;
        }

        public void SetDraggingCard(CardView cardView)
        {
            _draggingCard = cardView;
        }

        // ─────────────────────────────────────────────────────────
        //  Play Card
        //  این تنها نقطه خروجی برای بازی کارت است
        // ─────────────────────────────────────────────────────────
        /// <summary>
        /// درخواست بازی کارت.
        /// آنلاین: NetCall میزنه → سرور broadcast میکنه → ReceivePlayCard اجرا میشه
        /// آفلاین: مستقیم UI و منطق رو اجرا میکنه
        /// </summary>
        public void RequestPlayCard(CardView card)
        {
            if (card == null) return;

            _selectedCard = null;

            if (TetraServer.HasGameSession)
            {
                // ── آنلاین ──────────────────────────────────────────
                // فقط NetCall بزن؛ کارت از دست حذف نمیشه تا سرور تأیید کنه
                // HokmGameSession.ReceivePlayCard بعداً RemoveCard رو صدا میزنه
                int serverPlayerIndex = SeatMapper.LocalToServer(playerIndex);
                HokmGameSession.Instance.SendPlayCard(
                    serverPlayerIndex,
                    (int)card.Model.Data.suit,
                    (int)card.Model.Data.rank
                );
            }
            else
            {
                // ── آفلاین ──────────────────────────────────────────
                ExecutePlayCardLocally(card, playerIndex);
            }
        }

        /// <summary>
        /// اجرای واقعی بازی کارت روی UI (هم آفلاین، هم وقتی ReceivePlayCard از سرور میاد)
        /// </summary>
        public void ExecutePlayCardLocally(CardView card, int targetPlayerIndex)
        {
            if (card == null) return;

            RemoveCard(card);

            if (TableManager.Instance != null)
                TableManager.Instance.MoveCardToTable(card, targetPlayerIndex);

            if (TrickManager.Instance != null)
                TrickManager.Instance.RegisterPlayedCard(card);

            // فقط آفلاین: GameManager نیاز به اطلاع داره
            if (!TetraServer.HasGameSession && targetPlayerIndex == 0 && GameManager.Instance != null)
                GameManager.Instance.OnCardPlayed();
        }

        // ─────────────────────────────────────────────────────────
        //  Sort / Arrange
        // ─────────────────────────────────────────────────────────
        private void SortHand()
        {
            cardsInHand.RemoveAll(c => c == null || c.Model == null);
            if (cardsInHand.Count <= 1) return;

            cardsInHand = cardsInHand
                .OrderBy(c => GetSuitSortOrder(c.Model.Data.suit))
                .ThenBy(c => (int)c.Model.Data.rank)
                .ToList();
        }

        private int GetSuitSortOrder(Suit suit)
        {
            return suit switch
            {
                Suit.Clubs => 0,
                Suit.Diamonds => 1,
                Suit.Spades => 2,
                Suit.Hearts => 3,
                _ => (int)suit
            };
        }

        public void ArrangeCards()
        {
            cardsInHand.RemoveAll(c => c == null);
            if (cardsInHand.Count == 0 || handSpline == null) return;

            float currentSpacing = (cardsInHand.Count > 8) ? spacing * 0.8f : spacing;
            float totalWidth = (cardsInHand.Count - 1) * currentSpacing;
            float startT = 0.5f - (totalWidth / 2f);

            for (int i = 0; i < cardsInHand.Count; i++)
            {
                CardView cv = cardsInHand[i];
                if (cv == null) continue;
                if (cv == _draggingCard) continue;

                float t = Mathf.Clamp(startT + (i * currentSpacing), 0.01f, 0.99f);

                Vector3 worldPos = handSpline.EvaluatePosition(t);
                Vector3 forward = handSpline.EvaluateTangent(t);
                Vector3 up = handSpline.EvaluateUpVector(t);
                Quaternion worldRot = Quaternion.LookRotation(up, -forward)
                                    * Quaternion.Euler(180, 0, 90);

                if (cv == _selectedCard)
                    worldPos.y += selectionYOffset;

                if (CardAnimator.Instance != null)
                    CardAnimator.Instance.MoveToPoint(cv.transform, worldPos, worldRot);
                else
                {
                    cv.transform.position = worldPos;
                    cv.transform.rotation = worldRot;
                }

                cv.transform.SetAsLastSibling();
                cv.UpdateVisuals();
            }
        }

        // ─────────────────────────────────────────────────────────
        //  Interactivity
        // ─────────────────────────────────────────────────────────
        public void RefreshHandInteractivity(Suit? leadSuit)
        {
            bool hasLeadSuit = leadSuit.HasValue &&
                               cardsInHand.Any(c => c?.Model?.Data.suit == leadSuit.Value);

            foreach (var card in cardsInHand)
            {
                if (card == null) continue;

                bool isSelectable = !hasLeadSuit ||
                                    !leadSuit.HasValue ||
                                    card.Model.Data.suit == leadSuit.Value;

                card.SetSelectable(isSelectable);
            }
        }
    }
}
