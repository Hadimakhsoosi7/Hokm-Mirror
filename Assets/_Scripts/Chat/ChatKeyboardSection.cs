using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Designer-owned section shared by the two continuous keyboard lists.
public sealed class ChatKeyboardSection : MonoBehaviour
{
    public TMP_Text Heading, Subtitle, Empty;
    public GridLayoutGroup Grid;
    public GameObject PurchasePanel;
    public TMP_Text PurchaseDescription, Price;
    public Button BuyButton, PremiumButton;
    public RectTransform Rect => (RectTransform)transform;
}
