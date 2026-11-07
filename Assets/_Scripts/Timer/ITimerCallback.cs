public interface ITimerCallback
{
    void OnTimerExpired(TimerType timerType);
}

public enum TimerType
{
    ChoosingTrump,
    PlayingCard,
    Bidding,
    ExchangingKitty,
    LiarsTurn
}