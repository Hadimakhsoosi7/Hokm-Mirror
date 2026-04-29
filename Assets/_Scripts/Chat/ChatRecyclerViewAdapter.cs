using UnityEngine;
using UnityEngine.UI;
using Tetra;
using UI;

public class ChatRecyclerViewAdapter : RecyclerView<ChatRecyclerViewAdapter.ChatHolder>.Adapter
{
    [SerializeField] private GameObject messagePrefab;

    private System.Collections.Generic.List<TetraServer.ChatRoom.Message> messages;
    private ScrollRect scrollRect;

    void Start()
    {
        scrollRect = GetComponent<ScrollRect>();
    }

    public void SetMessages(System.Collections.Generic.List<TetraServer.ChatRoom.Message> newMessages)
    {
        this.messages = newMessages;

        if (messages != null && messages.Count > 0)
        {
            ScrollTo(messages.Count - 1);
        }
        else
        {
            NotifyDatasetChanged();
        }
    }

    public override int GetItemCount()
    {
        return messages?.Count ?? 0;
    }

    public override GameObject OnCreateViewHolder()
    {
        if (messagePrefab == null)
        {
            Debug.LogError("Message Prefab is not assigned in ChatRecyclerViewAdapter!");
            return null;
        }
        GameObject item = Object.Instantiate(messagePrefab);
        ChatMessageUI chatUI = item.GetComponent<ChatMessageUI>();
        if (chatUI != null)
        {
            chatUI.ResetToDefault();
        }
        return item;
    }

    public override void OnBindViewHolder(ChatHolder holder, int position)
    {
        if (messages == null || position >= messages.Count) return;

        var msg = messages[position];
        bool isMine = msg.User?.AccountId == TetraServer.AccountId;

        holder.chatUI.Setup(msg, isMine);
        holder.ItemView.name = $"ChatItem_{position}";
    }

    public class ChatHolder : ViewHolder
    {
        public ChatMessageUI chatUI;
        public GameObject ItemView { get; private set; }

        public ChatHolder(GameObject itemView) : base(itemView)
        {
            ItemView = itemView;
            chatUI = itemView.GetComponent<ChatMessageUI>();
        }
    }

    public void ScrollToBottom()
    {
        if (scrollRect == null) scrollRect = GetComponent<ScrollRect>();
        if (scrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            scrollRect.verticalNormalizedPosition = 0f;
        }
    }
}