using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AvrinGames.Palace
{
    public class PalaceConfirmDialog : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [SerializeField] RectTransform box;
        [SerializeField] TMP_Text title, message, yesLabel;
        [SerializeField] Button yes, no, backdrop;

        Action onYes;

        void Awake()
        {
            yes.onClick.AddListener(() => { var a = onYes; Close(); a?.Invoke(); });
            no.onClick.AddListener(Close);
            backdrop.onClick.AddListener(Close);
            gameObject.SetActive(false);
        }

        public void Show(string titleText, string messageText, string yesText, Action confirmed)
        {
            title.text = titleText;
            message.text = messageText;
            yesLabel.text = yesText;
            onYes = confirmed;

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            group.blocksRaycasts = true;
            LeanTween.cancel(gameObject);
            LeanTween.cancel(box.gameObject);
            group.alpha = 0f;
            box.localScale = new Vector3(0.85f, 0.85f, 1f);
            LeanTween.alphaCanvas(group, 1f, 0.16f);
            LeanTween.scale(box.gameObject, Vector3.one, 0.26f).setEase(LeanTweenType.easeOutBack);
        }

        void Close()
        {
            onYes = null;
            group.blocksRaycasts = false;
            LeanTween.cancel(gameObject);
            LeanTween.alphaCanvas(group, 0f, 0.13f).setOnComplete(() => gameObject.SetActive(false));
        }

        void OnDestroy()
        {
            LeanTween.cancel(gameObject);
            if (box != null) LeanTween.cancel(box.gameObject);
        }
    }
}
