using UnityEngine;
using UnityEngine.EventSystems;

public class CardDeselectArea : MonoBehaviour, IPointerClickHandler
{
    public void OnPointerClick(PointerEventData eventData)
    {
        CardInteraction.DeselectCurrent();
    }
}
