using System.Collections.Generic;
using UnityEngine;
using System.Linq;

namespace CardGame.Core
{
    public class DeckManager
    {
        // ── به جای RemoveAt(0)، از index pointer استفاده میکنیم ──
        private List<CardModel> _allCards = new List<CardModel>();
        private int _drawIndex = 0;

        // ─────────────────────────────────────────────────────────
        //  Create
        // ─────────────────────────────────────────────────────────
        public void CreateFullDeck()
        {
            _allCards.Clear();
            _drawIndex = 0;

            var suits = System.Enum.GetValues(typeof(Suit)).Cast<Suit>().Distinct();
            var ranks = System.Enum.GetValues(typeof(Rank)).Cast<Rank>().Distinct();

            foreach (Suit s in suits)
            {
                foreach (Rank r in ranks)
                {
                    _allCards.Add(new CardModel(new CardData(s, r)));
                }
            }

            // چک که دقیقاً ۵۲ کارت داریم
            if (_allCards.Count != 52)
                Debug.LogWarning($"[DeckManager] Expected 52 cards, got {_allCards.Count}. Check Suit/Rank enums.");
            else
                Debug.Log("<color=green>[DeckManager] Standard 52-card deck created.</color>");
        }

        // ─────────────────────────────────────────────────────────
        //  Shuffle
        //  seed اختیاری → برای debug یا تست reproducible
        // ─────────────────────────────────────────────────────────
        public void Shuffle(int? seed = null)
        {
            // فقط کارت‌های نکشیده رو shuffle کن
            System.Random rng = seed.HasValue
                ? new System.Random(seed.Value)
                : new System.Random();

            int n = _allCards.Count;
            while (n > _drawIndex + 1)
            {
                n--;
                int k = rng.Next(_drawIndex, n + 1);
                (_allCards[k], _allCards[n]) = (_allCards[n], _allCards[k]);
            }
        }

        // ─────────────────────────────────────────────────────────
        //  Draw / Peek
        // ─────────────────────────────────────────────────────────

        /// <summary>
        /// کارت بعدی رو بردار (O(1))
        /// </summary>
        public CardModel DrawCard()
        {
            if (_drawIndex >= _allCards.Count)
            {
                Debug.LogWarning("[DeckManager] Deck is empty!");
                return null;
            }

            return _allCards[_drawIndex++];
        }

        /// <summary>
        /// کارت بعدی رو ببین بدون برداشتن
        /// </summary>
        public CardModel PeekCard()
        {
            if (_drawIndex >= _allCards.Count) return null;
            return _allCards[_drawIndex];
        }

        /// <summary>
        /// چند کارت اول رو ببین (برای debug)
        /// </summary>
        public List<CardModel> PeekCards(int count)
        {
            int available = Mathf.Min(count, _allCards.Count - _drawIndex);
            return _allCards.GetRange(_drawIndex, available);
        }

        // ─────────────────────────────────────────────────────────
        //  Reset
        // ─────────────────────────────────────────────────────────

        /// <summary>
        /// دک رو reset کن بدون ساختن مجدد
        /// </summary>
        public void Reset(bool reshuffle = true, int? seed = null)
        {
            _drawIndex = 0;
            if (reshuffle)
                Shuffle(seed);
        }

        /// <summary>
        /// دک کامل از صفر بساز و shuffle کن
        /// </summary>
        public void CreateAndShuffle(int? seed = null)
        {
            CreateFullDeck();
            Shuffle(seed);
        }

        // ─────────────────────────────────────────────────────────
        //  Properties
        // ─────────────────────────────────────────────────────────
        public int RemainingCards => _allCards.Count - _drawIndex;
        public int DrawnCards => _drawIndex;
        public bool IsEmpty => _drawIndex >= _allCards.Count;

        /// <summary>
        /// فقط برای debug: همه کارت‌های باقیمانده
        /// </summary>
        public IReadOnlyList<CardModel> GetRemainingCards()
        {
            return _allCards.GetRange(_drawIndex, RemainingCards);
        }
    }
}
