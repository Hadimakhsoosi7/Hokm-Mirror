using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Linq;
using Tetra;
using Tetra.Core;
using Tetra.Data;
using Newtonsoft.Json.Linq;


public class FriendsPanel : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private Button closeButton;

    [Header("Tab Buttons")]
    [SerializeField] private Button friendsTabBtn;
    [SerializeField] private Button requestsTabBtn;
    [SerializeField] private Button searchTabBtn;

    [Header("Tab Pages")]
    [SerializeField] private FriendsTabController friendsTab;
    [SerializeField] private RequestsTabController requestsTab;
    [SerializeField] private SearchTabController searchTab;

    [Header("Tab Colors")]
    [SerializeField] private Color activeColor = Color.white;
    [SerializeField] private Color inactiveColor = new Color(0.6f, 0.6f, 0.6f, 1f);

    private int currentTab = -1;

    private void Awake()
    {
        closeButton.onClick.AddListener(Close);
        friendsTabBtn.onClick.AddListener(() => SwitchTab(0));
        requestsTabBtn.onClick.AddListener(() => SwitchTab(1));
        searchTabBtn.onClick.AddListener(() => SwitchTab(2));
        panelRoot.SetActive(false);
    }

    public void Open()
    {
        panelRoot.SetActive(true);
        SwitchTab(0);
    }

    public void Close()
    {
        panelRoot.SetActive(false);
        currentTab = -1;
    }

    private void SwitchTab(int index)
    {
        if (currentTab == index) return;
        currentTab = index;

        friendsTab.gameObject.SetActive(index == 0);
        requestsTab.gameObject.SetActive(index == 1);
        searchTab.gameObject.SetActive(index == 2);

        SetTabColor(friendsTabBtn, index == 0);
        SetTabColor(requestsTabBtn, index == 1);
        SetTabColor(searchTabBtn, index == 2);

        switch (index)
        {
            case 0: friendsTab.Refresh(); break;
            case 1: requestsTab.Refresh(); break;
            case 2: searchTab.ResetView(); break;
        }
    }

    private void SetTabColor(Button btn, bool active)
    {
        var img = btn.GetComponent<Image>();
        if (img != null)
            img.color = active ? activeColor : inactiveColor;
    }
}
