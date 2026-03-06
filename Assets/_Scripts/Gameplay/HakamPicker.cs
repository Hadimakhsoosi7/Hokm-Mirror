using UnityEngine;
using CardGame.Core;
using CardGame.Visuals;
using CardGame.Network;
using System.Collections;
using System.Collections.Generic;
using Tetra;

public class HakamPicker : MonoBehaviour
{
    public TableManager tableManager;
    public Transform[] playerSlots;

    // حافظه ضد-پژواک دائمی
    private HashSet<string> _processedHakamCards = new HashSet<string>();
    private Queue<System.Action> _cardQueue = new Queue<System.Action>();
    private bool _isProcessingQueue = false;

    void Start()
    {
        if (tableManager == null) return;

        if (!TetraServer.HasGameSession)
        {
            StartCoroutine(StartPickingHakamOffline());
        }
    }

    public IEnumerator StartPickingHakamOffline()
    {
        int currentIndex = 0;
        bool hakamFound = false;
        int finalHakamIndex = -1;

        yield return new WaitUntil(() => tableManager.GetDeck() != null);

        while (!hakamFound)
        {
            DeckManager deck = tableManager.GetDeck();
            CardModel model = deck.DrawCard();

            if (model == null) break;

            yield return StartCoroutine(DisplayCardAnimation(model, currentIndex));

            if (model.Data.rank == Rank.Ace)
            {
                hakamFound = true;
                finalHakamIndex = currentIndex;
            }
            else
            {
                currentIndex = (currentIndex + 1) % 4;
            }

            yield return new WaitForSeconds(0.6f);
        }

        yield return StartCoroutine(FinishHakamSelection(finalHakamIndex));
    }

    public void OnCardReceivedFromServer(CardModel cardModel, int serverIndex)
    {
        string cardId = cardModel.Data.suit.ToString() + "_" + cardModel.Data.rank.ToString();

        // اگر این کارت قبلا دیده شده، بلافاصله دور ریخته می‌شود!
        if (_processedHakamCards.Contains(cardId)) return;
        _processedHakamCards.Add(cardId);

        _cardQueue.Enqueue(() => {
            StartCoroutine(ProcessOnlineCard(cardModel, serverIndex));
        });

        if (!_isProcessingQueue)
        {
            StartCoroutine(ProcessQueueRoutine());
        }
    }

    private IEnumerator ProcessQueueRoutine()
    {
        _isProcessingQueue = true;
        while (_cardQueue.Count > 0)
        {
            var action = _cardQueue.Dequeue();
            action.Invoke();
            yield return new WaitForSeconds(0.6f);
        }
        _isProcessingQueue = false;
    }

    private IEnumerator ProcessOnlineCard(CardModel model, int serverIndex)
    {
        int localIndex = SeatMapper.ServerToLocal(serverIndex);
        yield return StartCoroutine(DisplayCardAnimation(model, localIndex));

        if (model.Data.rank == Rank.Ace)
        {
            yield return StartCoroutine(FinishHakamSelection(serverIndex));
        }
    }

    private IEnumerator DisplayCardAnimation(CardModel model, int localIndex)
    {
        model.IsFaceUp = true;

        if (tableManager.cardPrefab == null || tableManager.canvasParent == null)
            yield break;

        GameObject cardObj = Instantiate(tableManager.cardPrefab, tableManager.canvasParent);
        cardObj.transform.position = tableManager.deckSpawnPoint.position;
        cardObj.transform.localScale = Vector3.one;

        CardView view = cardObj.GetComponent<CardView>() ?? cardObj.GetComponentInChildren<CardView>();

        if (view != null)
        {
            view.Setup(model);
            if (playerSlots != null && playerSlots.Length > localIndex)
            {
                CardAnimator.Instance.MoveToSlot(view.transform, playerSlots[localIndex]);
            }
        }
    }

    private IEnumerator FinishHakamSelection(int serverHakamIndex)
    {
        yield return new WaitForSeconds(1.5f);
        CleanTable();
        yield return new WaitForSeconds(0.5f);

        if (serverHakamIndex != -1)
        {
            if (HokmGameManager.Instance != null)
            {
                HokmGameManager.Instance.SetHakam(serverHakamIndex);
            }

            if (tableManager != null)
            {
                TrumpSelector trumpUI = FindObjectOfType<TrumpSelector>();
                if (trumpUI != null)
                {
                    int localHakamIndex = TetraServer.HasGameSession
                        ? SeatMapper.ServerToLocal(serverHakamIndex)
                        : serverHakamIndex;

                    tableManager.StartHokmDealing(localHakamIndex, trumpUI);
                }
            }
        }
    }

    void CleanTable()
    {
        CardView[] cardsOnTable = FindObjectsOfType<CardView>();
        foreach (var card in cardsOnTable)
        {
            if (card.Model.OwnerIndex == -1)
            {
                LeanTween.scale(card.gameObject, Vector3.zero, 0.4f).setOnComplete(() => Destroy(card.gameObject));
            }
        }
    }
}