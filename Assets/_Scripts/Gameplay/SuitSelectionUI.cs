using UnityEngine;
using UnityEngine.UI;
using System;

public class SuitSelectionUI : MonoBehaviour
{
    public GameObject selectionPanel;
    public GameObject waitingPanel;

    public Button spadesButton;
    public Button heartsButton;
    public Button clubsButton;
    public Button diamondsButton;

    public event Action<int> OnSuitSelected;

    private void Awake()
    {
        spadesButton.onClick.AddListener(() => SelectSuit(0));
        heartsButton.onClick.AddListener(() => SelectSuit(1));
        clubsButton.onClick.AddListener(() => SelectSuit(2));
        diamondsButton.onClick.AddListener(() => SelectSuit(3));

        HideAll();
    }

    public void ShowSelection()
    {
        selectionPanel.SetActive(true);
        waitingPanel.SetActive(false);
    }

    public void ShowWaiting()
    {
        selectionPanel.SetActive(false);
        waitingPanel.SetActive(true);
    }

    public void HideAll()
    {
        selectionPanel.SetActive(false);
        waitingPanel.SetActive(false);
    }

    private void SelectSuit(int suitIndex)
    {
        HideAll();
        OnSuitSelected?.Invoke(suitIndex);
    }
}
