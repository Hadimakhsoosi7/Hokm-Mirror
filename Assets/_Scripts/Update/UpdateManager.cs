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
    }

    private void CheckForOptionalUpdate()
    {

        if (TetraServer.IsUpdateAvailable && !forceUpdatePanel.activeSelf)
        {
            optionalUpdatePanel.SetActive(true);
        }
    }

    void OnDestroy()
    {
        TetraServer.OnForceUpdate -= HandleForceUpdate;
        TetraServer.OnLoginToServer -= CheckForOptionalUpdate;
    }
}