using UnityEngine;

public class StoreInitializer : MonoBehaviour
{
    void Awake()
    {
        MyketStoreBridge bridge = gameObject.AddComponent<MyketStoreBridge>();
        bridge.Init();
    }
}