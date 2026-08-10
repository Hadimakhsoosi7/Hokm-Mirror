using UnityEngine;
using GameAnalyticsSDK;

public class AnalyticsManager : MonoBehaviour
{
    void Start()
    {
        GameAnalytics.Initialize();
    }
}