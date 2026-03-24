using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Linq;
using Tetra;
using Tetra.Core;
using Tetra.Data;
using Newtonsoft.Json.Linq;
using TMPro;


public class SearchResultItemUI : MonoBehaviour
{
    [SerializeField] private Image avatarImage;
    [SerializeField] private TextMeshProUGUI nicknameText;
    [SerializeField] private TextMeshProUGUI trophyText;
    [SerializeField] private GameObject onlineIndicator;
    [SerializeField] private Button actionButton;
    [SerializeField] private TextMeshProUGUI actionText;
    [SerializeField] private AvatarDatabase avatarDatabase;

    [Header("Colors")]
    [SerializeField] private Color addColor = new Color(0.2f, 0.8f, 0.2f);
    [SerializeField] private Color pendingColor = new Color(0.9f, 0.7f, 0.1f);
    [SerializeField] private Color disabledColor = new Color(0.5f, 0.5f, 0.5f);

    private TetraServer.Friends.SearchResult.Row row;

    private void Awake()
    {
        actionButton.onClick.AddListener(OnAction);
    }

    public void Setup(TetraServer.Friends.SearchResult.Row data)
    {
        row = data;
        nicknameText.text = data.Info.Nickname;
        trophyText.text = data.Info.Trophy.ToString();
        onlineIndicator.SetActive(data.Info.IsOnline);

        if (avatarDatabase != null && !string.IsNullOrEmpty(data.Info.Avatar))
        {
            var sprite = avatarDatabase.GetAvatar(data.Info.Avatar);
            if (sprite != null) avatarImage.sprite = sprite;
        }

        UpdateButton();
    }

    private void UpdateButton()
    {
        var img = actionButton.GetComponent<Image>();

        switch (row.State)
        {
            case TetraServer.FriendState.NotRelate:
                actionText.text = "افزودن";
                img.color = addColor;
                actionButton.interactable = true;
                break;

            case TetraServer.FriendState.RequestPending:
                actionText.text = "در انتظار";
                img.color = pendingColor;
                actionButton.interactable = false;
                break;

            case TetraServer.FriendState.Requested:
                actionText.text = "لغو درخواست";
                img.color = pendingColor;
                actionButton.interactable = true;
                break;

            case TetraServer.FriendState.Accepted:
                actionText.text = "دوست شما";
                img.color = disabledColor;
                actionButton.interactable = false;
                break;

            case TetraServer.FriendState.Rejected:
                actionText.text = "رد شده";
                img.color = disabledColor;
                actionButton.interactable = false;
                break;
        }
    }

    private void OnAction()
    {
        actionButton.interactable = false;

        if (row.State == TetraServer.FriendState.NotRelate)
        {
            TetraServer.Friends.SendFriendRequest(row.Info.AccountId, (result) =>
            {
                if (result.status == TetraServer.Friends.Result.Status.Successful)
                {
                    row.State = TetraServer.FriendState.RequestPending;
                    UpdateButton();
                }
                else
                {
                    actionButton.interactable = true;
                }
            });
        }
        else if (row.State == TetraServer.FriendState.Requested)
        {
            TetraServer.Friends.CancellFriendRequest(row.Info.AccountId, (result) =>
            {
                if (result.status == TetraServer.Friends.Result.Status.Successful)
                {
                    row.State = TetraServer.FriendState.NotRelate;
                    UpdateButton();
                }
                else
                {
                    actionButton.interactable = true;
                }
            });
        }
    }
}
