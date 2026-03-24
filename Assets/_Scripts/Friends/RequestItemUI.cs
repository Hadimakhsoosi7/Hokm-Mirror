using System;
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Linq;
using Tetra;
using Tetra.Core;
using Tetra.Data;
using Newtonsoft.Json.Linq;
using TMPro;


public class RequestItemUI : MonoBehaviour
{
    [SerializeField] private Image avatarImage;
    [SerializeField] private TextMeshProUGUI nicknameText;
    [SerializeField] private TextMeshProUGUI trophyText;
    [SerializeField] private TextMeshProUGUI timeText;
    [SerializeField] private GameObject onlineIndicator;
    [SerializeField] private Button acceptBtn;
    [SerializeField] private Button rejectBtn;
    [SerializeField] private AvatarDatabase avatarDatabase;

    private TetraServer.Friends.SearchResult.Row data;

    private Action onHandled;

    private void Awake()
    {
        acceptBtn.onClick.AddListener(OnAccept);
        rejectBtn.onClick.AddListener(OnReject);
    }

    public void Setup(TetraServer.Friends.SearchResult.Row request, Action callback)

    {
        data = request;
        onHandled = callback;

        nicknameText.text = request.AccountInfo.Nickname;
        trophyText.text = request.AccountInfo.Trophy.ToString();
        onlineIndicator.SetActive(request.AccountInfo.IsOnline);
        timeText.text = RelativeTime(request.CreatedAt);

        if (avatarDatabase != null && !string.IsNullOrEmpty(request.AccountInfo.Avatar))
        {
            var sprite = avatarDatabase.GetAvatar(request.AccountInfo.Avatar);
            if (sprite != null) avatarImage.sprite = sprite;
        }
    }

    private void OnAccept()
    {
        SetButtons(false);
        TetraServer.Friends.AcceptFriendRequest(data.Info.AccountId, (result) =>
        {
            if (result.Success)
                onHandled?.Invoke();
            else
                SetButtons(true);
        });
    }

    private void OnReject()
    {
        SetButtons(false);
        TetraServer.Friends.RejectFriendRequest(data.Info.AccountId, (result) =>
        {
            if (result.Success)
                onHandled?.Invoke();
            else
                SetButtons(true);
        });
    }

    private void SetButtons(bool state)
    {
        acceptBtn.interactable = state;
        rejectBtn.interactable = state;
    }

    private string RelativeTime(long timestamp)
    {
        var time = DateTimeOffset.FromUnixTimeMilliseconds(timestamp).LocalDateTime;
        var diff = DateTime.Now - time;

        if (diff.TotalMinutes < 1) return "همین الان";
        if (diff.TotalHours < 1) return ToPersian((int)diff.TotalMinutes) + " دقیقه پیش";
        if (diff.TotalDays < 1) return ToPersian((int)diff.TotalHours) + " ساعت پیش";
        if (diff.TotalDays < 7) return ToPersian((int)diff.TotalDays) + " روز پیش";
        return time.ToString("yyyy/MM/dd");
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
