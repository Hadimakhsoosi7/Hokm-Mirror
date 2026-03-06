using UnityEngine;
using CardGame.Core;
using CardGame.Network;

public class HokmGameManager : MonoBehaviour
{
    public static HokmGameManager Instance;

    public TrumpSelector trumpSelectorUI;

    [Header("Game State")]
    public int hakamIndex;
    public Suit trumpSuit;
    public bool isTrumpChosen = false;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    public void SetHakam(int serverIndex)
    {
        hakamIndex = SeatMapper.ServerToLocal(serverIndex);
    }

    public void StartDeterminingHakam()
    {
        isTrumpChosen = false;

        if (GameManager.Instance != null)
            GameManager.Instance.isRoundActive = false;

        TableManager.Instance.StartHokmDealing(hakamIndex, trumpSelectorUI);
    }

    public void OnTrumpSelected(Suit selectedSuit)
    {
        trumpSuit = selectedSuit;
        isTrumpChosen = true;

        if (TrickManager.Instance != null)
            TrickManager.Instance.trumpSuit = selectedSuit;
    }
}