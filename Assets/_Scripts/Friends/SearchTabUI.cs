using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using Tetra;
using RTLTMPro;
using TMPro;

namespace Hokm.UI
{
    public class SearchTabUI : MonoBehaviour
    {
        [SerializeField] private TMP_InputField searchInput;
        [SerializeField] private Button searchButton;
        [SerializeField] private Transform resultsContainer;
        [SerializeField] private GameObject resultItemPrefab;
        [SerializeField] private RTLTextMeshPro messageText;

        private List<GameObject> resultItems = new List<GameObject>();
        
        // ✅ اضافه شد: جلوگیری از تکراری‌ها (مشکل ۱)
        private HashSet<string> displayedAccountIds = new HashSet<string>();

        private void Awake()
        {
            searchButton.onClick.AddListener(OnSearchClicked);
            messageText.gameObject.SetActive(false);
        }

        private void OnSearchClicked()
        {
            string searchText = searchInput.text.Trim();

            if (string.IsNullOrEmpty(searchText))
            {
                ShowMessage("لطفاً Account ID را وارد کنید", true);
                return;
            }

            searchButton.interactable = false;
            ClearResults();
            messageText.gameObject.SetActive(false);
            
            // ✅ اضافه شد: پاک‌سازی لیست تکراری‌ها
            displayedAccountIds.Clear();

            // ✅ تغییر: PerPage از 30 به 100 برای دریافت نتایج بیشتر
            TetraServer.Friends.Search(searchText, (result) =>
            {
                searchButton.interactable = true;

                if (result.status == TetraServer.Friends.SearchResult.Status.Successful)
                {
                    // ✅ تغییر: فیلتر سمت کلاینت اعمال میشه
                    int addedCount = 0;

                    foreach (var row in result.Items)
                    {
                        // ✅ مشکل ۱: جلوگیری از تکراری
                        if (displayedAccountIds.Contains(row.Info.AccountId))
                            continue;

                        // ✅ مشکل ۲ و ۳: فیلتر substring + case-insensitive
                        if (!ContainsCaseInsensitive(row.Info.Nickname, searchText))
                            continue;

                        displayedAccountIds.Add(row.Info.AccountId);
                        CreateResultItem(row);
                        addedCount++;
                    }

                    if (addedCount == 0)
                    {
                        ShowMessage("کاربری یافت نشد", true);
                    }
                }
                else
                {
                    ShowMessage("خطا در جستجو", true);
                }
            }, 1, 100);  // ✅ PerPage = 100
        }

        private void CreateResultItem(TetraServer.Friends.SearchResult.Row row)
        {
            GameObject item = Instantiate(resultItemPrefab, resultsContainer);
            SearchResultItemUI itemUI = item.GetComponent<SearchResultItemUI>();
            itemUI.Setup(row);
            resultItems.Add(item);
        }

        private void ClearResults()
        {
            for (int i = resultsContainer.childCount - 1; i >= 0; i--)
            {
                DestroyImmediate(resultsContainer.GetChild(i).gameObject);
            }
            resultItems.Clear();
            displayedAccountIds.Clear();
        }


        private void ShowMessage(string message, bool isError)
        {
            messageText.text = message;
            messageText.color = isError ? Color.red : Color.green;
            messageText.gameObject.SetActive(true);
        }

        // ✅ اضافه شد: متد فیلتر substring بدون حساسیت به حروف
        private bool ContainsCaseInsensitive(string source, string search)
        {
            if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(search))
                return false;
            return source.IndexOf(search, System.StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
