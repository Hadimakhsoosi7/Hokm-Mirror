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
        [Header("Embedded friends page (optional)")]
        [SerializeField] private GameObject friendsList;
        [SerializeField] private GameObject resultsPanel;
        private int searchVersion;

        private List<GameObject> resultItems = new List<GameObject>();
        private HashSet<string> displayedAccountIds = new HashSet<string>();

        private void Awake()
        {
            searchButton.onClick.AddListener(OnSearchClicked);
            searchInput.onValueChanged.AddListener(OnQueryChanged);
            searchInput.onSubmit.AddListener(_ => OnSearchClicked());
            messageText.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            if (string.IsNullOrWhiteSpace(searchInput.text)) ShowResults(false);
        }

        private void OnDisable()
        {
            searchVersion++;
            searchButton.interactable = true;
        }

        private void OnQueryChanged(string value)
        {
            searchVersion++;
            searchButton.interactable = true;
            if (!string.IsNullOrWhiteSpace(value)) return;
            ClearResults();
            messageText.gameObject.SetActive(false);
            ShowResults(false);
        }

        private void ShowResults(bool show)
        {
            if (friendsList != null) friendsList.SetActive(!show);
            if (resultsPanel != null) resultsPanel.SetActive(show);
        }

        private void OnSearchClicked()
        {
            if (!searchButton.interactable) return;
            string searchText = searchInput.text.Trim();

            if (string.IsNullOrEmpty(searchText))
            {
                if (friendsList != null)
                {
                    ShowResults(false);
                    messageText.gameObject.SetActive(false);
                    return;
                }
                ShowMessage("لطفاً Account ID را وارد کنید", true);
                return;
            }

            searchButton.interactable = false;
            ShowResults(true);
            int version = ++searchVersion;
            ClearResults();
            messageText.gameObject.SetActive(false);
            displayedAccountIds.Clear();

            TetraServer.Friends.Search(searchText, (result) =>
            {
                if (this == null || !isActiveAndEnabled || version != searchVersion) return;
                searchButton.interactable = true;

                if (result.status == TetraServer.Friends.SearchResult.Status.Successful)
                {
                    int addedCount = 0;

                    foreach (var row in result.Items)
                    {
                        if (displayedAccountIds.Contains(row.Info.AccountId))
                            continue;

                        bool matchNickname = ContainsCaseInsensitive(row.Info.Nickname, searchText);
                        bool matchAccountId = ContainsCaseInsensitive(row.Info.AccountId, searchText);
                        bool matchUniqueId = ContainsCaseInsensitive(row.Info.UniqueId, searchText); // <--- این خط اضافه شد

                        // اگر تو هیچ‌کدوم از این ۳ تا نبود، بی‌خیالش شو
                        if (!matchNickname && !matchAccountId && !matchUniqueId)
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
            }, 1, 100);
        }

        private void CreateResultItem(TetraServer.Friends.SearchResult.Row row)
        {
            GameObject item = Instantiate(resultItemPrefab, resultsContainer);
            item.GetComponent<SearchResultItemUI>().Setup(row);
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

        private bool ContainsCaseInsensitive(string source, string search)
        {
            if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(search))
                return false;
            return source.IndexOf(search, System.StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
