using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class PhoneAccountRowView : MonoBehaviour
{
    public Button SelectButton;
    public TMP_Text PlayerName;
    public TMP_Text UniqueId;
    public GameObject CurrentAccountBadge;

    public void SetData(string playerName, string uniqueId, bool current)
    {
        // A row prefab with a missing reference must not abort the whole account list.
        if (PlayerName != null) PlayerName.text = playerName;
        if (UniqueId != null) UniqueId.text = "#" + uniqueId;
        if (CurrentAccountBadge != null) CurrentAccountBadge.SetActive(current);
        if (SelectButton != null) SelectButton.interactable = !current;
    }
}
