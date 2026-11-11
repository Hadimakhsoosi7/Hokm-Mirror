using UnityEngine;
using System.Collections.Generic;
using Tetra;
using System;

public class InboxManager : MonoBehaviour
{
    public static InboxManager Instance;

    public List<InboxMessage> CachedMessages = new List<InboxMessage>();

    public static event Action<int> OnUnreadCountUpdated;
    public static event Action<List<InboxMessage>> OnMessagesLoaded;

    private int _localUnreadCount = 0;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnEnable()
    {
        TetraServer.Inbox.OnNewMessage += HandleNewMessage;
    }

    private void OnDisable()
    {
        TetraServer.Inbox.OnNewMessage -= HandleNewMessage;
    }

    private void HandleNewMessage(InboxMessage message)
    {
        CachedMessages.Insert(0, message);

        _localUnreadCount++;
        OnUnreadCountUpdated?.Invoke(_localUnreadCount);
    }

    public void LoadMessages(int page = 1, int perPage = 20)
    {
        TetraServer.Inbox.Get(page, perPage, (messages) =>
        {
            CachedMessages = messages;

            foreach (var msg in CachedMessages)
            {
                if (PlayerPrefs.GetInt(PrefsKeys.InboxMessageReadPrefix + msg.id, 0) == 0)
                {
                    PlayerPrefs.SetInt(PrefsKeys.InboxMessageReadPrefix + msg.id, 1);
                }
            }

            PlayerPrefs.Save();

            _localUnreadCount = 0;

            OnMessagesLoaded?.Invoke(CachedMessages);

            OnUnreadCountUpdated?.Invoke(_localUnreadCount);

            if (TetraServer.Inbox.UnreadMessages > 0)
            {
                TetraServer.Inbox.UnreadMessages = 0;
            }
        });
    }
    public void CheckInitialUnreadCount()
    {
        TetraServer.Inbox.Get(1, 20, (messages) =>
        {
            int realUnreadCount = 0;

            foreach (var msg in messages)
            {
                if (PlayerPrefs.GetInt(PrefsKeys.InboxMessageReadPrefix + msg.id, 0) == 0)
                {
                    realUnreadCount++;
                }
            }

            _localUnreadCount = realUnreadCount;
            OnUnreadCountUpdated?.Invoke(_localUnreadCount);
        });
    }
    public void DeleteMessage(string messageId)
    {
        TetraServer.Inbox.Remove(messageId, (success) =>
        {
            if (success)
            {
                CachedMessages.RemoveAll(m => m.id == messageId);

                PlayerPrefs.DeleteKey(PrefsKeys.InboxMessageReadPrefix + messageId);

                OnMessagesLoaded?.Invoke(CachedMessages);
            }
        });
    }
}