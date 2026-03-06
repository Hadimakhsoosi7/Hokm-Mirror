using UnityEngine;
using UnityEngine.EventSystems;
using CardGame.Visuals;
using CardGame.Core;
using System.Linq; 
namespace CardGame.Interaction
{
    public class CardInteractionHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        private CardView _view;
        private PlayerHand _myHand;
        private Transform _originalParent;

        void Awake()
        {
            _view = GetComponent<CardView>();
            _myHand = GetComponentInParent<PlayerHand>();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (CanInteract())
            {
                _myHand.OnCardClicked(_view);
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!CanInteract()) return;

            _originalParent = transform.parent;

            _myHand.SetDraggingCard(_view);

            transform.SetParent(TableManager.Instance.canvasParent);
            transform.SetAsLastSibling();

            _myHand.ForceSelectCard(_view);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!CanInteract()) return;

            transform.position = eventData.position;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!CanInteract()) return;

            if (eventData.position.y > Screen.height * 0.4f)
            {
                _myHand.RequestPlayCard(_view);
            }
            else
            {
                ReturnToHand();
            }
        }

        private void ReturnToHand()
        {
            _myHand.SetDraggingCard(null);
            transform.SetParent(_originalParent);
            _myHand.ArrangeCards();
        }

        private bool CanInteract()
        {
            if (_view == null || _view.Model == null || _myHand == null) return false;

            bool isMyTurn = (GameManager.Instance != null &&
                             GameManager.Instance.currentTurnIndex == 0 &&
                             GameManager.Instance.isWaitingForMove);

            if (!isMyTurn) return false;

            if (TrickManager.Instance.leadSuit != null)
            {
                bool hasLeadSuit = _myHand.cardsInHand.Any(c => c.Model.Data.suit == TrickManager.Instance.leadSuit.Value);
                if (hasLeadSuit && _view.Model.Data.suit != TrickManager.Instance.leadSuit.Value)
                {
                    return false; 
                }
            }

            return _view.Model.OwnerIndex == 0;
        }
    }
}