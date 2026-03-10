using UnityEngine;
using UnityEngine.UI;
using Tetra;

using AccountInfo  = Tetra.TetraServer.AccountInfo;
using FriendState  = Tetra.TetraServer.FriendState;
using FriendEntry  = Tetra.TetraServer.Friends.Friend;
using SearchResult = Tetra.TetraServer.Friends.SearchResult;

public class ProfileButton : MonoBehaviour
{
    [Header("اگه دکمه ثابت تو Scene هست، تیک بزن")]
    [SerializeField] private bool openSelfOnClick = false;

    private AccountInfo  cachedInfo;
    private FriendState  cachedState;
    private bool         isSelf;
    private bool         isReady;

    private void Awake()
    {
        Debug.Log($"[ProfileButton] Awake on '{gameObject.name}'");

        var btn = GetComponent<Button>();
        if (btn != null)
        {
            Debug.Log($"[ProfileButton] Button component FOUND on '{gameObject.name}'");
            btn.onClick.AddListener(OnClick);
        }
        else
        {
            Debug.LogWarning($"[ProfileButton] ⚠️ NO Button component on '{gameObject.name}'!");
        }

        if (openSelfOnClick)
        {
            Debug.Log($"[ProfileButton] openSelfOnClick is ON → SetAsSelf()");
            SetAsSelf();
        }
        else
        {
            Debug.Log($"[ProfileButton] openSelfOnClick is OFF");
        }
    }

    public void SetAsSelf()
    {
        Debug.Log($"[ProfileButton] SetAsSelf() called on '{gameObject.name}'");
        isSelf  = true;
        isReady = true;
    }

    public void SetFriend(FriendEntry friend)
    {
        if (friend?.Info == null)
        {
            Debug.LogWarning($"[ProfileButton] SetFriend() → friend or Info is NULL!");
            return;
        }
        cachedInfo  = friend.Info;
        cachedState = FriendState.Accepted;
        isSelf      = false;
        isReady     = true;
        Debug.Log($"[ProfileButton] SetFriend() → {friend.Info.Nickname}");
    }

    public void SetSearchResult(SearchResult.Row row)
    {
        if (row?.Info == null)
        {
            Debug.LogWarning($"[ProfileButton] SetSearchResult() → row or Info is NULL!");
            return;
        }
        cachedInfo  = row.Info;
        cachedState = row.State;
        isSelf      = false;
        isReady     = true;
        Debug.Log($"[ProfileButton] SetSearchResult() → {row.Info.Nickname}");
    }

    public void SetAccountInfo(AccountInfo info, FriendState state)
    {
        if (info == null)
        {
            Debug.LogWarning($"[ProfileButton] SetAccountInfo() → info is NULL!");
            return;
        }
        cachedInfo  = info;
        cachedState = state;
        isSelf      = false;
        isReady     = true;
        Debug.Log($"[ProfileButton] SetAccountInfo() → {info.Nickname}");
    }

    private void OnClick()
    {
        Debug.Log($"[ProfileButton] 🔘 OnClick() fired on '{gameObject.name}'");
        Debug.Log($"[ProfileButton]   isReady={isReady}, isSelf={isSelf}, Instance={ProfilePanelUI.Instance}");

        if (!isReady)
        {
            Debug.LogError($"[ProfileButton] ❌ isReady is FALSE! No Set method was called.");
            return;
        }

        if (ProfilePanelUI.Instance == null)
        {
            Debug.LogError($"[ProfileButton] ❌ ProfilePanelUI.Instance is NULL! Is ProfilePanelUI in the scene?");
            return;
        }

        if (isSelf)
        {
            Debug.Log($"[ProfileButton] ✅ Calling ShowSelfProfile()");
            ProfilePanelUI.Instance.ShowSelfProfile();
        }
        else
        {
            Debug.Log($"[ProfileButton] ✅ Calling ShowProfile() for '{cachedInfo?.Nickname}'");
            ProfilePanelUI.Instance.ShowProfile(cachedInfo, cachedState, false);
        }
    }
}
