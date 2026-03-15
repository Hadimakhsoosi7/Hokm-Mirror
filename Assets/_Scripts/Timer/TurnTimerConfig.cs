using UnityEngine;

[CreateAssetMenu(fileName = "TurnTimerConfig", menuName = "Hokm/Turn Timer Config")]
public class TurnTimerConfig : ScriptableObject
{
    private static TurnTimerConfig _i;
    public static TurnTimerConfig I =>
        _i != null ? _i : (_i = Resources.Load<TurnTimerConfig>("TurnTimerConfig"));

    public float chooseTrumpDuration = 15f;
    public float playCardDuration = 20f;
    public float gracePeriod = 1f;
}
