using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CardGame.Core;

namespace CardGame.Visuals
{
    public class CardView : MonoBehaviour
    {
        public CardModel Model { get; private set; }

        [Header("UI Elements")]
        public Image[] suitIcons;
        public TextMeshProUGUI[] rankTexts;
        public Image cardBack;
        public Image darkOverlay;

        [Header("Icons Data")]
        public Sprite[] suitSprites;

        public void Setup(CardModel model)
        {
            this.Model = model;
            UpdateVisuals();
        }

        public void SetFaceUp(bool isFaceUp)
        {
            if (Model == null) return;
            Model.IsFaceUp = isFaceUp;
            UpdateVisuals();
        }

        public void UpdateVisuals()
        {
            if (Model == null) return;

            if (cardBack != null)
                cardBack.gameObject.SetActive(!Model.IsFaceUp);

            if (Model.IsFaceUp)
            {
                Color suitColor = GetSuitColor(Model.Data.suit);
                string rankString = GetRankString((int)Model.Data.rank);
                int suitIndex = (int)Model.Data.suit;

                if (suitIcons != null && suitSprites != null && suitIndex >= 0 && suitIndex < suitSprites.Length)
                {
                    foreach (var icon in suitIcons)
                    {
                        if (icon == null) continue;
                        icon.sprite = suitSprites[suitIndex];
                        icon.color = suitColor;
                    }
                }

                if (rankTexts != null)
                {
                    foreach (var txt in rankTexts)
                    {
                        if (txt == null) continue;
                        txt.text = rankString;
                        txt.color = suitColor;
                    }
                }
            }

            if (!Model.IsFaceUp && darkOverlay != null)
            {
                darkOverlay.gameObject.SetActive(false);
            }
        }

        private Color GetSuitColor(Suit suit)
        {
            return (suit == Suit.Diamonds || suit == Suit.Hearts)
                ? new Color(0.8f, 0, 0)
                : Color.black;
        }

        private string GetRankString(int rank)
        {
            return rank switch
            {
                11 => "J",
                12 => "Q",
                13 => "K",
                14 => "A",
                _ => rank.ToString()
            };
        }

        public void SetSelectable(bool isSelectable)
        {
            if (darkOverlay != null)
            {
                darkOverlay.gameObject.SetActive(!isSelectable);
            }
        }
    }
}