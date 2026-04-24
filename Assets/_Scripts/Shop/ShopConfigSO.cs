using UnityEngine;

[CreateAssetMenu(fileName = "ShopConfig", menuName = "Shop/Shop Configuration")]
public class ShopConfigSO : ScriptableObject
{
    public ProductVisualData[] products;

    // یک متد کمکی برای پیدا کردن ظاهر هر محصول با مرتبه زمانی $O(n)$ یا تبدیل به دیکشنری برای $O(1)$
    public ProductVisualData GetVisualData(string productId)
    {
        foreach (var p in products)
        {
            if (p.productId == productId) return p;
        }
        return null;
    }
}

[System.Serializable]
public class ProductVisualData
{
    public string productId; // دقیقاً مشابه کلیدهای سرور: "gem1", "bundle1", "royalpass"
    public string displayName; // مثلا "مشت الماس"
    public Sprite productIcon;
    public Sprite backgroundSprite; // در صورت نیاز به بک‌گراند متفاوت
    // اگر از سیستم Slot با Prefab های متغیر استفاده می‌کنید:
    // public GameObject customPrefab; 
}
