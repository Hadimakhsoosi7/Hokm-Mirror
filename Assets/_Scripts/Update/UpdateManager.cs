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
        BazaarUpdateBridge.RefreshState();
    }

    private void CheckForOptionalUpdate()
    {

        if (TetraServer.IsUpdateAvailable && !forceUpdatePanel.activeSelf)
        {
            optionalUpdatePanel.SetActive(true);
            BazaarUpdateBridge.RefreshState();
        }
    }

    public void OpenUpdate()
    {
        BazaarUpdateBridge.OpenUpdate();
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