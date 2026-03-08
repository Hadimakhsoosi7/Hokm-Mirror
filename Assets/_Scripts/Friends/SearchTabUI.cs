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

            TetraServer.Friends.Search(searchText, (result) =>
            {
                searchButton.interactable = true;

                if (result.status == TetraServer.Friends.SearchResult.Status.Successful)
                {
                    if (result.Items.Count == 0)
                    {
                        ShowMessage("کاربری یافت نشد", true);
                    }
                    else
                    {
                        foreach (var row in result.Items)
                        {
                            CreateResultItem(row);
                        }
                    }
                }
                else
                {
                    ShowMessage("خطا در جستجو", true);
                }
            });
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
            foreach (var item in resultItems)
            {
                Destroy(item);
            }
            resultItems.Clear();
        }

        private void ShowMessage(string message, bool isError)
        {
            messageText.text = message;
            messageText.color = isError ? Color.red : Color.green;
            messageText.gameObject.SetActive(true);
        }
    }
}
