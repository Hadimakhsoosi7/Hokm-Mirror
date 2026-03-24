using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Linq;
using Tetra;
using Tetra.Core;
using Tetra.Data;
using Newtonsoft.Json.Linq;
using TMPro;


public class SearchTabController : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private TMP_InputField searchInput;
    [SerializeField] private Button searchButton;
    [SerializeField] private Transform listContent;
    [SerializeField] private GameObject resultItemPrefab;
    [SerializeField] private GameObject loading;
    [SerializeField] private GameObject emptyState;
    [SerializeField] private TextMeshProUGUI emptyText;

    [Header("Pagination")]
    [SerializeField] private Button prevBtn;
    [SerializeField] private Button nextBtn;
    [SerializeField] private TextMeshProUGUI pageText;

    private readonly List<GameObject> items = new List<GameObject>();
    private string lastQuery = "";
    private int page = 1;
    private int totalPages = 1;
    private const int perPage = 10;

    private void Awake()
    {
        searchButton.onClick.AddListener(OnSearch);
        searchInput.onSubmit.AddListener(_ => OnSearch());
        prevBtn.onClick.AddListener(() => ChangePage(-1));
        nextBtn.onClick.AddListener(() => ChangePage(1));
    }

    private void OnEnable()
    {
        Friends.OnAddFriend += OnFriendChanged;
    }

    private void OnDisable()
    {
        Friends.OnAddFriend -= OnFriendChanged;
    }

    public void ResetView()
    {
        searchInput.text = "";
        lastQuery = "";
        page = 1;
        Clear();
        ShowEmpty("نام کاربری را جستجو کنید");
    }

    private void OnSearch()
    {
        string q = searchInput.text.Trim();
        if (q.Length < 3)
        {
            ShowEmpty("حداقل ۳ حرف وارد کنید");
            return;
        }

        lastQuery = q;
        page = 1;
        DoSearch();
    }

    private void DoSearch()
    {
        Clear();
        loading.SetActive(true);
        emptyState.SetActive(false);
        HidePagination();

        Friends.Search(lastQuery, (result) =>
        {
            loading.SetActive(false);

            if (!result.Success)
            {
                ShowEmpty("خطا: " + result.Message);
                return;
            }

            var data = result.Data;
            if (data.Rows == null || data.Rows.Count == 0)
            {
                ShowEmpty("کاربری یافت نشد");
                return;
            }

            totalPages = Mathf.Max(1, Mathf.CeilToInt(data.Total / (float)perPage));

            foreach (var row in data.Rows)
            {
                var obj = Instantiate(resultItemPrefab, listContent);
                obj.GetComponent<SearchResultItemUI>().Setup(row);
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
        DoSearch();
    }

    private void UpdatePagination()
    {
        bool show = totalPages > 1;
        prevBtn.gameObject.SetActive(show);
        nextBtn.gameObject.SetActive(show);
        pageText.gameObject.SetActive(show);

        prevBtn.interactable = page > 1;
        nextBtn.interactable = page < totalPages;
        pageText.text = ToPersian(page) + " / " + ToPersian(totalPages);
    }

    private void HidePagination()
    {
        prevBtn.gameObject.SetActive(false);
        nextBtn.gameObject.SetActive(false);
        pageText.gameObject.SetActive(false);
    }

    private void OnFriendChanged(Friends.Friend _)
    {
        if (gameObject.activeInHierarchy && !string.IsNullOrEmpty(lastQuery))
            DoSearch();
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
