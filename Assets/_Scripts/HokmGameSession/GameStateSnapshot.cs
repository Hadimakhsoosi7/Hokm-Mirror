using System.Collections.Generic;

namespace Hokm
{
    [System.Serializable]
    public class GameStateSnapshot
    {
        public GamePhase currentPhase;
        public Suit trumpSuit;
        public int hakemIndex;
        public int currentTurnIndex;
        public int trickNumber;
        public int team0Tricks;
        public int team1Tricks;
        public int team0MatchScore;
        public int team1MatchScore;
        public int lastRoundWinnerTeam;
        public int validCutsInCurrentTrick;
        public int roundSeed;
        public List<List<int>> allPlayerHands;
        public List<int> currentTrickCards;
        public List<int> currentTrickPlayers;
        public List<int> playedCardIds;
    }
}