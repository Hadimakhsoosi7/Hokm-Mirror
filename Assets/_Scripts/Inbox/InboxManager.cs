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
        Debug.Log($"پیام جدید دریافت شد! موضوع: {message.subject}");
        CachedMessages.Insert(0, message);

        OnUnreadCountUpdated?.Invoke(TetraServer.Inbox.UnreadMessages);
    }

    public void LoadMessages(int page = 1, int perPage = 20)
    {
        TetraServer.Inbox.Get(page, perPage, (messages) =>
        {
            CachedMessages = messages;

            OnMessagesLoaded?.Invoke(CachedMessages);

            if (TetraServer.Inbox.UnreadMessages > 0)
            {
                TetraServer.Inbox.UnreadMessages = 0;
                OnUnreadCountUpdated?.Invoke(0);
            }
        });
    }

    public void DeleteMessage(string messageId)
    {
        TetraServer.Inbox.Remove(messageId, (success) =>
        {
            if (success)
            {
                CachedMessages.RemoveAll(m => m.id == messageId);
                OnMessagesLoaded?.Invoke(CachedMessages);
            }
        });
    }
}