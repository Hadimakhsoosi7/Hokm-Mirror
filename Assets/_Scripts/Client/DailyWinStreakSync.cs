using UnityEngine;

public sealed class DailyWinStreakSync : MonoBehaviour
{
    public static void RefreshAfterMatch()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (instance != null)
        {
            if (instance.matchRefresh != null)
                instance.StopCoroutine(instance.matchRefresh);
            instance.matchRefresh = instance.RefreshAfterSettlement();
            instance.StartCoroutine(instance.matchRefresh);
        }
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private const string Provider = "com.avringames.hokm.widget.DailyWinWidget";
    private const string Preferences = "hokm_daily_streak";
    private static DailyWinStreakSync instance;
    private System.Collections.IEnumerator matchRefresh;
    private int requestVersion;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        var host = new GameObject(nameof(DailyWinStreakSync));
        DontDestroyOnLoad(host);
        instance = host.AddComponent<DailyWinStreakSync>();
        Tetra.TetraServer.OnLoginToServer += instance.Refresh;
    }

    private void OnDestroy() => Tetra.TetraServer.OnLoginToServer -= Refresh;

    private void OnApplicationPause(bool paused)
    {
        if (!paused)
            Refresh();
    }

    private System.Collections.IEnumerator RefreshAfterSettlement()
    {
        yield return new WaitForSecondsRealtime(2f);
        Refresh();
        yield return new WaitForSecondsRealtime(4f);
        Refresh();
        matchRefresh = null;
    }

    private void Refresh()
    {
        string account = Tetra.TetraServer.AccountId;
        if (!Tetra.TetraServer.IsOnline || string.IsNullOrEmpty(account))
            return;

        PrepareAccount(account);
        var entity = Tetra.TetraServer.EntityManager.GetEntity(ServerEntities.DailyWinStreak, ServerEntities.Manager);
        if (entity == null)
            return;

        int version = ++requestVersion;
        entity.RPC("GetState", callback =>
        {
            if (!callback.Success || version != requestVersion || Tetra.TetraServer.AccountId != account)
                return;

            try
            {
                var state = Newtonsoft.Json.Linq.JObject.Parse(callback.Value);
                if ((string)state["Status"] == "Success")
                    SaveState(account, state);
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("[Daily Win Streak] Could not update the widget: " + exception.Message);
            }
        }, new Tetra.Data.FlexData());
    }

    private static void PrepareAccount(string account)
    {
        using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
        using var activity = unity.GetStatic<AndroidJavaObject>("currentActivity");
        if (activity == null)
            return;

        using var preferences = activity.Call<AndroidJavaObject>("getSharedPreferences", Preferences, 0);
        if (preferences.Call<string>("getString", "account", "") == account)
            return;

        using var edit = preferences.Call<AndroidJavaObject>("edit");
        using var cleared = edit.Call<AndroidJavaObject>("clear");
        using var owner = edit.Call<AndroidJavaObject>("putString", "account", account);
        edit.Call("apply");
        RefreshWidget(activity);
    }

    private static void SaveState(string account, Newtonsoft.Json.Linq.JObject state)
    {
        using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
        using var activity = unity.GetStatic<AndroidJavaObject>("currentActivity");
        if (activity == null)
            return;

        using var preferences = activity.Call<AndroidJavaObject>("getSharedPreferences", Preferences, 0);
        using var edit = preferences.Call<AndroidJavaObject>("edit");
        using var value1 = edit.Call<AndroidJavaObject>("putString", "account", account);
        using var value2 = edit.Call<AndroidJavaObject>("putInt", "count", (int)state["Count"]);
        using var value3 = edit.Call<AndroidJavaObject>("putBoolean", "won", (bool)state["WonToday"]);
        using var value4 = edit.Call<AndroidJavaObject>("putBoolean", "had", (bool)state["HadStreak"]);
        using var value5 = edit.Call<AndroidJavaObject>("putLong", "nextDay", (long)state["NextDayUnixMs"]);
        using var value6 = edit.Call<AndroidJavaObject>("putLong", "expires", (long)state["ExpiresUnixMs"]);
        long offset = (long)state["ServerUnixMs"] - System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        using var value7 = edit.Call<AndroidJavaObject>("putLong", "offset", offset);
        edit.Call("apply");
        RefreshWidget(activity);
    }

    private static void RefreshWidget(AndroidJavaObject activity)
    {
        using var intent = new AndroidJavaObject("android.content.Intent", "com.avringames.hokm.widget.REFRESH");
        using var target = intent.Call<AndroidJavaObject>("setClassName", activity.Call<string>("getPackageName"), Provider);
        activity.Call("sendBroadcast", intent);
    }
#endif
}
