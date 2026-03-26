using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

public class MessageMenuPopup : MonoBehaviour
{
    [SerializeField] private Button reportButton;
    [SerializeField] private Button profileButton;
    [SerializeField] private Button backgroundButton;

    private Action onReport;
    private Action onProfile;

    private void Awake()
    {
        backgroundButton.onClick.AddListener(Close);
        reportButton.onClick.AddListener(() => { onReport?.Invoke(); Close(); });
        profileButton.onClick.AddListener(() => { onProfile?.Invoke(); Close(); });
    }

    public void Show(Action onReportClicked, Action onProfileClicked)
    {
        onReport = onReportClicked;
        onProfile = onProfileClicked;
        gameObject.SetActive(true);
    }

    private void Close()
    {
        gameObject.SetActive(false);
    }
}
