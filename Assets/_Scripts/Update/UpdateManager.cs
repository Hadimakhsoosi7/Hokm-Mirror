using UnityEngine;
using Tetra; // فضای نام تترا

public class UpdateManager : MonoBehaviour
{
    [Header("UI Panels")]
    public GameObject forceUpdatePanel;
    public GameObject optionalUpdatePanel;

    void Start()
    {
        forceUpdatePanel.SetActive(false);
        optionalUpdatePanel.SetActive(false);

        TetraServer.OnForceUpdate += HandleForceUpdate;
        TetraServer.OnLoginToServer += CheckForOptionalUpdate;
    }

    private void HandleForceUpdate()
    {

        optionalUpdatePanel.SetActive(false);
        forceUpdatePanel.SetActive(true);
        AnalyticsManager.Track("prompt_action", new { schema_v = 2, kind = "update", action = "view", required = true });
    }

    private void CheckForOptionalUpdate()
    {

        if (TetraServer.IsUpdateAvailable && !forceUpdatePanel.activeSelf)
        {
            optionalUpdatePanel.SetActive(true);
            AnalyticsManager.Track("prompt_action", new { schema_v = 2, kind = "update", action = "view", required = false });
        }
    }

    public void OpenUpdate()
    {
        OpenMyketUpdate();
    }

    internal static void OpenMyketUpdate()
    {
        string packageName = Application.identifier;
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var intentClass = new AndroidJavaClass("android.content.Intent"))
            using (var uriClass = new AndroidJavaClass("android.net.Uri"))
            using (var uri = uriClass.CallStatic<AndroidJavaObject>("parse", "myket://check-update?id=" + packageName))
            using (var intent = new AndroidJavaObject("android.content.Intent", intentClass.GetStatic<string>("ACTION_VIEW"), uri))
            using (intent.Call<AndroidJavaObject>("setPackage", "ir.mservices.market"))
            {
                activity.Call("startActivity", intent);
                return;
            }
        }
        catch (AndroidJavaException exception)
        {
            Debug.LogWarning($"Could not open the Myket update intent: {exception.Message}");
        }
#endif
        Application.OpenURL("https://myket.ir/app/" + packageName);
    }

    public void SkipUpdate()
    {
        optionalUpdatePanel.SetActive(false);
        UnityEngine.SceneManagement.SceneManager.LoadScene("Menu");
    }

    void OnDestroy()
    {
        TetraServer.OnForceUpdate -= HandleForceUpdate;
        TetraServer.OnLoginToServer -= CheckForOptionalUpdate;
    }
}
