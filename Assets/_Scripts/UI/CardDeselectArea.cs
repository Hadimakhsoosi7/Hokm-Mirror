using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// روی یه panel پشت کارت‌ها بذار
/// اگه کاربر جای خالی رو تاچ کنه، کارت سلکت‌شده دی‌سلکت میشه
/// </summary>
public class CardDeselectArea : MonoBehaviour, IPointerClickHandler
{
    public void OnPointerClick(PointerEventData eventData)
    {
        CardInteraction.DeselectCurrent();
    }
}
