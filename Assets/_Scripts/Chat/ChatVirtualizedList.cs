using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Tetra;

public class ChatVirtualizedList : MonoBehaviour
{
    [Header("Refs")]
    public ScrollRect scrollRect;
    public RectTransform content;
    public GameObject messagePrefab;

    [Header("Settings")]
    public int buffer = 5;

    private List<TetraServer.ChatRoom.Message> data = new List<TetraServer.ChatRoom.Message>();
    private List<float> heights = new List<float>();
    private List<float> cumulativeHeights = new List<float>();

    private Queue<ChatMessageUI> pool = new Queue<ChatMessageUI>();
    private Dictionary<int, ChatMessageUI> visible = new Dictionary<int, ChatMessageUI>();

    private float contentHeight;

    // متد جدید برای پاکسازی کامل و ریست وضعیت (جلوگیری از باگ های جا ماندن دیتا)
    public void ClearAndReset()
    {
        data = new List<TetraServer.ChatRoom.Message>();
        heights.Clear();
        cumulativeHeights.Clear();
        contentHeight = 0f;

        var allKeys = new List<int>(visible.Keys);
        foreach (var k in allKeys)
        {
            Release(k);
        }

        if (content != null)
        {
            content.sizeDelta = new Vector2(content.sizeDelta.x, 0);
        }
        if (scrollRect != null && scrollRect.content != null)
        {
            scrollRect.content.anchoredPosition = Vector2.zero;
        }
    }

    public void SetData(List<TetraServer.ChatRoom.Message> messages)
    {
        if (messages == null)
            messages = new List<TetraServer.ChatRoom.Message>();

        data = messages;
        RebuildHeights();
        UpdateContentHeight();
        UpdateVisible(true);
    }

    void Update()
    {
        UpdateVisible(false);
    }

    void RebuildHeights()
    {
        heights.Clear();
        cumulativeHeights.Clear();

        float sum = 0;

        foreach (var msg in data)
        {
            float h = EstimateHeight(msg);
            heights.Add(h);

            sum += h;
            cumulativeHeights.Add(sum);
        }

        contentHeight = sum;
    }

    float EstimateHeight(TetraServer.ChatRoom.Message msg)
    {
        int len = msg.Body != null ? msg.Body.Length : 0;
        return Mathf.Clamp(80 + len * 0.5f, 80, 300);
    }

    void UpdateContentHeight()
    {
        if (content != null)
        {
            content.sizeDelta = new Vector2(content.sizeDelta.x, contentHeight);
        }
    }

    int FindStartIndex(float scrollY)
    {
        if (cumulativeHeights.Count == 0) return 0;

        int low = 0;
        int high = cumulativeHeights.Count - 1;

        while (low < high)
        {
            int mid = (low + high) / 2;
            if (cumulativeHeights[mid] < scrollY)
                low = mid + 1;
            else
                high = mid;
        }

        return low;
    }

    void UpdateVisible(bool force)
    {
        if (data == null || data.Count == 0)
        {
            var allKeys = new List<int>(visible.Keys);
            foreach (var k in allKeys)
            {
                Release(k);
            }
            return;
        }

        float viewportHeight = scrollRect.viewport.rect.height;
        float scrollY = content.anchoredPosition.y;

        int start = FindStartIndex(scrollY);
        int end = FindStartIndex(scrollY + viewportHeight);

        start = Mathf.Max(0, start - buffer);
        end = Mathf.Min(data.Count - 1, end + buffer);

        var keys = new List<int>(visible.Keys);
        foreach (var k in keys)
        {
            if (k < start || k > end)
            {
                Release(k);
            }
        }

        for (int i = start; i <= end; i++)
        {
            if (!visible.ContainsKey(i))
            {
                Create(i);
            }
        }
    }

    void Create(int index)
    {
        // گارد امنیتی برای جلوگیری از ArgumentOutOfRangeException
        if (data == null || index < 0 || index >= data.Count || cumulativeHeights.Count == 0)
            return;

        var item = Get();
        var msg = data[index];
        bool isMine = msg.User != null && msg.User.AccountId == TetraServer.AccountId;

        item.gameObject.SetActive(true);
        item.Setup(msg, isMine);

        float y = cumulativeHeights[index] - heights[index];
        item.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -y);

        visible[index] = item;
    }

    void Release(int index)
    {
        if (!visible.ContainsKey(index)) return;

        var item = visible[index];
        visible.Remove(index);

        item.gameObject.SetActive(false);
        pool.Enqueue(item);
    }

    ChatMessageUI Get()
    {
        if (pool.Count > 0)
            return pool.Dequeue();

        return Instantiate(messagePrefab, content).GetComponent<ChatMessageUI>();
    }
}
