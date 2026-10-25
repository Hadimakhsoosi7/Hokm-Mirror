using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using Tetra;
using RTLTMPro;

namespace Hokm.UI
{
    public class RequestsTabUI : MonoBehaviour
    {
        [SerializeField] private Transform requestsContainer;
        [SerializeField] private GameObject requestItemPrefab;
        [SerializeField] private RTLTextMeshPro emptyMessageText;
        [SerializeField] private RTLTextMeshPro badgeText;

        private List<GameObject> requestItems = new List<GameObject>();
        private int refreshVersion;

        private void OnEnable()
        {
            RefreshRequestsList();
            TetraServer.Friends.OnFriendRequest += OnNewFriendRequest;
        }

        private void OnDisable()
        {
            refreshVersion++;
            TetraServer.Friends.OnFriendRequest -= OnNewFriendRequest;
        }

        private void RefreshRequestsList()
        {
            int version = ++refreshVersion;
            ClearList();

            TetraServer.Friends.GetInBoxFriendRequests((result) =>
            {
                if (this == null || !isActiveAndEnabled || version != refreshVersion) return;
                if (result.status == TetraServer.Friends.SearchResult.Status.Successful)
                {
                    if (result.Items.Count == 0)
                    {
                        emptyMessageText.gameObject.SetActive(true);
                        emptyMessageText.text = "درخواستی وجود ندارد";
                        badgeText.text = "0";
                    }
                    else
                    {
                        emptyMessageText.gameObject.SetActive(false);
                        badgeText.text = result.Items.Count.ToString();

                        foreach (var row in result.Items)
                        {
                            CreateRequestItem(row);
                        }
                    }
                }
                else
                {
                    emptyMessageText.gameObject.SetActive(true);
                    emptyMessageText.text = "دریافت درخواست‌ها ناموفق بود";
                }
            });
        }

        private void CreateRequestItem(TetraServer.Friends.SearchResult.Row row)
        {
            GameObject item = Instantiate(requestItemPrefab, requestsContainer);
            RequestItemUI itemUI = item.GetComponent<RequestItemUI>();
            itemUI.Setup(row, OnRequestHandled);
            requestItems.Add(item);
        }

        private void ClearList()
        {
            foreach (var item in requestItems)
            {
                Destroy(item);
            }
            requestItems.Clear();
        }

        private void OnNewFriendRequest(TetraServer.Friends.Friend friend)
        {
            RefreshRequestsList();
        }

        private void OnRequestHandled()
        {
            RefreshRequestsList();
        }
    }
}
