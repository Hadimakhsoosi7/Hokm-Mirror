using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AvrinGames.Palace
{
    /// <summary>Press-squash and springy release for buttons.</summary>
    public class PalaceButtonJuice : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        Selectable selectable;

        void Awake() => selectable = GetComponent<Selectable>();

        public void OnPointerDown(PointerEventData e)
        {
            if (selectable != null && !selectable.IsInteractable()) return;
            LeanTween.cancel(gameObject);
            LeanTween.scale(gameObject, new Vector3(0.88f, 0.88f, 1f), 0.08f).setEase(LeanTweenType.easeOutQuad);
        }

        public void OnPointerUp(PointerEventData e)
        {
            LeanTween.cancel(gameObject);
            LeanTween.scale(gameObject, Vector3.one, 0.28f).setEase(LeanTweenType.easeOutBack);
        }

        void OnDisable()
        {
            LeanTween.cancel(gameObject);
            transform.localScale = Vector3.one;
        }
    }
}
