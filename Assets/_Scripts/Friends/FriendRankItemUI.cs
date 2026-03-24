using UnityEngine;
using System;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Linq;
using Tetra;
using Tetra.Core;
using Tetra.Data;
using Newtonsoft.Json.Linq;
using TMPro;

public class FriendRankItemUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI rankText;
    [SerializeField] private Image avatarImage;
    [SerializeField] private TextMeshProUGUI nicknameText;
    [SerializeField] private TextMeshProUGUI trophyText;
    [SerializeField] private GameObject onlineIndicator;
    [SerializeField] private Button removeButton;
    [SerializeField] private AvatarDatabase avatarDatabase;

    private TetraServer.Friends.Friend data;


    private void Awake()
    {
        removeButton.onClick.AddListener(OnRemove);
    }

    public void Setup(int rank, TetraServer.Friends.Friend friend)
    {
        data = friend;
        rankText.text = ToPersian(rank);
        nicknameText.text = friend.AccountInfo.Nickname;
        trophyText.text = ToPersian(friend.AccountInfo.Trophy);
        onlineIndicator.SetActive(friend.AccountInfo.IsOnline);

        if (avatarDatabase != null && !string.IsNullOrEmpty(friend.AccountInfo.Avatar))
        {
            var sprite = avatarDatabase.GetAvatar(friend.AccountInfo.Avatar);
            if (sprite != null) avatarImage.sprite = sprite;
        }
    }

    private void OnRemove()
    {
        removeButton.interactable = false;

        TetraServer.Friends.RemoveFriend(data.Info.AccountId, (result) =>
        {
            if (!result.Success)
            {
                removeButton.interactable = true;
                Debug.LogError("خطا در حذف دوست: " + result.Message);
            }
        });
    }

    private string ToPersian(int number)
    {
        string[] pd = { "۰", "۱", "۲", "۳", "۴", "۵", "۶", "۷", "۸", "۹" };
        string r = "";
        foreach (char c in number.ToString())
            r += char.IsDigit(c) ? pd[c - '0'] : c.ToString();
        return r;
    }
}
