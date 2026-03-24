using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Linq;
using Tetra;
using Tetra.Core;
using Tetra.Data;
using Newtonsoft.Json.Linq;

public class FriendsTabController : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private Transform listContent;
    [SerializeField] private GameObject friendRankPrefab;
    [SerializeField] private GameObject inviteBanner;
    [SerializeField] private Button inviteButton;
    [SerializeField] private GameObject emptyState;

    private readonly List<GameObject> items = new List<GameObject>();

    private void Awake()
    {
        if (inviteButton != null)
            inviteButton.onClick.AddListener(OnInviteClicked);
    }

    private void OnEnable()
    {
        Friends.OnAddFriend += OnChanged;
        Friends.OnRemoveFriend += OnRemoved;
        Friends.OnUpdateFriend += OnChanged;
        Friends.OnOnlineFriend += OnStatusChanged;
        Friends.OnOfflineFriend += OnStatusChanged;
    }

    private void OnDisable()
    {
        Friends.OnAddFriend -= OnChanged;
        Friends.OnRemoveFriend -= OnRemoved;
        Friends.OnUpdateFriend -= OnChanged;
        Friends.OnOnlineFriend -= OnStatusChanged;
        Friends.OnOfflineFriend -= OnStatusChanged;
    }

    public void Refresh()
    {
        Clear();

        var sorted = Friends.Members
            .OrderByDescending(f => f.AccountInfo.Trophy)
            .ToList();

        bool hasFriends = sorted.Count > 0;
        emptyState.SetActive(!hasFriends);
        inviteBanner.SetActive(!hasFriends);

        for (int i = 0; i < sorted.Count; i++)
        {
            var obj = Instantiate(friendRankPrefab, listContent);
            obj.GetComponent<FriendRankItemUI>().Setup(i + 1, sorted[i]);
            items.Add(obj);
        }
    }

    private void Clear()
    {
        foreach (var item in items) Destroy(item);
        items.Clear();
    }

    private void OnChanged(TetraServer.Friends.Friend _) => Refresh();
    private void OnRemoved(string _) => Refresh();
    private void OnStatusChanged(string _) => Refresh();

    private void OnInviteClicked()
    {
        // TODO: share invite link
    }
}
