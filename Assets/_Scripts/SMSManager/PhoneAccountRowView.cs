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
        PlayerName.text = playerName;
        UniqueId.text = "#" + uniqueId;
        if (CurrentAccountBadge != null) CurrentAccountBadge.SetActive(current);
        SelectButton.interactable = !current;
    }
}
