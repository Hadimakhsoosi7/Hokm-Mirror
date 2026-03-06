using UnityEngine;
using CardGame.Core;

public class TrumpUI : MonoBehaviour
{
    public GameObject uiPanel; 

    public void OnTrumpSelected(int suitIndex)
    {
        HokmGameManager.Instance.trumpSuit = (Suit)suitIndex;
        HokmGameManager.Instance.isTrumpChosen = true;
        uiPanel.SetActive(false);
        Debug.Log($"<color=red>Trump Chosen: {HokmGameManager.Instance.trumpSuit}</color>");

        
    }
}