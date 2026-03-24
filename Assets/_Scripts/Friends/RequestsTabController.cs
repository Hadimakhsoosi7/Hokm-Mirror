using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Linq;
using Tetra;
using Tetra.Core;
using Tetra.Data;
using Newtonsoft.Json.Linq;
using TMPro;

public class RequestsTabController : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private Transform listContent;
    [SerializeField] private GameObject requestItemPrefab;
    [SerializeField] private GameObject loading;
    [SerializeField] private GameObject emptyState;
    [SerializeField] private TextMeshProUGUI emptyText;

    [Header("Pagination")]
    [SerializeField] private Button prevBtn;
    [SerializeField] private Button nextBtn;
    [SerializeField] private TextMeshProUGUI pageText;

    private readonly List<GameObject> items = new List<GameObject>();
    private int page = 1;
    private int totalPages = 1;
    private const int perPage = 10;

    private void Awake()
    {
        prevBtn.onClick.AddListener(() => ChangePage(-1));
        nextBtn.onClick.AddListener(() => ChangePage(1));
    }

    private void OnEnable()
    {
        Friends.OnFriendRequest += OnNewRequest;
        Refresh();
    }

    private void OnDisable()
    {
        Friends.OnFriendRequest -= OnNewRequest;
    }

    public void Refresh()
    {
        Clear();
        loading.SetActive(true);
        emptyState.SetActive(false);
        HidePagination();

        Friends.GetInBoxFriendRequests((result) =>
        {
            loading.SetActive(false);

            if (!result.Success)
            {
                ShowEmpty("خطا: " + result.Message);
                return;
            }

            var data = result.Data;
            if (data == null || data.Rows == null || data.Rows.Count == 0)
            {
                ShowEmpty("درخواست دوستی جدیدی ندارید");
                return;
            }

            totalPages = Mathf.Max(1, Mathf.CeilToInt(data.Total / (float)perPage));

            foreach (var row in data.Rows)
            {
                var obj = Instantiate(requestItemPrefab, listContent);
                obj.GetComponent<RequestItemUI>().Setup(row, OnHandled);
                items.Add(obj);
            }

            UpdatePagination();
        }, page, perPage);
    }

    private void Clear()
    {
        foreach (var item in items) Destroy(item);
        items.Clear();
    }

    private void ShowEmpty(string msg)
    {
        emptyState.SetActive(true);
        emptyText.text = msg;
        HidePagination();
    }

    private void ChangePage(int dir)
    {
        page += dir;
        Refresh();
    }

    private void UpdatePagination()
    {
        bool show = totalPages > 1;
        prevBtn.gameObject.SetActive(show);
        nextBtn.gameObject.SetActive(show);
        pageText.gameObject.SetActive(show);

        prevBtn.interactable = page > 1;
        nextBtn.interactable = page < totalPages;

        string[] pd = { "۰", "۱", "۲", "۳", "۴", "۵", "۶", "۷", "۸", "۹" };
        string p = "", t = "";
        foreach (char c in page.ToString()) p += char.IsDigit(c) ? pd[c - '0'] : c.ToString();
        foreach (char c in totalPages.ToString()) t += char.IsDigit(c) ? pd[c - '0'] : c.ToString();
        pageText.text = p + " / " + t;
    }

    private void HidePagination()
    {
        prevBtn.gameObject.SetActive(false);
        nextBtn.gameObject.SetActive(false);
        pageText.gameObject.SetActive(false);
    }

    private void OnHandled() => Refresh();
    private void OnNewRequest(TetraServer.Friends.Friend _) { if (gameObject.activeInHierarchy) Refresh(); }

}
